#if WINDOWS
using BrewLib.Util;
using System.Windows.Forms;

namespace StorybrewEditor.Util
{
    /// <summary>
    /// The Windows clipboard, must be used from an STA thread.
    /// </summary>
    public class WinFormsClipboard : ClipboardBackend
    {
        public bool SetText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                Misc.WithRetries(() => Clipboard.Clear(), 500, false);
                return true;
            }
            return Misc.WithRetries(() =>
            {
                Clipboard.SetText(text, TextDataFormat.UnicodeText);
                return true;
            }, 500, false);
        }

        public string GetText()
            => Misc.WithRetries(() => Clipboard.GetText(TextDataFormat.UnicodeText), 500, false);
    }
}
#endif
