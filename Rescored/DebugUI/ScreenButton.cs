// Copied from Phantomical/BackgroundResourceProcessing under MIT License. Thanks to Sean Lynch aka Phantomical aka steamroller.
// https://github.com/Phantomical/BackgroundResourceProcessing/tree/main/src/BackgroundResourceProcessing/UI

using UnityEngine;
using UnityEngine.UI;

namespace Rescored.DebugUI
{
    /// <summary>
    /// Base class for debug screen buttons, mirroring the pattern of
    /// <see cref="KSP.UI.Screens.DebugToolbar.Screens.DebugScreenToggle"/> for toggles.
    /// </summary>
    internal abstract class ScreenButton : MonoBehaviour
    {
        public Button button;

        void Awake()
        {
            button.onClick.AddListener(OnClick);
            SetupValues();
        }

        protected virtual void SetupValues() { }

        protected abstract void OnClick();
    }
}