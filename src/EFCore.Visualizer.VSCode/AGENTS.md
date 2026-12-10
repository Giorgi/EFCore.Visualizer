# AGENTS.md

Guidance for AI coding agents working on the VS Code extension. The repository-wide `AGENTS.md` at the root covers
the shared code and the Visual Studio extension; read it too.

## What this is

A VS Code extension that shows the execution plan of an EF Core query while debugging a .NET app. `README.md` is
the user-facing page (`vsce` publishes it to the Marketplace), so keep build and design details out of it.

It reuses the Visual Studio visualizer's debuggee-side code (`../EFCore.Visualizer.Core`) and its page templates
(`../EFCore.Visualizer.Core/Resources`). It has no Visual Studio dependency.

## Layout

- `src/extension.ts`: the commands, the tab per variable, the plan → SQL fallback, error reporting.
- `src/debuggee.ts`: the DAP `evaluate` calls into the debugged app. With netcoredbg, the debugger of VS Code
  forks (Cursor, VSCodium, ...), the plain `QueryPlanHelper.GetPlanFile(query)` fails: netcoredbg passes an argument
  only to a parameter of exactly its type, and has no casts. The extension then calls
  `ExactTypeQueryPlanHelper<TProvider, TExpression>.GetPlanFile(query.Provider, query.Expression)`, closed over the
  runtime types of the two (`query.EntityQueryable.…` for a DbSet). It needs a class name of its own: netcoredbg
  takes `QueryPlanHelper<…>` for the static `QueryPlanHelper`.
- `src/webview.ts`: turns a generated page into webview HTML (asset URIs, theme, CSP), and the plan tab.
- `src/progress.ts`: the progress notification while a plan is retrieved.
- `src/rating.ts`: asks for a Marketplace rating after 5 and 25 shown plans, then every 50 up to 1,000, at most
  once per session. "Rate" or "Don't Ask Again" ends it; "Later" or closing the notification waits for the next
  step. The count lives in `globalState`. Only shown plans count, not errors or the SQL-only page.
- `scripts/build-helper.js`: builds `EFCore.Visualizer.Core` and lays it out in `dist/` like the VSIX:
  `dist/netcoreapp/EFCore.Visualizer.Core.dll` plus `dist/Resources/...`.
- `src/test/`: tests that run in a real VS Code (see Testing).
- `../../samples/SampleApp` (outside this folder): the EF Core 10 app the tests debug, with SQLite. It's shared
  with Visual Studio; see its README. The tests rely on its variable names, its `// BREAKPOINT` line and its
  `IX_{query}` index, so keep those when changing it.

## Build and test

Needs Node 22 and the .NET 10 SDK on `PATH`.

```sh
npm ci
npm run pretest   # tsc + build the helper into dist/ + build the sample app
npm test          # Linux without a display: xvfb-run -a npm test --ignore-scripts
```

`npm test` downloads VS Code into `.vscode-test/`, installs the real C# extension there, debugs the sample app
with vsdbg and runs the Mocha suites in `src/test/suite`. There's no lint step.

`VSCODE_VERSION=1.90.0 npm test` runs them on the oldest VS Code that `engines.vscode` allows, with the newest C#
extension compatible with it (2.50.x), in separate `.vscode-test/extensions-1.90.0` and `user-data-1.90.0`
folders. CI runs both. Older vsdbg versions differ: for example, they don't flag an exception thrown by an
evaluation as `failedEvaluation` (see `evaluate` in `debuggee.ts`).

`EFCORE_VISUALIZER_TEST_DEBUGGER=netcoredbg npm test` runs them with netcoredbg instead of vsdbg, as VS Code forks
debug: it downloads the open-source C# extension (`muhammad-sammy.csharp`) for this platform from Open VSX and
installs it in separate `-netcoredbg` folders. Tests of what only vsdbg evaluates (object creation, string
concatenation, generic methods, lambdas, assignment) are skipped or done another way there. It needs a newer VS Code
than 1.90, so CI runs it on stable only.

Every test run installs the newest C# extension from the Marketplace (for the VS Code version tested), on purpose:
it tests what users get. So a CI run can fail without a commit here, when a new C# extension or vsdbg changes
behaviour. Check the installed version in the log first: `Extension 'ms-dotnettools.csharp' v… was successfully
installed.` (Locally, where `.vscode-test` already has it, the line is `… is already installed.`, without a version.)

