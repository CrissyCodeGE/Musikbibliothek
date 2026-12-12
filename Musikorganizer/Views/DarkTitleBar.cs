using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Musikorganizer.Views;

/// <summary>Färbt die Windows-Titelleiste dunkel (Windows 10 ab 20H1, Windows 11 mit Anthrazit/Creme).</summary>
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
        window.SourceInitialized += (_, _) =>
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                int on = 1;
                if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref on, sizeof(int));

                // Nur Windows 11: exakte Farben (Format 0x00BBGGRR)
                int caption = 0x002B2826; // #26282B Anthrazit
                int text = 0x00DDEBF3;    // #F3EBDD Creme
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref caption, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref text, sizeof(int));
            }
            catch
            {
                // ältere Windows-Versionen: dann bleibt die Titelleiste eben hell
            }
        };
    }
}
