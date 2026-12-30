# Classy Sentinel

## Install or update

In **Dalamud Settings → Experimental → Custom Plugin Repositories**, add `https://raw.githubusercontent.com/MarshalTitan/Sentinel/main/repo.json` once and save. Open `/xlplugins`, search for **Classy Sentinel** and choose **Install** or **Update**. The package includes its SentinelCore libraries.

To rebuild an installed version, open the [release tags](https://github.com/MarshalTitan/ClassySentinel/tags) and check out `v` followed by the four-part version shown in Dalamud. Use the dependency files and [validation workflow](.github/workflows/build.yml) from that tag.

## Class Swap appearance

Open **/csentinel config → Appearance → Class Swap**. In Classic, scroll to **Class Swap**. The same controls are available in Hub’s **Appearance** page when Classy is loaded.

- **Class Swap Background Opacity** controls only the job panel surface. Drag from **0%** to **100%**, or Ctrl-click and enter an exact percentage. **Reset** returns to the current theme’s original opacity. This is the initial setting, including after an upgrade.
- The sample uses two contrasting backgrounds. For a live job preview, open the job panel with `/csentinel show` or use its cog to open settings. At 0%, the panel background, border and shadow disappear. Job tiles, badges, selection, controller labels and input stay active. This does not enable click-through.
- **Icon size** is the existing job button size control. Under **Class Swap style and spacing**, adjust icon spacing and corner rounding. The far-left setting follows the theme. You can also toggle the border, background shadow, hover-only background and colour override.
- Settings apply immediately and save after a brief pause or when the plugin unloads. The settings window and floating launcher retain their own appearance.

### Integration and verification

Hub embeds the controls in a visible ImGui window by calling `Sentinel.ClassySentinel.SwapAppearance.v1` with the string `draw`. Classy returns `ok` after drawing. This call does not copy configuration or accept remote values. Compatible Hub preference backups project just the validated appearance fields alongside the existing panel options. Legacy preference payloads leave the added fields untouched. The original Profiles and HUD layout associations remain independent.

The regression suite covers legacy defaults, every whole percentage, restart simulation, preview and validated restore. Windows ImGui tests inspect the drawn surface and foreground, theme changes, three display sizes, scaling and transparent hit testing. In FFXIV, check the launcher, controller, hover-only behaviour, precise entry and reset while editing from each host, then reload to verify persistence.

## Floating job button and swap delays

1. Click the cogwheel in the top-right corner of the job panel or type `/csentinel config`. Select **Controls**. In Classic, scroll to **Mouse and keyboard**.
2. Enable **Show floating job button**. The button first appears on the left, halfway down the game window. Drag it into place and enable **Lock button position**. Adjust **Floating button size** from 18 to 72 px. **Reset button position** returns the button to its starting point.
3. Click the button to open the panel. Click a tile to equip that exact gear set, or click the button again to close. With no visible sets, the button opens gear-set settings. The button shows the current job icon, with a small grid while the icon is unavailable.
4. Under **Close panel after a swap**, choose **Immediately** or any delay from **0.5 to 5.0 seconds** in 0.5-second steps. Set each input method separately. The defaults are 0.5 seconds for mouse and keyboard and immediate for controller. A blocked change leaves the selector available to retry. A new selection or reopening cancels the previous timer.
5. Adjust **Appearance → Class Swap** and **Panel** independently. Job tiles range from 20 to 64 px and the panel scales from 0.40× to 1.60×. Below 0.60× the launcher also removes extra spacing around headers and separators. Turn off **Show category headers** for an even smaller grid.

The button is optional and starts off. Its lock only affects dragging. A panel opened from the button accepts clicks even if a locked panel normally uses click-through. The panel and button keep separate positions locally. Hub backups include button visibility, lock, size and both delays.

## Gear set manager

Open **Gear sets** for favourites, recent jobs, role filters, personal categories and notes. Right-click a launcher tile to toggle a favourite. Each saved association matches the character, slot, job and gear-set name. A renamed set must be associated again. Missing-item warnings come from the game's gear-set flags. Minimum condition is sampled from currently equipped items only. An absent warning cannot guarantee that an equip will succeed.

R3 keeps its original activation and D-pad navigation. Optionally choose the first visible favourite, previous job or a role as the starting point. Enable directional wrapping or swap Cross and Circle to match your confirm preference.

Read Profiles to link a profile, then open that profile for review. Capture and restore the selected set's HUD layout separately while HUD is locked. Neither happens automatically on equip. Hub can back up display and selector preferences. Notes, saved labels, associations and character data stay local. Verify controller input, changes between characters and native missing gear warnings in game.


<p align="center">
  <img src="assets/icon.png" alt="Classy Sentinel crest" width="256" height="256">
</p>

Classy Sentinel is a standalone Dalamud plugin that turns the player's existing
FFXIV gear sets into a polished, temporary job-switching launcher.

## Window themes

New installations use Modern 3 Obsidian. Existing users keep their saved window theme. Open settings and select **Appearance** to switch themes, adjust text size or collapse the sidebar to icons. In Classic, the theme selector is at the top of settings.

The General page provides launcher access and a shortcut to Controls. The compact launcher follows the selected theme. Panel scale remains independent of the settings window.

## MVP features

- Discovers gear sets directly from the live client.
- Groups jobs from current `ClassJob` game data, including first-class Limited
  Jobs support for Blue Mage, Beastmaster, and future limited jobs.
- Loads native job icons from FFXIV assets at runtime. No Square Enix job art is
  included in this repository or package.
- R3 opens a temporary selector. Cross equips the highlighted set by default.
  The optional floating button remains available when the selector closes.
- Every tile represents one exact FFXIV gear set, so multiple sets for the same
  job can appear and be navigated independently.
- One default set per job is discovered automatically. Additional sets are
  explicitly enabled in settings so large saved-set lists do not create clutter.
- Left-click equips the tile's exact gear set. Right-click can equip it, promote
  it to the job default, or remove it from the launcher.
- The unified panel preserves visual role sections while moving, locking,
  scaling, and wrapping as a single unit.
- Categories and exact gear-set entries can be hidden; remaining buttons reflow
  dynamically with no reserved gaps.
- Duplicate job icons receive a small gear-set number badge, while the tooltip
  shows the full FFXIV gear-set name, number, and item level.
- R3 selection supports D-pad navigation, a separate cyan selection indicator,
  one exact equip request per press, and immediate release of input on acceptance.
- While R3 selection is active, Classy Sentinel captures only D-pad directions,
  Cross, R3, and Circle at FFXIV's gamepad poll boundary. Those presses do not
  reach targeting, hotbars, menus, or the virtual mouse; all unrelated buttons
  remain untouched. Normal input resumes while the confirmed swap is displayed.
- Controller selection draws the highlighted FFXIV gear-set name directly beside
  its tile without moving the mouse cursor or simulating mouse hover.
- Subtle data-driven role hues distinguish tanks (blue), healers (green), melee
  (red), physical ranged (orange), and magical ranged (purple). Limited Jobs keep
  a neutral category header while each tile uses its actual combat-role hue.
- Equipped tiles retain their gold treatment and controller focus uses a thicker
  cyan outline and glow, keeping all three visual states distinct.
- Controller input is not intercepted merely because the panel is visible.
- Includes an official 512x512 transparent Classy Sentinel crest; FFXIV job
  icons continue to load from game assets at runtime.
- New or temporarily unknown jobs remain visible under **Other / New Jobs**.
- Saved launcher entries use gear-set slot, ClassJob ID, and gear-set name
  together. Renamed, deleted, moved, or reused slots never silently redirect to
  a different set and remain removable in settings.

## Commands

- `/classysentinel` or `/csentinel` — temporarily open or close the launcher
- `/classysentinel config` — open settings
- `/classysentinel show` / `hide`
- `/classysentinel lock` / `unlock`
- `/classysentinel refresh`

## Controller controls

Press R3 during normal gameplay to show the launcher and begin selection. It
does not use Dalamud's global ImGui gamepad-navigation mode or move the virtual
mouse cursor. The controls below are captured only while the selector is active.

- R3: open or cancel selection
- D-pad: move through the visible grid
- X / Cross: equip the exact selected gear set and start the chosen delay on confirmation
- Circle: cancel selection

## Building

Requirements:

- .NET 10 SDK
- XIVLauncher/Dalamud API 15 development files

Use PowerShell 7.4 or later. The package verification script expects a temporary directory, normally supplied by Actions.

```powershell
if (-not $env:RUNNER_TEMP) { $env:RUNNER_TEMP = [System.IO.Directory]::CreateTempSubdirectory().FullName }
dotnet run --project tests/ClassySentinel.PositionTests/ClassySentinel.PositionTests.csproj -c Release
./.github/scripts/Verify-SentinelCore.ps1
dotnet restore ClassySentinel.csproj --locked-mode
dotnet build ClassySentinel.csproj -c Release --no-restore
dotnet run --project tests/ClassySentinel.UiTests/ClassySentinel.UiTests.csproj -c Release
```

The packaged plugin is written to `bin/Release/ClassySentinel/latest.zip`.

## In-game checks for the launcher

- Place and lock the new button near an edge, reload the plugin and change screen resolution. Check that the button and the panel retain separate positions.
- Check selection by mouse, right-click menu and R3 with two sets for the same job. Test a blocked swap, a second swap during the delay and reopening before the previous deadline.
- Hold confirm during an accepted change. Check that it equips once, that newly pressed D-pad inputs return to gameplay and that the panel hides on the configured delay. Check the swapped confirm mapping as well.
- Check the minimum tile size and scale with category headers on and off, then switch themes. Verify that the active job and duplicate set numbers are distinguishable.

## Project boundaries

This repository owns the plugin. The shared Sentinel catalog remains separate;
its `repo.json` should only receive the `ClassySentinel` object for releases.

## AI development disclosure

The initial MVP implementation was created with substantial AI assistance and
must be reviewed and tested in-game by a human maintainer before distribution.

## 0.8.10.1 · Appearance

Class Swap settings now follow the host theme inside Hub. The launcher preview still shows its own configured background.