**On Windows, keep the checkout path short** (like `S:\src\EFCore.Visualizer`). Deep paths go past the 260-character
limit inside `.vscode-test`, and the C# extension's signature check, ripgrep and vsdbg then fail with `ENOENT`.

CI: `.github/workflows/vscode.yml` runs the same steps on `ubuntu-latest` when this folder,
`src/EFCore.Visualizer.Core` or `samples/SampleApp` changes (with vsdbg on stable and 1.90, and with netcoredbg on stable), on pushes to any branch but `main` (its commits were
tested on `develop`) and on pull requests. A newer push to the same branch cancels a run still going. The stable
job also packages the extension and uploads the VSIX as a run artifact, for trying a build by hand.

**Packaging:** `npm run package` runs `vsce package`, which first runs `vscode:prepublish` (compile, build the helper
in Release, copy the repository's `LICENSE` here; the copy is git-ignored). It writes
`vscode-efcore-visualizer-<version>.vsix`. `.vscodeignore` is an allowlist: it excludes everything (`**`), then
lets through only `package.json`, `README.md`, `CHANGELOG.md`, `LICENSE`, `images/icon.png`, `out/*.js` and
`dist/**`. A new file the extension needs at run time must be added there. README images (`images/*.png`, apart
from the icon) aren't packed: vsce turns relative links into GitHub URLs. It ignores `repository.directory`, so the
`package` script passes `--baseContentUrl`/`--baseImagesUrl` with this folder's path; the images must be on `main`. The Marketplace ID is
`GiorgiDalakishvili.vscode-efcore-visualizer` (`publisher` + `name`), and it can't change after the first publish.
The extension is published from this repository by `.github/workflows/vscode-publish.yml`, by hand only: set
`version` in `package.json`, push a `vscode-v<version>` tag, run the workflow from that tag and tick "publish". It
builds with the extra sources package (see the root `AGENTS.md`), tests on the current VS Code and 1.90, packages,
and runs `vsce publish --oidc` (Trusted Publishing, no stored
secret; needs vsce 4.1.0 or newer). The Marketplace's Trusted Publishing policy names this repository and that
workflow file. The third-party notices are in
`dist/Resources/ThirdPartyNotices.txt`, generated by `tools/third-party-notices` (see the root `AGENTS.md`).

To try the extension by hand, open this folder in VS Code and press F5 ("Run Extension (sample app)" in
`.vscode/launch.json`). It runs `npm run pretest`, then opens `samples/SampleApp` in a window with the
extension loaded. That folder has its own `launch.json`, with one configuration per database. After changing
TypeScript, press F5 again (it rebuilds), or run `npm run compile` and **Developer: Reload Window** in that
window. After changing `EFCore.Visualizer.Core` or the templates, stop the debugged app first: it keeps the
loaded DLL locked.

## How it works

The extension talks to the paused app only through DAP `evaluate` requests (`session.customRequest`), which the
debugger runs as func-eval inside the app:

1. `System.Reflection.Assembly.LoadFrom(@"<extension>/dist/netcoreapp/EFCore.Visualizer.Core.dll")`, on every
   visualize. Loading the same path again is cheap.
2. `IQueryableObjectSource.QueryPlanHelper.GetQueryString(expr)`: the SQL with parameter values (EF's
   `ToQueryString`), without running the query. The tab keeps it for Copy SQL, and comparing it decides whether an
   open tab is still up to date. vsdbg returns long strings whole (a test copies 20 KB of SQL).
3. `QueryPlanHelper.GetPlanFile(expr)`, or `GetQueryFile(expr)` if the plan fails: each returns the path of an HTML
   page the helper wrote to the debuggee's temp folder.
4. The extension reads that page, deletes the file, and shows it in a webview.

Details that matter when changing this:

- **Use `context: 'repl'`.** vsdbg gives `repl` evaluations no time limit (`watch` is about 5 s, and `hover` allows
  no side effects). Plans for SQL Server, PostgreSQL and Oracle run the query, so they can take long.
- **Errors:** vsdbg reports an exception thrown by func-eval as a successful response with `failedEvaluation` in
  `presentationHint.attributes`. `evaluate` then reads the exception's `Message` child and throws an
  `EvaluationError`: `message` is short and shown to the user, and `detail` goes to the log.
- **Strings:** arguments are passed as C# verbatim strings (`csharpString`). Results come back in the debugger's
  display form and are decoded with `parseCSharpStringResult`.
- **No Cancel button.** vsdbg accepts DAP `cancel`, but while the app is in database code, the abort only lands
  when that code returns, and afterwards vsdbg refuses method calls until the user steps or continues.
- **Menu item:** the `when` clause matches the variable's runtime type (`EntityQueryable`, `IncludableQueryable`,
  `InternalDbSet`). vsdbg reports types as `Declared {Runtime}`, and variable names with a type suffix, such as
  `query [IOrderedQueryable]`. VS Code sets `variableType` in the Variables and Watch context menus (Watch
  only in recent versions). Each view has the command twice: in the context menu and as an `inline` button on the
  row. In Watch, a top-level watch expression has `variableEvaluateNamePresent` false, so its condition also
  accepts `watchItemType == 'expression'`; VS Code still passes the expression's text as `variable.evaluateName`.
