using HarmonyLib;
using UnityEngine.SceneManagement;

namespace Rescored
{
    [HarmonyPatch(typeof(MusicLogic))]
    [Settings(category = "StockMusic")]
    public static class PatchMusicLogic
    {
        public static Setting<bool> noStock = new Setting<bool>(false, (value) => {
            MusicLogic.fetch.audio1.mute = value; // todo: this mutes KSC ambience.
        });

        public static Setting<bool> noFlight = new Setting<bool>(true, null, ResetStockMusic);

        public static Setting<bool> noTheme = false;

        [HarmonyPrefix]
        [HarmonyPatch(nameof(MusicLogic.MenuMusic))]
        static bool MenuMusicPrefix(MusicLogic __instance)
        {
            __instance.menuThemePlayedOnce |= noTheme;

            return !noStock;
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(MusicLogic.FlightSpaceMusic))]
        static bool FlightSpaceMusicPrefix(MusicLogic __instance)
        {
            // Proceed with stock music if stock music is on, stock flight music is on, and there is no rescored music for the current SOI.
            // future: This is probably not a smooth transition. Consider a fadeout if audio1 is playing a clip from the space playlist.
            if (!noStock && !noFlight && Rescored.Instance.context.soi.state == SoiState.None)
                return true;

            // Stop existing music as normal.
            __instance.audio1.Stop();
            __instance.audio2.Stop();

            // Prevent music being resumed if game is currently paused.
            MusicLogic.fetch.audio1PlayingBeforePause = false;
            MusicLogic.fetch.audio2PlayingBeforePause = false;

            // Prevent the original method from being called and playing flight music.
            return false;
        }

        public static void ResetStockMusic()
        {
            // Retrigger music selection.
            MusicLogic.fetch.OnGameSceneChange(HighLogic.LoadedScene);
            MusicLogic.fetch.ResetFlightValues();
            MusicLogic.fetch.StopAllCoroutines(); // ResetFlightValues calls StopCoroutine("PlayFlight") but it doesn't seem to work.
            MusicLogic.fetch.OnSceneLoaded(SceneManager.GetActiveScene(), default);
        }
    }
}