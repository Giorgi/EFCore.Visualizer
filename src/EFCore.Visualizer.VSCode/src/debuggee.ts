import * as vscode from 'vscode';

/**
 * Talks to the debuggee through plain DAP `evaluate` requests (func-eval), so it works with
 * any .NET debug adapter that supports method calls in expressions (vsdbg via the C# extension).
 *
 * Protocol:
 *   1. System.Reflection.Assembly.LoadFrom(@"<ext>/dist/netcoreapp/EFCore.Visualizer.Core.dll")
 *   2. IQueryableObjectSource.QueryPlanHelper.GetPlanFile(<expression>)  -> path of a generated HTML file
 *
 * netcoredbg (the debugger of VS Code forks: Cursor, VSCodium, ...) refuses step 2: it passes an argument only to a
 * parameter of exactly its type, and GetPlanFile takes an object. There the helper is called through
 * ExactTypeQueryPlanHelper<TProvider, TExpression>, with the query's provider and expression (see exactTypeCall).
 */
export const HELPER_TYPE = 'IQueryableObjectSource.QueryPlanHelper';
/** A class of its own: netcoredbg takes QueryPlanHelper<...> for the static QueryPlanHelper. */
export const EXACT_TYPE_HELPER_TYPE = 'IQueryableObjectSource.ExactTypeQueryPlanHelper';

/**
 * An evaluation that failed. `message` is short enough to show to the user (the exception's own message when the
 * debuggee threw); `detail` has the debugger's full text, for the log.
 */
export class EvaluationError extends Error {
  constructor(
    message: string,
    readonly expression: string,
    readonly detail: string = message,
    /** The debuggee threw: the debugger did evaluate the expression. */
    readonly threw = false,
  ) {
    super(message);
  }
}

/** C# verbatim string literal. */
export function csharpString(value: string): string {
  return `@"${value.replace(/"/g, '""')}"`;
}

/** Turns vsdbg's display form of a System.String (`"C:\\foo\\bar"`) back into the raw value. */
export function parseCSharpStringResult(result: string): string {
  const trimmed = result.trim();
  if (trimmed.length >= 2 && trimmed.startsWith('"') && trimmed.endsWith('"')) {
    return trimmed
      .slice(1, -1)
      .replace(/\\(u[0-9a-fA-F]{4}|.)/g, (_, esc: string) => {
        switch (esc[0]) {
          case 'n': return '\n';
          case 'r': return '\r';
          case 't': return '\t';
          case '0': return '\0';
          case 'u': return String.fromCharCode(parseInt(esc.slice(1), 16));
          default: return esc;
        }
      });
  }
  return trimmed;
}

export interface EvaluateResponse {
  result: string;
  type?: string;
  variablesReference: number;
  presentationHint?: { attributes?: string[] };
}

/** How vsdbg describes an evaluation that threw: "'<expression>' threw an exception of type '<type>'". */
const THREW = /^'.*' threw an exception of type '[^']+'$/s;

/**
 * How netcoredbg answers an evaluation that threw: a normal response whose value is the exception,
 * result "{System.ArgumentException}" and type "System.ArgumentException" (Samsung/netcoredbg#239).
 */
function isExceptionValue(response: EvaluateResponse): boolean {
  return !!response.type && /(^|\.)\w*Exception$/.test(response.type) && response.result === `{${response.type}}`;
}

export async function evaluate(session: vscode.DebugSession, frameId: number, expression: string): Promise<EvaluateResponse> {
  let response: EvaluateResponse;
  try {
    response = await session.customRequest('evaluate', { expression, frameId, context: 'repl' });
  } catch (e) {
    throw new EvaluationError(e instanceof Error ? e.message : String(e), expression);
  }
  // vsdbg reports an exception thrown by func-eval as a normal response:
  //   result: "'X.GetPlanFile(context)' threw an exception of type 'System.ArgumentException'"
  //   type:   "string {System.ArgumentException}", variablesReference -> the exception object
  // Newer versions also flag it "failedEvaluation"; older ones (the C# extension for VS Code 1.90) don't.
  if (response.presentationHint?.attributes?.includes('failedEvaluation') || THREW.test(response.result) || isExceptionValue(response)) {
    const message = await readExceptionMessage(session, response.variablesReference);
    throw new EvaluationError(message ?? response.result, expression, message ? `${response.result}: ${message}` : response.result, true);
  }
  return response;
}

