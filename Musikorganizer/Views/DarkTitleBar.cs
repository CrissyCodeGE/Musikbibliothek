using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Musikorganizer.Views;

/// <summary>
/// Färbt die Windows-Titelleiste passend zum Design: dunkel (Anthrazit/Creme) oder hell
/// (Windows 10 ab 20H1, genaue Farben ab Windows 11).
/// </summary>
public static class DarkTitleBar
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWA_TEXT_COLOR = 36;

    public static void Apply(Window window)
    {
        if (window.Icon == null && AppIcon != null) window.Icon = AppIcon;
        window.SourceInitialized += (_, _) => Update(window);
    }

    /// <summary>Programm-Icon (Schallplatte mit Camelot-Farben) für Titelleiste und Taskleiste.</summary>
    private static readonly System.Windows.Media.ImageSource? AppIcon = LoadIcon();

    private static System.Windows.Media.ImageSource? LoadIcon()
    {
        try
        {
            return System.Windows.Media.Imaging.BitmapFrame.Create(
                new Uri("pack://application:,,,/Assets/Musikorganizer.ico", UriKind.Absolute));
        }
        catch (Exception) { return null; }
    }

    /// <summary>Titelleiste an das aktuelle Design anpassen (auch nach dem Umschalten).</summary>
    public static void Update(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            bool light = App.IsLight;
            int dark = light ? 0 : 1;
            if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref dark, sizeof(int));

            // Nur Windows 11: exakte Farben (Format 0x00BBGGRR)
            int caption = light ? 0x00ECF1F4 : 0x002B2826; // #F4F1EC Cremeweiß / #26282B Anthrazit
            int text = light ? 0x0024272A : 0x00DDEBF3;    // #2A2724 Dunkel / #F3EBDD Creme
            DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref caption, sizeof(int));
            DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref text, sizeof(int));
        }
        catch
        {
            // ältere Windows-Versionen: dann bleibt die Titelleiste, wie Windows sie zeichnet
        }
    }
}
