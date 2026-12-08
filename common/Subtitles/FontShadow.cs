using OpenTK;
using OpenTK.Graphics;
using SkiaSharp;

namespace StorybrewCommon.Subtitles
{
    public class FontShadow : FontEffect
    {
        public int Thickness = 1;
        public Color4 Color = new Color4(0, 0, 0, 100);

        public bool Overlay => false;
        public Vector2 Measure() => new Vector2(Thickness * 2);

        public void Draw(SKBitmap bitmap, SKCanvas textCanvas, FontRenderer font, string text, float x, float y)
        {
            if (Thickness < 1)
                return;

            using (var paint = new SKPaint { Color = new SKColor((uint)Color.ToArgb()), IsAntialias = true })
                for (var i = 1; i <= Thickness; i++)
                    font.Draw(textCanvas, paint, text, x + i, y + i);
        }
    }
}
