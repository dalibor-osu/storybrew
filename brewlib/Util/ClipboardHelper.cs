using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace BrewLib.Util
{
    public interface ClipboardBackend
    {
        /// <summary>
        /// Returns false if the clipboard couldn't be set.
        /// </summary>
        bool SetText(string text);

        /// <summary>
        /// Returns null if the clipboard couldn't be read.
        /// </summary>
        string GetText();
    }

    /// <summary>
    /// Text clipboard. Copies are also kept in memory, so copying and pasting inside the application
    /// works even when the system clipboard can't be reached.
    /// </summary>
    public static class ClipboardHelper
    {
        private static string localText;

        /// <summary>
        /// The system clipboard, set by the application.
        /// Defaults to the command line tools of the current platform (wl-copy, xclip, xsel or pbcopy).
        /// </summary>
        public static ClipboardBackend Backend { get; set; } = CommandLineClipboard.FindDefault();

        public static void SetText(string text)
        {
            localText = text;
            try
            {
                if (Backend != null && !Backend.SetText(text))
                    Trace.WriteLine("Failed to set the system clipboard");
            }
            catch (Exception e)
            {
                Trace.WriteLine($"Failed to set the system clipboard: {e.Message}");
            }
        }

        public static string GetText()
        {
            try
            {
                var text = Backend?.GetText();
                if (text != null)
                    return text;
            }
            catch (Exception e)
            {
                Trace.WriteLine($"Failed to read the system clipboard: {e.Message}");
            }
            return localText;
        }

        /// <summary>
        /// Copies binary data as text, tagged with a format name.
        /// </summary>
        public static void SetData(string format, byte[] data)
            => SetText($"{format}:{Convert.ToBase64String(data)}");

        /// <summary>
        /// Returns data copied with <see cref="SetData"/> with the same format, or null.
        /// </summary>
        public static byte[] GetData(string format)
        {
            var text = GetText();
            var prefix = format + ":";
            if (text == null || !text.StartsWith(prefix, StringComparison.Ordinal))
                return null;

            try
            {
                return Convert.FromBase64String(text.Substring(prefix.Length).Trim());
            }
            catch (FormatException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Reaches the system clipboard through command line tools.
    /// </summary>
    public class CommandLineClipboard : ClipboardBackend
    {
        private readonly string copyCommand;
        private readonly string copyArguments;
        private readonly string pasteCommand;
        private readonly string pasteArguments;

        public CommandLineClipboard(string copyCommand, string copyArguments, string pasteCommand, string pasteArguments)
        {
            this.copyCommand = copyCommand;
            this.copyArguments = copyArguments;
            this.pasteCommand = pasteCommand;
            this.pasteArguments = pasteArguments;
        }

        public static CommandLineClipboard FindDefault()
        {
            if (OperatingSystem.IsMacOS())
                return new CommandLineClipboard("pbcopy", "", "pbpaste", "");

            if (!OperatingSystem.IsLinux() && !OperatingSystem.IsFreeBSD())
                return null;

            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) && isOnPath("wl-copy") && isOnPath("wl-paste"))
                return new CommandLineClipboard("wl-copy", "", "wl-paste", "--no-newline");
            if (isOnPath("xclip"))
                return new CommandLineClipboard("xclip", "-selection clipboard -in", "xclip", "-selection clipboard -out");
            if (isOnPath("xsel"))
                return new CommandLineClipboard("xsel", "--clipboard --input", "xsel", "--clipboard --output");

            Trace.WriteLine("No clipboard tool found (wl-clipboard, xclip or xsel), the clipboard only works inside the application");
            return null;
        }

        public bool SetText(string text)
        {
            using (var process = Process.Start(new ProcessStartInfo(copyCommand, copyArguments)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                StandardInputEncoding = new UTF8Encoding(false),
            }))
            {
                process.StandardInput.Write(text ?? string.Empty);
                process.StandardInput.Close();
                // xclip and wl-copy keep running in the background to serve the clipboard
                return !process.WaitForExit(500) || process.ExitCode == 0;
            }
        }

        public string GetText()
        {
            using (var process = Process.Start(new ProcessStartInfo(pasteCommand, pasteArguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            }))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                if (!process.WaitForExit(1000))
                {
                    try { process.Kill(); } catch { }
                    return null;
                }
                return process.ExitCode == 0 ? output.Result : null;
            }
        }

        private static bool isOnPath(string command)
            => (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Any(directory => File.Exists(Path.Combine(directory, command)));
    }
}
