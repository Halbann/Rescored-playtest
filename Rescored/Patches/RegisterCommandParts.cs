using System.Collections.Generic;
using HarmonyLib;

namespace Rescored.Patches
{
    // Is this stupid? I think it might be.

    public class CommandPartRegister
    {
        public static HashSet<Part> loadedCommandParts = new HashSet<Part>();
    }

    [HarmonyPatch(typeof(ModuleCommand))]
    class PatchModuleCommand
    {
        [HarmonyPostfix]
        [HarmonyPatch(nameof(ModuleCommand.OnStart))]
        static void PatchOnStart(ModuleCommand __instance)
        {
            CommandPartRegister.loadedCommandParts.Add(__instance.part);
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(ModuleCommand.OnDestroy))]
        static void PatchOnDestroy(ModuleCommand __instance)
        {
            CommandPartRegister.loadedCommandParts.Remove(__instance.part);
        }
    }

    [HarmonyPatch(typeof(KerbalEVA))]
    class PatchKerbalEVA
    {
        [HarmonyPostfix]
        [HarmonyPatch(nameof(KerbalEVA.OnStart))]
        static void PatchOnStart(KerbalEVA __instance)
        {
            CommandPartRegister.loadedCommandParts.Add(__instance.part);
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(KerbalEVA.OnDestroy))]
        static void PatchOnDestroy(KerbalEVA __instance)
        {
            CommandPartRegister.loadedCommandParts.Remove(__instance.part);
        }
    }
}
