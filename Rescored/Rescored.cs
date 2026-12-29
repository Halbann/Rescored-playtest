using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using UnityEngine;
using KSP.UI;
using KSP.UI.Screens.Flight;

using Rescored.FiniteStateMachine;
using Rescored.Patches;

namespace Rescored
{
    // This class lives for the lifetime of the game and provides specific hooks for the Rescored Wwise project.
    // It depends on WwiseBootstrapper to have already initialized Wwise.

    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    [Settings(category = "Rescored")]
    public class Rescored : MonoBehaviour
    {
        #region Fields

        // Instance.
        public static Rescored Instance { get; private set; }

        internal EventContainer gameEvents = new EventContainer();
        internal WwiseWrapper wwise;

        // Loading
        internal static GameScenes lastSceneLoaded;
        private static bool loading = false;

        // Flight and loading.
        public static float flightStateCheckMinInterval = 5f;

        internal static float lastFlightStateCheckTime;
        private static Vessel lastActive = null;
        
        public class SOIDefinition
        {
            public StateMusic ground;
            public StateMusic flying;
            public StateMusic space;
            public bool stableFlying; // todo: hook these up
            public bool descendingFlying;
            public bool ascendingFlying;
            public float descentTimeSeconds = defaultDescentTime;
            public bool placeholder;
            public float crossoverSpeed = float.NaN;

            public bool IsEmpty => !ground.Enabled && !flying.Enabled && !space.Enabled;
        }

        public class ScoreDefinition
        {
            public float crossoverSpeed = defaultCrossoverSpeed;
        }

        /// <summary>
        /// What a flight state plays: a body's score, silence, or skip the state so that the previous state's music carries on.
        /// </summary>
        public struct StateMusic
        {
            public SoiState score;
            public bool silent;

            public bool Enabled => silent || score != SoiState.None;

            public static readonly StateMusic Skip = default;
            public static readonly StateMusic Silent = new StateMusic { silent = true };

            public static implicit operator StateMusic(SoiState score) => new StateMusic { score = score };
        }

        public Dictionary<string, SOIDefinition> bodies = new Dictionary<string, SOIDefinition>();
        public SOIDefinition airlessFallbackSOI;
        public SOIDefinition atmosphereFallbackSOI;
        public SOIDefinition emptySOI = new SOIDefinition();
        public Dictionary<SoiState, ScoreDefinition> scores = new();
        public static float defaultCrossoverSpeed = 220;

        // FSM
        private FSM flightStateFSM; 
        internal FlightStateContext context = new FlightStateContext();

        public float verticalSpeedThreshold = 50f; // How large does the absolute value of the average ascent/descent rate need to be to trigger music?
        public float stableSpeedThreshold = 51f; // How fast do we need to be flying to be able to switch to stable?
        public AveragedParam verticalSpeed = new AveragedParam(5f, 0.5f);
        public AveragedParam srfSpeed = new AveragedParam(3f, 0.5f);

        private NavBallBurnVector burnHud;

        internal class FlightStateContext
        {
            public Vessel active;
            public Orbit orbit;
            public SOIDefinition soi;
            public Vessel.Situations sit;
            public float minSafeAltitude;
            public float alt;
            public float srfSpeed;
            public float verticalSpeed;
            public float forceAgainstGravity;
        }

        // todo: this is a really quick solution because I don't want to code up something complex before we see what a proper fallback system needs to do.
        public static Setting<bool> laytheMusicEverywhere = new Setting<bool>(true, onChanged: () => Instance?.CheckFlightState(FlightGlobals.ActiveVessel));

        private AerodynamicsFX aeroFx;
        internal float heating;
        internal float throttle;
        internal float normalisedSpeed;
        internal float atmosphericProgress = float.NaN;
        public static double airTopPressure = 0.001;
        private static readonly Dictionary<CelestialBody, double> airTops = new();
        internal float soiDistance;
        public static double starSystemEccentricityCutoff = 0.5;
        private static readonly Dictionary<CelestialBody, double> starSystemRadii = new();
        private List<ModuleEngines> engines;
        private bool enginesDirty = true;

        public static float liftoffForceThreshold = 25;
        public static float liftoffImpulseThreshold = 200;
        public static bool waitForCutoff = true;
        internal float liftoffImpulse;
        private bool checkedFlightThisFrame = false;

        public static float earlyLandingCrashTolerance = 10;
        public static float earlyLandingLeadTime = 2;

        public static bool useInGameTime = true;
        public static float Timer => useInGameTime ? Time.time : Time.realtimeSinceStartup;

        public static int sitChangeDelay = 5;
        public static float lastGroundFlyingTransition = 0;

        public static float groundFlyingCooldown = 10;

        // Airless descent starts when the trajectory will reach sea level within this many seconds, unless the SOI sets descentTimeSeconds.
        // These are physics seconds. Could instead be wall clock seconds, invariant of timewarp.
        public static float defaultDescentTime = 300;
        // Airless bodies: metres PeA must clear sea level by before returning to space. Prevents flapping around the boundary.
        public static float airlessSafeOrbitMargin = 500;

        // Airless: averaged vertical speed (m/s) needed to switch between descending and ascending progress. In between, the direction holds.
        public static float airlessDirectionThreshold = 10;

        // Airless descent/ascent progress: 0 at the surface, 1 in orbit. NaN outside the airless state.
        internal float airlessProgress = float.NaN;
        internal bool airlessDescending;

