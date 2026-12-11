using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == FestiveCursor.WorkerArgument)
        {
            FestiveCursor.RunWorker(args);
            return;
        }
        bool startup = Array.IndexOf(args, "/startup") >= 0;
        string instanceName;
        using (WindowsIdentity user = WindowsIdentity.GetCurrent())
            instanceName = @"Local\RA4Z.ChristmasTree." + user.User.Value;

        using (var activation = new EventWaitHandle(false, EventResetMode.AutoReset, instanceName + ".Activate"))
        using (var instance = new Mutex(false, instanceName))
        {
            bool ownsInstance;
            try
            {
                ownsInstance = instance.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                ownsInstance = true;
            }
            if (!ownsInstance)
            {
                if (!startup)
                    activation.Set();
                return;
            }

            try
            {
                Application.EnableVisualStyles();
                using (var tree = new TreeWindow(TreeSettings.Load(), startup))
                {
                    RegisteredWaitHandle wait = null;
                    tree.Shown += delegate
                    {
                        wait = ThreadPool.RegisterWaitForSingleObject(activation,
                            delegate { tree.RequestDesktopSettings(); }, null, Timeout.Infinite, false);
                    };
                    try
                    {
                        Application.Run(tree);
                    }
                    finally
                    {
                        if (wait != null)
                            wait.Unregister(null);
                    }
                }
            }
            finally
            {
                instance.ReleaseMutex();
            }
        }
    }
}

internal sealed class TreeWindow : Form
{
    private readonly TreeSettings settings;
    private readonly ChristmasLights christmasLights;
    private readonly DesktopSnow desktopSnow;
    private readonly CursorChase cursorChase;
    private readonly NotifyIcon tray;
    private readonly ToolStripMenuItem lightsEnabled;
    private readonly ToolStripMenuItem pauseEffects;
    private DesktopSettingsForm settingsPanel;
    private readonly Random sceneRandom = new Random();
    private bool treeAllowed = true;
    private int treeSizePercent;
    private LayeredWindow resizedArtwork;
    private readonly TreeArtwork artwork = new TreeArtwork();
    private readonly GrinchScene grinch = new GrinchScene();
    private const int TreeFrameInterval = 40;
    private const int SceneFrameInterval = 16;
    private readonly Timer animationTimer = new Timer { Interval = TreeFrameInterval };
    private readonly Timer grinchTimer = new Timer();
    private readonly Timer pauseTimer = new Timer { Interval = 750 };
    private readonly Stopwatch manualPauseClock = new Stopwatch();
    private static readonly TimeSpan ManualPauseDuration = TimeSpan.FromMinutes(30);
    private string[] fullscreenDisplays = new string[0];
    private readonly SceneFrameClock sceneClock;
    private readonly Stopwatch frameClock = Stopwatch.StartNew();
    private long lastTreeFrame = -TreeFrameInterval;
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly Icon treeIcon;

