// SPDX-License-Identifier: AGPL-3.0-only
using Devour.LocalizationAPI;

namespace Devour.ModSettingsMenu;

/// <summary>A dynamic list with an explicit confirmation step. Display is plain text.</summary>
public interface ISettingsPicker
{
    string Display { get; }
    bool CanBrowse { get; }
    bool CanApply { get; }
    void Step(int direction);
    void Apply();
    void Cancel();
    void Reset();
}

/// <summary>Register from BepInEx Load on the main thread. Dispose the handle on unload.</summary>
public static class SettingsMenu
{
    public const string PluginId = "devour.modsettingsmenu";
    internal static ModLocalizer Text { get; } = ModLocalizer.LoadFor(
        typeof(SettingsMenu).Assembly, "Devour.ModSettingsMenu.Localization.json");
    private static readonly List<Mod> mods = new();
    internal static IReadOnlyList<Mod> Mods => mods;
    internal static int Revision { get; private set; }

    public static IDisposable Register(string pluginId, LocalizedText title, Action<ModBuilder> configure)
    {
        if (string.IsNullOrWhiteSpace(pluginId)) throw new ArgumentException("A plugin ID is required.", nameof(pluginId));
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new ModBuilder();
        configure(builder);
        var mod = new Mod(pluginId, title, builder.Finish());
        if (mods.Any(m => string.Equals(m.Id, pluginId, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Plugin '{pluginId}' is already registered.");
        mods.Add(mod);
        Revision++;
        return new Registration(mod);
    }

    /// <summary>Rebuild the pages shown on the next category visit without closing the active page.</summary>
    public static void RefreshPages(string pluginId, Action<ModBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var mod = mods.Single(m => string.Equals(m.Id, pluginId, StringComparison.OrdinalIgnoreCase));
        var builder = new ModBuilder();
        configure(builder);
        mod.Pages = builder.Finish();
    }

    private sealed class Registration(Mod mod) : IDisposable
    {
        public void Dispose()
        {
            if (mods.Remove(mod)) Revision++;
        }
    }
}

public sealed partial class ModBuilder
{
    private readonly List<Func<Page>> pages = new();
    internal ModBuilder() { }

    public PageBuilder AddPage(LocalizedText title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var page = new PageBuilder(title);
        pages.Add(page.Finish);
        return page;
    }

    internal Page[] Finish()
    {
        if (pages.Count == 0) throw new InvalidOperationException("A mod needs at least one page.");
        return pages.Select(create => create()).ToArray();
    }
}

public sealed partial class PageBuilder
{
    private readonly LocalizedText title;
    private readonly List<Setting> items = new();
    internal PageBuilder(LocalizedText title) => this.title = title;

    /// <summary>Reset this page after the others when its controls select the active profile.</summary>
    public bool ResetLast { get; set; }

    /// <summary>Add a nested settings page with an optional visibility condition.</summary>
    public void AddSubpage(LocalizedText label, Action<PageBuilder> configure, Func<bool> visible = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(configure);
        var child = new PageBuilder(label);
        configure(child);
        items.Add(new SubpageSetting(child.Finish()) { VisibleWhen = visible });
    }

    public void AddSlider(LocalizedText label, float min, float max, float step, float defaultValue,
        Func<float> read, Action<float> write, LocalizedText suffix = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        items.Add(new SliderSetting(label, new Steps(min, max, step, defaultValue), read, write, suffix));
    }

    public void AddFormattedSlider(LocalizedText label, float min, float max, float step, float defaultValue,
        Func<float> read, Action<float> write, Func<float, string> format)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(format);
        items.Add(new SliderSetting(label, new Steps(min, max, step, defaultValue), read, write, null, format));
    }

    public void AddToggle(LocalizedText label, bool defaultValue, Func<bool> read, Action<bool> write,
        LocalizedText on = null, LocalizedText off = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        items.Add(new ToggleSetting(label, defaultValue, read, write,
            on ?? SettingsMenu.Text["toggle.on"], off ?? SettingsMenu.Text["toggle.off"]));
    }

    /// <summary>Click or submit to cycle through localized choices. Indices start at zero.</summary>
    public void AddChoice(LocalizedText label, IReadOnlyList<LocalizedText> choices, int defaultIndex,
        Func<int> read, Action<int> write)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        var options = choices.ToArray();
        if (options.Length < 2 || options.Any(option => option == null))
            throw new ArgumentException("Provide at least two non-null choices.", nameof(choices));
        if ((uint)defaultIndex >= (uint)options.Length)
            throw new ArgumentOutOfRangeException(nameof(defaultIndex));
        items.Add(new ChoiceSetting(label, () => options.Length, i => options[i].Value, defaultIndex, read, write));
    }

    /// <summary>Show a live list in the native dropdown. Its count must stay positive and include both the current and reset indices.</summary>
    public void AddDynamicChoice(LocalizedText label, Func<int> count, Func<int, string> display,
        int defaultIndex, Func<int> read, Action<int> write)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(count);
        ArgumentNullException.ThrowIfNull(display);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        if (defaultIndex < 0 || defaultIndex >= count()) throw new ArgumentOutOfRangeException(nameof(defaultIndex));
        items.Add(new ChoiceSetting(label, count, display, defaultIndex, read, write, dropdown: true));
    }

