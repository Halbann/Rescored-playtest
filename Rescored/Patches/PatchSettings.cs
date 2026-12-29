using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HarmonyLib;

namespace Rescored
{
    [HarmonyPatch(typeof(AudioFXSettings), nameof(AudioFXSettings.DrawMiniSettings))]
    class PatchDrawMiniSettings
    {
        // I'm not sure I like this pattern of adding to the mini settings because it's intrusive and piles up, but I also don't like adding to save-settings
        // because I want to be explicit that these are global settings. Adding a toolbar app for settings is obviously bad. Will see what people think.

        static DialogGUIHorizontalLayout AddToggle(List<DialogGUIBase> list, string text, Func<bool> getter, Callback<bool> setter)
        {
            var toggleLabel = new DialogGUILabel(text, 150f);
            var toggle = new DialogGUIToggle(getter, "", setter, 120f);
            var entry = new DialogGUIHorizontalLayout(0f, 18f, 0f, new RectOffset(), TextAnchor.MiddleLeft, toggleLabel, toggle);
            list.Add(entry);

            return entry;
        }

        static void Postfix(ref DialogGUIBase[] __result)
        {
            List<DialogGUIBase> modifiedList = __result.ToList();

            modifiedList.Add(new DialogGUIBox("Music", -1f, 18f, null));

            // Use Window Toggle.

            AddToggle(modifiedList, "Allow Placeholder Music:",  () => Rescored.laytheMusicEverywhere.Pending, b =>
            {
                Rescored.laytheMusicEverywhere.Pending = b;
                if (b) PatchMusicLogic.noFlight.Pending = true;
            });
            
            var spaceToggle = AddToggle(modifiedList, "No Stock Space Music:", () => PatchMusicLogic.noFlight.Pending, b => PatchMusicLogic.noFlight.Pending = b);
            var mainToggle  = AddToggle(modifiedList, "No Main Theme:", () => PatchMusicLogic.noTheme.Pending, b => PatchMusicLogic.noTheme.Pending = b);
            AddToggle(modifiedList, "No Stock Music:", () => PatchMusicLogic.noStock.Pending, b => PatchMusicLogic.noStock.Pending = b);

            // Return.
            spaceToggle.OptionInteractableCondition = () => !PatchMusicLogic.noStock.Pending && !Rescored.laytheMusicEverywhere.Pending;
            mainToggle.OptionInteractableCondition  = () => !PatchMusicLogic.noStock.Pending;

            __result = modifiedList.ToArray();
        }
    }

    [HarmonyPatch(typeof(MiniSettings))]
    [HarmonyPatch(nameof(MiniSettings.Create))]
    class PatchCreateMiniSettings
    {
        static void Postfix() =>
            GlobalSettings.ResetAll();
    }

    [HarmonyPatch(typeof(MiniSettings))]
    [HarmonyPatch(nameof(MiniSettings.ApplySettings))]
    class PatchApplySettings
    {
        static void Postfix()
        {
            // When the user clicks accept or apply on the mini-settings window.

            GlobalSettings.ApplyAll(lazy: true);
            GlobalSettings.Save();
        }
    }

    [HarmonyPatch(typeof(MiniSettings))]
    [HarmonyPatch(nameof(MiniSettings.Dismiss))]
    class Patch
    {
        static void Postfix() =>
            GlobalSettings.ResetAll();
    }
}
