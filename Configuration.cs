using Dalamud.Configuration;

namespace ClassySentinel;

[Serializable]
public sealed partial class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = ThemeMigrationPolicy.CurrentConfigurationVersion;

    // Persisted as an integer so an invalid or future value can be normalized
    // safely without preventing the rest of the configuration from loading.
    public float WindowOpacity { get; set; } = 1f;

    public int Theme { get; set; } = ThemeMigrationPolicy.Classic;

    // Files without a saved theme keep the legacy migration default.
    public static Configuration CreateNew() => new() { Theme = ThemeMigrationPolicy.Obsidian };

    // Sentinel Modern uses an in-theme compact header instead of ImGui's
    // native collapsed title bar. Preserve both the state and restore size.
    public bool ModernWindowCollapsed { get; set; }

    public float ModernExpandedWidth { get; set; }

    public float ModernExpandedHeight { get; set; }

    // Retained only so version 3 configurations deserialize cleanly. Panel
    // visibility is now temporary runtime state and is never restored on load.
    public bool Visible { get; set; }

    public bool Locked { get; set; }

    public Dictionary<string,GearBook> Books {get;set;} = new();
    public bool SwapConfirm {get;set;}
    public bool WrapSelector {get;set;}
    public int SelectorStart {get;set;}

    public bool ShowCategoryHeaders { get; set; } = true;

    public bool ClickThroughWhenLocked { get; set; }

    // The overlay button and the full panel have independent anchors and locks.
    // LauncherPosition stores fractions of the available travel on each axis.
    public bool ShowLauncherButton { get; set; }
    public bool LauncherLocked { get; set; }
    public int LauncherSize { get; set; } = 32;
    public BarPosition? LauncherPosition { get; set; }

    // Zero is immediate. Each subsequent step adds half a second.
    public int MouseDelaySteps { get; set; } = 1;
    public int ControllerDelaySteps { get; set; }

    public float ButtonSize { get; set; } = 40f;

    // A value of -1 follows the exact active theme, including fractional alpha.
    // Missing fields in older configurations leave their original panel untouched.
    public int SwapBackgroundOpacity { get; set; } = -1;
    public bool SwapBorder { get; set; } = true;
    public bool SwapShadow { get; set; }
    public bool SwapHoverOnly { get; set; }
    public bool SwapTintEnabled { get; set; }
    public int SwapTintRgb { get; set; } = 0x141618;
    public int SwapRounding { get; set; } = -1;
    public int SwapSpacing { get; set; } = -1;

    public float PanelScale { get; set; } = 1f;

    public int ButtonsPerRow { get; set; } = 8;

    // Version 3 migration source. New defaults use the compound identity below.
    public Dictionary<uint, int> DefaultGearsets { get; set; } = new();

    // Stable ClassJob row ID -> exact saved gear-set identity.
    public Dictionary<uint, GearsetReference> DefaultGearsetEntries { get; set; } = new();

    // Exact identities for user-selected non-default launcher entries.
    public List<GearsetReference> AdditionalGearsets { get; set; } = new();

    // Exact identities for automatic defaults the user chose to hide.
    public List<GearsetReference> HiddenDefaultGearsets { get; set; } = new();

    // Version 3 migration source. New visibility state is gear-set-specific.
    public HashSet<uint> HiddenClassJobIds { get; set; } = new();

    public Dictionary<string, bool> CategoryVisibility { get; set; } = new();

    public BarPosition? PanelPosition { get; set; }

    public bool IsCategoryVisible(JobCategory category)
        => !CategoryVisibility.TryGetValue(category.ToString(), out var visible) || visible;

    public bool IsDefaultGearsetVisible(GearsetInfo gearset)
        => !HiddenDefaultGearsets.Any(
            saved => GearsetReference.IsValidSavedReference(saved) && saved.Matches(gearset));

    public bool IsAdditionalGearsetVisible(GearsetInfo gearset)
        => AdditionalGearsets.Any(
            saved => GearsetReference.IsValidSavedReference(saved) && saved.Matches(gearset));

    public bool TryRepairSavedGearsetReferences()
    {
        var changed = false;

        if (DefaultGearsetEntries is null)
        {
            DefaultGearsetEntries = new Dictionary<uint, GearsetReference>();
            changed = true;
        }
        else
        {
            var invalidDefaultKeys = DefaultGearsetEntries
                .Where(saved => saved.Key == 0
                                || !GearsetReference.IsValidSavedReference(saved.Value)
                                || saved.Value.ClassJobId != saved.Key)
                .Select(saved => saved.Key)
                .ToArray();
            foreach (var key in invalidDefaultKeys)
                DefaultGearsetEntries.Remove(key);

            changed |= invalidDefaultKeys.Length > 0;
        }

        if (AdditionalGearsets is null)
        {
            AdditionalGearsets = new List<GearsetReference>();
            changed = true;
        }
        else
        {
            changed |= AdditionalGearsets.RemoveAll(
                saved => !GearsetReference.IsValidSavedReference(saved)) > 0;
        }

        if (HiddenDefaultGearsets is null)
        {
            HiddenDefaultGearsets = new List<GearsetReference>();
            changed = true;
        }
        else
        {
            changed |= HiddenDefaultGearsets.RemoveAll(
                saved => !GearsetReference.IsValidSavedReference(saved)) > 0;
        }

        return changed;
    }

    public bool TryMigrateGearsetReferences(IReadOnlyList<GearsetInfo> discoveredGearsets)
    {
        if (Version >= 4)
            return false;

        // Wait until character gear sets are available so an old slot ID can
        // be paired with its ClassJob and name instead of being migrated blind.
        if (DefaultGearsets.Count > 0 && discoveredGearsets.Count == 0)
            return false;

        foreach (var (classJobId, gearsetId) in DefaultGearsets)
        {
            var exactLegacyMatch = discoveredGearsets.FirstOrDefault(
                gearset => gearset.ClassJobId == classJobId && gearset.GearsetId == gearsetId);
            if (exactLegacyMatch is not null)
                DefaultGearsetEntries[classJobId] = GearsetReference.From(exactLegacyMatch);
        }

        foreach (var job in discoveredGearsets.GroupBy(gearset => gearset.ClassJobId))
        {
            if (!DefaultGearsetEntries.ContainsKey(job.Key))
                DefaultGearsetEntries[job.Key] = GearsetReference.From(job.OrderBy(gearset => gearset.GearsetId).First());
        }

        foreach (var hiddenClassJobId in HiddenClassJobIds)
        {
            if (DefaultGearsetEntries.TryGetValue(hiddenClassJobId, out var hiddenDefault))
                HiddenDefaultGearsets.Add(hiddenDefault);
        }

        DefaultGearsets.Clear();
        HiddenClassJobIds.Clear();
        Visible = false;
        Version = 4;
        return true;
    }

    public bool TryMigrateTheme()
    {
        var version = Version;
        var theme = Theme;
        if (!ThemeMigrationPolicy.Apply(ref version, ref theme))
            return false;

        Version = version;
        Theme = theme;
        return true;
    }

    public bool EnsureAutomaticDefaults(IReadOnlyList<GearsetInfo> discoveredGearsets)
    {
        if (Version < 4 || discoveredGearsets.Count == 0)
            return false;

        var changed = false;
        foreach (var job in discoveredGearsets.GroupBy(gearset => gearset.ClassJobId))
        {
            if (DefaultGearsetEntries.ContainsKey(job.Key))
                continue;

            DefaultGearsetEntries[job.Key] = GearsetReference.From(job.OrderBy(gearset => gearset.GearsetId).First());
            changed = true;
        }

        return changed;
    }
}

[Serializable]
public sealed class BarPosition
{
    public float X { get; set; }

    public float Y { get; set; }
}
