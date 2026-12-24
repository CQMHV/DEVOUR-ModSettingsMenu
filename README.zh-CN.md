# DEVOUR-ModSettingsMenu

[English](README.md) · [更新日志](CHANGELOG.md) · [许可与来源](NOTICE.md)

Windows x64 桌面版 DEVOUR 的 BepInEx 6 IL2CPP 设置菜单插件。依赖 [DEVOUR Localization API](https://github.com/CQMHV/DEVOUR-LocalizationAPI)，供多个本机模组共用，不依赖房主或其他玩家。

**1.1.0** 新增颜色选择器和实时只读信息行。

## 玩家安装

从 [GitHub Releases](https://github.com/CQMHV/DEVOUR-ModSettingsMenu/releases/latest) 或 [Nexus Mods](https://www.nexusmods.com/devour/mods/31) 下载 Windows x64 压缩包。两个平台提供相同的手动安装包，无需自行编译。

首次使用模组时，先安装 [Windows x64 版 BepInEx 6 IL2CPP](https://builds.bepinex.dev/projects/bepinex_be)，启动游戏一次后退出。已安装加载器的玩家请先退出游戏。

如未安装以下前置模组，请先安装。

1. Localization API（[GitHub Releases](https://github.com/CQMHV/DEVOUR-LocalizationAPI/releases/latest) 或 [Nexus Mods](https://www.nexusmods.com/devour/mods/30)）

将每个压缩包里的 `BepInEx` 文件夹依次合并到 `DEVOUR.exe` 所在目录，最后安装本模组。保留压缩包内的目录结构，每个插件只保留一份。

1. 安装提供设置页面的模组，例如 [Enhancements](https://github.com/CQMHV/DEVOUR-Enhancements/releases/latest)。请将每个模组的翻译文件与其 DLL 放在一起。
2. 在主菜单打开「选项」，或在对局中按 Esc 打开「选项」。在原版视频设置下方选择「模组设置」（Mod Settings）。
3. 选择模组和分类。拖动滑条调整数值，点击开关切换状态。点击多选项设置会切换到下一项，最后一项之后回到第一项。
4. 点击选项旁的「还原」只恢复这一项。如需重置整个模组，返回该模组的分类列表，点击末尾的「还原此模组全部设置」。弹窗显示模组名，默认选中「取消」，按返回键也可取消。确认后会重置该模组所有分类中可编辑的设置，不会改动其他模组。
5. 有左右箭头的项目可先浏览，点击同行的「应用」才会保存，返回时放弃未应用的选择。点击「刷新」等操作按钮可执行命令，右侧会显示状态。
6. 使用原版返回按钮或取消操作逐级返回。手柄上下选择项目，左右调整滑条，按确认键切换开关或多选项设置。菜单跟随游戏的 24 种语言和专用字体，缺失翻译时使用相应的英文文案。

只有注册了设置的模组才会出现在目录中。没有模组注册时，选项页保持原样。插件仅负责显示和交互，数值的保存位置由各模组决定。卸载前请先移除依赖此菜单的模组。

### 修改颜色

打开颜色行，点击色板、拖动 RGB 滑条，或粘贴六位颜色值，例如 `#FF3030`。输入未完成或无效时保留上一次有效预览。「还原」在编辑器中只预览默认色。点「应用」保存，点「取消」、按原版返回或关闭选项会放弃草稿。切换语言保留草稿。

## 开发接入

引用 `Devour.ModSettingsMenu.dll` 和 `Devour.LocalizationAPI.dll`，并声明两个 BepInEx 硬依赖。示例在插件加载时注册页面，卸载时注销。配置由示例插件持有。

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

将 `Example.Localization.json` 和示例 DLL 放在同一目录。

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

- 请在 Unity 主线程注册和注销。插件 ID 唯一，不区分大小写。注册时至少创建一个非空页面。页面和设置按注册顺序显示。
- 标题、标签和单位使用 `LocalizedText`，在绘制时按当前语言解析。开关支持自定义 `on`、`off` 标签。滑条的上限和默认值必须在从最小值起算的步长网格上。
- `AddSubpage(label, configure, visible)` 添加分类子页。可选的 visible 控制入口显示，入口隐藏时会退回上级。还原全部设置也会重置子页内可编辑的选项。
- `AddChoice(label, choices, defaultIndex, read, write)` 提供循环单选。传入至少两个非空的 `LocalizedText` 标签。菜单复制选项列表，按顺序从 0 编号。默认索引和读取结果都必须在列表范围内。每次确认只调用一次写入回调，切换语言只重新显示当前选项。示例的默认索引 1 对应「中」。
- `AddDynamicChoice(label, count, display, defaultIndex, read, write)` 使用原版下拉列表，支持动态更新选项和名称。刷新时请确保当前索引和默认索引仍有效。
- `ConfigureLast(visible, editable, locked)` 为刚添加的滑条、开关或多选项设置显示和编辑条件。条件为空时默认允许。锁定时提供本地化的锁定文字，控件和还原按钮一起禁用。全部还原跳过锁定项，但会重置隐藏的可编辑项。
- `mod.AddCustomPage(title, () => new MyPage(), reset)` 注册与普通设置页同级的自定义页面。工厂每次进入创建一个 `ICustomPage`。在 `Open(CustomPageContext context)` 中向 `context.Root` 添加界面，`context.AddButton(parent, label, click)` 复制原版按钮并接入焦点管理，`context.TitleStyle` 提供标题样式。原版返回键保持生效，也可调用 `context.Back()` 返回。页面激活后每帧调用 `Tick()`。返回、关闭选项、注销、切换语言重建或初始化失败时调用 `Dispose()`，菜单销毁根节点，页面负责释放自建相机、纹理等资源。可选的 `reset` 回调在还原全部设置时执行，无需打开页面。
- `AddPicker(label, apply, picker)` 为动态列表提供前后浏览、确认和还原。每行使用一个独立的 `ISettingsPicker`。通过 `Display` 返回纯文本，`CanBrowse` 和 `CanApply` 分别决定箭头和确认按钮是否可用。`Step(-1)`、`Step(1)` 只修改待选项，`Apply()` 确认更改，`Reset()` 立即还原。页面返回、菜单关闭和注销时调用 `Cancel()` 放弃待选项，切换语言时保留待选项。
- `AddResetAction(label, target, reset)` 添加需要确认的还原按钮。弹窗显示当前目标名称，默认选中「取消」。整模组还原不会触发此操作。
- `AddAction(label, run, status, enabled)` 添加带状态和可用性判断的操作按钮。还原设置不会执行操作。包含动态选择或操作按钮的页面在显示时定期重读状态，读取回调须避免写入和耗时扫描。
- `AddColor(label, defaultValue, read, write, sample)` 绑定 `Rgb` 值，红绿蓝各为 0 至 255。默认预览为 `ColorSample.Swatch`，可传入 `ColorSample.Outline | ColorSample.Marker` 同时展示描边与标记。应用和模组级还原会调用写入回调。用 `Rgb.TryParse` 解析带或不带井号的六位十六进制颜色，`ToString()` 输出大写的 `#RRGGBB`。
- `AddReadout(label, read, visible)` 添加只读说明行，适合展示生效值。可选的 `visible` 控制显示，不占手柄焦点，也不参与还原。
- 普通开关、滑条和多选项通过写入回调恢复默认值。操作出错时记录异常并返回选项页。取消待选项时的错误会单独记录，其他行仍会收到取消通知。
- 菜单使用原版选项画布、返回按钮和视觉控件。入口、标题、滚动区、设置行都来自当前场景的副本，模组无需创建自己的画布或监听 Esc。

## 构建和验证

需要 .NET 9 SDK、.NET 6 目标包和已初始化的 DEVOUR BepInEx 目录。将 `DEVOUR-LocalizationAPI` 与本项目源码目录并排放置。请先将 PowerShell 变量 `$root` 设为游戏根目录。

```powershell
dotnet build src/Devour.ModSettingsMenu.csproj -c Release "-p:BepRoot=$root/BepInEx"
dotnet run --project tests/Tests.csproj -c Release
```

菜单 DLL 与翻译文件位于 `src/bin/Release/net6.0/`。API DLL 在对应项目的同一相对目录。无需安装 Enhancements 即可构建和运行菜单测试。

测试使用模拟场景和事件运行实际的注册、导航和控件代码，覆盖原版事件隔离、手柄选择、主菜单和局内切换、选项循环、待选项确认和取消、异步状态、还原、语言切换、索引校验、注销及异常恢复。渲染效果、实际输入和游戏的 IL2CPP 生命周期需要实机核对。

实机检查时，粘贴有效和无效色值，在编辑中切换语言，分别尝试返回、应用和输入框仍有焦点时关闭选项。每次退出后确认键盘与手柄控制恢复。再打开其他模组的自定义页面，检查按钮和预览能否正常使用。


## 许可

本项目是非官方模组，采用 [AGPL-3.0-only](LICENSE)。
