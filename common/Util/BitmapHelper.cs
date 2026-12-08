using SkiaSharp;
using System.Drawing;

namespace StorybrewCommon.Util
{
    /// <summary>
    /// Image processing on 32 bits BGRA bitmaps with straight alpha.
    /// Script bitmaps (<see cref="Scripting.Bitmap"/>) convert to SKBitmap implicitly.
    /// </summary>
    public static class BitmapHelper
    {
        public static PinnedBitmap Blur(SKBitmap source, int radius, double power)
            => new PinnedBitmap(Brewlib.Util.BitmapHelper.Blur(source, radius, power));

        public static double[,] CalculateGaussianKernel(int radius, double weight)
            => Brewlib.Util.BitmapHelper.CalculateGaussianKernel(radius, weight);

        public static PinnedBitmap Convolute(SKBitmap source, double[,] kernel)
            => new PinnedBitmap(Brewlib.Util.BitmapHelper.Convolute(source, kernel));

        public static PinnedBitmap ConvoluteAlpha(SKBitmap source, double[,] kernel, Color color)
            => new PinnedBitmap(Brewlib.Util.BitmapHelper.ConvoluteAlpha(source, kernel, color));

        public static Rectangle? FindTransparencyBounds(SKBitmap source)
            => Brewlib.Util.BitmapHelper.FindTransparencyBounds(source);

        /// <summary>
        /// A bitmap backed by an array of 0xAARRGGBB pixels.
        /// </summary>
        public class PinnedBitmap : IDisposable
        {
            private readonly Brewlib.Util.BitmapHelper.PinnedBitmap pinnedBitmap;

            public SKBitmap Bitmap => pinnedBitmap.Bitmap;
            public int[] Data => pinnedBitmap.Data;

            public PinnedBitmap(int width, int height)
                : this(new Brewlib.Util.BitmapHelper.PinnedBitmap(width, height))
            {
            }

            internal PinnedBitmap(Brewlib.Util.BitmapHelper.PinnedBitmap pinnedBitmap)
            {
                this.pinnedBitmap = pinnedBitmap;
            }

            public static PinnedBitmap FromBitmap(SKBitmap bitmap)
                => new PinnedBitmap(Brewlib.Util.BitmapHelper.PinnedBitmap.FromBitmap(bitmap));

            public void Dispose()
                => pinnedBitmap.Dispose();
        }
    }
}
