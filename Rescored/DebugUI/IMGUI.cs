using UnityEngine;

namespace Rescored.DebugUI
{
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    internal class IMGUI : MonoBehaviour
    {
        // Window.
        private int windowID;
        private Rect windowRect = new Rect(10, 10, 200, 150);
        public static float windowWidth = 300;

        // Fields.
        private static string bankName = "LaytheDescent";
        private static string stateGroup = "Gameplay_state";
        private static string state = "Flight";
        private static string eventString = "enter_Flight";
        private static string rtpc = "RTPC_Laythe_airspeed_mps";
        private static string rtpcValue = "500";
        public static bool show = false;

        private static string windowTitle;

        private Rescored Rescored => Rescored.Instance;

        protected void Awake()
        {
            DontDestroyOnLoad(gameObject);
            windowID = GUIUtility.GetControlID(FocusType.Passive);
            windowRect = new Rect(10, 10, windowWidth, 150);
            windowTitle = $"{Meta.name} {Meta.Version} Debug Menu";
        }

        protected void Update()
        {
            if (Input.GetKeyDown(KeyCode.F) && Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftAlt))
                show = !show;
        }

        protected void OnGUI()
        {
            if (!show)
                return;

            windowRect = GUILayout.Window(windowID, windowRect, WindowFunction, windowTitle, GUILayout.Height(0), GUILayout.Width(windowWidth));
        }

        private void Separator()
        {
            GUILayout.Label("----");
        }

        private void WindowFunction(int windowID)
        {
            // Bank name.
            GUILayout.BeginHorizontal();
            GUILayout.Label("Bank:");
            bankName = GUILayout.TextField(bankName);
            GUILayout.EndHorizontal();

            // Button to load the bank.
            if (GUILayout.Button("Load Bank"))
                Rescored.Instance.wwise.LoadBank(bankName);

            // Button to unload the bank.
            if (GUILayout.Button("Unload Bank"))
                Rescored.Instance.wwise.UnloadBank(bankName);

            Separator();

            // Event name.
            GUILayout.BeginHorizontal();
            GUILayout.Label("Event:");
            eventString = GUILayout.TextField(eventString);
            GUILayout.EndHorizontal();

            // Button to post the event.
            if (GUILayout.Button("Post Event"))
                Rescored.Instance.wwise.PostEvent(eventString);

            Separator();

            // State group
            GUILayout.BeginHorizontal();
            GUILayout.Label("State Group:");
            stateGroup = GUILayout.TextField(stateGroup);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("State:");
            state = GUILayout.TextField(state);
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Apply State"))
                Rescored.Instance.wwise.SetState(stateGroup, state);

            Separator();

            // RTPC name.
            GUILayout.BeginHorizontal();
            GUILayout.Label("RTPC Name:");
            rtpc = GUILayout.TextField(rtpc);
            GUILayout.EndHorizontal();

            // RTPC value.
            GUILayout.BeginHorizontal();
            GUILayout.Label("RTPC Value:");
            rtpcValue = GUILayout.TextField(rtpcValue);
            GUILayout.EndHorizontal();

            // Button to post the RTPC value.
            if (GUILayout.Button("Post RTPC"))
            {
                if (float.TryParse(rtpcValue, out float value))
                {
                    AkSoundEngine.SetRTPCValue(rtpc, value);
                }
                else
                {
                    UnityEngine.Debug.LogWarning("Invalid RTPC value: " + rtpc);
                }
            }

            Separator();

            GUILayout.Label("Last Posted Flight State: " + Rescored.wwise.flight.LastPosted);
            GUILayout.Label("Last Posted Atmo State: " + Rescored.wwise.atmo.LastPosted);
            GUILayout.Label("Last Posted SOI: " + Rescored.wwise.soi.LastPosted);
            GUILayout.Label("Last Posted Scene: " + Rescored.lastSceneLoaded);


            var ctx = Rescored.context;
            if (ctx != null)
            {
                Separator();

                GUILayout.Label("Sit: " + ctx.sit);
                GUILayout.Label("Alt: " + ctx.alt);
                GUILayout.Label("SrfSpd: " + ctx.srfSpeed);
                GUILayout.Label("VrtSpd: " + ctx.verticalSpeed);
                
                if (ctx.orbit != null)
                    GUILayout.Label("Ahead of ap: " + (ctx.orbit.timeToAp < ctx.orbit.timeToPe));
            }

            GUI.DragWindow(new Rect(0, 0, 10000, 500));
        }
    }
}
