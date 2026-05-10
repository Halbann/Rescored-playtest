using System;
using UnityEngine;

namespace Rescored.Checks
{
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    internal class HarmonyChecker : MonoBehaviour
    {
        public static bool harmonyInstalled;

        protected void Awake()
        {
            harmonyInstalled = IsHarmonyInstalled();

            if (!harmonyInstalled)
            {
                Debug.LogError($"[Rescored]: Missing HarmonyKSP. Rescored will not work properly.");
                ShowPopup();
            }
            else
            {
                Debug.Log($"[Rescored]: Found HarmonyKSP.");
            }
        }

        private static bool IsHarmonyInstalled()
        {
            foreach (var ass in AssemblyLoader.loadedAssemblies)
            {
                if (!string.Equals(ass.name, "0Harmony", StringComparison.Ordinal))
                    continue;

                return true;
            }

            return false;
        }

        private void ShowPopup()
        {
            PopupDialog.SpawnPopupDialog(
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new MultiOptionDialog(
                    "HarmonyMissingPopup",
                    $"It appears that <b>HarmonyKSP</b> is either not installed or is installed incorrectly. " +
                        $"<b><color=white>{Meta.name}</b></color> needs HarmonyKSP to work properly. " +
                        $"Please install HarmonyKSP at your earliest convenience.",
                    "Harmony Missing",
                    HighLogic.UISkin,
                    new DialogGUIButton("Download", () => Application.OpenURL(@"https://github.com/KSPModdingLibs/HarmonyKSP/releases/tag/2.2.1.0")),
                    new DialogGUIButton("Dismiss", () => { })
                ),
                false,
                HighLogic.UISkin
            );
        }
    }
}
