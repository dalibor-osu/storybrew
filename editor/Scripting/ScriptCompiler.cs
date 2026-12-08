using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace StorybrewEditor.Scripting
{
    public class ScriptCompiler
    {
        // Roslyn keeps what it decodes from a referenced assembly with its MetadataReference:
        // reusing them makes recompiling scripts several times faster. A file that changes gets a new reference.
        private static readonly ConcurrentDictionary<string, (DateTime LastWriteTime, long Length, MetadataReference Reference)> referenceCache = new();

        private static MetadataReference getReference(string path)
        {
            var file = new FileInfo(path);
            if (!file.Exists)
                return null;

            var lastWriteTime = file.LastWriteTimeUtc;
            var length = file.Length;
            if (referenceCache.TryGetValue(path, out var cached) && cached.LastWriteTime == lastWriteTime && cached.Length == length)
                return cached.Reference;

            var reference = MetadataReference.CreateFromFile(path);
            referenceCache[path] = (lastWriteTime, length, reference);
            return reference;
        }

        /// <summary>
        /// Compiles a small script in memory, so the compiler is loaded and ready when the first project opens.
        /// </summary>
        public static void WarmUp(IEnumerable<string> referencedAssemblies)
        {
            try
            {
                var stopwatch = Stopwatch.StartNew();
                var references = referencedAssemblies.Select(getReference).Where(r => r != null).ToList();
                var syntaxTree = SyntaxFactory.ParseSyntaxTree("using StorybrewCommon.Scripting; public class WarmUp : StoryboardObjectGenerator { public override void Generate() { GetLayer(\"\").CreateSprite(\"\"); } }");
                var compilation = CSharpCompilation.Create("WarmUp", [syntaxTree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
                using (var stream = new MemoryStream())
                    compilation.Emit(stream);
                Trace.WriteLine($"Script compiler warmed up in {stopwatch.ElapsedMilliseconds}ms");
            }
            catch (Exception e)
            {
                Trace.WriteLine($"Script compiler warm up failed: {e.Message}");
            }
        }

        public static void Compile(string[] sourcePaths, string outputPath, IEnumerable<string> referencedAssemblies)
        {
            Debug.Print($"{nameof(Scripting)}: Compiling {string.Join(", ", sourcePaths)}");

            var syntaxTrees = sourcePaths.Select(path => SyntaxFactory.ParseSyntaxTree(File.ReadAllText(path), path: path)).ToArray();
            var references = new List<MetadataReference>();

            foreach (var assembly in referencedAssemblies)
            {
                var reference = getReference(assembly);
                if (reference != null)
                    references.Add(reference);
            }

            var compilation = CSharpCompilation.Create(
                assemblyName: Path.GetFileNameWithoutExtension(outputPath),
                syntaxTrees: syntaxTrees,
                references: references,
                options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            EmitResult result;
            using (var stream = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
                result = compilation.Emit(stream);

            if (!result.Success)
            {
                var diagnostics = result.Diagnostics
                    .Where(diag => diag.Severity == DiagnosticSeverity.Error);

                var sourceLines = new Dictionary<string, string[]>();
                foreach (var sourcePath in sourcePaths)
                {
                    try
                    {
                        sourceLines[Path.GetFullPath(sourcePath)] = File.ReadAllText(sourcePath).Split('\n');
                    }
                    catch { }
                }

                var message = new StringBuilder("Compilation error\n\n");
                foreach (var diagnostic in diagnostics)
                {
                    if (diagnostic.Location == Location.None)
                    {
                        message.AppendLine($"{diagnostic.Id}: {diagnostic.GetMessage()}");
                        continue;
                    }

                    var lineSpan = diagnostic.Location.GetLineSpan();
                    var filePath = lineSpan.Path;
                    var linePosition = lineSpan.StartLinePosition.Line + 1;
                    try
                    {
                        var lineContent = sourceLines.ContainsKey(filePath) ? sourceLines[filePath].ElementAtOrDefault(linePosition - 1) : string.Empty;

                        message.AppendLine($"{filePath}, line {linePosition}: {diagnostic.GetMessage()}");
                        if (!string.IsNullOrWhiteSpace(lineContent))
                        {
                            message.AppendLine(lineContent);
                        }
                    }
                    catch { }
                }

                throw new ScriptCompilationException(message.ToString());
            }
        }
    }
}