        public float lastStabTime = 0;
        public float stabCooldown = 1.5f;
        public float lastDamagedTime = 0;
        public float damagedCooldown = 7f;

        public double timeToNearNode = 0f;

        #endregion

        #region MonoBehaviour Methods

        protected void Awake()
        {
            if (Instance != null)
            {
                Debug.LogWarning("[Rescored]: Multiple instances of Rescored detected. Destroying the new instance.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        protected void Start()
        {
            if (this != Instance)
                return;

            // After a hot reload, start Wwise again.
            if (hotReloaded)
                new GameObject(nameof(WwiseBootstrapper)).AddComponent<WwiseBootstrapper>();

            if (!WwiseBootstrapper.IsInitialized || !AkSoundEngine.IsInitialized())
            {
                Debug.LogError("[Rescored]: Trying to start Rescored but Wwise is not initialized. Something must have gone wrong with WwiseBootstrapper.");
                Destroy(gameObject);
                return;
            }

            wwise = new WwiseWrapper(this);            
            wwise.LoadBank("LaytheDemo"); // todo: catch missing/incompatible bank and destroy rescored.
            wwise.PostEvent("Start_Game");
            DontDestroyOnLoad(gameObject);
            RegisterGeneralEvents(gameEvents);

            // Rescored starts before the game database has loaded, except after a hot reload.
            if (GameDatabase.Instance != null && GameDatabase.Instance.IsReady())
                LoadSOIs();

            gameEvents.Add(GameEvents.OnGameDatabaseLoaded, LoadSOIs);
            RegisterFlightEvents(gameEvents);
            InitFSM();

            // After a hot reload the scene has already loaded, so start its music again.
            if (hotReloaded)
                OnSceneReady(HighLogic.LoadedScene);
        }

        private bool hotReloaded;
        private void OnHotReload(MonoBehaviour old) => hotReloaded = true;

        protected void Update()
        {
            if (Instance != this)
                return;

            AkSoundEngine.SetRTPCValue("Setting_Master_Volume", GameSettings.MASTER_VOLUME * 100f);
            AkSoundEngine.SetRTPCValue("Setting_Music_Volume", GameSettings.MUSIC_VOLUME * 100f);

            UpdateFlight();
        }

        protected void OnDestroy()
        {
            if (Instance != this)
                return;

            wwise.UnloadBank("LaytheDemo");
            wwise.Dispose();
            gameEvents.Clear();
            Instance = null;
        }

        #endregion

        #region Events

        private void Delay(Action callback, float time = 0, int frames = 0)
        {
            StartCoroutine(DelayCoroutine(callback, time, frames));
        }

        private IEnumerator DelayCoroutine(Action callback, float time = 0, int frames = 0)
        {
            if (frames > 0)
            {
                for (int i = 0; i < frames; i++)
                    yield return null;
            }
            else
            {
                yield return new WaitForSeconds(time);
            }

            callback();
        }

        private void RegisterGeneralEvents(EventContainer e)
        {
            e.Add(GameEvents.onGamePause,   () => { if (!loading) wwise.PostEvent("Paused"); });
            e.Add(GameEvents.onGameUnpause, () => { if (!loading) wwise.PostEvent("Unpaused"); });
            e.Add(GameEvents.onGameSceneLoadRequested, OnSceneRequested);
            e.Add(GameEvents.onLevelWasLoaded, scene => { if (scene != GameScenes.FLIGHT) OnSceneReady(scene); });
            e.Add(GameEvents.OnFlightGlobalsReady, ready => { if (ready) OnSceneReady(GameScenes.FLIGHT); });
        }

        private void RegisterFlightEvents(EventContainer e)
        {
            e.Add(GameEvents.OnMapEntered, () => wwise.PostEvent("mapView", GameScenes.FLIGHT));
            e.Add(GameEvents.OnMapExited, () => wwise.PostEvent("vesselView", GameScenes.FLIGHT));

            e.Add(GameEvents.onVesselSituationChange, OnVesselSituationChange);
            e.Add(GameEvents.onVesselSOIChanged, OnVesselSOIChanged);
            e.Add(GameEvents.onStageActivate, _ => Delay(() => CheckFlightState(FlightGlobals.ActiveVessel), frames: 2));

            e.Add(GameEvents.onPartDie, part => CheckDestroyed(part));
            e.Add(GameEvents.onVesselWasModified, v => { if (v == FlightGlobals.ActiveVessel) enginesDirty = true; });
            //e.Add(GameEvents.onOverheat, r => CheckDamaged(r.origin));
            //e.Add(GameEvents.onOverPressure, r => CheckDamaged(r.origin));
            //e.Add(GameEvents.onOverG, r => CheckDamaged(r.origin));
            //e.Add(GameEvents.onCrash, r => CheckDamaged(r.origin));
            //e.Add(GameEvents.onCrashSplashdown, r => CheckDamaged(r.origin));

            e.Add(GameEvents.onManeuverAdded, (v, _) => OnManeuversChanged(v));
            e.Add(GameEvents.onManeuverRemoved, (v, _) => OnManeuversChanged(v));

            // todo: need delayed event for onlaunch
        }

        private void OnSceneRequested(GameScenes scene)
        {
            wwise.PostEvent("Paused");
            wwise.SetState("Gameplay_state", "None");
            loading = true;
        }

        private void OnSceneReady(GameScenes scene)
        {
            loading = false;
            lastSceneLoaded = scene;

            // Some scenes don't actually unpause the game if it was previously paused (main menu, tracking station).
            // Therefore this needs to stay even if Paused isn't posted in OnSceneRequested.
            wwise.PostEvent("Unpaused");

            switch (scene)
            {
                case GameScenes.MAINMENU:
                    wwise.PostEvent("enter_MainMenu");
                    break;
                case GameScenes.SPACECENTER:
                    wwise.PostEvent("enter_KSC");
                    break;
                case GameScenes.FLIGHT:
                    if (FlightGlobals.ActiveVessel == null)
                        Debug.LogError("[Rescored]: No active vessel found on flight start.");
                    else
                        UpdateFlight();

                    // Enter flight only after setting the flight state, otherwise we sometimes get two transition stings.
                    wwise.PostEvent("enter_Flight");

                    break;
                default:
                    Debug.LogWarning($"[Rescored]: Unhandled scene: {scene}. Defaulting to KSC (silence).");
                    wwise.PostEvent("enter_KSC");
                    break;
            }
        }

        #endregion

        #region Flight

        private void OnManeuversChanged(Vessel data)
        {
            // The burn HUD only updates startBurnIn and estimatedBurnTime for a new node on a later frame, so wait before reading them.
            if (data == FlightGlobals.ActiveVessel)
                Delay(() => CheckFlightState(FlightGlobals.ActiveVessel), frames: 2);
        }

        private void OnVesselSituationChange(GameEvents.HostedFromToAction<Vessel, Vessel.Situations> data)
        {
            if (data.host != FlightGlobals.ActiveVessel)
                return;

            // Situation change from landed to flight can happen very quickly; before force can be determined properly.
            Delay(() => CheckFlightState(FlightGlobals.ActiveVessel), frames: sitChangeDelay);
        }

        private void OnVesselSOIChanged(GameEvents.HostedFromToAction<Vessel, CelestialBody> data)
        {
            if (data.host != FlightGlobals.ActiveVessel)
                return;

            bool wasEmpty = context.soi.IsEmpty;
            CheckFlightState(FlightGlobals.ActiveVessel);
            bool isEmpty = context.soi.IsEmpty;

            // future: maybe move this somewhere else.
            // will this hit reset twice on quickload or scene change?

            // todo: on None > Any, fade out stock music over X seconds while preventing flight music from starting.
            if (!PatchMusicLogic.noStock && !PatchMusicLogic.noFlight)
                if (wasEmpty != isEmpty)
                    PatchMusicLogic.ResetStockMusic();
        }

        private bool NoStinger() => !HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready || loading || Timer - lastStabTime < stabCooldown;

        private void CheckDestroyed(Part part)
        {
            // true if found and removed, false if not found.
            if (!CommandPartRegister.loadedCommandParts.Remove(part))
                return;

            // Remove any null parts.
            CommandPartRegister.loadedCommandParts.RemoveWhere(p => p == null);

            // Was that the last command part in the scene?
            if (CommandPartRegister.loadedCommandParts.Count > 0)
                return;

            // Is there any good reason not to play the sound?
            if (NoStinger())
                return;

            lastStabTime = Timer;
            wwise.PostEvent("Exploded");
        }

        private void CheckDamaged(Part part)
        {
            // We don't want this to play this instead of Exploded.

            Delay(() => {
                if (part.vessel != FlightGlobals.ActiveVessel || NoStinger())
                    return;

                if (Timer - lastDamagedTime < damagedCooldown)
                    return;

                lastDamagedTime = lastStabTime = Timer;
                wwise.PostEvent("Damaged");
            }, frames: 3);
        }

        private void LoadScores()
        {
            scores.Clear();

            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("RESCORED_SCORE"))
            {
                string name = node.GetValue("name");
                if (!Enum.TryParse(name, true, out SoiState score) || score == SoiState.None)
                {
                    Debug.LogWarning($"[Rescored]: Ignoring RESCORED_SCORE '{name}', which isn't a score in Wwise.");
                    continue;
                }

                var definition = new ScoreDefinition();
                node.TryGetValue("crossoverSpeed", ref definition.crossoverSpeed);

                scores[score] = definition;
            }

            Debug.Log($"[Rescored]: Loaded {scores.Count} score definitions.");
        }

        private void LoadSOIs()
        {
            LoadScores();
            bodies.Clear();

            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("RESCORED_SOI"))
            {
                string name = node.GetValue("name");
                if (string.IsNullOrEmpty(name))
                {
                    Debug.LogWarning("[Rescored]: Ignoring a RESCORED_SOI without a name.");
                    continue;
                }

                var soi = new SOIDefinition()
                {
                    ground = ParseStateMusic(node, "ground"),
                    flying = ParseStateMusic(node, "flying"),
                    space = ParseStateMusic(node, "space"),
                };

                node.TryGetValue("descentTimeSeconds", ref soi.descentTimeSeconds);
                node.TryGetValue("placeholder", ref soi.placeholder);
                node.TryGetValue("crossoverSpeed", ref soi.crossoverSpeed);

                bodies[name] = soi;
            }

            bodies.TryGetValue("Mun", out airlessFallbackSOI);
            bodies.TryGetValue("Laythe", out atmosphereFallbackSOI);

            Debug.Log($"[Rescored]: Loaded {bodies.Count} SOI definitions.");
        }

        private static StateMusic ParseStateMusic(ConfigNode node, string state)
        {
            string value = node.GetValue(state);

            // Special cases.
            if (string.IsNullOrEmpty(value) || value.Equals("skip", StringComparison.OrdinalIgnoreCase))
                return StateMusic.Skip;

            if (value.Equals("silent", StringComparison.OrdinalIgnoreCase))
                return StateMusic.Silent;

            // Does this SOI exist in Wwise?
            if (Enum.TryParse(value, true, out SoiState score) && score != SoiState.None)
                return score;

            Debug.LogWarning($"[Rescored]: Unknown music '{value}' for {state} in RESCORED_SOI '{node.GetValue("name")}'. Skipping the state.");
            return StateMusic.Skip;
        }

        /// <summary>
        ///  Update continuous RTPCs and trigger a flight state check at least every flightStateCheckMinInterval seconds.
        /// </summary>
        private void UpdateFlight()
        {
            Vessel active = null;
            checkedFlightThisFrame = false;

            if (loading || lastSceneLoaded != GameScenes.FLIGHT || !HighLogic.LoadedSceneIsFlight
                || (active = FlightGlobals.ActiveVessel) == null || !FlightGlobals.ready)
                return;

            // - Airspeed and altitude.
            float speed = (float)FlightGlobals.ship_srfSpeed;
            //AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_airspeed_mps", speed);

            normalisedSpeed = NormalisedSpeed(speed, CrossoverSpeed(), SafeOrbitSpeed(active.mainBody));
            AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_speed_norm", normalisedSpeed * 100);

            float asl = (float)active.altitude;
            float agl = Mathf.Min((float)active.radarAltitude, asl);
            //AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_altitude_meters", agl);
            AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_ASL_meters", asl);
            AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_AGL_meters", agl);

            // - Atmospheric progress.
            if (active.mainBody.atmosphere)
            {
                atmosphericProgress = AtmosphericProgress(active.mainBody, active.altitude);
                AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_progress_norm", atmosphericProgress * 100);
            }
            else
            {
                atmosphericProgress = float.NaN;

                if (float.IsNaN(airlessProgress))
                    AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_progress_norm", active.LandedOrSplashed ? 0 : 100);
            }

            // - SOI distance.
            soiDistance = SOIDistance(active.mainBody, active.mainBody.Radius + active.altitude);
            AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_SOI_norm", soiDistance * 100);

            bool vesselChanged = lastActive != active;
            lastActive = active;

            // - Effective Throttle.
            if (vesselChanged)
                enginesDirty = true;

            float lastThrottle = throttle;
            AkSoundEngine.SetRTPCValue("Throttle", this.throttle = EffectiveThrottle(active) * 100);
            bool cutoff = waitForCutoff && lastThrottle >= 1 && throttle < 1;

            // - Heating using aero fx scalar as a proxy.
            if (aeroFx == null)
                aeroFx = FXMonger.fetch.GetComponent<AerodynamicsFX>();

            float heating = Integrations.Firefly.Installed ? Integrations.Firefly.FxScalar : aeroFx.FxScalar;
            heating = Mathf.Clamp(heating, 0, aeroFx.state);
            AkSoundEngine.SetRTPCValue("Heat", this.heating = heating * 100);

            // - Stable vertical speed. We want to be very confident before triggering music.
            if (vesselChanged)
            {
                verticalSpeed.Reset();
                srfSpeed.Reset();
            }

            // todo: make sure this is unaffected by timewarp. It should be real time, but frozen by the pause menu.
            verticalSpeed.Update(Time.time, (float)active.verticalSpeed);
            srfSpeed.Update(Time.time, (float)active.srfSpeed);

            // - State.

            if (vesselChanged) // Instant when vessel changes.
                CheckFlightState(active, true);
            else if (Timer - lastFlightStateCheckTime > flightStateCheckMinInterval) // Always perform at a certain interval.
                CheckFlightState(active);
            else if (cutoff) // Instant when the engines cut, which can end a wait for cutoff.
                CheckFlightState(active);

            flightStateFSM.PerFrame();
        }

        /// <summary>
        /// How does the current thrust compare to the maximum thrust of all thrusting engines? 0 to 1.
        /// </summary>
        private float EffectiveThrottle(Vessel vessel)
        {
            if (enginesDirty)
            {
                engines = vessel.FindPartModulesImplementing<ModuleEngines>();
                enginesDirty = false;
            }

            float thrust = 0, maxThrust = 0;

            for (int i = 0; i < engines.Count; i++)
            {
                var engine = engines[i];

                // Exclude engines that aren't producing thrust.
                if (engine == null || !engine.isThrusting)
                    continue;

                thrust += engine.finalThrust;
                maxThrust += engine.maxThrust;
            }

            return maxThrust > 0 ? thrust / maxThrust : 0;
        }

        private void CheckFlightState(Vessel vessel, bool findInitial = false)
        {
            if (vessel == null || !FlightGlobals.ready)
                return;

            // Prevent spam.
            if (checkedFlightThisFrame)
                return;

            checkedFlightThisFrame = true;

            lastFlightStateCheckTime = Timer;
            UpdateContext(vessel);

            // - Flight state FSM.
            if (findInitial || flightStateFSM.Current == null)
                FindInitialFlightState(vessel);
            else
                flightStateFSM.Update();

            // - Orbit Safety.
            wwise.orbitSafety.Set(context.orbit.PeA > context.minSafeAltitude ? OrbitSafety.Safe : OrbitSafety.Unsafe);

            // - Maneuver nodes.
            SetManeuverNodeStates(vessel);
        }

        private void SetManeuverNodeStates(Vessel vessel)
        {
            if (vessel.patchedConicSolver == null)
            {
                wwise.nearNode.Set(NearNode.False);
                wwise.hasNode.Set(HasNode.False);

                return;
            }

            var nodes = vessel.patchedConicSolver.maneuverNodes;
            wwise.hasNode.Set(nodes.Count > 0 ? HasNode.True : HasNode.False);

            if (burnHud == null)
            {
                try
                {
                    GameObject uiMaster = UIMasterController.Instance.gameObject;
                    Transform deltaVGauge = uiMaster.transform.Find("MainCanvas/Flight/NavballFrame/IVAEVACollapseGroup/DeltaVGauge") ?? throw new Exception("deltaVGauge was null.");
                    burnHud = deltaVGauge.GetComponent<NavBallBurnVector>() ?? throw new Exception("NavBallBurnVector was null.");
                }
                catch (Exception e)
                {
                    Debug.LogError("[Rescored] Error: Failed to get NavBallBurnVector. Please report this issue. Reason: " + e.Message);
                }
            }

            if (burnHud != null && nodes.Count > 0)
            {
                bool PastStart() => (timeToNearNode = nodes[0].startBurnIn - burnHud.estimatedBurnTime * 0.5f) < 0; // NB: 50% of burn duration before burn start, not before node time.
                //bool BeforeEnd() => nodes[0].startBurnIn + burnHud.estimatedBurnTime > 0; // This just doesn't make sense. We could try to capture the original burn duration, but why cut music until the player confirms that they're actually done?

                wwise.nearNode.Set(PastStart() ? NearNode.True : NearNode.False);
            }
            else
            {
                wwise.nearNode.Set(NearNode.False);
            }
        }

        private SOIDefinition EvaluateSOI(string bodyName)
        {
            if (bodies.TryGetValue(bodyName, out SOIDefinition soi))
                return soi.placeholder && !laytheMusicEverywhere ? emptySOI : soi;
            else
                return (laytheMusicEverywhere ? (context.orbit.referenceBody.atmosphere ? atmosphereFallbackSOI : airlessFallbackSOI) : null) ?? emptySOI;
        }

        private void FindInitialFlightState(Vessel active)
        {
            HashSet<State> validStates = new HashSet<State>();

            foreach (var state in flightStateFSM.states)
                if (state.Value.precondition?.Invoke() ?? true)
                    if (state.Value.distinction?.Invoke() ?? true)
                        validStates.Add(state.Value);

            if (validStates.Count == 0)
            {
                // Current behaviour is that it will clear only upon switching vessels (that's how this code is reached).
                // And validity is only checked when switching states, not for the current state.
                // Therefore valid flight states are sticky (remain even when invalid) until the next state is found or we switch vessels.
                // This was to enable laythe music everywhere for airless worlds at all times, and could be reviewed now that we have the Mun fallback.

                wwise.flight.Clear();

                if (flightStateFSM.Current != null)
                    flightStateFSM.ChangeState(null);

                lastGroundFlyingTransition = float.NegativeInfinity;

                return;
            }

            if (validStates.Count > 1)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("[Rescored]: Multiple valid initial flight states detected:");
                foreach (var s in validStates)
                    sb.AppendLine($" - {s.name}");

                Debug.LogWarning(sb.ToString());
            }

            flightStateFSM.ChangeState(validStates.First());
        }

