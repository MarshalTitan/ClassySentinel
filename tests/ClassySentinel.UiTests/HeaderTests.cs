using System.Numerics;
using ClassySentinel;
using Dalamud.Bindings.ImGui;

internal static class HeaderTests
{
    public static void Run()
    {
        int cases = 0;
        foreach (var compact in new[] { true, false })
        foreach (var controller in new[] { false, true })
        foreach (var dpi in new[] { 1f, 1.5f })
        foreach (var gridWidth in new[] { 36f, 340f })
        {
            var io = ImGui.GetIO();
            io.FontGlobalScale = dpi;
            string id = $"Header-{++cases}";
            float bodyWidth = gridWidth;
            int clicks = 0;
            int frames = 0;
            var center = Vector2.Zero;
            float size = 0;
            void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException($"{id} {message} (compact={compact}, controller={controller}, dpi={dpi}, grid={gridWidth})");
            }
            void Frame(Vector2 mouse, bool? down = null, bool passThrough = false)
            {
                io.AddMousePosEvent(mouse.X, mouse.Y);
                if (down.HasValue) io.AddMouseButtonEvent(0, down.Value);
                ImGui.NewFrame();
                ImGui.SetNextWindowPos(new Vector2(60, 60));
                var flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoSavedSettings |
                            ImGuiWindowFlags.NoMove | ImGuiWindowFlags.AlwaysAutoResize;
                if (passThrough) flags |= ImGuiWindowFlags.NoInputs;
                ImGui.Begin(id, flags);
                ImGui.SetWindowFontScale(compact ? .6f : 1f);
                var start = ImGui.GetCursorScreenPos();
                var right = start.X + ImGui.GetContentRegionAvail().X;
                var text = ImGui.CalcTextSize("CLASSY SENTINEL").X;
                if (controller) text += ImGui.CalcTextSize(compact ? "R3" : "R3 SELECT").X;
                if (PanelHeader.Draw(controller, compact, dpi, Vector4.One, new Vector4(0, 1, 0, 1))) clicks++;
                var min = ImGui.GetItemRectMin();
                var max = ImGui.GetItemRectMax();
                center = (min + max) / 2;
                if (++frames == 5) size = ImGui.GetWindowSize().X;
                if (frames > 5)
                {
                    Check(MathF.Abs(size - ImGui.GetWindowSize().X) < 1, "Window kept resizing");
                    Check(min.X >= start.X + text && MathF.Abs(max.X - right) <= 2, "Cog overlaps text or misses right edge");
                    Check(MathF.Abs(min.Y - start.Y) <= 2 && max.Y > min.Y, "Cog missed header row");
                }
                ImGui.Separator();
                ImGui.Dummy(new Vector2(bodyWidth * dpi, 60));
                ImGui.End();
                ImGui.Render();
            }
            for (int i = 0; i < 5; i++) Frame(Vector2.Zero);
            Frame(center); Frame(center); Frame(center, true); Frame(center); Frame(center, false);
            Check(clicks == 1, "Cog did not activate exactly once");
            for (int i = 0; i < 3; i++) Frame(center, passThrough: true);
            Frame(center, true, true); Frame(center, false, true);
            Check(clicks == 1, "Click-through panel intercepted input");
            if (gridWidth > 300)
            {
                var previous = size;
                frames = 0;
                bodyWidth = 36;
                for (int i = 0; i < 6; i++) Frame(Vector2.Zero);
                Check(size < previous, "Right-aligned button prevented panel shrinking");
            }
        }
        Console.WriteLine($"PASS: {cases} settings cog layouts and click checks");
    }
}
