using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LINQPad;
using Microsoft.Web.WebView2.Core;

namespace ExecutionPlanVisualizer
{
    public static class QueryPlanVisualizer
    {
        private const string ExecutionPlanPanelTitle = "Query Execution Plan";

        /// <summary>
        /// Shows the execution plan of <paramref name="queryable"/> in a "Query Execution Plan" panel next to the
        /// results. To get the plan, most databases run the query.
        /// </summary>
        /// <param name="dumpData">True to dump the query's results as well.</param>
        /// <returns><paramref name="queryable"/>, so that the call fits into a chain.</returns>
        public static IQueryable<T> DumpPlan<T>(this IQueryable<T> queryable, bool dumpData = false)
        {
            try
            {
                DumpPlanInternal(queryable, dumpData);
            }
            catch (Exception exception)
            {
                // Reflection wraps the exceptions of LINQ to SQL.
                ShowError((exception as TargetInvocationException)?.InnerException?.Message ?? exception.Message);
            }

            return queryable;
        }

        private static void DumpPlanInternal<T>(IQueryable<T> queryable, bool dumpData)
        {
            var querySource = QuerySource.Create(queryable);

            if (querySource == null)
            {
                ShowError("Only Entity Framework Core and LINQ to SQL queries are supported.");
                return;
            }

            if (dumpData)
            {
                queryable.Dump();
            }

            if (!TryFindBrowser(out var webViewFolder))
            {
                ShowError("Query Plan Visualizer requires Webview2 Runtime installation but it was not found.");
                return;
            }

            PlanResources.UnpackTemplates();

            var session = new PlanSession(querySource);
            var planPageFile = session.ReadPlan();

            var control = new QueryPlanUserControl
            {
                WebViewFolder = webViewFolder,
                Session = session
            };

            control.DisplayPlan(planPageFile);
            control.Dump(ExecutionPlanPanelTitle);
        }

        /// <summary>
        /// Looks for the installed WebView2 Runtime, and then for the browser that LINQPad can bring with it.
        /// <paramref name="webViewFolder"/> is that browser's folder, or null for the installed runtime.
        /// </summary>
        private static bool TryFindBrowser(out string webViewFolder)
        {
            webViewFolder = null;

            try
            {
                CoreWebView2Environment.GetAvailableBrowserVersionString();
                return true;
            }
            catch (WebView2RuntimeNotFoundException)
            {
                // Util.BrowserEngine isn't in every LINQPad.Runtime, so it is looked up by name.
                var getFolder = typeof(Util).GetNestedType("BrowserEngine")?.GetMethod("GetWebView2ExecutableFolder", BindingFlags.Static | BindingFlags.Public);
                webViewFolder = getFolder?.Invoke(null, null)?.ToString();

                if (string.IsNullOrEmpty(webViewFolder))
                {
                    return false;
                }

                try
                {
                    CoreWebView2Environment.GetAvailableBrowserVersionString(webViewFolder);
                    return true;
                }
                catch (WebView2RuntimeNotFoundException)
                {
                    return false;
                }
            }
        }

        private static void ShowError(string text)
        {
            var control = new Label { Text = text, AutoSize = true };
            control.Dump(ExecutionPlanPanelTitle);
        }
    }
}
