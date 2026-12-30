using Dalamud.Bindings.ImGui;

namespace ClassySentinel;

public sealed partial class Plugin
{
    private Action? releaseSwapAppearance;
    private bool drawingSwapAppearance;

    private void RegisterSwapAppearance()
    {
        try
        {
            var port = PluginInterface.GetIpcProvider<string, string>("Sentinel.ClassySentinel.SwapAppearance.v1");
            port.RegisterFunc(DrawSwapAppearance);
            releaseSwapAppearance = port.UnregisterFunc;
        }
        catch { Log.Warning("Optional Hub Class Swap controls are unavailable."); }
    }

    // Host a control group synchronously in the calling ImGui window. No copy
    // of the settings, polling, message reflection or external setter is needed.
    private unsafe string DrawSwapAppearance(string command)
    {
        if (command != "draw" || releaseSwapAppearance == null || drawingSwapAppearance ||
            !Framework.IsInFrameworkUpdateThread) return "";
        var context = ImGui.GetCurrentContext();
        if (context.Handle==null || context.CurrentWindowStack.Size < 2) return "";
        drawingSwapAppearance = true;
        try
        {
            using var hostTheme = SentinelCore.UI.EmbeddedTheme.Inherit();
            if (SwapAppearance.DrawEditor(Configuration))
                MarkConfigurationDirty();
            return "ok";
        }
        finally { drawingSwapAppearance = false; }
    }

    private void UnregisterSwapAppearance()
    {
        var unregister = releaseSwapAppearance;
        releaseSwapAppearance = null;
        try { unregister?.Invoke(); }
        catch { Log.Warning("Optional Hub Class Swap controls cleanup failed."); }
    }
}