        #endregion

        #region FSM

        private static double MinSafeAltitude(CelestialBody body)
        {
            double maxTerrainHeight = 200;
            if (body.pqsController)
            {
                PQS pqs = body.pqsController;
                maxTerrainHeight = pqs.radiusMax - pqs.radius;
            }

            return Math.Max(maxTerrainHeight, body.atmosphereDepth);
        }

        /// <summary>
        /// Physics seconds until the orbit next descends to radius. 0 if already at or below it, infinity if it never gets there.
        /// </summary>
        private static double TimeToRadius(Orbit orbit, double radius)
        {
            if (orbit.PeR >= radius)
                return double.PositiveInfinity;
            if (orbit.radius <= radius)
                return 0;

            double UT = Planetarium.GetUniversalTime();
            double dt = orbit.GetNextTimeOfRadius(UT, radius) - UT;
            return dt < 0 ? double.PositiveInfinity : dt;
        }

        /// <summary>
        /// Airless descent progress: time to impact as a fraction of the descent time, so every section plays however we came in.
        /// </summary>
        internal static float AirlessDescentProgress(Vessel vessel, float descentTime)
        {
            // Terrain under the vessel rather than sea level, otherwise a highland landing would touch down before the last section.
            double surface = vessel.orbit.referenceBody.Radius + vessel.terrainAltitude;
            return Mathf.Clamp01((float)(TimeToRadius(vessel.orbit, surface) / descentTime));
        }

