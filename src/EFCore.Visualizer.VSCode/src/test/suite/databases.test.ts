// Plans on the server databases. Runs only when EFCORE_VISUALIZER_TEST_DATABASE names one (sqlserver, postgres,
// oracle, mysql or mysql-oracle): .github/workflows/vscode-databases.yml runs this file once per database, on
// Windows. The rest of the suite (SQLite) doesn't run then.
//
// Only on Windows: on Linux and macOS, a debugger evaluation can't read from the network. The debugger suspends
// every other thread while it evaluates, including .NET's socket thread (SocketAsyncEngine), which a synchronous
// read on those systems waits for. So the plan query times out (SQL Server, PostgreSQL) or hangs (Oracle).
//
// For each query it opens the plan with the Visualize Query Plan command and checks that the page is a plan of the
// right database that mentions the query's table. It also writes, for a person to review, into
// EFCORE_VISUALIZER_TEST_OUTPUT: each page with its scripts and styles (open it in a browser) and a screenshot of
// VS Code showing it.
import * as assert from 'assert';
import * as cp from 'child_process';
import * as fs from 'fs';
import * as path from 'path';
import { pathToFileURL } from 'url';
import * as vscode from 'vscode';
import { getPlanFile } from '../../debuggee';
import { VISUALIZE_COMMAND, VisualizeResult } from '../../extension';

const database = process.env.EFCORE_VISUALIZER_TEST_DATABASE ?? '';
// Whether the helper was built with the extra sources package, which adds the MySQL provider.
const mysqlPlans = process.env.EFCORE_VISUALIZER_TEST_MYSQL_PLANS === 'true';
const extensionRoot = path.resolve(__dirname, '../../..');
const workspace = process.env.EFCORE_VISUALIZER_TEST_WORKSPACE ?? path.join(extensionRoot, '../../samples/SampleApp');
const programCs = path.join(workspace, 'Program.cs');
const programDll = path.join(workspace, 'bin/Debug/net10.0/SampleApp.dll');
const resourcesDir = path.join(extensionRoot, 'dist/Resources');
const outputDir = process.env.EFCORE_VISUALIZER_TEST_OUTPUT ?? path.join(extensionRoot, 'out/database-pages');

// The sample's queries with real data (a sort, a join, an aggregate and a correlated subquery), and a table each
// one reads.
const QUERIES: Record<string, string> = { query: 'Blogs', recentPosts: 'Posts', postsPerTopic: 'Posts', activeBlogs: 'Blogs' };

/** The plan's text: templates hold it as a JavaScript string, where JavaScriptEncoder wrote \uXXXX for quotes and <>. */
function planText(html: string): string {
  return html.replace(/\\u([0-9A-Fa-f]{4})/g, (_, hex: string) => String.fromCharCode(parseInt(hex, 16)));
}

/**
 * What a plan page of the database must contain: the template, the plan format and a table the query reads. Facts
 * the server's choices don't change; an index isn't one of them, since the optimizer may scan the table instead.
 */
