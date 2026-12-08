using SkiaSharp;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

namespace Brewlib.Util
{
    /// <summary>
    /// Bitmaps are handled as 32 bits BGRA (0xAARRGGBB when read as an int) with straight (unpremultiplied) alpha.
    /// </summary>
    public static class BitmapHelper
    {
        public static SKImageInfo GetBgraInfo(int width, int height)
            => new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);

        /// <summary>
        /// Creates an empty premultiplied bitmap, the format SkiaSharp draws into.
        /// Use <see cref="ToBgraUnpremultiplied"/> before reading its pixels as straight alpha.
        /// </summary>
        public static SKBitmap CreateDrawable(int width, int height)
        {
            var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
            bitmap.Erase(SKColors.Transparent);
            return bitmap;
        }

        /// <summary>
        /// Decodes an image, returns null when the data isn't a supported image.
        /// </summary>
        public static SKBitmap Load(Stream stream)
        {
            using (var data = SKData.Create(stream))
            using (var codec = data != null ? SKCodec.Create(data) : null)
            {
                if (codec == null)
                    return null;

                var info = GetBgraInfo(codec.Info.Width, codec.Info.Height);
                var bitmap = new SKBitmap(info);
                var result = codec.GetPixels(info, bitmap.GetPixels());
                if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
                {
                    Trace.WriteLine($"Image could not be decoded: {result}");
                    bitmap.Dispose();
                    return null;
                }
                return bitmap;
            }
        }

        public static SKBitmap Load(string filename)
        {
            using (var stream = File.OpenRead(filename))
                return Load(stream);
        }

        public static void SavePng(SKBitmap bitmap, string filename)
        {
            using (var stream = new FileStream(filename, FileMode.Create, FileAccess.Write))
                if (!bitmap.Encode(stream, SKEncodedImageFormat.Png, 100))
                    throw new IOException($"Failed to encode {filename}");
        }

        /// <summary>
        /// Returns the bitmap itself when it is already BGRA with straight alpha, or a converted copy.
        /// </summary>
        public static SKBitmap ToBgraUnpremultiplied(SKBitmap bitmap, out bool isCopy)
        {
            if (bitmap.ColorType == SKColorType.Bgra8888 && (bitmap.AlphaType == SKAlphaType.Unpremul || bitmap.AlphaType == SKAlphaType.Opaque))
            {
                isCopy = false;
                return bitmap;
            }

            isCopy = true;
            var result = new SKBitmap(GetBgraInfo(bitmap.Width, bitmap.Height));
            using (var pixmap = bitmap.PeekPixels())
                if (!pixmap.ReadPixels(result.Info, result.GetPixels(), result.RowBytes, 0, 0))
                {
                    result.Dispose();
                    throw new InvalidOperationException($"Failed to convert a {bitmap.ColorType}/{bitmap.AlphaType} bitmap");
                }
            return result;
        }

        public static PinnedBitmap Blur(SKBitmap source, int radius, double power)
            => Convolute(source, CalculateGaussianKernel(radius, power));

        public static PinnedBitmap Premultiply(SKBitmap source)
        {
            var result = PinnedBitmap.FromBitmap(source);

            var pixels = source.Width * source.Height;
            for (var index = 0; index < pixels; index++)
            {
                var color = result.Data[index];

                var alpha = ((color >> 24) & 0x000000FF);
                var red = ((color >> 16) & 0x000000FF);
                var green = ((color >> 8) & 0x000000FF);
                var blue = ((color) & 0x000000FF);

                var a = alpha / 255f;
                red = (int)(red * a);
                green = (int)(green * a);
                blue = (int)(blue * a);

                result.Data[index] = (alpha << 24) | (red << 16) | (green << 8) | blue;
            }

            return result;
        }

        public static double[,] CalculateGaussianKernel(int radius, double weight)
        {
            var length = radius * 2 + 1;
            var kernel = new double[length, length];
            var total = 0.0;

            var scale = 1.0 / (2.0 * Math.PI * Math.Pow(weight, 2));
            for (var y = -radius; y <= radius; y++)
                for (var x = -radius; x <= radius; x++)
                {
                    var distance = (x * x + y * y) / (2 * weight * weight);
                    var value = kernel[y + radius, x + radius] = scale * Math.Exp(-distance);
                    total += value;
                }

            for (var y = 0; y < length; y++)
                for (var x = 0; x < length; x++)
                    kernel[y, x] = kernel[y, x] / total;

            return kernel;
        }

