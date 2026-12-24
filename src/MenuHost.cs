// SPDX-License-Identifier: AGPL-3.0-only
using Devour.LocalizationAPI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Devour.ModSettingsMenu;

internal sealed class MenuHost : IDisposable
{
    private Horror.Menu menu;
    private GameUI game;
    private float nextScan;
    private NativeMenu view;
    private int revision, languageRevision;
    private bool failed;

    internal void Tick()
    {
        if (revision != SettingsMenu.Revision)
        {
            Dispose();
            revision = SettingsMenu.Revision;
        }
        if (SettingsMenu.Mods.Count == 0) return;

        if (!game && !menu && Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + .75f;
            game = Object.FindObjectOfType<GameUI>();
            if (!game) menu = Object.FindObjectOfType<Horror.Menu>();
        }
        var options = game ? game.optionsMenuCanvasGroup : menu ? menu.optionsCanvasGroup : null;
        if (view != null && (!view.Options || view.Options != options)) Dispose();
        if (!options || !options.isActiveAndEnabled || !options.interactable ||
            !options.blocksRaycasts || options.alpha < .9f)
        {
            view?.Close();
            failed = false;
            return;
        }
        if (failed) return;
        if (LocalizationApi.CurrentLanguage == null) return;
        if (view != null && languageRevision != LocalizationApi.Revision)
        {
            view.UpdateLanguage(LocalizationApi.LanguageFont);
            languageRevision = LocalizationApi.Revision;
        }
        if (view == null)
        {
            languageRevision = LocalizationApi.Revision;
            view = new NativeMenu(options, LocalizationApi.LanguageFont);
            try
            {
                view.Attach(game ? game.optionsMenuGraphicsSettings : menu.graphicsSettingsButton,
                    game ? game.optionsMenuBack : menu.optionsBackButton,
                    game ? game.graphicsSettingsCanvasGroup : menu.graphicsSettingsCanvasGroup,
                    game ? game.masterVolumeSlider : menu.masterVolumeSlider,
                    game ? game.vsyncButton : menu.vsyncButton,
                    game ? game.antialiasingDropdown : menu.antialiasingDropdown,
                    game ? game.confirmModalCanvasGroup : menu.confirmModalCanvasGroup);
            }
            catch
            {
                failed = true;
                throw;
            }
        }
        view.UpdateSelection();
    }

    public void Dispose()
    {
        var old = view;
        view = null;
        old?.Dispose();
    }
}
