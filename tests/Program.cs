// SPDX-License-Identifier: AGPL-3.0-only
using Devour.LocalizationAPI;
using Devour.ModSettingsMenu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    checks++;
}
void Reject<T>(Action run, string name) where T : Exception
{
    try { run(); }
    catch (T) { checks++; return; }
    throw new Exception(name);
}
var text = ModLocalizer.LoadFor(typeof(SettingsMenu).Assembly, "Fixture.json");
var title = text["one"];
var label = text["light"];
var manager = LocalizationManager.Instance;
LocalizationManager.Instance = null;
LocalizationApi.Poll();
Check(LocalizationApi.CurrentLanguage == null, "no game language at plugin startup");
LocalizationManager.Instance = manager;
manager.currentLanguageID = 2;
var languages = manager.languages;
manager.languages = [];
LocalizationApi.Poll();
Check(LocalizationApi.CurrentLanguage == null, "wait for language list");
manager.languages = languages;
LocalizationApi.Poll();
Check(title.Value == "一" && LocalizationApi.LanguageFont == manager.Special, "sparse language ID and special font");
int langRevision = LocalizationApi.Revision;
manager.Special = new Font();
LocalizationApi.Poll();
Check(LocalizationApi.Revision == langRevision + 1 && LocalizationApi.LanguageFont == manager.Special, "late font");
LocalizationApi.Poll();
Check(LocalizationApi.Revision == langRevision + 1, "stable language and font");
Reject<ArgumentException>(() => text.Get(""), "empty key");
Reject<ArgumentException>(() => new Steps(0, 1, .3f, 0), "off-grid maximum");
Reject<ArgumentException>(() => new Steps(0, 1, .1f, .15f), "off-grid default");
Reject<ArgumentException>(() => new Steps(0, 1, float.NaN, 0), "NaN step");
Reject<ArgumentException>(() => new Steps(0, 1, 0, 0), "zero step");
Reject<ArgumentException>(() => new Steps(1, 0, .1f, 0), "negative span");
var range = new Steps(-1, 1, .05f, 0);
Check(range.Tick(float.NaN) == 20 && range.Value(-1) == -1 && range.Value(501) == 1, "bounded ticks");
Reject<InvalidOperationException>(() => SettingsMenu.Register("bad", title, _ => { }), "empty mod");
Reject<InvalidOperationException>(() => SettingsMenu.Register("bad", title, m => m.AddPage(title)), "empty page");
void BadChoice(IReadOnlyList<LocalizedText> choices, int initial = 0) =>
    SettingsMenu.Register("bad", title, m => m.AddPage(label).AddChoice(label, choices, initial, () => 0, _ => { }));
Reject<ArgumentNullException>(() => BadChoice(null), "null choices");
Reject<ArgumentException>(() => BadChoice([]), "empty choices");
Reject<ArgumentException>(() => BadChoice([title]), "single choice");
Reject<ArgumentException>(() => BadChoice([title, null]), "null choice");
Reject<ArgumentOutOfRangeException>(() => BadChoice([title, label], -1), "negative initial index");
Reject<ArgumentOutOfRangeException>(() => BadChoice([title, label], 2), "high initial index");
var testPage = new PageBuilder(title);
var picker = new PickerDouble();
Reject<ArgumentNullException>(() => testPage.AddPicker(null, title, picker), "null picker title");
Reject<ArgumentNullException>(() => testPage.AddPicker(title, null, picker), "null apply caption");
Reject<ArgumentNullException>(() => testPage.AddPicker(title, label, null), "null picker");
Reject<ArgumentNullException>(() => testPage.AddAction(null, picker.Scan, () => "", () => true), "null action title");
Reject<ArgumentNullException>(() => testPage.AddAction(title, null, () => "", () => true), "null action");
Reject<ArgumentNullException>(() => testPage.AddAction(title, picker.Scan, null, () => true), "null status");
Reject<ArgumentNullException>(() => testPage.AddAction(title, picker.Scan, () => "", null), "null action predicate");
Reject<ArgumentNullException>(() => testPage.AddChoice(null, [title, label], 0, () => 0, _ => { }), "null caption");
Reject<ArgumentNullException>(() => testPage.AddChoice(title, [title, label], 0, null, _ => { }), "null reader");
Reject<ArgumentNullException>(() => testPage.AddChoice(title, [title, label], 0, () => 0, null), "null writer");
int index = 3, updates = 0;
var choices = new[] { title, label, text["two"], text["blur"] };
testPage.AddChoice(title, choices, 2, () => index, i => { updates++; index = i; });
var general = (ChoiceSetting)testPage.Finish().Items.Single();
choices[3] = label;
Check(general.Display() == text["blur"].Value && updates == 0, "copy labels and read only on display");
general.Advance();
Check(index == 0 && updates == 1, "cycle four choices");
index = -1;
Reject<InvalidOperationException>(() => general.Advance(), "bad negative external index");
index = 4;
Reject<InvalidOperationException>(() => general.Display(), "bad external index");
Check(updates == 1, "invalid read is not written back");
general.Reset();
Check(index == 2 && updates == 2, "reset to a nonzero default");
Check(SettingsMenu.Mods.Count == 0 && SettingsMenu.Revision == 0, "atomic registration");

