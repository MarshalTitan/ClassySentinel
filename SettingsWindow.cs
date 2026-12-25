using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SentinelCore.UI;

namespace ClassySentinel;

public sealed partial class SettingsWindow : Window, IDisposable
{
    private static readonly Vector2 ClassicMinimumWindowSize = new(620f, 520f);
    private static readonly SentinelModernNavItem[] ModernPrimaryNavigation =
    [
        new("general", null, "General")
        {
            DrawIcon = static context => DrawModernNavigationIcon(FontAwesomeIcon.Cog, context),
        },
        new("controls", null, "Controls")
        {
            DrawIcon = static context => DrawModernNavigationIcon(FontAwesomeIcon.Keyboard, context),
        },
        new("appearance", null, "Appearance")
        {
            DrawIcon = static context => DrawModernNavigationIcon(FontAwesomeIcon.Palette, context),
        },
        new("gearsets", null, "Gear sets")
        {
            DrawIcon = static context => DrawModernNavigationIcon(FontAwesomeIcon.Tools, context),
        },
    ];

    private readonly Plugin plugin;
    private static readonly ObsidianPage[] ObsidianPages =
    [
        new((int)SettingsPage.General, "General", ObsidianIcon.Gear),
        new((int)SettingsPage.Controls, "Controls", ObsidianIcon.Tune),
        new((int)SettingsPage.Appearance, "Appearance", ObsidianIcon.Brush),
        new((int)SettingsPage.Gearsets, "Gear sets", ObsidianIcon.Layers),
    ];

    private readonly Action<int> selectObsidianPage;
    private readonly Action<ObsidianCanvas> drawObsidianPage;
    private readonly Action saveDesign;
    private bool obsidianActive;
    private ObsidianStyle.Scope obsidianStyle;
    private float ControlScale => obsidianActive ? ObsidianStyle.Scale : ImGuiHelpers.GlobalScale;
    private readonly SentinelThemeState<SettingsPage> themeState;
    private readonly SentinelModernStyleScope modernStyle = new();
    private readonly SentinelModernAppShellState modernShellState = new();
    private readonly Action<string> selectModernPage;
    private readonly Action drawModernPage;
    private readonly Action drawModernActionDock;
    private readonly Action requestModernCollapse;
    private readonly Action requestModernClose;
    private readonly Action<SentinelModernIconDrawContext> drawModernPluginIcon;
    private SentinelWindowOpacity.ForegroundScope classicOpacity;
    private SentinelWindowOpacity Opacity => new(plugin.Configuration.WindowOpacity, value => plugin.Configuration.WindowOpacity = value, plugin.SaveConfiguration);
    private readonly Action drawModernLauncherControl;
    private readonly Action drawModernButtonSizeControl;
    private readonly Action drawModernPanelScaleControl;
    private readonly Action drawModernButtonsPerRowControl;
    private readonly Action drawModernResetPositionControl;
    private readonly ImGuiWindowFlags classicWindowFlags;
    private SentinelStyleScope? classicStyle;
    private bool modernChanged;
    private bool modernThemeActive;
    private Vector2 modernFrameWindowSize;
    private Vector2? pendingModernSize;
    private bool expandOnNextDraw;
    private bool disposed;