        /// <summary>
        /// Airless ascent progress: horizontal speed as a fraction of circular orbit speed, so it reaches 1 at orbit whatever the altitude.
        /// </summary>
        internal static float AirlessAscentProgress(Orbit orbit) =>
            Mathf.Clamp01((float)Math.Sqrt(orbit.semiLatusRectum / orbit.radius));

        internal static double SafeOrbitSpeed(CelestialBody body) =>
            Math.Sqrt(body.gravParameter / (body.Radius + MinSafeAltitude(body)));

        internal static double AirTop(CelestialBody body)
        {
            if (airTops.TryGetValue(body, out double top))
                return top;

            double low = 0, high = body.atmosphereDepth;
            for (int i = 0; i < 50; i++)
            {
                double mid = (low + high) / 2;
                if (body.GetPressure(mid) > airTopPressure)
                    low = mid;
                else
                    high = mid;
            }

            return airTops[body] = high;
        }

        internal static float AtmosphericProgress(CelestialBody body, double asl) =>
            Mathf.Max(0, (float)(asl / AirTop(body)));

        internal static double SOIRadius(CelestialBody body)
        {
            if (!double.IsInfinity(body.sphereOfInfluence))
                return body.sphereOfInfluence;

            if (starSystemRadii.TryGetValue(body, out double radius))
                return radius;

            radius = 0;
            foreach (CelestialBody child in body.orbitingBodies)
            {
                if (child.orbit.eccentricity < starSystemEccentricityCutoff)
                    radius = Math.Max(radius, child.orbit.semiMajorAxis);
            }

            return starSystemRadii[body] = radius;
        }

