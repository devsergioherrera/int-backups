using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace IntBackups.Desktop;

/// <summary>x:Bind helper functions.</summary>
public static class Ui
{
    public static Brush Brush(string hex) => new SolidColorBrush(hex is ['#', ..] && hex.Length == 7
        ? Color.FromArgb(255, Channel(hex, 1), Channel(hex, 3), Channel(hex, 5))
        : Colors.Gray);

    public static bool HasText(string text) => text.Length > 0;

    private static byte Channel(string hex, int start) => Convert.ToByte(hex.Substring(start, 2), 16);
}
