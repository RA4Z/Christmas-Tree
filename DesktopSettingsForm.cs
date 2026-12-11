using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

internal sealed class DesktopSettingsForm : Form
{
    private readonly TreeSettings settings;
    private readonly Screen[] screens = Screen.AllScreens;
    private readonly string disconnectedTreeMonitor;
    private readonly ComboBox treeMonitor = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly DataGridView monitors = new DataGridView
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = SystemColors.Window, BorderStyle = BorderStyle.FixedSingle, MultiSelect = false
    };
    private readonly CheckBox snow = new CheckBox { Text = "Ativar neve", AutoSize = true };
    private readonly CheckBox bank = new CheckBox { Text = "Acumular neve na base dos monitores", AutoSize = true };
    private readonly NumericUpDown density = Number(10, 100, 5);
    private readonly NumericUpDown size = Number(1, 5, 1);
    private readonly NumericUpDown speed = Number(1, 5, 1);
    private readonly NumericUpDown wind = Number(-5, 5, 1);

    public DesktopSettingsForm(TreeSettings settings)
    {
        this.settings = settings;
        Text = "Painel de controle · Christmas Tree";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(590, 425);
        MinimumSize = new Size(485, 410);
        Font = SystemFonts.MessageBoxFont;
        ShowInTaskbar = false;
        MaximizeBox = false;
        MinimizeBox = false;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 5 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        var tree = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2 };
        tree.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        tree.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tree.Controls.Add(LabelFor("Monitor da árvore"), 0, 0);
        tree.Controls.Add(treeMonitor, 1, 0);
        root.Controls.Add(tree);
        treeMonitor.Items.Add("Automático (acompanha a árvore)");
        treeMonitor.Items.Add("Ocultar a árvore");
        treeMonitor.SelectedIndex = settings.TreeMonitor == TreeSettings.HiddenTree ? 1 : 0;

        monitors.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Monitor", FillWeight = 70, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        monitors.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Luzes e cena", FillWeight = 15 });
        monitors.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Neve", FillWeight = 15 });
        for (int index = 0; index < screens.Length; index++)
        {
            Screen screen = screens[index];
            string display = screen.DeviceName.Replace(@"\\.\", "");
            string label = string.Format("{0}{1}   {2} × {3}   ({4}, {5})",
                display, screen.Primary ? " (principal)" : "", screen.Bounds.Width, screen.Bounds.Height, screen.Bounds.Left, screen.Bounds.Top);
            treeMonitor.Items.Add(label);
            if (settings.TreeMonitor == screen.DeviceName)
                treeMonitor.SelectedIndex = index + 2;
            monitors.Rows.Add(label, Array.IndexOf(settings.LightsExcluded, screen.DeviceName) < 0,
                Array.IndexOf(settings.SnowExcluded, screen.DeviceName) < 0);
        }
        if (treeMonitor.SelectedIndex == 0 && !string.IsNullOrEmpty(settings.TreeMonitor))
        {
            disconnectedTreeMonitor = settings.TreeMonitor;
            treeMonitor.SelectedIndex = treeMonitor.Items.Add("Monitor salvo (desconectado)");
        }
        root.Controls.Add(monitors);
        root.Controls.Add(LabelFor("A cena da árvore acompanha a árvore. A cena das luzes atravessa os monitores marcados."));

        var snowOptions = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 4, AutoSize = true };
        snowOptions.Controls.Add(snow, 0, 0);
        snowOptions.SetColumnSpan(snow, 4);
        AddSnowControl(snowOptions, "Quantidade (%)", density, 0);
        AddSnowControl(snowOptions, "Tamanho", size, 1);
        AddSnowControl(snowOptions, "Velocidade", speed, 2);
        AddSnowControl(snowOptions, "Vento (− / +)", wind, 3);
        snowOptions.Controls.Add(bank, 0, 3);
        snowOptions.SetColumnSpan(bank, 4);
        snow.Checked = settings.SnowEnabled;
        bank.Checked = settings.SnowBank;
        density.Value = settings.SnowDensity;
        size.Value = settings.SnowSize;
        speed.Value = settings.SnowSpeed;
        wind.Value = settings.SnowWind;
        root.Controls.Add(snowOptions);

        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = new Button { Text = "Salvar", AutoSize = true };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
        actions.Controls.Add(save);
        actions.Controls.Add(cancel);
        root.Controls.Add(actions);
        AcceptButton = save;
        CancelButton = cancel;
        save.Click += delegate
        {
            if (!monitors.EndEdit())
                return;
            ReadControls();
            DialogResult = DialogResult.OK;
        };
    }

    private void ReadControls()
    {
        int selected = treeMonitor.SelectedIndex;
        if (selected == 0)
            settings.TreeMonitor = "";
        else if (selected == 1)
            settings.TreeMonitor = TreeSettings.HiddenTree;
        else
            settings.TreeMonitor = selected - 2 < screens.Length ? screens[selected - 2].DeviceName : disconnectedTreeMonitor;
        settings.LightsExcluded = ReadExcluded(settings.LightsExcluded, 1);
        settings.SnowExcluded = ReadExcluded(settings.SnowExcluded, 2);
        settings.SnowEnabled = snow.Checked;
        settings.SnowBank = bank.Checked;
        settings.SnowDensity = (int)density.Value;
        settings.SnowSize = (int)size.Value;
        settings.SnowSpeed = (int)speed.Value;
        settings.SnowWind = (int)wind.Value;
    }

    private string[] ReadExcluded(string[] previous, int column)
    {
        var result = new List<string>(previous);
        for (int index = 0; index < screens.Length; index++)
        {
            string device = screens[index].DeviceName;
            result.Remove(device);
            if (!(bool)monitors.Rows[index].Cells[column].Value)
                result.Add(device);
        }
        return result.ToArray();
    }

    private static void AddSnowControl(TableLayoutPanel panel, string text, NumericUpDown control, int column)
    {
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        panel.Controls.Add(LabelFor(text), column, 1);
        panel.Controls.Add(control, column, 2);
    }

    private static Label LabelFor(string text)
    {
        return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 5, 3, 5) };
    }

    private static NumericUpDown Number(int min, int max, int increment)
    {
        return new NumericUpDown { Minimum = min, Maximum = max, Increment = increment, Width = 74 };
    }
}
