using System.Numerics;
using ClassySentinel;
using Dalamud.Bindings.ImGui;
using SentinelCore.UI;

internal static class SwapAppearanceTests
{
    private static void Check(bool valid, string reason)
    {
        if (!valid) throw new InvalidOperationException(reason);
    }

    public static unsafe void Run()
    {
        var io = ImGui.GetIO();
        var themeFill = new Vector4(.2f, .25f, .3f, .985f);
        var c = new Configuration { WindowOpacity = .35f };
        Check(!SwapAppearance.CustomBackdrop(c) && SwapAppearance.Background(c, themeFill, false) == themeFill,
            "Theme alpha lost before first edit");
        c.SwapTintEnabled = true;
        c.SwapTintRgb = 0x123456;
        c.SwapShadow = true;
        c.SwapRounding = 14;
        c.SwapHoverOnly = true;
        var tint = SwapAppearance.Background(c, themeFill, true);
        Check(tint == new Vector4(18 / 255f, 52 / 255f, 86 / 255f, themeFill.W)
            && SwapAppearance.Background(c, themeFill, false) == Vector4.Zero, "Hover-only colour");
        c.SwapHoverOnly = false;
        var frames = 0;
        foreach (var theme in ThemeSpec.BuiltIns)
        foreach (var (width, height, dpi) in new[] { (1280, 720, 1f), (1920, 1080, 1.5f), (3440, 1440, 2f) })
        {
            using var scope = Appearance.Preview(theme);
            io.DisplaySize = new(width, height);
            io.FontGlobalScale = dpi;
            io.AddMousePosEvent(width - 1, height - 1);
            // Exercise the actual draw path in explicitly transparent and opaque
            // states, including non-quarter percentages at each theme and scale.
            for (int percent = 0; percent <= 100; percent++)
            {
                c.SwapBackgroundOpacity = percent;
                var alpha = percent / 100f;
                var expected = SwapAppearance.Background(c, themeFill, false);
                Check(expected.W == alpha, "Opacity did not follow exact entry");
                ImGui.NewFrame();
                var ctx = ImGui.GetCurrentContext();
                var before = (ctx.StyleVarStack.Size, ctx.ColorStack.Size, ctx.FontStack.Size, ctx.CurrentWindowStack.Size);
                ImGui.SetNextWindowPos(new Vector2(10, 10));
                ImGui.SetNextWindowSize(new Vector2(230, 150) * dpi);
                ImGui.Begin("##SwapSurface", ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoDecoration |
                    ImGuiWindowFlags.NoSavedSettings);
                var list = ImGui.GetWindowDrawList();
                var start = list.VtxBuffer.Size;
                var styleAlpha = ImGui.GetStyle().Alpha;
                var button = ImGui.GetColorU32(ImGuiCol.Button);
                var text = ImGui.GetColorU32(ImGuiCol.Text);
                SwapAppearance.DrawPanel(c, dpi);
                if (percent == 0) Check(list.VtxBuffer.Size == start, "Invisible panel drew a border or shadow");
                else
                {
                    var found = false;
                    for (int i = start; i < list.VtxBuffer.Size; i++)
                        found |= list.VtxBuffer[i].Col == ImGui.GetColorU32(expected);
                    Check(found, "Rendered alpha or tint mismatch at " + percent);
                }
                Check(ImGui.GetColorU32(ImGuiCol.Button) == button && ImGui.GetColorU32(ImGuiCol.Text) == text &&
                      ImGui.GetStyle().Alpha == styleAlpha, "Foreground alpha changed with the panel");
                var first = list.VtxBuffer.Size;
                ImGui.Button("Job tile");
                Check(list.VtxBuffer.Size > first, "Foreground did not render");
                ImGui.End();

                if (percent % 25 == 0)
                {
                    var data = PanelOptions.Export(c);
                    ImGui.SetNextWindowPos(new Vector2(280, 10) * dpi);
                    ImGui.SetNextWindowSize(new Vector2(380, 575) * dpi);
                    ImGui.Begin("##SettingsHost", ImGuiWindowFlags.NoSavedSettings);
                    ImGui.PushID("Classy.SwapAppearance.v1");
                    ImGui.GetStateStorage().SetInt(ImGui.GetID("Class Swap style and spacing"), 1);
                    ImGui.PopID();
                    // The active Hub preset overrides the local Modern 2 preference.
                    using (var publication = EmbeddedTheme.Publish(1))
                    using (Appearance.Preview(ThemeSpec.BuiltIns[theme.Kind == SentinelThemeKind.Modern ? 2 : 1]))
                    using (var host = EmbeddedTheme.Inherit())
                    {
                        Check(host.Present && host.Layout == Math.Min(2,(int)theme.Kind) &&
                            ObsidianStyle.Active == (host.Layout == 2) && Appearance.Current == theme, "Wrong host style");
                        Check(!SwapAppearance.DrawEditor(c), "Idle editor requested a save");
                    }
                    ImGui.End();
                    Check(PanelOptions.Export(c) == data && c.WindowOpacity == .35f,
                        "Editor wrote settings or inherited host opacity");
                }
                Check(before == (ctx.StyleVarStack.Size, ctx.ColorStack.Size, ctx.FontStack.Size, ctx.CurrentWindowStack.Size),
                    "Class Swap leaked ImGui state");
                ImGui.Render();
                frames++;
            }
        }
        io.DisplaySize = new(1280, 720);
        io.FontGlobalScale = 1f;
        c.SwapBackgroundOpacity = 0;
        int clicks = 0;
        Vector2 center = Vector2.Zero;
        void ClickFrame(Vector2 mouse, bool? pressed = null)
        {
            io.AddMousePosEvent(mouse.X, mouse.Y);
            if (pressed.HasValue) io.AddMouseButtonEvent(0, pressed.Value);
            ImGui.NewFrame();
            ImGui.SetNextWindowPos(new Vector2(100, 100));
            ImGui.SetNextWindowSize(new Vector2(230, 150));
            ImGui.Begin("##SwapSurface", ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoDecoration |
                ImGuiWindowFlags.NoSavedSettings);
            SwapAppearance.DrawPanel(c, 1f);
            if (ImGui.Button("Job tile")) clicks++;
            center = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) * .5f;
            ImGui.End();
            ImGui.Render();
        }
        ClickFrame(Vector2.Zero);
        ClickFrame(center);
        ClickFrame(center);
        ClickFrame(center, true);
        ClickFrame(center, false);
        Check(clicks == 1, "Zero opacity changed tile hit testing");
        Console.WriteLine($"PASS: {frames} Class Swap opacity frames across themes, resolutions and UI scales");
    }
}
