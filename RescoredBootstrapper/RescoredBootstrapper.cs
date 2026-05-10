// Determine the platform and load the correct Rescored .bin for the current platform.
//
// This is incredibly scuffed, but is currently the least bad solution to making the Wwise Unity Integration package work cross-platform.
// The package depends on #if _WIN, _OSX, _LINUX a lot, which works when you are building a whole game for different platforms, but not for a cross-platform mod.
// We therefore can't reference it (right?), so might as well build it in to our project and make Rescored.dll platform-dependent.
//
// Other options could be to:
// 1. Remove platform-dependent #if checks from the package and rewrite them to be handled at runtime.
// 2. Build the package for each platform and use it via reflection.
// 3. Build the package for each platform and use via a common interface (in a separate dll?) that is bound by reflection at startup.
// 4. Build the package for each patform and use it via external calls to a platform-dependent native dll via dllmap that provides cross-platform bindings (sounds like reflection with extra steps).

// Addon loading code is copied from Capture Tools.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Rescored
{

    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    class RescoredBootstrapper : MonoBehaviour
    {
        private static readonly HashSet<string> loadedAddons = new HashSet<string>();
        private static readonly Dictionary<RuntimePlatform, string> platformExtensions = new Dictionary<RuntimePlatform, string>
        {
            { RuntimePlatform.WindowsPlayer, "win" },
            { RuntimePlatform.OSXPlayer, "mac" },
            { RuntimePlatform.LinuxPlayer, "linux" }
        };

        protected void Awake()
        {
            if (!platformExtensions.TryGetValue(Application.platform, out string platformExtension))
                throw new Exception("[Rescored]: Couldn't find a matching Rescored binary for the current platform. Please report this issue.");

            string filename = string.Join(".", "Rescored", platformExtension, "bin");
            string addonPath = Path.Combine(KSPUtil.ApplicationRootPath, "GameData", "Rescored", "Plugins", filename);
            LoadAddonFromPath(addonPath);
        }

        private static void LoadAddonFromPath(string addonPath)
        {
            try
            {
                string filename = Path.GetFileName(addonPath);
                string addonName = Path.GetFileNameWithoutExtension(addonPath);

                if (AssemblyLoader.loadedAssemblies.Any(a => a.dllName.Equals(addonName, StringComparison.OrdinalIgnoreCase)))
                    throw new Exception($"{filename} already loaded.");

                if (!File.Exists(addonPath))
                    throw new Exception($"{filename} not found.");

                Debug.Log($"[Rescored]: Loading addon {filename}.");

                AssemblyLoader.LoadPlugin(new FileInfo(addonPath), addonPath, null);
                AssemblyLoader.LoadedAssembly addon = AssemblyLoader.loadedAssemblies.FirstOrDefault(p => p.dllName == addonName);

                if (addon == null)
                    throw new Exception($"{filename} failed to load.");
                else
                    Debug.Log($"[Rescored]: Successfully loaded addon {filename}.");

                loadedAddons.Add(addonName);
                addon.Load();

                StartInstantAddons(addon);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Rescored]: Failed to load addon: {e.Message}");
            }
        }

        private static void StartInstantAddons(AssemblyLoader.LoadedAssembly loadedAssembly)
        {
            Type[] types = loadedAssembly.assembly.GetTypes();
            int j = 0;
            for (int num = types.Length; j < num; j++)
            {
                Type type = types[j];
                if (type.IsSubclassOf(typeof(MonoBehaviour)) || !(type != typeof(MonoBehaviour)))
                {
                    KSPAddon[] array = (KSPAddon[])type.GetCustomAttributes(typeof(KSPAddon), inherit: true);
                    if (array.Length != 0)
                    {
                        var methodInfo = typeof(AddonLoader).GetMethod("StartAddon", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        methodInfo.Invoke(AddonLoader.Instance, new object[] { loadedAssembly, type, array[0], KSPAddon.Startup.Instantly });
                    }
                }
            }
        }
    }
}