        internal static float SOIDistance(CelestialBody body, double distance) =>
            Mathf.Max(0, (float)(Math.Log(distance / body.Radius) / Math.Log(SOIRadius(body) / body.Radius)));

        /// <summary>
        /// Normalised speed: 0 to 1 up to the crossover speed, then 1 to 2 up to orbit speed.
        /// Stays within 0 to 1 on bodies whose orbit speed doesn't exceed the crossover speed.
        /// </summary>
        internal static float NormalisedSpeed(float speed, float crossoverSpeed, double orbitSpeed)
        {
            if (speed <= crossoverSpeed || orbitSpeed <= crossoverSpeed)
                return Mathf.Min(speed / crossoverSpeed, 1);

            return 1 + (float)((speed - crossoverSpeed) / (orbitSpeed - crossoverSpeed));
        }

        internal float CrossoverSpeed()
        {
            if (context.soi != null && !float.IsNaN(context.soi.crossoverSpeed))
                return context.soi.crossoverSpeed;

            return scores.TryGetValue(wwise.soi.LastPosted, out ScoreDefinition score) ? score.crossoverSpeed : defaultCrossoverSpeed;
        }

        private static double ForceAgainstGravity(Vector3d acceleration, Vector3d gravity, double mass)
        {
            double upwardsAcceleration = Vector3d.Dot(acceleration, Vector3d.Normalize(gravity) * -1);

            return mass * upwardsAcceleration;
        }

