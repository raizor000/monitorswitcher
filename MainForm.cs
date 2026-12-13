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

    // UI Controls
    private GroupBox _grpMonitors = null!;
    private GroupBox _grpPresets = null!;
    private GroupBox _grpEditor = null!;
    private GroupBox _grpSettings = null!;
    private ListView _lvMonitors = null!;
    private Button _btnRefreshMonitors = null!;
    private ListBox _lbPresets = null!;
    private Button _btnCapture = null!;
    private Button _btnApply = null!;
    private Button _btnDelete = null!;
    private Label _lblName = null!;
    private Label _lblHotkey = null!;
    private Label _lblPrimary = null!;
    private Label _lblEnabledMonitors = null!;
    private TextBox _txtPresetName = null!;
    private TextBox _txtHotkey = null!;
    private Button _btnClearHk = null!;
    private CheckedListBox _clbPresetMonitors = null!;
    private ComboBox _cmbPrimaryMonitor = null!;
    private Button _btnSavePreset = null!;
    private CheckBox _chkStagedApply = null!;
    private NumericUpDown _numStageDelay = null!;
    private CheckBox _chkConfirmKeep = null!;
    private CheckBox _chkAutostart = null!;
    private Label _lblLanguage = null!;
    private ComboBox _cmbLanguage = null!;
    private Label _lblTheme = null!;
    private ComboBox _cmbTheme = null!;
    private Label _lblStatus = null!;

    private uint _pendingModifiers;
    private uint _pendingKey;
    private string _pendingHotkeyText = "";
    private List<PresetMonitorConfig> _editingMonitors = new();

    public MainForm(bool startMinimized)
    {
        _config = AppConfig.Load();
        _hotkeyManager = new HotkeyManager();
        _hotkeyManager.HotkeyPressed += OnHotkeyPressed;

        _trayMenu = new ContextMenuStrip();
        _trayIcon = new NotifyIcon
        {
            Icon = CreateMonitorIcon(),
            Text = "Monitor Switcher",
            ContextMenuStrip = _trayMenu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => ShowMainWindow();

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

    private void InitializeUI()
    {
        Size = new Size(920, 650);
        MinimumSize = new Size(840, 590);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        Icon = CreateMonitorIcon();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 4,
            ColumnCount = 1
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 165));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        // 1. Connected Monitors
        _grpMonitors = new GroupBox { Dock = DockStyle.Fill };
        var monLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(8) };
        monLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        monLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));

        _lvMonitors = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = false,
            BorderStyle = BorderStyle.FixedSingle
        };
        for (int i = 0; i < 6; i++) _lvMonitors.Columns.Add("", i switch { 0 => 35, 1 => 230, 2 => 95, 3 => 130, 4 => 105, _ => 85 });

        _btnRefreshMonitors = new Button { Dock = DockStyle.Top, Height = 34 };
        _btnRefreshMonitors.Click += (_, _) => RefreshMonitorsList();

        monLayout.Controls.Add(_lvMonitors, 0, 0);
        monLayout.Controls.Add(_btnRefreshMonitors, 1, 0);
        _grpMonitors.Controls.Add(monLayout);
        root.Controls.Add(_grpMonitors, 0, 0);

        // 2. Presets & Editor
        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 280, FixedPanel = FixedPanel.Panel1 };

        _grpPresets = new GroupBox { Dock = DockStyle.Fill };
        var presetLeftLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Padding = new Padding(8) };
        presetLeftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        presetLeftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));

        _lbPresets = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle };
        _lbPresets.SelectedIndexChanged += (_, _) => LoadSelectedPresetToEditor();

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 4, 0, 0) };
        _btnCapture = new Button { Width = 120, Height = 32 };
        _btnCapture.Click += (_, _) => CaptureCurrentAsPreset();
        _btnApply = new Button { Width = 120, Height = 32 };
        _btnApply.Click += async (_, _) => await ApplySelectedPresetAsync();
        _btnDelete = new Button { Width = 120, Height = 32 };
        _btnDelete.Click += (_, _) => DeleteSelectedPreset();

        btnPanel.Controls.AddRange([_btnCapture, _btnApply, _btnDelete]);
        presetLeftLayout.Controls.Add(_lbPresets, 0, 0);
        presetLeftLayout.Controls.Add(btnPanel, 0, 1);
        _grpPresets.Controls.Add(presetLeftLayout);
        split.Panel1.Controls.Add(_grpPresets);

        _grpEditor = new GroupBox { Dock = DockStyle.Fill };
        var edLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(10) };
        edLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        edLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        edLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        edLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        edLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        edLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        edLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

        _lblName = new Label { TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill };
        _txtPresetName = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
        edLayout.Controls.Add(_lblName, 0, 0);
        edLayout.Controls.Add(_txtPresetName, 1, 0);

        _lblHotkey = new Label { TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill };
        var hkPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        hkPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        hkPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        _txtHotkey = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.FixedSingle };
        _txtHotkey.KeyDown += OnHotkeyBoxKeyDown;
        _btnClearHk = new Button { Dock = DockStyle.Fill };
        _btnClearHk.Click += (_, _) =>
        {
            _pendingModifiers = 0;
            _pendingKey = 0;
            _pendingHotkeyText = "";
            _txtHotkey.Text = "";
        };
        hkPanel.Controls.Add(_txtHotkey, 0, 0);
        hkPanel.Controls.Add(_btnClearHk, 1, 0);
        edLayout.Controls.Add(_lblHotkey, 0, 1);
        edLayout.Controls.Add(hkPanel, 1, 1);

        _lblPrimary = new Label { TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill };
        _cmbPrimaryMonitor = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
        edLayout.Controls.Add(_lblPrimary, 0, 2);
        edLayout.Controls.Add(_cmbPrimaryMonitor, 1, 2);

        _lblEnabledMonitors = new Label { TextAlign = ContentAlignment.TopLeft, Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 0) };
        _clbPresetMonitors = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, BorderStyle = BorderStyle.FixedSingle };
        edLayout.Controls.Add(_lblEnabledMonitors, 0, 3);
        edLayout.Controls.Add(_clbPresetMonitors, 1, 3);

        _btnSavePreset = new Button { Dock = DockStyle.Right, Width = 210, Height = 34 };
        _btnSavePreset.Click += (_, _) => SaveCurrentEditorToPreset();
        edLayout.Controls.Add(_btnSavePreset, 1, 4);

        _grpEditor.Controls.Add(edLayout);
        split.Panel2.Controls.Add(_grpEditor);
        root.Controls.Add(split, 0, 1);

        // 3. Global Settings
        _grpSettings = new GroupBox { Dock = DockStyle.Fill };
        var setFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 4), WrapContents = true };

        _chkStagedApply = new CheckBox { AutoSize = true, Checked = _config.StagedApply, Margin = new Padding(3, 6, 3, 3) };
        _chkStagedApply.CheckedChanged += (_, _) => { _config.StagedApply = _chkStagedApply.Checked; _config.Save(); };

        _numStageDelay = new NumericUpDown
        {
            Minimum = 100, Maximum = 3000, Increment = 50,
            Value = Math.Clamp(_config.StageDelayMs, 100, 3000),
            Width = 65, Margin = new Padding(0, 3, 15, 3), BorderStyle = BorderStyle.FixedSingle
        };
        _numStageDelay.ValueChanged += (_, _) => { _config.StageDelayMs = (int)_numStageDelay.Value; _config.Save(); };

        _chkConfirmKeep = new CheckBox { AutoSize = true, Checked = _config.ConfirmBeforeKeep, Margin = new Padding(3, 6, 15, 3) };
        _chkConfirmKeep.CheckedChanged += (_, _) => { _config.ConfirmBeforeKeep = _chkConfirmKeep.Checked; _config.Save(); };

        _chkAutostart = new CheckBox { AutoSize = true, Checked = AutostartManager.IsEnabled(), Margin = new Padding(3, 6, 15, 3) };
        _chkAutostart.CheckedChanged += (_, _) =>
        {
            AutostartManager.SetEnabled(_chkAutostart.Checked);
            RebuildTrayMenu();
        };

        _lblLanguage = new Label { AutoSize = true, Margin = new Padding(3, 7, 3, 3) };
        _cmbLanguage = new ComboBox { Width = 110, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 3, 15, 3) };
        string[] langCodes = ["en", "ru", "zh", "de", "fr", "es", "pt", "ro"];
        _cmbLanguage.Items.AddRange(["English", "Русский", "中文", "Deutsch", "Français", "Español", "Português", "Română"]);
        _cmbLanguage.SelectedIndex = Math.Max(0, Array.IndexOf(langCodes, _config.Language));
        _cmbLanguage.SelectedIndexChanged += (_, _) =>
        {
            _config.Language = langCodes[Math.Clamp(_cmbLanguage.SelectedIndex, 0, langCodes.Length - 1)];
            _config.Save();
            ApplyLocalization();
            RefreshMonitorsList();
            RebuildTrayMenu();
        };

        _lblTheme = new Label { AutoSize = true, Margin = new Padding(3, 7, 3, 3) };
        _cmbTheme = new ComboBox { Width = 95, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 3, 3, 3) };
        _cmbTheme.Items.AddRange(["Dark", "Light"]);
        _cmbTheme.SelectedIndex = _config.Theme == "light" ? 1 : 0;
        _cmbTheme.SelectedIndexChanged += (_, _) =>
        {
            _config.Theme = _cmbTheme.SelectedIndex == 1 ? "light" : "dark";
            _config.Save();
            ApplyTheme();
        };

        setFlow.Controls.AddRange([_chkStagedApply, _numStageDelay, _chkConfirmKeep, _chkAutostart, _lblLanguage, _cmbLanguage, _lblTheme, _cmbTheme]);
        _grpSettings.Controls.Add(setFlow);
        root.Controls.Add(_grpSettings, 0, 2);

        // 4. Status Bar
        _lblStatus = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        root.Controls.Add(_lblStatus, 0, 3);

        Controls.Add(root);
    }

    private void ApplyLocalization()
    {
        Text = T("WindowTitle");
        _grpMonitors.Text = T("ConnectedMonitors");
        _btnRefreshMonitors.Text = T("Refresh");
        _lvMonitors.Columns[0].Text = T("ColIndex");
        _lvMonitors.Columns[1].Text = T("ColMonitor");
        _lvMonitors.Columns[2].Text = T("ColStatus");
        _lvMonitors.Columns[3].Text = T("ColResolution");
        _lvMonitors.Columns[4].Text = T("ColPosition");
        _lvMonitors.Columns[5].Text = T("ColPrimary");

        _grpPresets.Text = T("Presets");
        _btnCapture.Text = T("FromCurrent");
        _btnApply.Text = T("Apply");
        _btnDelete.Text = T("Delete");

        _grpEditor.Text = T("PresetEditor");
        _lblName.Text = T("Name");
        _lblHotkey.Text = T("Hotkey");
        _txtHotkey.PlaceholderText = T("HotkeyPlaceholder");
        _btnClearHk.Text = T("Clear");
        _lblPrimary.Text = T("PrimaryMonitor");
        _lblEnabledMonitors.Text = T("EnabledMonitors");
        _btnSavePreset.Text = T("SavePreset");

        _grpSettings.Text = T("Settings");
        _chkStagedApply.Text = T("StagedApply");
        _chkConfirmKeep.Text = T("ConfirmKeep");
        _chkAutostart.Text = T("Autostart");
        _lblLanguage.Text = T("Language");
        _lblTheme.Text = T("Theme");

        int themeIdx = _cmbTheme.SelectedIndex;
        _cmbTheme.Items[0] = T("ThemeDark");
        _cmbTheme.Items[1] = T("ThemeLight");
        _cmbTheme.SelectedIndex = themeIdx;

        _lblStatus.Text = T("ReadyTray");
    }

    private void ApplyTheme()
    {
        bool dark = _config.Theme != "light";
        Color bg = dark ? Color.FromArgb(24, 26, 31) : Color.FromArgb(245, 247, 250);
        Color surface = dark ? Color.FromArgb(33, 36, 43) : Color.White;
        Color fg = dark ? Color.FromArgb(235, 238, 245) : Color.FromArgb(28, 32, 38);
        Color mutedFg = dark ? Color.FromArgb(160, 168, 182) : Color.FromArgb(100, 108, 120);
        Color accent = Color.FromArgb(0, 122, 204);
        Color btnBg = dark ? Color.FromArgb(48, 52, 62) : Color.FromArgb(230, 234, 240);
        Color border = dark ? Color.FromArgb(58, 62, 74) : Color.FromArgb(208, 214, 222);

        BackColor = bg;
        ForeColor = fg;

        foreach (var grp in new[] { _grpMonitors, _grpPresets, _grpEditor, _grpSettings })
        {
            grp.ForeColor = fg;
            grp.BackColor = bg;
        }

        foreach (var list in new Control[] { _lvMonitors, _lbPresets, _clbPresetMonitors, _txtPresetName, _txtHotkey, _cmbPrimaryMonitor, _cmbLanguage, _cmbTheme, _numStageDelay })
        {
            list.BackColor = surface;
            list.ForeColor = fg;
        }

        foreach (var btn in new[] { _btnRefreshMonitors, _btnCapture, _btnDelete, _btnClearHk })
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = btnBg;
            btn.ForeColor = fg;
            btn.FlatAppearance.BorderColor = border;
            btn.FlatAppearance.BorderSize = 1;
            btn.Cursor = Cursors.Hand;
        }

        foreach (var primaryBtn in new[] { _btnApply, _btnSavePreset })
        {
            primaryBtn.FlatStyle = FlatStyle.Flat;
            primaryBtn.BackColor = accent;
            primaryBtn.ForeColor = Color.White;
            primaryBtn.FlatAppearance.BorderSize = 0;
            primaryBtn.Cursor = Cursors.Hand;
        }

        _lblStatus.ForeColor = mutedFg;
    }

    private void RefreshMonitorsList()
    {
        _lvMonitors.Items.Clear();
        try
        {
            var monitors = DisplayManager.GetConnectedMonitors();
            for (int i = 0; i < monitors.Count; i++)
            {
                var m = monitors[i];
                var item = new ListViewItem((i + 1).ToString());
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
    }

    private void RefreshPresetsList()
    {
        int prevIdx = _lbPresets.SelectedIndex;
        _lbPresets.Items.Clear();
        foreach (var p in _config.Presets)
        {
            string hk = string.IsNullOrEmpty(p.HotkeyText) ? "" : $" [{p.HotkeyText}]";
            _lbPresets.Items.Add($"{p.Name}{hk}");
        }
        if (_lbPresets.Items.Count > 0)
            _lbPresets.SelectedIndex = Math.Clamp(prevIdx, 0, _lbPresets.Items.Count - 1);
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
        if (idx < 0 || idx >= _config.Presets.Count) return;

        var preset = _config.Presets[idx];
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

        _clbPresetMonitors.Items.Clear();
        _cmbPrimaryMonitor.Items.Clear();

        int primaryIdx = 0;
        for (int i = 0; i < _editingMonitors.Count; i++)
        {
            var m = _editingMonitors[i];
            _clbPresetMonitors.Items.Add($"{i + 1}. {m.FriendlyName}", m.Enabled);
            _cmbPrimaryMonitor.Items.Add($"{i + 1}. {m.FriendlyName}");
            if (m.IsPrimary) primaryIdx = i;
        }
        if (_cmbPrimaryMonitor.Items.Count > 0)
            _cmbPrimaryMonitor.SelectedIndex = primaryIdx;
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

        for (int i = 0; i < _editingMonitors.Count && i < _clbPresetMonitors.Items.Count; i++)
        {
            _editingMonitors[i].Enabled = _clbPresetMonitors.GetItemChecked(i);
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
            Size = new Size(340, 145),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            TopMost = true,
            MaximizeBox = false,
            MinimizeBox = false
        };

        int secondsLeft = 10;
        var lbl = new Label
        {
            Text = string.Format(T("ConfirmPrompt"), presetName, secondsLeft),
            Dock = DockStyle.Top,
            Height = 55,
            TextAlign = ContentAlignment.MiddleCenter
        };
        var btnKeep = new Button { Text = T("Keep"), DialogResult = DialogResult.OK, Left = 60, Top = 65, Width = 100 };
        var btnRevert = new Button { Text = T("Revert"), DialogResult = DialogResult.Cancel, Left = 175, Top = 65, Width = 100 };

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
        timer.Start();

        dlg.Controls.AddRange([lbl, btnKeep, btnRevert]);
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

    private static Icon CreateMonitorIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);

        using var borderPen = new Pen(Color.FromArgb(0, 120, 215), 2.5f);
        using var fillBrush = new SolidBrush(Color.FromArgb(30, 30, 35));
        using var accentBrush = new SolidBrush(Color.FromArgb(0, 160, 255));

        g.FillRectangle(fillBrush, 3, 5, 26, 18);
        g.DrawRectangle(borderPen, 3, 5, 26, 18);
        g.FillRectangle(accentBrush, 7, 9, 8, 10);
        g.FillRectangle(accentBrush, 17, 9, 8, 10);
        g.FillRectangle(borderPen.Brush, 13, 24, 6, 3);
        g.FillRectangle(borderPen.Brush, 9, 27, 14, 2);

        return Icon.FromHandle(bmp.GetHicon());
    }
}
