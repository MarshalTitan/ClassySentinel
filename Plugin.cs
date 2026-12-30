using System.Numerics;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SentinelCore.UI;

namespace ClassySentinel;

public sealed partial class Plugin : IDalamudPlugin
{
    private const string CommandName = "/classysentinel";
    private const string ShortCommandName = "/csentinel";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider GameInteropProvider { get; private set; } = null!;

    private readonly PanelSession panel = new();
    private readonly WindowSystem windowSystem = new("ClassySentinel");
    private readonly UnifiedPanelWindow mainPanel;
    private readonly SettingsWindow settingsWindow;
    private readonly IDisposable appearance;
    private bool configurationDirty;
    private DateTime saveConfigurationAfterUtc;

    private Action? releaseSummary;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? Configuration.CreateNew();
        Configuration.Design ??= new();
        LauncherOptions.Normalize(Configuration);
        Fonts = new ObsidianFonts(PluginInterface);
        Gearsets = new GearsetService(DataManager, PlayerState, ChatGui, Log, Configuration);
        Controller = new ControllerNavigation(this, GameInteropProvider);
        mainPanel = new UnifiedPanelWindow(this);
        settingsWindow = new SettingsWindow(this);
        windowSystem.AddWindow(mainPanel);
        windowSystem.AddWindow(settingsWindow);

        var command = new CommandInfo(OnCommand)
        {
            HelpMessage = "Toggle Classy Sentinel. Options: show, hide, lock, unlock, config, refresh",
        };
        CommandManager.AddHandler(CommandName, command);
        CommandManager.AddHandler(ShortCommandName, command);

        appearance = SentinelCore.UI.Appearance.Attach(PluginInterface, "ClassySentinel");
        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.Draw += DrawLauncherButton;
        PluginInterface.UiBuilder.OpenMainUi += ToggleBars;
        PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
        Framework.Update += OnFrameworkUpdate;

