using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Craft;

internal static class AppIcon
{
    public const string Artwork = "CraftApp-icon.png";
    public const string WindowsIcon = "CraftApp.ico";

    public static ImageSource ForProject(string directory)
    {
        var path = Path.Combine(directory, WindowsIcon);
        if (File.Exists(path))
        {
            try
            {
                using var stream = File.OpenRead(path);
                var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                var frame = decoder.Frames.MinBy(frame => Math.Abs(frame.PixelWidth - 48))!;
                frame.Freeze();
                return frame;
            }
            catch (Exception ex) when (ex is IOException or FileFormatException or NotSupportedException or UnauthorizedAccessException) { }
        }
        return FromId(Path.GetFileName(directory));
    }

    public static void CreateWindowsIcon(string directory)
    {
        var path = Path.Combine(directory, Artwork);
        if (!File.Exists(path)) throw new IOException($"imagegen 未生成图标文件 {Artwork}");
        using var input = File.OpenRead(path);
        var source = new PngBitmapDecoder(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        int side = Math.Min(source.PixelWidth, source.PixelHeight);
        var square = new CroppedBitmap(source, new Int32Rect((source.PixelWidth - side) / 2,
            (source.PixelHeight - side) / 2, side, side));

        // ICO directory entries point to individual PNGs. A zero dimension encodes 256 pixels.
        int[] sizes = [16, 24, 32, 48, 64, 128, 256];
        using var pixels = new MemoryStream();
        using var output = File.Create(Path.Combine(directory, WindowsIcon));
        using var writer = new BinaryWriter(output);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)sizes.Length);
        foreach (int size in sizes)
        {
            var scale = (double)size / side;
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(new TransformedBitmap(square, new ScaleTransform(scale, scale))));
            using var png = new MemoryStream();
            encoder.Save(png);
            writer.Write((byte)size);
            writer.Write((byte)size);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write((int)png.Length);
            writer.Write(6 + 16 * sizes.Length + (int)pixels.Length);
            png.WriteTo(pixels);
        }
        pixels.WriteTo(output);
    }

    private static DrawingImage FromId(string id)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(id));
        var color = Color.FromRgb((byte)(40 + hash[0] / 3), (byte)(55 + hash[1] / 3), (byte)(55 + hash[2] / 3));
        var drawing = new DrawingGroup();
        using (var canvas = drawing.Open())
        {
            canvas.DrawRoundedRectangle(new SolidColorBrush(color), null, new Rect(0, 0, 44, 44), 10, 10);
            // Mirror three columns into a five-column glyph with a solid center.
            for (int row = 0; row < 5; row++)
            for (int column = 0; column < 5; column++)
            {
                int bit = 1 << Math.Min(column, 4 - column);
                if ((hash[3 + row] & bit) != 0 || (row == 2 && column == 2))
                    canvas.DrawRectangle(Brushes.White, null, new Rect(7 + column * 6, 7 + row * 6, 6, 6));
            }
        }
        var icon = new DrawingImage(drawing);
        icon.Freeze();
        return icon;
    }
}