    /// <summary>Browse a dynamic list. A page exit cancels unconfirmed edits.</summary>
    public void AddPicker(LocalizedText label, LocalizedText apply, ISettingsPicker picker)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(apply);
        ArgumentNullException.ThrowIfNull(picker);
        items.Add(new PickerSetting(label, apply, picker));
    }

    /// <summary>A command with live status. Reset never executes the command.</summary>
    public void AddAction(LocalizedText label, Action run, Func<string> status, Func<bool> enabled)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(enabled);
        items.Add(new ActionSetting(label, run, status, enabled));
    }

    /// <summary>Ask for confirmation before resetting the named target. Excluded from bulk reset.</summary>
    public void AddResetAction(LocalizedText label, Func<string> target, Action reset)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(reset);
        items.Add(new ActionSetting(label, reset, () => "", () => true) { ResetTarget = target });
    }

    /// <summary>A live line of information without a focus stop or reset action.</summary>
    public void AddReadout(LocalizedText label, Func<string> read, Func<bool> visible = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(read);
        items.Add(new ReadoutSetting(label, read) { VisibleWhen = visible });
    }

    /// <summary>Attach visibility and editing conditions to the preceding value control.</summary>
    public void ConfigureLast(Func<bool> visible, Func<bool> editable, LocalizedText locked)
    {
        if (items.LastOrDefault() is not (ButtonSetting or SliderSetting or ColorSetting))
            throw new InvalidOperationException("Add a value setting first.");
        var item = items[^1];
        item.VisibleWhen = visible;
        item.EditableWhen = editable;
        item.Locked = locked;
    }

    internal Page Finish()
    {
        if (items.Count == 0) throw new InvalidOperationException($"Page '{title.Key}' is empty.");
        return new Page(title, items.ToArray()) { ResetLast = ResetLast };
    }
}

internal sealed class Mod(string id, LocalizedText title, Page[] pages)
{
    internal string Id => id;
    internal LocalizedText Title => title;
    internal IReadOnlyList<Page> Pages { get; set; } = pages;

    internal void Reset()
    {
        foreach (var page in Pages.OrderBy(p => p.ResetLast)) page.Reset();
    }
}

internal sealed partial record Page(LocalizedText Title, IReadOnlyList<Setting> Items, Action ResetCustom = null)
{
    internal bool ResetLast { get; init; }
    internal bool Live { get; } = Items.Any(item =>
        item is PickerSetting or ActionSetting or ReadoutSetting or ChoiceSetting { Dropdown: true } ||
        item.VisibleWhen != null || item.EditableWhen != null);

    internal void Reset()
    {
        ResetCustom?.Invoke();
        foreach (var item in Items)
            if (item.Editable) item.Reset();
    }

    internal void Cancel()
    {
        foreach (var item in Items)
        {
            if (item is not PickerSetting selector) continue;
            try { selector.Picker.Cancel(); }
            catch (Exception error) { Plugin.Report(error); }
        }
    }
}

internal abstract class Setting(LocalizedText label)
{
    internal LocalizedText Label => label;
    internal Func<bool> VisibleWhen, EditableWhen;
    internal LocalizedText Locked;
    internal bool Visible => VisibleWhen?.Invoke() ?? true;
    internal bool Editable => EditableWhen?.Invoke() ?? true;
    internal abstract void Reset();
}