var livePage = new PageBuilder(title);
var liveChoices = new List<string> { "A", "B" };
int liveIndex = 1;
livePage.AddDynamicChoice(title, () => liveChoices.Count, i => liveChoices[i], 0,
    () => liveIndex, i => liveIndex = i);
var liveChoice = (ChoiceSetting)livePage.Finish().Items.Single();
liveChoices.Add("C");
liveChoice.Advance();
Check(liveChoice.Display() == "C", "dynamic options added after registration");
liveChoice.Advance();
Check(liveIndex == 0, "dynamic choice wraps");
Reject<ArgumentOutOfRangeException>(() => livePage.AddDynamicChoice(title, () => 0, _ => "", 0,
    () => 0, _ => { }), "empty dynamic list");
using var host = new MenuHost();
Templates scene = new Horror.Menu();
Object.Scene = scene;
host.Tick();
Check(!scene.options.transform.Find("Mod Settings"), "no entry without mods");
float brightness = 1;
bool flag = false, other = true;
int writes = 0, quality = 1, qualityWrites = 0;
bool fail = false, locked = false, visible = true;
void Configure(ModBuilder mod)
{
    var light = mod.AddPage(label);
    light.AddSlider(text["brightness"], .1f, 5, .1f, 1,
        () => brightness, x => { writes++; brightness = x; }, text["unit"]);
    light.ConfigureLast(null, () => !locked, title);
    light.AddChoice(text["quality"], [text["low"], text["medium"], text["high"]], 1,
        () => quality, i => { qualityWrites++; quality = i; });
    light.ConfigureLast(() => visible, () => !locked, title);
    mod.AddPage(text["effects"]).AddToggle(text["blur"], false,
        () => flag, value =>
        {
            if (fail) throw new InvalidOperationException("Test setter failed");
            flag = value;
        });
}
using var first = SettingsMenu.Register("one", title, Configure);
Reject<InvalidOperationException>(() => SettingsMenu.Register("ONE", title, Configure), "duplicate id");
using var second = SettingsMenu.Register("two", text["two"], m =>
{
    var page = m.AddPage(label);
    page.AddPicker(label, text["high"], picker);
    page.AddAction(text["quality"], picker.Scan, () => picker.Busy ? "busy" : "done", () => !picker.Busy);
    page.AddToggle(title, true, () => other, v => other = v);
});

Transform Root() => scene.options.transform;
Transform Container() => Root().Find("Container");
Transform Banner() => Root().Find("Banner");
Transform Screen() => Root().Find("Mod Settings");
Transform Content() => Screen().Find("Scroll View/Viewport/Content");
Transform At(int i) => Content().GetChild(i);
Transform WholeMod() => Content().Children.SingleOrDefault(c => c.gameObject.name == SettingsMenu.Text.Get("menu.resetAll"));
Button Entry() => Container().GetChild(2).GetComponent<Button>();
string Header() => Screen().Find("Header/Text").GetComponent<Text>().text;
void Click(Button button)
{
    Check(button.gameObject.activeInHierarchy, "click requires active " + button.gameObject.name);
    button.onClick.Invoke();
    host.Tick();
}
void Link(int index) => Click(At(index).GetComponent<Button>());
void Back() => Click(scene.back);
Transform Prompt() => Root().Find("Reset confirmation/Confirm Modal/Background");
Button Answer(bool yes) => Prompt().Find(yes ? "Buttons/Yes Button" : "Buttons/No Button").GetComponent<Button>();

