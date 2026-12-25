using Dalamud.Bindings.ImGui;

namespace ClassySentinel;

public sealed partial class SettingsWindow
{
    private static readonly string[] DelayChoices =
    [
        "Immediately",
        .. Enumerable.Range(1, LauncherOptions.MaxDelaySteps)
            .Select(steps => $"{steps * LauncherOptions.StepMilliseconds / 1000.0:0.0} seconds")
    ];

    internal void OpenGearsets()
    {
        themeState.SelectPage(SettingsPage.Gearsets);
        OpenAndExpand();
    }

    private void DrawControls(ref bool changed, bool modern)
    {
        var c = plugin.Configuration;
        DrawSection("Mouse and keyboard", modern);
        var show = c.ShowLauncherButton;
        if (DrawBoolean("show-launcher", "Show floating job button", ref show, modern))
        {
            c.ShowLauncherButton = show;
            changed = true;
        }
        ImGui.TextWrapped("Click the job icon to open or close the panel. Drag it to move the button. The panel keeps its own position.");
        if (show)
        {
            var locked = c.LauncherLocked;
            if (DrawBoolean("lock-launcher", "Lock button position", ref locked, modern))
            {
                c.LauncherLocked = locked;
                changed = true;
            }

            var size = c.LauncherSize;
            ImGui.SetNextItemWidth(MathF.Min(235f * ControlScale, ImGui.GetContentRegionAvail().X * .5f));
            if (ImGui.SliderInt("Floating button size", ref size, LauncherOptions.MinButtonSize,
                    LauncherOptions.MaxButtonSize, "%d px", ImGuiSliderFlags.AlwaysClamp))
            {
                c.LauncherSize = LauncherOptions.ButtonSize(size);
                changed = true;
            }

            if (ImGui.Button("Reset button position"))
                plugin.ResetLauncherPosition();
            if (c.Locked && c.ClickThroughWhenLocked)
                ImGui.TextWrapped("Opening with this button temporarily enables clicks on the locked panel.");
        }

        DrawSection("Close panel after a swap", modern);
        var mouseDelay = c.MouseDelaySteps;
        var controllerDelay = c.ControllerDelaySteps;
        ImGui.SetNextItemWidth(MathF.Min(235f * ControlScale, ImGui.GetContentRegionAvail().X * .5f));
        if (ImGui.Combo("Mouse and keyboard", ref mouseDelay, DelayChoices, DelayChoices.Length))
        {
            c.MouseDelaySteps = mouseDelay;
            changed = true;
        }
        ImGui.SetNextItemWidth(MathF.Min(235f * ControlScale, ImGui.GetContentRegionAvail().X * .5f));
        if (ImGui.Combo("Controller", ref controllerDelay, DelayChoices, DelayChoices.Length))
        {
            c.ControllerDelaySteps = controllerDelay;
            changed = true;
        }
        ImGui.TextWrapped("The delay begins when the selected gear set is equipped. Controller input returns to the game while the panel stays visible.");
        DrawControllerHelp(modern);
    }
}
