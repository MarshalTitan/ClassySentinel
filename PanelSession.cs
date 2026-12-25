namespace ClassySentinel;

// Controller capture belongs to ControllerNavigation. A pending or confirmed
// swap only needs to keep the panel visible, never to hold gameplay input.
internal sealed class PanelSession
{
    private const int ConfirmationTimeoutMs = 5000;
    private GearsetReference? pending;
    private long confirmBy;
    private long? closeAt;
    private int delayMs;

    public bool IsOpen { get; private set; }
    public bool FromButton { get; private set; }
    public bool NeedsConfirmation => pending != null;

    public void Open(bool fromButton = false)
    {
        CancelTimer();
        IsOpen = true;
        FromButton = fromButton;
    }

    public void Close()
    {
        CancelTimer();
        IsOpen = false;
        FromButton = false;
    }

    public void CancelTimer()
    {
        pending = null;
        closeAt = null;
    }

    public void EquipRequested(GearsetReference target, bool controller, Configuration config, long now)
    {
        Open(!controller && FromButton);
        pending = target;
        confirmBy = now + ConfirmationTimeoutMs;
        delayMs = LauncherOptions.Delay(controller ? config.ControllerDelaySteps : config.MouseDelaySteps)
                  * LauncherOptions.StepMilliseconds;
    }

    public void Update(long now, GearsetInfo? current, uint job)
    {
        if (pending != null)
        {
            if (now >= confirmBy)
            {
                // The game may have blocked the change after accepting the request.
                // Leave the panel available for retry and ignore late observations.
                CancelTimer();
                return;
            }
            if (current == null || !pending.Matches(current) || job != pending.ClassJobId)
                return;

            pending = null;
            closeAt = now + delayMs;
        }

        if (closeAt is long deadline && now >= deadline)
            Close();
    }
}
