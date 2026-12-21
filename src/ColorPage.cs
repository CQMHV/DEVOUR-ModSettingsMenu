// SPDX-License-Identifier: AGPL-3.0-only
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Devour.ModSettingsMenu;

internal sealed class ColorPage(ColorDraft draft, GameObject sliderTemplate, Font font,
    List<Selectable> controls) : ICustomPage
{
    private static readonly Rgb[] Palette =
    [
        new(255, 48, 48), new(255, 140, 32), new(255, 208, 64), new(96, 255, 128),
        new(64, 224, 255), new(80, 128, 255), new(208, 128, 255), new(255, 112, 176),
        new(255, 255, 255), new(0, 0, 0)
    ];
    private readonly List<Image> samples = new();
    private readonly Slider[] sliders = new Slider[3];
    private readonly Text[] values = new Text[3];
    private InputField field;
    private Text error;
    private Button apply;
    private Rewired.ControllerMap suspended;
    private bool closed;

    private static Color Tint(Rgb c) => new(c.Red / 255f, c.Green / 255f, c.Blue / 255f, 1);
    internal static Image Paint(RectTransform parent, Rgb c)
    {
        var image = parent.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = Tint(c);
        return image;
    }

    private static RectTransform Place(Transform transform, float x, float y, float w, float h)
    {
        var rect = transform.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(x, y);
        rect.anchorMax = new Vector2(x + w, y + h);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = rect.sizeDelta = Vector2.zero;
        return rect;
    }

    public void Open(CustomPageContext context)
    {
        var panel = Place(Widgets.Rect(context.Root, "Color"), .21f, .14f, .58f, .72f);
        Paint(panel, new(18, 17, 16)).color = new Color(.055f, .05f, .04f, .94f);
        Text Caption(Transform parent, string name, string text, int size)
        {
            var caption = Widgets.Rect(parent, name).gameObject.AddComponent<Text>();
            caption.font = font ? font : context.TitleStyle.font;
            caption.color = context.TitleStyle.color;
            caption.text = text;
            caption.alignment = TextAnchor.MiddleCenter;
            caption.supportRichText = caption.raycastTarget = false;
            caption.fontSize = caption.resizeTextMaxSize = size;
            caption.resizeTextMinSize = 10;
            caption.resizeTextForBestFit = true;
            return caption;
        }
        var title = Caption(panel, "Heading", draft.Setting.Label.Value, 30);
        Place(title.transform, .04f, .885f, .92f, .10f);
        var preview = Place(Widgets.Rect(panel, "Sample"), .06f, .705f, .88f, .15f);
        Paint(preview, new(50, 48, 45));
        var sample = draft.Setting.Sample;
        if ((sample & ColorSample.Swatch) != 0)
            samples.Add(Paint(Place(Widgets.Rect(preview, "Fill"), .05f, .18f, .9f, .64f), draft.Value));
        if ((sample & ColorSample.Outline) != 0)
        {
            var border = Place(Widgets.Rect(preview, "Outline"), .35f, .12f, .30f, .76f);
            samples.Add(Paint(border, draft.Value));
            var inner = Widgets.Rect(border, "Inside");
            inner.sizeDelta = new Vector2(-6, -6);
            Paint(inner, new(23, 22, 20));
        }
        if ((sample & ColorSample.Marker) != 0)
        {
            var icon = Widgets.Rect(preview, "Marker");
            icon.anchorMin = icon.anchorMax = new Vector2(.5f, .5f);
            icon.sizeDelta = new Vector2(16, 16);
            icon.localEulerAngles = new Vector3(0, 0, 45);
            samples.Add(Paint(icon, draft.Value));
        }
        for (int i = 0; i < Palette.Length; i++)
        {
            var color = Palette[i];
            var button = context.AddButton(panel, "", () => { draft.Select(color); Draw(); });
            button.gameObject.name = color.ToString();
            Place(button.transform, .05f + i * .09f, .585f, .09f, .09f);
            Paint(Place(Widgets.Rect(button.transform, "Chip"), .16f, .22f, .68f, .56f), color);
        }
        for (int i = 0; i < 3; i++)
        {
            int channel = i;
            float y = .47f - i * .096f;
            var root = Widgets.Copy(sliderTemplate, panel);
            Place(root.transform, .07f, y, .74f, .08f);
            Widgets.Label(root.transform.Find("Text Container/Text"), font).text = "RGB"[i].ToString();
            var slider = sliders[i] = root.transform.Find("Slider").GetComponent<Slider>();
            Widgets.Bind(slider, 255, tick =>
            {
                if (closed || !slider.isActiveAndEnabled) return;
                draft.Channel(channel, tick);
                Draw();
            });
            controls.Add(slider);
            values[i] = Caption(panel, "Channel", "", 21);
            Place(values[i].transform, .82f, y, .11f, .08f);
        }
        var hex = Place(Widgets.Rect(panel, "Hex"), .07f, .155f, .34f, .09f);
        var background = Paint(hex, new(52, 49, 45));
        background.raycastTarget = true;
        field = hex.gameObject.AddComponent<InputField>();
        field.targetGraphic = background;
        field.textComponent = Caption(hex, "Value", "", 23);
        field.textComponent.resizeTextForBestFit = false;
        field.textComponent.rectTransform.sizeDelta = new Vector2(-8, 0);
        field.lineType = InputField.LineType.SingleLine;
        field.characterLimit = 32;
        controls.Add(field);
        error = Caption(panel, "Invalid", SettingsMenu.Text.Get("color.invalid"), 19);
        Place(error.transform, .42f, .155f, .53f, .09f);

        Button Command(string label, float x, Action action)
        {
            var button = context.AddButton(panel, SettingsMenu.Text.Get(label), action);
            Place(button.transform, x, .025f, .28f, .095f);
            Widgets.StretchWidth(button.transform.Find("Text").GetComponent<RectTransform>(), 4, 4);
            return button;
        }
        Command("menu.reset", .06f, () => { draft.Select(draft.Setting.Initial); Draw(); });
        Command("color.cancel", .36f, context.Back);
        apply = Command("color.apply", .66f, () =>
        {
            ReadInput();
            if (!draft.Valid) return;
            draft.Setting.Save(draft.Value);
            context.Back();
        });
        Draw();
    }

    private string displayed;
    private void Draw()
    {
        var rgb = draft.Value;
        bool updateLinks = displayed == null || apply.interactable != draft.Valid;
        for (int i = 0; i < 3; i++)
        {
            int part = i == 0 ? rgb.Red : i == 1 ? rgb.Green : rgb.Blue;
            sliders[i].SetValueWithoutNotify(part);
            values[i].text = part.ToString();
        }
        foreach (var image in samples) image.color = Tint(rgb);
        displayed = draft.Input ?? rgb.ToString();
        if (field.text != displayed) field.SetTextWithoutNotify(displayed);
        error.gameObject.SetActive(!draft.Valid);
        apply.interactable = draft.Valid;
        if (updateLinks) Widgets.Navigation(controls.Where(c => c.interactable).ToArray());
    }

    private void ReadInput()
    {
        if (field.text == displayed) return;
        draft.Type(field.text);
        Draw();
    }

    public void Tick()
    {
        if (closed) return;
        ReadInput();
        // The input field consumes native text events. Suspend the gameplay keyboard
        // map only while editing, leaving the stock UI and mouse maps available.
        if (field.isFocused)
        {
            var input = RewiredHelpers.singleton;
            if (suspended == null && input && input.keyboardMap is { enabled: true } map)
            {
                suspended = map;
                map.enabled = false;
            }
        }
        else RestoreKeyboard();
    }

    private void RestoreKeyboard()
    {
        if (suspended != null) suspended.enabled = true;
        suspended = null;
    }

    public void Dispose()
    {
        closed = true;
        RestoreKeyboard();
        if (!field) return;
        field.DeactivateInputField();
        var events = EventSystem.current;
        if (events && !events.alreadySelecting && events.currentSelectedGameObject == field.gameObject)
            events.SetSelectedGameObject(null);
    }
}