        public static PinnedBitmap Convolute(SKBitmap source, double[,] kernel)
        {
            var kernelHeight = kernel.GetUpperBound(0) + 1;
            var kernelWidth = kernel.GetUpperBound(1) + 1;

            if ((kernelWidth % 2) == 0 || (kernelHeight % 2) == 0)
                throw new InvalidOperationException("Invalid kernel size");

            using (var pinnedSource = PinnedBitmap.FromBitmap(source))
            {
                var width = source.Width;
                var height = source.Height;
                var result = new PinnedBitmap(width, height);

                var index = 0;
                var halfKernelWidth = kernelWidth >> 1;
                var halfKernelHeight = kernelHeight >> 1;

                for (var y = 0; y < height; y++)
                    for (var x = 0; x < width; x++)
                    {
                        var a = 0.0;
                        var r = 0.0;
                        var g = 0.0;
                        var b = 0.0;

                        for (var kernelX = -halfKernelWidth; kernelX <= halfKernelWidth; kernelX++)
                        {
                            var pixelX = kernelX + x;
                            if (pixelX < 0)
                                pixelX = 0;
                            else if (pixelX >= width)
                                pixelX = width - 1;

                            for (var kernelY = -halfKernelHeight; kernelY <= halfKernelHeight; kernelY++)
                            {
                                var pixelY = kernelY + y;
                                if (pixelY < 0)
                                    pixelY = 0;
                                else if (pixelY >= height)
                                    pixelY = height - 1;

                                var col = pinnedSource.Data[pixelY * width + pixelX];
                                var k = kernel[kernelY + halfKernelWidth, kernelX + halfKernelHeight];
                                a += ((col >> 24) & 0x000000FF) * k;
                                r += ((col >> 16) & 0x000000FF) * k;
                                g += ((col >> 8) & 0x000000FF) * k;
                                b += ((col) & 0x000000FF) * k;
                            }
                        }

                        var alphaInt = (int)a;
                        var alpha = (byte)((alphaInt > 255) ? 255 : ((alphaInt < 0) ? 0 : alphaInt));
                        if (alpha == 1) alpha = 0;

                        var redInt = (int)r;
                        var red = (byte)((redInt > 255) ? 255 : ((redInt < 0) ? 0 : redInt));

                        var greenInt = (int)g;
                        var green = (byte)((greenInt > 255) ? 255 : ((greenInt < 0) ? 0 : greenInt));

                        var blueInt = (int)b;
                        var blue = (byte)((blueInt > 255) ? 255 : ((blueInt < 0) ? 0 : blueInt));

                        result.Data[index++] = (alpha << 24) | (red << 16) | (green << 8) | blue;
                    }

                return result;
            }
        }

        public static PinnedBitmap ConvoluteAlpha(SKBitmap source, double[,] kernel, Color color)
        {
            var kernelHeight = kernel.GetUpperBound(0) + 1;
            var kernelWidth = kernel.GetUpperBound(1) + 1;

            if ((kernelWidth % 2) == 0 || (kernelHeight % 2) == 0)
                throw new InvalidOperationException("Invalid kernel size");

            using (var pinnedSource = PinnedBitmap.FromBitmap(source))
            {
                var width = source.Width;
                var height = source.Height;
                var result = new PinnedBitmap(width, height);

                var index = 0;
                var halfKernelWidth = kernelWidth >> 1;
                var halfKernelHeight = kernelHeight >> 1;

                var colorRgb = (color.R << 16) | (color.G << 8) | color.B;

                for (var y = 0; y < height; y++)
                    for (var x = 0; x < width; x++)
                    {
                        var a = 0.0;

                        for (var kernelX = -halfKernelWidth; kernelX <= halfKernelWidth; kernelX++)
                        {
                            var pixelX = kernelX + x;
                            if (pixelX < 0)
                                pixelX = 0;
                            else if (pixelX >= width)
                                pixelX = width - 1;

                            for (var kernelY = -halfKernelHeight; kernelY <= halfKernelHeight; kernelY++)
                            {
                                var pixelY = kernelY + y;
                                if (pixelY < 0)
                                    pixelY = 0;
                                else if (pixelY >= height)
                                    pixelY = height - 1;

                                var col = pinnedSource.Data[pixelY * width + pixelX];
                                var k = kernel[kernelY + halfKernelWidth, kernelX + halfKernelHeight];
                                a += ((col >> 24) & 0x000000FF) * k;
                            }
                        }

                        var alphaInt = (int)a;
                        var alpha = (byte)((alphaInt > 255) ? 255 : ((alphaInt < 0) ? 0 : alphaInt));

                        result.Data[index++] = (alpha << 24) | colorRgb;
                    }

                return result;
            }
        }