    public TreeWindow(TreeSettings settings, bool startAtRandomPosition)
    {
        this.settings = settings;
        treeSizePercent = settings.TreeSizePercent;
        christmasLights = new ChristmasLights(this, error =>
        {
            settings.MonitorLightsEnabled = false;
            lightsEnabled.Checked = false;
            MessageBox.Show(this, error.Message, "Christmas Lights", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        });
        christmasLights.SceneEnded += ScheduleGrinch;
        desktopSnow = new DesktopSnow(this, error =>
        {
            settings.SnowEnabled = false;
            MessageBox.Show(error.Message, "Neve", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        });
        desktopSnow.SceneEnded += ScheduleGrinch;
        cursorChase = new CursorChase(this);
        cursorChase.SceneEnded += ScheduleGrinch;
        sceneClock = new SceneFrameClock(this, RenderFrame);
        Text = "Garland Christmas Tree";
        using (var stream = typeof(TreeWindow).Assembly.GetManifestResourceStream("app.ico"))
        using (var icon = new Icon(stream))
            treeIcon = (Icon)icon.Clone();
        Icon = treeIcon;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = TreeSize;
        Location = InitialPosition(settings.Position, startAtRandomPosition, TreeSize);
        TopMost = settings.OnTop;

        menu.Items.Add("Painel de controle", null, delegate { OpenDesktopSettings(); });
        pauseEffects = new ToolStripMenuItem("Pausar por 30 minutos");
        pauseEffects.Click += delegate
        {
            if (manualPauseClock.IsRunning)
                manualPauseClock.Reset();
            else
                manualPauseClock.Restart();
            ApplyDesktopSettings();
        };
        menu.Items.Add(pauseEffects);
        var options = new ToolStripMenuItem("Options");
        menu.Items.Add(options);
        AddToggle(options.DropDownItems, "Garland", settings.Garland, value => { settings.Garland = value; RefreshArtwork(); });
        AddToggle(options.DropDownItems, "Stars", settings.Stars, value => { settings.Stars = value; RefreshArtwork(); });
        AddToggle(options.DropDownItems, "Animation", settings.Circles, value => { settings.Circles = value; RefreshArtwork(); });

        var lightsMenu = new ToolStripMenuItem("Christmas Lights");
        menu.Items.Add(lightsMenu);
        lightsEnabled = AddToggle(lightsMenu.DropDownItems, "Show monitor lights", settings.MonitorLightsEnabled, value =>
        {
            settings.MonitorLightsEnabled = value;
            RefreshLights();
        });
        AddLightChoices(lightsMenu, "Size", new[] { "Small", "Medium", "Large" }, settings.MonitorLightsSize,
            value => settings.MonitorLightsSize = value);
        AddLightChoices(lightsMenu, "Speed", new[] { "Fast", "Normal", "Slow" }, settings.MonitorLightsSpeed,
            value => settings.MonitorLightsSpeed = value);

        var grinchMenu = new ToolStripMenuItem("Grinch");
        menu.Items.Add(grinchMenu);
        AddToggle(grinchMenu.DropDownItems, "Repeat automatically (5–20 min)", settings.GrinchEnabled, value =>
        {
            settings.GrinchEnabled = value;
            ScheduleGrinch();
        });
        var playTree = grinchMenu.DropDownItems.Add("Play now", null, delegate { StartGrinch(); });
        var playLights = (ToolStripMenuItem)grinchMenu.DropDownItems.Add("Play lights scene", null, delegate { StartLightsScene(); });
        var playSnowman = grinchMenu.DropDownItems.Add("Cena do boneco de neve", null, delegate { StartSnowmanScene(); });
        var playCursor = grinchMenu.DropDownItems.Add("Perseguição do cursor", null, delegate { StartCursorChase(); });
        AddToggle(grinchMenu.DropDownItems, "Sortear perseguição do cursor", settings.CursorChaseAutomatic, value =>
        {
            settings.CursorChaseAutomatic = value;
            ScheduleGrinch();
        });
        menu.Opening += delegate
        {
            bool ready = !AnyScenePlaying;
            playTree.Enabled = treeAllowed && ready;
            playLights.Enabled = CanPlayLights && ready;
            playSnowman.Enabled = desktopSnow.CanStartScene && ready;
            playCursor.Enabled = cursorChase.CanPlay && ready;
        };
        var transparency = new ToolStripMenuItem("Transparent");
        menu.Items.Add(transparency);
        for (int level = 0; level <= 9; level++)
        {
            int choice = level;
            var item = new ToolStripMenuItem((level * 10) + "%") { Checked = level == settings.Transparency };
            item.Click += delegate
            {
                foreach (ToolStripMenuItem option in transparency.DropDownItems)
                    option.Checked = option == item;
                settings.Transparency = choice;
                RefreshArtwork();
            };
            transparency.DropDownItems.Add(item);
        }
        AddToggle(menu.Items, "OnTop", settings.OnTop, value => TopMost = settings.OnTop = value);
        var startup = AddToggle(menu.Items, "Start Christmas tree when I start Windows", TreeSettings.StartsWithWindows,
            value => TreeSettings.StartsWithWindows = value);
        menu.Opening += delegate { startup.Checked = TreeSettings.StartsWithWindows; };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, delegate { Close(); });
        ContextMenuStrip = menu;
        tray = new NotifyIcon { Icon = treeIcon, Text = "Christmas Tree", ContextMenuStrip = menu };
        tray.DoubleClick += delegate { OpenDesktopSettings(); };

        animationTimer.Tick += delegate { RenderFrame(); };
        grinchTimer.Tick += delegate { PlayAutomaticScene(); };
        pauseTimer.Tick += delegate
        {
            if (UpdatePauseState())
                ApplyEffects();
        };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x00080000 | 0x00000080; // WS_EX_LAYERED | WS_EX_TOOLWINDOW
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        tray.Visible = true;
        SystemEvents.DisplaySettingsChanged += DisplaySettingsChanged;
        ApplyDesktopSettings();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            LayeredWindow.BeginDrag(Handle);
            if (!grinch.IsPlaying && !string.IsNullOrEmpty(settings.TreeMonitor))
                UpdateTreePlacement();
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        settings.Position = TreePosition;
        settings.Save();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            sceneClock.Dispose();
            animationTimer.Dispose();
            grinchTimer.Dispose();
            pauseTimer.Dispose();
            SystemEvents.DisplaySettingsChanged -= DisplaySettingsChanged;
            christmasLights.Dispose();
            desktopSnow.Dispose();
            cursorChase.Dispose();
            tray.Dispose();
            menu.Dispose();
            grinch.Dispose();
            artwork.Dispose();
            if (resizedArtwork != null)
                resizedArtwork.Dispose();
            treeIcon.Dispose();
        }
        base.Dispose(disposing);
    }

