using System.Drawing;

namespace MonitorSwitcher;

public sealed class MainForm : Form
{
    private readonly AppConfig _config;
    private readonly HotkeyManager _hotkeyManager;
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _trayMenu;
    private bool _allowExit;
    private bool _isApplying;
    private bool _loadingEditor;
    private bool _suppressSettingsEvents;

    private readonly List<CardPanel> _inputWrappers = new();
    private readonly List<(Control Control, bool Combo)> _nativeThemed = new();
    private readonly List<Label> _mutedLabels = new();
    private readonly List<Label> _titleLabels = new();

    private TableLayoutPanel _root = null!;
    private TableLayoutPanel _content = null!;
    private CardPanel _sidebar = null!;
    private CardPanel _cardMonitors = null!;
    private CardPanel _cardEditor = null!;
    private CardPanel _cardSettings = null!;

    private Label _lblBrand = null!;
    private Label _titlePresets = null!;
    private Label _titleMonitors = null!;
    private Label _titleEditor = null!;
    private Label _titleSettings = null!;
    private Label _lblName = null!;
    private Label _lblHotkey = null!;
    private Label _lblPrimary = null!;
    private Label _lblEnabledMonitors = null!;
    private Label _lblLanguage = null!;
    private Label _lblTheme = null!;
    private Label _lblStatus = null!;

    private MonitorListView _lvMonitors = null!;
    private PresetListBox _lbPresets = null!;
    private ModernButton _btnRefreshMonitors = null!;
    private ModernButton _btnCapture = null!;
    private ModernButton _btnApply = null!;
    private ModernButton _btnDelete = null!;
    private ModernButton _btnClearHk = null!;
    private ModernButton _btnSavePreset = null!;
    private TextBox _txtPresetName = null!;
    private TextBox _txtHotkey = null!;
    private ComboBox _cmbPrimaryMonitor = null!;
    private FlowLayoutPanel _flowMonitorToggles = null!;
    private LayoutPreview _preview = null!;
    private ToggleSwitch _chkStagedApply = null!;
    private ToggleSwitch _chkConfirmKeep = null!;
    private ToggleSwitch _chkAutostart = null!;
    private Stepper _numStageDelay = null!;
    private ComboBox _cmbLanguage = null!;
    private ComboBox _cmbTheme = null!;
    private ModernButton _btnCheckUpdates = null!;
    private ModernButton _btnExportPresets = null!;
    private ModernButton _btnImportPresets = null!;

    private uint _pendingModifiers;
    private uint _pendingKey;
    private string _pendingHotkeyText = "";
    private List<PresetMonitorConfig> _editingMonitors = new();

    public MainForm(bool startMinimized)
    {
        _config = AppConfig.Load();
        _hotkeyManager = new HotkeyManager();
        _hotkeyManager.HotkeyPressed += OnHotkeyPressed;

        _trayMenu = new ContextMenuStrip
        {
            Renderer = new ModernMenuRenderer(),
            Font = Theme.UiFont(9.5f),
            ShowImageMargin = true
        };
        _trayIcon = new NotifyIcon
        {
            Icon = CreateMonitorIcon(),
            Text = "Monitor Switcher",
            ContextMenuStrip = _trayMenu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => ShowMainWindow();

        Theme.Set(_config.Theme != "light");

        InitializeUI();
        ApplyLocalization();
        ApplyTheme();
        RefreshMonitorsList();
        RefreshPresetsList();
        RegisterAllHotkeys();
        RebuildTrayMenu();

        if (startMinimized)
        {
            WindowState = FormWindowState.Minimized;
            ShowInTaskbar = false;
            Hide();
        }
    }

    private string T(string key) => Localization.T(_config.Language, key);

    private int Px(int v) => (int)Math.Round(v * DeviceDpi / 96.0);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.StyleWindow(Handle, Theme.Dark, Theme.Bg, Theme.Text);
    }

