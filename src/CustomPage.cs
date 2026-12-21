// SPDX-License-Identifier: AGPL-3.0-only
using Devour.LocalizationAPI;
using UnityEngine;
using UnityEngine.UI;

namespace Devour.ModSettingsMenu;

/// <summary>One instance per visit. Dispose also runs after a failed Open or a language rebuild.</summary>
public interface ICustomPage : IDisposable
{
    void Open(CustomPageContext context);
    void Tick();
}

/// <summary>Build under Root during Open. The menu owns the root and the stock Back button.</summary>
public sealed class CustomPageContext
{
    public RectTransform Root { get; }
    public Text TitleStyle { get; }
    public Action Back { get; }
    private readonly Func<Transform, string, Action, Button> create;

    internal CustomPageContext(RectTransform root, Text style, Action back, Func<Transform, string, Action, Button> factory)
    {
        Root = root;
        TitleStyle = style;
        Back = back;
        create = factory;
    }

    public Button AddButton(Transform parent, string label, Action click)
    {
        ArgumentNullException.ThrowIfNull(click);
        return create(parent, label, click);
    }
}

public sealed partial class ModBuilder
{
    public void AddCustomPage(LocalizedText title, Func<ICustomPage> create, Action reset = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(create);
        pages.Add(() => new Page(title, Array.Empty<Setting>(), reset) { Create = create });
    }
}

internal sealed partial record Page
{
    internal Func<ICustomPage> Create { get; init; }
}
