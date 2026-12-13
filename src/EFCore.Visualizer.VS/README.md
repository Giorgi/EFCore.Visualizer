# Entity Framework Core Query Plan Visualizer for Visual Studio

[![Visual Studio Marketplace Version](https://badgen.net/vs-marketplace/v/GiorgiDalakishvili.EFCoreVisualizer?label=Download%20Now&color=purple)](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer)
[![Visual Studio Marketplace Downloads](https://badgen.net/vs-marketplace/d/GiorgiDalakishvili.EFCoreVisualizer)](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer)
[![Visual Studio Marketplace Installs](https://badgen.net/vs-marketplace/i/GiorgiDalakishvili.EFCoreVisualizer)](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer)
[![Visual Studio Marketplace Rating](https://badgen.net/vs-marketplace/rating/GiorgiDalakishvili.EFCoreVisualizer)](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer&ssr=false#review-details)

View the execution plan of an Entity Framework Core query while you debug, without leaving Visual Studio.
Supports SQL Server, PostgreSQL, MySQL, Oracle and SQLite.

Also available for [VS Code](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.vscode-efcore-visualizer),
[JetBrains Rider](https://plugins.jetbrains.com/plugin/36304-efcore-visualizer) and
[LINQPad](https://www.nuget.org/packages/LINQPadQueryPlanVisualizer). See [visualizer.giorgi.dev](https://visualizer.giorgi.dev)
for all of them.

## Requirements

* Visual Studio 2022 version 17.14 or newer, including Visual Studio 2026.
* An app that uses EF Core 7 or newer.

## Installation

In Visual Studio, open **Extensions | Manage Extensions**, search for **EFCore.Visualizer** and install it. Or install
it from its [Marketplace page](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer).

## Usage

1. Debug your app and pause it, for example at a breakpoint, where a query is in scope.
2. Hover over the query and choose **Query Plan Visualizer**.

![The Query Plan Visualizer option on a query while debugging](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/VariableVisualizer.png)

For SQL Server, PostgreSQL and Oracle, the visualizer shows the *actual* plan, so it **runs the query** in your app.
For SQLite and MySQL, it only asks for the estimated plan, so the query doesn't run.

For more about the extension, see
[Entity Framework Core Query Plan Visualizer](https://www.giorgi.dev/portfolio/efcore-query-plan-visualizer/) on
giorgi.dev, or watch the Visual Studio Toolbox episode:

[![Visual Studio Toolbox - EFCore.Visualizer Extension for Visual Studio](https://img.youtube.com/vi/0z5320LK9LI/0.jpg)](https://www.youtube.com/watch?v=0z5320LK9LI)

## Screenshots

### SQL Server

![A SQL Server plan in the dark theme](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/SqlServerDarkMode.png)

![A SQL Server plan in the light theme](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/SqlServerLightMode.png)

### PostgreSQL

![A PostgreSQL plan](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/PostgreSQLPlan2.png)

![Another view of a PostgreSQL plan](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/PostgreSQLPlan1.png)

### MySQL

![A MySQL plan in the light theme](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/MySqlLightMode.png)

![A MySQL plan in the dark theme](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/MySqlDarkMode.png)

### SQLite

![A SQLite plan](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/SQLitePlan.png)

### Oracle

The plan includes actual I/O statistics, outline data, projections and predicates.

![An Oracle plan](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/OraclePlan1.png)

![More of an Oracle plan](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/doc/OraclePlan2.png)

## Known issues

* If getting the plan takes more than 5 seconds, Visual Studio stops it with an
  [Evaluation timed out](https://github.com/Giorgi/EFCore.Visualizer/issues/25) error.
* If your project uses Application Insights, you might get
  [Cannot evaluate expression since the function evaluation requires all threads to run](https://github.com/Giorgi/EFCore.Visualizer/issues/28).
  **Workaround:** disable Application Insights when you run your project with a debugger attached.

## Credits

The plans are drawn with [pev2](https://github.com/dalibo/pev2/),
[html-query-plan](https://github.com/JustinPealing/html-query-plan) (built from
[Rudi Bruchez's fork](https://github.com/rudi-bruchez/query-plan)) and
[Treeflex](https://www.npmjs.com/package/treeflex), and the SQL is highlighted with
[highlight.js](https://highlightjs.org/).

## License

[GPL-3.0](https://github.com/Giorgi/EFCore.Visualizer/blob/main/LICENSE)
