using BrewLib.Data;
using BrewLib.Graphics.Textures;
using BrewLib.Util;
using Brewlib.Util;
using OpenTK;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace BrewLib.Graphics.Text
{
    /// <summary>
    /// Rasterizes text with SkiaSharp.
    /// Sizes are in points at 96 dpi, the way GDI+ fonts were sized.
    /// </summary>
    public class TextGenerator : IDisposable
    {
        private const bool debugFont = false;
        private static int debugSeed = 0;

        public const float PointsToPixels = 96f / 72f;

        private static readonly SKColor textColor = new SKColor(255, 255, 255, 255);
        private static readonly SKColor shadowColor = new SKColor(0, 0, 0, 220);

        private Dictionary<string, SKFont> fonts = new Dictionary<string, SKFont>();
        private Dictionary<string, SKTypeface> typefaces = new Dictionary<string, SKTypeface>();
        private LinkedList<string> recentlyUsedFonts = new LinkedList<string>();

        private ResourceContainer resourceContainer;

        public TextGenerator(ResourceContainer resourceContainer)
        {
            this.resourceContainer = resourceContainer;
        }

        /// <summary>
        /// Returns a BGRA bitmap with straight alpha, or null when measureOnly is set.
        /// </summary>
        public SKBitmap CreateBitmap(string text, string fontName, float fontSize, Vector2 maxSize, Vector2 padding, BoxAlignment alignment, StringTrimming trimming, out Vector2 textureSize, bool measureOnly)
        {
            if (string.IsNullOrEmpty(text)) text = " ";

            var font = getFont(fontName, fontSize * PointsToPixels);
            var lines = splitLines(text, font, maxSize.X);
            var lineWidths = lines.Select(line => MeasureLine(font, line)).ToArray();
            var lineSpacing = font.Spacing;

            var measuredWidth = lineWidths.Length > 0 ? lineWidths.Max() : 0;
            var measuredHeight = lineSpacing * lines.Count;

            var width = (int)(measuredWidth + padding.X * 2 + 1);
            var height = (int)(measuredHeight + padding.Y * 2 + 1);

            var offsetX = padding.X;
            var offsetY = padding.Y;

            textureSize = new Vector2(width, height);
            if (measureOnly) return null;

            using (var bitmap = BitmapHelper.CreateDrawable(width, height))
            {
                using (var canvas = new SKCanvas(bitmap))
                using (var textPaint = new SKPaint { Color = textColor, IsAntialias = true })
                using (var shadowPaint = new SKPaint { Color = shadowColor, IsAntialias = true })
                {
                    if (debugFont)
                    {
                        var r = new Random(debugSeed++);
                        canvas.Clear(new SKColor((byte)r.Next(100, 255), (byte)r.Next(100, 255), (byte)r.Next(100, 255)));
                    }

                    font.GetFontMetrics(out var metrics);

                    // Text is laid out in the (offsetX, offsetY, width, height) rectangle like GDI+ did
                    float verticalOffset;
                    switch (alignment & BoxAlignment.Vertical)
                    {
                        case BoxAlignment.Top: verticalOffset = 0; break;
                        case BoxAlignment.Bottom: verticalOffset = height - measuredHeight; break;
                        default: verticalOffset = (height - measuredHeight) * 0.5f; break;
                    }

                    for (var i = 0; i < lines.Count; i++)
                    {
                        float horizontalOffset;
                        switch (alignment & BoxAlignment.Horizontal)
                        {
                            case BoxAlignment.Left: horizontalOffset = 0; break;
                            case BoxAlignment.Right: horizontalOffset = width - lineWidths[i]; break;
                            default: horizontalOffset = (width - lineWidths[i]) * 0.5f; break;
                        }

                        var x = offsetX + horizontalOffset;
                        var baseline = offsetY + verticalOffset + i * lineSpacing - metrics.Ascent;

                        DrawLine(canvas, font, shadowPaint, lines[i], x + 1, baseline + 1);
                        DrawLine(canvas, font, textPaint, lines[i], x, baseline);
                    }
                }
                return BitmapHelper.ToBgraUnpremultiplied(bitmap, out _);
            }
        }

        public Texture2d CreateTexture(string text, string fontName, float fontSize, Vector2 maxSize, Vector2 padding, BoxAlignment alignment, StringTrimming trimming, out Vector2 textureSize)
        {
            using (var bitmap = CreateBitmap(text, fontName, fontSize, maxSize, padding, alignment, trimming, out textureSize, false))
                return Texture2d.Load(bitmap, $"text:{text}@{fontName}:{fontSize}");
        }

        private static List<string> splitLines(string text, SKFont font, float maxWidth)
        {
            var lines = new List<string>();
            foreach (var paragraph in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (maxWidth > 0 && paragraph.Length > 0)
                    lines.AddRange(LineBreaker.Split(paragraph, (int)Math.Ceiling(maxWidth), c => (int)Math.Ceiling(MeasureLine(font, c.ToString()))));
                else lines.Add(paragraph);
            }
            return lines;
        }

        #region Font fallback

        /// <summary>
        /// Measures the advance of a single line of text, using fallback fonts for characters the font doesn't have.
        /// </summary>
        public static float MeasureLine(SKFont font, string text)
        {
            var width = 0f;
            foreach (var (run, runFont) in GetRuns(font, text))
                using (runFont == font ? null : runFont)
                    width += runFont.MeasureText(run);
            return width;
        }

        /// <summary>
        /// Draws a single line of text at a baseline, using fallback fonts for characters the font doesn't have.
        /// </summary>
        public static void DrawLine(SKCanvas canvas, SKFont font, SKPaint paint, string text, float x, float baseline)
        {
            foreach (var (run, runFont) in GetRuns(font, text))
                using (runFont == font ? null : runFont)
                {
                    canvas.DrawText(run, x, baseline, SKTextAlign.Left, runFont, paint);
                    x += runFont.MeasureText(run);
                }
        }

        /// <summary>
        /// Splits text into runs that can each be drawn with a single font.
        /// Fonts other than the one passed in are new instances that must be disposed.
        /// </summary>
        public static IEnumerable<(string Run, SKFont Font)> GetRuns(SKFont font, string text)
        {
            if (string.IsNullOrEmpty(text))
                yield break;

            var typeface = font.Typeface ?? SKTypeface.Default;
            var runStart = 0;
            SKTypeface runTypeface = null;
            for (var i = 0; i < text.Length; i++)
            {
                var length = char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? 2 : 1;
                var codepoint = length == 2 ? char.ConvertToUtf32(text[i], text[i + 1]) : text[i];
                var characterTypeface = char.IsWhiteSpace(text[i]) || typeface.ContainsGlyph(codepoint) ? typeface : getFallbackTypeface(typeface, codepoint);

                if (runTypeface != null && characterTypeface.FamilyName != runTypeface.FamilyName)
                {
                    yield return (text.Substring(runStart, i - runStart), runTypeface == typeface ? font : cloneFont(font, runTypeface));
                    runStart = i;
                }
                if (runTypeface == null || characterTypeface.FamilyName != runTypeface.FamilyName)
                    runTypeface = characterTypeface;
                i += length - 1;
            }
            yield return (text.Substring(runStart), runTypeface == typeface ? font : cloneFont(font, runTypeface));
        }

        private static readonly Dictionary<(string, int), SKTypeface> fallbackTypefaces = new Dictionary<(string, int), SKTypeface>();
        private static SKTypeface getFallbackTypeface(SKTypeface typeface, int codepoint)
        {
            lock (fallbackTypefaces)
            {
                var key = (typeface.FamilyName, codepoint);
                if (!fallbackTypefaces.TryGetValue(key, out var fallback))
                    fallbackTypefaces.Add(key, fallback = SKFontManager.Default.MatchCharacter(typeface.FamilyName, typeface.FontStyle, null, codepoint));
                return fallback ?? typeface;
            }
        }

        private static SKFont cloneFont(SKFont font, SKTypeface typeface)
            => new SKFont(typeface, font.Size, font.ScaleX, font.SkewX)
            {
                Edging = font.Edging,
                Subpixel = font.Subpixel,
                Hinting = font.Hinting,
                Embolden = font.Embolden,
            };

        #endregion

        public static SKFont CreateFont(SKTypeface typeface, float pixelSize)
            => new SKFont(typeface, pixelSize)
            {
                Edging = SKFontEdging.Antialias,
                Subpixel = true,
                Hinting = SKFontHinting.None,
            };

        private SKFont getFont(string name, float pixelSize)
        {
            var identifier = $"{name}|{pixelSize}";

            if (fonts.TryGetValue(identifier, out SKFont font))
            {
                recentlyUsedFonts.Remove(identifier);
                recentlyUsedFonts.AddFirst(identifier);
                return font;
            }
            else recentlyUsedFonts.AddFirst(identifier);

            if (recentlyUsedFonts.Count > 64)
                while (recentlyUsedFonts.Count > 32)
                {
                    var lastFontIdentifier = recentlyUsedFonts.Last.Value;
                    recentlyUsedFonts.RemoveLast();

                    fonts[lastFontIdentifier].Dispose();
                    fonts.Remove(lastFontIdentifier);
                }

            if (!typefaces.TryGetValue(name, out SKTypeface typeface))
            {
                var bytes = resourceContainer.GetBytes(name, ResourceSource.Embedded);
                if (bytes != null)
                {
                    try
                    {
                        using (var data = SKData.CreateCopy(bytes))
                            typeface = SKTypeface.FromData(data);

                        if (typeface != null)
                            Trace.WriteLine($"Loaded font {typeface.FamilyName} for {name}");
                        else Trace.WriteLine($"Failed to load font {name}");
                    }
                    catch (Exception e)
                    {
                        Trace.WriteLine($"Failed to load font {name}: {e.Message}");
                    }
                }
                if (typeface == null)
                {
                    typeface = SKTypeface.FromFamilyName(name) ?? SKTypeface.Default;
                    Trace.WriteLine($"Using font system font {typeface.FamilyName} for {name}");
                }
                typefaces.Add(name, typeface);
            }

            font = CreateFont(typeface, pixelSize);
            fonts.Add(identifier, font);
            return font;
        }

        #region IDisposable Support

        private bool disposedValue = false;
        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    foreach (var entry in fonts)
                        entry.Value.Dispose();
                    foreach (var typeface in typefaces.Values)
                        if (typeface != SKTypeface.Default)
                            typeface.Dispose();
                }
                fonts = null;
                typefaces = null;

                disposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(true);
        }

        #endregion
    }
}
