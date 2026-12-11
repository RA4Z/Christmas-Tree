using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        using (var tree = new TreeWindow(TreeSettings.Load(), Array.IndexOf(args, "/startup") >= 0))
            Application.Run(tree);
    }
}

internal sealed class TreeWindow : Form
{
    private readonly TreeSettings settings;
    private readonly ChristmasLights christmasLights;
    private readonly DesktopSnow desktopSnow;
    private readonly NotifyIcon tray;
    private readonly ToolStripMenuItem lightsEnabled;
    private bool nextSceneUsesLights;
    private bool treeAllowed = true;
    private readonly TreeArtwork artwork = new TreeArtwork();
    private readonly GrinchScene grinch = new GrinchScene();
    private const int TreeFrameInterval = 40;
    private const int SceneFrameInterval = 16;
    private readonly Timer animationTimer = new Timer { Interval = TreeFrameInterval };
    private readonly Timer grinchTimer = new Timer();
    private readonly SceneFrameClock sceneClock;
    private readonly Stopwatch frameClock = Stopwatch.StartNew();
    private long lastTreeFrame = -TreeFrameInterval;
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly Icon treeIcon;

    public TreeWindow(TreeSettings settings, bool startAtRandomPosition)
    {
        this.settings = settings;
        christmasLights = new ChristmasLights(this, error =>
        {
            settings.MonitorLightsEnabled = false;
            lightsEnabled.Checked = false;
            MessageBox.Show(this, error.Message, "Christmas Lights", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        });
        christmasLights.SceneEnded += ScheduleGrinch;
        desktopSnow = new DesktopSnow(error =>
        {
            settings.SnowEnabled = false;
            MessageBox.Show(error.Message, "Neve", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        });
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
        ClientSize = new Size(TreeArtwork.Width, TreeArtwork.Height);
        Location = InitialPosition(settings.Position, startAtRandomPosition);
        TopMost = settings.OnTop;

        menu.Items.Add("Painel de controle", null, delegate { OpenDesktopSettings(); });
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
        AddToggle(grinchMenu.DropDownItems, "Repeat automatically", settings.GrinchEnabled, value =>
        {
            settings.GrinchEnabled = value;
            ScheduleGrinch();
        });
        var playTree = grinchMenu.DropDownItems.Add("Play now", null, delegate { StartGrinch(); });
        var playLights = (ToolStripMenuItem)grinchMenu.DropDownItems.Add("Play lights scene", null, delegate { StartLightsScene(); });
        menu.Opening += delegate
        {
            bool ready = !grinch.IsPlaying && !christmasLights.IsPlaying;
            playTree.Enabled = treeAllowed && ready;
            playLights.Enabled = CanPlayLights && ready;
        };
        var repeatMenu = new ToolStripMenuItem("Repeat every");
        grinchMenu.DropDownItems.Add(repeatMenu);
        foreach (int minutes in TreeSettings.GrinchIntervals)
        {
            int interval = minutes;
            var item = new ToolStripMenuItem(minutes == 1 ? "1 minute" : minutes + " minutes")
            {
                Checked = minutes == settings.GrinchMinutes
            };
            item.Click += delegate
            {
                foreach (ToolStripMenuItem option in repeatMenu.DropDownItems)
                    option.Checked = option == item;
                settings.GrinchMinutes = interval;
                ScheduleGrinch();
            };
            repeatMenu.DropDownItems.Add(item);
        }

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
        grinchTimer.Tick += delegate
        {
            if ((nextSceneUsesLights || !treeAllowed) && StartLightsScene())
            {
                nextSceneUsesLights = false;
                return;
            }
            nextSceneUsesLights = true;
            if (treeAllowed)
                StartGrinch();
            else
                ScheduleGrinch();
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
            SystemEvents.DisplaySettingsChanged -= DisplaySettingsChanged;
            christmasLights.Dispose();
            desktopSnow.Dispose();
            tray.Dispose();
            menu.Dispose();
            grinch.Dispose();
            artwork.Dispose();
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
        christmasLights.Configure(settings.MonitorLightsEnabled, settings.MonitorLightsSize, interval, settings.LightsExcluded);
        if (!grinch.IsPlaying && !christmasLights.IsPlaying && !grinchTimer.Enabled)
            ScheduleGrinch();
    }

    private bool CanPlayLights
    {
        get
        {
            return settings.MonitorLightsEnabled &&
                Array.Exists(Screen.AllScreens, screen => Array.IndexOf(settings.LightsExcluded, screen.DeviceName) < 0);
        }
    }

    private void OpenDesktopSettings()
    {
        using (var panel = new DesktopSettingsForm(settings))
        {
            panel.Icon = treeIcon;
            if ((Visible ? panel.ShowDialog(this) : panel.ShowDialog()) != DialogResult.OK)
                return;
            ApplyDesktopSettings();
            settings.Position = TreePosition;
            settings.Save();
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
        UpdateTreePlacement();
        desktopSnow.Configure(settings);
        RefreshLights();
        if (!grinch.IsPlaying && !christmasLights.IsPlaying)
            ScheduleGrinch();
    }

    private void UpdateTreePlacement()
    {
        Screen[] screens = Screen.AllScreens;
        Screen selected = Array.Find(screens, screen => screen.DeviceName == settings.TreeMonitor);
        bool automatic = string.IsNullOrEmpty(settings.TreeMonitor);
        treeAllowed = automatic || selected != null;
        Point anchor = TreePosition;
        var center = new Point(anchor.X + TreeArtwork.Width / 2, anchor.Y + TreeArtwork.Height / 2);
        if (automatic && !Array.Exists(screens, screen => screen.Bounds.Contains(center)))
            selected = Screen.PrimaryScreen;
        bool relocate = selected != null && !selected.WorkingArea.Contains(center);
        if (!treeAllowed || relocate)
        {
            grinch.Stop();
            sceneClock.Stop();
            var bounds = new Size(TreeArtwork.Width, TreeArtwork.Height);
            if (relocate)
            {
                Rectangle work = selected.WorkingArea;
                anchor = new Point(Math.Max(work.Left, work.Right - bounds.Width - 5), Math.Max(work.Top, work.Bottom - bounds.Height));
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
        get { return Point.Add(Location, grinch.TreeOffset); }
    }

    private void ScheduleGrinch()
    {
        grinchTimer.Stop();
        if (settings.GrinchEnabled && (treeAllowed || CanPlayLights) && !grinch.IsPlaying && !christmasLights.IsPlaying)
        {
            grinchTimer.Interval = settings.GrinchMinutes * 60000;
            grinchTimer.Start();
        }
    }

    private bool StartLightsScene()
    {
        if (grinch.IsPlaying || !christmasLights.StartScene())
            return false;
        grinchTimer.Stop();
        return true;
    }

    private void StartGrinch()
    {
        if (!treeAllowed || grinch.IsPlaying || christmasLights.IsPlaying)
            return;

        Point anchor = TreePosition;
        var treeBounds = new Rectangle(anchor, new Size(TreeArtwork.Width, TreeArtwork.Height));
        grinchTimer.Stop();
        grinch.Start(treeBounds, Screen.FromRectangle(treeBounds).WorkingArea);
        Bounds = new Rectangle(Point.Subtract(anchor, grinch.TreeOffset), grinch.Size);
        RefreshArtwork();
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
                grinch.Present(Handle, Location, opacity);
                return;
            }
            Point anchor = TreePosition;
            grinch.Stop();
            sceneClock.Stop();
            Bounds = new Rectangle(anchor, new Size(TreeArtwork.Width, TreeArtwork.Height));
            artwork.Surface.Present(Handle, anchor, opacity);
            animationTimer.Interval = TreeFrameInterval;
            animationTimer.Enabled = settings.Garland || settings.Stars || settings.Circles;
            ScheduleGrinch();
            return;
        }
        artwork.Surface.Present(Handle, Location, opacity);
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

    private static Point InitialPosition(Point? previousPosition, bool randomize)
    {
        var area = Screen.PrimaryScreen.WorkingArea;
        if (randomize)
        {
            var random = new Random();
            return new Point(area.Left + random.Next(Math.Max(1, area.Width - TreeArtwork.Width - 5)),
                area.Top + random.Next(Math.Max(1, area.Height - TreeArtwork.Height)));
        }
        if (previousPosition.HasValue)
        {
            var window = new Rectangle(previousPosition.Value, new Size(TreeArtwork.Width, TreeArtwork.Height));
            foreach (var screen in Screen.AllScreens)
            {
                var visible = Rectangle.Intersect(window, screen.WorkingArea);
                if (visible.Width >= 50 && visible.Height >= 50)
                    return previousPosition.Value;
            }
        }
        return new Point(area.Right - TreeArtwork.Width - 5, area.Bottom - TreeArtwork.Height);
    }
}

internal sealed class TreeSettings
{
    public const string HiddenTree = "hidden";
    private const int DefaultGrinchMinutes = 15;
    private const string GrinchIntervalKey = "GrinchIntervalMinutes";
    private const string MonitorLightsSizeKey = "MonitorLightsSizeV2";
    private const string PreferencesKey = @"Software\Garland Christmas Tree";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "Garland Christmas Tree (Recovered)";
    public static readonly int[] GrinchIntervals = { 1, 3, 5, DefaultGrinchMinutes };

    public bool Garland = true;
    public bool Stars = true;
    public bool Circles;
    public bool OnTop = true;
    public bool GrinchEnabled = true;
    public bool MonitorLightsEnabled = true;
    public int MonitorLightsSize;
    public int MonitorLightsSpeed = 1;
    public string TreeMonitor = "";
    public string[] LightsExcluded = new string[0];
    public string[] SnowExcluded = new string[0];
    public bool SnowEnabled;
    public bool SnowBank;
    public int SnowDensity = 45;
    public int SnowSize = 2;
    public int SnowSpeed = 2;
    public int SnowWind = 1;
    public int GrinchMinutes = DefaultGrinchMinutes;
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
            settings.MonitorLightsEnabled = ReadInteger(key, "MonitorLightsEnabled", 1) != 0;
            // The old version saved the large default even when no size had been selected.
            int previousSize = ReadInteger(key, "MonitorLightsSize", 0);
            settings.MonitorLightsSize = Math.Max(0, Math.Min(2, ReadInteger(key, MonitorLightsSizeKey, previousSize == 1 ? 1 : 0)));
            settings.MonitorLightsSpeed = Math.Max(0, Math.Min(2, ReadInteger(key, "MonitorLightsSpeed", 1)));
            settings.TreeMonitor = key.GetValue("TreeMonitor") as string ?? "";
            settings.LightsExcluded = key.GetValue("LightsExcluded") as string[] ?? new string[0];
            settings.SnowExcluded = key.GetValue("SnowExcluded") as string[] ?? new string[0];
            settings.SnowEnabled = ReadInteger(key, "SnowEnabled", 0) != 0;
            settings.SnowBank = ReadInteger(key, "SnowBank", 0) != 0;
            settings.SnowDensity = ReadRange(key, "SnowDensity", 45, 10, 100);
            settings.SnowSize = ReadRange(key, "SnowSize", 2, 1, 5);
            settings.SnowSpeed = ReadRange(key, "SnowSpeed", 2, 1, 5);
            settings.SnowWind = ReadRange(key, "SnowWind", 1, -5, 5);
            settings.GrinchMinutes = GrinchInterval(
                key.GetValue(GrinchIntervalKey) as int?, ReadInteger(key, "GrinchMinutes", 1));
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
            key.SetValue("MonitorLightsEnabled", MonitorLightsEnabled ? 1 : 0);
            key.SetValue(MonitorLightsSizeKey, MonitorLightsSize);
            key.SetValue("MonitorLightsSpeed", MonitorLightsSpeed);
            key.SetValue("TreeMonitor", TreeMonitor);
            key.SetValue("LightsExcluded", LightsExcluded, RegistryValueKind.MultiString);
            key.SetValue("SnowExcluded", SnowExcluded, RegistryValueKind.MultiString);
            key.SetValue("SnowEnabled", SnowEnabled ? 1 : 0);
            key.SetValue("SnowBank", SnowBank ? 1 : 0);
            key.SetValue("SnowDensity", SnowDensity);
            key.SetValue("SnowSize", SnowSize);
            key.SetValue("SnowSpeed", SnowSpeed);
            key.SetValue("SnowWind", SnowWind);
            key.SetValue(GrinchIntervalKey, GrinchMinutes);
            key.SetValue("TrVal", Transparency);
            if (Position.HasValue)
            {
                key.SetValue("Left", Position.Value.X);
                key.SetValue("Top", Position.Value.Y);
            }
        }
    }

    private static int GrinchInterval(int? current, int previous)
    {
        if (current.HasValue)
            return Array.IndexOf(GrinchIntervals, current.Value) >= 0 ? current.Value : DefaultGrinchMinutes;

        // Older versions saved 1 on close even when the user had never picked an interval.
        return previous == 3 || previous == 5 ? previous : DefaultGrinchMinutes;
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