- **Fallback:** only the plan retrieval is caught. If the plan fails, the SQL page is shown with a short warning.
  That tab gets no `planSql`, so visualizing the variable again retries the plan. If the SQL also fails, one error
  reports both. Full errors go to the "EFCore Visualizer" log output channel.
- **Tabs:** one tab per `sessionId + expression`. A revisit whose SQL equals the tab's `planSql` only reveals the
  tab; different SQL refills it. Refresh always refills it. Copy SQL copies the tab's `sql`. When a session ends, its
  tabs stay open; Copy SQL still works, Refresh doesn't.
- **The focused tab** (Refresh, Copy SQL) is the one that last got the focus, from `onDidChangeViewState`. Searching
  for `panel.active` isn't enough: when the focus moves between two plan tabs, both briefly report `active`.

### The webview

- The helper writes the page with absolute `file:` URLs for its `<script src>` and `<link href>`. A webview can't
  load `file:` URLs, so `toWebviewHtml` replaces each one with `webview.asWebviewUri(...)`, and `localResourceRoots`
  is set to exactly the folders those assets are in.
- **CSP:** `contentSecurityPolicy` allows only the webview's own resources, inline scripts and styles, and
  `'unsafe-eval'` (pev2 compiles its Vue template in the page). There is no network access, so even injected markup
  couldn't send the query or plan anywhere. Don't loosen it. The query and plan contain the app's data.
- **Theme:** in a webview, `prefers-color-scheme` follows the OS, not the VS Code theme. So `toWebviewHtml`
  rewrites each `(prefers-color-scheme: dark|light)` in `media="..."`, `@media` and `matchMedia(...)` to `all` or
  `not all` for the current theme, sets `--bg-color`/`--text-color` from the VS Code theme variables, and the tab
  re-renders when the theme changes.
- **Links to `#…`:** VS Code's webview cancels every click on a link to `#something` (it only scrolls to that id),
  so the URL hash never changes. pev2's tabs (Plan, Grid, Raw, ...) and node links work through the hash, so
  `toWebviewHtml` adds `HASH_LINKS`: a `document` click listener, which runs after the page's own handlers and
  before VS Code's on `window`, and sets the hash itself unless the page already cancelled or stopped the click.
- **Fit after a resize:** pev2 fits the diagram to the window only when it opens, so a plan opened in a narrow tab
  stays small when the tab is maximized. Not the extension's code: the Postgres template loads
  `../EFCore.Visualizer.Core/Resources/Postgres/refit.js`, shared with Visual Studio and Rider, which have the same
  problem. It mounts pev2 again after a resize of more than 15%, or on coming back to the Plan tab after one, which
  fits the zoom to the new size. The tab and selected node survive,
  because pev2 keeps them in the URL hash; with a node selected, pev2 centers on it. Expanded nodes (cards with the
  `detailed` class) and their detail tabs are noted before the remount and opened again after it. A remount would
  reset the user's own zoom, so it stops once the user zooms (wheel, double-click) or drags the diagram's
  background with the main button; it starts again only when the plan is opened again. Hidden or zero-size tabs
  aren't refitted.
- `HASH_LINKS` goes at the end of the body (the Postgres template has no `<body>`, so at the end of the page).
  `refit.js` comes after the template's own scripts: it uses their globals (`Vue`, `pev2`, `app`, `plan`, `query`)
  and does nothing on pages without them. The refit depends on pev2's markup (`.plan-node`, `.detailed`, `.node-detail-toggle`, d3-zoom's `__zoom` property), so **check it
  after upgrading pev2**; if a newer pev2 fits on resize itself, drop it. pev2 itself logs "Cannot read properties
  of null (reading '$el')" when it leaves the Plan tab; that happens in a plain browser too and is harmless.

## Rules

