// Adapted from Phantomical/BackgroundResourceProcessing under MIT License. Thanks to Sean Lynch aka Phantomical aka steamroller.
// https://github.com/Phantomical/BackgroundResourceProcessing/tree/main/src/BackgroundResourceProcessing/UI

using TMPro;
using UnityEngine;

namespace Rescored.DebugUI
{
    internal class RescoredMainScreenContent : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI _flightStateLabel;
        [SerializeField] TextMeshProUGUI _atmoStateLabel;
        [SerializeField] TextMeshProUGUI _soiStateLabel;
        [SerializeField] TextMeshProUGUI _lastSceneLabel;
        [SerializeField] TextMeshProUGUI _timeSinceLastFlightCheck;
        [SerializeField] TextMeshProUGUI _hasNodeLabel;
        [SerializeField] TextMeshProUGUI _nearNodeLabel;
        [SerializeField] TextMeshProUGUI _timeToNearNodeLabel;

        // Context labels — only shown when ctx != null
        [SerializeField] TextMeshProUGUI _sitLabel;
        [SerializeField] TextMeshProUGUI _altLabel;
        [SerializeField] TextMeshProUGUI _srfSpdLabel;
        [SerializeField] TextMeshProUGUI _vrtSpdLabel;
        [SerializeField] TextMeshProUGUI _aheadOfApLabel;
        [SerializeField] TextMeshProUGUI _orbitUnsafe;
        [SerializeField] TextMeshProUGUI _liftoffForce;

        // RTPCs - constantly updating.
        [SerializeField] TextMeshProUGUI _heatLabel;
        [SerializeField] TextMeshProUGUI _throttleLabel;

        internal static RectTransform CreatePrefab()
        {
            var rt = UIManager.CreateScreenPrefab<RescoredMainScreenContent>(
                "Rescored_MainScreen"
            );
            rt.GetComponent<RescoredMainScreenContent>().BuildUI(rt);
            return rt;
        }

        void BuildUI(Transform parent)
        {
            // ── Posted States ────────────────────────────────────────────────
            UIManager.CreateHeader(parent, "Posted States");
            UIManager.CreateSeparator(parent);

            _flightStateLabel = UIManager.CreateTableRow(parent, "Flight State", "—");
            _atmoStateLabel = UIManager.CreateTableRow(parent, "Atmo State", "—");
            _soiStateLabel = UIManager.CreateTableRow(parent, "SOI", "—");
            _lastSceneLabel = UIManager.CreateTableRow(parent, "Last Scene", "—");
            _hasNodeLabel = UIManager.CreateTableRow(parent, "Has Node", "—");
            _nearNodeLabel = UIManager.CreateTableRow(parent, "Near Node", "—");
            _timeSinceLastFlightCheck = UIManager.CreateTableRow(parent, "Time since last state check", "—");
            _timeToNearNodeLabel = UIManager.CreateTableRow(parent, "Time to near node", "—");

            UIManager.CreateSpacer(parent);

            // ── Vessel Context ───────────────────────────────────────────────
            UIManager.CreateHeader(parent, "Vessel Context");
            UIManager.CreateSeparator(parent);

            _sitLabel = UIManager.CreateTableRow(parent, "Situation", "—");
            _altLabel = UIManager.CreateTableRow(parent, "Altitude", "—");
            _srfSpdLabel = UIManager.CreateTableRow(parent, "Surface Speed", "—");
            _vrtSpdLabel = UIManager.CreateTableRow(parent, "Vertical Speed", "—");
            _aheadOfApLabel = UIManager.CreateTableRow(parent, "Ahead of Ap", "—");
            _orbitUnsafe = UIManager.CreateTableRow(parent, "Orbit Safety", "—");
            _liftoffForce = UIManager.CreateTableRow(parent, "Liftoff Force", "—");

            // ── RTPCs ────────────────────────────────────────────────
            UIManager.CreateHeader(parent, "RTPCs");
            UIManager.CreateSeparator(parent);

            _throttleLabel = UIManager.CreateTableRow(parent, "Throttle", "—");
            _heatLabel = UIManager.CreateTableRow(parent, "Heat", "—");
        }

        float _refreshTimer;

        protected void OnEnable() => Populate();

        protected void Update()
        {
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer < 0.02f)
                return;
            _refreshTimer = 0f;
            Populate();
        }

        void Populate()
        {
            var rescored = Rescored.Instance;
            if (rescored == null)
                return;

            _flightStateLabel.text = rescored.wwise.flight.LastPosted.ToString();
            _atmoStateLabel.text = rescored.wwise.atmo.LastPosted.ToString();
            _soiStateLabel.text = rescored.wwise.soi.LastPosted.ToString();
            _lastSceneLabel.text = Rescored.lastSceneLoaded.ToString() ?? "—";
            _timeSinceLastFlightCheck.text = UIManager.FormatCellNumber(Rescored.Timer - Rescored.lastFlightStateCheckTime);
            _hasNodeLabel.text = rescored.wwise.hasNode.LastPosted.ToString();
            _nearNodeLabel.text = rescored.wwise.nearNode.LastPosted.ToString();
            _timeToNearNodeLabel.text = UIManager.FormatCellNumber(rescored.timeToNearNode);

            var ctx = Rescored.Instance.context;
            if (ctx != null)
            {
                _sitLabel.text = ctx.sit.ToString();
                _altLabel.text = UIManager.FormatCellNumber(ctx.alt);
                _srfSpdLabel.text = UIManager.FormatCellNumber(ctx.srfSpeed);
                _vrtSpdLabel.text = UIManager.FormatCellNumber(ctx.verticalSpeed);
                _liftoffForce.text = UIManager.FormatCellNumber(ctx.forceAgainstGravity);
                _orbitUnsafe.text = rescored.wwise.orbitSafety.LastPosted.ToString();

                if (ctx.orbit != null)
                {
                    _aheadOfApLabel.text = (ctx.orbit.timeToAp < ctx.orbit.timeToPe).ToString();
                }
                else
                {
                    _aheadOfApLabel.text = "-";
                }
            }
            else
            {
                _sitLabel.text = _altLabel.text = _srfSpdLabel.text =
                    _vrtSpdLabel.text = _aheadOfApLabel.text = "—";
            }

            _throttleLabel.text = UIManager.FormatCellNumber(Rescored.Instance.throttle);
            _heatLabel.text = UIManager.FormatCellNumber(Rescored.Instance.heating);
        }
    }
}