using BrewLib.Graphics.Text;
using OpenTK;
using SkiaSharp;

namespace StorybrewCommon.Subtitles
{
    /// <summary>
    /// Measures and draws text the way font textures are laid out:
    /// lines are centred horizontally on x, and y is the top of the first line.
    /// </summary>
    public class FontRenderer : IDisposable
    {
        public SKFont Font { get; }
        public FontStyle Style { get; }
        public float LineSpacing => Font.Spacing;

        public FontRenderer(SKTypeface typeface, float pixelSize, FontStyle style)
        {
            Style = style;
            Font = TextGenerator.CreateFont(typeface, pixelSize);

            // Styles the typeface doesn't have are synthesized
            if ((style & FontStyle.Bold) != 0 && !typeface.IsBold)
                Font.Embolden = true;
            if ((style & FontStyle.Italic) != 0 && !typeface.IsItalic)
                Font.SkewX = -0.25f;
        }

        public static string[] SplitLines(string text)
            => text.Replace("\r\n", "\n").Split('\n');

        /// <summary>
        /// Width of the widest line (trailing spaces included), and height of all the lines.
        /// </summary>
        public Vector2 Measure(string text)
        {
            var lines = SplitLines(text);
            var width = 0f;
            foreach (var line in lines)
                width = Math.Max(width, TextGenerator.MeasureLine(Font, line));
            return new Vector2(width, LineSpacing * lines.Length);
        }

        public void Draw(SKCanvas canvas, SKPaint paint, string text, float x, float y)
        {
            Font.GetFontMetrics(out var metrics);

            var lines = SplitLines(text);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var lineWidth = TextGenerator.MeasureLine(Font, line);
                var left = x - lineWidth * 0.5f;
                var baseline = y + i * LineSpacing - metrics.Ascent;

                TextGenerator.DrawLine(canvas, Font, paint, line, left, baseline);

                if ((Style & FontStyle.Underline) != 0)
                    drawDecoration(canvas, paint, left, lineWidth, baseline + (metrics.UnderlinePosition ?? metrics.Descent * 0.5f), metrics.UnderlineThickness ?? Font.Size / 14);
                if ((Style & FontStyle.Strikeout) != 0)
                    drawDecoration(canvas, paint, left, lineWidth, baseline + (metrics.StrikeoutPosition ?? metrics.Ascent * 0.3f), metrics.StrikeoutThickness ?? Font.Size / 14);
            }
        }

        private static void drawDecoration(SKCanvas canvas, SKPaint paint, float left, float width, float top, float thickness)
        {
            var style = paint.Style;
            paint.Style = SKPaintStyle.Fill;
            canvas.DrawRect(left, top, width, Math.Max(1, thickness), paint);
            paint.Style = style;
        }

        public void Dispose()
            => Font.Dispose();
    }
}
