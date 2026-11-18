using System;
using System.Data.Common;
using System.Diagnostics;
using System.IO;

namespace ExecutionPlanVisualizer
{
    /// <summary>
    /// Opens a plan in SQL Server Management Studio together with the query's server and database, so that
    /// Management Studio is connected to them when the plan opens.
    /// </summary>
    internal static class ManagementStudio
    {
        /// <summary>True when <paramref name="application"/>, the path of the app that opens plan files, is Management Studio.</summary>
        public static bool Is(string application) =>
            string.Equals(Path.GetFileName(application), "ssms.exe", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Starts Management Studio with <paramref name="planFile"/> and the connection switches of its command
        /// line. A password is never passed: Management Studio has no switch for one, and asks for it.
        /// </summary>
        public static void Open(string application, string planFile, DbConnection connection)
        {
            var startInfo = new ProcessStartInfo(application) { UseShellExecute = false };
            var arguments = startInfo.ArgumentList;

            arguments.Add(planFile);

            if (!string.IsNullOrEmpty(connection.DataSource))
            {
                arguments.Add("-S");
                arguments.Add(connection.DataSource);

                if (!string.IsNullOrEmpty(connection.Database))
                {
                    arguments.Add("-d");
                    arguments.Add(connection.Database);
                }

                AddConnectionSettings(startInfo, connection, FileVersionInfo.GetVersionInfo(application).FileMajorPart);
            }

            arguments.Add("-nosplash");

            using var process = Process.Start(startInfo);
        }

        private static void AddConnectionSettings(ProcessStartInfo startInfo, DbConnection connection, int version)
        {
            var arguments = startInfo.ArgumentList;
            var settings = new DbConnectionStringBuilder { ConnectionString = connection.ConnectionString };

            var user = GetSetting(settings, "User ID", "UID", "User");

            if (!string.IsNullOrEmpty(user))
            {
                arguments.Add("-U");
                arguments.Add(user);
            }
            else if (version < 21)
            {
                // Windows authentication. From version 21 on it is what Management Studio uses without -U.
                arguments.Add("-E");
            }

            // Management Studio 20 and later encrypt the connection unless told otherwise, and know these switches.
            if (version >= 20)
            {
                var encrypt = GetSetting(settings, "Encrypt");

                if (IsOneOf(encrypt, "false", "no", "optional"))
                {
                    arguments.Add("-N");
                    arguments.Add("Optional");
                }
                else if (IsOneOf(encrypt, "strict"))
                {
                    arguments.Add("-N");
                    arguments.Add("Strict");
                }

                if (IsOneOf(GetSetting(settings, "Trust Server Certificate", "TrustServerCertificate"), "true", "yes"))
                {
                    arguments.Add("-C");
                }
            }
        }

        /// <summary>The value of the first of <paramref name="names"/> that the connection string has: its keywords have synonyms.</summary>
        private static string GetSetting(DbConnectionStringBuilder settings, params string[] names)
        {
            foreach (var name in names)
            {
                if (settings.TryGetValue(name, out var value))
                {
                    return value?.ToString();
                }
            }

            return null;
        }

        private static bool IsOneOf(string value, params string[] candidates) =>
            value != null && Array.Exists(candidates, candidate => string.Equals(value.Trim(), candidate, StringComparison.OrdinalIgnoreCase));
    }
}
