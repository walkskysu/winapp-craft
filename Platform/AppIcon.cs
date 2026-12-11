using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace Craft;

internal static class AppIcon
{
    public static DrawingImage FromId(string id)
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
