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
        [SerializeField] TextMeshProUGUI _liftoffImpulse;

        // RTPCs - constantly updating.
        [SerializeField] TextMeshProUGUI _heatLabel;
        [SerializeField] TextMeshProUGUI _throttleLabel;
        [SerializeField] TextMeshProUGUI _normalisedSpeedLabel;
        [SerializeField] TextMeshProUGUI _speedReferencesLabel;
        [SerializeField] TextMeshProUGUI _atmosphericProgressLabel;
        [SerializeField] TextMeshProUGUI _airTopLabel;
        [SerializeField] TextMeshProUGUI _soiDistanceLabel;
        [SerializeField] TextMeshProUGUI _soiRadiusLabel;

        // Airless progress - only during airless descent or ascent.
        [SerializeField] TextMeshProUGUI _airlessProgressLabel;
        [SerializeField] TextMeshProUGUI _airlessDirectionLabel;
        [SerializeField] TextMeshProUGUI _airlessDescentLabel;
        [SerializeField] TextMeshProUGUI _airlessAscentLabel;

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
            parent = UIManager.CreateScrollView(parent);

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
            _liftoffImpulse = UIManager.CreateTableRow(parent, "Liftoff Impulse", "—");

            // ── RTPCs ────────────────────────────────────────────────
            UIManager.CreateHeader(parent, "RTPCs");
            UIManager.CreateSeparator(parent);

            _throttleLabel = UIManager.CreateTableRow(parent, "Throttle", "—");
            _heatLabel = UIManager.CreateTableRow(parent, "Heat", "—");
            _normalisedSpeedLabel = UIManager.CreateTableRow(parent, "Normalised speed", "—");
            _speedReferencesLabel = UIManager.CreateTableRow(parent, "Crossover / orbit speed", "—");
            _atmosphericProgressLabel = UIManager.CreateTableRow(parent, "Atmospheric progress", "—");
            _airTopLabel = UIManager.CreateTableRow(parent, "Air top", "—");
            _soiDistanceLabel = UIManager.CreateTableRow(parent, "SOI distance", "—");
            _soiRadiusLabel = UIManager.CreateTableRow(parent, "SOI radius", "—");

            UIManager.CreateSpacer(parent);

            // ── Airless Progress ─────────────────────────────────────────────
            UIManager.CreateHeader(parent, "Airless Progress");
            UIManager.CreateSeparator(parent);

            _airlessProgressLabel = UIManager.CreateTableRow(parent, "Progress (latched)", "—");
            _airlessDirectionLabel = UIManager.CreateTableRow(parent, "Direction", "—");
            _airlessDescentLabel = UIManager.CreateTableRow(parent, "Time to impact / descent time", "—");
            _airlessAscentLabel = UIManager.CreateTableRow(parent, "Horizontal / orbit speed", "—");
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
            // wwise is made in Start, which a hot reloaded Rescored hasn't reached yet.
            var rescored = Rescored.Instance;
            if (rescored == null || rescored.wwise == null)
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
                _liftoffImpulse.text = $"{UIManager.FormatCellNumber(rescored.liftoffImpulse)} / {UIManager.FormatCellNumber(Rescored.liftoffImpulseThreshold)}";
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

            var active = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            if (active != null)
            {
                _normalisedSpeedLabel.text = UIManager.FormatCellNumber(rescored.normalisedSpeed);
                _soiDistanceLabel.text = UIManager.FormatCellNumber(rescored.soiDistance);
                _soiRadiusLabel.text = UIManager.FormatCellNumber(Rescored.SOIRadius(active.mainBody));
                _speedReferencesLabel.text = $"{UIManager.FormatCellNumber(rescored.CrossoverSpeed())} / {UIManager.FormatCellNumber(Rescored.SafeOrbitSpeed(active.mainBody))}";
            }
            else
            {
                _normalisedSpeedLabel.text = _speedReferencesLabel.text = _soiDistanceLabel.text = _soiRadiusLabel.text = "—";
            }

            if (active != null && active.mainBody.atmosphere)
            {
                _atmosphericProgressLabel.text = UIManager.FormatCellNumber(rescored.atmosphericProgress);
                _airTopLabel.text = UIManager.FormatCellNumber(Rescored.AirTop(active.mainBody));
            }
            else
            {
                _atmosphericProgressLabel.text = _airTopLabel.text = "—";
            }

            if (!float.IsNaN(rescored.airlessProgress) && active != null)
            {
                _airlessProgressLabel.text = UIManager.FormatCellNumber(rescored.airlessProgress);
                _airlessDirectionLabel.text = rescored.airlessDescending ? "Descending" : "Ascending";
                _airlessDescentLabel.text = UIManager.FormatCellNumber(Rescored.AirlessDescentProgress(active, rescored.context.soi.descentTimeSeconds));
                _airlessAscentLabel.text = UIManager.FormatCellNumber(Rescored.AirlessAscentProgress(active.orbit));
            }
            else
            {
                _airlessProgressLabel.text = _airlessDirectionLabel.text =
                    _airlessDescentLabel.text = _airlessAscentLabel.text = "—";
            }
        }
    }
}