const EXPECTED: Record<string, (table: string) => RegExp[]> = {
  sqlserver: (table) => [/QP\.showPlan\(/, /<ShowPlanXML\b/, new RegExp(String.raw`Table="\[${table}\]"`)],
  postgres: (table) => [/const plan = "/, /Execution Time:/, new RegExp(String.raw`on (public\.)?"${table}"`)],
  oracle: (table) => [/<title>Query Execution Plan<\/title>/, /Plan hash value:/, new RegExp(String.raw`\b${table}\b`)],
  // MySQL on Windows stores table names in lower case (lower_case_table_names=1), and the plan shows them so.
  mysql: (table) => [/<title>MySql Query Plan<\/title>/, /class="tf-nc"/, new RegExp(String.raw`Table <b>${table}</b>`, 'i')],
};
EXPECTED['mysql-oracle'] = EXPECTED.mysql;
const isMySql = database === 'mysql' || database === 'mysql-oracle';

function waitForStop(): Promise<vscode.DebugSession> {
  return new Promise((resolve, reject) => {
    const disposables: vscode.Disposable[] = [];
    const done = () => disposables.forEach((d) => d.dispose());
    disposables.push(
      vscode.debug.registerDebugAdapterTrackerFactory('coreclr', {
        createDebugAdapterTracker: () => ({
          onDidSendMessage: (m: any) => {
            if (m.type === 'event' && m.event === 'output' && m.body?.category !== 'telemetry') {
              process.stdout.write(`[debuggee:${m.body?.category}] ${m.body?.output}`);
            }
            if (m.type === 'event' && m.event === 'stopped') {
              done();
              resolve(vscode.debug.activeDebugSession!);
            }
          },
        }),
      }),
      vscode.debug.onDidTerminateDebugSession(() => {
        done();
        reject(new Error('Debug session terminated before hitting the breakpoint'));
      }),
    );
  });
}

async function waitFor<T>(probe: () => T | undefined, what: string, timeoutMs = 30_000): Promise<T> {
  for (const end = Date.now() + timeoutMs; Date.now() < end; await new Promise((r) => setTimeout(r, 100))) {
    const value = probe();
    if (value !== undefined) {
      return value;
    }
  }
  throw new Error(`Timed out waiting for ${what}`);
}

/** Copies the generated page into the output folder, linking the scripts and styles copied next to it. */
function savePage(pageFile: string, name: string): void {
  const resources = pathToFileURL(resourcesDir).href;
  const html = fs.readFileSync(pageFile, 'utf-8').split(resources).join('Resources');
  fs.writeFileSync(path.join(outputDir, `${database}-${name}.html`), html);
  fs.rmSync(pageFile, { force: true });
}

/**
 * A screenshot of the whole screen: on Windows with scripts/screenshot.ps1, on Linux (a virtual display) with
 * ImageMagick's import. Skipped elsewhere, and a failure only logs.
 */
async function screenshot(name: string): Promise<void> {
  const file = path.join(outputDir, `${database}-${name}.png`);
  const [command, args] =
    process.platform === 'win32'
      ? ['powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', path.join(extensionRoot, 'scripts/screenshot.ps1'), file]]
      : process.platform === 'linux' && process.env.DISPLAY
        ? ['import', ['-window', 'root', file]]
        : [undefined, []];
  if (!command) {
    return;
  }
  // Let the webview load its scripts and draw the plan first.
  await new Promise((r) => setTimeout(r, 4000));
  const shot = cp.spawnSync(command, args, { encoding: 'utf-8' });
  if (shot.status !== 0) {
    console.log(`  screenshot failed: ${shot.error?.message ?? shot.stderr}`);
  }
}

(database ? describe : describe.skip)(`Plans on ${database || 'a server database'} (Visualize Query Plan)`, () => {
  before(async () => {
    assert.ok(EXPECTED[database], `Unknown database "${database}"`);
    fs.mkdirSync(outputDir, { recursive: true });
    fs.cpSync(resourcesDir, path.join(outputDir, 'Resources'), { recursive: true });

    const api = await vscode.extensions.getExtension('ms-dotnettools.csharp')!.activate();
    await api?.initializationFinished?.();
    const line = fs.readFileSync(programCs, 'utf-8').split(/\r?\n/).findIndex((l) => l.includes('// BREAKPOINT'));
    assert.ok(line >= 0, 'BREAKPOINT marker not found in Program.cs');
    vscode.debug.addBreakpoints([
      new vscode.SourceBreakpoint(new vscode.Location(vscode.Uri.file(programCs), new vscode.Position(line, 0))),
    ]);

    const stopped = waitForStop();
    // The sample takes its connection strings from ConnectionStrings__<name> environment variables.
    const env = Object.fromEntries(Object.entries(process.env).filter(([k]) => k.startsWith('ConnectionStrings__')));
    assert.ok(
      await vscode.debug.startDebugging(vscode.workspace.workspaceFolders?.[0], {
        type: 'coreclr',
        request: 'launch',
        name: `EFCore.Visualizer database test (${database})`,
        program: programDll,
        args: [database],
        cwd: workspace,
        env,
        console: 'internalConsole',
        justMyCode: true,
      }),
      'startDebugging returned false',
    );
    await stopped;
    await waitFor(() => vscode.debug.activeStackItem, 'the stopped frame to become the active stack item');
  });

  after(async () => {
    await vscode.debug.stopDebugging();
    vscode.debug.removeBreakpoints(vscode.debug.breakpoints);
  });

  for (const [name, table] of Object.entries(QUERIES)) {
    it(`shows the plan of ${name}`, async () => {
      const result = await vscode.commands.executeCommand<VisualizeResult | undefined>(VISUALIZE_COMMAND, {
        sessionId: vscode.debug.activeDebugSession?.id,
        variable: { name, evaluateName: name },
      });
      assert.ok(result, 'the command returned nothing');

      try {
        if (isMySql && !mysqlPlans) {
          // Without the extra sources package there's no MySQL provider: the SQL is shown, with a warning.
          assert.ok(result.kind === 'query', `expected the SQL page, got ${result.kind}`);
          assert.match(result.warning, /Unsupported database provider/);
          console.log(`  ${name}: SQL shown, as expected without the MySQL provider (${result.warning})`);
        } else {
          if (result.kind !== 'plan') {
            assert.fail(`expected a plan, got ${result.kind}: ${'warning' in result ? result.warning : 'message' in result ? result.message : ''}`);
          }
          // The same page as the helper generates it, to open in a browser. Saved before the checks, so a page that
          // fails them can be looked at.
          const frameId = (vscode.debug.activeStackItem as vscode.DebugStackFrame).frameId;
          savePage(await getPlanFile(vscode.debug.activeDebugSession!, frameId, name), name);
          const text = planText(result.html);
          const expectations = EXPECTED[database](table);
          for (const expected of expectations) {
            assert.match(text, expected, `the ${name} page doesn't match ${expected}`);
          }
          console.log(`  ${name}: ${expectations.length} checks passed`);
        }
      } finally {
        await screenshot(name);
        if ('panel' in result) {
          result.panel.dispose();
        }
      }
    });
  }
});
