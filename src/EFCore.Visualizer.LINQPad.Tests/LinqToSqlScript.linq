<Query Kind="Statements">
  <Connection>
    <ID>5f0f8c38-6b1f-4f0e-9d59-6f0a1d6b7c02</ID>
    <Persist>false</Persist>
    <Server>{Server}</Server>
    <Database>{Database}</Database>
  </Connection>
  <!-- References -->
  <Namespace>ExecutionPlanVisualizer</Namespace>
</Query>

// The script that LinqPadTests runs with LPRun, for LINQ to SQL: the connection above is one of LINQPad's own, with
// its default driver. The test makes the database, and puts in its name and the references.

var query = Orders.Where(order => order.CustomerId == 3);

try
{
    // What DumpPlan does, step by step, so that each step's result can be printed.
    var assembly = typeof(QueryPlanVisualizer).Assembly;

    assembly.GetType("ExecutionPlanVisualizer.PlanResources").GetMethod("UnpackTemplates").Invoke(null, null);
    var source = assembly.GetType("ExecutionPlanVisualizer.QuerySource").GetMethod("Create").Invoke(null, new object[] { query });
    Console.WriteLine("source=" + source?.GetType().Name);

    var sessionType = assembly.GetType("ExecutionPlanVisualizer.PlanSession");
    var session = Activator.CreateInstance(sessionType, source);
    File.Delete((string)sessionType.GetMethod("ReadPlan").Invoke(session, null));

    Console.WriteLine("features=" + sessionType.GetProperty("Features").GetValue(session).GetType().Name);
    Console.WriteLine("plan is a SQL Server plan=" + ((string)sessionType.GetProperty("RawPlan").GetValue(session)).StartsWith("<ShowPlanXML"));
    Console.WriteLine("query names the table=" + ((string)sessionType.GetProperty("Query").GetValue(session)).Contains("[Orders]"));
    Console.WriteLine("connection=" + this.Connection.State);
}
catch (Exception exception)
{
    Console.WriteLine("FAILED " + exception);
}

// The public way in.
query.DumpPlan();

Console.WriteLine("Entity Framework Core loaded=" + AppDomain.CurrentDomain.GetAssemblies().Any(loaded => loaded.GetName().Name.StartsWith("Microsoft.EntityFrameworkCore")));
