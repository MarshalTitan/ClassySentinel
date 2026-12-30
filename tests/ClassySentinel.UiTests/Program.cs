using System.Numerics;
using ClassySentinel;
using Dalamud.Bindings.ImGui;
using SentinelCore.Ipc;
using SentinelCore.UI;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

var c = new Configuration { ShowLauncherButton = true, ControllerDelaySteps = 6, MouseDelaySteps = 3 };
var json = PanelOptions.Export(c);
var version = typeof(Configuration).Assembly.GetName().Version!.ToString();
var preferences = new PreferencePart("ClassySentinel", version, json);
Check(preferences.Compatible(version), "Hub rejected launcher preferences");
var copy = new Configuration();
Check(PanelOptions.Restore(copy, json, true) && PanelOptions.Export(copy) == json, "Backup round trip");
Console.WriteLine("PASS: Hub registration and settings backup compatibility");

unsafe
{
    var context = ImGui.CreateContext();
    try
    {
        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.LogFilename = null;
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60;
        io.Fonts.AddFontDefault();
        Check(io.Fonts.Build(), "ImGui font setup");

        int cases = 0;
        foreach (var theme in ThemeSpec.BuiltIns)
        foreach (int size in new[] { 18, 32, 72 })
        foreach (var dpi in new[] { 1f, 1.5f })
        {
            using var scope = Appearance.Preview(theme);
            var button = new LauncherButton();
            c.LauncherPosition = new BarPosition { X = .25f, Y = .5f };
            c.LauncherLocked = false;
            c.LauncherSize = size;
            io.FontGlobalScale = dpi;
            var side = size * dpi;
            var center = LauncherPlacement.Position(c.LauncherPosition, Vector2.Zero, io.DisplaySize, side)
                         + new Vector2(side / 2);
            var target = center + new Vector2(116, 85);
            int clicks = 0;
            void Frame(Vector2 mouse, bool? pressed = null)
            {
                io.AddMousePosEvent(mouse.X, mouse.Y);
                if (pressed.HasValue) io.AddMouseButtonEvent(0, pressed.Value);
                ImGui.NewFrame();
                var (toggle, anchor) = button.Draw(c, 1, dpi, clicks % 2 == 1, null);
                if (toggle) clicks++;
                if (anchor is { } a) c.LauncherPosition = new BarPosition { X = a.X, Y = a.Y };
                Check(context.StyleVarStack.Size == 0 && context.ColorStack.Size == 0, "Style leak");
                ImGui.Render();
            }
            void Settle(Vector2 point) { for (int i = 0; i < 4; i++) Frame(point); }
            Settle(center);
            Check(io.WantCaptureMouse, $"Missed hit at {size}px and {dpi}x");
            Frame(center, true); Frame(center, false);
            Check(clicks == 1, "Plain click");
            Frame(center, true); Frame(target); Frame(target, false);
            Check(clicks == 1 && c.LauncherPosition.X > .3f && c.LauncherPosition.Y > .55f, "Drag");
            Settle(center);
            Check(!io.WantCaptureMouse, "Button left a hit region at its old position");
            c.LauncherLocked = true;
            Settle(target);
            var original = c.LauncherPosition;
            Frame(target, true); Frame(center); Frame(center, false);
            Check(clicks == 1 && original == c.LauncherPosition, "Position lock");
            Settle(target);
            Frame(target, true); Frame(target, false);
            Check(clicks == 2, "Locked click");
            Settle(target + new Vector2(side / 2 + 4, 0));
            Check(!io.WantCaptureMouse, "Window larger than visible icon");
            cases++;
        }
        Console.WriteLine($"PASS: {cases} themed ImGui button, input and hit region cases");
        HeaderTests.Run();
        SwapAppearanceTests.Run();
    }
    finally { ImGui.DestroyContext(context); }
}