    private void AddLightChoices(ToolStripMenuItem parent, string label, string[] names, int selected, Action<int> change)
    {
        var choices = new ToolStripMenuItem(label);
        parent.DropDownItems.Add(choices);
        for (int index = 0; index < names.Length; index++)
        {
            int value = index;
            var item = new ToolStripMenuItem(names[index]) { Checked = index == selected };
            item.Click += delegate
            {
                foreach (ToolStripMenuItem option in choices.DropDownItems)
                    option.Checked = option == item;
                change(value);
                RefreshLights();
            };
            choices.DropDownItems.Add(item);
        }
    }

    private void RefreshLights()
    {
        int interval = 150 << settings.MonitorLightsSpeed;
        christmasLights.Configure(settings.MonitorLightsEnabled && !manualPauseClock.IsRunning,
            settings.MonitorLightsSize, interval, settings.LightSpacingPercent, WithPausedDisplays(settings.LightsExcluded));
        RefreshCursorDisplays();
        ScheduleGrinch();
    }

    private void RefreshCursorDisplays()
    {
        Point tree = Point.Add(TreePosition, new Size(TreeSize.Width / 2, TreeSize.Height / 2));
        var enabled = Array.FindAll(Screen.AllScreens, screen => !manualPauseClock.IsRunning &&
            Array.IndexOf(fullscreenDisplays, screen.DeviceName) < 0 &&
            ((treeAllowed && screen.Bounds.Contains(tree)) ||
             (settings.MonitorLightsEnabled && Array.IndexOf(settings.LightsExcluded, screen.DeviceName) < 0) ||
             (settings.SnowEnabled && Array.IndexOf(settings.SnowExcluded, screen.DeviceName) < 0)));
        cursorChase.SetDisplays(Array.ConvertAll(enabled, screen => screen.Bounds));
    }

    private bool CanPlayLights
    {
        get
        {
            return settings.MonitorLightsEnabled && !manualPauseClock.IsRunning &&
                Array.Exists(Screen.AllScreens, screen => Array.IndexOf(settings.LightsExcluded, screen.DeviceName) < 0 &&
                    Array.IndexOf(fullscreenDisplays, screen.DeviceName) < 0);
        }
    }

