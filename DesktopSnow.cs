using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class DesktopSnow : IDisposable
{
    private readonly Timer timer = new Timer { Interval = 33 };
    private readonly Stopwatch clock = new Stopwatch();
    private readonly Stopwatch sceneTime = new Stopwatch();
    private readonly SceneFrameClock frameClock;
    private readonly Timer sceneTimer = new Timer { Interval = 16 };
    private readonly Random random = new Random();
    private readonly Action<Win32Exception> onError;
    private SnowField[] fields = new SnowField[0];
    private TreeSettings settings;
    private string[] excluded;
    private SnowmanScene scene;
    private DesktopOverlay sceneWindow;
    public event Action SceneEnded;
    public bool CanStartScene { get { return timer.Enabled && fields.Length > 0; } }
    public bool IsPlaying { get { return scene != null; } }

    public DesktopSnow(Control owner, Action<Win32Exception> onError)
    {
        this.onError = onError;
        frameClock = new SceneFrameClock(owner, delegate { DrawSceneFrame(); });
        sceneTimer.Tick += delegate { DrawSceneFrame(); };
        timer.Tick += delegate { Draw(); };
    }

    public bool StartScene()
    {
        if (IsPlaying || !CanStartScene)
            return false;
        try
        {
            Rectangle[] monitors = Array.ConvertAll(fields, field => field.Monitor);
            sceneWindow = new DesktopOverlay(SnowmanScene.CanvasSize);
            scene = new SnowmanScene(monitors, random.Next(monitors.Length), random.Next(2) == 0);
            sceneTime.Restart();
            if (!DrawSceneFrame())
                return false;
            if (!frameClock.Start(16))
                sceneTimer.Start();
            return true;
        }
        catch (Win32Exception error)
        {
            Stop();
            onError(error);
            return false;
        }
    }

    private bool DrawSceneFrame()
    {
        if (!IsPlaying)
            return false;
        double elapsed = sceneTime.Elapsed.TotalMilliseconds;
        if (elapsed >= scene.Duration)
        {
            EndScene(true);
            return false;
        }
        try
        {
            Point origin = scene.CanvasOrigin(elapsed);
            using (var graphics = Graphics.FromImage(sceneWindow.Surface.Bitmap))
            {
                graphics.Clear(Color.Transparent);
                scene.Draw(graphics, origin, elapsed);
            }
            sceneWindow.Present(origin);
            return true;
        }
        catch (Win32Exception error)
        {
            Stop();
            onError(error);
            return false;
        }
    }

    private void EndScene(bool notify)
    {
        bool wasPlaying = IsPlaying;
        scene = null;
        sceneTime.Reset();
        frameClock.Stop();
        sceneTimer.Stop();
        if (sceneWindow != null)
        {
            sceneWindow.Dispose();
            sceneWindow = null;
        }
        if (wasPlaying && notify && SceneEnded != null)
            SceneEnded();
    }

    public void Configure(TreeSettings options, bool paused, string[] excludedMonitors)
    {
        settings = options;
        excluded = excludedMonitors;
        if (!options.SnowEnabled || paused)
        {
            Stop();
            return;
        }
        timer.Interval = options.SnowEconomy ? 66 : 33;
        clock.Restart();
        if (Draw() && fields.Length != 0)
            timer.Start();
    }

    private bool Draw()
    {
        try
        {
            Screen[] screens = Array.FindAll(Screen.AllScreens, screen => Array.IndexOf(excluded, screen.DeviceName) < 0);
            bool sameLayout = fields.Length == screens.Length;
            for (int index = 0; sameLayout && index < fields.Length; index++)
                sameLayout = fields[index].Monitor == screens[index].Bounds;

            if (!sameLayout)
            {
                CloseFields();
                fields = new SnowField[screens.Length];
                for (int index = 0; index < screens.Length; index++)
                    fields[index] = new SnowField(screens[index].Bounds, random);
                EndScene(true);
            }
            if (fields.Length == 0)
                timer.Stop();

            float elapsed = (float)Math.Min(0.10, clock.Elapsed.TotalSeconds);
            clock.Restart();
            foreach (SnowField field in fields)
            {
                if (settings.SnowBank && IsPlaying && scene.CollectsSnow(sceneTime.Elapsed.TotalMilliseconds) &&
                    field.Monitor.Contains(scene.SnowSource))
                    field.CollectSnow(scene.SnowSource.X, elapsed);
                field.Draw(settings, elapsed);
            }
            return true;
        }
        catch (Win32Exception error)
        {
            Stop();
            onError(error);
            return false;
        }
    }

    private void Stop()
    {
        timer.Stop();
        clock.Stop();
        CloseFields();
        EndScene(true);
    }

    private void CloseFields()
    {
        foreach (SnowField field in fields)
        {
            if (field != null)
                field.Dispose();
        }
        fields = new SnowField[0];
    }

    public void Dispose()
    {
        EndScene(false);
        Stop();
        timer.Dispose();
        sceneTimer.Dispose();
        frameClock.Dispose();
    }

    private sealed class SnowField : DesktopOverlay
    {
        public Rectangle Monitor { get; private set; }
        private readonly Random random;
        private readonly float[] banks;
        private readonly PointF[] ground;
        private Flake[] flakes = new Flake[0];
        private int previousDensity;
        private float totalTime;

        private struct Flake
        {
            public float X, Y, Radius, Speed, Phase;
        }

        public SnowField(Rectangle monitor, Random random) : base(monitor.Size)
        {
            Monitor = monitor;
            this.random = random;
            banks = new float[Math.Max(2, (monitor.Width + 19) / 20 + 1)];
            ground = new PointF[banks.Length + 2];
        }

        public void Draw(TreeSettings options, float elapsed)
        {
            int density = options.SnowEconomy ? Math.Max(5, options.SnowDensity * 3 / 5) : options.SnowDensity;
            if (previousDensity != density)
            {
                int count = Math.Max(8, Math.Min(600, (int)(density * (long)Monitor.Width * Monitor.Height / 870000)));
                int previousCount = flakes.Length;
                Array.Resize(ref flakes, count);
                for (int index = previousCount; index < flakes.Length; index++)
                    flakes[index] = NewFlake(true);
                previousDensity = density;
            }

            totalTime = (totalTime + elapsed) % 6283.185f;
            using (Graphics graphics = Graphics.FromImage(Surface.Bitmap))
            using (var distant = new SolidBrush(Color.FromArgb(145, 189, 222, 250)))
            using (var near = new SolidBrush(Color.FromArgb(231, 249, 253, 255)))
            using (var drift = new SolidBrush(Color.FromArgb(199, 225, 242, 253)))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = options.SnowEconomy ? SmoothingMode.None : SmoothingMode.AntiAlias;
                float wind = options.SnowWind * 22;
                float size = 0.47f + options.SnowSize * 0.27f;
                float speed = 0.32f + options.SnowSpeed * 0.26f;
                if (!options.SnowBank)
                    Array.Clear(banks, 0, banks.Length);

                for (int index = 0; index < flakes.Length; index++)
                {
                    Flake flake = flakes[index];
                    float radius = flake.Radius * size;
                    flake.X += (wind + (float)Math.Sin(totalTime * 1.5f + flake.Phase) * 23) * elapsed;
                    if (flake.X < -6) flake.X = Monitor.Width + 5;
                    if (flake.X > Monitor.Width + 6) flake.X = -5;
                    flake.Y += flake.Speed * speed * elapsed;
                    int cell = Math.Max(0, Math.Min(banks.Length - 1, (int)(flake.X / 20)));
                    if (options.SnowBank && flake.Y + radius >= Monitor.Height - banks[cell])
                    {
                        banks[cell] = Math.Min(16, banks[cell] + radius * 0.42f);
                        flake = NewFlake(false);
                    }
                    else if (flake.Y > Monitor.Height + radius)
                    {
                        flake = NewFlake(false);
                    }

                    graphics.FillEllipse(flake.Radius < 1.8f ? distant : near, flake.X - radius,
                        flake.Y - radius, radius * 2, radius * 2);
                    flakes[index] = flake;
                }

                if (options.SnowBank)
                {
                    for (int index = 0; index < banks.Length; index++)
                    {
                        banks[index] = Math.Max(0, banks[index] - elapsed * 0.085f);
                        ground[index] = new PointF(Math.Min(Monitor.Width, index * 20), Monitor.Height - banks[index]);
                    }
                    ground[banks.Length] = new PointF(Monitor.Width, Monitor.Height);
                    ground[banks.Length + 1] = new PointF(0, Monitor.Height);
                    graphics.FillPolygon(drift, ground);
                }
            }
            Present(Monitor.Location);
        }

        public void CollectSnow(int desktopX, float elapsed)
        {
            for (int index = 0; index < banks.Length; index++)
            {
                float distance = Math.Abs(Monitor.Left + index * 20 - desktopX);
                if (distance < 112)
                    banks[index] = Math.Max(0, banks[index] - elapsed * (1 - distance / 112) * 20);
            }
        }

        private Flake NewFlake(bool initial)
        {
            float radius = 0.85f + (float)random.NextDouble() * 2.4f;
            return new Flake
            {
                X = random.Next(Monitor.Width),
                Y = initial ? random.Next(Monitor.Height) : -12,
                Radius = radius,
                Speed = 28 + radius * 26 + random.Next(20),
                Phase = (float)random.NextDouble() * 6.283185f
            };
        }
    }
}
