using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using SentinelCore.UI;

namespace ClassySentinel;

public sealed partial class Plugin
{
    private readonly LauncherPlacement launcherPlacement = new();

    internal void ResetLauncherPosition()
    {
        launcherPlacement.Reset();
        Configuration.LauncherPosition = null;
        SaveConfiguration();
    }

    private void DrawLauncherButton()
    {
        var actor = Configuration.ShowLauncherButton && PlayerState.IsLoaded ? PlayerState.ContentId : 0;
        if (actor == 0 || Gearsets.ScannedCharacter != actor)
        {
            launcherPlacement.Reset();
            return;
        }

        var view = ImGui.GetMainViewport();
        var origin = view.WorkPos;
        var area = view.WorkSize;
        if (!PanelPositionPolicy.IsFinite(origin) || !PanelPositionPolicy.IsFinite(area) ||
            area.X < 12 || area.Y < 12)
        {
            launcherPlacement.Reset();
            return;
        }

        var dpi = ImGuiHelpers.GlobalScale;
        var side = Math.Clamp(MathF.Round(LauncherOptions.ButtonSize(Configuration.LauncherSize) * dpi),
            12f, MathF.Floor(Math.Min(area.X, area.Y)));
        var size = new Vector2(side);
        var pos = LauncherPlacement.Position(Configuration.LauncherPosition, origin, area, side);
        ImGui.SetNextWindowPos(pos, ImGuiCond.Always);
        ImGui.SetNextWindowSize(size, ImGuiCond.Always);
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoNav |
            ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoScrollWithMouse;

        // Keep the input region exactly as small as the icon, even below the
        // default ImGui minimum window size. Only the position can be locked.
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        bool visible;
        try { visible = ImGui.Begin("##ClassySentinel-Launcher", flags); }
        finally { ImGui.PopStyleVar(3); }
        try
        {
            if (!visible)
            {
                launcherPlacement.Reset();
                return;
            }

            var clicked = ImGui.InvisibleButton("##ChangeClass", size);
            var min = ImGui.GetItemRectMin();
            var locked = Configuration.LauncherLocked;
            var held = ImGui.IsItemActive() && ImGui.IsMouseDown(ImGuiMouseButton.Left);
            var hovered = ImGui.IsItemHovered();
            var (toggle, move) = launcherPlacement.Update(ImGui.GetFrameCount(), actor, ImGui.GetMousePos(),
                min, ImGui.IsItemActivated(), held, ImGui.IsMouseReleased(ImGuiMouseButton.Left),
                clicked, locked, MathF.Max(3, 4 * dpi));
            if (move is { } destination)
            {
                var anchor = LauncherPlacement.Anchor(destination, origin, area, side);
                if (Configuration.LauncherPosition is not { } prior || prior.X != anchor.X || prior.Y != anchor.Y)
                {
                    Configuration.LauncherPosition = new BarPosition { X = anchor.X, Y = anchor.Y };
                    MarkConfigurationDirty();
                }
                ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
            }
            if (toggle) ToggleLauncherPanel();
            PaintLauncherButton(min, side, hovered, held);
            if (hovered && !held)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                ImGui.SetTooltip((PanelVisible ? "Close Classy Sentinel" : "Open Classy Sentinel") +
                    (locked ? "" : "\nDrag to move the button."));
            }
        }
        finally { ImGui.End(); }
    }

    private void PaintLauncherButton(Vector2 min, float side, bool hovered, bool held)
    {
        var theme = Appearance.Managed ? Appearance.Current :
            ThemeSpec.BuiltIns[Math.Clamp(Configuration.Theme, 0, ThemeMigrationPolicy.Obsidian)];
        static uint Color(uint rgb, float alpha = 1f) => ImGui.GetColorU32(new Vector4(
            (rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, alpha));
        var draw = ImGui.GetWindowDrawList();
        var max = min + new Vector2(side);
        var rounding = side * Math.Clamp(theme.Radius / 50f, 0, .35f);
        var active = PanelVisible || held;
        var accent = Color(theme.Accent);
        draw.AddRectFilled(min, max, Color(active ? theme.Selected : hovered ? theme.Hover : theme.Card,
            MathF.Max(.85f, theme.CardOpacity)), rounding);
        draw.AddRect(min, max, active || hovered ? accent : Color(theme.Border), rounding,
            ImDrawFlags.None, MathF.Max(1, side * (active ? .068f : .04f)));

        // Use the current class, independent of the default set or its visibility.
        var job = PlayerState.ClassJob.RowId;
        var sets = Gearsets.Gearsets;
        for (var i = 0; i < sets.Count; i++)
        {
            if (sets[i].ClassJobId != job || sets[i].IconId == 0) continue;
            var icon = TextureProvider.GetFromGameIcon(new GameIconLookup(sets[i].IconId)).GetWrapOrDefault();
            if (icon is null) break;
            var inset = new Vector2(MathF.Round(side * .12f));
            draw.AddImage(icon.Handle, min + inset, max - inset);
            return;
        }

        // A four-tile selector glyph also works while game icons are loading.
        for (var i = 0; i < 4; i++)
        {
            var start = min + side * new Vector2(.22f + i % 2 * .32f, .22f + i / 2 * .32f);
            draw.AddRectFilled(start, start + new Vector2(side * .24f), accent, side * .05f);
        }
    }
}
