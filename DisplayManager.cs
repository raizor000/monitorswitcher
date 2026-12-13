using System.Runtime.InteropServices;

namespace MonitorSwitcher;

public sealed class MonitorSnapshot
{
    public string DevicePath { get; set; } = "";
    public string FriendlyName { get; set; } = "";
    public uint TargetId { get; set; }
    public bool IsActive { get; set; }
    public bool IsPrimary { get; set; }
    public int PosX { get; set; }
    public int PosY { get; set; }
    public uint Width { get; set; }
    public uint Height { get; set; }
    public double RefreshRateHz { get; set; }
}

public sealed class PresetMonitorConfig
{
    public string DevicePath { get; set; } = "";
    public string FriendlyName { get; set; } = "";
    public uint TargetId { get; set; }
    public bool Enabled { get; set; } = true;
    public bool IsPrimary { get; set; }
    public int PosX { get; set; }
    public int PosY { get; set; }
    public uint Width { get; set; }
    public uint Height { get; set; }
    public double RefreshRateHz { get; set; }
}

public static class DisplayManager
{
    private const uint QDC_ALL_PATHS = 0x00000001;
    private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;

    private const uint SDC_APPLY = 0x00000080;
    private const uint SDC_USE_SUPPLIED_DISPLAY_CONFIG = 0x00000020;
    private const uint SDC_SAVE_TO_DATABASE = 0x00000200;
    private const uint SDC_ALLOW_CHANGES = 0x00000400;

    private const uint DISPLAYCONFIG_PATH_ACTIVE = 0x00000001;
    private const uint DISPLAYCONFIG_PATH_MODE_IDX_INVALID = 0xFFFFFFFF;

    private enum DISPLAYCONFIG_DEVICE_INFO_TYPE : uint
    {
        DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1,
        DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2,
    }

    private enum DISPLAYCONFIG_MODE_INFO_TYPE : uint
    {
        DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE = 1,
        DISPLAYCONFIG_MODE_INFO_TYPE_TARGET = 2,
        DISPLAYCONFIG_MODE_INFO_TYPE_DESKTOP_IMAGE = 3,
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;

