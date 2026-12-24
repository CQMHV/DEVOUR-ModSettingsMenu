// SPDX-License-Identifier: AGPL-3.0-only
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Devour.ModSettingsMenu;

// Borrow the game's Options screen while browsing. Its original canvas, input
// routing, glyphs and Back button remain in charge of pause and cancellation.
internal sealed class NativeMenu(CanvasGroup options, Font font) : IDisposable
{
    internal CanvasGroup Options => options;
    private readonly int revision = SettingsMenu.Revision;
    private readonly List<Selectable> controls = new();
    private readonly List<Selectable> navigation = new();
    private readonly List<Setting> shown = new();
    private readonly List<Action> redraw = new();
    private Button entry, back, buttonTemplate, toggleTemplate;
    private Button.ButtonClickedEvent originalBack;
    private GameObject container, banner, sliderTemplate, screen;
    private ScrollRect scroll;
    private Dropdown dropdownTemplate;
    private CanvasGroup confirmTemplate, screenInput;
    private GameObject confirmation;
    private Button cancel, confirm;
    private Selectable returnFocus;
    private Text title, titleTemplate;
    private Mod mod;
    private Page page;
    private ICustomPage custom;
    private RectTransform customRoot;
    private readonly Stack<(Page Parent, Setting Link)> path = new();
    private Selectable pendingFocus;
    private float nextRead;
    private bool bannerVisible, containerVisible;
    private static string Label(string key) => SettingsMenu.Text.Get(key);

    internal void Attach(Button video, Button backButton, CanvasGroup graphics, Slider volume, Button vsync, Dropdown antialiasing, CanvasGroup confirmModal)
    {
        buttonTemplate = video;
        back = backButton;
        toggleTemplate = vsync;
        dropdownTemplate = antialiasing;
        confirmTemplate = confirmModal;
        sliderTemplate = volume.transform.parent.gameObject;
        container = video.transform.parent.gameObject;
        banner = options.transform.Find("Banner").gameObject;

        screen = Widgets.Rect(options.transform, "Mod Settings").gameObject;
        screen.SetActive(false);
        screenInput = screen.AddComponent<CanvasGroup>();
        screen.transform.SetSiblingIndex(back.transform.GetSiblingIndex());
        titleTemplate = graphics.transform.Find("Header/Text").GetComponent<Text>();
        var header = Widgets.Copy(graphics.transform.Find("Header").gameObject, screen.transform);
        title = Widgets.Label(header.transform.Find("Text"), font);
        Widgets.StretchWidth(title.rectTransform, 0, 0);
        header.GetComponent<RectTransform>().sizeDelta = new Vector2(360, 50);

        // Never enable any copied game setting. Keep only the native scroll shell.
        scroll = Widgets.Copy(graphics.transform.Find("Scroll View").gameObject, screen.transform)
            .GetComponent<ScrollRect>();
        ClearRows();
        entry = Widgets.Button(video, screen.transform, Label("menu.title"), font, Guard(Open));
        entry.transform.SetParent(container.transform, false);
        entry.transform.SetSiblingIndex(video.transform.GetSiblingIndex() + 1);
        LayoutRebuilder.ForceRebuildLayoutImmediate(container.GetComponent<RectTransform>());
    }

    internal void UpdateLanguage(Font next)
    {
        font = next;
        title.font = font ? font : titleTemplate.font;
        var text = entry.transform.Find("Text").GetComponent<Text>();
        text.font = font ? font : buttonTemplate.transform.Find("Text").GetComponent<Text>().font;
        text.text = entry.gameObject.name = Label("menu.title");
        if (originalBack == null) return;

        var events = EventSystem.current;
        int focus = events ? controls.FindIndex(c => c.gameObject == events.currentSelectedGameObject) : -1;
        var position = scroll.verticalNormalizedPosition;
        Render();
        if (focus >= 0 && focus < controls.Count && controls[focus].gameObject.activeInHierarchy) pendingFocus = controls[focus];
        scroll.verticalNormalizedPosition = position;
    }

