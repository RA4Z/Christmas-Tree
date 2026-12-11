using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class DisplayTools
{
    public static string[] FullscreenDisplays()
    {
        IntPtr window = GetForegroundWindow();
        uint process;
        if (window == IntPtr.Zero || window == GetShellWindow() || IsIconic(window) ||
            GetWindowThreadProcessId(window, out process) == 0 || process == GetCurrentProcessId())
            return new string[0];

        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        if (name.ToString() == "WorkerW" || name.ToString() == "Progman")
            return new string[0];

        NativeRect native;
        if (DwmGetWindowAttribute(window, 9, out native, Marshal.SizeOf(typeof(NativeRect))) != 0 &&
            !GetWindowRect(window, out native))
            return new string[0];

        var bounds = Rectangle.FromLTRB(native.Left, native.Top, native.Right, native.Bottom);
        Screen[] matches = Array.FindAll(Screen.AllScreens, screen => CoversDisplay(bounds, screen.Bounds));
        return Array.ConvertAll(matches, screen => screen.DeviceName);
    }

    internal static bool CoversDisplay(Rectangle window, Rectangle display)
    {
        const int tolerance = 2;
        return window.Left <= display.Left + tolerance && window.Top <= display.Top + tolerance &&
            window.Right >= display.Right - tolerance && window.Bottom >= display.Bottom - tolerance;
    }

    internal static Rectangle IdentificationBounds(Rectangle work, int dpi)
    {
        int width = Math.Min(work.Width, (180 * dpi + 48) / 96);
        int height = Math.Min(work.Height, (148 * dpi + 48) / 96);
        return new Rectangle(work.Left + (work.Width - width) / 2, work.Top + (work.Height - height) / 2,
            width, height);
    }

    public static DesktopOverlay Identify(Screen screen, int number)
    {
        Rectangle work = screen.WorkingArea;
        var badge = new DesktopOverlay(new Size(1, 1));
        try
        {
            badge.Location = new Point(work.Left + work.Width / 2, work.Top + work.Height / 2);
            int dpi = 96;
            try
            {
                uint value = GetDpiForWindow(badge.Handle);
                if (value != 0)
                    dpi = (int)value;
            }
            catch (EntryPointNotFoundException)
            {
                // Older versions of Windows use the 96 DPI badge.
            }
            Rectangle bounds = IdentificationBounds(work, dpi);
            badge.ResizeSurface(bounds.Size);
            using (Graphics graphics = Graphics.FromImage(badge.Surface.Bitmap))
            using (var brush = new SolidBrush(Color.FromArgb(245, 22, 49, 83)))
            using (var font = new Font(SystemFonts.MessageBoxFont.FontFamily, bounds.Height * 0.64f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var align = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                graphics.FillRectangle(brush, 0, 0, bounds.Width, bounds.Height);
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                graphics.DrawString(number.ToString(), font, Brushes.White, new RectangleF(0, 0, bounds.Width, bounds.Height), align);
            }
            badge.Present(bounds.Location);
            return badge;
        }
        catch
        {
            badge.Dispose();
            throw;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint id);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentProcessId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect bounds);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out NativeRect bounds, int size);
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);
}