        public static Rectangle? FindTransparencyBounds(SKBitmap source)
        {
            using (var pinned = PinnedBitmap.FromBitmap(source))
            {
                var width = source.Width;
                var height = source.Height;
                var data = pinned.Data;
                int alphaAt(int x, int y) => (data[y * width + x] >> 24) & 0xFF;

                int xMin = int.MaxValue, xMax = int.MinValue, yMin = int.MaxValue, yMax = int.MinValue;
                var foundPixel = false;

                for (var x = 0; x < width; x++)
                {
                    var stop = false;
                    for (var y = 0; y < height; y++)
                        if (alphaAt(x, y) != 0)
                        {
                            xMin = x;
                            stop = true;
                            foundPixel = true;
                            break;
                        }
                    if (stop) break;
                }

                if (!foundPixel)
                    return null;

                for (var y = 0; y < height; y++)
                {
                    var stop = false;
                    for (var x = xMin; x < width; x++)
                        if (alphaAt(x, y) != 0)
                        {
                            yMin = y;
                            stop = true;
                            break;
                        }
                    if (stop) break;
                }

                for (var x = width - 1; x >= xMin; x--)
                {
                    var stop = false;
                    for (var y = yMin; y < height; y++)
                        if (alphaAt(x, y) != 0)
                        {
                            xMax = x;
                            stop = true;
                            break;
                        }
                    if (stop) break;
                }

                for (var y = height - 1; y >= yMin; y--)
                {
                    var stop = false;
                    for (var x = xMin; x <= xMax; x++)
                        if (alphaAt(x, y) != 0)
                        {
                            yMax = y;
                            stop = true;
                            break;
                        }
                    if (stop) break;
                }

                return Rectangle.Intersect(Rectangle.FromLTRB(xMin - 1, yMin - 1, xMax + 2, yMax + 2), new Rectangle(0, 0, width, height));
            }
        }

        /// <summary>
        /// A BGRA bitmap with straight alpha backed by a managed array (0xAARRGGBB per pixel).
        /// </summary>
        public class PinnedBitmap : IDisposable
        {
            private GCHandle handle;

            public readonly SKBitmap Bitmap;
            public readonly int[] Data;

            public PinnedBitmap(int width, int height)
            {
                Data = new int[width * height];
                handle = GCHandle.Alloc(Data, GCHandleType.Pinned);
                Bitmap = new SKBitmap();
                var info = GetBgraInfo(width, height);
                if (!Bitmap.InstallPixels(info, handle.AddrOfPinnedObject(), info.RowBytes))
                {
                    handle.Free();
                    throw new InvalidOperationException($"Failed to create a {width}x{height} bitmap");
                }
            }

            public static PinnedBitmap FromBitmap(SKBitmap bitmap)
            {
                var result = new PinnedBitmap(bitmap.Width, bitmap.Height);
                using (var pixmap = bitmap.PeekPixels())
                    if (!pixmap.ReadPixels(result.Bitmap.Info, result.Bitmap.GetPixels(), result.Bitmap.RowBytes, 0, 0))
                    {
                        result.Dispose();
                        throw new InvalidOperationException($"Failed to read a {bitmap.ColorType}/{bitmap.AlphaType} bitmap");
                    }
                return result;
            }

            private bool disposed;
            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                Bitmap.Dispose();
                handle.Free();
            }
        }
    }
}
