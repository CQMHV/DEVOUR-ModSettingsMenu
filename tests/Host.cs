// SPDX-License-Identifier: AGPL-3.0-only
// Minimal scene graph and event doubles. Exercise the plugin's real UI code
// without launching Unity. No rendering or Unity layout engine is emulated.
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace Devour.ModSettingsMenu
{
    internal static class Plugin
    {
        public static List<Exception> Errors { get; } = new();
        public static void Report(Exception error) => Errors.Add(error);
    }
}

namespace Il2CppInterop.Runtime
{
    internal static class Il2CppType { public static Type Of<T>() => typeof(T); }
}

namespace UnityEngine
{
    public class Object
    {
        public bool Alive = true;
        public static implicit operator bool(Object value) => value?.Alive == true;
        public static Object Scene;
        public static T FindObjectOfType<T>() where T : class => Scene as T;
        public static void Destroy(Object value)
        {
            value.Alive = false;
            if (value is GameObject go) go.transform.SetParent(null, false);
        }

        internal static GameObject Instantiate(GameObject original, Transform parent, bool world)
        {
            if (parent.gameObject.activeInHierarchy) throw new Exception("Cloned into a live screen");
            var go = new GameObject(original.name);
            go.transform.SetParent(parent, world);
            foreach (var item in original.Components)
            {
                if (item is RectTransform rect)
                {
                    go.transform.sizeDelta = rect.sizeDelta;
                    go.transform.anchoredPosition = rect.anchoredPosition;
                    continue;
                }
                var copy = (Component)Activator.CreateInstance(item.GetType());
                go.Attach(copy);
                if (item is Button b) ((Button)copy).onClick = b.onClick;
                if (item is Dropdown d) ((Dropdown)copy).onValueChanged = d.onValueChanged;
                if (item is Slider s) ((Slider)copy).onValueChanged = s.onValueChanged;
            }
            foreach (var child in original.transform.Children) Instantiate(child.gameObject, go.transform, false);
            return go;
        }
    }

    public class GameObject : Object
    {
        public string name;
        public readonly List<Component> Components = new();
        public readonly RectTransform transform;
        public bool activeSelf { get; private set; } = true;
        public bool activeInHierarchy => activeSelf && (transform.parent == null || transform.parent.gameObject.activeInHierarchy);
        public GameObject(string name, params Type[] types)
        {
            this.name = name;
            transform = Attach(new RectTransform());
            foreach (var type in types)
                if (type != typeof(RectTransform)) Attach((Component)Activator.CreateInstance(type));
        }
        public T Attach<T>(T instance) where T : Component
        {
            Components.Add(instance);
            instance.gameObject = this;
            return instance;
        }
        public GameObject Child(string name, params Type[] types)
        {
            var go = new GameObject(name, types);
            go.transform.SetParent(transform, false);
            return go;
        }
        public T GetComponent<T>() where T : Component => Components.OfType<T>().FirstOrDefault(c => c.Alive);
        public T AddComponent<T>() where T : Component, new() => Attach(new T());
        public void SetActive(bool value) => activeSelf = value;
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
    }

    public class Transform : Component
    {
        public readonly List<Transform> Children = new();
        public Transform parent { get; private set; }
        public int childCount => Children.Count;
        public Transform GetChild(int index) => Children[index];
        public int GetSiblingIndex() => parent.Children.IndexOf(this);
        public void SetSiblingIndex(int index)
        {
            parent.Children.Remove(this);
            parent.Children.Insert(index, this);
        }
        public void SetParent(Transform owner, bool world)
        {
            parent?.Children.Remove(this);
            parent = owner;
            owner?.Children.Add(this);
        }
        public Transform Find(string path) => path.Split('/').Aggregate(this,
            (node, name) => node?.Children.FirstOrDefault(c => c.gameObject.name == name));
    }

    public class RectTransform : Transform { public Vector2 anchoredPosition, anchorMin, anchorMax, sizeDelta, pivot; public Vector3 localEulerAngles; }
    public record struct Vector3(float x, float y, float z);
    public record struct Color(float r, float g, float b, float a = 1);
    public record struct Vector2(float x, float y)
    {
        public static Vector2 zero => new(0, 0);
        public static Vector2 one => new(1, 1);
    }
    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy;
    }
    public class CanvasGroup : Behaviour { public bool interactable = true, blocksRaycasts = true; public float alpha = 1; }
    public class Font : Object { }
    public enum TextAnchor { UpperCenter, MiddleCenter }
    internal static class Time { public static float unscaledTime { get; set; } }
}

