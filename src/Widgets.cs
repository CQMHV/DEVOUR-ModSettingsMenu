// SPDX-License-Identifier: AGPL-3.0-only
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Devour.ModSettingsMenu;

internal static class Widgets
{
    internal static RectTransform Rect(Transform parent, string name)
    {
        var rect = new GameObject(name, Il2CppType.Of<RectTransform>()).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    internal static GameObject Copy(GameObject template, Transform parent)
    {
        var copy = Object.Instantiate(template, parent, false);
        copy.name = template.name;
        copy.SetActive(true);
        return copy;
    }

    internal static void StretchWidth(RectTransform rect, float left, float right, float start = 0, float end = 1)
    {
        rect.anchorMin = new Vector2(start, .5f);
        rect.anchorMax = new Vector2(end, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(-left - right, rect.sizeDelta.y);
        rect.anchoredPosition = new Vector2((left - right) / 2, 0);
    }

    internal static void Right(RectTransform rect, float margin, float width)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, .5f);
        rect.sizeDelta = new Vector2(width, 30);
        rect.anchoredPosition = new Vector2(-margin, 0);
    }

    internal static void Left(RectTransform rect, float margin, float width)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, .5f);
        rect.sizeDelta = new Vector2(width, 30);
        rect.anchoredPosition = new Vector2(margin, 0);
    }

    internal static Text Label(Transform transform, Font font)
    {
        // Localized templates would otherwise rewrite mod captions on Start.
        Remove(transform.GetComponent<LocalizationUIText>());
        Remove(transform.GetComponent<LocalizationTextToggle>());
        var label = transform.GetComponent<Text>();
        // Keep each native template's own heading or body font unless the
        // current language requires the game's language-specific typeface.
        if (font) label.font = font;
        label.raycastTarget = false;
        label.supportRichText = false;
        label.resizeTextMinSize = 10;
        label.resizeTextMaxSize = label.fontSize;
        label.resizeTextForBestFit = true;
        return label;
    }

    private static void Remove(Behaviour script)
    {
        if (!script) return;
        script.enabled = false;
        Object.Destroy(script);
    }

    internal static Button Button(Button template, Transform parent, string caption, Font font, Action click)
    {
        var button = Copy(template.gameObject, parent).GetComponent<Button>();
        button.gameObject.name = caption;
        Label(button.transform.Find("Text"), font).text = caption;
        Bind(button, click);
        return button;
    }

    internal static void Bind(Button button, Action click)
    {
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener((UnityAction)click);
    }

    internal static void Bind(Slider slider, int steps, Action<int> change)
    {
        // A new event also strips serialized (persistent) volume callbacks.
        slider.onValueChanged = new Slider.SliderEvent();
        slider.minValue = 0;
        slider.maxValue = steps;
        slider.wholeNumbers = true;
        slider.interactable = true;
        slider.onValueChanged.AddListener((UnityAction<float>)(Action<float>)(v => change((int)v)));
    }

    internal static void Navigation(IReadOnlyList<Selectable> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            var nav = UnityEngine.UI.Navigation.defaultNavigation;
            nav.mode = UnityEngine.UI.Navigation.Mode.Explicit;
            nav.selectOnUp = items[(i + items.Count - 1) % items.Count];
            nav.selectOnDown = items[(i + 1) % items.Count];
            items[i].navigation = nav;
        }
    }
}
