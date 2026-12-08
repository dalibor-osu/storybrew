using Brewlib.Util;
using SkiaSharp;
using System.Drawing;

namespace StorybrewCommon.Scripting
{
    /// <summary>
    /// An image loaded by a script, with the members scripts used on System.Drawing.Bitmap.
    /// Pixels are 32 bits BGRA with straight alpha; use <see cref="SKBitmap"/> for anything else.
    /// </summary>
    public sealed class Bitmap : IDisposable
    {
        /// <summary>
        /// The underlying SkiaSharp bitmap (BGRA, straight alpha).
        /// </summary>
        public SKBitmap SKBitmap { get; }

        public int Width => SKBitmap.Width;
        public int Height => SKBitmap.Height;
        public Size Size => new Size(Width, Height);

        public Bitmap(SKBitmap bitmap)
        {
            SKBitmap = BitmapHelper.ToBgraUnpremultiplied(bitmap ?? throw new ArgumentNullException(nameof(bitmap)), out var isCopy);
            if (isCopy) bitmap.Dispose();
        }

        public Bitmap(int width, int height)
        {
            SKBitmap = new SKBitmap(BitmapHelper.GetBgraInfo(width, height));
            SKBitmap.Erase(SKColors.Transparent);
        }

        /// <summary>
        /// Loads an image (png, jpg, bmp, gif, webp...).
        /// </summary>
        public static Bitmap FromFile(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException(path);

            var bitmap = BitmapHelper.Load(path) ?? throw new InvalidDataException($"{path} isn't a supported image");
            return new Bitmap(bitmap);
        }

        public Color GetPixel(int x, int y)
        {
            if (x < 0 || x >= Width) throw new ArgumentOutOfRangeException(nameof(x));
            if (y < 0 || y >= Height) throw new ArgumentOutOfRangeException(nameof(y));

            var color = SKBitmap.GetPixel(x, y);
            return Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);
        }

        public void SetPixel(int x, int y, Color color)
        {
            if (x < 0 || x >= Width) throw new ArgumentOutOfRangeException(nameof(x));
            if (y < 0 || y >= Height) throw new ArgumentOutOfRangeException(nameof(y));

            SKBitmap.SetPixel(x, y, new SKColor(color.R, color.G, color.B, color.A));
        }

        /// <summary>
        /// Saves the bitmap as a png file.
        /// </summary>
        public void Save(string path)
            => BitmapHelper.SavePng(SKBitmap, path);

        public static implicit operator SKBitmap(Bitmap bitmap)
            => bitmap?.SKBitmap;

        public void Dispose()
            => SKBitmap.Dispose();
    }
}