foreach (bool inGame in new[] { false, true })
{
    if (inGame)
    {
        scene.Alive = false;
        Time.unscaledTime += 1;
        scene = new GameUI();
        Object.Scene = scene;
    }
    LocalizationManager.Instance.currentLanguageID = inGame ? 2 : 0;
    LocalizationApi.Poll();
    scene.options.interactable = false;
    host.Tick();
    Check(!Screen(), "wait for options");
    scene.options.interactable = true;
    for (int t = 0; t < 10; t++) host.Tick();
    var original = scene.back.onClick;
    string menuName = inGame ? "模组设置" : "Mod Settings";
    Check(Container().childCount == 4 && Entry().gameObject.name == menuName, "single native entry");
    Check(!Entry().transform.Find("Text").GetComponent<LocalizationUIText>(), "no native caption override");
    Check(!Screen().gameObject.activeSelf, "initially inactive");
    RewiredHelpers.singleton.Controller = true;
    Click(Entry());
    Check(!Container().gameObject.activeSelf && Banner().gameObject.activeSelf &&
        Header() == menuName && Content().childCount == 2, "directory");
    Check(EventSystem.current.Selected == At(0).gameObject, "first controller selection");
    Check(At(0).GetComponent<Button>().navigation.selectOnDown == At(1).GetComponent<Button>(), "next mod");
    Link(1);
    Check(Content().childCount == 2 && WholeMod() == At(1), "one mod-wide reset after the category list");
    var staleReset = WholeMod().GetComponent<Button>();
    Link(0);
    Check(Content().childCount == 3 && !WholeMod(), "no mod-wide reset in picker category");
    int cancels = picker.Canceled, applies = picker.Applies, scans = picker.Scans, resets = picker.Resets;
    var previous = At(0).Find("<").GetComponent<Button>();
    var next = At(0).Find(">").GetComponent<Button>();
    var save = At(0).Find(text["high"].Value).GetComponent<Button>();
    var restore = At(0).GetChild(0).GetComponent<Button>();
    var name = At(0).Find("Value").GetComponent<Text>();
    var action = At(1).Find("VSync").GetComponent<Button>();
    var status = action.transform.Find("Value").GetComponent<Text>();
    Check(previous.interactable && next.interactable && !save.interactable && action.interactable &&
        name.text == "<b>0</b>" && !name.supportRichText && !name.raycastTarget &&
        name.alignment == TextAnchor.MiddleCenter && status.text == "done", "plain picker and status");
    Check(next.navigation.selectOnDown == restore && restore.navigation.selectOnUp == next,
        "skip unavailable apply in controller navigation");
    save.onClick.Invoke();
    Click(previous);
    Check(picker.Active == 0 && picker.Pending == -1 && picker.Applies == applies &&
        name.text == "<b>-1</b>" && save.interactable && next.navigation.selectOnDown == save,
        "browse backwards without applying");
    Click(next);
    Check(!save.interactable && picker.Pending == 0, "original selection is unchanged");
    Click(next);
    EventSystem.current.SetSelectedGameObject(save.gameObject);
    Click(save);
    Check(picker.Active == 1 && picker.Applies == applies + 1 && !save.interactable &&
        EventSystem.current.Selected == next.gameObject, "one explicit apply and restore controller focus");
    Click(next);
    Click(action);
    Check(!previous.interactable && !next.interactable && !save.interactable && !action.interactable &&
        status.text == "busy" && restore.navigation.selectOnDown == At(2).Find("VSync").GetComponent<Button>(),
        "live busy state, disabled buttons skipped");
    next.onClick.Invoke();
    save.onClick.Invoke();
    action.onClick.Invoke();
    Check(picker.Active == 1 && picker.Pending == 2 && picker.Scans == scans + 1 && picker.Applies == applies + 1,
        "no edits or repeat scans while busy");
    picker.Busy = false;
    Time.unscaledTime += .2f;
    host.Tick();
    Check(next.interactable && save.interactable && status.text == "done" && action.interactable,
        "poll for async completion without a click");
    Back();
    Check(picker.Canceled == cancels + 1 && picker.Active == 1 && picker.Pending == 1, "back discards only draft");
    restore.onClick.Invoke();
    action.onClick.Invoke();
    Check(picker.Resets == resets && picker.Scans == scans + 1, "ignore stale row callbacks");
    Link(0);
    Click(At(0).Find(">").GetComponent<Button>());
    manager.currentLanguageID = inGame ? 0 : 2;
    LocalizationApi.Poll();
    host.Tick();
    Check(At(0).Find(text["high"].Value).GetComponent<Button>().interactable &&
        picker.Canceled == cancels + 1 && picker.Pending == 2 && picker.Active == 1, "translation preserves draft");
    manager.currentLanguageID = inGame ? 2 : 0;
    LocalizationApi.Poll();
    host.Tick();
    Click(At(0).GetChild(0).GetComponent<Button>());
    Check(picker.Active == 0 && picker.Pending == 0 && picker.Resets == resets + 1, "one reset");
    Click(At(0).Find(">").GetComponent<Button>());
    staleReset.onClick.Invoke();
    Check(picker.Pending == 1 && picker.Resets == resets + 1, "old category list cannot reset an open page");
    Back();
    Check(picker.Pending == 0 && picker.Resets == resets + 1, "leaving the picker cancels the draft only");
    Click(WholeMod().GetComponent<Button>());
    Click(Answer(true));
    Check(picker.Pending == 0 && picker.Resets == resets + 2 && picker.Scans == scans + 1,
        "mod reset includes pickers and never invokes commands");
    Link(0);
    Click(At(0).Find(">").GetComponent<Button>());
    scene.options.interactable = false;
    host.Tick();
    Check(picker.Canceled == cancels + 3 && picker.Pending == 0 && scene.back.onClick == original,
        "external close cancels unsaved picker");
    scene.options.interactable = true;
    host.Tick();
    Click(Entry());
    Link(1);
    Link(0);
    picker.FailCancel = true;
    Back();
    picker.FailCancel = false;
    Check(Plugin.Errors.Single().Message == "Test cancel failed" && Header() == text["two"].Value,
        "failed cancellation is reported and does not block navigation");
    Plugin.Errors.Clear();
    Back();
    Check(EventSystem.current.Selected == At(1).gameObject, "restore directory focus");
    Link(0);
    Check(Header() == title.Value && Content().childCount == 3 && WholeMod() == At(2) &&
        EventSystem.current.Selected == At(0).gameObject, "category list focuses first page, reset last");
    int before = writes, choiceBefore = qualityWrites;
    Link(0);
    Check(Header() == label.Value && !Banner().gameObject.activeSelf && !WholeMod(), "detail");
    var slider = At(0).Find("Master Volume/Slider").GetComponent<Slider>();
    var reset = At(0).GetChild(0).GetComponent<Button>();
    var value = At(0).Find("Value").GetComponent<Text>();
    Check(slider.Tick == 9 && slider.maxValue == 49 && slider.wholeNumbers && writes == before,
        "reading settings must not write");
    Check(slider.navigation.selectOnDown == reset && reset.navigation.selectOnUp == slider, "reset accessible");
    slider.onValueChanged.Invoke(24);
    Check(value.text == "2.5x" && brightness == 2.5f && writes == before + 1, "one edit");
    Click(reset);
    Check(brightness == 1 && value.text == "1x" && slider.Tick == 9, "single reset");
    slider.onValueChanged.Invoke(49);
    var choice = At(1).Find("VSync").GetComponent<Button>();
    var caption = choice.transform.Find("Text").GetComponent<Text>();
    var displayed = choice.transform.Find("Value").GetComponent<Text>();
    var choiceReset = At(1).GetChild(0).GetComponent<Button>();
    Check(caption.text == text["quality"].Value && displayed.text == text["medium"].Value &&
        qualityWrites == choiceBefore && !displayed.GetComponent<LocalizationTextToggle>(), "passive choice redraw");
    Check(caption.rectTransform.anchorMax.x <= displayed.rectTransform.anchorMin.x &&
        displayed.resizeTextForBestFit && !displayed.raycastTarget, "choice layout and click target");
    Check(reset.navigation.selectOnDown == choice && choice.navigation.selectOnDown == choiceReset &&
        choiceReset.navigation.selectOnUp == choice, "choice controller navigation");
    Click(choice);
    Check(quality == 2 && displayed.text == text["high"].Value && qualityWrites == choiceBefore + 1, "advance choice once");
    Click(choice);
    Check(quality == 0 && displayed.text == text["low"].Value, "choice wraps to first");
    Click(choiceReset);
    Check(quality == 1 && brightness == 5 && displayed.text == text["medium"].Value, "choice reset is isolated");
    locked = true;
    Time.unscaledTime += .3f;
    host.Tick();
    Check(!slider.interactable && !reset.interactable && !choice.interactable && !choiceReset.interactable,
        "live lock includes resets");
    Check(EventSystem.current.Selected == scene.back.gameObject, "all controls locked focuses Back");
    choice.onClick.Invoke();
    slider.onValueChanged.Invoke(5);
    reset.onClick.Invoke();
    Check(quality == 1 && brightness == 5, "locked callback cannot write");
    visible = false;
    Time.unscaledTime += .3f;
    host.Tick();
    Check(Content().childCount == 1 && !WholeMod(), "conditional row removed");
    visible = true;
    locked = false;
    Time.unscaledTime += .3f;
    host.Tick();
    Check(Content().childCount == 2 && At(1).Find("VSync").GetComponent<Button>().interactable &&
        EventSystem.current.Selected == At(0).Find("Master Volume/Slider").gameObject,
        "conditional row restored");
    Click(At(1).Find("VSync").GetComponent<Button>());
    Back();
    Link(1);
    var toggle = At(0).Find("VSync").GetComponent<Button>();
    var state = toggle.transform.Find("Value").GetComponent<Text>();
    Check(!state.GetComponent<LocalizationTextToggle>(), "toggle owns caption");
    Click(toggle);
    Check(flag && state.text == (inGame ? "开" : "On"), "toggle");
    Check(Content().childCount == 1 && !WholeMod(), "no mod-wide reset beneath toggle");
    Back();
    Check(EventSystem.current.Selected == At(1).gameObject, "category focus");
    Click(WholeMod().GetComponent<Button>());
    Check(flag && EventSystem.current.Selected == Answer(false).gameObject &&
        Prompt().Find("Text").GetComponent<Text>().text.Contains(title.Value), "cancel focused, named mod, no immediate reset");
    Back();
    Check(flag && !Prompt() && EventSystem.current.Selected == WholeMod().gameObject, "back cancels and restores focus");
    Click(WholeMod().GetComponent<Button>());
    Click(Answer(false));
    Check(flag && !Prompt(), "explicit cancel");
    Click(WholeMod().GetComponent<Button>());
    Click(Answer(true));
    Check(!flag && brightness == 1 && quality == 1 && other, "mod-only reset");
    Link(1);
    Check(At(0).Find("VSync/Value").GetComponent<Text>().text == (inGame ? "关" : "Off"), "reopened page reflects reset");
    Back();
    Back();
    Back();
    Check(scene.back.onClick == original && scene.BackClicks == 0 && Container().gameObject.activeSelf &&
        EventSystem.current.Selected == Entry().gameObject, "return to options");
    Check(scene.VideoClicks == 0 && scene.VolumeEdits == 0 && scene.VsyncEdits == 0, "no native edits");
    Click(scene.video);
    scene.masterVolumeSlider.onValueChanged.Invoke(1);
    Click(scene.vsyncButton);
    Back();
    Check(scene.VideoClicks == 1 && scene.VolumeEdits == 1 && scene.VsyncEdits == 1 && scene.BackClicks == 1,
        "native actions still wired");

    RewiredHelpers.singleton.Controller = false;
    Click(Entry());
    Check(EventSystem.current.Selected == null, "mouse selection");
    RewiredHelpers.singleton.Controller = true;
    host.Tick();
    Check(EventSystem.current.Selected == At(0).gameObject, "switch to controller while open");
    EventSystem.current.SetSelectedGameObject(At(1).gameObject);
    host.Tick();
    Check(EventSystem.current.Selected == At(1).gameObject, "retain active selection");
    RewiredHelpers.singleton.Controller = false;
    Link(0);
    Link(1);
    scene.options.alpha = 0;
    host.Tick();
    Check(!Screen().gameObject.activeSelf && Banner().gameObject.activeSelf && Container().gameObject.activeSelf &&
        scene.back.onClick == original, "external closure");
    scene.options.alpha = 1;
    Click(Entry());
    Link(0);
    Link(1);
    fail = true;
    Click(At(0).Find("VSync").GetComponent<Button>());
    fail = false;
    Check(Plugin.Errors.Single().Message == "Test setter failed" && scene.back.onClick == original &&
        Container().gameObject.activeSelf, "failed setter leaves options usable");
    Plugin.Errors.Clear();
    Click(Entry());
    Link(0);
    Link(0);
    var scroll = Screen().Find("Scroll View").GetComponent<ScrollRect>();
    scroll.verticalNormalizedPosition = .42f;
    RewiredHelpers.singleton.Controller = true;
    Click(At(1).Find("VSync").GetComponent<Button>());
    EventSystem.current.SetSelectedGameObject(At(1).Find("VSync").gameObject);
    int previousWrites = writes, previousChoiceWrites = qualityWrites;
    LocalizationManager.Instance.currentLanguageID = inGame ? 0 : 2;
    LocalizationApi.Poll();
    host.Tick();
    Check(scene.back.onClick != original && Entry().gameObject.name != menuName, "language change");
    Check(Header() == (inGame ? "Light" : "光照") && At(0).gameObject.name == (inGame ? "Brightness" : "亮度") &&
        scroll.verticalNormalizedPosition == .42f && previousWrites == writes, "keep current page and scroll without edits");
    Check(Screen().Find("Header/Text").GetComponent<Text>().font == LocalizationApi.LanguageFont, "updated heading font");
    var translated = At(1).Find("VSync");
    Check(translated.Find("Value").GetComponent<Text>().text == (inGame ? "High" : "高") &&
        translated.Find("Text").GetComponent<Text>().text == (inGame ? "Quality" : "质量") &&
        EventSystem.current.Selected == translated.gameObject && qualityWrites == previousChoiceWrites &&
        quality == 2, "keep choice and controller focus on language change without writing");
    Click(At(1).GetChild(0).GetComponent<Button>());
    RewiredHelpers.singleton.Controller = false;
    Back();
    Back();
    Back();
    Check(scene.back.onClick == original && Container().childCount == 4, "return after language change");
}
Click(Entry());
var stale = At(0).GetComponent<Button>();
second.Dispose();
host.Tick();
stale.onClick.Invoke();
Check(!Screen().gameObject.activeSelf && Container().childCount == 4, "no action after rebuild");
Click(Entry());
Check(Content().childCount == 1, "removing one mod");
first.Dispose();
int revision = SettingsMenu.Revision;
first.Dispose();
host.Tick();
Check(revision == SettingsMenu.Revision && Container().childCount == 3 && !Screen() &&
    Container().gameObject.activeSelf && SettingsMenu.Mods.Count == 0, "last unregister cleans up");
