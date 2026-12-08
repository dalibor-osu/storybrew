using OpenTK;
using SkiaSharp;

namespace StorybrewCommon.Subtitles
{
    public interface FontEffect
    {
        bool Overlay { get; }

        Vector2 Measure();

        /// <summary>
        /// Draws the effect on a premultiplied BGRA bitmap.
        /// x is the horizontal centre of the text and y the top of its first line, use <see cref="FontRenderer.Draw"/> to draw text at that position.
        /// </summary>
        void Draw(SKBitmap bitmap, SKCanvas textCanvas, FontRenderer font, string text, float x, float y);
    }
}
