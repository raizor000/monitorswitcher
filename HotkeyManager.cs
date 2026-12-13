using System.Runtime.InteropServices;

namespace MonitorSwitcher;

public sealed class HotkeyManager : NativeWindow, IDisposable
{
    private const int WM_HOTKEY = 0x0312;

    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly Dictionary<int, string> _registered = new();
    private int _nextId = 100;

    public event Action<string>? HotkeyPressed;

    public HotkeyManager()
    {
        CreateHandle(new CreateParams());
    }

    public void RegisterPresets(IEnumerable<DisplayPreset> presets, out List<string> failedPresets)
    {
        UnregisterAll();
        failedPresets = new List<string>();

        foreach (var preset in presets)
        {
            if (preset.HotkeyKey == 0) continue;

            int id = _nextId++;
            uint mods = preset.HotkeyModifiers | MOD_NOREPEAT;
            if (RegisterHotKey(Handle, id, mods, preset.HotkeyKey))
            {
                _registered[id] = preset.Id;
            }
            else
            {
                failedPresets.Add($"{preset.Name} ({preset.HotkeyText})");
            }
        }
    }

    public void UnregisterAll()
    {
        foreach (int id in _registered.Keys)
        {
            UnregisterHotKey(Handle, id);
        }
        _registered.Clear();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (_registered.TryGetValue(id, out string? presetId))
            {
                HotkeyPressed?.Invoke(presetId);
            }
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        UnregisterAll();
        DestroyHandle();
    }
}