        /// <summary>
        /// Check if active vessel will make a soft landing in less than margin seconds
        /// </summary>
        /// <param name="crashTolerance"></param>
        /// <param name="margin"></param>
        /// <returns></returns>
        private bool EarlyLanding(float crashTolerance, float margin)
        {
            //Debug.Log($"[Rescored]: Checking for early landing...");

            // Vessel will make a soft landing in less than margin seconds.
            float acc = (float)Vector3d.Dot(context.active.acceleration, Vector3d.Normalize(context.active.graviticAcceleration) * -1);
            float vel = (float)context.active.verticalSpeed;
            // todo: what we mean by alt is alt minus the distance from the lowest point to the reference transform point along the ground up axis.
            float alt = context.alt;

            // Solve for ground impact: alt + vel*t + 0.5*acc*t^2 = 0.
            float tImpact = SolveQuadraticSmallestPositiveRoot(0.5f * acc, vel, alt);
            if (tImpact == float.MaxValue)
            {
                //Debug.Log($"[Rescored]: No solution.");
                return false;
            }

            bool earlyLanding = tImpact < margin && Mathf.Abs(vel + acc * tImpact) < crashTolerance;

            if (earlyLanding)
                Debug.Log($"[Rescored]: Early landing detected. Lead time: {tImpact}. Impact speed: {Mathf.Abs(vel + acc * tImpact)}");
            //else
            //    Debug.Log($"[Rescored]: Not triggered. Lead time is too long: {tImpact}. Impact speed: {Mathf.Abs(vel + acc * tImpact)}");

            // Landing is less than margin seconds away and impact speed is within soft-landing tolerance.
            return earlyLanding;
        }

        private static float SolveQuadraticSmallestPositiveRoot(float a, float b, float c)
        {
            if (Mathf.Abs(a) > 0.001f)
            {
                float discriminant = b * b - 4f * a * c;
                if (discriminant < 0) return float.MaxValue;

                float sqrtD = Mathf.Sqrt(discriminant);
                float t1 = (-b + sqrtD) / (2f * a);
                float t2 = (-b - sqrtD) / (2f * a);

                float tMin = float.MaxValue;
                if (t1 > 0) tMin = Mathf.Min(tMin, t1);
                if (t2 > 0) tMin = Mathf.Min(tMin, t2);
                return tMin;
            }
            else if (Mathf.Abs(b) > 0.001f)
            {
                float tLinear = -c / b;
                return tLinear > 0 ? tLinear : float.MaxValue;
            }

            return float.MaxValue;
        }

