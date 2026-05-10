// Copied from Phantomical/BackgroundResourceProcessing under MIT License. Thanks to Sean Lynch aka Phantomical aka steamroller.
// https://github.com/Phantomical/BackgroundResourceProcessing/tree/main/src/BackgroundResourceProcessing/UI

using KSP.UI.Screens.DebugToolbar;
using UnityEngine;

namespace Rescored.DebugUI
{
    /// <summary>
    /// Registers Rescored into the Alt+F12 debug menu.
    /// Runs once at MainMenu, after DebugScreenSpawner has created the debug screen.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, once: true)]
    internal class MenuScreen : MonoBehaviour
    {
        void Start()
        {
            UnityEngine.Debug.Log("eiufhiuebfoiehfpoe");

            if (!UIManager.Initialize())
            {
                UnityEngine.Debug.LogError(
                    "[Rescored]: Failed to initialize DebugUIManager, skipping debug menu registration"
                );
                return;
            }

            UIManager.BuildWindowPrefab();

            var rescoredScreen = RescoredMainScreenContent.CreatePrefab();
            AddDebugScreen(null, "Rescored", "Rescored", rescoredScreen);

            var wwiseScreen = WwiseScreen.CreatePrefab();
            AddDebugScreen("Rescored", "Rescored_Wwise", "Wwise", wwiseScreen);
        }

        static void AddDebugScreen(string parentName, string name, string text, RectTransform prefab)
        {
            DebugScreenSpawner.Instance.debugScreens.screens.Add(
                new LabelledScreenWrapper()
                {
                    parentName = parentName,
                    name = name,
                    text = text,
                    screen = prefab,
                }
            );
        }

        class LabelledScreenWrapper : AddDebugScreens.ScreenWrapper
        {
            public override string ToString() => name;
        }
    }
}