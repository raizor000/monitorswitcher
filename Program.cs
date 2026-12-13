namespace MonitorSwitcher;

internal static class Program
{
    private static Mutex? _mutex;

    [STAThread]
    private static int Main(string[] args)
    {
        if (TryHandleCli(args, out int exitCode))
        {
            return exitCode;
        }

        _mutex = new Mutex(true, "MonitorSwitcher_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            return 0;
        }

        ApplicationConfiguration.Initialize();
        bool startMinimized = args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
        Application.Run(new MainForm(startMinimized));
        return 0;
    }

    private static bool TryHandleCli(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0) return false;

        if (args.Any(a => a is "--help" or "-h"))
        {
            Console.WriteLine("MonitorSwitcher CLI");
            Console.WriteLine("  --minimized           Start minimized to tray");
            Console.WriteLine("  --list, -l            List saved presets");
            Console.WriteLine("  --preset <name>, -p   Apply preset by name or ID");
            return true;
        }

        if (args.Any(a => a is "--list" or "-l"))
        {
            var config = AppConfig.Load();
            foreach (var p in config.Presets)
            {
                Console.WriteLine($"{p.Name} ({p.Id})");
            }
            return true;
        }

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is "--preset" or "-p")
            {
                if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    Console.Error.WriteLine("Missing preset name.");
                    exitCode = 1;
                    return true;
                }

                string target = args[i + 1];
                var config = AppConfig.Load();
                var preset = config.Presets.FirstOrDefault(p =>
                    string.Equals(p.Name, target, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.Id, target, StringComparison.OrdinalIgnoreCase));

                if (preset == null)
                {
                    Console.Error.WriteLine($"Preset '{target}' not found.");
                    exitCode = 2;
                    return true;
                }

                var (ok, error) = DisplayManager.ApplyPresetAsync(preset.Monitors, config.StagedApply, config.StageDelayMs).GetAwaiter().GetResult();
                if (!ok)
                {
                    Console.Error.WriteLine(error ?? "Failed to apply preset.");
                    exitCode = 3;
                    return true;
                }

                config.LastAppliedPresetId = preset.Id;
                config.Save();
                return true;
            }
        }

        return false;
    }
}
