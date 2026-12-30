namespace ClassySentinel;

internal static class LauncherOptions
{
    public const int MinButtonSize = 18;
    public const int MaxButtonSize = 72;
    public const float MinTileSize = 20;
    public const float MaxTileSize = 64;
    public const float MinPanelScale = .40f;
    public const float MaxPanelScale = 1.60f;
    public const int MaxDelaySteps = 10;
    public const int StepMilliseconds = 500;

    public static int ButtonSize(int value) => Math.Clamp(value, MinButtonSize, MaxButtonSize);
    public static float TileSize(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, MinTileSize, MaxTileSize) : 40f;
    public static float PanelScale(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, MinPanelScale, MaxPanelScale) : 1f;
    public static int Delay(int steps) => Math.Clamp(steps, 0, MaxDelaySteps);

    public static void Normalize(Configuration c)
    {
        if (c.SwapBackgroundOpacity is < -1 or > 100) c.SwapBackgroundOpacity = -1;
        if (c.SwapRounding is < -1 or > 32) c.SwapRounding = -1;
        if (c.SwapSpacing is < -1 or > 24) c.SwapSpacing = -1;
        if (c.SwapTintRgb is < 0 or > 0xffffff) c.SwapTintRgb = 0x141618;
        c.LauncherSize = ButtonSize(c.LauncherSize);
        c.ButtonSize = TileSize(c.ButtonSize);
        c.PanelScale = PanelScale(c.PanelScale);
        c.ButtonsPerRow = Math.Clamp(c.ButtonsPerRow, 1, 16);
        c.MouseDelaySteps = Delay(c.MouseDelaySteps);
        c.ControllerDelaySteps = Delay(c.ControllerDelaySteps);
        if (c.LauncherPosition is { } p && (!(p.X is >= 0 and <= 1) || !(p.Y is >= 0 and <= 1)))
            c.LauncherPosition = null;
    }
}
