// SPDX-License-Identifier: AGPL-3.0-only
using Devour.ModSettingsMenu;

internal sealed class PickerDouble : ISettingsPicker
{
    internal int Active, Pending, Canceled, Applies, Resets, Scans;
    internal bool Busy, FailCancel;
    public string Display => $"<b>{Pending}</b>";
    public bool CanApply => !Busy && Pending != Active;
    public bool CanBrowse => !Busy;
    public void Step(int direction) => Pending += direction;
    public void Apply() { Active = Pending; Applies++; }
    public void Cancel()
    {
        Canceled++;
        Pending = Active;
        if (FailCancel) throw new InvalidOperationException("Test cancel failed");
    }
    public void Reset() { Pending = Active = 0; Resets++; }
    internal void Scan() { Busy = true; Scans++; }
}
