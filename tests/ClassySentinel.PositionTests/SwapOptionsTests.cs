using System.Text.Json;
using ClassySentinel;

internal static class SwapOptionsTests
{
    public static void Run()
    {
        const string oldConfig = """{"Theme":2,"WindowOpacity":0.82,"ButtonSize":28,"PanelScale":0.6,"Locked":true}""";
        var c = JsonSerializer.Deserialize<Configuration>(oldConfig)!;
        LauncherOptions.Normalize(c);
        if (c.SwapBackgroundOpacity != -1 || !c.SwapBorder || c.SwapRounding != -1 ||
            c.SwapSpacing != -1 || c.SwapShadow || c.SwapHoverOnly || c.SwapTintEnabled ||
            c.Theme != 2 || c.WindowOpacity != .82f || c.ButtonSize != 28 || c.PanelScale != .6f || !c.Locked)
            throw new Exception("Old configuration changed");

        const string legacyBackup = """{"ButtonSize":28,"PanelScale":0.6,"ButtonsPerRow":8,"Headers":true,"Wrap":false,"Swap":false,"Start":0}""";
        for (int percent = -1; percent <= 100; percent++)
        {
            c.SwapBackgroundOpacity = percent;
            c.SwapRounding = (percent + 1) % 33;
            c.SwapSpacing = (percent + 1) % 25;
            c.SwapBorder = percent % 2 == 0;
            c.SwapShadow = percent % 3 == 0;
            c.SwapHoverOnly = percent % 5 == 0;
            c.SwapTintEnabled = percent % 4 == 0;
            c.SwapTintRgb = 0x12a785;

            var expected = PanelOptions.Export(c);
            var reloaded = JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(c))!;
            LauncherOptions.Normalize(reloaded);
            if (PanelOptions.Export(reloaded) != expected || reloaded.WindowOpacity != .82f ||
                reloaded.Theme != 2 || !reloaded.Locked)
                throw new Exception($"Restart changed preferences at {percent}");
            var client = new Configuration { WindowOpacity = .4f, Theme = 1 };
            var untouched = PanelOptions.Export(client);
            if (!PanelOptions.Restore(client, expected, false) || PanelOptions.Export(client) != untouched ||
                !PanelOptions.Restore(client, expected, true) || PanelOptions.Export(client) != expected ||
                client.WindowOpacity != .4f || client.Theme != 1)
                throw new Exception($"Shared settings preview or restore failed at {percent}");
            if (!PanelOptions.Restore(client, legacyBackup, true) || PanelOptions.Export(client) != expected)
                throw new Exception("Older backup reset newer preferences");
        }

        var valid = JsonSerializer.Deserialize<PanelOptions>(PanelOptions.Export(c))!;
        foreach (var bad in new[] { valid with { SwapBackgroundOpacity = 101 }, valid with { SwapBackgroundOpacity = -2 },
            valid with { SwapSpacing = 25 }, valid with { SwapRounding = 33 }, valid with { SwapTintRgb = 0x1000000 } })
        {
            var target = new Configuration();
            var before = PanelOptions.Export(target);
            if (PanelOptions.Restore(target, JsonSerializer.Serialize(bad), true) || PanelOptions.Export(target) != before)
                throw new Exception("Malformed appearance preferences were applied");
        }
    }
}
