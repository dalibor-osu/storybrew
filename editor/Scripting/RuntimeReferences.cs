using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

namespace StorybrewEditor.Scripting
{
    /// <summary>
    /// Locates the .NET assemblies scripts are compiled against.
    /// </summary>
    public static class RuntimeReferences
    {
        private static readonly Lazy<(string Directory, bool IsReferencePack)> location = new Lazy<(string, bool)>(findLocation);

        /// <summary>
        /// The folder the .NET assemblies are taken from:
        /// the matching reference pack when one is installed, the running runtime's folder otherwise.
        /// </summary>
        public static string Directory => location.Value.Directory;

        /// <summary>
        /// False when no reference pack was found and the runtime's own assemblies are used instead.
        /// </summary>
        public static bool IsReferencePack => location.Value.IsReferencePack;

        public static IEnumerable<string> GetAssemblyPaths()
            => System.IO.Directory.GetFiles(Directory, "*.dll")
                .Where(path => !Path.GetFileName(path).EndsWith(".Native.dll", StringComparison.OrdinalIgnoreCase))
                .Where(isManagedAssembly);

        private static (string, bool) findLocation()
        {
            var runtimeDirectory = Path.GetFullPath(RuntimeEnvironment.GetRuntimeDirectory());
            var referenceDirectory = findReferencePack(runtimeDirectory, Environment.Version);
            if (referenceDirectory != null)
            {
                Trace.WriteLine($"Compiling scripts against reference pack {referenceDirectory}");
                return (referenceDirectory, true);
            }

            Trace.WriteLine($"No .NET {Environment.Version.Major}.{Environment.Version.Minor} reference pack found, compiling scripts against the runtime at {runtimeDirectory}");
            return (runtimeDirectory, false);
        }

        /// <summary>
        /// Finds packs/Microsoft.NETCore.App.Ref/{version}/ref/net{major}.{minor} next to the running runtime,
        /// preferring the runtime's exact version, then the most recent one for the same major.minor.
        /// </summary>
        private static string findReferencePack(string runtimeDirectory, Version runtimeVersion)
        {
            try
            {
                // {dotnet}/shared/Microsoft.NETCore.App/{version}/ => {dotnet}/packs/Microsoft.NETCore.App.Ref
                var runtimeFolder = new DirectoryInfo(runtimeDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var dotnetRoot = runtimeFolder.Parent?.Parent?.Parent?.FullName;
                if (dotnetRoot == null)
                    return null;

                var packsFolder = Path.Combine(dotnetRoot, "packs", "Microsoft.NETCore.App.Ref");
                if (!System.IO.Directory.Exists(packsFolder))
                    return null;

                var targetFramework = $"net{runtimeVersion.Major}.{runtimeVersion.Minor}";
                var runtimeVersionName = runtimeFolder.Name;

                var candidates = System.IO.Directory.GetDirectories(packsFolder)
                    .Select(path => (Path: path, Name: Path.GetFileName(path)))
                    .Where(c => Version.TryParse(c.Name.Split('-')[0], out var version) && version.Major == runtimeVersion.Major && version.Minor == runtimeVersion.Minor)
                    .OrderByDescending(c => c.Name == runtimeVersionName)
                    .ThenByDescending(c => Version.Parse(c.Name.Split('-')[0]))
                    .ThenByDescending(c => !c.Name.Contains('-'))
                    .Select(c => Path.Combine(c.Path, "ref", targetFramework));

                return candidates.FirstOrDefault(System.IO.Directory.Exists);
            }
            catch (Exception e)
            {
                Trace.WriteLine($"Failed to look for a reference pack: {e}");
                return null;
            }
        }

        private static bool isManagedAssembly(string path)
        {
            try
            {
                using (var stream = File.OpenRead(path))
                using (var reader = new PEReader(stream))
                    return reader.HasMetadata;
            }
            catch
            {
                return false;
            }
        }
    }
}