namespace UnityEngine.Events
{
    public record UnityAction(Action Invoke)
    {
        public static implicit operator UnityAction(Action action) => new(action);
    }
    public record UnityAction<T>(Action<T> Invoke)
    {
        public static implicit operator UnityAction<T>(Action<T> action) => new(action);
    }
}

namespace UnityEngine.EventSystems
{
    public class EventSystem : Object
    {
        public static readonly EventSystem current = new();
        public bool alreadySelecting { get; set; }
        public GameObject Selected { get; private set; }
        public GameObject currentSelectedGameObject => Selected;
        public void SetSelectedGameObject(GameObject go) => Selected = go;
    }
}

namespace UnityEngine.UI
{
    public class Text : Behaviour
    {
        public Color color;
        public TextAnchor alignment;
        public RectTransform rectTransform => gameObject.transform;
        public Font font;
        public string text;
        public bool supportRichText, resizeTextForBestFit, raycastTarget;
        public int resizeTextMinSize, resizeTextMaxSize, fontSize = 14;
    }
    public class Selectable : Behaviour { public bool interactable = true; public Navigation navigation; }
    public class Image : Behaviour { public Color color; public bool raycastTarget; }
    public class InputField : Selectable
    {
        public enum LineType { SingleLine }
        public LineType lineType;
        public Image targetGraphic;
        public int characterLimit;
        public Text textComponent;
        public bool isFocused;
        public string text;
        public void SetTextWithoutNotify(string value) => text = value;
        public void DeactivateInputField() => isFocused = false;
    }
    public class Navigation
    {
        public enum Mode { Explicit }
        public Mode mode;
        public Selectable selectOnUp, selectOnDown, selectOnLeft, selectOnRight;
        public static Navigation defaultNavigation => new();
    }
    public class Button : Selectable
    {
        public class ButtonClickedEvent
        {
            private event Action Clicked;
            public void AddListener(UnityAction a) => Clicked += a.Invoke;
            public void Invoke() => Clicked?.Invoke();
        }
        public ButtonClickedEvent onClick = new();
    }
    public class Dropdown : Selectable
    {
        public class OptionData(string text) { public string text = text; }
        public class DropdownEvent
        {
            private event Action<int> Changed;
            public void AddListener(UnityAction<int> a) => Changed += a.Invoke;
            public void Invoke(int index) => Changed?.Invoke(index);
        }
        public DropdownEvent onValueChanged = new();
        public GameObject m_Dropdown;
        public Text captionText => transform.Find("Caption").GetComponent<Text>();
        public RectTransform template => transform.Find("Template").GetComponent<RectTransform>();
        public Text itemText => template.Find("Viewport/Content/Item/Label").GetComponent<Text>();
        public List<OptionData> options = new();
        public int value;
        public void ClearOptions() { options.Clear(); value = 0; }
        public void SetValueWithoutNotify(int index) { value = index; RefreshShownValue(); }
        public void RefreshShownValue() => captionText.text = options[value].text;
        public void Hide() => m_Dropdown = null;
    }
    public class Slider : Selectable
    {
        public class SliderEvent
        {
            private event Action<float> Changed;
            public void AddListener(UnityAction<float> a) => Changed += a.Invoke;
            public void Invoke(float tick) => Changed?.Invoke(tick);
        }
        public float minValue, maxValue;
        public bool wholeNumbers;
        public float Tick { get; private set; }
        public SliderEvent onValueChanged = new();
        public void SetValueWithoutNotify(float value) => Tick = value;
    }
    public class ScrollRect : Behaviour
    {
        public RectTransform content => (RectTransform)transform.Find("Viewport/Content");
        public float scrollSensitivity = 1;
        public float verticalNormalizedPosition;
        public void StopMovement() { }
    }
    public class VerticalLayoutGroup : Behaviour
    {
        public TextAnchor childAlignment;
        public bool childControlWidth, childForceExpandWidth;
    }
    internal static class LayoutRebuilder { public static void ForceRebuildLayoutImmediate(RectTransform rect) { } }
}

