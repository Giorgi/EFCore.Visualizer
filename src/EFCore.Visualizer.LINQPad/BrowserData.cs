using System;
using System.Diagnostics;
using System.IO;
using LINQPad;

namespace ExecutionPlanVisualizer
{
    /// <summary>
    /// The folders where the browser of the plan pages keeps its data. They are not the browser's default folder,
    /// next to LINQPad's executable, which can be read-only.
    /// </summary>
    internal static class BrowserData
    {
        /// <summary>
        /// ERROR_INVALID_STATE. The browser reports it when another process uses the same data folder with other
        /// browser settings. Scripts of LINQPad 8 and 9 that run at the same time do, and so do LINQPad and LPRun.
        /// </summary>
        public const int FolderInUseError = unchecked((int)0x8007139F);

        private const string OwnFolderPrefix = "process-";

        private static readonly string Root = Path.Combine(PlanResources.DataFolder, "WebView2");

        /// <summary>
        /// The folder that the scripts of one LINQPad share, so that a script doesn't start a browser of its own:
        /// one folder for each LINQPad installation, named after its folder (LINQPad9).
        /// </summary>
        public static string SharedFolder { get; } = Path.Combine(Root, GetHostName());

        /// <summary>
        /// A folder for this process alone, for when the shared folder is in use with other settings. Nothing
        /// deletes it while the browser runs, so each call first deletes the folders of processes that have ended.
        /// </summary>
        public static string CreateOwnFolder()
        {
            DeleteFoldersOfEndedProcesses();

            return Path.Combine(Root, OwnFolderPrefix + Environment.ProcessId);
        }

        private static string GetHostName()
        {
            var hostFolder = Path.GetDirectoryName(typeof(Util).Assembly.Location);

            return string.IsNullOrEmpty(hostFolder) ? "LINQPad" : new DirectoryInfo(hostFolder).Name;
        }

        private static void DeleteFoldersOfEndedProcesses()
        {
            try
            {
                foreach (var folder in Directory.GetDirectories(Root, OwnFolderPrefix + "*"))
                {
                    var processId = Path.GetFileName(folder).Substring(OwnFolderPrefix.Length);

                    if (int.TryParse(processId, out var id) && !IsRunning(id))
                    {
                        Directory.Delete(folder, recursive: true);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // A browser that is still closing holds its files. The next call tries again.
            }
        }

        private static bool IsRunning(int processId)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }
}
