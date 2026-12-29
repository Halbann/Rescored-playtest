using HarmonyLib;
using UnityEngine;

namespace Rescored
{
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    class Patcher : MonoBehaviour
    {
        public void Start()
        {
            if (!Checks.HarmonyChecker.harmonyInstalled)
                return;

            var harmony = new Harmony("Rescored");
            harmony.PatchAll(); // Finds all patches in the assembly.
        }

        // Hot reload: swap the old assembly's patches for the new assembly's.
        private static void OnHotLoad()
        {
            var harmony = new Harmony("Rescored");
            harmony.UnpatchAll(harmony.Id);
            harmony.PatchAll(typeof(Patcher).Assembly);
        }
    }
}
