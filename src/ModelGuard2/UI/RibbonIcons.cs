using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModelGuard2.UI;

/// <summary>
/// Ribbon and window icons, compiled into the DLL from Resources/Icons (designed in design/ribbon-icons).
/// Each icon has a 16 px and 32 px version plus "@2x" versions with twice the pixels for high-resolution screens.
/// </summary>
public static class RibbonIcons
{
    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    /// <param name="name">"ModelGuard", "Export", "Settings" or "Settings_dark".</param>
    /// <param name="size">16 (small ribbon button) or 32 (large ribbon button).</param>
    public static BitmapSource? Load(string name, int size)
    {
        // On a screen scaled above 100 % the @2x file has the pixels to stay sharp.
        bool sharp = SystemScale() > 1.0;
        return Read($"{name}_{size}{(sharp ? "@2x" : "")}.png", size) ?? Read($"{name}_{size}.png", size);
    }

    private static double SystemScale()
    {
        try { return GetDpiForSystem() / 96.0; }
        catch (EntryPointNotFoundException) { return 1.0; }
    }

    /// <summary>
    /// Decodes a PNG and sets its DPI so it always shows at <paramref name="size"/> screen units: 64 pixels of an @2x
    /// file show as 32 units, not 64. Without this, the ribbon would size the icon from whatever DPI the PNG claims.
    /// Returns null if the file is missing, so a missing icon gives a button without a picture rather than no ribbon.
    /// </summary>
    private static BitmapSource? Read(string file, int size)
    {
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ModelGuard2.Icons." + file);
        if (stream == null)
            return null;
        BitmapSource frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        if (frame.Format != PixelFormats.Bgra32)
            frame = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        int stride = frame.PixelWidth * 4;
        var pixels = new byte[stride * frame.PixelHeight];
        frame.CopyPixels(pixels, stride, 0);
        double dpi = 96.0 * frame.PixelWidth / size;
        BitmapSource icon = BitmapSource.Create(frame.PixelWidth, frame.PixelHeight, dpi, dpi, PixelFormats.Bgra32, null, pixels, stride);
        icon.Freeze();
        return icon;
    }
}