        RegisterLoadouts();
        RegisterSwapAppearance();
        Gearsets.ForceRefresh();
        MaintainGearsetReferences();
        try
        {
            var summary = PluginInterface.GetIpcProvider<string>("Sentinel.ClassySentinel.Summary.v1");
            summary.RegisterFunc(ReadSummary);
            releaseSummary = summary.UnregisterFunc;
        }
        catch
        {
            Log.Warning("Optional Hub summary registration failed.");
        }
    }

    private string ReadSummary()
    {
        try
        {
            if (releaseSummary == null || !Framework.IsInFrameworkUpdateThread || !PlayerState.IsLoaded ||
                Gearsets.ScannedCharacter == 0 || Gearsets.ScannedCharacter != PlayerState.ContentId)
                return "Waiting for gear sets";

            return HubSummary.Format(PlayerState.ClassJob.ValueNullable?.Abbreviation.ExtractText(), Gearsets.Gearsets.Count);
        }
        catch
        {
            return "Summary unavailable";
        }
    }

    public Configuration Configuration { get; }

    internal ObsidianFonts Fonts { get; }

    public GearsetService Gearsets { get; }

    public ControllerNavigation Controller { get; }

    internal bool PanelVisible => panel.IsOpen || Controller.IsActive;
    internal bool MouseLauncherOpen => panel.FromButton;
    private bool CurrentCharacterReady => PlayerState.IsLoaded && Gearsets.ScannedCharacter != 0
                                           && Gearsets.ScannedCharacter == PlayerState.ContentId;

    public void Dispose()
    {
        try { releaseSummary?.Invoke(); }
        catch { Log.Warning("Optional Hub summary cleanup failed."); }
        releaseSummary = null;
        UnregisterSwapAppearance();
        planning?.Dispose();
        Controller.Dispose();
        Framework.Update -= OnFrameworkUpdate;
        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.Draw -= DrawLauncherButton;
        appearance.Dispose();
        PluginInterface.UiBuilder.OpenMainUi -= ToggleBars;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        CommandManager.RemoveHandler(CommandName);
        CommandManager.RemoveHandler(ShortCommandName);
        windowSystem.RemoveAllWindows();
        settingsWindow.Dispose();
        Fonts.Dispose();

        if (configurationDirty)
            PluginInterface.SavePluginConfig(Configuration);
    }

    public void SetDefaultGearset(GearsetInfo gearset)
    {
        var previousDefault = Gearsets.GetDefault(gearset.ClassJobId);
        var preservePrevious = previousDefault is not null
                               && previousDefault.GearsetId != gearset.GearsetId
                               && Configuration.IsDefaultGearsetVisible(previousDefault);

        Configuration.DefaultGearsetEntries[gearset.ClassJobId] = GearsetReference.From(gearset);
        Configuration.DefaultGearsets.Remove(gearset.ClassJobId);
        Configuration.AdditionalGearsets.RemoveAll(
            saved => !GearsetReference.IsValidSavedReference(saved) || saved.Matches(gearset));
        if (preservePrevious
            && previousDefault is not null
            && !Configuration.AdditionalGearsets.Any(
                saved => GearsetReference.IsValidSavedReference(saved) && saved.Matches(previousDefault)))
        {
            Configuration.AdditionalGearsets.Add(GearsetReference.From(previousDefault));
        }
        Configuration.HiddenDefaultGearsets.RemoveAll(
            saved => !GearsetReference.IsValidSavedReference(saved) || saved.ClassJobId == gearset.ClassJobId);
        SaveConfiguration();
    }

    public void SetAdditionalGearsetVisibility(GearsetInfo gearset, bool visible)
    {
        Configuration.AdditionalGearsets.RemoveAll(
            saved => !GearsetReference.IsValidSavedReference(saved) || saved.Matches(gearset));
        if (visible)
            Configuration.AdditionalGearsets.Add(GearsetReference.From(gearset));
        SaveConfiguration();
    }

    public void SetManualPanelOpen(bool open)
    {
        Controller.Deactivate();
        if (open)
            panel.Open();
        else
            panel.Close();
    }

    internal void CloseManualPanel() => panel.Close();

    private void ToggleLauncherPanel()
    {
        if (PanelVisible)
            SetManualPanelOpen(false);
        else if (CurrentCharacterReady && mainPanel.BuildNavigationRows().Count != 0)
            panel.Open(fromButton: true);
        else
            settingsWindow.OpenGearsets();
    }

    internal void EquipFromPanel(GearsetReference target, bool controller)
    {
        // A retry always replaces the last countdown, including a failed retry.
        panel.CancelTimer();
        if (!CurrentCharacterReady || !Gearsets.Equip(target))
            return;

        // Latch held buttons immediately. The remaining display time is passive.
        Controller.Deactivate();
        panel.EquipRequested(target, controller, Configuration, Environment.TickCount64);
    }

    public void RememberPanelPosition(Vector2 position)
    {
        if (!PanelPositionPolicy.IsFinite(position))
            return;

        var current = Configuration.PanelPosition;
        if (current is not null
            && Math.Abs(current.X - position.X) < 0.5f
            && Math.Abs(current.Y - position.Y) < 0.5f)
        {
            return;
        }

        Configuration.PanelPosition = new BarPosition { X = position.X, Y = position.Y };
        MarkConfigurationDirty();
    }

    public void ResetPanelPosition()
    {
        Configuration.PanelPosition = null;
        mainPanel.ResetPosition();
        SaveConfiguration();
    }

    public void SetDefaultGearsetVisibility(GearsetInfo gearset, bool visible)
    {
        Configuration.HiddenDefaultGearsets.RemoveAll(
            saved => !GearsetReference.IsValidSavedReference(saved) || saved.Matches(gearset));
        if (!visible)
            Configuration.HiddenDefaultGearsets.Add(GearsetReference.From(gearset));
        SaveConfiguration();
    }

    public void SaveConfiguration()
    {
        PluginInterface.SavePluginConfig(Configuration);
        configurationDirty = false;
    }

    internal void MarkConfigurationDirty()
    {
        configurationDirty = true;
        saveConfigurationAfterUtc = DateTime.UtcNow.AddSeconds(1);
    }

    private void OnFrameworkUpdate(IFramework _)
    {
        Gearsets.RefreshIfDue();
        MaintainGearsetReferences();
        TickLoadouts();
        var rows = mainPanel.BuildNavigationRows();
        var available = CurrentCharacterReady && rows.Count > 0;
        if (!available)
            panel.Close();
        else
            panel.Update(Environment.TickCount64, panel.NeedsConfirmation ? Gearsets.GetCurrentGearset() : null,
                panel.NeedsConfirmation ? PlayerState.ClassJob.RowId : 0);
        Controller.Update(rows, available);
        if (configurationDirty && DateTime.UtcNow >= saveConfigurationAfterUtc)
            SaveConfiguration();
    }

    private void MaintainGearsetReferences()
    {
        var repaired = Configuration.TryRepairSavedGearsetReferences();
        var changed = repaired;
        changed |= Configuration.TryMigrateGearsetReferences(Gearsets.Gearsets);
        changed |= Configuration.TryMigrateTheme();
        changed |= Configuration.EnsureAutomaticDefaults(Gearsets.Gearsets);
        if (repaired)
            Log.Warning("Removed one or more invalid saved gear-set references from configuration.");
        if (changed)
            SaveConfiguration();
    }

    private void ToggleBars() => SetManualPanelOpen(!PanelVisible);

    internal void OpenPanelSettings()
    {
        // Leave the panel visible for live adjustments and release R3 capture.
        if (Controller.IsActive)
            SetManualPanelOpen(true);
        OpenSettings();
    }

    private void OpenSettings() => settingsWindow.OpenAndExpand();

    private void OnCommand(string command, string arguments)
    {
        switch (arguments.Trim().ToLowerInvariant())
        {
            case "show":
                SetManualPanelOpen(true);
                break;
            case "hide":
                SetManualPanelOpen(false);
                break;
            case "lock":
                Configuration.Locked = true;
                SaveConfiguration();
                break;
            case "unlock":
                Configuration.Locked = false;
                SaveConfiguration();
                break;
            case "config":
            case "settings":
                OpenSettings();
                break;
            case "refresh":
                Gearsets.ForceRefresh();
                break;
            default:
                ToggleBars();
                break;
        }
    }
}
