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
    }
}