    private Action Guard(Action callback, Transform row = null, bool modal = false) => () =>
    {
        if (confirmation && !modal) return;
        if (revision != SettingsMenu.Revision || !screen || !options || !options.interactable) return;
        if (row is not null && (!row || !row.gameObject.activeInHierarchy)) return;
        try { callback(); }
        catch (Exception e)
        {
            Plugin.Report(e);
            Close();
        }
    };

    private void Open()
    {
        if (originalBack != null) return;
        containerVisible = container.activeSelf;
        bannerVisible = banner.activeSelf;
        originalBack = back.onClick;
        Widgets.Bind(back, Guard(Back, modal: true));
        container.SetActive(false);
        Render();
    }

    private void AskReset(string action, string target, Selectable origin, Action reset)
    {
        if (confirmation) return;
        var root = Widgets.Rect(options.transform, "Reset confirmation");
        confirmation = root.gameObject;
        confirmation.SetActive(false);
        var modal = Widgets.Copy(confirmTemplate.gameObject, root).GetComponent<CanvasGroup>();
        modal.alpha = 1;
        modal.interactable = modal.blocksRaycasts = true;
        var panel = modal.transform.Find("Background");
        Widgets.Label(panel.Find("Text"), font).text = $"{action} — {target}\n{Label("menu.irreversible")}";
        Button Bind(string path, string caption, Action click)
        {
            var button = panel.Find("Buttons/" + path).GetComponent<Button>();
            Widgets.Label(button.transform.Find("Text"), font).text = caption;
            Widgets.Bind(button, Guard(click, root, modal: true));
            return button;
        }
        cancel = Bind("No Button", Label("color.cancel"), Dismiss);
        confirm = Bind("Yes Button", Label("menu.confirmReset"), () =>
        {
            Dismiss();
            reset();
        });
        Widgets.Navigation(new Selectable[] { cancel, confirm });
        foreach (var button in new[] { cancel, confirm })
        {
            var nav = button.navigation;
            nav.selectOnLeft = nav.selectOnRight = button == cancel ? confirm : cancel;
            button.navigation = nav;
        }
        returnFocus = origin;
        screenInput.interactable = screenInput.blocksRaycasts = false;
        confirmation.SetActive(true);
        pendingFocus = cancel;
    }

    private void Dismiss()
    {
        if (!confirmation) return;
        confirmation.SetActive(false);
        Object.Destroy(confirmation);
        confirmation = null;
        cancel = confirm = null;
        if (screenInput) screenInput.interactable = screenInput.blocksRaycasts = true;
        pendingFocus = returnFocus;
        returnFocus = null;
    }

    private void Back()
    {
        if (confirmation) { Dismiss(); return; }
        foreach (var control in controls)
            if (control is Dropdown dropdown && dropdown && dropdown.m_Dropdown)
            {
                dropdown.Hide();
                return;
            }
        if (page != null)
        {
            var previous = page;
            page = path.TryPop(out var step) ? step.Parent : null;
            previous.Cancel();
            Render(step.Link is ColorSetting color ? color : previous);
        }
        else if (mod != null)
        {
            var previous = mod;
            mod = null;
            Render(previous);
        }
        else
        {
            Close();
            pendingFocus = entry;
        }
    }

