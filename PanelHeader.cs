using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace ClassySentinel;

internal static class PanelHeader
{
    internal static bool Draw(bool controller, bool compact, float dpi, Vector4 title, Vector4 accent)
    {
        const string label = "CLASSY SENTINEL";
        var mode = compact ? "R3" : "R3 SELECT";
        var start = ImGui.GetCursorScreenPos();
        var text = ImGui.CalcTextSize(label);
        var gap = MathF.Ceiling(6 * dpi);
        var side = MathF.Ceiling(MathF.Max(18 * dpi, text.Y + 2 * dpi));
        var width = text.X + (controller ? gap + ImGui.CalcTextSize(mode).X : 0);
        var right = MathF.Max(width + gap + side, MathF.Floor(ImGui.GetContentRegionAvail().X));
        var draw = ImGui.GetWindowDrawList();
        var baseline = start + new Vector2(0, MathF.Floor((side - text.Y) * .5f));
        draw.AddText(baseline, ImGui.GetColorU32(title), label);
        if (controller)
            draw.AddText(baseline + new Vector2(text.X + gap, 0), ImGui.GetColorU32(accent), mode);

        // Count only the label, mode and button towards the auto-fit width.
        // Counting the empty space between them would prevent a wide grid shrinking.
        ref var layout = ref ImGui.GetCurrentContext().CurrentWindow.DC;
        var minRight = MathF.Max(layout.CursorMaxPos.X, start.X + width + gap + side);
        ImGui.SetCursorScreenPos(start + new Vector2(right - side, 0));
        var clicked = ImGui.InvisibleButton("##ClassySettings", new Vector2(side));
        layout.CursorMaxPos = new Vector2(minRight, layout.CursorMaxPos.Y);

        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var hover = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hover || active)
            draw.AddRectFilled(min, max, ImGui.GetColorU32(active ? ImGuiCol.ButtonActive : ImGuiCol.ButtonHovered), 4 * dpi);

        // Draw a cog with a transparent hub, independent of the active text font.
        var center = (min + max) * .5f;
        var radius = side * .39f;
        var color = hover || active ? ImGui.GetColorU32(title) : ImGui.GetColorU32(ImGuiCol.Text);
        draw.AddCircle(center, radius * .54f, color, 24, radius * .39f);
        for (int i = 0; i < 8; i++)
        {
            var (sin, cos) = MathF.SinCos(i * (MathF.PI / 4));
            var direction = new Vector2(cos, sin) * radius;
            draw.AddLine(center + direction * .60f, center + direction, color, radius * .35f);
        }
        if (hover)
            ImGui.SetTooltip("Open Classy Sentinel settings");
        return clicked;
    }
}
