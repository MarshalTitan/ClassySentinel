using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SentinelCore.UI;

namespace ClassySentinel;

public sealed class UnifiedPanelWindow : Window
{
    private static readonly Vector2 MinimumReachableArea = new(48f, 32f);

    private readonly Plugin plugin;
    private readonly SentinelModernStyleScope modernStyle = new();
    private ObsidianStyle.Scope obsidianStyle;
    private bool legacyFontScale;
    private bool compactClassic;
    private SentinelStyleScope? classicStyle;
    private bool forcePositionOnce = true;

    public UnifiedPanelWindow(Plugin plugin)
        : base("Classy Sentinel##ClassySentinel-Panel")
    {
        this.plugin = plugin;
        IsOpen = true;
        ShowCloseButton = false;
        RespectCloseHotkey = false;
        Position = GetConfiguredOrDefaultPosition();
        PositionCondition = ImGuiCond.Always;
    }

    public override bool DrawConditions()
        => plugin.PanelVisible
           && Plugin.PlayerState.IsLoaded
           && BuildNavigationRows().Count > 0;

    public override void PreDraw()
    {
        Flags = ImGuiWindowFlags.NoTitleBar
                | ImGuiWindowFlags.NoScrollbar
                | ImGuiWindowFlags.NoScrollWithMouse
                | ImGuiWindowFlags.AlwaysAutoResize
                | ImGuiWindowFlags.NoSavedSettings
                | ImGuiWindowFlags.NoDocking;

        if (SwapAppearance.CustomBackdrop(plugin.Configuration))
            Flags |= ImGuiWindowFlags.NoBackground;

        if (plugin.Configuration.Locked)
            Flags |= ImGuiWindowFlags.NoMove;
        if (plugin.Configuration.Locked && plugin.Configuration.ClickThroughWhenLocked && !plugin.MouseLauncherOpen)
            Flags |= ImGuiWindowFlags.NoInputs;

        if (forcePositionOnce)
        {
            var viewport = ImGui.GetMainViewport();
            Position = PanelPositionPolicy.KeepReachable(
                GetConfiguredOrDefaultPosition(),
                GetDefaultPosition(),
                viewport.WorkPos,
                viewport.WorkSize,
                MinimumReachableArea);
            PositionCondition = ImGuiCond.Always;
        }

        var scale = GetScale();
        if (IsObsidian)
            obsidianStyle = ObsidianStyle.Push(plugin.Configuration.Design, plugin.Fonts, PanelScale);
        if (IsModern)
            modernStyle.Push(scale);
        else
            classicStyle = SentinelStyleScope.PushWindow(scale);

        // Modern themes already scale these with the panel. Classic inherits
        // the game's full-size spacing, which can dwarf the smallest tiles.
        compactClassic = Compact && !IsModern;
        if (compactClassic)
        {
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8f, 7f) * scale);
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(10f, 6f) * scale);
        }
    }

    public override void Draw()
    {
        // Keep the previous minimum text size as the controls shrink. Obsidian
        // already chooses a readable minimum face from its physical font atlas.
        if (!IsObsidian || legacyFontScale)
            ImGui.SetWindowFontScale(IsObsidian ? 1f : MathF.Max(0.6f, PanelScale));
        legacyFontScale = !IsObsidian;
        if (SwapAppearance.CustomBackdrop(plugin.Configuration))
            SwapAppearance.DrawPanel(plugin.Configuration, GetScale());
        DrawPanelHeader();

        var firstCategory = true;
        foreach (var category in Enum.GetValues<JobCategory>())
        {
            var gearsets = GetVisibleGearsets(category);
            if (gearsets.Count == 0)
                continue;

            if (!firstCategory)
            {
                if (!Compact) ImGui.Spacing();
                ImGui.Separator();
                if (!Compact) ImGui.Spacing();
            }

            if (plugin.Configuration.ShowCategoryHeaders)
            {
                var headerPalette = GetRolePalette(GetCategoryRoleHue(category));
                ImGui.TextColored(headerPalette.Header, category.DisplayName().ToUpperInvariant());
                if (!Compact) ImGui.Spacing();
            }

            var spacing = plugin.Configuration.SwapSpacing;
            if (spacing >= 0)
                ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(spacing * GetScale()));
            for (var index = 0; index < gearsets.Count; index++)
            {
                var gearset = gearsets[index];
                var duplicateCount = gearsets.Count(other => other.ClassJobId == gearset.ClassJobId);
                DrawGearsetButton(gearset, duplicateCount > 1);

                var shouldWrap = (index + 1) % Math.Max(1, plugin.Configuration.ButtonsPerRow) == 0;
                if (!shouldWrap && index < gearsets.Count - 1)
                    ImGui.SameLine();
            }

            if (spacing >= 0)
                ImGui.PopStyleVar();
            firstCategory = false;
        }

        if (plugin.Controller.IsActive)
            DrawControllerFooter();

        RememberCurrentPosition();
    }

    public override void PostDraw()
    {
        if (forcePositionOnce)
        {
            forcePositionOnce = false;
            PositionCondition = ImGuiCond.FirstUseEver;
        }

        if (compactClassic)
            ImGui.PopStyleVar(2);
        modernStyle.Pop();
        obsidianStyle.Dispose();
        obsidianStyle = default;
        classicStyle?.Dispose();
        classicStyle = null;
    }

    public IReadOnlyList<NavigationRow> BuildNavigationRows()
    {
        var rows = new List<NavigationRow>();
        var rowSize = Math.Max(1, plugin.Configuration.ButtonsPerRow);

        foreach (var category in Enum.GetValues<JobCategory>())
        {
            var gearsets = GetVisibleGearsets(category);
            for (var index = 0; index < gearsets.Count; index += rowSize)
            {
                rows.Add(new NavigationRow(
                    category,
                    gearsets.Skip(index).Take(rowSize).Select(GearsetReference.From).ToArray()));
            }
        }

        return rows;
    }

    public void ResetPosition()
    {
        Position = GetDefaultPosition();
        forcePositionOnce = true;
    }

    private IReadOnlyList<GearsetInfo> GetVisibleGearsets(JobCategory category)
    {
        if (!plugin.Configuration.IsCategoryVisible(category))
            return Array.Empty<GearsetInfo>();

        return plugin.Gearsets.VisibleGearsetsIn(category);
    }

    private void DrawPanelHeader()
    {
        if (PanelHeader.Draw(plugin.Controller.IsActive, Compact, ImGuiHelpers.GlobalScale, ThemeHeader, ThemeController))
            plugin.OpenPanelSettings();

        ImGui.Separator();
        if (!Compact) ImGui.Spacing();
    }

    private void DrawGearsetButton(GearsetInfo gearset, bool hasDuplicateJob)
    {
        var defaultGearset = plugin.Gearsets.GetDefault(gearset.ClassJobId);
        var isDefault = defaultGearset is not null && defaultGearset.GearsetId == gearset.GearsetId;
        var currentGearset = plugin.Gearsets.GetCurrentGearset();
        var isCurrent = currentGearset is not null
            ? currentGearset.GearsetId == gearset.GearsetId && currentGearset.ClassJobId == gearset.ClassJobId
            : isDefault && Plugin.PlayerState.ClassJob.IsValid && Plugin.PlayerState.ClassJob.RowId == gearset.ClassJobId;
        var reference = GearsetReference.From(gearset);
        var isControllerFocused = plugin.Controller.IsActive
                                  && reference.Equals(plugin.Controller.SelectedGearset);
        var size = new Vector2(LauncherOptions.TileSize(plugin.Configuration.ButtonSize)) * GetScale();
        var palette = GetRolePalette(gearset.RoleHue);
        var idle = isCurrent ? Blend(palette.Idle, ThemeCurrent, 0.25f) : palette.Idle;
        var hover = isCurrent ? Blend(palette.Hover, ThemeCurrent, 0.25f) : palette.Hover;
        var border = isControllerFocused ? ThemeController : isCurrent ? ThemeHeader : palette.Border;
        var borderSize = isControllerFocused ? 3f : isCurrent ? 2f : 1f;

        ImGui.PushID($"gearset-{reference.ImGuiId}");
        ImGui.PushStyleColor(ImGuiCol.Button, idle);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, hover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, palette.Active);
        ImGui.PushStyleColor(ImGuiCol.Border, border);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, borderSize * GetScale());
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 5f * GetScale());

        bool clicked;
        if (gearset.IconId != 0)
        {
            var texture = Plugin.TextureProvider
                .GetFromGameIcon(new GameIconLookup(gearset.IconId))
                .GetWrapOrDefault();
            clicked = texture is not null
                ? ImGui.ImageButton(texture.Handle, size, Vector2.Zero, Vector2.One, Vector4.Zero, Vector4.One)
                : DrawFallbackButton(gearset.JobAbbreviation, size);
        }
        else
        {
            clicked = DrawFallbackButton(gearset.JobAbbreviation, size);
        }

        if (clicked)
            plugin.EquipFromPanel(reference, false);

        var itemMin = ImGui.GetItemRectMin();
        var itemMax = ImGui.GetItemRectMax();
        if (isCurrent)
            DrawCurrentEquippedOverlay(itemMin, itemMax);

        if (hasDuplicateJob)
            DrawDuplicateBadge(gearset, itemMin, itemMax);

        if (isControllerFocused)
        {
            DrawControllerFocusOverlay(itemMin, itemMax);
            DrawControllerSelectionLabel(gearset, itemMin, itemMax);
        }

        if (ImGui.IsItemHovered())
            DrawTooltip(gearset, isDefault, isCurrent, isControllerFocused);

        DrawMouseGearsetMenu(gearset, isDefault);

        ImGui.PopStyleVar(2);
        ImGui.PopStyleColor(4);
        ImGui.PopID();
    }

    private static bool DrawFallbackButton(string abbreviation, Vector2 iconSize)
    {
        // Match ImageButton's padded footprint while the game icon is loading.
        var tile = iconSize + ImGui.GetStyle().FramePadding * 2f;
        var clicked = ImGui.Button("##job", tile);
        var text = ImGui.CalcTextSize(abbreviation);
        var fit = FitText(text, tile * 0.9f);
        if (fit > 0)
            ImGui.GetWindowDrawList().AddText(ImGui.GetFont(), ImGui.GetFontSize() * fit,
                ImGui.GetItemRectMin() + (tile - text * fit) * 0.5f, ImGui.GetColorU32(ImGuiCol.Text), abbreviation);
        return clicked;
    }

    private static float FitText(Vector2 text, Vector2 available)
        => text.X <= 0 || text.Y <= 0 ? 0 : MathF.Min(1f, MathF.Min(available.X / text.X, available.Y / text.Y));

    private void DrawMouseGearsetMenu(GearsetInfo gearset, bool isDefault)
    {
        if (!ImGui.BeginPopupContextItem("gearsets"))
            return;

        ImGui.TextColored(ThemeHeader, $"{gearset.JobName} ({gearset.JobAbbreviation})");
        if(!plugin.PrivateDisplay)ImGui.TextUnformatted(gearset.GearsetName);
        ImGui.TextDisabled($"Gear Set #{gearset.GearsetId + 1}");
        ImGui.Separator();

        if (ImGui.MenuItem("Equip this gear set"))
            plugin.EquipFromPanel(GearsetReference.From(gearset), false);

        if (!isDefault && ImGui.MenuItem("Make default for this job"))
            plugin.SetDefaultGearset(gearset);

        var visibilityLabel = isDefault ? "Hide default tile" : "Remove from launcher";
        if (ImGui.MenuItem(visibilityLabel))
        {
            if (isDefault)
                plugin.SetDefaultGearsetVisibility(gearset, false);
            else
                plugin.SetAdditionalGearsetVisibility(gearset, false);
        }

        if(plugin.Book is {} book)
        {
            var favourite=book.Find(gearset)?.Favourite==true;
            if(ImGui.MenuItem(favourite?"Remove favourite":"Add favourite"))
            {book.Ensure(gearset).Favourite=!favourite;plugin.PersistLoadout();}
        }
        ImGui.EndPopup();
    }

    private void DrawDuplicateBadge(GearsetInfo gearset, Vector2 itemMin, Vector2 itemMax)
    {
        var badge = $"#{gearset.GearsetId + 1}";
        var scale = GetScale();
        var textSize = ImGui.CalcTextSize(badge);
        var padding = new Vector2(3f, 1f) * scale;
        var inset = new Vector2(2f * scale);
        var tile = itemMax - itemMin;
        var available = tile - 2f * (padding + inset);
        available.Y = MathF.Min(available.Y, tile.Y * 0.6f);
        if (textSize.X > available.X || textSize.Y > available.Y)
        {
            // Preserve the exact slot number without spilling into adjacent tiles.
            badge = badge[1..];
            textSize = ImGui.CalcTextSize(badge);
        }
        var fit = FitText(textSize, available);
        if (fit <= 0) return;
        var badgeMax = itemMax - inset;
        var badgeMin = badgeMax - textSize * fit - padding * 2f;
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(badgeMin, badgeMax, ImGui.ColorConvertFloat4ToU32(ThemePanelBackground), 3f * scale);
        drawList.AddText(ImGui.GetFont(), ImGui.GetFontSize() * fit, badgeMin + padding,
            ImGui.ColorConvertFloat4ToU32(ThemeHeader), badge);
    }

    private void DrawControllerFocusOverlay(Vector2 itemMin, Vector2 itemMax)
    {
        var scale = GetScale();
        var expansion = new Vector2(2f * scale);
        ImGui.GetWindowDrawList().AddRect(
            itemMin - expansion,
            itemMax + expansion,
            ImGui.ColorConvertFloat4ToU32(ThemeControllerGlow),
            6f * scale,
            ImDrawFlags.None,
            MathF.Max(1f, 2f * scale));
    }

    private void DrawCurrentEquippedOverlay(Vector2 itemMin, Vector2 itemMax)
    {
        var scale = GetScale();
        var inset = new Vector2(2.5f * scale);
        ImGui.GetWindowDrawList().AddRect(
            itemMin + inset,
            itemMax - inset,
            ImGui.ColorConvertFloat4ToU32(ThemeHeader),
            3.5f * scale,
            ImDrawFlags.None,
            MathF.Max(1f, scale));
    }

    private void DrawControllerSelectionLabel(GearsetInfo gearset, Vector2 itemMin, Vector2 itemMax)
    {
        var scale = GetScale();
        var padding = new Vector2(7f, 4f) * scale;
        var textSize = ImGui.CalcTextSize(plugin.PrivateDisplay?gearset.JobName:gearset.GearsetName);
        var labelSize = textSize + (padding * 2f);
        var labelMin = new Vector2(itemMin.X, itemMax.Y + (5f * scale));
        var viewport = ImGui.GetMainViewport();
        var workMin = viewport.WorkPos;
        var workMax = viewport.WorkPos + viewport.WorkSize;

        if (labelMin.X + labelSize.X > workMax.X)
            labelMin.X = workMax.X - labelSize.X;
        labelMin.X = Math.Max(workMin.X, labelMin.X);

        if (labelMin.Y + labelSize.Y > workMax.Y)
            labelMin.Y = itemMin.Y - labelSize.Y - (5f * scale);
        labelMin.Y = Math.Max(workMin.Y, labelMin.Y);

        var labelMax = labelMin + labelSize;
        var drawList = ImGui.GetForegroundDrawList();
        drawList.AddRectFilled(labelMin, labelMax, ImGui.ColorConvertFloat4ToU32(ThemePanelBackground), 5f * scale);
        drawList.AddRect(labelMin, labelMax, ImGui.ColorConvertFloat4ToU32(ThemeController), 5f * scale);
        drawList.AddText(labelMin + padding, ImGui.ColorConvertFloat4ToU32(ThemeText), plugin.PrivateDisplay?gearset.JobName:gearset.GearsetName);
    }

    private void DrawControllerFooter()
    {
        if (!Compact) ImGui.Spacing();
        ImGui.Separator();
        if (!Compact) ImGui.Spacing();
        var action = plugin.Configuration.SwapConfirm ? "CIRCLE EQUIP" : "X EQUIP";
        ImGui.TextColored(ThemeController, Compact ? action : $"R3 MODE  |  {action}");
    }

    private void DrawTooltip(GearsetInfo gearset, bool isDefault, bool isCurrent, bool isControllerFocused)
    {
        ImGui.BeginTooltip();
        ImGui.TextColored(ThemeHeader, $"{gearset.JobName} ({gearset.JobAbbreviation})");
        if(!plugin.PrivateDisplay)ImGui.TextUnformatted(gearset.GearsetName);
        ImGui.TextDisabled($"Gear Set #{gearset.GearsetId + 1}");
        ImGui.TextUnformatted(plugin.Gearsets.Readiness(gearset));
        if(plugin.Book?.Find(gearset) is {} data)
        {
            if(data.Favourite)ImGui.TextColored(ThemeHeader,"Favourite");
            if(!plugin.PrivateDisplay && data.Note.Length>0)ImGui.TextUnformatted(data.Note);
        }
        if (gearset.ItemLevel > 0)
            ImGui.TextDisabled($"Item level {gearset.ItemLevel}");
        if (isDefault)
            ImGui.TextColored(ThemeHeader, "Default gear set");
        if (isCurrent)
            ImGui.TextColored(ThemeHeader, "Currently equipped gear set");
        if (isControllerFocused)
            ImGui.TextColored(ThemeController, "Controller selection");
        ImGui.TextDisabled("Right-click for gear-set options.");
        ImGui.EndTooltip();
    }

    private Vector2 GetConfiguredOrDefaultPosition()
    {
        var saved = plugin.Configuration.PanelPosition;
        return saved is null ? GetDefaultPosition() : new Vector2(saved.X, saved.Y);
    }

    private static Vector2 GetDefaultPosition() => new(180f, 220f);

    private void RememberCurrentPosition()
    {
        // Draw() executes while this panel is still the active ImGui window.
        // WindowHost invokes PostDraw() only after ImGui.End(), so querying the
        // current window there can capture an unrelated window's coordinates.
        var position = ImGui.GetWindowPos();
        var viewport = ImGui.GetMainViewport();
        var reachablePosition = PanelPositionPolicy.KeepReachable(
            position,
            GetDefaultPosition(),
            viewport.WorkPos,
            viewport.WorkSize,
            ImGui.GetWindowSize());

        if (Vector2.DistanceSquared(position, reachablePosition) >= 0.25f)
        {
            ImGui.SetWindowPos(reachablePosition, ImGuiCond.Always);
            position = reachablePosition;
        }

        // Keep the Window fallback synchronized without forcing it each frame.
        Position = position;
        plugin.RememberPanelPosition(position);
    }

    private float PanelScale => LauncherOptions.PanelScale(plugin.Configuration.PanelScale);

    private bool Compact => PanelScale < 0.6f;

    private float GetScale() => ImGuiHelpers.GlobalScale * PanelScale;

    private int EffectiveTheme => Appearance.Resolve(plugin.Configuration.Theme);
    private bool IsObsidian => EffectiveTheme == (int)SentinelThemeKind.Obsidian;

    private bool IsModern => IsObsidian || EffectiveTheme == (int)SentinelThemeKind.Modern;

    private Vector4 ThemePanelBackground
        => IsModern ? SentinelThemePalette.Canvas : SentinelPalette.WindowBackground;

    private Vector4 ThemeHeader
        => IsModern ? SentinelThemePalette.AccentStrong : SentinelPalette.HeaderGold;

    private Vector4 ThemeController
        => IsModern ? SentinelThemePalette.Accent : SentinelPalette.AccentBlue;

    private Vector4 ThemeControllerGlow => WithAlpha(ThemeController, 0.48f);

    private Vector4 ThemeCurrent
        => IsModern ? SentinelThemePalette.Teal : SentinelPalette.HeaderGold;

    private Vector4 ThemeText
        => IsModern ? SentinelThemePalette.Text : SentinelPalette.Text;

    private static RoleHue GetCategoryRoleHue(JobCategory category) => category switch
    {
        JobCategory.Tank => RoleHue.Tank,
        JobCategory.Healer => RoleHue.Healer,
        JobCategory.MeleeDps => RoleHue.Melee,
        JobCategory.PhysicalRangedDps => RoleHue.PhysicalRanged,
        JobCategory.MagicalRangedDps => RoleHue.MagicalRanged,
        _ => RoleHue.Neutral,
    };

    private RolePalette GetRolePalette(RoleHue roleHue)
    {
        var role = GetJobPalette(roleHue);
        // Role hues still identify groups. All tile surfaces and interaction
        // states use the shared Obsidian palette, including the controller menu.
        return IsObsidian || Appearance.Styled ? GetNeutralPalette() with { Header = role.Header } : role;
    }

    private RolePalette GetJobPalette(RoleHue roleHue) => roleHue switch
    {
        RoleHue.Tank => new(
            new Vector4(0.045f, 0.090f, 0.155f, 0.98f),
            new Vector4(0.095f, 0.205f, 0.350f, 1f),
            new Vector4(0.145f, 0.285f, 0.460f, 1f),
            new Vector4(0.24f, 0.46f, 0.70f, 0.90f),
            new Vector4(0.46f, 0.68f, 0.91f, 1f)),
        RoleHue.Healer => new(
            new Vector4(0.045f, 0.125f, 0.075f, 0.98f),
            new Vector4(0.095f, 0.265f, 0.155f, 1f),
            new Vector4(0.145f, 0.365f, 0.215f, 1f),
            new Vector4(0.27f, 0.61f, 0.38f, 0.90f),
            new Vector4(0.48f, 0.80f, 0.56f, 1f)),
        RoleHue.Melee => new(
            new Vector4(0.145f, 0.055f, 0.060f, 0.98f),
            new Vector4(0.310f, 0.105f, 0.110f, 1f),
            new Vector4(0.430f, 0.150f, 0.155f, 1f),
            new Vector4(0.69f, 0.29f, 0.29f, 0.90f),
            new Vector4(0.91f, 0.49f, 0.49f, 1f)),
        RoleHue.PhysicalRanged => new(
            new Vector4(0.155f, 0.090f, 0.035f, 0.98f),
            new Vector4(0.330f, 0.185f, 0.065f, 1f),
            new Vector4(0.455f, 0.255f, 0.090f, 1f),
            new Vector4(0.76f, 0.46f, 0.18f, 0.90f),
            new Vector4(0.93f, 0.65f, 0.35f, 1f)),
        RoleHue.MagicalRanged => new(
            new Vector4(0.105f, 0.050f, 0.150f, 0.98f),
            new Vector4(0.225f, 0.105f, 0.325f, 1f),
            new Vector4(0.315f, 0.150f, 0.440f, 1f),
            new Vector4(0.57f, 0.32f, 0.73f, 0.90f),
            new Vector4(0.75f, 0.50f, 0.91f, 1f)),
        _ => GetNeutralPalette(),
    };

    private RolePalette GetNeutralPalette()
    {
        if (IsModern)
        {
            return new RolePalette(
                SentinelThemePalette.SurfaceRaised,
                SentinelThemePalette.SurfaceHover,
                SentinelThemePalette.SurfaceActive,
                SentinelThemePalette.Border,
                SentinelThemePalette.AccentStrong);
        }

        var palette = SentinelPalette.ForRole(SentinelCore.Jobs.RoleHue.Neutral);
        return new RolePalette(palette.Idle, palette.Hover, palette.Active, palette.Border, palette.Header);
    }

    private static Vector4 Blend(Vector4 first, Vector4 second, float amount)
        => Vector4.Lerp(first, second, Math.Clamp(amount, 0f, 1f));

    private static Vector4 WithAlpha(Vector4 colour, float alpha)
        => new(colour.X, colour.Y, colour.Z, alpha);

    private readonly record struct RolePalette(
        Vector4 Idle,
        Vector4 Hover,
        Vector4 Active,
        Vector4 Border,
        Vector4 Header);
}