        private void UpdateContext(Vessel a)
        {
            if (a == null)
            {
                Debug.LogError("[Rescored]: Tried to update FSM context but vessel was null.");
                return;
            }

            context.active = a;
            context.orbit = a.orbit;
            context.sit = a.situation;
            context.alt = (float)Math.Min(a.radarAltitude, a.altitude);
            context.srfSpeed = srfSpeed.Sample();
            context.minSafeAltitude = (float)MinSafeAltitude(context.orbit.referenceBody);
            context.verticalSpeed = verticalSpeed.Sample();
            context.soi = EvaluateSOI(context.orbit.referenceBody.bodyName);
            context.forceAgainstGravity = (float)ForceAgainstGravity(a.acceleration, a.graviticAcceleration, a.totalMass);
        }

        private bool AnySituation(params Vessel.Situations[] situations) =>
            Array.IndexOf(situations, context.sit) >= 0;

        private void SetSOIAndState(StateMusic music, FlightState state)
        {
            if (music.silent)
            {
                wwise.flight.Set(FlightState.None);
                return;
            }

            wwise.soi.Set(music.score);
            wwise.flight.Set(state);
        }

        private void InitFSM()
        {
            flightStateFSM = new FSM();

            // Situational sub-conditions.
            bool IsAirless() => !context.orbit.referenceBody.atmosphere;
            bool IsLanded() => AnySituation(Vessel.Situations.LANDED, Vessel.Situations.SPLASHED, Vessel.Situations.PRELAUNCH)
                || context.active.Landed || context.active.Splashed;
            // Airless equivalent of flying in the atmosphere: sub-orbital and coming down soon.
            // Uses PeA below sea level rather than the SUB_ORBITAL situation, which excludes hyperbolic orbits (e.g. a direct Mun landing with no capture burn).
            bool IsImpactImminent() => !IsLanded()
                && TimeToRadius(context.orbit, context.orbit.referenceBody.Radius) < context.soi.descentTimeSeconds;

            // --- States:

            // - Space.

            void SpaceUpdate() => SetSOIAndState(context.soi.space, FlightState.Space);

            State space = new State
            {
                name = "Space",
                onEntry = SpaceUpdate,
                onUpdate = SpaceUpdate,
                // Precondition: Space enabled and (airless world or above atmosphere).
                precondition = () => context.soi.space.Enabled && (IsAirless() || context.alt > context.minSafeAltitude),
                // Distinction: On airless worlds, neither landed nor about to impact.
                distinction = () => !IsAirless() || !IsLanded() && !IsImpactImminent(),
            };
            flightStateFSM.Add(space);

            // - Flying.

            void FlyingUpdate()
            {
                if (context.verticalSpeed < -verticalSpeedThreshold)
                    wwise.atmo.Set(AtmoState.Descent);
                else
                    wwise.atmo.Set(AtmoState.Stable);

                // Atmo state itself must be set before the transition to the atmosphere flight state to avoid a dodgy or late transition.
                SetSOIAndState(context.soi.flying, FlightState.Atmosphere);
            }

            State flying = new State
            {
                name = "Flying",
                onEntry = () => {
                    FlyingUpdate();
                    lastGroundFlyingTransition = Timer;
                },
                onUpdate = FlyingUpdate,
                // Precondition: Flying enabled and inside the atmosphere.
                precondition = () => context.soi.flying.Enabled && !IsAirless() && context.alt <= context.minSafeAltitude,
                // Distinction: Flying.
                distinction = () => AnySituation(Vessel.Situations.FLYING)
            };
            flightStateFSM.Add(flying);

            // - Airless.
            // The airless equivalent of flying: descending to or ascending from the surface. Wwise sees it as the atmosphere.

            // No longer sub-orbital, with a deadzone above sea level so that it doesn't flicker between space and airless.
            bool IsAirlessOrbitSafe() => context.orbit.PeA > airlessSafeOrbitMargin;

            // Progress can only go down while descending and only go up while ascending.
            // After a flip, it holds until the opposing value passes it in the new direction.
            void AirlessUpdate()
            {
                float vertical = verticalSpeed.Sample();
                if (vertical < -airlessDirectionThreshold)
                    airlessDescending = true;
                else if (vertical > airlessDirectionThreshold)
                    airlessDescending = false;

                airlessProgress = airlessDescending
                    ? Math.Min(airlessProgress, Math.Max(AirlessDescentProgress(context.active, context.soi.descentTimeSeconds), AirlessAscentProgress(context.active.orbit)))
                    : Math.Max(airlessProgress, AirlessAscentProgress(context.active.orbit));

                AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_progress_norm", airlessProgress * 100);
                wwise.atmo.Set(airlessDescending ? AtmoState.Descent : AtmoState.Stable);
                SetSOIAndState(context.soi.flying, FlightState.Atmosphere);
            }

            State airless = new State
            {
                name = "Airless",
                onEntry = () => {
                    // Start from the far end of the current direction and let the latch pull it in.
                    airlessDescending = context.active.verticalSpeed < 0;
                    airlessProgress = airlessDescending ? 1 : 0;
                    AirlessUpdate(); // As in flying, set before the flight state.
                    lastGroundFlyingTransition = Timer;
                },
                onExit = () => airlessProgress = float.NaN,
                onUpdate = AirlessUpdate,
                // Precondition: Flying enabled on an airless world.
                precondition = () => context.soi.flying.Enabled && IsAirless(),
                // Distinction: About to impact.
                distinction = IsImpactImminent
            };
            flightStateFSM.Add(airless);

            // - Ground.

            bool awaitingLaunch = false;

            void GroundUpdate()
            {
                // Silent on the launch site until we actually take off. KSP switches PRELAUNCH to LANDED as soon as a plane taxis above 2.5 m/s,
                // which would otherwise start ground music while still on the runway.
                if (context.sit == Vessel.Situations.PRELAUNCH)
                    awaitingLaunch = true;

                SetSOIAndState(context.soi.ground, awaitingLaunch ? FlightState.None : FlightState.Ground);
            }

            State ground = new State
            {
                name = "Ground",
                onEntry = () => {
                    lastGroundFlyingTransition = Timer;
                    awaitingLaunch = false;
                    liftoffImpulse = 0;
                    GroundUpdate();
                },
                onExit = () => awaitingLaunch = false,
                onUpdate = GroundUpdate,
                perFrame = () =>
                {
                    if (context.active == null)
                        return;

                    var v = context.active;
                    float grossForce = (float)ForceAgainstGravity(v.acceleration - v.graviticAcceleration, v.graviticAcceleration, v.totalMass);
                    bool lifting = !v.Landed && !v.Splashed && v.verticalSpeed > 0 && grossForce > 0;
                    liftoffImpulse = lifting ? liftoffImpulse + grossForce * Time.deltaTime : 0;

                    // Check near constantly when flying because we want to transition to flying as soon as possible.
                    // Airless worlds are never flying, only sub-orbital.
                    // future: this will check continuously for a slow air vehicle like a balloon.
                    var sit = context.active.situation;
                    if ((sit == Vessel.Situations.FLYING || sit == Vessel.Situations.SUB_ORBITAL) && Timer - lastFlightStateCheckTime > 0.2f)
                    {
                        //Debug.Log("[Rescored]: Checking flight state from Ground perFrame");
                        CheckFlightState(FlightGlobals.ActiveVessel);
                    }
                },
                // Precondition: Ground enabled and below the atmosphere or highest terrain.
                precondition = () => context.soi.ground.Enabled && context.alt <= context.minSafeAltitude,
                // Distinction: Landed/splashed.
                distinction = IsLanded
            };

            flightStateFSM.Add(ground);

            // --- Transitions:

            // - Any to Space.

            var spaceStable = new Transition
            {
                targetState = space,
                // Condition: safe orbit or escaping, and the engines have cut.
                condition = () => (context.orbit.PeA > context.minSafeAltitude || context.sit == Vessel.Situations.ESCAPING) && WaitForCutoff()
            };

            flying.transitions.Add(spaceStable);
            ground.transitions.Add(spaceStable);

            // - Airless to Space.
            airless.transitions.Add(new Transition
            {
                targetState = space,
                // Condition: safe orbit or escaping outbound, and the engines have cut.
                // Only outbound because KSP labels every hyperbolic orbit as escaping, even a direct Mun landing with no capture burn.
                condition = () => (IsAirlessOrbitSafe() || context.sit == Vessel.Situations.ESCAPING && IsAscending()) && WaitForCutoff()
            });

            // Sub-conditions.
            bool WaitForCutoff() => !waitForCutoff || throttle < 1; // 1%. throttle is 0-100.
            bool GroundFlyingCooldown() => Timer - lastGroundFlyingTransition >= groundFlyingCooldown;
            bool IsAscending() => Math.Sign(context.active.verticalSpeed) > 0;
            bool IsDescending() => Math.Sign(context.active.verticalSpeed) < 0;
            bool IsClearlyInFlight() => context.alt > 20 && context.srfSpeed > 20; // todo: ditto EarlyLanding regarding the distance between the bottom of the rocket and the ground.
            bool IsLiftoff() => liftoffImpulse >= liftoffImpulseThreshold;
            bool IsSoftLanding() => IsDescending() && EarlyLanding(earlyLandingCrashTolerance, earlyLandingLeadTime);
            bool IsSettled() => ground.distinction() && context.forceAgainstGravity < liftoffForceThreshold && context.srfSpeed < 5;

            // - Any to Ground.
            var groundStable = new Transition
            {
                targetState = ground,
                // Condition: landed/splashed without upwards force or just about to make a soft landing.
                condition = () => GroundFlyingCooldown() && (IsSettled() || IsSoftLanding())
            };

            flying.transitions.Add(groundStable);
            airless.transitions.Add(groundStable);
            space.transitions.Add(groundStable);

            // - Ground to Flying or Airless. Their preconditions pick which.
            // We want to be absolutely sure we're ascending and this isn't a kerbal jumping or something.
            Transition Liftoff(State target) => new Transition
            {
                // Condition: unambiguous flight or moving up with significant force against gravity (slow rocket liftoff).
                condition = () => GroundFlyingCooldown() && (IsClearlyInFlight() && target.distinction() || IsLiftoff()),
                targetState = target
            };

            ground.transitions.Add(Liftoff(flying));
            ground.transitions.Add(Liftoff(airless));

            // - Space to Flying or Airless.
            space.transitions.Add(new Transition
            {
                condition = flying.distinction,
                targetState = flying
            });

            space.transitions.Add(new Transition
            {
                condition = airless.distinction,
                targetState = airless
            });
        }

        #endregion
    }
}