using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

internal sealed class FestiveCursor : IDisposable
{
    internal const string WorkerArgument = "/festive-cursor";
    internal const int DurationMilliseconds = 30000;
    private const uint NormalCursor = 32512;
    private Process worker;
    private EventWaitHandle stop;
    private EventWaitHandle renew;

    public void Show()
    {
        if (worker != null && !worker.HasExited)
        {
            renew.Set();
            return;
        }

        Restore();
        string id = Guid.NewGuid().ToString("N");
        string prefix = Name(id);
        stop = new EventWaitHandle(false, EventResetMode.ManualReset, prefix + ".Stop");
        renew = new EventWaitHandle(false, EventResetMode.AutoReset, prefix + ".Renew");
        try
        {
            int pid;
            using (Process current = Process.GetCurrentProcess())
                pid = current.Id;
            worker = Process.Start(new ProcessStartInfo(Application.ExecutablePath, WorkerArgument + " " + pid + " " + id)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            if (worker == null)
                Restore();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Restore();
        }
    }

    public void Restore()
    {
        if (stop != null)
        {
            stop.Set();
            stop.Dispose();
            renew.Dispose();
            stop = null;
            renew = null;
        }
        if (worker != null)
        {
            worker.Dispose();
            worker = null;
        }
    }

    public void Dispose()
    {
        Restore();
    }

    private static string Name(string id)
    {
        return @"Local\RA4Z.ChristmasTree.FestiveCursor." + id;
    }

    internal static void RunWorker(string[] args)
    {
        int pid;
        Guid id;
        if (args.Length != 3 || !int.TryParse(args[1], out pid) || pid <= 0 || !Guid.TryParseExact(args[2], "N", out id))
            return;

        using (var process = OpenProcess(0x00100000, false, pid))
        {
            if (process.IsInvalid)
                return;
            string prefix = Name(id.ToString("N"));
            try
            {
                using (var stop = EventWaitHandle.OpenExisting(prefix + ".Stop"))
                using (var renew = EventWaitHandle.OpenExisting(prefix + ".Renew"))
                using (var parent = new ProcessSignal(process))
                using (var exclusive = new Mutex(false, @"Local\RA4Z.ChristmasTree.SystemCursor"))
                {
                    try
                    {
                        if (!exclusive.WaitOne(1000))
                            return;
                    }
                    catch (AbandonedMutexException)
                    {
                        // Windows transferred ownership to this worker.
                    }
                    try { UseCursorUntilStopped(stop, renew, parent); }
                    finally { exclusive.ReleaseMutex(); }
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                // The parent can close before the worker has opened the events.
            }
        }
    }

    private static void UseCursorUntilStopped(WaitHandle stop, WaitHandle renew, WaitHandle parent)
    {
        if (stop.WaitOne(0) || parent.WaitOne(0))
            return;
        IntPtr previous = CopyIcon(LoadCursor(IntPtr.Zero, new IntPtr(NormalCursor)));
        if (previous == IntPtr.Zero)
            return;

        bool changed = false;
        try
        {
            IntPtr cursor = CreateFestiveCursor();
            if (cursor == IntPtr.Zero)
                return;
            changed = SetSystemCursor(cursor, NormalCursor);
            if (!changed)
            {
                DestroyCursor(cursor);
                return;
            }

            var signals = new[] { stop, parent, renew };
            while (WaitHandle.WaitAny(signals, DurationMilliseconds) == 2)
            {
                // A second delivery restarts the 30-second wait.
            }
        }
        finally
        {
            if (!changed)
                DestroyCursor(previous);
            else if (!SetSystemCursor(previous, NormalCursor))
            {
                DestroyCursor(previous);
                SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0); // SPI_SETCURSORS
            }
        }
    }

    private static IntPtr CreateFestiveCursor()
    {
        using (var artwork = new Bitmap(40, 40, PixelFormat.Format32bppArgb))
        using (var graphics = Graphics.FromImage(artwork))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var arrow = new[]
            {
                new Point(2, 2), new Point(4, 28), new Point(10, 22), new Point(15, 32),
                new Point(20, 29), new Point(15, 19), new Point(25, 19)
            };
            using (var red = new SolidBrush(Color.FromArgb(196, 34, 61)))
            using (var outline = new Pen(Color.FromArgb(255, 255, 243, 211), 2) { LineJoin = LineJoin.Round })
            using (var gold = new Pen(Color.FromArgb(255, 222, 117), 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                graphics.FillPolygon(red, arrow);
                graphics.DrawPolygon(outline, arrow);
                graphics.DrawLine(gold, 30, 7, 30, 17);
                graphics.DrawLine(gold, 25, 12, 35, 12);
                graphics.DrawLine(gold, 28, 10, 32, 14);
                graphics.DrawLine(gold, 32, 10, 28, 14);
                graphics.FillEllipse(Brushes.White, 29, 21, 4, 4);
                graphics.FillEllipse(Brushes.White, 34, 17, 3, 3);
            }

            IntPtr icon = artwork.GetHicon();
            if (icon == IntPtr.Zero)
                return IntPtr.Zero;
            try
            {
                IconInfo info;
                if (!GetIconInfo(icon, out info))
                    return IntPtr.Zero;
                try
                {
                    info.IsIcon = false;
                    info.HotX = 2;
                    info.HotY = 2;
                    return CreateIconIndirect(ref info);
                }
                finally
                {
                    DeleteObject(info.Mask);
                    DeleteObject(info.Color);
                }
            }
            finally { DestroyIcon(icon); }
        }
    }

    private sealed class ProcessSignal : WaitHandle
    {
        public ProcessSignal(SafeWaitHandle handle)
        {
            SafeWaitHandle = handle;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        [MarshalAs(UnmanagedType.Bool)] public bool IsIcon;
        public uint HotX, HotY;
        public IntPtr Mask, Color;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeWaitHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("user32.dll")]
    private static extern IntPtr LoadCursor(IntPtr module, IntPtr name);
    [DllImport("user32.dll")]
    private static extern IntPtr CopyIcon(IntPtr icon);
    [DllImport("user32.dll")]
    private static extern bool GetIconInfo(IntPtr icon, out IconInfo info);
    [DllImport("user32.dll")]
    private static extern IntPtr CreateIconIndirect(ref IconInfo info);
    [DllImport("user32.dll")]
    private static extern bool SetSystemCursor(IntPtr cursor, uint id);
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")]
    private static extern bool DestroyCursor(IntPtr cursor);
    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint action, uint parameter, IntPtr data, uint flags);
    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr bitmap);
}
