using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal sealed class LayeredWindow : IDisposable
{
    private readonly IntPtr dc;
    private readonly IntPtr dib;
    private readonly IntPtr previousBitmap;
    public readonly Bitmap Bitmap;

    public LayeredWindow(int width, int height)
    {
        var info = new BitmapInfo
        {
            HeaderSize = (uint)Marshal.SizeOf(typeof(BitmapInfo)),
            Width = width,
            Height = -height, // A negative height makes the first row the top of the image.
            Planes = 1,
            BitsPerPixel = 32
        };
        dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero)
            throw new Win32Exception();
        try
        {
            IntPtr pixels;
            dib = CreateDIBSection(dc, ref info, 0, out pixels, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero)
                throw new Win32Exception();
            previousBitmap = SelectObject(dc, dib);
            if (previousBitmap == IntPtr.Zero || previousBitmap == new IntPtr(-1))
                throw new Win32Exception();
            Bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, pixels);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Present(IntPtr window, Point position, byte opacity)
    {
        Point source = Point.Empty;
        Size size = Bitmap.Size;
        var blend = new Blend { Opacity = opacity, AlphaFormat = 1 };
        if (!UpdateLayeredWindow(window, IntPtr.Zero, ref position, ref size, dc, ref source, 0, ref blend, 2))
            throw new Win32Exception();
    }

    public void CopyScaledFrom(Bitmap source)
    {
        using (var graphics = Graphics.FromImage(Bitmap))
        using (var attributes = new ImageAttributes())
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            graphics.DrawImage(source, new Rectangle(Point.Empty, Bitmap.Size), 0, 0, source.Width,
                source.Height, GraphicsUnit.Pixel, attributes);
        }
    }

    public static void BeginDrag(IntPtr window)
    {
        ReleaseCapture();
        SendMessage(window, 0x0112, new IntPtr(0xF012), IntPtr.Zero); // SC_MOVE | HTCAPTION
    }

    public void Dispose()
    {
        if (Bitmap != null)
            Bitmap.Dispose();
        if (previousBitmap != IntPtr.Zero && previousBitmap != new IntPtr(-1))
            SelectObject(dc, previousBitmap);
        if (dib != IntPtr.Zero)
            DeleteObject(dib);
        DeleteDC(dc);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint HeaderSize;
        public int Width, Height;
        public ushort Planes, BitsPerPixel;
        public uint Compression, ImageSize;
        public int HorizontalResolution, VerticalResolution;
        public uint ColorsUsed, ImportantColors;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Blend
    {
        public byte Operation, Flags, Opacity, AlphaFormat;
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr pixels, IntPtr section, uint offset);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr bitmap);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr bitmap);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destinationDc, ref Point position,
        ref Size size, IntPtr sourceDc, ref Point source, uint colorKey, ref Blend blend, uint flags);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
