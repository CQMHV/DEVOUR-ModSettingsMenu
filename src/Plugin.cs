// SPDX-License-Identifier: AGPL-3.0-only
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Devour.LocalizationAPI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Devour.ModSettingsMenu;

[BepInPlugin(SettingsMenu.PluginId, "DEVOUR Mod Settings Menu", "1.2.0")]
[BepInDependency(LocalizationApi.PluginId, BepInDependency.DependencyFlags.HardDependency)]
[BepInProcess("DEVOUR.exe")]
public sealed class Plugin : BasePlugin
{
    private static ManualLogSource logger;
    private Driver driver;
    internal static void Report(Exception error) => logger.LogError(error);

    public override void Load()
    {
        logger = Log;
        _ = SettingsMenu.Text;
        driver = AddComponent<Driver>();
    }

    public override bool Unload()
    {
        if (driver)
        {
            driver.enabled = false;
            Object.Destroy(driver);
        }
        return true;
    }
}

public sealed class Driver(IntPtr ptr) : MonoBehaviour(ptr)
{
    private readonly MenuHost host = new();

    private void LateUpdate()
    {
        try { host.Tick(); }
        catch (Exception e)
        {
            Plugin.Report(e);
            host.Dispose();
        }
    }

    private void OnDisable() => host.Dispose();
}
