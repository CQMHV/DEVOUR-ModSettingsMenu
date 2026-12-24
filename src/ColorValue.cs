// SPDX-License-Identifier: AGPL-3.0-only
using System.Globalization;
using Devour.LocalizationAPI;

namespace Devour.ModSettingsMenu;

/// <summary>Opaque sRGB, in the same byte order as #RRGGBB.</summary>
public readonly record struct Rgb(byte Red, byte Green, byte Blue)
{
    public override string ToString() => $"#{Red:X2}{Green:X2}{Blue:X2}";

    public static bool TryParse(string text, out Rgb color)
    {
        color = default;
        var digits = text.AsSpan().Trim();
        if (digits.Length == 7 && digits[0] == '#') digits = digits[1..];
        if (digits.Length != 6 || digits.Contains('\0') || !int.TryParse(digits, NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture, out int value)) return false;
        color = new((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }
}

[Flags]
public enum ColorSample { Swatch = 1, Outline = 2, Marker = 4 }

public sealed partial class PageBuilder
{
    /// <summary>Open a draft editor. Only Apply and the parent page's reset actions write to the mod.</summary>
    public void AddColor(LocalizedText label, Rgb defaultValue, Func<Rgb> read, Action<Rgb> write,
        ColorSample sample = ColorSample.Swatch)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        if (sample == 0 || (sample & ~(ColorSample.Swatch | ColorSample.Outline | ColorSample.Marker)) != 0)
            throw new ArgumentOutOfRangeException(nameof(sample));
        items.Add(new ColorSetting(label, defaultValue, read, write, sample));
    }

    /// <summary>Use the current profile's color for both picker and page resets.</summary>
    public void SetLastColorDefault(Func<Rgb> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        if (items.LastOrDefault() is not ColorSetting color) throw new InvalidOperationException("Add a color first.");
        color.DefaultColor = read;
    }
}

internal sealed class ColorSetting(LocalizedText label, Rgb initial, Func<Rgb> read,
    Action<Rgb> write, ColorSample sample) : Setting(label)
{
    internal Rgb Current => read();
    internal Func<Rgb> DefaultColor;
    internal Rgb Initial => DefaultColor?.Invoke() ?? initial;
    internal ColorSample Sample => sample;
    internal void Save(Rgb value) => write(value);
    internal override void Reset() => write(Initial);
}

// Kept for the current visit only, including a rebuild after a language/font change.
internal sealed class ColorDraft(ColorSetting setting)
{
    internal ColorSetting Setting => setting;
    internal Rgb Value { get; private set; } = setting.Current;
    internal string Input { get; private set; }
    internal bool Valid { get; private set; } = true;

    internal void Type(string input)
    {
        Input = input;
        Valid = Rgb.TryParse(input, out var value);
        if (Valid) Value = value;
    }

    internal void Select(Rgb value)
    {
        Value = value;
        Valid = true;
        Input = null;
    }

    internal void Channel(int channel, int value)
    {
        byte part = (byte)Math.Clamp(value, 0, 255);
        Select(channel switch
        {
            0 => Value with { Red = part },
            1 => Value with { Green = part },
            2 => Value with { Blue = part },
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        });
    }
}
