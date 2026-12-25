using System.Numerics;

namespace ClassySentinel;

// Fractions of the available travel keep a button placed at an edge there
// when the game moves between monitors, resolutions or UI scales.
internal sealed class LauncherPlacement
{
    private static readonly Vector2 DefaultAnchor = new(.03f, .5f);
    private ulong owner;
    private int lastFrame;
    private Vector2 down;
    private Vector2 offset;
    private bool startedLocked;
    private bool dragged;

    internal static Vector2 Position(BarPosition? saved, Vector2 origin, Vector2 area, float side)
    {
        var anchor = saved is null ? DefaultAnchor : new Vector2(saved.X, saved.Y);
        if (!PanelPositionPolicy.IsFinite(anchor)) anchor = DefaultAnchor;
        var travel = Vector2.Max(Vector2.Zero, area - new Vector2(side));
        return origin + Vector2.Clamp(anchor, Vector2.Zero, Vector2.One) * travel;
    }

    internal static Vector2 Anchor(Vector2 position, Vector2 origin, Vector2 area, float side)
    {
        var travel = area - new Vector2(side);
        var delta = position - origin;
        if (!PanelPositionPolicy.IsFinite(delta)) return DefaultAnchor;
        return new(travel.X > 0 ? Math.Clamp(delta.X / travel.X, 0, 1) : 0,
                   travel.Y > 0 ? Math.Clamp(delta.Y / travel.Y, 0, 1) : 0);
    }

    internal void Reset() => owner = 0;

    internal (bool Toggle, Vector2? Move) Update(int frame, ulong actor, Vector2 mouse, Vector2 position,
        bool activated, bool held, bool released, bool clicked, bool locked, float threshold)
    {
        // ImGui reports -FLT_MAX for the mouse when the game loses focus.
        if (actor == 0 || !float.IsFinite(mouse.LengthSquared()) || (!held && !released))
        {
            Reset();
            return default;
        }
        if (activated)
        {
            owner = actor;
            down = mouse;
            offset = mouse - position;
            startedLocked = locked;
            dragged = false;
        }
        else if (owner != actor || frame != lastFrame + 1 || locked != startedLocked)
        {
            Reset();
            return default;
        }

        lastFrame = frame;
        // The pointer can return to the button after crossing the drag threshold.
        // Remember that until release so dropping it never also opens the panel.
        dragged |= Vector2.DistanceSquared(mouse, down) >= threshold * threshold;
        if (released) Reset();
        return (released && clicked && !dragged, dragged && !locked ? mouse - offset : null);
    }
}
