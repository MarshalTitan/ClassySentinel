using System.Numerics;
using ClassySentinel;

internal static class LauncherPlacementTests
{
    public static void Run()
    {
        TestGeometry();
        TestPointer();
    }

    private static void TestGeometry()
    {
        var origin = new Vector2(-1920, 30);
        var area = new Vector2(1920, 1050);
        var outside = LauncherPlacement.Anchor(new Vector2(-3000, 1600), origin, area, 32);
        Check(outside == new Vector2(0, 1), "Outside drag escaped work area");
        var corner = new BarPosition { X = 1, Y = 1 };
        Check(LauncherPlacement.Position(corner, origin, area, 32) == new Vector2(-32, 1048),
            "Bottom-right placement lost the viewport offset");
        Check(LauncherPlacement.Position(corner, Vector2.Zero, new(800, 600), 72) == new Vector2(728, 528),
            "Button disappeared after resolution and size change");
        Check(LauncherPlacement.Anchor(origin, origin, new(18, 18), 18) == Vector2.Zero,
            "Zero travel should not divide by zero");

        var invalid = new BarPosition { X = float.NaN, Y = float.PositiveInfinity };
        Check(LauncherPlacement.Position(invalid, origin, area, 32) ==
            LauncherPlacement.Position(null, origin, area, 32), "Invalid anchor did not reset");
        var middle = new Vector2(-762, 815);
        var anchor = LauncherPlacement.Anchor(middle, origin, area, 18);
        var saved = new BarPosition { X = anchor.X, Y = anchor.Y };
        Check(Vector2.Distance(middle, LauncherPlacement.Position(saved, origin, area, 18)) < .001f,
            "The button slipped on save and restore");
    }

    private static void TestPointer()
    {
        var input = new LauncherPlacement();
        var start = new Vector2(100, 200);
        var click = start + new Vector2(7, 10);
        var far = click + new Vector2(46, -50);

        void Press(bool locked = false) => input.Update(1, 1, click, start, activated: true,
            held: true, released: false, clicked: false, locked: locked, threshold: 4);
        (bool Toggle, Vector2? Move) Release(int frame = 2, ulong actor = 1, bool locked = false,
            bool clicked = true, Vector2? mouse = null) => input.Update(frame, actor, mouse ?? click,
                start, activated: false, held: false, released: true, clicked: clicked, locked: locked, threshold: 4);

        foreach (bool locked in new[] { false, true })
        {
            Press(locked);
            Check(Release(locked: locked, mouse: click + Vector2.One).Toggle, "Small click jitter rejected");
            Check(!Release(frame: 3, locked: locked).Toggle, "Repeated release opened twice");

            Press(locked);
            var drag = input.Update(2, 1, far, start, activated: false, held: true,
                released: false, clicked: false, locked: locked, threshold: 4);
            Check(!drag.Toggle && (locked ? drag.Move is null : drag.Move == new Vector2(146, 150)),
                "Dragging ignored the grab offset or the position lock");
            Check(!Release(frame: 3, locked: locked).Toggle, "Returning to the starting point counted as a click");
        }

        Press();
        Check(!Release(clicked: false).Toggle, "Release outside the button opened it");
        Press();
        Check(!Release(frame: 6).Toggle, "Interrupted drawing left a stale click");
        Press();
        Check(!Release(actor: 2).Toggle, "A click crossed character sessions");
        Press();
        Check(!Release(locked: true).Toggle, "Locking midway through a drag opened the panel");
        Press();
        Check(Release(mouse: new Vector2(float.MinValue)) is (false, null), "Losing focus moved the button");
        Press();
        input.Reset();
        Check(Release(mouse: far) is (false, null), "An old drag overrode a reset");
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
