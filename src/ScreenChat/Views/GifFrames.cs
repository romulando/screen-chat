using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenChat.Views;

/// <summary>Quadros de um GIF já montados e reduzidos. Não depende da thread da interface.</summary>
/// <param name="Pixels">Um quadro completo por posição, em Pbgra32.</param>
/// <param name="Ends">Instante, em ms, em que cada quadro termina.</param>
internal sealed record GifFrames(int Width, int Height, byte[][] Pixels, int[] Ends)
{
    private const int MaxFrames = 150;

    public int Duration => Ends[^1];

    /// <summary>Quadro que deve estar na tela depois de <paramref name="milliseconds"/>.</summary>
    public int IndexAt(long milliseconds)
    {
        var found = Array.BinarySearch(Ends, (int)(milliseconds % Duration));
        return found >= 0 ? (found + 1) % Ends.Length : ~found;
    }

    /// <param name="maxSide">Maior lado, em pixels, depois da redução.</param>
    public static GifFrames Decode(byte[] bytes, int maxSide)
    {
        var decoder = new GifBitmapDecoder(
            new MemoryStream(bytes, writable: false),
            BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

        var screen = decoder.Metadata;
        var width = Number(screen, "/logscrdesc/Width", decoder.Frames[0].PixelWidth);
        var height = Number(screen, "/logscrdesc/Height", decoder.Frames[0].PixelHeight);
        if (width is <= 0 or > 1024 || height is <= 0 or > 1024)
            throw new InvalidOperationException("GIF com tamanho inválido");

        var scale = Math.Min(1.0, (double)maxSide / Math.Max(width, height));
        var count = Math.Min(decoder.Frames.Count, MaxFrames);
        var canvas = new byte[width * height * 4];
        var pixels = new byte[count][];
        var ends = new int[count];
        int targetWidth = width, targetHeight = height, elapsed = 0;

        for (var i = 0; i < count; i++)
        {
            var frame = decoder.Frames[i];
            var metadata = frame.Metadata as BitmapMetadata;
            var left = Number(metadata, "/imgdesc/Left", 0);
            var top = Number(metadata, "/imgdesc/Top", 0);
            var disposal = Number(metadata, "/grctlext/Disposal", 0);
            var delay = Number(metadata, "/grctlext/Delay", 0) * 10;
            var previous = disposal == 3 ? (byte[])canvas.Clone() : null;

            Draw(canvas, width, height, frame, left, top);
            (pixels[i], targetWidth, targetHeight) = Shrink(canvas, width, height, scale);

            // Como os navegadores: atraso ausente ou mínimo vira 100 ms
            elapsed += delay <= 10 ? 100 : delay;
            ends[i] = elapsed;

            // O que fazer com a área antes do próximo quadro: 2 limpa, 3 volta ao anterior
            if (previous != null) canvas = previous;
            else if (disposal == 2) Clear(canvas, width, height, left, top, frame.PixelWidth, frame.PixelHeight);
        }

        return new GifFrames(targetWidth, targetHeight, pixels, ends);
    }

    private static void Draw(byte[] canvas, int width, int height, BitmapSource frame, int left, int top)
    {
        var converted = new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0);
        var stride = converted.PixelWidth * 4;
        var source = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(source, stride, 0);

        for (var y = 0; y < converted.PixelHeight && y + top < height; y++)
        {
            for (var x = 0; x < converted.PixelWidth && x + left < width; x++)
            {
                var from = y * stride + x * 4;
                if (source[from + 3] == 0) continue; // transparente: mantém o que já estava

                Buffer.BlockCopy(source, from, canvas, ((y + top) * width + x + left) * 4, 4);
            }
        }
    }

    private static void Clear(byte[] canvas, int width, int height, int left, int top, int frameWidth, int frameHeight)
    {
        var columns = Math.Min(frameWidth, width - left);
        if (columns <= 0) return;

        for (var y = top; y < Math.Min(top + frameHeight, height); y++)
            Array.Clear(canvas, (y * width + left) * 4, columns * 4);
    }

    private static (byte[] Pixels, int Width, int Height) Shrink(byte[] canvas, int width, int height, double scale)
    {
        if (scale >= 1) return ((byte[])canvas.Clone(), width, height);

        var full = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, canvas, width * 4);
        var small = new TransformedBitmap(full, new ScaleTransform(scale, scale));
        var stride = small.PixelWidth * 4;
        var result = new byte[stride * small.PixelHeight];
        small.CopyPixels(new Int32Rect(0, 0, small.PixelWidth, small.PixelHeight), result, stride, 0);
        return (result, small.PixelWidth, small.PixelHeight);
    }

    private static int Number(ImageMetadata? metadata, string query, int fallback) =>
        metadata is BitmapMetadata bitmap && bitmap.ContainsQuery(query)
            ? Convert.ToInt32(bitmap.GetQuery(query))
            : fallback;
}