liveChoices[0] = "自定义";
int selectedPreset = 1, presetWrites = 0;
using (SettingsMenu.Register("dropdown", title, builder =>
    builder.AddPage(title).AddDynamicChoice(label, () => liveChoices.Count, i => liveChoices[i], 0,
        () => selectedPreset, i => { selectedPreset = i; presetWrites++; })))
{
    host.Tick();
    Click(Entry());
    Link(0);
    Link(0);
    var dropdown = At(0).Find("Antialiasing").GetComponent<Dropdown>();
    Check(dropdown.options.Count == 3 && dropdown.captionText.text == "B" && presetWrites == 0, "native dropdown initial value");
    var popup = dropdown.template.GetComponent<ScrollRect>();
    Check(dropdown.options[0].text == "自定义" && popup.content.anchoredPosition.y == 0, "first option at top");
    Check(popup.scrollSensitivity == 24 && dropdown.template.sizeDelta == new Vector2(-80, 172), "seven rows with one-row wheel sensitivity");
    Check(scene.antialiasingDropdown.template.GetComponent<ScrollRect>().scrollSensitivity == 1 &&
        scene.antialiasingDropdown.template.sizeDelta.y == 150, "leave native dropdown unchanged");
    dropdown.m_Dropdown = new GameObject("List");
    Back();
    Check(!dropdown.m_Dropdown && dropdown.gameObject.activeInHierarchy && presetWrites == 0, "back only dismisses popup");
    dropdown.onValueChanged.Invoke(2);
    Check(selectedPreset == 2 && dropdown.captionText.text == "C" && presetWrites == 1 &&
        scene.GraphicsChanges == 0, "direct choice never changes antialiasing");
    liveChoices[2] = "New";
    dropdown.onValueChanged.Invoke(1);
    Check(presetWrites == 1 && dropdown.captionText.text == "New", "stale list is refreshed without writing");
    Click(At(0).GetChild(0).GetComponent<Button>());
    Check(selectedPreset == 0 && dropdown.captionText.text == "自定义" && presetWrites == 2, "reset dropdown");
    liveChoices.AddRange(Enumerable.Range(1, 50).Select(i => $"Preset {i}"));
    Time.unscaledTime += .3f;
    host.Tick();
    Check(dropdown.options.Count == 53 && presetWrites == 2, "list expands after rescan");
    dropdown.onValueChanged.Invoke(52);
    Check(selectedPreset == 52 && dropdown.captionText.text == "Preset 50" && presetWrites == 3, "direct selection at end of list");
    liveChoices.RemoveRange(3, 50);
    selectedPreset = 0;
    Time.unscaledTime += .3f;
    host.Tick();
    Check(dropdown.options.Count == 3 && dropdown.captionText.text == "自定义" && presetWrites == 3, "list shrinks without another write");
    Back();
    Back();
    Back();
}
int profileResets = 0;
string profileName = "Custom";
using (SettingsMenu.Register("profile", title, builder =>
    builder.AddPage(label).AddResetAction(label, () => profileName, () => profileResets++)))
{
    host.Tick();
    Click(Entry());
    Link(0);
    Link(0);
    var resetProfile = At(0).Find("VSync").GetComponent<Button>();
    Click(resetProfile);
    Check(profileResets == 0 && Prompt().Find("Text").GetComponent<Text>().text.Contains("Custom"), "named profile confirmation");
    var oldYes = Answer(true).onClick;
    Back();
    Click(resetProfile);
    oldYes.Invoke();
    Check(profileResets == 0 && Prompt(), "stale confirm ignored");
    profileName = "Other";
    Click(Answer(true));
    Check(profileResets == 0, "changed target not reset");
    Click(resetProfile);
    var yes = Answer(true);
    Click(yes);
    yes.onClick.Invoke();
    Check(profileResets == 1 && !Prompt(), "one confirmed reset");
    Click(resetProfile);
    scene.options.interactable = false;
    host.Tick();
    Check(!Prompt() && profileResets == 1, "external close discards confirmation");
    scene.options.interactable = true;
}
bool showChild = true, childValue = false;
using (SettingsMenu.Register("nested", title, builder =>
    builder.AddPage(title).AddSubpage(label, child =>
        child.AddToggle(label, false, () => childValue, v => childValue = v), () => showChild)))
{
    host.Tick();
    Click(Entry());
    Link(0);
    Link(0);
    Link(0);
    Check(Header() == label.Value && !WholeMod() && Content().childCount == 1, "open child");
    Click(At(0).Find("VSync").GetComponent<Button>());
    Back();
    Check(Header() == title.Value && childValue && !WholeMod(), "parent category has no mod-wide reset");
    Back();
    Click(WholeMod().GetComponent<Button>());
    Click(Answer(true));
    Check(!childValue, "recursive reset");
    Link(0);
    Link(0);
    showChild = false;
    Time.unscaledTime += .3f;
    host.Tick();
    Check(Header() == title.Value && Content().childCount == 0 && !WholeMod(), "closed hidden category");
    Back();
    Back();
    Back();
}
host.Tick();
using (SettingsMenu.Register("one", title, Configure))
{
    host.Tick();
    var oldBack = scene.back.onClick;
    Click(Entry());
    host.Dispose();
    Check(scene.back.onClick == oldBack && !Screen() && Container().childCount == 3, "unload");
}
host.Tick();
var visits = new List<TestPage>();
int customResets = 0;
using (SettingsMenu.Register("custom", title, builder => builder.AddCustomPage(label, () =>
{
    var visit = new TestPage();
    visits.Add(visit);
    return visit;
}, () => customResets++)))
{
    host.Tick();
    Click(Entry());
    Link(0);
    Check(visits.Count == 0, "lazy page");
    Click(WholeMod().GetComponent<Button>());
    Click(Answer(true));
    Check(customResets == 1 && visits.Count == 0, "reset without opening");
    Link(0);
    var visit = visits.Single();
    Check(visit.Ticks > 0 && visit.Button.gameObject.activeInHierarchy, "custom open and tick");
    Click(visit.Button);
    Check(visit.Clicks == 1, "custom native button");
    Back();
    visit.Button.onClick.Invoke();
    Check(visit.Closed == 1 && visit.Clicks == 1 && Content().childCount == 2 && WholeMod() == At(1),
        "close guards stale actions");
    Link(0);
    Check(visits.Count == 2, "fresh instance on revisit");
    manager.currentLanguageID = manager.currentLanguageID == 0 ? 2 : 0;
    LocalizationApi.Poll();
    host.Tick();
    Check(visits.Count == 3 && visits[1].Closed == 1 && visits[2].Ticks > 0, "language rebuild");
    visits[2].Return();
    host.Tick();
    Check(visits[2].Closed == 1 && Content().childCount == 2 && WholeMod() == At(1), "custom back route");
    Link(0);
}
host.Tick();
Check(visits.Last().Closed == 1, "unregister closes page");
string statusText = "20 m";
bool showReadout = true;
RewiredHelpers.singleton.Controller = true;
using (SettingsMenu.Register("limits", title, m => m.AddPage(title).AddReadout(label, () => statusText, () => showReadout)))
{
    host.Tick();
    Click(Entry());
    Link(0);
    Link(0);
    Check(At(0).Find("Value").GetComponent<Text>().text == "20 m" &&
        EventSystem.current.Selected == scene.back.gameObject && !WholeMod(), "readout alone focuses Back");
    statusText = "15 m";
    Time.unscaledTime += .2f;
    host.Tick();
    Check(At(0).Find("Value").GetComponent<Text>().text == "15 m", "readout updates live");
    showReadout = false;
    Time.unscaledTime += .2f;
    host.Tick();
    Check(Content().childCount == 0 && EventSystem.current.Selected == scene.back.gameObject, "empty page keeps Back available");
    RewiredHelpers.singleton.Controller = false;
}
host.Tick();
var red = new Rgb(255, 48, 48);
Check(Rgb.TryParse(" #ff3030 ", out var pasted) && pasted == red && pasted.ToString() == "#FF3030", "paste");
Check(Rgb.TryParse("000000", out var black) && black == default &&
    Rgb.TryParse("#FFFFFF", out var white) && white == new Rgb(255, 255, 255), "black and white");
