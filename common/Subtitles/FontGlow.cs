using Brewlib.Util;
using OpenTK;
using OpenTK.Graphics;
using SkiaSharp;

namespace StorybrewCommon.Subtitles
{
    public class FontGlow : FontEffect
    {
        private double[,] kernel;

        private int radius = 6;
        public int Radius
        {
            get { return radius; }
            set
            {
                if (radius == value) return;
                radius = value;
                kernel = null;
            }
        }

        private double power = 0;
        public double Power
        {
            get { return power; }
            set
            {
                if (power == value) return;
                power = value;
                kernel = null;
            }
        }

        public Color4 Color = new Color4(255, 255, 255, 100);

        public bool Overlay => false;
        public Vector2 Measure() => new Vector2(Radius * 2);

        public void Draw(SKBitmap bitmap, SKCanvas textCanvas, FontRenderer font, string text, float x, float y)
        {
            if (Radius < 1)
                return;

            using (var blurSource = BitmapHelper.CreateDrawable(bitmap.Width, bitmap.Height))
            {
                using (var paint = new SKPaint { Color = SKColors.White, IsAntialias = true })
                using (var canvas = new SKCanvas(blurSource))
                    font.Draw(canvas, paint, text, x, y);

                if (kernel == null)
                {
                    var radius = Math.Min(Radius, 24);
                    var power = Power >= 1 ? Power : Radius * 0.5;
                    kernel = BitmapHelper.CalculateGaussianKernel(radius, power);
                }

                using (var blurredBitmap = BitmapHelper.ConvoluteAlpha(blurSource, kernel, System.Drawing.Color.FromArgb(Color.ToArgb())))
                    textCanvas.DrawBitmap(blurredBitmap.Bitmap, 0, 0);
            }
        }
    }
}