    private void Render(object previous = null)
    {
        Dismiss();
        screen.SetActive(false);
        ReleaseCustom();
        ClearRows();
        bool standard = page?.Create == null;
        title.transform.parent.gameObject.SetActive(standard);
        scroll.gameObject.SetActive(standard);
        banner.SetActive(page == null && bannerVisible);
        title.text = page?.Title.Value ?? mod?.Title.Value ?? Label("menu.title");
        if (!standard)
        {
            customRoot = Widgets.Rect(screen.transform, "Custom page");
            var root = customRoot;
            custom = page.Create() ?? throw new InvalidOperationException("Missing custom page.");
            custom.Open(new CustomPageContext(root, title, Guard(Back, root), (parent, caption, action) =>
            {
                var button = Widgets.Button(buttonTemplate, parent, caption, font, Guard(action, root));
                controls.Add(button);
                return button;
            }));
            screen.SetActive(true);
            pendingFocus = controls.FirstOrDefault(c => c && c.interactable && c.gameObject.activeInHierarchy) ?? back;
            return;
        }
        var layout = scroll.content.GetComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = layout.childForceExpandWidth = page != null;
        if (mod == null)
        {
            foreach (var item in SettingsMenu.Mods)
                Link(item.Title.Value, () => { mod = item; Render(); }, item == previous);
        }
        else if (page == null)
        {
            foreach (var item in mod.Pages)
                Link(item.Title.Value, () => { page = item; Render(); }, ReferenceEquals(item, previous));
            // The action affects every category. Show it only beside the
            // categories of the selected mod, never inside one of them.
            var selected = mod;
            Link(Label("menu.resetAll"), () =>
            {
                if (page == null && mod == selected)
                    AskReset(Label("menu.resetAll"), selected.Title.Value, controls[^1], selected.Reset);
            });
        }
        else
        {
            foreach (var item in page.Items)
            {
                if (!item.Visible) continue;
                shown.Add(item);
                if (item is SubpageSetting link)
                {
                    Link(link.Label.Value, () =>
                    {
                        if (!link.Visible) return;
                        page.Cancel();
                        path.Push((page, link));
                        page = link.Child;
                        Render();
                    }, ReferenceEquals(link.Child, previous));
                }
                else if (item is ColorSetting color)
                {
                    var current = color.Current;
                    Link($"{color.Label.Value}   {current}", () =>
                    {
                        page.Cancel();
                        path.Push((page, color));
                        var draft = new ColorDraft(color);
                        page = new Page(color.Label, Array.Empty<Setting>())
                        {
                            Create = () => new ColorPage(draft, sliderTemplate, font, controls)
                        };
                        Render();
                    }, ReferenceEquals(color, previous));
                    var swatch = Widgets.Rect(controls[^1].transform, "Swatch");
                    Widgets.Left(swatch, 10, 28);
                    swatch.sizeDelta = new Vector2(28, 18);
                    ColorPage.Paint(swatch, current);
                }
                else Row(item);
            }
            Refresh();
        }
        if (page == null) Widgets.Navigation(controls);
        if (!pendingFocus) pendingFocus = FirstAvailable();
        screen.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.GetComponent<RectTransform>());
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1;
    }

    private void Link(string label, Action click, bool focus = false)
    {
        var button = Widgets.Button(buttonTemplate, scroll.content, label, font, Guard(click));
        if (page == null) button.GetComponent<RectTransform>().sizeDelta = new Vector2(225, 35);
        controls.Add(button);
        if (focus) pendingFocus = button;
    }

    private void Row(Setting item)
    {
        var label = item.Label.Value;
        var row = Widgets.Rect(scroll.content, label);
        row.sizeDelta = new Vector2(0, 35);
        if (item is ReadoutSetting info)
        {
            var caption = Widgets.Label(Widgets.Copy(toggleTemplate.transform.Find("Text").gameObject, row).transform, font);
            var value = Widgets.Label(Widgets.Copy(toggleTemplate.transform.Find("Value").gameObject, row).transform, font);
            Widgets.StretchWidth(caption.rectTransform, 15, 5, end: .32f);
            Widgets.StretchWidth(value.rectTransform, 5, 12, start: .32f);
            caption.text = label;
            redraw.Add(() => value.text = info.Display);
            return;
        }
        if (item is ActionSetting action)
        {
            var button = Widgets.Copy(toggleTemplate.gameObject, row).GetComponent<Button>();
            Widgets.StretchWidth(button.GetComponent<RectTransform>(), 0, 0);
            var caption = Widgets.Label(button.transform.Find("Text"), font);
            caption.text = label;
            Widgets.Left(caption.rectTransform, 10, 108);
            var status = Widgets.Label(button.transform.Find("Value"), font);
            Widgets.StretchWidth(status.rectTransform, 122, 10);
            Widgets.Bind(button, Guard(() =>
            {
                if (!action.Enabled) return;
                void Run() { action.Run(); Refresh(); }
                if (action.ResetTarget == null) { Run(); return; }
                var target = action.ResetTarget();
                AskReset(label, target, button, () =>
                {
                    if (action.Visible && action.ResetTarget() == target) Run();
                });
            }, row));
            redraw.Add(() =>
            {
                status.text = action.Status;
                button.interactable = action.Enabled;
            });
            controls.Add(button);
            return;
        }
        var reset = Widgets.Button(buttonTemplate, row, Label("menu.reset"), font,
            Guard(() => { if (item.Editable) item.Reset(); Refresh(); }, row));
        Widgets.Right(reset.GetComponent<RectTransform>(), 0, 84);
        Widgets.StretchWidth(reset.transform.Find("Text").GetComponent<RectTransform>(), 3, 3);

        if (item is PickerSetting selector)
        {
            PickerRow(row, label, selector);
        }
        else if (item is ChoiceSetting { Dropdown: true } choice)
        {
            DropdownRow(row, label, choice);
        }
        else if (item is ButtonSetting settingButton)
        {
            var button = Widgets.Copy(toggleTemplate.gameObject, row).GetComponent<Button>();
            Widgets.StretchWidth(button.GetComponent<RectTransform>(), 0, 92);
            var caption = Widgets.Label(button.transform.Find("Text"), font);
            caption.text = label;
            var value = Widgets.Label(button.transform.Find("Value"), font);
            if (item is ChoiceSetting)
            {
                // Reserve separate columns even for long translated values.
                Widgets.StretchWidth(caption.rectTransform, 10, 4, end: .5f);
                Widgets.StretchWidth(value.rectTransform, 4, 10, start: .5f);
            }
            else Widgets.StretchWidth(caption.rectTransform, 10, 145);
            Widgets.Bind(button, Guard(() => { if (item.Editable) settingButton.Advance(); Refresh(); }, row));
            redraw.Add(() => value.text = settingButton.Display());
            controls.Add(button);
        }
        else if (item is SliderSetting setting)
        {
            // Copy the entire audio row so the slider's hover controllers point
            // at the cloned label and fill, not at the game's master volume.
            var root = Widgets.Copy(sliderTemplate, row);
            Widgets.StretchWidth(root.GetComponent<RectTransform>(), 0, 148);
            Widgets.Label(root.transform.Find("Text Container/Text"), font).text = label;
            var value = Widgets.Label(Widgets.Copy(toggleTemplate.transform.Find("Value").gameObject, row).transform, font);
            Widgets.Right(value.rectTransform, 96, 52);
            var slider = root.transform.Find("Slider").GetComponent<Slider>();
            Widgets.Bind(slider, setting.Count, tick => Guard(() => { if (item.Editable) setting.Change(tick); Refresh(); }, row)());
            redraw.Add(() =>
            {
                int tick = setting.Tick;
                slider.SetValueWithoutNotify(tick);
                value.text = setting.Display(tick);
            });
            controls.Add(slider);
        }
        if (item.EditableWhen != null)
        {
            var control = controls[^1];
            var text = reset.transform.Find("Text").GetComponent<Text>();
            redraw.Add(() =>
            {
                control.interactable = reset.interactable = item.Editable;
                text.text = item.Editable ? Label("menu.reset") : item.Locked.Value;
            });
        }
        controls.Add(reset);
    }

    private void DropdownRow(RectTransform row, string label, ChoiceSetting choice)
    {
        var caption = Widgets.Label(Widgets.Copy(toggleTemplate.transform.Find("Text").gameObject, row).transform, font);
        caption.text = label;
        Widgets.StretchWidth(caption.rectTransform, 10, 282);

        // The screen is inactive here. Detach the serialized graphics callback before changing any options.
        var dropdown = Widgets.Copy(dropdownTemplate.gameObject, row).GetComponent<Dropdown>();
        dropdown.onValueChanged = new Dropdown.DropdownEvent();
        Widgets.Right(dropdown.GetComponent<RectTransform>(), 92, 180);
        void Style(Text text)
        {
            bool raycast = text.raycastTarget;
            Widgets.Label(text.transform, font);
            text.raycastTarget = raycast;
        }
        Style(dropdown.captionText);
        Style(dropdown.itemText);

        // The graphics dropdown only needs four entries. Keep the template's
        // padding but fit seven rows and scroll by one row per wheel unit.
        var template = dropdown.template;
        var list = template.GetComponent<ScrollRect>();
        var content = list.content;
        float rowHeight = dropdown.itemText.transform.parent.GetComponent<RectTransform>().sizeDelta.y;
        list.scrollSensitivity = rowHeight;
        template.sizeDelta = new Vector2(template.sizeDelta.x, content.sizeDelta.y + 6 * rowHeight);
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0);
        var labels = Array.Empty<string>();
        bool Matches()
        {
            if (labels.Length != choice.Count) return false;
            for (int i = 0; i < labels.Length; i++)
                if (labels[i] != choice.Caption(i)) return false;
            return true;
        }
        void Draw()
        {
            if (!Matches())
            {
                if (dropdown.m_Dropdown) dropdown.Hide();
                labels = Enumerable.Range(0, choice.Count).Select(choice.Caption).ToArray();
                dropdown.ClearOptions();
                var options = dropdown.options;
                foreach (var name in labels) options.Add(new Dropdown.OptionData(name));
                dropdown.RefreshShownValue();
            }
            dropdown.SetValueWithoutNotify(choice.Selected);
            dropdown.interactable = choice.Editable;
        }
        void Pick(int index) => Guard(() =>
        {
            if (Matches()) choice.Select(index);
            Refresh();
        }, row)();
        dropdown.onValueChanged.AddListener((UnityEngine.Events.UnityAction<int>)(Action<int>)Pick);
        redraw.Add(Draw);
        controls.Add(dropdown);
    }

    private void PickerRow(RectTransform row, string label, PickerSetting setting)
    {
        var picker = setting.Picker;
        var caption = Widgets.Label(Widgets.Copy(toggleTemplate.transform.Find("Text").gameObject, row).transform, font);
        Widgets.Left(caption.rectTransform, 10, 78);
        caption.text = label;
        var value = Widgets.Label(Widgets.Copy(toggleTemplate.transform.Find("Value").gameObject, row).transform, font);
        value.alignment = TextAnchor.MiddleCenter;
        Widgets.StretchWidth(value.rectTransform, 133, 224);

        Button Add(string name, Action click)
        {
            var button = Widgets.Button(buttonTemplate, row, name, font, Guard(() => { click(); Refresh(); }, row));
            Widgets.StretchWidth(button.transform.Find("Text").GetComponent<RectTransform>(), 2, 2);
            controls.Add(button);
            return button;
        }
        var prev = Add("<", () => { if (picker.CanBrowse) picker.Step(-1); });
        var next = Add(">", () => { if (picker.CanBrowse) picker.Step(1); });
        var apply = Add(setting.ApplyLabel.Value, () => { if (picker.CanApply) picker.Apply(); });
        Widgets.Left(prev.GetComponent<RectTransform>(), 92, 36);
        Widgets.Right(next.GetComponent<RectTransform>(), 184, 36);
        Widgets.Right(apply.GetComponent<RectTransform>(), 92, 84);
        redraw.Add(() =>
        {
            value.text = picker.Display;
            prev.interactable = next.interactable = picker.CanBrowse;
            apply.interactable = picker.CanApply;
        });
    }

    private void Refresh()
    {
        foreach (var draw in redraw) draw();
        // Avoid rewriting native Navigation structs on every live status poll.
        int count = 0;
        bool wasEmpty = navigation.Count == 0;
        bool changed = false;
        foreach (var control in controls)
        {
            if (!control.interactable) continue;
            if (count == navigation.Count) { navigation.Add(control); changed = true; }
            else if (navigation[count] != control) { navigation[count] = control; changed = true; }
            count++;
        }
        if (count < navigation.Count)
        {
            navigation.RemoveRange(count, navigation.Count - count);
            changed = true;
        }
        if (changed)
        {
            Widgets.Navigation(navigation);
            var events = EventSystem.current;
            if (wasEmpty && !pendingFocus && events && events.currentSelectedGameObject == back.gameObject)
                pendingFocus = navigation[0];
        }
        nextRead = Time.unscaledTime + .15f;
    }

    // A category can contain only readouts or settings locked by the host.
    private Selectable FirstAvailable() => controls.FirstOrDefault(c => c.interactable) ?? back;

    internal void UpdateSelection()
    {
        if (!pendingFocus && originalBack == null) return;
        if (confirmation)
        {
            var current = EventSystem.current;
            if (current && !current.alreadySelecting)
            {
                if (pendingFocus || (current.currentSelectedGameObject != cancel.gameObject &&
                    current.currentSelectedGameObject != confirm.gameObject))
                    current.SetSelectedGameObject(cancel.gameObject);
                pendingFocus = null;
            }
            return;
        }
        if (custom != null)
        {
            custom.Tick();
            if (custom == null) return;
        }
        if (custom != null && !pendingFocus)
        {
            var current = EventSystem.current;
            if (current && !current.alreadySelecting && (!current.currentSelectedGameObject ||
                !current.currentSelectedGameObject.activeInHierarchy ||
                controls.Any(c => c && c.gameObject == current.currentSelectedGameObject && !c.interactable)))
                pendingFocus = controls.FirstOrDefault(c => c && c.interactable && c.gameObject.activeInHierarchy) ?? back;
            else return;
        }
        // A host can hide the current category while a guest is viewing it.
        if (path.Count > 0 && Time.unscaledTime >= nextRead && path.Any(step => !step.Link.Visible))
        {
            do Back(); while (path.Any(step => !step.Link.Visible));
        }
        // Scans and asynchronous loads can finish without a click.
        if (page?.Live == true && Time.unscaledTime >= nextRead)
        {
            if (shown.SequenceEqual(page.Items.Where(item => item.Visible))) Refresh();
            else UpdateLanguage(font);
        }
        var events = EventSystem.current;
        if (!events || events.alreadySelecting) return;
        if (!pendingFocus)
        {
            var selected = events.currentSelectedGameObject;
            if (selected && selected.activeInHierarchy)
            {
                int index = controls.FindIndex(c => c.gameObject == selected);
                if (index < 0 || controls[index].interactable) return;
                // After Apply, return to the arrows rather than jumping to Reset.
                for (int i = index - 1; i >= 0; i--)
                    if (controls[i].interactable) { pendingFocus = controls[i]; break; }
            }
        }
        var input = RewiredHelpers.singleton;
        if (input && input.IsUsingController())
            events.SetSelectedGameObject((pendingFocus && pendingFocus.interactable
                ? pendingFocus : FirstAvailable()).gameObject);
        else if (pendingFocus)
            events.SetSelectedGameObject(null);
        pendingFocus = null;
    }

    private void ClearRows()
    {
        pendingFocus = null;
        shown.Clear();
        controls.Clear();
        navigation.Clear();
        redraw.Clear();
        var content = scroll.content;
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var child = content.GetChild(i);
            child.gameObject.SetActive(false);
            child.SetParent(screen.transform, false);
            Object.Destroy(child.gameObject);
        }
    }

    private void ReleaseCustom()
    {
        var old = custom;
        custom = null;
        var root = customRoot;
        customRoot = null;
        if (root) root.gameObject.SetActive(false);
        try { old?.Dispose(); }
        catch (Exception e) { Plugin.Report(e); }
        if (root) Object.Destroy(root.gameObject);
    }

    internal void Close()
    {
        if (originalBack == null) return;
        Dismiss();
        if (back) back.onClick = originalBack;
        originalBack = null;
        ReleaseCustom();
        if (screen) screen.SetActive(false);
        if (banner) banner.SetActive(bannerVisible);
        if (container) container.SetActive(containerVisible);
        pendingFocus = null;
        path.Clear();
        var closed = page;
        page = null;
        mod = null;
        closed?.Cancel();
    }

    public void Dispose()
    {
        Close();
        if (entry)
        {
            entry.gameObject.SetActive(false);
            Object.Destroy(entry.gameObject);
        }
        if (screen)
        {
            screen.SetActive(false);
            Object.Destroy(screen);
        }
        screen = null;
    }
}
