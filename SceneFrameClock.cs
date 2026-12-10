using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

internal sealed class SceneFrameClock : IDisposable
{
    private const uint HighResolution = 0x00000002;
    private const uint WaitAndModifyTimer = 0x00100002;
    private readonly Control owner;
    private readonly MethodInvoker draw;
    private readonly MethodInvoker dispatch;
    private readonly TimerSignal signal;
    private RegisteredWaitHandle wait;
    private int active;
    private int queued;

    public SceneFrameClock(Control owner, MethodInvoker draw)
    {
        this.owner = owner;
        this.draw = draw;
        dispatch = DrawOnUiThread;
        SafeWaitHandle handle = CreateWaitableTimerEx(IntPtr.Zero, null, HighResolution, WaitAndModifyTimer);
        if (handle.IsInvalid)
            handle.Dispose();
        else
            signal = new TimerSignal(handle);
    }

    public bool Start(int periodMilliseconds)
    {
        if (signal == null)
            return false;
        if (wait != null)
            return true;

        long dueTime = -periodMilliseconds * 10000L;
        if (!SetWaitableTimer(signal.SafeWaitHandle, ref dueTime, periodMilliseconds, IntPtr.Zero, IntPtr.Zero, false))
            return false;

        Volatile.Write(ref active, 1);
        wait = ThreadPool.RegisterWaitForSingleObject(signal, QueueFrame, null, Timeout.Infinite, false);
        return true;
    }

    public void Stop()
    {
        Volatile.Write(ref active, 0);
        if (wait != null)
        {
            wait.Unregister(null);
            wait = null;
            CancelWaitableTimer(signal.SafeWaitHandle);
        }
    }

    private void QueueFrame(object state, bool timedOut)
    {
        // Keep a single pending frame. When the UI is busy, the next frame uses the current scene time.
        if (Volatile.Read(ref active) == 0 || Interlocked.Exchange(ref queued, 1) != 0)
            return;
        try
        {
            owner.BeginInvoke(dispatch);
        }
        catch (InvalidOperationException)
        {
            Volatile.Write(ref queued, 0);
        }
    }

    private void DrawOnUiThread()
    {
        try
        {
            if (Volatile.Read(ref active) != 0)
                draw();
        }
        finally
        {
            Volatile.Write(ref queued, 0);
        }
    }

    public void Dispose()
    {
        Stop();
        if (signal != null)
            signal.Dispose();
    }

    private sealed class TimerSignal : WaitHandle
    {
        public TimerSignal(SafeWaitHandle handle)
        {
            SafeWaitHandle = handle;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes, string name, uint flags, uint desiredAccess);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long dueTime, int period,
        IntPtr completionRoutine, IntPtr completionArgument, bool resume);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CancelWaitableTimer(SafeWaitHandle timer);
}
