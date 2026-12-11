using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

internal sealed class ChristmasLights : IDisposable
{
    private const int SceneFrameInterval = 16;
    private static readonly string[] Colors = { "blue", "green", "red", "yellow" };
    private static readonly string[] SizeSuffixes = { "s", "m", "" };
    private static readonly int[] Heights = { 42, 63, 84 };
    private static readonly int[] StandardSpacing = { 23, 40, 58 };
    private static readonly int[] PatternLengths = { 25, 25, 25, 25, 25, 20, 15 };
    private static readonly int[] PatternGroups = { 5, 5, 4, 4, 3, 2 };
    private static readonly int[][] GlowOffsets =
    {
        new[] { 15, 17, 17, 15, 17, 17, 11, 13, 11, 15, 15, 15 },
        new[] { 22, 25, 25, 24, 25, 25, 16, 21, 17, 22, 21, 23 },
        new[] { 29, 33, 34, 31, 33, 34, 22, 27, 22, 29, 27, 30 }
    };

    private readonly Timer timer = new Timer();
    private readonly Random random = new Random();
    private readonly Action<Win32Exception> onError;
    private readonly SceneFrameClock frameClock;
    private LightStrip[] strips = new LightStrip[0];
    private Bitmap[] bulbsOff;
    private Bitmap[] bulbsOn;
    private int[] glowingHeights;
    private int size = -1;
    private int spacing;
    private int pattern;
    private int step;
    private int normalInterval;
    private readonly Stopwatch sceneWatch = new Stopwatch();
    private LightsScene scene;
    private DesktopOverlay actor;
    private string[] excluded = new string[0];
    public event Action SceneEnded;
    public bool IsPlaying { get { return scene != null; } }

    public ChristmasLights(Control owner, Action<Win32Exception> onError)
    {
        this.onError = onError;
        frameClock = new SceneFrameClock(owner, RenderSceneFrame);
        timer.Tick += delegate
        {
            if (IsPlaying)
            {
                RenderSceneFrame();
                return;
            }
            if (++step >= PatternLengths[pattern])
            {
                step = 0;
                pattern = (pattern + 1) % PatternLengths.Length;
            }
            Refresh();
        };
    }

    private void RenderSceneFrame()
    {
        if (!IsPlaying)
            return;
        if (sceneWatch.Elapsed.TotalMilliseconds >= scene.Duration)
            FinishScene(true, true);
        else
            Refresh();
    }

    public void Configure(bool enabled, int selectedSize, int interval, int spacingPercent, string[] excludedMonitors)
    {
        excluded = excludedMonitors;
        if (!enabled)
        {
            Hide();
            return;
        }

        if (selectedSize != size)
        {
            FinishScene(false, true);
            CloseStrips();
            ReleaseBulbs();
            string suffix = SizeSuffixes[selectedSize];
            bulbsOff = LoadBulbs("off", suffix);
            bulbsOn = LoadBulbs("on", suffix);
            glowingHeights = Array.ConvertAll(bulbsOn, VisibleHeight);
            size = selectedSize;
        }

        normalInterval = interval;
        spacing = (StandardSpacing[selectedSize] * spacingPercent + 50) / 100;
        if (!IsPlaying)
            timer.Interval = normalInterval;
        if (Refresh() && !IsPlaying)
            timer.Start();
    }

    public bool StartScene()
    {
        if (IsPlaying || !timer.Enabled || strips.Length == 0)
            return false;
        try
        {
            var monitors = Array.ConvertAll(strips, strip => strip.MonitorBounds);
            scene = new LightsScene(monitors);
            actor = new DesktopOverlay(new Size(480, 320));
            sceneWatch.Restart();
            if (!Refresh() || !IsPlaying)
                return false;
            timer.Stop();
            if (!frameClock.Start(SceneFrameInterval))
            {
                timer.Interval = SceneFrameInterval;
                timer.Start();
            }
            return true;
        }
        catch (Win32Exception error)
        {
            Hide();
            onError(error);
            return false;
        }
    }

    private bool Refresh()
    {
        try
        {
            Screen[] screens = Array.FindAll(Screen.AllScreens, screen => Array.IndexOf(excluded, screen.DeviceName) < 0);
            if (!MatchesLayout(screens))
            {
                FinishScene(false, true);
                CloseStrips();
                strips = new LightStrip[screens.Length];
                for (int index = 0; index < screens.Length; index++)
                    strips[index] = new LightStrip(screens[index].Bounds, Heights[size], spacing, random);
            }

            double elapsed = sceneWatch.Elapsed.TotalMilliseconds;
            foreach (LightStrip strip in strips)
                strip.Draw(bulbsOff, bulbsOn, glowingHeights, GlowOffsets[size], pattern, step, scene, elapsed);
            if (IsPlaying)
            {
                Point position = scene.ActorLocation(elapsed);
                using (Graphics graphics = Graphics.FromImage(actor.Surface.Bitmap))
                {
                    graphics.Clear(Color.Transparent);
                    scene.Draw(graphics, position, elapsed, bulbsOn);
                }
                actor.Present(position);
            }
            return true;
        }
        catch (Win32Exception error)
        {
            Hide();
            onError(error);
            return false;
        }
    }

