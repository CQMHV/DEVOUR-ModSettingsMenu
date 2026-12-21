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
Console.WriteLine($"PASS: {checks} menu checks");
