using System.Drawing;
using System.Windows.Forms;

internal class DesktopOverlay : Form
{
    public LayeredWindow Surface { get; private set; }

    public DesktopOverlay(Size size)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        TopMost = true;
        SetSurfaceSize(size);
    }

    protected void SetSurfaceSize(Size size)
    {
        if (Surface != null && Surface.Bitmap.Size == size)
            return;
        var replacement = new LayeredWindow(size.Width, size.Height);
        if (Surface != null)
            Surface.Dispose();
        Surface = replacement;
        Size = size;
    }

    public void Present(Point position)
    {
        if (!Visible)
            Location = position;
        Surface.Present(Handle, position, 255);
        if (!Visible)
            Show();
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            const int transparent = 0x00000020;
            const int toolWindow = 0x00000080;
            const int layered = 0x00080000;
            const int noActivate = 0x08000000;
            var result = base.CreateParams;
            result.ExStyle |= transparent | toolWindow | layered | noActivate;
            return result;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed && Surface != null)
            Surface.Dispose();
        base.Dispose(disposing);
    }
}