foreach (string bad in new[] { null, "", "ABC", "##12345", "FF FF FF", "#ABCDEF00", "#BADHEX", "-00001", "F0000\0" })
    Check(!Rgb.TryParse(bad, out _), "invalid hex " + bad);
Reject<ArgumentNullException>(() => testPage.AddColor(null, red, () => red, _ => { }), "color label");
Reject<ArgumentNullException>(() => testPage.AddColor(title, red, null, _ => { }), "color reader");
Reject<ArgumentNullException>(() => testPage.AddColor(title, red, () => red, null), "color writer");
Reject<ArgumentOutOfRangeException>(() => testPage.AddColor(title, red, () => red, _ => { }, 0), "no preview");
int saves = 0;
var saved = new Rgb(1, 2, 3);
using (SettingsMenu.Register("colors", title, builder => builder.AddPage(label).AddSubpage(title, page =>
    page.AddColor(label, red, () => saved, value => { saves++; saved = value; }, ColorSample.Outline | ColorSample.Marker))))
{
    host.Tick();
    Click(Entry());
    Link(0);
    Link(0);
    Link(0);
    Link(0);
    Transform Panel() => Screen().Find("Custom page/Color");
    InputField Hex() => Panel().Find("Hex").GetComponent<InputField>();
    Button Command(string key) => Panel().Find(SettingsMenu.Text.Get(key)).GetComponent<Button>();
    Slider[] Channels() => Panel().Children.Where(c => c.gameObject.name == "Master Volume")
        .Select(c => c.Find("Slider").GetComponent<Slider>()).ToArray();
    Check(Hex().text == "#010203" && Channels().Select(s => s.Tick).SequenceEqual([1f, 2f, 3f]), "current values");
    Click(Panel().Find("#FFFFFF").GetComponent<Button>());
    Check(Hex().text == "#FFFFFF" && saves == 0, "palette draft");
    var channels = Channels();
    int volumeBefore = scene.VolumeEdits;
    channels[0].onValueChanged.Invoke(0);
    channels[1].onValueChanged.Invoke(16);
    Check(Hex().text == "#0010FF" && saves == 0 && scene.VolumeEdits == volumeBefore, "slider draft");
    var hex = Hex();
    var map = RewiredHelpers.singleton.keyboardMap;
    hex.text = "#ff3030";
    hex.isFocused = true;
    EventSystem.current.SetSelectedGameObject(hex.gameObject);
    host.Tick();
    Check(!map.enabled && Channels().Select(s => s.Tick).SequenceEqual([255f, 48f, 48f]) &&
        Panel().Find("Sample/Marker").GetComponent<Image>().color == Panel().Find("Sample/Outline").GetComponent<Image>().color,
        "input focus, values and samples");
    hex.text = "#FF";
    host.Tick();
    Check(!Command("color.apply").interactable && Channels()[1].Tick == 48, "incomplete text retains preview");
    Check(Command("color.cancel").navigation.selectOnDown != Command("color.apply"), "skip disabled apply");
    Command("color.apply").onClick.Invoke();
    Check(saves == 0, "invalid apply");
    manager.currentLanguageID = manager.currentLanguageID == 0 ? 2 : 0;
    LocalizationApi.Poll();
    host.Tick();
    Check(map.enabled && !hex.isFocused && Hex().text == "#FF" && !Command("color.apply").interactable &&
        Channels()[1].Tick == 48, "translation keeps invalid text and last valid color");
    Click(Command("menu.reset"));
    Check(Hex().text == "#FF3030" && saves == 0, "reset previews only");
    Check(Command("color.cancel").navigation.selectOnDown == Command("color.apply"), "restore navigation after reset");
    Click(Command("color.cancel"));
    channels[0].onValueChanged.Invoke(11);
    Check(saves == 0 && At(0).gameObject.name.EndsWith("#010203"), "cancel leaves original");
    Link(0);
    Hex().text = "#000001";
    Click(Command("color.apply"));
    Check(saves == 1 && saved == new Rgb(0, 0, 1) && At(0).gameObject.name.EndsWith("#000001"), "explicit apply");
    Link(0);
    Hex().text = "#FFFFFF";
    Hex().isFocused = true;
    host.Tick();
    Back();
    Check(map.enabled && saves == 1, "stock back restores input and cancels");
    Check(Content().childCount == 1 && !WholeMod(), "no mod reset below swatches");
    Back();
    Back();
    Click(WholeMod().GetComponent<Button>());
    Click(Answer(true));
    Link(0);
    Link(0);
    Check(saves == 2 && saved == red && At(0).gameObject.name.EndsWith("#FF3030"), "reset all refreshes swatch");
    Link(0);
    map.enabled = false;
    Hex().isFocused = true;
    host.Tick();
    scene.options.interactable = false;
    host.Tick();
    Check(!map.enabled && saves == 2, "external close preserves already disabled keyboard");
    map.enabled = true;
}
Check(Plugin.Errors.Count == 0, "unexpected errors");
Console.WriteLine($"PASS: {checks} menu checks");

internal sealed class TestPage : ICustomPage
{
    internal Button Button;
    internal int Clicks, Ticks, Closed;
    internal Action Return;
    public void Open(CustomPageContext context)
    {
        Return = context.Back;
        Button = context.AddButton(context.Root, "Preview", () => Clicks++);
    }
    public void Tick() => Ticks++;
    public void Dispose() => Closed++;
}
