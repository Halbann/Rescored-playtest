using System;
using UnityEngine;

namespace Rescored
{
    public class WwiseWrapper : IDisposable
    {
        private readonly GameObject host;

        public EventDrivenStateGroup<FlightState> flight;
        public EventDrivenStateGroup<AtmoState> atmo;
        public EventDrivenStateGroup<SoiState> soi;
        public EventDrivenStateGroup<OrbitSafety> orbitSafety;
        public EventDrivenStateGroup<HasNode> hasNode;
        public EventDrivenStateGroup<NearNode> nearNode;

        public WwiseWrapper(Rescored rescored)
        {
            flight = new EventDrivenStateGroup<FlightState>(this, "Flight_State", "enter_");
            atmo = new EventDrivenStateGroup<AtmoState>(this, "Atmosphere_State", "AT_");
            soi = new EventDrivenStateGroup<SoiState>(this, "SOI_State", "enterSOI_");
            orbitSafety = new EventDrivenStateGroup<OrbitSafety>(this, "Orbit_Safety", "Orbit");
            hasNode = new EventDrivenStateGroup<HasNode>(this, "NodePlaced", "NodePlaced_");
            nearNode = new EventDrivenStateGroup<NearNode>(this, "CloseToNode", "CloseToNode_");

            // Register game object with Wwise.
            AkSoundEngine.RegisterGameObj(host = rescored.gameObject);
        }

        public void Dispose()
        {
            if (AkSoundEngine.IsInitialized())
                AkSoundEngine.UnregisterGameObj(host);
        }

        public void SetState(string stateGroup, string state)
        {
            Debug.Log($"[Rescored]: Setting state: {stateGroup} to {state}");
            AkSoundEngine.SetState(stateGroup, state);
        }

        public void PostEvent(string eventName)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                Debug.LogWarning($"[Rescored]: Attempted to post an empty event name.");
                return;
            }

            Debug.Log($"[Rescored]: Posting event: {eventName} from {host.name}");
            AkSoundEngine.PostEvent(eventName, host);
        }

        public void PostEvent(string eventName, GameScenes scene)
        {
            if (HighLogic.LoadedScene != scene || Rescored.lastSceneLoaded != scene)
                return;

            PostEvent(eventName);
        }

        public void LoadBank(string name)
        {
            Debug.Log($"[Rescored]: Loading bank: {name} from {WwiseBootstrapper.soundbankPath}");
            AkBankManager.LoadBank(name, false, false);
        }

        public void UnloadBank(string name)
        {
            Debug.Log($"[Rescored]: Unloading bank: {name}");
            AkBankManager.UnloadBank(name);
        }
    }
}