    private bool MatchesLayout(Screen[] screens)
    {
        if (screens.Length != strips.Length)
            return false;
        for (int index = 0; index < screens.Length; index++)
        {
            if (screens[index].Bounds != strips[index].MonitorBounds || strips[index].Spacing != spacing)
                return false;
        }
        return true;
    }

    internal static bool BulbIsLit(int index, int effect, int frame)
    {
        if (effect == PatternGroups.Length)
            return frame % 2 == 0;

        int groupCount = PatternGroups[effect];
        int group = frame % groupCount;
        if (effect % 2 != 0)
            group = groupCount - 1 - group;
        return index % groupCount == group;
    }

    private static Bitmap[] LoadBulbs(string state, string suffix)
    {
        var bulbs = new Bitmap[Colors.Length * 3];
        for (int index = 0; index < bulbs.Length; index++)
            bulbs[index] = TreeArtwork.Load("lights-" + Colors[index / 3] + state + (index % 3 + 1) + suffix);
        return bulbs;
    }

    private static int VisibleHeight(Bitmap bulb)
    {
        for (int y = bulb.Height - 1; y >= 0; y--)
        {
            for (int x = 0; x < bulb.Width; x++)
            {
                if (bulb.GetPixel(x, y).A >= 8)
                    return y + 1;
            }
        }
        return bulb.Height;
    }

    private void Hide()
    {
        FinishScene(false, true);
        timer.Stop();
        CloseStrips();
    }

    private void FinishScene(bool redraw, bool notify)
    {
        if (!IsPlaying)
            return;
        scene = null;
        sceneWatch.Reset();
        frameClock.Stop();
        if (actor != null)
        {
            actor.Dispose();
            actor = null;
        }
        timer.Interval = normalInterval;
        if (redraw && Refresh())
            timer.Start();
        if (notify && SceneEnded != null)
            SceneEnded();
    }

    private void CloseStrips()
    {
        foreach (LightStrip strip in strips)
        {
            if (strip != null)
                strip.Dispose();
        }
        strips = new LightStrip[0];
    }

    private void ReleaseBulbs()
    {
        foreach (Bitmap[] bulbs in new[] { bulbsOff, bulbsOn })
        {
            if (bulbs == null)
                continue;
            foreach (Bitmap bulb in bulbs)
                bulb.Dispose();
        }
    }

    public void Dispose()
    {
        FinishScene(false, false);
        Hide();
        frameClock.Dispose();
        timer.Dispose();
        ReleaseBulbs();
    }

    private sealed class LightStrip : DesktopOverlay
    {
        private readonly int[] bulbs;
        public readonly int Spacing;
        private readonly int height;
        private readonly int[] previousY;
        private readonly int[] currentY;
        private int lastPattern = -1;
        private int lastStep = -1;
        public readonly Rectangle MonitorBounds;

        public LightStrip(Rectangle monitor, int height, int spacing, Random random)
            : base(new Size(monitor.Width, height))
        {
            MonitorBounds = monitor;
            this.height = height;
            Spacing = spacing;
            bulbs = new int[Math.Max(1, monitor.Width / spacing)];
            previousY = new int[bulbs.Length];
            currentY = new int[bulbs.Length];
            for (int index = 0; index < bulbs.Length; index++)
                bulbs[index] = random.Next(Colors.Length * 3);
        }

        public void Draw(Bitmap[] off, Bitmap[] on, int[] glowingHeights, int[] offsets, int pattern, int step, LightsScene scene, double elapsed)
        {
            int first = (MonitorBounds.Width - (bulbs.Length - 1) * Spacing) / 2;
            int canvasHeight = Math.Min(height, MonitorBounds.Height);
            bool changed = pattern != lastPattern || step != lastStep;
            for (int index = 0; index < bulbs.Length; index++)
            {
                int center = first + index * Spacing;
                int floor = Math.Max(0, MonitorBounds.Height - glowingHeights[bulbs[index]] - 4);
                int y = scene == null ? 0 : scene.BulbDrop(scene.BulbDistance(MonitorBounds, center), elapsed, index, floor);
                currentY[index] = y;
                changed |= y != previousY[index];
                canvasHeight = Math.Max(canvasHeight, y + Math.Min(height, MonitorBounds.Height));
            }
            if (!changed)
                return;

            // Allocate the full drop area only on the first redraw of an active monitor.
            if (scene != null && canvasHeight > height)
                canvasHeight = MonitorBounds.Height;
            ResizeSurface(new Size(MonitorBounds.Width, canvasHeight));
            using (var graphics = Graphics.FromImage(Surface.Bitmap))
            {
                graphics.Clear(Color.Transparent);
                for (int index = 0; index < bulbs.Length; index++)
                {
                    int bulb = bulbs[index];
                    int center = first + index * Spacing;
                    int x = center - off[bulb].Width / 2;
                    bool lit = currentY[index] > 0 || BulbIsLit(index, pattern, step);
                    graphics.DrawImageUnscaled(lit ? on[bulb] : off[bulb], lit ? x - offsets[bulb] : x, currentY[index]);
                }
            }
            Present(MonitorBounds.Location);
            Array.Copy(currentY, previousY, bulbs.Length);
            lastPattern = pattern;
            lastStep = step;
        }
    }
}