- **Don't use proposed VS Code APIs** (for example `debugVisualization`, which would give a hover visualizer).
  Extensions that use them can't be published to the Marketplace.
- **Don't add `extensionDependencies`** on the C# extension. Forks without it couldn't install the extension at all.
- **Code in `../EFCore.Visualizer.Core` is shared with Visual Studio.** A change there changes the VS visualizer
  too: build the VSIX as well (see the root `AGENTS.md`). Keep that code free of Visual Studio types.
- Templates put `{plan}` and `{query}` only inside quoted JavaScript strings (`"…"` or `'…'`), never in a backtick
  string, where `${…}` would still run. A test checks this.
- The debuggee and VS Code must share a file system (the helper DLL and the generated page are passed by path).

## Testing

`src/test/suite/debuggee.test.ts` debugs the sample app to its `// BREAKPOINT` line and checks, among others:
the helper calls; the command and its webview HTML, including the CSP; the SQL fallback and plan retry; escaping
in `Encode`; that templates put placeholders only where they are escaped; asset loading from a path with
special characters; the theme; which variables get the menu item; and tab reuse and refresh.
`progress.test.ts` checks the progress notification's timing and text. `webview.test.ts` checks where
`toWebviewHtml` puts `HASH_LINKS`, that it reaches the page as valid JavaScript, and that the Postgres template loads
`refit.js` after its own scripts and that it's valid; how they behave in the page (tabs, refit, expanded nodes) is
only checked by hand.

`databases.test.ts` covers the server databases. It runs only when `EFCORE_VISUALIZER_TEST_DATABASE` names one
(`sqlserver`, `postgres`, `oracle`, `mysql` or `mysql-oracle`), and then the rest of the suite doesn't run. It
debugs the sample app on that database, opens the plans of `query`, `recentPosts`, `postsPerTopic` and
`activeBlogs` with the command, and checks each page for the database's template, plan format and a table the
query reads (not an index: the optimizer may choose a scan). On MySQL without the extra sources package it checks
the SQL fallback instead (`EFCORE_VISUALIZER_TEST_MYSQL_PLANS=true` when the helper was built with it). It saves
the pages, with their scripts and styles, into `EFCORE_VISUALIZER_TEST_OUTPUT`, and screenshots of VS Code
(`scripts/screenshot.ps1` on Windows, ImageMagick's `import` on Linux). Locally, start the database, set its
`ConnectionStrings__<name>` and run e.g. `EFCORE_VISUALIZER_TEST_DATABASE=postgres npm test --ignore-scripts`.

`.github/workflows/vscode-databases.yml` runs it on a Windows runner, apart from `vscode.yml`, for the databases
the image has (SQL Server LocalDB, PostgreSQL, MySQL), and uploads the output as `database-pages-<database>`.
Its MySQL jobs build with the extra sources package and require MySQL plans; they're the only CI jobs that get the
feed token (pull requests from forks get no secrets, and check the fallback).
Oracle isn't covered there: test it by hand. Windows runners can't run Linux containers.

**Server database plans don't work on Linux and macOS while debugging.** The plan query reads from the network
inside a debugger evaluation, and the debugger suspends every other thread while it evaluates, including .NET's
socket thread (`SocketAsyncEngine`). On those systems a synchronous socket read waits for that thread, so the
query times out (SQL Server, PostgreSQL: after the driver's 30 s) or hangs (Oracle). A dump taken during the hang
shows the evaluating thread in `SocketAsyncContext.PerformSyncOperation` and the socket thread suspended in
`WaitForSocketEvents`. Windows sockets don't depend on another thread, so it works there; SQLite doesn't use the
network. Getting the plan from another process instead isn't an option: the app's connection may be
authenticated at run time (an Entra ID access token, managed identity), which another process can't reproduce.

## Not supported yet: netcoredbg

VS Code forks use netcoredbg instead of vsdbg (vsdbg is licensed for Microsoft products only). Findings from
netcoredbg 3.2.0, for when this is added:

- It matches method arguments exactly: no implicit conversions, casts, arrays or `new` in expressions. A generic
  extension method `this IQueryable<T>` works. `Include()` queries need a separately named
  `<T, TProperty>(this IIncludableQueryable<T, TProperty>)` method; an overload with the same name doesn't work.
- It has a fixed 5 s evaluation limit, so slow plans fail.
- It reports runtime types only, so the menu's `when` clause still works.
- A thrown exception comes back as a success whose type is the exception type, without `failedEvaluation`.