    public SettingsWindow(Plugin plugin)
        : base("Classy Sentinel Settings##ClassySentinel-Settings")
    {
        this.plugin = plugin;
        themeState = new SentinelThemeState<SettingsPage>(
            SettingsPage.General,
            SentinelThemeState<SettingsPage>.NormalizeTheme(plugin.Configuration.Theme));
        selectObsidianPage = id => themeState.SelectPage((SettingsPage)id);
        drawObsidianPage = DrawObsidianPage;
        saveDesign = plugin.SaveConfiguration;
        selectModernPage = SelectModernPage;
        drawModernPage = DrawModernPage;
        drawModernActionDock = DrawModernActionDock;
        requestModernCollapse = RequestModernCollapse;
        requestModernClose = RequestModernClose;
        var pluginDirectory = Plugin.PluginInterface.AssemblyLocation?.DirectoryName;
        var crest = new SentinelPluginCrest(Plugin.TextureProvider, pluginDirectory is null ? string.Empty : Path.Combine(pluginDirectory, "assets", "icon.png"));
        drawModernPluginIcon = context => crest.Draw(context, DrawModernPluginIcon);
        drawModernLauncherControl = DrawModernLauncherControl;
        drawModernButtonSizeControl = DrawModernButtonSizeControl;
        drawModernPanelScaleControl = DrawModernPanelScaleControl;
        drawModernButtonsPerRowControl = DrawModernButtonsPerRowControl;
        drawModernResetPositionControl = DrawModernResetPositionControl;
        classicWindowFlags = Flags;
        Size = new Vector2(900, 720);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = ClassicMinimumWindowSize,
        };
    }

    public override void PreDraw()
    {
        classicStyle?.Dispose();
        classicStyle = null;
        modernStyle.Pop();
        obsidianStyle.Dispose();
        obsidianStyle = default;
        themeState.SelectTheme(SentinelThemeState<SettingsPage>.NormalizeTheme(Appearance.Resolve(plugin.Configuration.Theme)));
        modernThemeActive = themeState.IsModern;
        obsidianActive = themeState.Theme == SentinelThemeKind.Obsidian;
        if (expandOnNextDraw)
        {
            ImGui.SetNextWindowCollapsed(false, ImGuiCond.Always);
            ImGui.SetNextWindowFocus();
            expandOnNextDraw = false;
        }

        var scale = ImGuiHelpers.GlobalScale;
        var availableHeight = obsidianActive
            ? MathF.Max(320f, (ImGui.GetMainViewport().WorkSize.Y - 20f) / scale)
            : float.MaxValue;
        if (pendingModernSize is { } requestedSize)
        {
            Size = requestedSize;
            SizeCondition = ImGuiCond.Always;
            pendingModernSize = null;
        }
        else
        {
            Size = new Vector2(900f, MathF.Min(720f, availableHeight));
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        SentinelWindowOpacity.Prepare(plugin.Configuration.WindowOpacity, modernThemeActive);
        if (modernThemeActive)
        {
            Flags = SentinelModernWindowChrome.UseCustomHeader(classicWindowFlags);
            if (obsidianActive)
            {
                Flags |= ImGuiWindowFlags.NoBackground;
                obsidianStyle = ObsidianStyle.Push(plugin.Configuration.Design, plugin.Fonts);
            }
            modernStyle.PushAppShell(ControlScale);
            var headerHeight = SentinelModernAppLayoutOptions.Compact.HeaderHeight;
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(
                    ClassicMinimumWindowSize.X,
                    plugin.Configuration.ModernWindowCollapsed
                        ? headerHeight
                        : MathF.Min(availableHeight, ClassicMinimumWindowSize.Y)),
                MaximumSize = new Vector2(
                    float.MaxValue,
                    plugin.Configuration.ModernWindowCollapsed
                        ? headerHeight
                        : float.MaxValue),
            };
        }
        else
        {
            Flags = classicWindowFlags;
            classicStyle = SentinelStyleScope.PushWindow(scale);
            classicOpacity = SentinelWindowOpacity.PushForeground(plugin.Configuration.WindowOpacity);
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = ClassicMinimumWindowSize,
                MaximumSize = new Vector2(float.MaxValue),
            };
        }
    }

    public override void Draw()
    {
        var changed = false;
        if (modernThemeActive)
            changed |= DrawModern();
        else
            DrawClassic(ref changed);

        if (changed)
            plugin.SaveConfiguration();
    }

    public override void PostDraw()
    {
        classicOpacity.Dispose();
        classicOpacity = default;
        modernStyle.Pop();
        obsidianStyle.Dispose();
        obsidianStyle = default;
        classicStyle?.Dispose();
        classicStyle = null;
    }

    public void OpenAndExpand()
    {
        IsOpen = true;
        expandOnNextDraw = true;
        if (!plugin.Configuration.ModernWindowCollapsed)
            return;

        plugin.Configuration.ModernWindowCollapsed = false;
        pendingModernSize = new Vector2(
            plugin.Configuration.ModernExpandedWidth > 0f
                ? MathF.Max(ClassicMinimumWindowSize.X, plugin.Configuration.ModernExpandedWidth)
                : 900f,
            plugin.Configuration.ModernExpandedHeight > 0f
                ? MathF.Max(ClassicMinimumWindowSize.Y, plugin.Configuration.ModernExpandedHeight)
                : 720f);
        plugin.SaveConfiguration();
    }

    public void Dispose()
    {
        if (disposed)
            return;

        modernStyle.Dispose();
        obsidianStyle.Dispose();
        obsidianStyle = default;
        modernShellState.Dispose();
        classicStyle?.Dispose();
        classicStyle = null;
        disposed = true;
    }

    private void DrawClassic(ref bool changed)
    {
        Opacity.DrawClassic(ImGuiHelpers.GlobalScale);
        DrawThemeSelector();

        ImGui.Spacing();
        DrawLauncherControl();
        DrawPositionAndAppearance(ref changed, modern: false);
        DrawControls(ref changed, modern: false);
        DrawCategoryVisibility(ref changed, modern: false);
        DrawGearsetVisibility(ref changed, modern: false);
        DrawMaintenanceActions(modern: false);
    }

    private bool DrawModern()
    {
        modernChanged = false;
        modernFrameWindowSize = ImGui.GetWindowSize();
        var panelVisible = plugin.PanelVisible;
        if (obsidianActive)
        {
            var config = plugin.Configuration;
            var status = panelVisible ? "Launcher open" : "Launcher hidden";
            var signal = new ObsidianSignal(status, panelVisible ? Obsidian.Mint : Obsidian.Silver);
            modernShellState.Motion.BeginFrame(ImGui.GetIO().DeltaTime,
                config.Design.ReducedMotion || Plugin.PluginInterface.UiBuilder.ShouldUseReducedMotion);
            ObsidianWindow.Draw("Classy Sentinel", ImGuiHelpers.GlobalScale, config.Design, Opacity,
                config.ModernWindowCollapsed, requestModernCollapse, requestModernClose, status, ObsidianPages,
                (int)themeState.SelectedPage, selectObsidianPage, [signal], drawObsidianPage);
            return modernChanged;
        }

        var options = new SentinelModernAppShellOptions(
            "ClassySentinel.Modern2",
            "Classy Sentinel",
            GetModernPageId(themeState.SelectedPage))
        {
            DrawPluginIcon = drawModernPluginIcon,
            WindowOpacity = Opacity,
            CanvasOpacity = SentinelWindowOpacity.Normalize(plugin.Configuration.WindowOpacity),
            Layout = SentinelModernAppLayoutOptions.Compact,
            ContextLabel = GetModernPageLabel(themeState.SelectedPage),
            Status = new SentinelModernStatusPillOptions(
                panelVisible ? "LAUNCHER OPEN" : "READY",
                panelVisible ? SentinelModernPillTone.Accent : SentinelModernPillTone.Ready),
            Scale = ImGuiHelpers.GlobalScale,
            DeltaTime = ImGui.GetIO().DeltaTime,
            ReducedMotion = Plugin.PluginInterface.UiBuilder.ShouldUseReducedMotion,
            AmbientIntensity = 0.9f,
            SurfaceStyle = SentinelModernAppSurfaceStyle.Unified,
            EnableWindowDragging = true,
            RequestCollapse = requestModernCollapse,
            CollapseTooltip = plugin.Configuration.ModernWindowCollapsed ? "Expand" : "Minimize",
                IsCollapsed = plugin.Configuration.ModernWindowCollapsed,
            RequestClose = requestModernClose,
        };

        SentinelModernAppShell.Draw(
            options,
            modernShellState,
            ModernPrimaryNavigation,
            selectModernPage,
            drawModernPage,
            drawActionDock: plugin.Configuration.ModernWindowCollapsed ? null : drawModernActionDock);
        return modernChanged;
    }

    private void DrawObsidianPage(ObsidianCanvas canvas)
    {
        canvas.Text(GetModernPageLabel(themeState.SelectedPage), 5, 42, 35, canvas.Width - 10, bold: true);
        if (themeState.SelectedPage == SettingsPage.General)
        {
            DrawObsidianGeneral(canvas);
            return;
        }
        canvas.Cursor(0, 86);
        ImGui.PushTextWrapPos();
        try { DrawModernPage(); }
        finally { ImGui.PopTextWrapPos(); }
    }

    private void DrawObsidianGeneral(ObsidianCanvas page)
    {
        var config = plugin.Configuration;
        var visible = plugin.PanelVisible;
        var launcher = page.At(0, 85, page.Width, 157);
        launcher.Card("Quick launcher", ObsidianIcon.Rocket);
        launcher.Text(visible ? "Launcher open" : "Launcher hidden", 24, 93, 24, launcher.Width - 270, bold: true);
        launcher.Text("Button and swap delays  >", 24, 128, 20, launcher.Width - 270, Obsidian.Mint);
        if (launcher.Hit("controls", 18, 110, launcher.Width - 256, 36))
            themeState.SelectPage(SettingsPage.Controls);
        if (launcher.Button("launcher", visible ? "Close launcher" : "Open launcher",
                launcher.Width - 225, 86, 201, 49, visible ? ObsidianIcon.Close : ObsidianIcon.Grid, Obsidian.Mint))
            plugin.SetManualPanelOpen(!visible);

        const float height = 310;
        var wide = page.Width >= 900;
        var width = wide ? (page.Width - 18) / 2 : page.Width;
        var controls = page.At(0, 260, width, height);
        controls.Card("Controller", ObsidianIcon.Tune);
        Guide(controls, 0, "R3", "Open or cancel the launcher");
        Guide(controls, 1, "D-pad", "Navigate visible gear sets");
        Guide(controls, 2, plugin.Configuration.SwapConfirm?"Circle":"X / Cross", "Equip the selected gear set");
        Guide(controls, 3, plugin.Configuration.SwapConfirm?"X / Cross":"Circle", "Cancel");

        var panel = page.At(wide ? width + 18 : 0, wide ? 260 : 278 + height, width, height);
        panel.Card("Panel settings", ObsidianIcon.Brush, link: true);
        if (panel.Hit("panel", 12, 4, width - 24, 53))
            themeState.SelectPage(SettingsPage.Appearance);
        Setting(panel, 0, "Position", config.Locked ? "Locked" : "Unlocked");
        Setting(panel, 1, "Panel scale", $"{config.PanelScale:P0}");
        Setting(panel, 2, "Buttons per row", config.ButtonsPerRow.ToString());
        panel.Text("Visible gear sets", 24, 276, 22, panel.Width - 90);
        panel.Icon(ObsidianIcon.Right, panel.Width - 31, 276, 22, Obsidian.Mint);
        if (panel.Hit("gearsets", 12, 248, width - 24, 55))
            themeState.SelectPage(SettingsPage.Gearsets);
        panel.Finish();
    }

    private static void Guide(ObsidianCanvas card, int index, string key, string description)
    {
        var y = 93 + index * 61;
        if (index > 0)
            card.Line(22, y - 31, card.Width - 22, y - 31);
        card.Pill(key, 22, y - 18, 112, 36, Obsidian.Mint);
        card.Text(description, 156, y, 21, card.Width - 174);
    }

    private static void Setting(ObsidianCanvas card, int index, string label, string value)
    {
        var y = 93 + index * 61;
        card.Text(label, 24, y, 22, card.Width - 202);
        card.Text(value, card.Width - 174, y, 21, 150, Obsidian.Silver, align: 1);
        card.Line(22, y + 30, card.Width - 22, y + 30);
    }

    private void DrawThemeSelector()
    {
        var theme = (int)themeState.Theme;
        if (ObsidianStyle.SelectTheme(ref theme))
            SelectTheme((SentinelThemeKind)theme);
    }

    private void DrawModernPage()
    {
        if (plugin.Configuration.ModernWindowCollapsed)
            return;

        var scale = ControlScale;
        switch (themeState.SelectedPage)
        {
            case SettingsPage.General:
                SentinelModernSettingsRow.Draw(
                    "ClassySentinel.Launcher",
                    "Quick launcher",
                    "Open or close the compact gear-set launcher without changing its saved position.",
                    drawModernLauncherControl,
                    scale: scale);
                if (ImGui.Button("Floating button and swap delays"))
                    themeState.SelectPage(SettingsPage.Controls);
                DrawControllerHelp(modern: true);
                break;

            case SettingsPage.Controls:
                DrawControls(ref modernChanged, modern: true);
                break;

            case SettingsPage.Appearance:
                DrawPositionAndAppearance(ref modernChanged, modern: true);
                break;

            case SettingsPage.Gearsets:
                DrawCategoryVisibility(ref modernChanged, modern: true);
                DrawGearsetVisibility(ref modernChanged, modern: true);
                DrawMaintenanceActions(modern: true);
                break;
        }
    }

    private void DrawModernActionDock()
    {
        var scale = ImGuiHelpers.GlobalScale;
        SentinelModernActionDock.Status("Sentinel Modern 2 is active");
        ImGui.SameLine();
        if (SentinelModernActionDock.PrimaryButton(
                "ClassySentinel.SwitchToClassic",
                "Switch to Classic",
                new Vector2(180f * scale, 0f),
                scale))
        {
            Appearance.ChooseLocal((int)SentinelThemeKind.Classic);
            SelectTheme(SentinelThemeKind.Classic);
        }
    }

    private void DrawLauncherControl()
    {
        var panelVisible = plugin.PanelVisible;
        if (ImGui.Button(panelVisible ? "Close launcher" : "Open launcher"))
            plugin.SetManualPanelOpen(!panelVisible);
        ImGui.SameLine();
        ImGui.TextDisabled("Use the floating button or /csentinel.");
    }

    private void DrawModernLauncherControl()
    {
        var panelVisible = plugin.PanelVisible;
        if (ImGui.Button(
                panelVisible ? "Close launcher" : "Open launcher",
                new Vector2(-1f, 0f)))
            plugin.SetManualPanelOpen(!panelVisible);
    }

    private void DrawPositionAndAppearance(ref bool changed, bool modern)
    {
        if (modern)
        {
            DrawModernPositionAndAppearance(ref changed);
            return;
        }

        DrawSection("Panel", modern);

        var locked = plugin.Configuration.Locked;
        if (DrawBoolean("locked", "Lock panel position", ref locked, modern))
        {
            plugin.Configuration.Locked = locked;
            changed = true;
        }

        var clickThrough = plugin.Configuration.ClickThroughWhenLocked;
        if (DrawBoolean("click-through", "Click through panel while locked", ref clickThrough, modern))
        {
            plugin.Configuration.ClickThroughWhenLocked = clickThrough;
            changed = true;
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("While locked, only a panel opened with the floating button accepts clicks. R3 still works.");

        var headers = plugin.Configuration.ShowCategoryHeaders;
        if (DrawBoolean("headers", "Show category headers", ref headers, modern))
        {
            plugin.Configuration.ShowCategoryHeaders = headers;
            changed = true;
        }

        var buttonSize = plugin.Configuration.ButtonSize;
        if (ImGui.SliderFloat("Button size", ref buttonSize, LauncherOptions.MinTileSize, LauncherOptions.MaxTileSize, "%.0f px", ImGuiSliderFlags.AlwaysClamp))
        {
            plugin.Configuration.ButtonSize = LauncherOptions.TileSize(buttonSize);
            changed = true;
        }

        var panelScale = plugin.Configuration.PanelScale;
        if (ImGui.SliderFloat("Panel scale", ref panelScale, LauncherOptions.MinPanelScale, LauncherOptions.MaxPanelScale, "%.2fx", ImGuiSliderFlags.AlwaysClamp))
        {
            plugin.Configuration.PanelScale = LauncherOptions.PanelScale(panelScale);
            changed = true;
        }

        var buttonsPerRow = plugin.Configuration.ButtonsPerRow;
        if (ImGui.SliderInt("Maximum buttons per row", ref buttonsPerRow, 1, 16))
        {
            plugin.Configuration.ButtonsPerRow = Math.Clamp(buttonsPerRow, 1, 16);
            changed = true;
        }

        ImGui.Spacing();
        if (ImGui.Button("Reset panel position"))
        {
            plugin.ResetPanelPosition();
            changed = true;
        }
        ImGui.SameLine();
        ImGui.TextDisabled("Other settings are preserved.");
    }

    private void DrawModernPositionAndAppearance(ref bool changed)
    {
        var scale = ControlScale;
        SentinelModernUi.SectionHeader("Configuration window");
        DrawThemeSelector();
        if (obsidianActive)
        {
            var design = plugin.Configuration.Design;
            design.DrawTextSize(saveDesign);
            var icons = design.IconRail;
            if (DrawBoolean("rail", "Icons only in sidebar", ref icons, modern: true))
            {
                design.IconRail = icons;
                changed = true;
            }

            var motion = design.ReducedMotion;
            if (DrawBoolean("motion", "Reduced motion", ref motion, modern: true))
            {
                design.ReducedMotion = motion;
                changed = true;
            }
        }

        SentinelModernUi.SectionHeader("Panel");

        var locked = plugin.Configuration.Locked;
        if (DrawBoolean("locked", "Lock panel position", ref locked, modern: true))
        {
            plugin.Configuration.Locked = locked;
            changed = true;
        }

        var clickThrough = plugin.Configuration.ClickThroughWhenLocked;
        if (DrawBoolean(
                "click-through",
                "Click through panel while locked",
                ref clickThrough,
                modern: true))
        {
            plugin.Configuration.ClickThroughWhenLocked = clickThrough;
            changed = true;
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("While locked, only a panel opened with the floating button accepts clicks. R3 still works.");

        var headers = plugin.Configuration.ShowCategoryHeaders;
        if (DrawBoolean("headers", "Show category headers", ref headers, modern: true))
        {
            plugin.Configuration.ShowCategoryHeaders = headers;
            changed = true;
        }

        SentinelModernSettingsRow.Draw(
            "ClassySentinel.ButtonSize",
            "Button size",
            "Adjust each job tile without changing the launcher workflow.",
            drawModernButtonSizeControl,
            scale: scale);
        SentinelModernSettingsRow.Draw(
            "ClassySentinel.PanelScale",
            "Panel scale",
            "Scale the compact launcher independently of the game UI.",
            drawModernPanelScaleControl,
            scale: scale);
        SentinelModernSettingsRow.Draw(
            "ClassySentinel.ButtonsPerRow",
            "Maximum buttons per row",
            "Controls wrapping while keeping D-pad navigation aligned to visible rows.",
            drawModernButtonsPerRowControl,
            scale: scale);
        SentinelModernSettingsRow.Draw(
            "ClassySentinel.ResetPosition",
            "Saved position",
            "Return the launcher to its safe default anchor; all other settings stay intact.",
            drawModernResetPositionControl,
            scale: scale);
    }

    private void DrawModernButtonSizeControl()
    {
        var buttonSize = plugin.Configuration.ButtonSize;
        if (!ImGui.SliderFloat("##ButtonSize", ref buttonSize, LauncherOptions.MinTileSize, LauncherOptions.MaxTileSize, "%.0f px", ImGuiSliderFlags.AlwaysClamp))
            return;

        plugin.Configuration.ButtonSize = LauncherOptions.TileSize(buttonSize);
        modernChanged = true;
    }

    private void DrawModernPanelScaleControl()
    {
        var panelScale = plugin.Configuration.PanelScale;
        if (!ImGui.SliderFloat("##PanelScale", ref panelScale, LauncherOptions.MinPanelScale, LauncherOptions.MaxPanelScale, "%.2fx", ImGuiSliderFlags.AlwaysClamp))
            return;

        plugin.Configuration.PanelScale = LauncherOptions.PanelScale(panelScale);
        modernChanged = true;
    }

    private void DrawModernButtonsPerRowControl()
    {
        var buttonsPerRow = plugin.Configuration.ButtonsPerRow;
        if (!ImGui.SliderInt("##ButtonsPerRow", ref buttonsPerRow, 1, 16))
            return;

        plugin.Configuration.ButtonsPerRow = Math.Clamp(buttonsPerRow, 1, 16);
        modernChanged = true;
    }

    private void DrawModernResetPositionControl()
    {
        if (ImGui.Button("Reset position", new Vector2(-1f, 0f)))
            plugin.ResetPanelPosition();
    }

    private void DrawControllerHelp(bool modern)
    {
        DrawSection("Controller", modern);
        ImGui.TextDisabled("R3 - Open / cancel Classy Sentinel");
        ImGui.TextDisabled("D-pad - Navigate visible gear sets");
        ImGui.TextDisabled((plugin.Configuration.SwapConfirm?"Circle":"X / Cross")+" - Equip the exact selected gear set");
        ImGui.TextDisabled((plugin.Configuration.SwapConfirm?"X / Cross":"Circle")+" - Cancel");
    }

    private void DrawCategoryVisibility(ref bool changed, bool modern)
    {
        DrawSection("Visible categories", modern);
        foreach (var category in Enum.GetValues<JobCategory>())
        {
            var categoryVisible = plugin.Configuration.IsCategoryVisible(category);
            if (!DrawBoolean($"category-{category}", category.DisplayName(), ref categoryVisible, modern))
                continue;

            plugin.Configuration.CategoryVisibility[category.ToString()] = categoryVisible;
            changed = true;
        }
    }

    private void DrawGearsetVisibility(ref bool changed, bool modern)
    {
        DrawLoadouts(ref changed,modern);
        DrawSection("Visible gear sets", modern);
        ImGui.TextDisabled("Each job's default is shown automatically. Additional sets are opt-in.");

        foreach (var category in Enum.GetValues<JobCategory>())
        {
            var jobs = plugin.Gearsets.JobsIn(category).ToArray();
            if (jobs.Length == 0)
                continue;

            if (modern)
            {
                if (!SentinelModernControls.CollapsingSection(category.DisplayName()))
                    continue;
            }
            else
            {
                ImGui.Spacing();
                ImGui.TextDisabled(category.DisplayName());
            }

            foreach (var job in jobs)
            {
                var defaultGearset = plugin.Gearsets.GetDefault(job.Key);
                foreach (var gearset in job.OrderBy(entry => entry.GearsetId))
                {
                    var isDefault = defaultGearset is not null && defaultGearset.GearsetId == gearset.GearsetId;
                    var gearsetVisible = isDefault
                        ? plugin.Configuration.IsDefaultGearsetVisible(gearset)
                        : plugin.Configuration.IsAdditionalGearsetVisible(gearset);
                    var marker = isDefault ? "Default" : "Extra";
                    var label = $"{gearset.JobAbbreviation} - {(plugin.PrivateDisplay?gearset.JobName:gearset.GearsetName)} [#{gearset.GearsetId + 1}] ({marker})";
                    var id = $"gearset-visibility-{gearset.ClassJobId}-{gearset.GearsetId}";
                    if (DrawBoolean(id, label, ref gearsetVisible, modern))
                    {
                        if (isDefault)
                            plugin.SetDefaultGearsetVisibility(gearset, gearsetVisible);
                        else
                            plugin.SetAdditionalGearsetVisibility(gearset, gearsetVisible);
                    }

                    if (!isDefault)
                    {
                        if (!modern)
                            ImGui.SameLine();
                        if (ImGui.SmallButton($"Make default##default-{gearset.ClassJobId}-{gearset.GearsetId}"))
                            plugin.SetDefaultGearset(gearset);
                    }
                }
            }
        }

        ImGui.Spacing();
        if (ImGui.Button("Show all default gear sets"))
        {
            plugin.Configuration.HiddenDefaultGearsets.Clear();
            changed = true;
        }

        ImGui.SameLine();
        if (ImGui.Button("Hide all extras"))
        {
            plugin.Configuration.AdditionalGearsets.Clear();
            changed = true;
        }

        DrawUnavailableGearsets(ref changed, modern);
    }

    private void DrawMaintenanceActions(bool modern)
    {
        DrawSection("Maintenance", modern);
        if (ImGui.Button("Refresh gear sets"))
            plugin.Gearsets.ForceRefresh();

        ImGui.Spacing();
        ImGui.TextDisabled("Every launcher tile equips the exact gear set named in its tooltip.");
        ImGui.TextDisabled("Duplicate job icons receive a gear-set number badge.");
    }

    private void DrawUnavailableGearsets(ref bool changed, bool modern)
    {
        var unavailableDefaults = plugin.Configuration.DefaultGearsetEntries
            .Where(saved => GearsetReference.IsValidSavedReference(saved.Value)
                            && plugin.Gearsets.FindExact(saved.Value) is null)
            .ToArray();
        var unavailableExtras = plugin.Configuration.AdditionalGearsets
            .Where(saved => GearsetReference.IsValidSavedReference(saved)
                            && plugin.Gearsets.FindExact(saved) is null)
            .ToArray();

        if (unavailableDefaults.Length == 0 && unavailableExtras.Length == 0)
            return;

        DrawSection("Unavailable saved gear sets", modern);
        ImGui.TextDisabled("These entries will never redirect to another gear-set slot.");

        foreach (var (classJobId, saved) in unavailableDefaults)
        {
            ImGui.TextDisabled($"Default: {(plugin.PrivateDisplay?"Saved gear set":saved.GearsetName)} [#{saved.GearsetId + 1}] (ClassJob {classJobId})");
            ImGui.SameLine();
            if (ImGui.SmallButton($"Remove##missing-default-{classJobId}-{saved.GearsetId}"))
            {
                plugin.Configuration.DefaultGearsetEntries.Remove(classJobId);
                plugin.Configuration.HiddenDefaultGearsets.RemoveAll(
                    entry => !GearsetReference.IsValidSavedReference(entry) || saved.Equals(entry));
                changed = true;
            }
        }

        foreach (var saved in unavailableExtras.ToArray())
        {
            ImGui.TextDisabled($"Extra: {(plugin.PrivateDisplay?"Saved gear set":saved.GearsetName)} [#{saved.GearsetId + 1}] (ClassJob {saved.ClassJobId})");
            ImGui.SameLine();
            if (ImGui.SmallButton($"Remove##missing-extra-{saved.ImGuiId}"))
            {
                plugin.Configuration.AdditionalGearsets.RemoveAll(
                    entry => !GearsetReference.IsValidSavedReference(entry) || saved.Equals(entry));
                changed = true;
            }
        }
    }

    private bool DrawBoolean(string id, string label, ref bool value, bool modern)
        => modern
            ? SentinelModernSwitch.Draw(
                id,
                label,
                ref value,
                modernShellState.Motion,
                ControlScale)
            : ImGui.Checkbox($"{label}##{id}", ref value);

    private static void DrawSection(string title, bool modern)
    {
        ImGui.Spacing();
        if (modern)
        {
            SentinelModernUi.SectionHeader(title);
            return;
        }

        ImGui.Separator();
        ImGui.Text(title);
    }

    private void SelectTheme(SentinelThemeKind theme)
    {
        if (!themeState.SelectTheme(theme) && plugin.Configuration.Theme == (int)theme)
            return;

        plugin.Configuration.Theme = (int)theme;
        plugin.SaveConfiguration();
    }

    private void SelectModernPage(string id)
    {
        var page = id switch
        {
            "general" => SettingsPage.General,
            "controls" => SettingsPage.Controls,
            "gearsets" => SettingsPage.Gearsets,
            "appearance" => SettingsPage.Appearance,
            _ => themeState.SelectedPage,
        };
        themeState.SelectPage(page);
    }

    private void RequestModernCollapse()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var logicalFrameSize = modernFrameWindowSize / scale;
        var currentWidth = MathF.Max(ClassicMinimumWindowSize.X, logicalFrameSize.X);
        if (plugin.Configuration.ModernWindowCollapsed)
        {
            pendingModernSize = new Vector2(
                currentWidth,
                plugin.Configuration.ModernExpandedHeight > 0f
                    ? MathF.Max(ClassicMinimumWindowSize.Y, plugin.Configuration.ModernExpandedHeight)
                    : 720f);
        }
        else
        {
            plugin.Configuration.ModernExpandedWidth = currentWidth;
            plugin.Configuration.ModernExpandedHeight =
                MathF.Max(ClassicMinimumWindowSize.Y, logicalFrameSize.Y);
            pendingModernSize = new Vector2(
                currentWidth,
                SentinelModernAppLayoutOptions.Compact.HeaderHeight);
        }

        plugin.Configuration.ModernWindowCollapsed =
            !plugin.Configuration.ModernWindowCollapsed;
        plugin.SaveConfiguration();
    }

    private void RequestModernClose() => IsOpen = false;

    private static string GetModernPageId(SettingsPage page)
        => page switch
        {
            SettingsPage.General => "general",
            SettingsPage.Controls => "controls",
            SettingsPage.Gearsets => "gearsets",
            SettingsPage.Appearance => "appearance",
            _ => "general",
        };

    private static string GetModernPageLabel(SettingsPage page)
        => page switch
        {
            SettingsPage.General => "General",
            SettingsPage.Controls => "Controls",
            SettingsPage.Gearsets => "Gear sets",
            SettingsPage.Appearance => "Appearance",
            _ => "Settings",
        };

    private static void DrawModernPluginIcon(SentinelModernIconDrawContext context)
        => DrawFontAwesomeIcon(
            FontAwesomeIcon.ShieldAlt,
            context.DrawList,
            context.Minimum,
            context.Maximum,
            SentinelThemePalette.Text);

    private static void DrawModernNavigationIcon(
        FontAwesomeIcon icon,
        SentinelModernNavIconDrawContext context)
        => DrawFontAwesomeIcon(
            icon,
            context.DrawList,
            context.Minimum,
            context.Maximum,
            context.Colour);

    private static void DrawFontAwesomeIcon(
        FontAwesomeIcon icon,
        ImDrawListPtr drawList,
        Vector2 minimum,
        Vector2 maximum,
        Vector4 colour)
    {
        var glyph = icon.ToIconString();
        ImGui.PushFont(UiBuilder.IconFont);
        try
        {
            var size = ImGui.CalcTextSize(glyph);
            drawList.AddText(
                minimum + (((maximum - minimum) - size) * 0.5f),
                ImGui.GetColorU32(colour),
                glyph);
        }
        finally
        {
            ImGui.PopFont();
        }
    }

    private enum SettingsPage
    {
        General,
        Appearance,
        Gearsets,
        Controls,
    }
}