        public bool Equals(LUID other) => LowPart == other.LowPart && HighPart == other.HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_RATIONAL
    {
        public uint Numerator;
        public uint Denominator;

        public double ToHz() => Denominator == 0 ? 0 : Math.Round((double)Numerator / Denominator, 2);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_2DREGION
    {
        public uint cx;
        public uint cy;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_VIDEO_SIGNAL_INFO
    {
        public ulong pixelRate;
        public DISPLAYCONFIG_RATIONAL hSyncFreq;
        public DISPLAYCONFIG_RATIONAL vSyncFreq;
        public DISPLAYCONFIG_2DREGION activeSize;
        public DISPLAYCONFIG_2DREGION totalSize;
        public uint videoStandard;
        public uint scanLineOrdering;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_TARGET_MODE
    {
        public DISPLAYCONFIG_VIDEO_SIGNAL_INFO targetVideoSignalInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINTL
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_SOURCE_MODE
    {
        public uint width;
        public uint height;
        public uint pixelFormat;
        public POINTL position;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_DESKTOP_IMAGE_INFO
    {
        public POINTL PathSourceSize;
        public RECT DesktopImageRegion;
        public RECT DesktopImageClip;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct DISPLAYCONFIG_MODE_INFO
    {
        [FieldOffset(0)] public DISPLAYCONFIG_MODE_INFO_TYPE infoType;
        [FieldOffset(4)] public uint id;
        [FieldOffset(8)] public LUID adapterId;
        [FieldOffset(16)] public DISPLAYCONFIG_TARGET_MODE targetMode;
        [FieldOffset(16)] public DISPLAYCONFIG_SOURCE_MODE sourceMode;
        [FieldOffset(16)] public DISPLAYCONFIG_DESKTOP_IMAGE_INFO desktopImageInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_SOURCE_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint outputTechnology;
        public uint rotation;
        public uint scaling;
        public DISPLAYCONFIG_RATIONAL refreshRate;
        public uint scanLineOrdering;
        public bool targetAvailable;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_INFO
    {
        public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
        public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_DEVICE_INFO_HEADER
    {
        public DISPLAYCONFIG_DEVICE_INFO_TYPE type;
        public uint size;
        public LUID adapterId;
        public uint id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAYCONFIG_TARGET_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint flags;
        public uint outputTechnology;
        public ushort edidManufactureId;
        public ushort edidProductCodeId;
        public uint connectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string monitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string monitorDevicePath;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] DISPLAYCONFIG_PATH_INFO[] pathInfoArray,
        ref uint numModeInfoArrayElements,
        [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    private static extern int SetDisplayConfig(
        uint numPathArrayElements,
        [In] DISPLAYCONFIG_PATH_INFO[] pathArray,
        uint numModeInfoArrayElements,
        [In] DISPLAYCONFIG_MODE_INFO[]? modeInfoArray,
        uint flags);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);

    private static (DISPLAYCONFIG_PATH_INFO[] paths, DISPLAYCONFIG_MODE_INFO[] modes) QueryConfig(uint flags)
    {
        int err = GetDisplayConfigBufferSizes(flags, out uint pathCount, out uint modeCount);
        if (err != 0)
            throw new InvalidOperationException($"GetDisplayConfigBufferSizes failed with error {err}");

        var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
        err = QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
        if (err != 0)
            throw new InvalidOperationException($"QueryDisplayConfig failed with error {err}");

        Array.Resize(ref paths, (int)pathCount);
        Array.Resize(ref modes, (int)modeCount);
        return (paths, modes);
    }

    private static (string friendlyName, string devicePath) GetTargetInfo(LUID adapterId, uint targetId)
    {
        var req = new DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                adapterId = adapterId,
                id = targetId
            }
        };

        int err = DisplayConfigGetDeviceInfo(ref req);
        if (err != 0)
            return ($"Monitor {targetId}", "");

        string name = string.IsNullOrWhiteSpace(req.monitorFriendlyDeviceName)
            ? $"Monitor {targetId}"
            : req.monitorFriendlyDeviceName.Trim();
        string path = req.monitorDevicePath?.Trim() ?? "";
        return (name, path);
    }

    public static List<MonitorSnapshot> GetConnectedMonitors()
    {
        var (allPaths, allModes) = QueryConfig(QDC_ALL_PATHS);
        var (activePaths, activeModes) = QueryConfig(QDC_ONLY_ACTIVE_PATHS);

        var result = new Dictionary<string, MonitorSnapshot>(StringComparer.OrdinalIgnoreCase);

        // First collect active monitors
        foreach (var path in activePaths)
        {
            if (!path.targetInfo.targetAvailable) continue;
            var (name, devPath) = GetTargetInfo(path.targetInfo.adapterId, path.targetInfo.id);
            string key = string.IsNullOrEmpty(devPath) ? $"{path.targetInfo.adapterId.LowPart}:{path.targetInfo.id}" : devPath;

            uint width = 0, height = 0;
            int posX = 0, posY = 0;
            if (path.sourceInfo.modeInfoIdx != DISPLAYCONFIG_PATH_MODE_IDX_INVALID &&
                path.sourceInfo.modeInfoIdx < activeModes.Length)
            {
                var sm = activeModes[path.sourceInfo.modeInfoIdx].sourceMode;
                width = sm.width;
                height = sm.height;
                posX = sm.position.x;
                posY = sm.position.y;
            }

            result[key] = new MonitorSnapshot
            {
                DevicePath = devPath,
                FriendlyName = name,
                TargetId = path.targetInfo.id,
                IsActive = true,
                IsPrimary = posX == 0 && posY == 0,
                PosX = posX,
                PosY = posY,
                Width = width,
                Height = height,
                RefreshRateHz = path.targetInfo.refreshRate.ToHz()
            };
        }

        // Then add available but inactive monitors
        foreach (var path in allPaths)
        {
            if (!path.targetInfo.targetAvailable) continue;
            var (name, devPath) = GetTargetInfo(path.targetInfo.adapterId, path.targetInfo.id);
            string key = string.IsNullOrEmpty(devPath) ? $"{path.targetInfo.adapterId.LowPart}:{path.targetInfo.id}" : devPath;
            if (result.ContainsKey(key)) continue;

            result[key] = new MonitorSnapshot
            {
                DevicePath = devPath,
                FriendlyName = name,
                TargetId = path.targetInfo.id,
                IsActive = false,
                IsPrimary = false,
                PosX = 0,
                PosY = 0,
                Width = 0,
                Height = 0,
                RefreshRateHz = path.targetInfo.refreshRate.ToHz()
            };
        }

        return result.Values.OrderByDescending(m => m.IsActive).ThenBy(m => m.PosX).ThenBy(m => m.FriendlyName).ToList();
    }

    public static List<PresetMonitorConfig> CaptureCurrentLayout()
    {
        return GetConnectedMonitors().Select(m => new PresetMonitorConfig
        {
            DevicePath = m.DevicePath,
            FriendlyName = m.FriendlyName,
            TargetId = m.TargetId,
            Enabled = m.IsActive,
            IsPrimary = m.IsPrimary,
            PosX = m.PosX,
            PosY = m.PosY,
            Width = m.Width,
            Height = m.Height,
            RefreshRateHz = m.RefreshRateHz
        }).ToList();
    }

    public static async Task<(bool success, string message)> ApplyPresetAsync(
        List<PresetMonitorConfig> targetMonitors,
        bool staged,
        int stageDelayMs = 450,
        Action<string>? onStage = null)
    {
        var enabledTargets = targetMonitors.Where(m => m.Enabled).ToList();
        if (enabledTargets.Count == 0)
            return (false, "At least one monitor must be enabled in a preset.");

        try
        {
            if (!staged)
            {
                onStage?.Invoke("Applying display configuration...");
                ApplyTopology(targetMonitors, applyPositions: true);
                return (true, "Applied successfully.");
            }

            // Stage 1: Enable target monitors (keep currently active ones too if possible, or just enable targets)
            onStage?.Invoke("Stage 1/3: Activating target monitors...");
            ApplyTopology(targetMonitors, applyPositions: false, onlyEnableTargets: true);
            await Task.Delay(stageDelayMs);

            // Stage 2: Disable monitors not in preset
            onStage?.Invoke("Stage 2/3: Disabling unused monitors...");
            ApplyTopology(targetMonitors, applyPositions: false, onlyEnableTargets: false);
            await Task.Delay(stageDelayMs);

            // Stage 3: Apply exact positions, resolutions & primary monitor
            onStage?.Invoke("Stage 3/3: Applying positions, resolutions, and primary display...");
            ApplyTopology(targetMonitors, applyPositions: true, onlyEnableTargets: false);

            return (true, "Staged application completed.");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static void ApplyTopology(List<PresetMonitorConfig> targetMonitors, bool applyPositions, bool onlyEnableTargets = false)
    {
        var (allPaths, allModes) = QueryConfig(QDC_ALL_PATHS);
        var (activePaths, activeModes) = QueryConfig(QDC_ONLY_ACTIVE_PATHS);

        var activeKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ap in activePaths)
        {
            var (n, p) = GetTargetInfo(ap.targetInfo.adapterId, ap.targetInfo.id);
            activeKeys.Add(string.IsNullOrEmpty(p) ? $"{ap.targetInfo.id}:{n}" : p);
        }

        // Pick one best path per physical target
        var chosenPaths = new List<DISPLAYCONFIG_PATH_INFO>();
        var usedSources = new HashSet<(uint low, int high, uint sourceId)>();
        var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in allPaths)
        {
            if (!path.targetInfo.targetAvailable) continue;
            var (name, devPath) = GetTargetInfo(path.targetInfo.adapterId, path.targetInfo.id);
            string key = string.IsNullOrEmpty(devPath) ? $"{path.targetInfo.id}:{name}" : devPath;

            if (seenTargets.Contains(key)) continue;

            var match = FindMatch(targetMonitors, devPath, name, path.targetInfo.id);
            bool shouldEnable = match?.Enabled ?? false;
            if (onlyEnableTargets && !shouldEnable)
            {
                shouldEnable = activeKeys.Contains(key);
            }

            if (!shouldEnable) continue;

            var srcKey = (path.sourceInfo.adapterId.LowPart, path.sourceInfo.adapterId.HighPart, path.sourceInfo.id);
            if (usedSources.Contains(srcKey)) continue;

            seenTargets.Add(key);
            usedSources.Add(srcKey);

            var pCopy = path;
            pCopy.flags |= DISPLAYCONFIG_PATH_ACTIVE;
            pCopy.sourceInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            pCopy.targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            chosenPaths.Add(pCopy);
        }

        if (chosenPaths.Count == 0)
            throw new InvalidOperationException("No matching connected monitors found for this preset.");

        var modeList = new List<DISPLAYCONFIG_MODE_INFO>();
        if (applyPositions)
        {
            // Normalize primary so primary is at (0, 0)
            var primary = targetMonitors.FirstOrDefault(m => m.Enabled && m.IsPrimary)
                          ?? targetMonitors.First(m => m.Enabled);
            int offsetX = primary.PosX;
            int offsetY = primary.PosY;

            for (int i = 0; i < chosenPaths.Count; i++)
            {
                var p = chosenPaths[i];
                var (name, devPath) = GetTargetInfo(p.targetInfo.adapterId, p.targetInfo.id);
                var match = FindMatch(targetMonitors, devPath, name, p.targetInfo.id);
                if (match == null || match.Width == 0 || match.Height == 0) continue;

                var srcMode = new DISPLAYCONFIG_MODE_INFO
                {
                    infoType = DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE,
                    id = p.sourceInfo.id,
                    adapterId = p.sourceInfo.adapterId,
                    sourceMode = new DISPLAYCONFIG_SOURCE_MODE
                    {
                        width = match.Width,
                        height = match.Height,
                        pixelFormat = 4, // DISPLAYCONFIG_PIXELFORMAT_32BPP
                        position = new POINTL
                        {
                            x = match.PosX - offsetX,
                            y = match.PosY - offsetY
                        }
                    }
                };

                p.sourceInfo.modeInfoIdx = (uint)modeList.Count;
                modeList.Add(srcMode);
                chosenPaths[i] = p;
            }
        }

        var pathArray = chosenPaths.ToArray();
        var modeArray = modeList.Count > 0 ? modeList.ToArray() : null;
        uint flags = SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES;
        if (applyPositions)
            flags |= SDC_SAVE_TO_DATABASE;

        int err = SetDisplayConfig((uint)pathArray.Length, pathArray, (uint)(modeArray?.Length ?? 0), modeArray, flags);
        if (err == 87 && modeArray != null)
        {
            // Fallback: let Windows choose modes automatically if supplied source modes were rejected
            for (int i = 0; i < pathArray.Length; i++)
            {
                pathArray[i].sourceInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
                pathArray[i].targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            }
            err = SetDisplayConfig((uint)pathArray.Length, pathArray, 0, null, flags);
        }
        if (err != 0)
            throw new InvalidOperationException($"SetDisplayConfig failed with Win32 error {err}.");
    }

    private static PresetMonitorConfig? FindMatch(List<PresetMonitorConfig> list, string devPath, string name, uint targetId)
    {
        if (!string.IsNullOrEmpty(devPath))
        {
            var byPath = list.FirstOrDefault(m => string.Equals(m.DevicePath, devPath, StringComparison.OrdinalIgnoreCase));
            if (byPath != null) return byPath;
        }
        return list.FirstOrDefault(m => string.Equals(m.FriendlyName, name, StringComparison.OrdinalIgnoreCase) && m.TargetId == targetId)
               ?? list.FirstOrDefault(m => string.Equals(m.FriendlyName, name, StringComparison.OrdinalIgnoreCase));
    }
}
