# LINQPad Query Plan Visualizer

View the execution plan of your Entity Framework Core and LINQ to SQL queries inside LINQPad.

Supported databases: SQL Server, PostgreSQL, MySQL, Oracle and SQLite. MySQL works with Pomelo (Pomelo.EntityFrameworkCore.MySql), its successor Microting.EntityFrameworkCore.MySql, and Oracle's MySql.EntityFrameworkCore.

## Features

* View the query execution plan inside LINQPad
* View the missing indexes of a query, and create them from LINQPad (SQL Server)
* Share the plan on [Paste The Plan](https://www.brentozar.com/pastetheplan/) (SQL Server) or [explain.dalibo.com](https://explain.dalibo.com/) (PostgreSQL)
* Open the plan in SQL Server Management Studio or another default app
* Save the plan to disk

## Requirements

* LINQPad 8 or 9 on Windows. A query that uses EF Core 10, such as Microting.EntityFrameworkCore.MySql 10, needs LINQPad 9. For LINQPad 6 and 7 use version 2.x of the package, and for LINQPad 5 version 1.x.
* The [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/), which Windows 11 includes.

## Install

**From NuGet.** Add the `LINQPadQueryPlanVisualizer` package to your query (press F4). This needs a LINQPad edition with NuGet support.

**As a plugin.** Download `LINQPadQueryPlanVisualizer.<version>.zip` from the [latest LINQPad release](https://github.com/Giorgi/EFCore.Visualizer/releases?q=linqpad), extract it, and copy the contents of its folder (the DLLs and the `runtimes` folder) into LINQPad's plugins folder, `Documents\LINQPad Plugins\NetCore3` by default (you can change it in Edit | Preferences). LINQPad then adds it to all your queries.

## Usage

Add the `ExecutionPlanVisualizer` namespace to your query (press F4), then call `DumpPlan` on any `IQueryable`:

```csharp
Posts.Where(p => p.Blog.Rating >= 4).OrderBy(p => p.Title).DumpPlan();
```

The plan appears in a **Query Execution Plan** panel next to the results. To dump the query's results as well, call `DumpPlan(true)`.

To get the actual plan, SQL Server, PostgreSQL and Oracle run the query. MySQL and SQLite show the estimated plan without running it.

It works with LINQPad's own connections (LINQ to SQL and Entity Framework Core) and with your own `DbContext`.

![A SQL Server plan in LINQPad, from a LINQ to SQL query](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/src/EFCore.Visualizer.LINQPad/screenshots/sqlserver-plan.png)

![A PostgreSQL plan in LINQPad, in the dark theme](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/src/EFCore.Visualizer.LINQPad/screenshots/postgresql-plan.png)

![A MySQL plan in LINQPad](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/src/EFCore.Visualizer.LINQPad/screenshots/mysql-plan.png)

## Missing indexes

When a SQL Server plan reports missing indexes, a **Missing Index** button shows how many there are. It switches the panel between the plan and a list of the indexes, each with a **Create Index** button that creates it in the query's database.

![The missing indexes of a SQL Server plan, each with a Create Index button](https://raw.githubusercontent.com/Giorgi/EFCore.Visualizer/main/src/EFCore.Visualizer.LINQPad/screenshots/missing-indexes.png)

## License

GPL-3.0-or-later, from version 3.0. Versions 1.x and 2.x were released under the Apache License 2.0.
