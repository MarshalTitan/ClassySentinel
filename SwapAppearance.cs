using System.Numerics;
using Dalamud.Bindings.ImGui;
using SentinelCore.UI;

namespace ClassySentinel;

// Draw the optional panel surface before the original header, separators, job
// tiles and controls. Never push global alpha or change button/tooltip colours.
internal static class SwapAppearance
{
    public static bool CustomBackdrop(Configuration c) =>
        c.SwapBackgroundOpacity >= 0 || !c.SwapBorder || c.SwapShadow ||
        c.SwapHoverOnly || c.SwapTintEnabled || c.SwapRounding >= 0;

    private static Vector4 Colour(int rgb, float alpha = 1f) => new(
        (rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, alpha);

    internal static Vector4 Background(Configuration c, Vector4 theme, bool hovered)
    {
        if (c.SwapHoverOnly && !hovered) return Vector4.Zero;
        var alpha = c.SwapBackgroundOpacity < 0 ? theme.W : Math.Clamp(c.SwapBackgroundOpacity, 0, 100) / 100f;
        return c.SwapTintEnabled ? Colour(c.SwapTintRgb, alpha) : theme with { W = alpha };
    }

    public static void DrawPanel(Configuration c, float scale)
    {
        var min = ImGui.GetWindowPos();
        var max = min + ImGui.GetWindowSize();
        var mouse = ImGui.GetMousePos();
        // Geometric hover also works for a locked click-through panel.
        var hovered = mouse.X >= min.X && mouse.Y >= min.Y && mouse.X < max.X && mouse.Y < max.Y;
        var style = ImGui.GetStyle();
        var fill = Background(c, style.Colors[(int)ImGuiCol.WindowBg], hovered);
        if (fill.W <= 0) return;
        var draw = ImGui.GetWindowDrawList();
        var viewport = ImGui.GetMainViewport();
        // The content clip excludes the window's padding and exterior shadow.
        // Retain this window's own draw order, restoring its clip before any jobs.
        draw.PushClipRect(viewport.Pos, viewport.Pos + viewport.Size, false);
        try
        {
            Paint(c, min, max, fill, style.Colors[(int)ImGuiCol.Border], scale, style.WindowRounding,
                style.WindowBorderSize);
        }
        finally { draw.PopClipRect(); }
    }

    private static void Paint(Configuration c, Vector2 min, Vector2 max, Vector4 fill, Vector4 border,
        float scale, float themeRadius, float stroke)
    {
        if (fill.W <= 0 || max.X <= min.X || max.Y <= min.Y) return;
        var draw = ImGui.GetWindowDrawList();
        var radius = MathF.Min(c.SwapRounding < 0 ? themeRadius : c.SwapRounding * scale,
            MathF.Min(max.X - min.X, max.Y - min.Y) * .5f);
        if (c.SwapShadow)
        {
            for (var i = 1; i <= 4; i++)
            {
                var offset = new Vector2(i * scale);
                var shade = new Vector4(0, 0, 0, (5 - i) * .06f * fill.W);
                draw.AddRect(min - offset, max + offset, ImGui.GetColorU32(shade), radius + offset.X,
                    ImDrawFlags.None, MathF.Max(1f, scale));
            }
        }
        draw.AddRectFilled(min, max, ImGui.GetColorU32(fill), radius);
        if (c.SwapBorder && stroke > 0)
            draw.AddRect(min, max, ImGui.GetColorU32(border), radius, ImDrawFlags.None, stroke);
    }

    // Calculate the launcher theme independently of the host window's opacity.
    private static Vector4 PanelColour(Configuration c)
    {
        var theme = Appearance.OwnerLayout(c.Theme);
        if (Appearance.OwnerStyled)
            return Colour((int)Appearance.OwnerCurrent.Background);
        return theme switch
        {
            (int)SentinelThemeKind.Obsidian => Colour(0x141618),
            (int)SentinelThemeKind.Modern => SentinelModernPalette.Canvas,
            _ => SentinelPalette.WindowBackground,
        };
    }

    public static bool DrawEditor(Configuration c)
    {
        ImGui.PushID("Classy.SwapAppearance.v1");
        try
        {
            bool changed = false;
            var theme = PanelColour(c);
            ImGui.TextWrapped("Class Swap Background Opacity");
            var percent = c.SwapBackgroundOpacity < 0 ? (int)MathF.Round(theme.W * 100) : c.SwapBackgroundOpacity;
            var reset = ImGui.CalcTextSize("Reset").X + 2 * ImGui.GetStyle().FramePadding.X;
            ImGui.SetNextItemWidth(MathF.Max(48, ImGui.GetContentRegionAvail().X - reset - ImGui.GetStyle().ItemSpacing.X));
            if (ImGui.SliderInt("##opacity", ref percent, 0, 100, "%d%%", ImGuiSliderFlags.AlwaysClamp))
            {
                c.SwapBackgroundOpacity = Math.Clamp(percent, 0, 100);
                changed = true;
            }
            ImGui.SameLine();
            if (ImGui.Button("Reset") && c.SwapBackgroundOpacity != -1)
            {
                c.SwapBackgroundOpacity = -1;
                changed = true;
            }
            ImGui.TextWrapped(c.SwapBackgroundOpacity < 0
                ? "Following the theme. Ctrl-click the slider to type an exact percentage."
                : "Ctrl-click to type a percentage. Reset follows the theme again.");
            Preview(c, theme);

            var size = c.ButtonSize;
            ImGui.SetNextItemWidth(Math.Max(64, ImGui.GetContentRegionAvail().X * .52f));
            if (ImGui.SliderFloat("Icon size", ref size, LauncherOptions.MinTileSize, LauncherOptions.MaxTileSize,
                "%.0f px", ImGuiSliderFlags.AlwaysClamp))
            {
                c.ButtonSize = LauncherOptions.TileSize(size);
                changed = true;
            }

            if (ImGui.CollapsingHeader("Class Swap style and spacing"))
            {
                if (Toggle("Show background border", c.SwapBorder)) { c.SwapBorder = !c.SwapBorder; changed = true; }
                if (Toggle("Show background shadow", c.SwapShadow)) { c.SwapShadow = !c.SwapShadow; changed = true; }
                if (Toggle("Only show the background on hover", c.SwapHoverOnly))
                {
                    c.SwapHoverOnly = !c.SwapHoverOnly;
                    changed = true;
                }
                if (Toggle("Override background colour", c.SwapTintEnabled))
                {
                    c.SwapTintEnabled = !c.SwapTintEnabled;
                    changed = true;
                }
                if (c.SwapTintEnabled)
                {
                    var colour = Colour(c.SwapTintRgb);
                    var rgb = new Vector3(colour.X, colour.Y, colour.Z);
                    if (ImGui.ColorEdit3("Colour", ref rgb))
                    {
                        static int Channel(float value) => (int)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);
                        c.SwapTintRgb = Channel(rgb.X) << 16 | Channel(rgb.Y) << 8 | Channel(rgb.Z);
                        changed = true;
                    }
                }
                var spacing = c.SwapSpacing;
                if (Dimension("Icon spacing", ref spacing, 24)) { c.SwapSpacing = spacing; changed = true; }
                var rounding = c.SwapRounding;
                if (Dimension("Corner rounding", ref rounding, 32)) { c.SwapRounding = rounding; changed = true; }
                ImGui.TextWrapped("Move spacing or rounding fully left to follow the theme. A 0% background also hides its border and shadow.");
            }
            return changed;
        }
        finally { ImGui.PopID(); }
    }

