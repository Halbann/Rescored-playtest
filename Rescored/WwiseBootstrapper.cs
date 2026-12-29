using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Rescored
{
    // Loads AkSoundEngine in the absence of any pre-existing Wwise assets in the Unity project.
    // Expects init.bnk in GameData/Rescored/PluginData/SoundBanks.

    // todo: investigate loading banks/init from multiple Wwise projects.

    // note: It is probably possible to semi-load Wwise without an initial `init.bnk` with API changes.
    //       but everything in Wwise is setup to expect a single init.bnk and at least one central soundbank location.
    //       If it is possible then we can remove references to Rescored and move this class into WwiseUnityIntegration.

    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    internal class WwiseBootstrapper : MonoBehaviour
    {
        internal static string pluginPath; // Wwise API change: AkCommonUserSettings.GetPluginPath uses this path instead of KSP_x64_Data\Plugins
        internal static string soundbankPath;

        public static bool IsInitialized { get; private set; }

        private GameObject initialiserGameObject;
        private GameObject listenerGameObject;

        private static WwiseBootstrapper instance;

        // Hot reload: shut Wwise down as on quitting, before HotReloadKSP swaps in components that would start it again too early.
        // The new Rescored starts it again.
        private static void OnHotUnload()
        {
            AkSoundEngineController.Instance.Terminate();
            DestroyImmediate(instance.listenerGameObject);
            DestroyImmediate(instance.gameObject);
        }

        protected void Awake()
        {
            instance = this;
            DontDestroyOnLoad(gameObject);

            string pluginDataPath = Path.Combine(KSPUtil.ApplicationRootPath, "GameData", Meta.name, "PluginData");
            soundbankPath = Path.Combine(pluginDataPath, "SoundBanks");

            switch (Application.platform)
            {
                case RuntimePlatform.WindowsPlayer:
                    pluginPath = Path.Combine(pluginDataPath, "Native", "x64");
                    break;
                case RuntimePlatform.OSXPlayer:
                    pluginPath = Path.Combine(pluginDataPath, "Native", "MacOS64");
                    RemoveQuarantine(Path.Combine(pluginPath, "AkSoundEngine.dylib"));
                    break;
                case RuntimePlatform.LinuxPlayer:
                    pluginPath = Path.Combine(pluginDataPath, "Native", "Linux64");
                    break;
                default:
                    Debug.LogError($"[Rescored]: Unsupported platform ({Application.platform}). Please report this issue.");
                    return;
            }

            // Initialize Wwise.

            try
            {
                InitWwise();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[Rescored]: Exception while trying to initialize Wwise: {e.Message}");
                Destroy(this);

                return;
            }

            if (!AkSoundEngine.IsInitialized())
            {
                Debug.LogError("[Rescored]: Failed to initialize Wwise. Check the logs for Wwise errors.");
                Destroy(this);

                return;
            }

            IsInitialized = true;
            Debug.Log("[Rescored]: Wwise initialized successfully.");

            // We would use this if we can set up Wwise to initialise without init.bnk

            //AKRESULT result = AkSoundEngine.AddBasePath(soundbankPath);
            //if (result != AKRESULT.AK_Success)
            //{
            //    Debug.LogError($"[Rescored]: Failed to add soundbank path: {WwiseBootstrapper.soundbankPath}. Result: {result}");
            //    return;
            //}
        }

        [DllImport("/usr/lib/libSystem.B.dylib", SetLastError = true)]
        private static extern int removexattr(string path, string name, int options);

        // Gatekeeper refuses to load a library with the quarantine flag unless it is notarised.
        // Browsers flag downloaded zips, and Archive Utility copies the flag onto everything it extracts.
        // Must run before the first call into AkSoundEngine.
        private static void RemoveQuarantine(string path)
        {
            if (removexattr(path, "com.apple.quarantine", 0) == 0)
            {
                Debug.Log($"[Rescored]: Removed quarantine from {path}.");
                return;
            }

            int errno = Marshal.GetLastWin32Error();
            if (errno != 93) // ENOATTR: not quarantined
                Debug.LogError($"[Rescored]: Failed to remove quarantine from {path} (errno {errno}). macOS may refuse to load it.");
        }

        // Do I need to create settings for each platform?
        private AkWwiseInitializationSettings CreateSettings()
        {
            // Create a new instance of AkWwiseInitializationSettings.
            AkWwiseInitializationSettings settings = ScriptableObject.CreateInstance<AkWwiseInitializationSettings>();

            // Set up default settings.
            settings.UserSettings = new AkCommonUserSettings()
            {
                m_MainOutputSettings = new AkCommonOutputSettings(),
                m_SpatialAudioSettings = new AkCommonUserSettings.SpatialAudioSettings(),
                m_BasePath = soundbankPath, // relies on an API change that prevents the streaming assets path being prepended to the base path.
                //m_BasePath = "Audio/GeneratedSoundBanks"
                m_PluginPath = pluginPath + Path.DirectorySeparatorChar
            };
            settings.AdvancedSettings = new AkCommonAdvancedSettings()
            {
                m_SpatialAudioSettings = new AkCommonAdvancedSettings.SpatialAudioSettings(),
                //m_RenderDuringFocusLoss = renderDuringFocusLoss,
            };
            settings.CommsSettings = new AkCommonCommSettings()
            {
            };

            // Return settings.
            return settings;
        }

        private void InitWwise()
        {
            if (IsInitialized || initialiserGameObject != null || listenerGameObject != null)
            {
                throw new System.Exception("Wwise is already initialized. Please ensure WwiseBootstrapper is not added multiple times.");
            }

            // Wwise API change: public m_Instance
            //AkWwiseInitializationSettings.m_Instance = CreateSettings();
            var _ = CreateSettings(); // This should make itself the instance in OnEnable?

            initialiserGameObject = new GameObject("WwiseInitialiser");
            AkInitializer init = gameObject.AddComponent<AkInitializer>();

            listenerGameObject = new GameObject("WwiseListener");
            DontDestroyOnLoad(listenerGameObject);
            AkGameObj listenerAkGameObj = listenerGameObject.AddComponent<AkGameObj>();
            listenerAkGameObj.isEnvironmentAware = false;

            AkAudioListener audioListener = listenerGameObject.AddComponent<AkAudioListener>();
            audioListener.SetIsDefaultListener(true);
        }

        protected void OnDestroy()
        {
            if (initialiserGameObject != null)
            {
                Destroy(initialiserGameObject);
                initialiserGameObject = null;
            }

            if (listenerGameObject != null)
            {
                Destroy(listenerGameObject);
                listenerGameObject = null;
            }

            // Don't actually terminate AkSoundEngine because it is handled internally on game quit, and by us on hot reload.
            IsInitialized = false;
        }
    }
}
