using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace StorybrewEditor.Util
{
    /// <summary>
    /// Native message boxes and file pickers.
    /// The Windows build uses WinForms; other platforms use zenity or kdialog when one is installed.
    /// Filters use the WinForms format: "Description|*.a;*.b|Other description|*.c".
    /// Pickers block and return null when cancelled.
    /// </summary>
    public static class PlatformDialogs
    {
#if !WINDOWS
        private static readonly Lazy<string> dialogTool = new Lazy<string>(() =>
        {
            foreach (var tool in new[] { "zenity", "kdialog" })
                if (findOnPath(tool) != null)
                {
                    Trace.WriteLine($"Using {tool} for dialogs");
                    return tool;
                }
            Trace.WriteLine("Neither zenity nor kdialog were found, native dialogs aren't available");
            return null;
        });
#endif

        /// <summary>
        /// False when no dialog tool is installed: pickers will always return null.
        /// </summary>
        public static bool CanShowDialogs
#if WINDOWS
            => true;
#else
            => dialogTool.Value != null;
#endif

        /// <summary>
        /// Tells how to make native dialogs available, for when <see cref="CanShowDialogs"/> is false.
        /// </summary>
        public const string MissingDialogToolMessage = "File dialogs need zenity or kdialog to be installed.";

        public static void ShowMessage(string message, string title)
        {
            Trace.WriteLine($"{title}: {message}");
#if WINDOWS
            System.Windows.Forms.MessageBox.Show(message, title);
#else
            switch (dialogTool.Value)
            {
                case "zenity": run("zenity", "--info", "--no-markup", "--title", title, "--text", message); break;
                case "kdialog": run("kdialog", "--title", title, "--msgbox", message); break;
                default: Console.Error.WriteLine($"{title}: {message}"); break;
            }
#endif
        }

        /// <summary>
        /// Returns true if the user accepted.
        /// </summary>
        public static bool ShowOkCancel(string message, string title)
        {
            Trace.WriteLine($"{title}: {message}");
#if WINDOWS
            return System.Windows.Forms.MessageBox.Show(message, title, System.Windows.Forms.MessageBoxButtons.OKCancel) == System.Windows.Forms.DialogResult.OK;
#else
            switch (dialogTool.Value)
            {
                case "zenity": return run("zenity", "--question", "--no-markup", "--title", title, "--text", message, "--ok-label", "Ok", "--cancel-label", "Cancel").ExitCode == 0;
                case "kdialog": return run("kdialog", "--title", title, "--yesno", message, "--yes-label", "Ok", "--no-label", "Cancel").ExitCode == 0;
                default:
                    Console.Error.WriteLine($"{title}: {message}");
                    return false;
            }
#endif
        }

        public static string PickFolder(IntPtr owner, string description, string initialValue)
        {
#if WINDOWS
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog()
            {
                Description = description,
                ShowNewFolderButton = true,
                SelectedPath = initialValue,
            })
                return dialog.ShowDialog(new Win32Window(owner)) == System.Windows.Forms.DialogResult.OK ? dialog.SelectedPath : null;
#else
            var startFolder = Directory.Exists(initialValue) ? Path.GetFullPath(initialValue) : null;
            switch (dialogTool.Value)
            {
                case "zenity":
                    return runPicker("zenity", withStart(new List<string> { "--file-selection", "--directory", "--title", titleOr(description, "Select a folder") }, startFolder, true));
                case "kdialog":
                    return runPicker("kdialog", "--title", titleOr(description, "Select a folder"), "--getexistingdirectory", startFolder ?? homeFolder);
                default: return null;
            }
#endif
        }

        public static string PickFile(IntPtr owner, string description, string initialValue, string initialDirectory, string filter)
        {
#if WINDOWS
            using (var dialog = new System.Windows.Forms.OpenFileDialog()
            {
                Title = description,
                RestoreDirectory = true,
                ShowHelp = false,
                FileName = initialValue,
                Filter = filter,
                InitialDirectory = initialDirectory != null ? Path.GetFullPath(initialDirectory) : string.Empty,
            })
                return dialog.ShowDialog(new Win32Window(owner)) == System.Windows.Forms.DialogResult.OK ? dialog.FileName : null;
#else
            var start = getStartPath(initialValue, initialDirectory);
            switch (dialogTool.Value)
            {
                case "zenity":
                    {
                        var arguments = withStart(new List<string> { "--file-selection", "--title", titleOr(description, "Select a file") }, start, Directory.Exists(start));
                        arguments.AddRange(toZenityFilters(filter));
                        return runPicker("zenity", arguments);
                    }
                case "kdialog":
                    return runPicker("kdialog", "--title", titleOr(description, "Select a file"), "--getopenfilename", start ?? homeFolder, toKdialogFilter(filter));
                default: return null;
            }
#endif
        }

        public static string PickSaveLocation(IntPtr owner, string description, string initialValue, string extension, string filter)
        {
#if WINDOWS
            using (var dialog = new System.Windows.Forms.SaveFileDialog()
            {
                Title = description,
                RestoreDirectory = true,
                ShowHelp = false,
                FileName = initialValue,
                OverwritePrompt = true,
                DefaultExt = extension,
                Filter = filter,
            })
                return dialog.ShowDialog(new Win32Window(owner)) == System.Windows.Forms.DialogResult.OK ? dialog.FileName : null;
#else
            var start = string.IsNullOrEmpty(initialValue) ? null : Path.GetFullPath(initialValue);
            string path;
            switch (dialogTool.Value)
            {
                case "zenity":
                    {
                        var arguments = withStart(new List<string> { "--file-selection", "--save", "--title", titleOr(description, "Select a location") }, start, false);
                        arguments.AddRange(toZenityFilters(filter));
                        path = runPicker("zenity", arguments);
                        break;
                    }
                case "kdialog":
                    path = runPicker("kdialog", "--title", titleOr(description, "Select a location"), "--getsavefilename", start ?? homeFolder, toKdialogFilter(filter));
                    break;
                default: return null;
            }

            if (path != null && !string.IsNullOrEmpty(extension) && string.IsNullOrEmpty(Path.GetExtension(path)))
                path += extension.StartsWith(".") ? extension : "." + extension;
            return path;
#endif
        }

#if WINDOWS
        private class Win32Window : System.Windows.Forms.IWin32Window
        {
            public IntPtr Handle { get; }
            public Win32Window(IntPtr handle) => Handle = handle;
        }
#else
        private static string homeFolder => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        private static string titleOr(string title, string defaultTitle)
            => string.IsNullOrWhiteSpace(title) ? defaultTitle : title;

        private static string getStartPath(string initialValue, string initialDirectory)
        {
            var directory = !string.IsNullOrEmpty(initialDirectory) && Directory.Exists(initialDirectory) ? Path.GetFullPath(initialDirectory) : null;
            if (!string.IsNullOrEmpty(initialValue))
                return directory != null ? Path.Combine(directory, initialValue) : Path.GetFullPath(initialValue);
            return directory;
        }

        /// <summary>
        /// zenity opens a folder when the path ends with a separator.
        /// </summary>
        private static List<string> withStart(List<string> arguments, string start, bool isFolder)
        {
            if (!string.IsNullOrEmpty(start))
            {
                arguments.Add("--filename");
                arguments.Add(isFolder ? start.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar : start);
            }
            return arguments;
        }

        private static IEnumerable<(string Description, string[] Patterns)> parseFilter(string filter)
        {
            if (string.IsNullOrEmpty(filter))
                yield break;

            var parts = filter.Split('|');
            for (var i = 0; i + 1 < parts.Length; i += 2)
                yield return (parts[i].Trim(), parts[i + 1].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        private static IEnumerable<string> toZenityFilters(string filter)
        {
            foreach (var (description, patterns) in parseFilter(filter))
                yield return $"--file-filter={description.Replace("|", " ")} | {string.Join(" ", patterns)}";
        }

        private static string toKdialogFilter(string filter)
            => string.Join("\n", parseFilter(filter).Select(f => $"{string.Join(" ", f.Patterns)}|{f.Description}"));

        private static string runPicker(string tool, params string[] arguments)
            => runPicker(tool, (IEnumerable<string>)arguments);

        private static string runPicker(string tool, IEnumerable<string> arguments)
        {
            var result = run(tool, arguments.ToArray());
            if (result.ExitCode != 0)
                return null;

            var path = result.Output.TrimEnd('\r', '\n');
            return string.IsNullOrEmpty(path) ? null : path;
        }

        private static (int ExitCode, string Output) run(string tool, params string[] arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo(tool)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                foreach (var argument in arguments.Where(a => a != null))
                    startInfo.ArgumentList.Add(argument);

                using (var process = Process.Start(startInfo))
                {
                    var error = process.StandardError.ReadToEndAsync();
                    var output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();

                    var errorText = error.Result;
                    if (process.ExitCode > 1 && !string.IsNullOrWhiteSpace(errorText))
                        Trace.WriteLine($"{tool} failed ({process.ExitCode}): {errorText}");

                    return (process.ExitCode, output);
                }
            }
            catch (Exception e)
            {
                Trace.WriteLine($"Failed to run {tool}: {e.Message}");
                return (-1, string.Empty);
            }
        }

        private static string findOnPath(string command)
            => (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Select(directory => Path.Combine(directory, command))
                .FirstOrDefault(File.Exists);
#endif
    }
}
