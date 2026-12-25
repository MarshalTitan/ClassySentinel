using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;

namespace ClassySentinel;

public sealed partial class Plugin
{
    private readonly LauncherButton launcherButton = new();

    internal void ResetLauncherPosition()
    {
        launcherButton.Reset();
        Configuration.LauncherPosition = null;
        SaveConfiguration();
    }

    private void DrawLauncherButton()
    {
        if (!Configuration.ShowLauncherButton || !CurrentCharacterReady)
        {
            launcherButton.Reset();
            return;
        }

        var (toggle, anchor) = launcherButton.Draw(Configuration, PlayerState.ContentId,
            ImGuiHelpers.GlobalScale, PanelVisible, CurrentJobIcon());
        if (anchor is { } pos)
        {
            Configuration.LauncherPosition = new BarPosition { X = pos.X, Y = pos.Y };
            MarkConfigurationDirty();
        }
        if (toggle)
            ToggleLauncherPanel();
    }

    private ImTextureID? CurrentJobIcon()
    {
        // The active job can differ from the default or visible gear sets.
        var job = PlayerState.ClassJob.RowId;
        var sets = Gearsets.Gearsets;
        for (var i = 0; i < sets.Count; i++)
        {
            if (sets[i].ClassJobId == job && sets[i].IconId != 0)
                return TextureProvider.GetFromGameIcon(new GameIconLookup(sets[i].IconId)).GetWrapOrDefault()?.Handle;
        }
        return null;
    }
}
