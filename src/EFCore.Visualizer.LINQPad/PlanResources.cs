using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using IQueryableObjectSource;

namespace ExecutionPlanVisualizer
{
    /// <summary>
    /// The files this DLL carries: the page templates of EFCore.Visualizer.Core, and the images of the control.
    /// </summary>
    internal static class PlanResources
    {
        private const string TemplatesPrefix = "Resources/";

        private static readonly Assembly Assembly = typeof(PlanResources).Assembly;
        private static readonly object UnpackLock = new object();
        private static bool unpacked;

        /// <summary>Folder for everything the visualizer writes: the templates and the browser's data.</summary>
        public static string DataFolder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LINQPadQueryVisualizer");

        /// <summary>
        /// Unpacks the templates to disk, where the plan pages link to them, and points
        /// <see cref="QueryPlanHelper"/> at them. Each version has its own folder, so scripts that use different
        /// versions at the same time don't overwrite each other's templates.
        /// </summary>
        public static void UnpackTemplates()
        {
            lock (UnpackLock)
            {
                if (unpacked)
                {
                    return;
                }

                var templatesFolder = Path.Combine(DataFolder, Assembly.GetName().Version.ToString(), "Resources");

                foreach (var name in Assembly.GetManifestResourceNames())
                {
                    if (name.StartsWith(TemplatesPrefix, StringComparison.Ordinal))
                    {
                        Unpack(name, Path.Combine(templatesFolder, name.Substring(TemplatesPrefix.Length)));
                    }
                }

                QueryPlanHelper.ResourcesLocation = templatesFolder;
                unpacked = true;
            }
        }

        public static Image LoadImage(string fileName)
        {
            using var stream = Assembly.GetManifestResourceStream("Images/" + fileName);

            // A copy: an Image made from a stream needs the stream for as long as it lives.
            using var image = Image.FromStream(stream);
            return new Bitmap(image);
        }

        private static void Unpack(string resourceName, string file)
        {
            using var resource = Assembly.GetManifestResourceStream(resourceName);

            // Already unpacked by an earlier run. The length is compared so that a rebuilt DLL of the same version
            // replaces the files it changed.
            var existing = new FileInfo(file);
            if (existing.Exists && existing.Length == resource.Length)
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(file));

            // Written under another name and then moved, so that a script that runs at the same time never reads
            // half a file.
            var partFile = file + "." + Path.GetRandomFileName();
            try
            {
                using (var output = new FileStream(partFile, FileMode.CreateNew, FileAccess.Write))
                {
                    resource.CopyTo(output);
                }

                File.Move(partFile, file, overwrite: true);
            }
            catch (IOException) when (File.Exists(file))
            {
                // Another script unpacked the same file at the same moment.
                File.Delete(partFile);
            }
        }
    }
}
