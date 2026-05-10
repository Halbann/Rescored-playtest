// Adapted from Phantomical/BackgroundResourceProcessing under MIT License. Thanks to Sean Lynch aka Phantomical aka steamroller.
// https://github.com/Phantomical/BackgroundResourceProcessing/tree/main/src/BackgroundResourceProcessing/UI

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rescored.DebugUI
{
    internal class WwiseScreen : MonoBehaviour
    {
        // Fields the button subclasses read back via GetComponentInParent.
        [SerializeField] internal TMP_InputField BankNameField;
        [SerializeField] internal TMP_InputField EventField;
        [SerializeField] internal TMP_InputField StateGroupField;
        [SerializeField] internal TMP_InputField StateField;
        [SerializeField] internal TMP_InputField RtpcNameField;
        [SerializeField] internal TMP_InputField RtpcValueField;

        internal static RectTransform CreatePrefab()
        {
            var rt = UIManager.CreateScreenPrefab<WwiseScreen>(
                "Rescored_WwiseScreen"
            );
            rt.GetComponent<WwiseScreen>().BuildUI(rt);
            return rt;
        }

        void BuildUI(Transform parent)
        {
            parent = UIManager.CreateScrollView(parent);

            // ── Bank ─────────────────────────────────────────────────────────
            UIManager.CreateHeader(parent, "Bank");
            UIManager.CreateSeparator(parent);

            BankNameField = CreateInputRow(parent, "Bank Name");

            var bankButtons = UIManager.CreateHorizontalLayout(parent);
            UIManager.CreateButton<LoadBankButton>(bankButtons.transform, "Load Bank");
            UIManager.CreateButton<UnloadBankButton>(bankButtons.transform, "Unload Bank");

            UIManager.CreateSpacer(parent);

            // ── Event ────────────────────────────────────────────────────────
            UIManager.CreateHeader(parent, "Event");
            UIManager.CreateSeparator(parent);

            EventField = CreateInputRow(parent, "Event Name");
            UIManager.CreateButton<PostEventButton>(parent, "Post Event");

            UIManager.CreateSpacer(parent);

            // ── State ────────────────────────────────────────────────────────
            UIManager.CreateHeader(parent, "State");
            UIManager.CreateSeparator(parent);

            StateGroupField = CreateInputRow(parent, "State Group");
            StateField = CreateInputRow(parent, "State");
            UIManager.CreateButton<ApplyStateButton>(parent, "Apply State");

            UIManager.CreateSpacer(parent);

            // ── RTPC ─────────────────────────────────────────────────────────
            UIManager.CreateHeader(parent, "RTPC");
            UIManager.CreateSeparator(parent);

            RtpcNameField = CreateInputRow(parent, "RTPC Name");
            RtpcValueField = CreateInputRow(parent, "RTPC Value");
            UIManager.CreateButton<PostRtpcButton>(parent, "Post RTPC");
        }

        /// <summary>
        /// Creates a label + TMP_InputField pair in a horizontal row, matching the
        /// visual style of CreateTableRow. Returns the input field for later reference.
        /// </summary>
        static TMP_InputField CreateInputRow(Transform parent, string labelText)
        {
            var row = new GameObject("Row_" + labelText, typeof(RectTransform));
            row.transform.SetParent(parent, false);

            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;
            row.AddComponent<LayoutElement>().minHeight = 24f;

            UIManager.CreateLabel(row.transform, labelText);
            return UIManager.CreateInputField(row.transform);

            //return null;
        }
    }

    // ── Button subclasses ────────────────────────────────────────────────────────

    internal class LoadBankButton : ScreenButton
    {
        protected override void OnClick()
        {
            var screen = GetComponentInParent<WwiseScreen>();
            if (screen == null) return;
            Rescored.Instance.wwise.LoadBank(screen.BankNameField.text);
        }
    }

    internal class UnloadBankButton : ScreenButton
    {
        protected override void OnClick()
        {
            var screen = GetComponentInParent<WwiseScreen>();
            if (screen == null) return;
            Rescored.Instance.wwise.UnloadBank(screen.BankNameField.text);
        }
    }

    internal class PostEventButton : ScreenButton
    {
        protected override void OnClick()
        {
            var screen = GetComponentInParent<WwiseScreen>();
            if (screen == null) return;
            Rescored.Instance.wwise.PostEvent(screen.EventField.text);
        }
    }

    internal class ApplyStateButton : ScreenButton
    {
        protected override void OnClick()
        {
            var screen = GetComponentInParent<WwiseScreen>();
            if (screen == null) return;
            Rescored.Instance.wwise.SetState(screen.StateGroupField.text, screen.StateField.text);
        }
    }

    internal class PostRtpcButton : ScreenButton
    {
        protected override void OnClick()
        {
            var screen = GetComponentInParent<WwiseScreen>();
            if (screen == null) return;

            if (float.TryParse(screen.RtpcValueField.text, out float value))
                AkSoundEngine.SetRTPCValue(screen.RtpcNameField.text, value);
            else
                UnityEngine.Debug.LogWarning(
                    "[Rescored] Invalid RTPC value: " + screen.RtpcValueField.text
                );
        }
    }
}