internal class LocalizationUIText : Behaviour { }
internal class LocalizationTextToggle : Behaviour { }
internal class LocalizationManager : UnityEngine.Object
{
    public static LocalizationManager Instance = new();
    public int currentLanguageID { get; set; }
    public (int languageID, string languageString)[] languages = [(2, "chinese"), (0, "english")];
    public Font Special = new();
    public Font languageSpecificFont => currentLanguageID == 2 ? Special : null;
}
namespace Rewired { public class ControllerMap { public bool enabled = true; } }
internal class RewiredHelpers : UnityEngine.Object
{
    public readonly Rewired.ControllerMap keyboardMap = new();
    public static readonly RewiredHelpers singleton = new();
    public bool Controller { get; set; }
    public bool IsUsingController() => Controller;
}

internal class Templates : UnityEngine.Object
{
    public CanvasGroup graphicsSettingsCanvasGroup, options, confirmModalCanvasGroup;
    public Dropdown antialiasingDropdown;
    public int GraphicsChanges;
    public Slider masterVolumeSlider;
    public Button vsyncButton, video, back;
    public int VideoClicks, BackClicks, VolumeEdits, VsyncEdits;

    public Templates()
    {
        confirmModalCanvasGroup = new GameObject("Confirm Modal").Attach(new CanvasGroup());
        var panel = confirmModalCanvasGroup.gameObject.Child("Background");
        panel.Child("Text", typeof(Text));
        var buttons = panel.Child("Buttons");
        foreach (var name in new[] { "No Button", "Yes Button" })
        {
            var button = buttons.Child(name, typeof(Button));
            button.Child("Text", typeof(Text));
            button.GetComponent<Button>().onClick.AddListener((Action)(() => throw new Exception("Original modal callback")));
        }
        var root = new GameObject("Options");
        options = root.Attach(new CanvasGroup());
        root.Child("Background");
        root.Child("Banner");
        var list = root.Child("Container", typeof(VerticalLayoutGroup));
        list.Child("Gameplay", typeof(Button));
        video = list.Child("Video Settings").Attach(new Button());
        video.gameObject.Child("Text", typeof(Text), typeof(LocalizationUIText));
        list.Child("Audio Settings", typeof(Button));
        back = root.Child("Options Back Button").Attach(new Button());
        video.onClick.AddListener((Action)(() => VideoClicks++));
        back.onClick.AddListener((Action)(() => BackClicks++));
        var graphics = new GameObject("Video Settings");
        graphicsSettingsCanvasGroup = graphics.Attach(new CanvasGroup());
        graphics.Child("Header").Child("Text", typeof(Text), typeof(LocalizationUIText));
        var content = graphics.Child("Scroll View", typeof(ScrollRect)).Child("Viewport")
            .Child("Content", typeof(VerticalLayoutGroup));
        content.Child("Monitor", typeof(Button));
        antialiasingDropdown = content.Child("Antialiasing").Attach(new Dropdown());
        antialiasingDropdown.gameObject.Child("Caption", typeof(Text));
        var template = antialiasingDropdown.gameObject.Child("Template", typeof(ScrollRect));
        template.transform.sizeDelta = new Vector2(-80, 150);
        var optionsList = template.Child("Viewport").Child("Content");
        optionsList.transform.sizeDelta = new Vector2(0, 28);
        optionsList.transform.anchoredPosition = new Vector2(0, 24);
        var option = optionsList.Child("Item");
        option.transform.sizeDelta = new Vector2(0, 24);
        option.Child("Label", typeof(Text));
        antialiasingDropdown.onValueChanged.AddListener((Action<int>)(_ => GraphicsChanges++));
        vsyncButton = content.Child("VSync").Attach(new Button());
        vsyncButton.gameObject.Child("Text", typeof(Text), typeof(LocalizationUIText));
        vsyncButton.gameObject.Child("Value", typeof(Text), typeof(LocalizationTextToggle));
        vsyncButton.onClick.AddListener((Action)(() => VsyncEdits++));
        var audio = new GameObject("Master Volume");
        audio.Child("Text Container").Child("Text", typeof(Text), typeof(LocalizationUIText));
        masterVolumeSlider = audio.Child("Slider").Attach(new Slider());
        masterVolumeSlider.onValueChanged.AddListener((Action<float>)(_ => VolumeEdits++));
    }
}

namespace Horror
{
    internal class Menu : Templates
    {
        public CanvasGroup optionsCanvasGroup => options;
        public Button graphicsSettingsButton => video;
        public Button optionsBackButton => back;
    }
}
internal class GameUI : Templates
{
    public CanvasGroup optionsMenuCanvasGroup => options;
    public Button optionsMenuGraphicsSettings => video;
    public Button optionsMenuBack => back;
}