    internal void RequestDesktopSettings()
    {
        if (IsDisposed)
            return;
        try
        {
            BeginInvoke((MethodInvoker)OpenDesktopSettings);
        }
        catch (InvalidOperationException)
        {
            // A second launch can arrive while this window is closing.
        }
    }

    private void OpenDesktopSettings()
    {
        if (IsDisposed || Disposing)
            return;
        if (settingsPanel != null)
        {
            settingsPanel.Activate();
            return;
        }

        using (var panel = new DesktopSettingsForm(settings))
        {
            settingsPanel = panel;
            panel.Icon = treeIcon;
            try
            {
                if ((Visible ? panel.ShowDialog(this) : panel.ShowDialog()) != DialogResult.OK)
                    return;
                ApplyDesktopSettings();
                settings.Position = TreePosition;
                settings.Save();
            }
            finally
            {
                settingsPanel = null;
            }
        }
    }

    private void DisplaySettingsChanged(object sender, EventArgs e)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        try
        {
            BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) ApplyDesktopSettings(); });
        }
        catch (InvalidOperationException)
        {
            // The window can be destroyed while a display change is being delivered.
        }
    }

    private void ApplyDesktopSettings()
    {
        UpdatePauseState();
        ApplyEffects();
    }

    private void ApplyEffects()
    {
        UpdateTreePlacement();
        desktopSnow.Configure(settings, manualPauseClock.IsRunning, WithPausedDisplays(settings.SnowExcluded));
        RefreshLights();
    }

    private bool UpdatePauseState()
    {
        bool expired = manualPauseClock.IsRunning && manualPauseClock.Elapsed >= ManualPauseDuration;
        if (expired)
            manualPauseClock.Reset();
        string[] current = settings.PauseFullscreen ? DisplayTools.FullscreenDisplays() : new string[0];
        bool changed = fullscreenDisplays.Length != current.Length ||
            Array.Exists(current, name => Array.IndexOf(fullscreenDisplays, name) < 0);
        fullscreenDisplays = current;
        pauseTimer.Enabled = settings.PauseFullscreen || manualPauseClock.IsRunning;
        pauseEffects.Text = manualPauseClock.IsRunning ? "Retomar efeitos" : "Pausar por 30 minutos";
        return expired || changed;
    }

    private string[] WithPausedDisplays(string[] excluded)
    {
        if (fullscreenDisplays.Length == 0)
            return excluded;
        var combined = new HashSet<string>(excluded);
        combined.UnionWith(fullscreenDisplays);
        var result = new string[combined.Count];
        combined.CopyTo(result);
        return result;
    }

    private void UpdateTreePlacement()
    {
        Screen[] screens = Screen.AllScreens;
        Screen selected = Array.Find(screens, screen => screen.DeviceName == settings.TreeMonitor);
        bool automatic = string.IsNullOrEmpty(settings.TreeMonitor);
        treeAllowed = automatic || selected != null;
        Point anchor = TreePosition;
        Size previousSize = TreeSize;
        var center = new Point(anchor.X + previousSize.Width / 2, anchor.Y + previousSize.Height / 2);
        bool resize = treeSizePercent != settings.TreeSizePercent;
        Screen current = Array.Find(screens, screen => screen.Bounds.Contains(center));
        if (automatic && current == null)
            selected = Screen.PrimaryScreen;
        Screen treeDisplay = selected ?? current;
        treeAllowed = treeAllowed && !manualPauseClock.IsRunning &&
            (treeDisplay == null || Array.IndexOf(fullscreenDisplays, treeDisplay.DeviceName) < 0);
        bool relocate = selected != null && !selected.WorkingArea.Contains(center);
        if (!treeAllowed || relocate || resize)
        {
            grinch.Stop();
            sceneClock.Stop();
            treeSizePercent = settings.TreeSizePercent;
            Size bounds = TreeSize;
            if (relocate)
            {
                Rectangle work = selected.WorkingArea;
                anchor = new Point(Math.Max(work.Left, work.Right - bounds.Width - 5), Math.Max(work.Top, work.Bottom - bounds.Height));
            }
            else if (resize)
            {
                anchor.Offset(previousSize.Width / 2 - bounds.Width / 2, previousSize.Height - bounds.Height);
                Screen target = selected ?? current;
                if (target != null)
                {
                    Rectangle work = target.WorkingArea;
                    anchor.X = Math.Max(work.Left, Math.Min(work.Right - bounds.Width, anchor.X));
                    anchor.Y = Math.Max(work.Top, Math.Min(work.Bottom - bounds.Height, anchor.Y));
                }
            }
            Bounds = new Rectangle(anchor, bounds);
        }
        if (!treeAllowed)
        {
            animationTimer.Stop();
            Hide();
            return;
        }
        if (!Visible)
            Show();
        RefreshArtwork();
    }

    private void RefreshArtwork()
    {
        if (!treeAllowed)
            return;
        lastTreeFrame = -TreeFrameInterval;
        RenderFrame();
        if (grinch.IsPlaying)
        {
            animationTimer.Interval = SceneFrameInterval;
            animationTimer.Enabled = !sceneClock.Start(SceneFrameInterval);
        }
        else
        {
            animationTimer.Interval = TreeFrameInterval;
            animationTimer.Enabled = settings.Garland || settings.Stars || settings.Circles;
        }
    }

    private Point TreePosition
    {
        get { return Point.Add(Location, Scaled(grinch.TreeOffset)); }
    }

    private Size TreeSize { get { return Scaled(new Size(TreeArtwork.Width, TreeArtwork.Height)); } }

    private Size Scaled(Size original)
    {
        return new Size((original.Width * treeSizePercent + 50) / 100,
            (original.Height * treeSizePercent + 50) / 100);
    }

    private void ScheduleGrinch()
    {
        bool cursorAvailable = settings.CursorChaseAutomatic && cursorChase.CanPlay;
        if (!settings.GrinchEnabled || (!treeAllowed && !CanPlayLights && !desktopSnow.CanStartScene && !cursorAvailable) || AnyScenePlaying)
        {
            grinchTimer.Stop();
            return;
        }

        if (!grinchTimer.Enabled)
        {
            const int millisecondsPerMinute = 60000;
            grinchTimer.Interval = sceneRandom.Next(5 * millisecondsPerMinute, 20 * millisecondsPerMinute + 1);
            grinchTimer.Start();
        }
    }

    private void PlayAutomaticScene()
    {
        grinchTimer.Stop();
        if (!settings.GrinchEnabled || AnyScenePlaying)
            return;

        var available = new List<Func<bool>>();
        if (treeAllowed)
            available.Add(StartGrinch);
        if (CanPlayLights)
            available.Add(StartLightsScene);
        if (desktopSnow.CanStartScene)
            available.Add(StartSnowmanScene);
        if (settings.CursorChaseAutomatic && cursorChase.CanPlay)
            available.Add(StartCursorChase);

        while (available.Count > 0)
        {
            int choice = sceneRandom.Next(available.Count);
            if (available[choice]())
                return;
            available.RemoveAt(choice);
        }
        ScheduleGrinch();
    }

    private bool AnyScenePlaying
    {
        get { return grinch.IsPlaying || christmasLights.IsPlaying || desktopSnow.IsPlaying || cursorChase.IsPlaying; }
    }

    private bool StartCursorChase()
    {
        RefreshCursorDisplays();
        if (AnyScenePlaying || !cursorChase.Start())
            return false;
        grinchTimer.Stop();
        return true;
    }

    private bool StartLightsScene()
    {
        if (AnyScenePlaying || !christmasLights.StartScene())
            return false;
        grinchTimer.Stop();
        return true;
    }

    private bool StartSnowmanScene()
    {
        if (AnyScenePlaying || !desktopSnow.StartScene())
            return false;
        grinchTimer.Stop();
        return true;
    }

    private bool StartGrinch()
    {
        if (!treeAllowed || AnyScenePlaying)
            return false;

        Point anchor = TreePosition;
        var treeBounds = new Rectangle(anchor, TreeSize);
        grinchTimer.Stop();
        grinch.Start(treeBounds, Screen.FromRectangle(treeBounds).WorkingArea, treeSizePercent);
        Bounds = new Rectangle(Point.Subtract(anchor, Scaled(grinch.TreeOffset)), Scaled(grinch.Size));
        RefreshArtwork();
        return true;
    }

    private void RenderFrame()
    {
        if (!treeAllowed)
            return;
        byte opacity = (byte)(255 - 22 * settings.Transparency);
        long now = frameClock.ElapsedMilliseconds;
        if (!grinch.IsPlaying || now - lastTreeFrame >= TreeFrameInterval)
        {
            artwork.Draw(settings);
            // Preserve the tree's own frame cadence when scene ticks arrive between its frames.
            long overrun = grinch.IsPlaying ? Math.Min(TreeFrameInterval / 2, now - lastTreeFrame - TreeFrameInterval) : 0;
            lastTreeFrame = now - overrun;
        }
        if (grinch.IsPlaying)
        {
            if (grinch.Draw(artwork.Surface.Bitmap))
            {
                PresentTreeFrame(grinch.Surface, Location, opacity);
                return;
            }
            Point anchor = TreePosition;
            grinch.Stop();
            sceneClock.Stop();
            Bounds = new Rectangle(anchor, TreeSize);
            PresentTreeFrame(artwork.Surface, anchor, opacity);
            animationTimer.Interval = TreeFrameInterval;
            animationTimer.Enabled = settings.Garland || settings.Stars || settings.Circles;
            ScheduleGrinch();
            return;
        }
        PresentTreeFrame(artwork.Surface, Location, opacity);
    }

    private void PresentTreeFrame(LayeredWindow original, Point position, byte opacity)
    {
        Size size = Scaled(original.Bitmap.Size);
        var frame = new Rectangle(position, size);
        Screen[] covered = fullscreenDisplays.Length == 0 ? null : Array.FindAll(Screen.AllScreens, screen =>
            Array.IndexOf(fullscreenDisplays, screen.DeviceName) >= 0 && screen.Bounds.IntersectsWith(frame));
        if (treeSizePercent == TreeSettings.DefaultTreeSize && (covered == null || covered.Length == 0))
        {
            if (resizedArtwork != null)
            {
                resizedArtwork.Dispose();
                resizedArtwork = null;
            }
            original.Present(Handle, position, opacity);
            return;
        }

        if (resizedArtwork == null || resizedArtwork.Bitmap.Size != size)
        {
            var replacement = new LayeredWindow(size.Width, size.Height);
            if (resizedArtwork != null)
                resizedArtwork.Dispose();
            resizedArtwork = replacement;
        }
        resizedArtwork.CopyScaledFrom(original.Bitmap);
        if (covered != null && covered.Length > 0)
        {
            using (Graphics graphics = Graphics.FromImage(resizedArtwork.Bitmap))
            {
                graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                foreach (Screen screen in covered)
                {
                    Rectangle area = Rectangle.Intersect(frame, screen.Bounds);
                    area.Offset(-position.X, -position.Y);
                    graphics.FillRectangle(Brushes.Transparent, area);
                }
            }
        }
        resizedArtwork.Present(Handle, position, opacity);
    }

    private static ToolStripMenuItem AddToggle(ToolStripItemCollection items, string label, bool enabled, Action<bool> change)
    {
        var item = new ToolStripMenuItem(label) { Checked = enabled, CheckOnClick = true };
        item.Click += delegate
        {
            try
            {
                change(item.Checked);
            }
            catch (UnauthorizedAccessException error)
            {
                item.Checked = !item.Checked;
                MessageBox.Show(error.Message, label, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        items.Add(item);
        return item;
    }

    private static Point InitialPosition(Point? previousPosition, bool randomize, Size size)
    {
        var area = Screen.PrimaryScreen.WorkingArea;
        if (randomize)
        {
            var random = new Random();
            return new Point(area.Left + random.Next(Math.Max(1, area.Width - size.Width - 5)),
                area.Top + random.Next(Math.Max(1, area.Height - size.Height)));
        }
        if (previousPosition.HasValue)
        {
            var window = new Rectangle(previousPosition.Value, size);
            foreach (var screen in Screen.AllScreens)
            {
                var visible = Rectangle.Intersect(window, screen.WorkingArea);
                if (visible.Width >= 50 && visible.Height >= 50)
                    return previousPosition.Value;
            }
        }
        return new Point(Math.Max(area.Left, area.Right - size.Width - 5), Math.Max(area.Top, area.Bottom - size.Height));
    }
}

internal sealed class TreeSettings
{
    public const string HiddenTree = "hidden";
    public const int DefaultTreeSize = 100;
    public const int MinTreeSize = 50;
    public const int MaxTreeSize = 200;
    public const int DefaultLightSpacing = 100;
    public const int MinLightSpacing = 75;
    public const int MaxLightSpacing = 300;
    private const string MonitorLightsSizeKey = "MonitorLightsSizeV2";
    private const string PreferencesKey = @"Software\Garland Christmas Tree";
    private const string CursorChaseOptInKey = "CursorChaseAutomaticOptIn";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "Garland Christmas Tree (Recovered)";

    public bool Garland = true;
    public bool Stars = true;
    public bool Circles;
    public bool OnTop = true;
    public bool GrinchEnabled = true;
    public bool CursorChaseAutomatic;
    public bool MonitorLightsEnabled = true;
    public int MonitorLightsSize;
    public int MonitorLightsSpeed = 1;
    public int LightSpacingPercent = DefaultLightSpacing;
    public string TreeMonitor = "";
    public int TreeSizePercent = DefaultTreeSize;
    public string[] LightsExcluded = new string[0];
    public string[] SnowExcluded = new string[0];
    public bool SnowEnabled = true;
    public bool SnowEconomy;
    public bool PauseFullscreen = true;
    public bool SnowBank;
    public int SnowDensity = 45;
    public int SnowSize = 2;
    public int SnowSpeed = 2;
    public int SnowWind = 1;
    public int Transparency;
    public Point? Position;

    public static bool StartsWithWindows
    {
        get
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && key.GetValue(RunName) != null;
        }
        set
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (value)
                    key.SetValue(RunName, "\"" + Application.ExecutablePath + "\" /startup");
                else
                    key.DeleteValue(RunName, false);
            }
        }
    }

    public static TreeSettings Load()
    {
        var settings = new TreeSettings();
        using (var key = Registry.CurrentUser.OpenSubKey(PreferencesKey))
        {
            if (key == null)
                return settings;

            settings.Garland = ReadInteger(key, "Garland", 1) != 0;
            settings.Stars = ReadInteger(key, "Stars", 1) != 0;
            settings.Circles = ReadInteger(key, "Circles", 0) != 0;
            settings.OnTop = ReadInteger(key, "OnTop", 1) != 0;
            settings.GrinchEnabled = ReadInteger(key, "GrinchEnabled", 1) != 0;
            settings.CursorChaseAutomatic = ReadInteger(key, CursorChaseOptInKey, 0) != 0;
            settings.MonitorLightsEnabled = ReadInteger(key, "MonitorLightsEnabled", 1) != 0;
            // The old version saved the large default even when no size had been selected.
            int previousSize = ReadInteger(key, "MonitorLightsSize", 0);
            settings.MonitorLightsSize = Math.Max(0, Math.Min(2, ReadInteger(key, MonitorLightsSizeKey, previousSize == 1 ? 1 : 0)));
            settings.MonitorLightsSpeed = Math.Max(0, Math.Min(2, ReadInteger(key, "MonitorLightsSpeed", 1)));
            settings.LightSpacingPercent = ReadRange(key, "LightSpacingPercent", DefaultLightSpacing, MinLightSpacing, MaxLightSpacing);
            settings.TreeMonitor = key.GetValue("TreeMonitor") as string ?? "";
            settings.TreeSizePercent = ReadRange(key, "TreeSizePercent", DefaultTreeSize, MinTreeSize, MaxTreeSize);
            settings.LightsExcluded = key.GetValue("LightsExcluded") as string[] ?? new string[0];
            settings.SnowExcluded = key.GetValue("SnowExcluded") as string[] ?? new string[0];
            settings.SnowEnabled = ReadInteger(key, "SnowEnabled", 1) != 0;
            settings.SnowEconomy = ReadInteger(key, "SnowEconomy", 0) != 0;
            settings.PauseFullscreen = ReadInteger(key, "PauseFullscreen", 1) != 0;
            settings.SnowBank = ReadInteger(key, "SnowBank", 0) != 0;
            settings.SnowDensity = ReadRange(key, "SnowDensity", 45, 10, 100);
            settings.SnowSize = ReadRange(key, "SnowSize", 2, 1, 5);
            settings.SnowSpeed = ReadRange(key, "SnowSpeed", 2, 1, 5);
            settings.SnowWind = ReadRange(key, "SnowWind", 1, -5, 5);
            settings.Transparency = Math.Max(0, Math.Min(9, ReadInteger(key, "TrVal", 0)));
            if (key.GetValue("Left") is int && key.GetValue("Top") is int)
                settings.Position = new Point(ReadInteger(key, "Left", 0), ReadInteger(key, "Top", 0));
        }
        return settings;
    }

    public void Save()
    {
        using (var key = Registry.CurrentUser.CreateSubKey(PreferencesKey))
        {
            key.SetValue("Garland", Garland ? 1 : 0);
            key.SetValue("Stars", Stars ? 1 : 0);
            key.SetValue("Circles", Circles ? 1 : 0);
            key.SetValue("OnTop", OnTop ? 1 : 0);
            key.SetValue("GrinchEnabled", GrinchEnabled ? 1 : 0);
            key.SetValue(CursorChaseOptInKey, CursorChaseAutomatic ? 1 : 0);
            key.SetValue("MonitorLightsEnabled", MonitorLightsEnabled ? 1 : 0);
            key.SetValue(MonitorLightsSizeKey, MonitorLightsSize);
            key.SetValue("MonitorLightsSpeed", MonitorLightsSpeed);
            key.SetValue("LightSpacingPercent", LightSpacingPercent);
            key.SetValue("TreeMonitor", TreeMonitor);
            key.SetValue("TreeSizePercent", TreeSizePercent);
            key.SetValue("LightsExcluded", LightsExcluded, RegistryValueKind.MultiString);
            key.SetValue("SnowExcluded", SnowExcluded, RegistryValueKind.MultiString);
            key.SetValue("SnowEnabled", SnowEnabled ? 1 : 0);
            key.SetValue("SnowEconomy", SnowEconomy ? 1 : 0);
            key.SetValue("PauseFullscreen", PauseFullscreen ? 1 : 0);
            key.SetValue("SnowBank", SnowBank ? 1 : 0);
            key.SetValue("SnowDensity", SnowDensity);
            key.SetValue("SnowSize", SnowSize);
            key.SetValue("SnowSpeed", SnowSpeed);
            key.SetValue("SnowWind", SnowWind);
            key.SetValue("TrVal", Transparency);
            if (Position.HasValue)
            {
                key.SetValue("Left", Position.Value.X);
                key.SetValue("Top", Position.Value.Y);
            }
        }
    }

    private static int ReadInteger(RegistryKey key, string name, int fallback)
    {
        object value = key.GetValue(name);
        return value is int ? (int)value : fallback;
    }

    private static int ReadRange(RegistryKey key, string name, int fallback, int min, int max)
    {
        return Math.Max(min, Math.Min(max, ReadInteger(key, name, fallback)));
    }
}
