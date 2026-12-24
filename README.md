# DEVOUR-ModSettingsMenu

[简体中文](README.zh-CN.md) · [Changelog](CHANGELOG.md) · [Attribution](NOTICE.md)

**1.1.0 · Windows x64 · BepInEx 6 IL2CPP**

New in 1.1.0 — a color picker and live read-only rows.

Open **Options → Mod Settings** in the main menu or during a match. Participating mods share the game's controls, fonts, back button and controller navigation. The menu is local to each player.

## Install

Download the Windows x64 ZIP from [GitHub Releases](https://github.com/CQMHV/DEVOUR-ModSettingsMenu/releases/latest) or [Nexus Mods](https://www.nexusmods.com/devour/mods/31). Both sites offer the same manual installation package. No compilation is required.

Install [BepInEx 6 Unity IL2CPP for Windows x64](https://builds.bepinex.dev/projects/bepinex_be) separately. On first setup, start DEVOUR once and exit. Close the game before installing plugins.

Install the following prerequisite if needed.

1. Localization API ([GitHub Releases](https://github.com/CQMHV/DEVOUR-LocalizationAPI/releases/latest) or [Nexus Mods](https://www.nexusmods.com/devour/mods/30))

Merge the `BepInEx` folder from each ZIP into the folder containing `DEVOUR.exe`. Install this plugin last. Keep the folder structure intact and only one copy of each plugin.

1. Keep `Devour.ModSettingsMenu.Localization.json` beside `Devour.ModSettingsMenu.dll`.
2. Install a mod that registers settings, such as [Enhancements](https://github.com/CQMHV/DEVOUR-Enhancements/releases/latest) or [VRMAvatarMod](https://github.com/CQMHV/DEVOUR-VRMAvatarMod). **The entry appears only when a mod registers a page.**
3. Open **Options** from the main menu or press Esc and choose **Options** in a match. Look below the video settings for **Mod Settings**. Select a mod and a category.

Move up or down to select a row. Use left and right to adjust a slider, or confirm to toggle or cycle a choice. A picker with arrows keeps a draft until you select **Apply**. Back discards that draft.

**Reset** restores one setting. To reset all editable settings for one mod, return to its category list and select **Reset all mod settings** at the bottom. The dialog names the mod and focuses **Cancel**. Back cancels the reset. Other mods keep their settings.

The menu follows all 24 game languages and uses English for missing text. Each mod saves its own values. Remove dependent mods before removing the menu.

### Edit a color

Open a color row. Pick a swatch, move the red, green and blue sliders, or paste a six-digit value such as `#FF3030`. The preview keeps the last valid color while you type. **Reset** in the editor previews the default. **Apply** saves it. **Cancel**, **Back** and closing Options discard the draft. Changing language keeps the draft.

## Register a page

Reference both dependency DLLs. Register on Unity's main thread and dispose the registration on unload. The example stores its values in the calling plugin's BepInEx configuration.

```csharp
using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Devour.LocalizationAPI;
using Devour.ModSettingsMenu;

[BepInPlugin("example.localsettings", "Local Settings", "1.0.0")]
[BepInDependency(LocalizationApi.PluginId, BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency(SettingsMenu.PluginId, BepInDependency.DependencyFlags.HardDependency)]
public sealed class Example : BasePlugin
{
    private IDisposable registration, descriptions;

    public override void Load()
    {
        var text = ModLocalizer.LoadFor(GetType().Assembly, "Example.Localization.json");
        var size = Config.Bind("Display", "Size", 1f, string.Empty);
        var hints = Config.Bind("Display", "Hints", true, string.Empty);
        var quality = Config.Bind("Display", "Quality", 1, string.Empty);
        descriptions = ConfigDescriptions.Bind((size, text["size"]), (hints, text["hints"]),
            (quality, text["quality"]));
        registration = SettingsMenu.Register("example.localsettings", text["mod"], mod =>
        {
            var page = mod.AddPage(text["page"]);
            page.AddSlider(text["size"], .5f, 2f, .1f, 1f,
                () => size.Value, v => size.Value = v, text["unit"]);
            page.AddToggle(text["hints"], true,
                () => hints.Value, v => hints.Value = v);
            page.AddChoice(text["quality"], new[] { text["low"], text["medium"], text["high"] }, 1,
                () => quality.Value, i => quality.Value = i);
        });
    }

    public override bool Unload()
    {
        registration?.Dispose();
        descriptions?.Dispose();
        return true;
    }
}
```

Save this file as `Example.Localization.json` next to the example DLL.

```json
{
    "english": {
        "mod": "Display", "page": "Interface", "size": "Size", "unit": "x", "hints": "Show hints",
        "quality": "Quality", "low": "Low", "medium": "Medium", "high": "High"
    },
    "chinese": {
        "mod": "显示", "page": "界面", "size": "大小", "unit": "倍", "hints": "显示提示",
        "quality": "质量", "low": "低", "medium": "中", "high": "高"
    }
}
```

## Choose a control

| API | Behavior |
| --- | --- |
| `AddPage`, `AddSubpage` | Register pages in display order. Hiding a subpage returns the player to its parent. |
| `AddToggle`, `AddSlider` | Bind read and write callbacks. The slider maximum and default must align with steps measured from the minimum. |
| `AddChoice` | Cycle through at least two labels. Supply a valid zero-based index. A language change redraws the current choice without writing it again. |
| `AddDynamicChoice` | Show a native dropdown with a live count and labels. Keep both the selected and default indices valid when refreshing the list. |
| `ConfigureLast` | Control visibility and editing for the previous setting. A locked row also locks its reset button. Resetting the mod skips locked settings. |
| `AddPicker` | Give each row an `ISettingsPicker`. `Step` changes the draft, `Apply` saves it, `Reset` acts immediately and `Cancel` discards the draft. |
| `AddResetAction` | Confirm a reset of a named target. The dialog shows the current target and defaults to Cancel. Bulk reset skips this action. |
| `AddAction` | Run a command and show its status. Reset never triggers commands. Keep status callbacks cheap and free of side effects. |
| `AddColor` | Bind an opaque sRGB color. `ColorSample` selects the preview. |
| `AddReadout` | Show a live, non-interactive line of text with an optional visibility condition. It does not take controller focus. |

Use unique, case-insensitive plugin IDs and at least one nonempty page. Pass `LocalizedText` for titles, labels and units. The menu resolves each label when drawing it.

### Color and status rows

```csharp
Rgb current = new(255, 48, 48);
page.AddColor(text["color"], current, () => current, value => current = value,
    ColorSample.Outline | ColorSample.Marker);
page.AddReadout(text["value"], () => current.ToString());
```

Provide the two labels in the calling mod's catalog. Use a persistent value in the write callback to save across sessions. The default preview is `ColorSample.Swatch`. Each RGB channel ranges from 0 to 255. `Rgb.TryParse` accepts six hex digits with an optional leading `#`. `ToString()` produces uppercase `#RRGGBB`. The mod-wide reset also restores registered colors.

### Custom pages

Register `mod.AddCustomPage(title, () => new MyPage(), reset)`. Each visit creates a new `ICustomPage`. In `Open(CustomPageContext context)`, attach controls to `context.Root`. Use `context.AddButton(parent, label, click)` for native buttons with managed focus and `context.TitleStyle` for headings.

The menu calls `Tick()` while the page is active. Use the native back button or `context.Back()`. Leaving the page, closing options, unregistering, rebuilding after a language change or failing to initialize calls `Dispose()`. Release cameras, textures and other owned resources there. The menu destroys the root. The optional reset callback works even while the page is closed.

## Build and test

Clone [LocalizationAPI](https://github.com/CQMHV/DEVOUR-LocalizationAPI) alongside this repository. Use the .NET 9 SDK and .NET 6 targeting pack. In PowerShell, set `$root` to the game directory containing `DEVOUR.exe` and run these commands from the repository root.

```powershell
dotnet build src/Devour.ModSettingsMenu.csproj -c Release "-p:BepRoot=$root/BepInEx"
dotnet run --project tests/Tests.csproj -c Release
```

Each project writes to its own `src/bin/Release/net6.0/` directory. Simulated scenes exercise registration, navigation, reset, language changes and custom page disposal. Check native input, rendering and IL2CPP lifecycle in DEVOUR.

For a manual check, paste valid and malformed colors, change language during editing, use Back and Apply, and close Options while the field has focus. Check keyboard and gamepad input after each exit. Reopen another mod's custom page and verify that it still owns its buttons and preview.

## License

Unofficial DEVOUR mod. See [LICENSE](LICENSE) for AGPL-3.0-only terms and [NOTICE](NOTICE.md) for attribution.