async function readExceptionMessage(session: vscode.DebugSession, variablesReference: number): Promise<string | undefined> {
  if (!variablesReference) {
    return undefined;
  }
  try {
    const { variables } = await session.customRequest('variables', { variablesReference });
    // vsdbg names children "Message [string]"; other adapters may use plain "Message".
    const message = (variables as { name: string; value: string }[]).find((v) => /^Message(\s|$)/.test(v.name));
    return message ? parseCSharpStringResult(message.value) : undefined;
  } catch {
    return undefined;
  }
}

async function evaluateString(session: vscode.DebugSession, frameId: number, expression: string): Promise<string> {
  const response = await evaluate(session, frameId, expression);
  if (response.type !== 'string') {
    throw new EvaluationError(`Expected a string but got ${response.type}: ${response.result}`, expression);
  }
  return parseCSharpStringResult(response.result);
}

export async function loadHelper(session: vscode.DebugSession, frameId: number, helperPath: string): Promise<EvaluateResponse> {
  return evaluate(session, frameId, `System.Reflection.Assembly.LoadFrom(${csharpString(helperPath)})`);
}

export function getPlanFile(session: vscode.DebugSession, frameId: number, queryExpression: string): Promise<string> {
  return callHelper(session, frameId, 'GetPlanFile', queryExpression);
}

export function getQueryFile(session: vscode.DebugSession, frameId: number, queryExpression: string): Promise<string> {
  return callHelper(session, frameId, 'GetQueryFile', queryExpression);
}

/** The query's SQL with its parameter values. Doesn't run the query. */
export function getQueryString(session: vscode.DebugSession, frameId: number, queryExpression: string): Promise<string> {
  return callHelper(session, frameId, 'GetQueryString', queryExpression);
}

/** Debug sessions whose debugger refused a plain helper call and took the exact-type one (netcoredbg). */
const exactTypeSessions = new WeakSet<vscode.DebugSession>();

/**
 * Calls a static method of the helper with the query. The plain call first, unless the session's debugger already
 * refused it. If the debugger refuses it (it didn't evaluate it, as opposed to the method throwing), the exact-type call.
 */
async function callHelper(session: vscode.DebugSession, frameId: number, method: string, queryExpression: string): Promise<string> {
  if (!exactTypeSessions.has(session)) {
    try {
      return await evaluateString(session, frameId, `${HELPER_TYPE}.${method}(${queryExpression})`);
    } catch (e) {
      if (!(e instanceof EvaluationError) || e.threw) {
        throw e;
      }
      const call = await exactTypeCall(session, frameId, method, queryExpression, e);
      const result = await evaluateString(session, frameId, call);
      exactTypeSessions.add(session);
      return result;
    }
  }
  return evaluateString(session, frameId, await exactTypeCall(session, frameId, method, queryExpression));
}

/**
 * The helper call for netcoredbg, which passes an argument only to a parameter of exactly its type and has no casts:
 * ExactTypeQueryPlanHelper<TProvider, TExpression>.<method>(query.Provider, query.Expression), closed over the runtime types of
 * the two. Those can always be named in C#, unlike the query's own type when it projects into an anonymous type.
 * A DbSet implements Provider explicitly, which netcoredbg doesn't see: its EntityQueryable property has them.
 * `refused` is the error of the plain call, reported if the expression isn't a query at all.
 */
async function exactTypeCall(session: vscode.DebugSession, frameId: number, method: string, queryExpression: string, refused?: EvaluationError): Promise<string> {
  const query = /^[@\w.]+$/.test(queryExpression) ? queryExpression : `(${queryExpression})`;
  for (const queryable of [query, `${query}.EntityQueryable`]) {
    const provider = `${queryable}.Provider`;
    const expression = `${queryable}.Expression`;
    let types: string[];
    try {
      types = await Promise.all([provider, expression].map(async (e) => typeName(await evaluate(session, frameId, e))));
    } catch {
      continue; // not a query, or not this kind of query
    }
    return `${EXACT_TYPE_HELPER_TYPE}<${types.join(', ')}>.${method}(${provider}, ${expression})`;
  }
  // Not a query. Say what it is, as the helper does, rather than repeat netcoredbg's bare "error: 0x80070057".
  let value: EvaluateResponse;
  try {
    value = await evaluate(session, frameId, queryExpression);
  } catch (e) {
    throw refused ?? e; // the debugger can't evaluate the expression: its own reason
  }
  const message = `Expected an EF Core query but got ${typeName(value)}`;
  throw new EvaluationError(message, queryExpression, refused ? `${refused.detail}; ${message}` : message);
}

/** The value's runtime type, as C#: vsdbg can add the declared type ("EntityQueryable<Blog> {IQueryable<Blog>}"). */
function typeName(response: EvaluateResponse): string {
  return (response.type ?? '').replace(/\s*\{.*\}$/, '');
}
