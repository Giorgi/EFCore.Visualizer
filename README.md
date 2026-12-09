![EFCore.Visualizer](doc/IconMedium.png "EFCore.Visualizer")

# Entity Framework Core Query Plan Visualizer

View Entity Framework Core query plan directly inside Visual Studio, VS Code, JetBrains Rider and LINQPad.

**Jump to:** [Visual Studio](#usage) · [VS Code](#visual-studio-code) · [JetBrains Rider](#jetbrains-rider) · [LINQPad](#linqpad) · **Website:** [visualizer.giorgi.dev](https://visualizer.giorgi.dev)

[![Visual Studio Marketplace Version](https://badgen.net/vs-marketplace/v/GiorgiDalakishvili.EFCoreVisualizer?label=Download%20Now&color=purple)](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer)
[![Visual Studio Marketplace Downloads](https://badgen.net/vs-marketplace/d/GiorgiDalakishvili.EFCoreVisualizer)](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer)
[![Visual Studio Marketplace Installs](https://badgen.net/vs-marketplace/i/GiorgiDalakishvili.EFCoreVisualizer)](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer)
[![Visual Studio Marketplace Rating](https://badgen.net/vs-marketplace/rating/GiorgiDalakishvili.EFCoreVisualizer)](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer&ssr=false#review-details)

<a href="https://trendshift.io/repositories/7586?utm_source=trendshift-badge&amp;utm_medium=badge&amp;utm_campaign=badge-trendshift-7586" target="_blank" rel="noopener noreferrer"><img src="https://trendshift.io/api/badge/trendshift/repositories/7586/daily?language=C%23" alt="Giorgi/EFCore.Visualizer | Trendshift" width="250" height="55"/></a>
<a href="https://trendshift.io/repositories/7586?utm_source=trendshift-badge&amp;utm_medium=badge&amp;utm_campaign=badge-trendshift-7586" target="_blank" rel="noopener noreferrer"><img src="https://trendshift.io/api/badge/trendshift/repositories/7586/weekly?language=C%23" alt="Giorgi/EFCore.Visualizer | Trendshift" width="250" height="55"/></a>
<a href="https://trendshift.io/repositories/7586?utm_source=trendshift-badge&amp;utm_medium=badge&amp;utm_campaign=badge-trendshift-7586" target="_blank" rel="noopener noreferrer"><img src="https://trendshift.io/api/badge/trendshift/repositories/7586/monthly?language=C%23" alt="Giorgi/EFCore.Visualizer | Trendshift" width="250" height="55"/></a>

## Introduction

With the Entity Framework Core query plan debugger visualizer, you can view the query plan of your queries directly inside Visual Studio. Currently, the visualizer supports SQL Server, PostgreSQL, SQLite, MySQL and Oracle.

> [!IMPORTANT] 
> The visualizer requires **Visual Studio 2022 Version 17.14 ([Released on May 13th, 2025](https://devblogs.microsoft.com/visualstudio/visual-studio-2022-v17-14-is-now-generally-available/)) or newer, including Visual Studio 2026** and supports **EF Core 7 or newer**.

### Visual Studio Toolbox - EFCore.Visualizer Extension for Visual Studio

[![Visual Studio Toolbox - EFCore.Visualizer Extension for Visual Studio](https://img.youtube.com/vi/0z5320LK9LI/0.jpg)](https://www.youtube.com/watch?v=0z5320LK9LI)

## Usage

After installing the [extension from the marketplace](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer), a new debugger visualizer will be added to Visual Studio. When debugging, hover over your queries and there will be an option to view the query plan (Here we show the actual query plan which means it forces query execution ):

![VariableVisualizer](doc/VariableVisualizer.png)

Click on 'Query Plan Visualizer' and the query plan will be displayed for your query.

For more about the Visual Studio extension, see [Entity Framework Core Query Plan Visualizer](https://www.giorgi.dev/portfolio/efcore-query-plan-visualizer/) on giorgi.dev.

### SQL Server:

![Sql Server Plan](doc/SqlServerDarkMode.png)

![Sql Server Plan](doc/SqlServerLightMode.png)

### PostgreSQL:

![PostgreSQL Plan](doc/PostgreSQLPlan2.png)

![PostgreSQL Plan](doc/PostgreSQLPlan1.png)

### MySQL:

![MySQL Plan](doc/MySqlLightMode.png)

![MySQL Plan](doc/MySqlDarkMode.png)

### SQLite:

![SQLite Plan](doc/SQLitePlan.png)

### Oracle:

The query plan includes Actual IO stats, Outline data, Projections, and Predicates.

![Oracle Plan](doc/OraclePlan1.png)
![Oracle Plan](doc/OraclePlan2.png)

## Visual Studio Code

[![VS Code Marketplace Version](https://badgen.net/vs-marketplace/v/GiorgiDalakishvili.vscode-efcore-visualizer?label=Download%20Now&color=purple)](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.vscode-efcore-visualizer)

Install the [EFCore Visualizer extension](https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.vscode-efcore-visualizer) from the Visual Studio Marketplace, or search for "EFCore Visualizer" in VS Code's Extensions view. While you debug with Microsoft's C# extension, hover over a query in **Variables** or **Watch** and click the **Visualize Query Plan** button at the end of its row, or right-click the query and choose **Visualize Query Plan**. The plan opens in a tab beside the editor, with the same plan pages as in Visual Studio. The tab's title bar has a **Refresh** button and a **Copy SQL** button, which copies the query's SQL with its parameters. It requires **VS Code 1.90 or newer** and supports **EF Core 7 or newer**.

![A SQL Server execution plan in a VS Code tab, beside the C# code of the paused app](src/EFCore.Visualizer.VSCode/images/sqlserver-plan.png)

For a step-by-step setup, read [EF Core Query Plans in VS Code](https://www.giorgi.dev/entity-framework/efcore-visualizer-for-vs-code/) on giorgi.dev. See the VS Code extension's [README](src/EFCore.Visualizer.VSCode/README.md) for details.

## JetBrains Rider

[![JetBrains Marketplace Version](https://img.shields.io/jetbrains/plugin/v/36304?label=Download%20Now&color=purple)](https://plugins.jetbrains.com/plugin/36304-efcore-visualizer)
[![JetBrains Marketplace Downloads](https://img.shields.io/jetbrains/plugin/d/36304)](https://plugins.jetbrains.com/plugin/36304-efcore-visualizer)

The visualizer is also available for Rider. Install the [EFCore Visualizer plugin](https://plugins.jetbrains.com/plugin/36304-efcore-visualizer) from the JetBrains Marketplace, or search for "EFCore Visualizer" in Rider's **Settings | Plugins | Marketplace**. While you debug, click **Visualize Query Plan** at the end of a query's row in **Variables**, **Watches** or the editor's hover popup. The same command is on the Variables toolbar and in the right-click menu. The plan opens in an editor tab, with the same plan pages as in Visual Studio. Each variable gets its own tab, and visualizing it again shows the new plan when the query changed. It requires **Rider 2026.2 or newer** and supports **EF Core 7 or newer**.

![The Visualize Query Plan link on an EF Core query, in the editor's hover popup and on its row in Variables](src/EFCore.Visualizer.Rider/images/link-hover-and-variables.png)

![A PostgreSQL execution plan in a Rider editor tab, in the dark theme](src/EFCore.Visualizer.Rider/images/postgresql-plan.png)

![A SQL Server execution plan in a Rider editor tab, in the light theme](src/EFCore.Visualizer.Rider/images/sqlserver-plan-light.png)

For a step-by-step setup, read [EF Core Query Plans in Rider](https://www.giorgi.dev/entity-framework/efcore-visualizer-for-rider/) on giorgi.dev. See the Rider plugin's [README](src/EFCore.Visualizer.Rider/README.md) for details.

## LINQPad

[![NuGet Version](https://img.shields.io/nuget/v/LINQPadQueryPlanVisualizer?label=Download%20Now&color=purple)](https://www.nuget.org/packages/LINQPadQueryPlanVisualizer)
[![NuGet Downloads](https://img.shields.io/nuget/dt/LINQPadQueryPlanVisualizer)](https://www.nuget.org/packages/LINQPadQueryPlanVisualizer)

Add the [LINQPadQueryPlanVisualizer](https://www.nuget.org/packages/LINQPadQueryPlanVisualizer) NuGet package to your query, or install it as a plugin from the [LINQPad releases](https://github.com/Giorgi/EFCore.Visualizer/releases?q=linqpad). Then call `DumpPlan()` on any `IQueryable` to see its plan in a panel next to the results, with the same plan pages as in Visual Studio. It works with Entity Framework Core and with LINQ to SQL, the driver of LINQPad's own SQL Server connections. On top of the plan, it lists the missing indexes of a SQL Server plan with a button that creates each one, shares plans on Paste The Plan (SQL Server) or explain.dalibo.com (PostgreSQL), saves them, and opens SQL Server plans in SSMS connected to the query's database. It requires **LINQPad 8 or 9** on Windows.

![A SQL Server plan in LINQPad, from a LINQ to SQL query, with the missing index that SQL Server suggests](src/EFCore.Visualizer.LINQPad/screenshots/sqlserver-plan.png)

![The missing indexes of that plan, each with a Create Index button](src/EFCore.Visualizer.LINQPad/screenshots/missing-indexes.png)

![A PostgreSQL plan in LINQPad, in the dark theme](src/EFCore.Visualizer.LINQPad/screenshots/postgresql-plan.png)

![A MySQL plan in LINQPad](src/EFCore.Visualizer.LINQPad/screenshots/mysql-plan.png)

See the LINQPad package's [README](src/EFCore.Visualizer.LINQPad/README.md) for details.

## Known Issues (Visual Studio):

 - If query plan extraction takes more than 5 seconds, you will get [Evaluation timed out error](https://github.com/Giorgi/EFCore.Visualizer/issues/25)
 - If your project uses Application Insights, you might get [Cannot evaluate expression since the function evaluation requires all threads to run.](https://github.com/Giorgi/EFCore.Visualizer/issues/28) when viewing query plan. **Workaround** - disable Application Insights when running your project with a debugger attached.

## Credits

This extension uses [pev2](https://github.com/dalibo/pev2/), [html-query-plan](https://github.com/JustinPealing/html-query-plan) (built from [Rudi Bruchez's fork](https://github.com/rudi-bruchez/query-plan)) and 
[Treeflex](https://dumptyd.github.io/treeflex/) to display query plans, and [highlight.js](https://highlightjs.org/) to highlight SQL.