internal sealed class SubpageSetting(Page child) : Setting(child.Title)
{
    internal Page Child => child;
    internal override void Reset() => Child.Reset();
}

internal sealed class PickerSetting(LocalizedText label, LocalizedText apply, ISettingsPicker picker) : Setting(label)
{
    internal LocalizedText ApplyLabel => apply;
    internal ISettingsPicker Picker => picker;
    internal override void Reset() => Picker.Reset();
}

internal sealed class ActionSetting(LocalizedText label, Action run, Func<string> status, Func<bool> enabled) : Setting(label)
{
    internal Func<string> ResetTarget { get; init; }
    internal string Status => status();
    internal bool Enabled => enabled();
    internal void Run() { if (Enabled) run(); }
    internal override void Reset() { }
}

internal sealed class ReadoutSetting(LocalizedText label, Func<string> read) : Setting(label)
{
    internal string Display => read();
    internal override void Reset() { }
}

internal abstract class ButtonSetting(LocalizedText label) : Setting(label)
{
    internal abstract string Display();
    internal abstract void Advance();
}

internal sealed class ToggleSetting(LocalizedText label, bool initial, Func<bool> read, Action<bool> write,
    LocalizedText on, LocalizedText off) : ButtonSetting(label)
{
    internal override string Display() => (read() ? on : off).Value;
    internal override void Advance() => write(!read());
    internal override void Reset() => write(initial);
}

internal sealed class ChoiceSetting(LocalizedText label, Func<int> count, Func<int, string> display, int initial,
    Func<int> read, Action<int> write, bool dropdown = false) : ButtonSetting(label)
{
    internal bool Dropdown => dropdown;
    internal int Count => count();
    internal int Selected => Index(Count);
    internal string Caption(int i) => display(i);
    internal void Select(int index)
    {
        int length = Count;
        if (Editable && (uint)index < (uint)length && index != Index(length)) write(index);
    }

    private int Index(int length)
    {
        int index = read();
        if (length <= initial || (uint)index >= (uint)length)
            throw new InvalidOperationException($"Choice '{Label.Key}' returned index {index} for {length} options.");
        return index;
    }

    internal override string Display() => display(Index(count()));
    internal override void Advance()
    {
        int length = count();
        write((Index(length) + 1) % length);
    }
    internal override void Reset() => write(initial);
}

internal sealed class SliderSetting(LocalizedText label, Steps range, Func<float> read, Action<float> write,
    LocalizedText suffix, Func<float, string> format = null) : Setting(label)
{
    internal int Count => range.Count;
    internal int Tick => range.Tick(read());
    internal string Display(int tick) => format?.Invoke(range.Value(tick)) ?? FormattableString.Invariant($"{range.Value(tick):0.######}{suffix?.Value}");
    internal void Change(int tick) => write(range.Value(tick));
    internal override void Reset() => write(range.Default);
}

// Whole-number slider ticks keep D-pad adjustments on the same grid as mouse input.
internal readonly struct Steps
{
    private readonly float min, max, step;
    internal int Count { get; }
    internal float Default { get; }

    internal Steps(float min, float max, float step, float initial)
    {
        if (!float.IsFinite(min) || !float.IsFinite(max) || min >= max ||
            !float.IsFinite(step) || step <= 0 || !float.IsFinite(initial) || initial < min || initial > max)
            throw new ArgumentOutOfRangeException(nameof(step), "Invalid slider range, step or default.");
        double count = ((double)max - min) / step;
        double start = ((double)initial - min) / step;
        if (count < .99999 || count > 100000.01 ||
            Math.Abs(count - Math.Round(count)) > .01 || Math.Abs(start - Math.Round(start)) > .01)
            throw new ArgumentException("The maximum and default must lie on the slider grid.");
        this.min = min;
        this.max = max;
        this.step = step;
        Count = (int)Math.Round(count);
        Default = initial;
    }

    internal int Tick(float value) =>
        (int)Math.Round(((double)Math.Clamp(float.IsFinite(value) ? value : Default, min, max) - min) / step);

    internal float Value(int tick) => tick <= 0 ? min : tick >= Count ? max : (float)(min + (double)tick * step);
}