    private Label MakeLabel(bool muted, float size = 9.5f, FontStyle style = FontStyle.Regular)
    {
        var l = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Theme.UiFont(size, style),
            UseMnemonic = false
        };
        (muted ? _mutedLabels : _titleLabels).Add(l);
        return l;
    }

    private void Track(Control c, bool combo = false)
    {
        _nativeThemed.Add((c, combo));
        c.HandleCreated += (_, _) => Native.ThemeControl(c, Theme.Dark, combo);
        if (c.IsHandleCreated) Native.ThemeControl(c, Theme.Dark, combo);
    }

    private CardPanel Wrap(Control inner, int topPad, int hPad)
    {
        var w = new CardPanel
        {
            Radius = Px(8),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, Px(4), 0, Px(4)),
            Padding = new Padding(hPad, topPad, hPad, 0)
        };
        inner.Dock = DockStyle.Fill;
        w.Controls.Add(inner);
        inner.Enter += (_, _) => { w.Highlight = true; w.Invalidate(); };
        inner.Leave += (_, _) => { w.Highlight = false; w.Invalidate(); };
        _inputWrappers.Add(w);
        return w;
    }

    private void InitializeUI()
    {
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        MinimumSize = new Size(Math.Min(Px(1040), wa.Width), Math.Min(Px(760), wa.Height));
        Size = new Size(Math.Min(Px(1120), wa.Width - Px(40)), Math.Min(Px(820), wa.Height - Px(40)));
        StartPosition = FormStartPosition.CenterScreen;
        Font = Theme.UiFont(9.5f);
        Icon = CreateMonitorIcon();
        DoubleBuffered = true;

        _root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(290)));
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        BuildSidebar();
        BuildContent();

        _root.Controls.Add(_sidebar, 0, 0);
        _root.Controls.Add(_content, 1, 0);
        Controls.Add(_root);
    }

    private void BuildSidebar()
    {
        _sidebar = new CardPanel
        {
            Radius = 0,
            DrawBorder = false,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = new Padding(Px(16), Px(14), Px(16), Px(16))
        };

        _lbPresets = new PresetListBox
        {
            Dock = DockStyle.Fill,
            IsActive = p => p != null && p.Id == _config.LastAppliedPresetId
        };
        _lbPresets.SelectedIndexChanged += (_, _) => LoadSelectedPresetToEditor();
        Track(_lbPresets);

        var btnTable = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = Px(3 * 48 + 8),
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(0, Px(8), 0, 0)
        };
        for (int i = 0; i < 3; i++) btnTable.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(48)));

        var btnMargin = new Padding(0, Px(4), 0, Px(4));
        _btnApply = new ModernButton { Kind = BtnStyle.Primary, Dock = DockStyle.Fill, Margin = btnMargin };
        _btnApply.Click += async (_, _) => await ApplySelectedPresetAsync();
        _btnCapture = new ModernButton { Kind = BtnStyle.Secondary, Dock = DockStyle.Fill, Margin = btnMargin };
        _btnCapture.Click += (_, _) => CaptureCurrentAsPreset();
        _btnDelete = new ModernButton { Kind = BtnStyle.Danger, Dock = DockStyle.Fill, Margin = btnMargin };
        _btnDelete.Click += (_, _) => DeleteSelectedPreset();
        btnTable.Controls.Add(_btnApply, 0, 0);
        btnTable.Controls.Add(_btnCapture, 0, 1);
        btnTable.Controls.Add(_btnDelete, 0, 2);

        _titlePresets = MakeLabel(true, 8.5f, FontStyle.Bold);
        _titlePresets.Dock = DockStyle.Top;
        _titlePresets.Height = Px(30);
        _titlePresets.Padding = new Padding(Px(4), 0, 0, 0);

        var header = new Panel { Dock = DockStyle.Top, Height = Px(54) };
        var logo = new PictureBox
        {
            Image = CreateMonitorIcon().ToBitmap(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(Px(30), Px(30)),
            Location = new Point(Px(2), Px(8))
        };
        _lblBrand = MakeLabel(false, 13f, FontStyle.Bold);
        _lblBrand.Dock = DockStyle.None;
        _lblBrand.Location = new Point(Px(42), Px(8));
        _lblBrand.Size = new Size(Px(210), Px(32));
        _lblBrand.Text = "Monitor Switcher";
        header.Controls.Add(logo);
        header.Controls.Add(_lblBrand);

        _sidebar.Controls.Add(_lbPresets);
        _sidebar.Controls.Add(btnTable);
        _sidebar.Controls.Add(_titlePresets);
        _sidebar.Controls.Add(header);
    }

    private void BuildContent()
    {
        _content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = Padding.Empty,
            Padding = new Padding(Px(20))
        };
        _content.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(192)));
        _content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _content.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(132)));
        _content.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(26)));

        BuildMonitorsCard();
        BuildEditorCard();
        BuildSettingsCard();

        _lblStatus = MakeLabel(true, 9f);
        _lblStatus.Padding = new Padding(Px(4), 0, 0, 0);

        _content.Controls.Add(_cardMonitors, 0, 0);
        _content.Controls.Add(_cardEditor, 0, 1);
        _content.Controls.Add(_cardSettings, 0, 2);
        _content.Controls.Add(_lblStatus, 0, 3);
    }

    private CardPanel NewCard() => new()
    {
        Radius = Px(14),
        Dock = DockStyle.Fill,
        Margin = new Padding(0, 0, 0, Px(14)),
        Padding = new Padding(Px(18), Px(12), Px(18), Px(12))
    };

    private void BuildMonitorsCard()
    {
        _cardMonitors = NewCard();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(42)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var head = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(130)));

        _titleMonitors = MakeLabel(false, 11f, FontStyle.Bold);
        _btnRefreshMonitors = new ModernButton
        {
            Kind = BtnStyle.Secondary,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, Px(4), 0, Px(6))
        };
        _btnRefreshMonitors.Click += (_, _) => RefreshMonitorsList();
        head.Controls.Add(_titleMonitors, 0, 0);
        head.Controls.Add(_btnRefreshMonitors, 1, 0);

        _lvMonitors = new MonitorListView { Dock = DockStyle.Fill };
        for (int i = 0; i < 6; i++) _lvMonitors.Columns.Add("", 100);
        Track(_lvMonitors);

        layout.Controls.Add(head, 0, 0);
        layout.Controls.Add(_lvMonitors, 0, 1);
        _cardMonitors.Controls.Add(layout);
    }

    private void BuildEditorCard()
    {
        _cardEditor = NewCard();

        var edRoot = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        edRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(38)));
        edRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _titleEditor = MakeLabel(false, 11f, FontStyle.Bold);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Margin = Padding.Empty };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(118)));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(42)));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(42)));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(42)));
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(48)));

        _lblName = MakeLabel(true);
        _txtPresetName = new TextBox { BorderStyle = BorderStyle.None, Font = Theme.UiFont(9.5f) };
        fields.Controls.Add(_lblName, 0, 0);
        fields.Controls.Add(Wrap(_txtPresetName, Px(8), Px(10)), 1, 0);

        _lblHotkey = MakeLabel(true);
        var hkPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        hkPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        hkPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(96)));
        _txtHotkey = new TextBox { BorderStyle = BorderStyle.None, ReadOnly = true, ShortcutsEnabled = false, Font = Theme.UiFont(9.5f) };
        _txtHotkey.KeyDown += OnHotkeyBoxKeyDown;
        _btnClearHk = new ModernButton
        {
            Kind = BtnStyle.Secondary,
            Dock = DockStyle.Fill,
            Margin = new Padding(Px(8), Px(4), 0, Px(4))
        };
        _btnClearHk.Click += (_, _) =>
        {
            _pendingModifiers = 0;
            _pendingKey = 0;
            _pendingHotkeyText = "";
            _txtHotkey.Text = "";
        };
        hkPanel.Controls.Add(Wrap(_txtHotkey, Px(8), Px(10)), 0, 0);
        hkPanel.Controls.Add(_btnClearHk, 1, 0);
        fields.Controls.Add(_lblHotkey, 0, 1);
        fields.Controls.Add(hkPanel, 1, 1);

        _lblPrimary = MakeLabel(true);
        _cmbPrimaryMonitor = new ModernComboBox
        {
            Font = Theme.UiFont(9.5f)
        };
        _cmbPrimaryMonitor.SelectedIndexChanged += (_, _) =>
        {
            if (_loadingEditor) return;
            for (int i = 0; i < _editingMonitors.Count; i++)
                _editingMonitors[i].IsPrimary = i == _cmbPrimaryMonitor.SelectedIndex;
            _preview.Invalidate();
        };
        Track(_cmbPrimaryMonitor, combo: true);
        fields.Controls.Add(_lblPrimary, 0, 2);
        fields.Controls.Add(Wrap(_cmbPrimaryMonitor, Px(5), Px(6)), 1, 2);

        _lblEnabledMonitors = MakeLabel(true);
        _lblEnabledMonitors.TextAlign = ContentAlignment.TopLeft;
        _lblEnabledMonitors.Padding = new Padding(0, Px(10), 0, 0);
        _flowMonitorToggles = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty,
            Padding = new Padding(0, Px(2), 0, 0)
        };
        Track(_flowMonitorToggles);
        fields.Controls.Add(_lblEnabledMonitors, 0, 3);
        fields.Controls.Add(_flowMonitorToggles, 1, 3);

        _btnSavePreset = new ModernButton
        {
            Kind = BtnStyle.Primary,
            Dock = DockStyle.Right,
            Width = Px(220),
            Margin = new Padding(0, Px(6), 0, Px(2))
        };
        _btnSavePreset.Click += (_, _) => SaveCurrentEditorToPreset();
        var savePanel = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(0, Px(6), 0, Px(2)) };
        savePanel.Controls.Add(_btnSavePreset);
        fields.Controls.Add(savePanel, 1, 4);

        _preview = new LayoutPreview { Dock = DockStyle.Fill, Margin = new Padding(Px(20), Px(4), 0, Px(4)) };

        body.Controls.Add(fields, 0, 0);
        body.Controls.Add(_preview, 1, 0);

        edRoot.Controls.Add(_titleEditor, 0, 0);
        edRoot.Controls.Add(body, 0, 1);
        _cardEditor.Controls.Add(edRoot);
    }

    private void BuildSettingsCard()
    {
        _cardSettings = NewCard();
        _cardSettings.Margin = new Padding(0, 0, 0, Px(8));

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(30)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _titleSettings = MakeLabel(false, 11f, FontStyle.Bold);

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty
        };

        var toggleMargin = new Padding(0, Px(2), Px(26), Px(2));

        _chkStagedApply = new ToggleSwitch { Checked = _config.StagedApply, Margin = toggleMargin };
        _chkStagedApply.CheckedChanged += (_, _) => { _config.StagedApply = _chkStagedApply.Checked; _config.Save(); };

        _numStageDelay = new Stepper
        {
            Minimum = 100,
            Maximum = 3000,
            Increment = 50,
            Suffix = " ms",
            Value = Math.Clamp(_config.StageDelayMs, 100, 3000),
            Size = new Size(Px(132), Px(34)),
            Margin = new Padding(0, Px(2), Px(26), Px(2))
        };
        _numStageDelay.ValueChanged += (_, _) => { _config.StageDelayMs = _numStageDelay.Value; _config.Save(); };

        _chkConfirmKeep = new ToggleSwitch { Checked = _config.ConfirmBeforeKeep, Margin = toggleMargin };
        _chkConfirmKeep.CheckedChanged += (_, _) => { _config.ConfirmBeforeKeep = _chkConfirmKeep.Checked; _config.Save(); };

        _chkAutostart = new ToggleSwitch { Checked = AutostartManager.IsEnabled(), Margin = toggleMargin };
        _chkAutostart.CheckedChanged += (_, _) =>
        {
            AutostartManager.SetEnabled(_chkAutostart.Checked);
            RebuildTrayMenu();
        };

        string[] langCodes = ["en", "ru", "zh", "de", "fr", "es", "pt", "ro"];
        _lblLanguage = MakeLabel(true);
        _lblLanguage.Dock = DockStyle.None;
        _lblLanguage.Size = new Size(Px(84), Px(34));
        _lblLanguage.Margin = new Padding(0, Px(2), 0, Px(2));
        _cmbLanguage = new ModernComboBox { Font = Theme.UiFont(9.5f) };
        _cmbLanguage.Items.AddRange(["English", "Русский", "中文", "Deutsch", "Français", "Español", "Português", "Română"]);
        _cmbLanguage.SelectedIndex = Math.Max(0, Array.IndexOf(langCodes, _config.Language));
        _cmbLanguage.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressSettingsEvents) return;
            _config.Language = langCodes[Math.Clamp(_cmbLanguage.SelectedIndex, 0, langCodes.Length - 1)];
            _config.Save();
            ApplyLocalization();
            RefreshMonitorsList();
            RebuildTrayMenu();
        };
        Track(_cmbLanguage, combo: true);
        var langWrap = Wrap(_cmbLanguage, Px(5), Px(6));
        langWrap.Dock = DockStyle.None;
        langWrap.Size = new Size(Px(150), Px(34));
        langWrap.Margin = new Padding(0, Px(2), Px(26), Px(2));

        _lblTheme = MakeLabel(true);
        _lblTheme.Dock = DockStyle.None;
        _lblTheme.Size = new Size(Px(70), Px(34));
        _lblTheme.Margin = new Padding(0, Px(2), 0, Px(2));
        _cmbTheme = new ModernComboBox { Font = Theme.UiFont(9.5f) };
        _cmbTheme.Items.AddRange(["Dark", "Light"]);
        _cmbTheme.SelectedIndex = _config.Theme == "light" ? 1 : 0;
        _cmbTheme.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressSettingsEvents) return;
            _config.Theme = _cmbTheme.SelectedIndex == 1 ? "light" : "dark";
            _config.Save();
            ApplyTheme();
        };
        Track(_cmbTheme, combo: true);
        var themeWrap = Wrap(_cmbTheme, Px(5), Px(6));
        themeWrap.Dock = DockStyle.None;
        themeWrap.Size = new Size(Px(130), Px(34));
        themeWrap.Margin = new Padding(0, Px(2), Px(18), Px(2));

        _btnCheckUpdates = new ModernButton
        {
            Size = new Size(Px(165), Px(34)),
            Margin = new Padding(0, Px(2), Px(10), Px(2)),
            Font = Theme.UiFont(9f)
        };
        _btnCheckUpdates.Click += async (_, _) => await CheckForUpdatesAsync();

        _btnExportPresets = new ModernButton
        {
            Size = new Size(Px(140), Px(34)),
            Margin = new Padding(0, Px(2), Px(10), Px(2)),
            Font = Theme.UiFont(9f)
        };
        _btnExportPresets.Click += (_, _) => ExportPresets();

        _btnImportPresets = new ModernButton
        {
            Size = new Size(Px(140), Px(34)),
            Margin = new Padding(0, Px(2), 0, Px(2)),
            Font = Theme.UiFont(9f)
        };
        _btnImportPresets.Click += (_, _) => ImportPresets();

        flow.Controls.Add(_chkStagedApply);
        flow.Controls.Add(_numStageDelay);
        flow.Controls.Add(_chkConfirmKeep);
        flow.Controls.Add(_chkAutostart);
        flow.Controls.Add(_lblLanguage);
        flow.Controls.Add(langWrap);
        flow.Controls.Add(_lblTheme);
        flow.Controls.Add(themeWrap);
        flow.Controls.Add(_btnCheckUpdates);
        flow.Controls.Add(_btnExportPresets);
        flow.Controls.Add(_btnImportPresets);

        layout.Controls.Add(_titleSettings, 0, 0);
        layout.Controls.Add(flow, 0, 1);
        _cardSettings.Controls.Add(layout);
    }

    private void ApplyLocalization()
    {
        _suppressSettingsEvents = true;
        try
        {
            Text = T("WindowTitle");

            _titlePresets.Text = T("Presets").ToUpperInvariant();
            _btnCapture.Text = T("FromCurrent");
            _btnApply.Text = T("Apply");
            _btnDelete.Text = T("Delete");

            _titleMonitors.Text = T("ConnectedMonitors");
            _btnRefreshMonitors.Text = T("Refresh");
            _lvMonitors.Columns[0].Text = T("ColIndex");
            _lvMonitors.Columns[1].Text = T("ColMonitor");
            _lvMonitors.Columns[2].Text = T("ColStatus");
            _lvMonitors.Columns[3].Text = T("ColResolution");
            _lvMonitors.Columns[4].Text = T("ColPosition");
            _lvMonitors.Columns[5].Text = T("ColPrimary");

            _titleEditor.Text = T("PresetEditor");
            _lblName.Text = T("Name");
            _lblHotkey.Text = T("Hotkey");
            _txtHotkey.PlaceholderText = T("HotkeyPlaceholder");
            _btnClearHk.Text = T("Clear");
            _lblPrimary.Text = T("PrimaryMonitor");
            _lblEnabledMonitors.Text = T("EnabledMonitors");
            _btnSavePreset.Text = T("SavePreset");

            _titleSettings.Text = T("Settings");
            _chkStagedApply.Text = T("StagedApply");
            _chkConfirmKeep.Text = T("ConfirmKeep");
            _chkAutostart.Text = T("Autostart");
            _lblLanguage.Text = T("Language");
            _lblTheme.Text = T("Theme");
            _btnCheckUpdates.Text = T("CheckUpdates");
            _btnExportPresets.Text = T("ExportPresets");
            _btnImportPresets.Text = T("ImportPresets");

            int themeIdx = _cmbTheme.SelectedIndex;
            _cmbTheme.Items[0] = T("ThemeDark");
            _cmbTheme.Items[1] = T("ThemeLight");
            _cmbTheme.SelectedIndex = themeIdx;

            _lblStatus.Text = T("ReadyTray");
        }
        finally
        {
            _suppressSettingsEvents = false;
        }
    }

    private void ApplyTheme()
    {
        Theme.Set(_config.Theme != "light");

        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        _root.BackColor = Theme.Bg;
        _content.BackColor = Theme.Bg;
        _sidebar.BackColor = Theme.Sidebar;

        foreach (var card in new[] { _cardMonitors, _cardEditor, _cardSettings })
            card.BackColor = Theme.Card;
        foreach (var w in _inputWrappers)
            w.BackColor = Theme.Input;

        foreach (var tb in new[] { _txtPresetName, _txtHotkey })
        {
            tb.BackColor = Theme.Input;
            tb.ForeColor = Theme.Text;
        }
        foreach (var cmb in new[] { _cmbPrimaryMonitor, _cmbLanguage, _cmbTheme })
        {
            cmb.BackColor = Theme.Input;
            cmb.ForeColor = Theme.Text;
        }

        _lbPresets.BackColor = Theme.Sidebar;
        _lbPresets.ForeColor = Theme.Text;
        _lvMonitors.BackColor = Theme.Card;
        _lvMonitors.ForeColor = Theme.Text;
        _flowMonitorToggles.BackColor = Theme.Card;

        foreach (var l in _titleLabels) l.ForeColor = Theme.Text;
        foreach (var l in _mutedLabels) l.ForeColor = Theme.Muted;

        _trayMenu.BackColor = Theme.Card;
        _trayMenu.ForeColor = Theme.Text;

        foreach (var (c, combo) in _nativeThemed)
            if (c.IsHandleCreated) Native.ThemeControl(c, Theme.Dark, combo);
        if (IsHandleCreated) Native.StyleWindow(Handle, Theme.Dark, Theme.Bg, Theme.Text);

        InvalidateTree(this);
    }

    private static void InvalidateTree(Control c)
    {
        c.Invalidate();
        foreach (Control child in c.Controls) InvalidateTree(child);
    }

    private void RefreshMonitorsList()
    {
        _lvMonitors.BeginUpdate();
        _lvMonitors.Items.Clear();
        try
        {
            var monitors = DisplayManager.GetConnectedMonitors();
            for (int i = 0; i < monitors.Count; i++)
            {
                var m = monitors[i];
                var item = new ListViewItem((i + 1).ToString()) { Tag = (m.IsActive, m.IsPrimary) };
                item.SubItems.Add(m.FriendlyName);
                item.SubItems.Add(m.IsActive ? T("Active") : T("Disabled"));
                item.SubItems.Add(m.IsActive ? $"{m.Width}x{m.Height} @{m.RefreshRateHz}Hz" : "—");
                item.SubItems.Add(m.IsActive ? $"{m.PosX}, {m.PosY}" : "—");
                item.SubItems.Add(m.IsPrimary ? T("Yes") : T("No"));
                _lvMonitors.Items.Add(item);
            }
        }
        catch (Exception ex)
        {
            SetStatus($"{T("Error")}: {ex.Message}");
        }
        finally
        {
            _lvMonitors.EndUpdate();
            _lvMonitors.FitColumns();
        }
    }

    private void RefreshPresetsList()
    {
        int prevIdx = _lbPresets.SelectedIndex;
        _lbPresets.BeginUpdate();
        _lbPresets.Items.Clear();
        foreach (var p in _config.Presets)
            _lbPresets.Items.Add(p);
        _lbPresets.EndUpdate();

        if (_lbPresets.Items.Count > 0)
            _lbPresets.SelectedIndex = Math.Clamp(prevIdx, 0, _lbPresets.Items.Count - 1);
        else
            ClearEditor();
    }

    private void ClearEditor()
    {
        _loadingEditor = true;
        try
        {
            _txtPresetName.Text = "";
            _txtHotkey.Text = "";
            _pendingModifiers = 0;
            _pendingKey = 0;
            _pendingHotkeyText = "";
            _editingMonitors = new List<PresetMonitorConfig>();
            ClearToggles();
            _cmbPrimaryMonitor.Items.Clear();
            _preview.SetMonitors(null);
        }
        finally
        {
            _loadingEditor = false;
        }
    }

    private void ClearToggles()
    {
        foreach (var c in _flowMonitorToggles.Controls.Cast<Control>().ToList())
        {
            _flowMonitorToggles.Controls.Remove(c);
            c.Dispose();
        }
    }

    private void CaptureCurrentAsPreset()
    {
        try
        {
            var layout = DisplayManager.CaptureCurrentLayout();
            var preset = new DisplayPreset
            {
                Name = $"Preset {_config.Presets.Count + 1}",
                Monitors = layout
            };
            _config.Presets.Add(preset);
            _config.Save();
            RefreshPresetsList();
            _lbPresets.SelectedIndex = _config.Presets.Count - 1;
            RebuildTrayMenu();
            SetStatus(string.Format(T("PresetCreated"), preset.Name));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, T("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadSelectedPresetToEditor()
    {
        int idx = _lbPresets.SelectedIndex;
        if (idx < 0 || idx >= _config.Presets.Count)
        {
            ClearEditor();
            return;
        }

        var preset = _config.Presets[idx];

        _loadingEditor = true;
        try
        {
            _txtPresetName.Text = preset.Name;
            _pendingModifiers = preset.HotkeyModifiers;
            _pendingKey = preset.HotkeyKey;
            _pendingHotkeyText = preset.HotkeyText;
            _txtHotkey.Text = preset.HotkeyText;

            _editingMonitors = preset.Monitors.Select(m => new PresetMonitorConfig
            {
                DevicePath = m.DevicePath,
                FriendlyName = m.FriendlyName,
                TargetId = m.TargetId,
                Enabled = m.Enabled,
                IsPrimary = m.IsPrimary,
                PosX = m.PosX,
                PosY = m.PosY,
                Width = m.Width,
                Height = m.Height,
                RefreshRateHz = m.RefreshRateHz
            }).ToList();

            _flowMonitorToggles.SuspendLayout();
            ClearToggles();
            _cmbPrimaryMonitor.Items.Clear();

            int primaryIdx = 0;
            for (int i = 0; i < _editingMonitors.Count; i++)
            {
                var m = _editingMonitors[i];

                var toggle = new ToggleSwitch
                {
                    Text = $"{i + 1}. {m.FriendlyName}",
                    Checked = m.Enabled,
                    Tag = i,
                    Margin = new Padding(0, Px(3), Px(22), Px(3))
                };
                toggle.CheckedChanged += (_, _) =>
                {
                    if (_loadingEditor) return;
                    int k = (int)toggle.Tag!;
                    if (k >= 0 && k < _editingMonitors.Count)
                        _editingMonitors[k].Enabled = toggle.Checked;
                    _preview.Invalidate();
                };
                _flowMonitorToggles.Controls.Add(toggle);

                _cmbPrimaryMonitor.Items.Add($"{i + 1}. {m.FriendlyName}");
                if (m.IsPrimary) primaryIdx = i;
            }
            _flowMonitorToggles.ResumeLayout();

            if (_cmbPrimaryMonitor.Items.Count > 0)
                _cmbPrimaryMonitor.SelectedIndex = primaryIdx;

            _preview.SetMonitors(_editingMonitors);
        }
        finally
        {
            _loadingEditor = false;
        }
    }

    private void SaveCurrentEditorToPreset()
    {
        int idx = _lbPresets.SelectedIndex;
        if (idx < 0 || idx >= _config.Presets.Count) return;

        var preset = _config.Presets[idx];
        preset.Name = string.IsNullOrWhiteSpace(_txtPresetName.Text) ? "Preset" : _txtPresetName.Text.Trim();
        preset.HotkeyModifiers = _pendingModifiers;
        preset.HotkeyKey = _pendingKey;
        preset.HotkeyText = _pendingHotkeyText;

        for (int i = 0; i < _editingMonitors.Count && i < _flowMonitorToggles.Controls.Count; i++)
        {
            _editingMonitors[i].Enabled = ((ToggleSwitch)_flowMonitorToggles.Controls[i]).Checked;
            _editingMonitors[i].IsPrimary = (_cmbPrimaryMonitor.SelectedIndex == i);
        }

        if (!_editingMonitors.Any(m => m.Enabled))
        {
            MessageBox.Show(this, T("NeedOneMonitor"), T("Warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        preset.Monitors = _editingMonitors;
        _config.Save();
        RefreshPresetsList();
        RegisterAllHotkeys();
        RebuildTrayMenu();
        SetStatus(string.Format(T("PresetSaved"), preset.Name));
    }

    private void DeleteSelectedPreset()
    {
        int idx = _lbPresets.SelectedIndex;
        if (idx < 0 || idx >= _config.Presets.Count) return;

        var preset = _config.Presets[idx];
        _config.Presets.RemoveAt(idx);
        _config.Save();
        RefreshPresetsList();
        RegisterAllHotkeys();
        RebuildTrayMenu();
        SetStatus(string.Format(T("PresetDeleted"), preset.Name));
    }

    private void OnHotkeyBoxKeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;

        if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)
            return;

        uint mods = 0;
        var parts = new List<string>();
        if (e.Control) { mods |= HotkeyManager.MOD_CONTROL; parts.Add("Ctrl"); }
        if (e.Alt) { mods |= HotkeyManager.MOD_ALT; parts.Add("Alt"); }
        if (e.Shift) { mods |= HotkeyManager.MOD_SHIFT; parts.Add("Shift"); }

        if (mods == 0)
        {
            SetStatus(T("NeedModifier"));
            return;
        }

        _pendingModifiers = mods;
        _pendingKey = (uint)e.KeyCode;
        parts.Add(e.KeyCode.ToString());
        _pendingHotkeyText = string.Join("+", parts);
        _txtHotkey.Text = _pendingHotkeyText;
    }

    private void RegisterAllHotkeys()
    {
        _hotkeyManager.RegisterPresets(_config.Presets, out var failed);
        if (failed.Count > 0)
            SetStatus($"Hotkey failed: {string.Join(", ", failed)}");
    }

    private async void OnHotkeyPressed(string presetId)
    {
        var preset = _config.Presets.FirstOrDefault(p => p.Id == presetId);
        if (preset != null)
            await ApplyPresetAsync(preset);
    }

    private async Task ApplySelectedPresetAsync()
    {
        int idx = _lbPresets.SelectedIndex;
        if (idx < 0 || idx >= _config.Presets.Count) return;
        await ApplyPresetAsync(_config.Presets[idx]);
    }

    private async Task ApplyPresetAsync(DisplayPreset preset)
    {
        if (_isApplying) return;
        _isApplying = true;

        try
        {
            List<PresetMonitorConfig>? rollbackLayout = _config.ConfirmBeforeKeep
                ? DisplayManager.CaptureCurrentLayout()
                : null;

            var (success, message) = await DisplayManager.ApplyPresetAsync(
                preset.Monitors,
                _config.StagedApply,
                _config.StageDelayMs,
                stage => SetStatus(stage));

            if (!success)
            {
                SetStatus($"{T("Error")}: {message}");
                _trayIcon.ShowBalloonTip(3000, "Monitor Switcher", $"{T("Error")}: {message}", ToolTipIcon.Error);
                return;
            }

            if (_config.ConfirmBeforeKeep && rollbackLayout != null)
            {
                bool kept = ShowKeepConfirmationDialog(preset.Name);
                if (!kept)
                {
                    SetStatus(T("Reverting"));
                    await DisplayManager.ApplyPresetAsync(rollbackLayout, _config.StagedApply, _config.StageDelayMs);
                    SetStatus(T("Reverted"));
                    RefreshMonitorsList();
                    return;
                }
            }

            _config.LastAppliedPresetId = preset.Id;
            _config.Save();
            RebuildTrayMenu();
            RefreshMonitorsList();
            _lbPresets.Invalidate();
            SetStatus(string.Format(T("PresetApplied"), preset.Name));
        }
        finally
        {
            _isApplying = false;
        }
    }

    private bool ShowKeepConfirmationDialog(string presetName)
    {
        using var dlg = new Form
        {
            Text = T("ConfirmTitle"),
            ClientSize = new Size(Px(420), Px(176)),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            TopMost = true,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f)
        };
        dlg.HandleCreated += (_, _) => Native.StyleWindow(dlg.Handle, Theme.Dark, Theme.Card, Theme.Text);

        int secondsLeft = 10;
        var lbl = new Label
        {
            Text = string.Format(T("ConfirmPrompt"), presetName, secondsLeft),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.UiFont(10.5f),
            Padding = new Padding(Px(18)),
            UseMnemonic = false
        };

        var btnKeep = new ModernButton
        {
            Text = T("Keep"),
            Kind = BtnStyle.Primary,
            DialogResult = DialogResult.OK,
            Size = new Size(Px(130), Px(40)),
            Margin = new Padding(Px(10), 0, 0, 0)
        };
        var btnRevert = new ModernButton
        {
            Text = T("Revert"),
            Kind = BtnStyle.Secondary,
            DialogResult = DialogResult.Cancel,
            Size = new Size(Px(130), Px(40)),
            Margin = new Padding(0)
        };

        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = Px(68),
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(Px(18), Px(12), Px(18), Px(12))
        };
        bar.Controls.Add(btnKeep);
        bar.Controls.Add(btnRevert);

        var timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += (_, _) =>
        {
            secondsLeft--;
            if (secondsLeft <= 0)
            {
                timer.Stop();
                dlg.DialogResult = DialogResult.Cancel;
                dlg.Close();
            }
            else
            {
                lbl.Text = string.Format(T("ConfirmPrompt"), presetName, secondsLeft);
            }
        };
        dlg.FormClosed += (_, _) => timer.Dispose();
        timer.Start();

        dlg.Controls.Add(lbl);
        dlg.Controls.Add(bar);
        dlg.AcceptButton = btnKeep;
        dlg.CancelButton = btnRevert;
        return dlg.ShowDialog(this) == DialogResult.OK;
    }

    private void RebuildTrayMenu()
    {
        _trayMenu.Items.Clear();

        if (_config.Presets.Count == 0)
        {
            _trayMenu.Items.Add(new ToolStripMenuItem(T("NoPresets")) { Enabled = false });
        }
        else
        {
            foreach (var preset in _config.Presets)
            {
                string label = string.IsNullOrEmpty(preset.HotkeyText)
                    ? preset.Name
                    : $"{preset.Name} ({preset.HotkeyText})";

                var item = new ToolStripMenuItem(label) { Checked = preset.Id == _config.LastAppliedPresetId };
                item.Click += async (_, _) => await ApplyPresetAsync(preset);
                _trayMenu.Items.Add(item);
            }
        }

        _trayMenu.Items.Add(new ToolStripSeparator());

        var openItem = new ToolStripMenuItem(T("OpenSettings"));
        openItem.Click += (_, _) => ShowMainWindow();
        _trayMenu.Items.Add(openItem);

        var autostartItem = new ToolStripMenuItem(T("Autostart")) { Checked = AutostartManager.IsEnabled() };
        autostartItem.Click += (_, _) =>
        {
            bool next = !AutostartManager.IsEnabled();
            AutostartManager.SetEnabled(next);
            _chkAutostart.Checked = next;
            RebuildTrayMenu();
        };
        _trayMenu.Items.Add(autostartItem);

        _trayMenu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem(T("Exit"));
        exitItem.Click += (_, _) =>
        {
            _allowExit = true;
            _trayIcon.Visible = false;
            Application.Exit();
        };
        _trayMenu.Items.Add(exitItem);
    }

    private void ShowMainWindow()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = FormWindowState.Normal;
        Activate();
        RefreshMonitorsList();
    }

    private void SetStatus(string text)
    {
        if (InvokeRequired)
            BeginInvoke(() => _lblStatus.Text = text);
        else
            _lblStatus.Text = text;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            ShowInTaskbar = false;
            return;
        }
        _hotkeyManager.Dispose();
        _trayIcon.Dispose();
        base.OnFormClosing(e);
    }

    private void ExportPresets()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            FileName = "monitorswitcher-presets.json"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        string json = System.Text.Json.JsonSerializer.Serialize(_config.Presets, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
        File.WriteAllText(dlg.FileName, json);
        MessageBox.Show(this, T("ExportSuccess"), "Monitor Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ImportPresets()
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            string json = File.ReadAllText(dlg.FileName);
            var imported = System.Text.Json.JsonSerializer.Deserialize<List<DisplayPreset>>(json);
            if (imported == null || imported.Count == 0)
            {
                MessageBox.Show(this, string.Format(T("ImportFailed"), "Empty file"), T("Error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            foreach (var p in imported)
            {
                if (string.IsNullOrWhiteSpace(p.Id) || _config.Presets.Any(x => x.Id == p.Id))
                {
                    p.Id = Guid.NewGuid().ToString("N");
                }
                _config.Presets.Add(p);
            }

            _config.Save();
            RefreshPresetsList();
            RegisterAllHotkeys();
            RebuildTrayMenu();
            MessageBox.Show(this, string.Format(T("ImportSuccess"), imported.Count), "Monitor Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, string.Format(T("ImportFailed"), ex.Message), T("Error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        _btnCheckUpdates.Enabled = false;
        _btnCheckUpdates.Text = T("CheckingUpdates");
        try
        {
            var res = await UpdateChecker.CheckAsync();
            if (res.HasUpdate)
            {
                var answer = MessageBox.Show(
                    this,
                    string.Format(T("UpdateAvailable"), res.LatestVersion, res.CurrentVersion),
                    "Monitor Switcher",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);
                if (answer == DialogResult.Yes && !string.IsNullOrEmpty(res.ReleaseUrl))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(res.ReleaseUrl)
                    {
                        UseShellExecute = true
                    });
                }
            }
            else
            {
                MessageBox.Show(
                    this,
                    string.Format(T("UpToDate"), res.CurrentVersion),
                    "Monitor Switcher",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                string.Format(T("UpdateCheckFailed"), ex.Message),
                T("Error"),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        finally
        {
            _btnCheckUpdates.Text = T("CheckUpdates");
            _btnCheckUpdates.Enabled = true;
        }
    }

    private static Icon CreateMonitorIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);

        using var borderPen = new Pen(Color.FromArgb(91, 127, 255), 2.5f);
        using var fillBrush = new SolidBrush(Color.FromArgb(30, 30, 35));
        using var accentBrush = new SolidBrush(Color.FromArgb(140, 165, 255));

        g.FillRectangle(fillBrush, 3, 5, 26, 18);
        g.DrawRectangle(borderPen, 3, 5, 26, 18);
        g.FillRectangle(accentBrush, 7, 9, 8, 10);
        g.FillRectangle(accentBrush, 17, 9, 8, 10);
        g.FillRectangle(borderPen.Brush, 13, 24, 6, 3);
        g.FillRectangle(borderPen.Brush, 9, 27, 14, 2);

        return Icon.FromHandle(bmp.GetHicon());
    }
}