    private static bool Toggle(string label, bool value) => ObsidianStyle.Checkbox(label, ref value);

    private static bool Dimension(string label, ref int value, int max)
    {
        ImGui.SetNextItemWidth(Math.Max(64, ImGui.GetContentRegionAvail().X * .52f));
        if (!ImGui.SliderInt(label, ref value, -1, max, value < 0 ? "Theme" : "%d px", ImGuiSliderFlags.AlwaysClamp))
            return false;
        value = Math.Clamp(value, -1, max);
        return true;
    }

    private static void Preview(Configuration c, Vector4 theme)
    {
        var min = ImGui.GetCursorScreenPos();
        var size = new Vector2(MathF.Max(48, ImGui.GetContentRegionAvail().X), ImGui.GetFrameHeight() * 2.2f);
        ImGui.Dummy(size);
        if (!ImGui.IsItemVisible()) return;
        var max = min + size;
        var draw = ImGui.GetWindowDrawList();
        var scale = ImGui.GetFontSize() / 16f;
        var half = new Vector2(0, size.Y / 2);
        var mid = new Vector2(size.X / 2, 0);
        // Alternating backdrop, plus opaque sample job tiles above the surface.
        draw.AddRectFilled(min, max, ImGui.GetColorU32(new Vector4(.17f, .26f, .34f, 1)), 4 * scale);
        var light = ImGui.GetColorU32(new Vector4(.44f, .53f, .59f, 1));
        draw.AddRectFilled(min, min + mid + half, light, 4 * scale);
        draw.AddRectFilled(min + mid + half, max, light, 4 * scale);
        var inset = new Vector2(5 * scale);
        var fill = Background(c, theme, ImGui.IsMouseHoveringRect(min, max));
        Paint(c, min + inset, max - inset, fill, ImGui.GetStyle().Colors[(int)ImGuiCol.Border],
            scale, 9 * scale, MathF.Max(1f, scale));
        var side = MathF.Min(size.Y - 14 * scale, MathF.Max(21 * scale, c.ButtonSize * scale * .76f));
        var gap = scale * (c.SwapSpacing < 0 ? 6 : c.SwapSpacing);
        var first = min + new Vector2(12 * scale, (size.Y - side) * .5f);
        for (int i = 0; i < 3; i++)
        {
            var a = first + new Vector2((side + gap) * i, 0);
            var b = a + new Vector2(side);
            if (b.X > max.X - 8 * scale) break;
            draw.AddRectFilled(a, b, ImGui.GetColorU32(new Vector4(.09f, .11f, .13f, 1)), 4 * scale);
            var accent = ImGui.GetColorU32(i == 0 ? ImGuiCol.CheckMark : ImGuiCol.Text);
            if (i == 0) draw.AddRect(a, b, accent, 4 * scale, ImDrawFlags.None, 2 * scale);
            var mark = i == 0 ? "I" : i == 1 ? "II" : "III";
            draw.AddText((a + b - ImGui.CalcTextSize(mark)) * .5f, accent, mark);
        }
    }
}
