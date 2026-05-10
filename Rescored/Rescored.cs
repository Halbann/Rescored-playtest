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
            public SoiState state;
            public bool ground;
            public bool atmo;
            public bool space;
            public bool stableAtmo; // todo: hook these up
            public bool descendingAtmo;
            public bool ascendingAtmo;
        }

        public Dictionary<string, SOIDefinition> bodies = new Dictionary<string, SOIDefinition>();
        public SOIDefinition airlessFallbackSOI;
        public SOIDefinition atmosphereFallbackSOI;
        public SOIDefinition emptySOI;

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

        public static float liftoffForceThreshold = 25;
        private bool checkedFlightThisFrame = false;

        public static float earlyLandingCrashTolerance = 10;
        public static float earlyLandingLeadTime = 2;

        public static bool useInGameTime = true;
        public static float Timer => useInGameTime ? Time.time : Time.realtimeSinceStartup;

        public static int sitChangeDelay = 5;
        public static float lastGroundAtmoTransition = 0;

        public static float groundAtmoCooldown = 10;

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

            InitSOIs();
            RegisterFlightEvents(gameEvents);
            InitFSM();
        }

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
            if (data == FlightGlobals.ActiveVessel)
                CheckFlightState(data);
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

            var oldSoi = context.soi.state;
            CheckFlightState(FlightGlobals.ActiveVessel);
            var newSOi = context.soi.state;

            // future: maybe move this somewhere else.
            // will this hit reset twice on quickload or scene change?

            // todo: on None > Any, fade out stock music over X seconds while preventing flight music from starting. 
            if (!PatchMusicLogic.noStock && !PatchMusicLogic.noFlight)
                if ((oldSoi == SoiState.None && newSOi != SoiState.None) || (newSOi == SoiState.None && oldSoi != SoiState.None))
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

        private void InitSOIs()
        {
            // - SOI Definitions.
            var laythe = new SOIDefinition()
            {
                state = SoiState.Laythe,
                space = true,
                ground = true,
                atmo = true,
            };

            bodies.Add("Laythe", laythe);

            var sun = new SOIDefinition()
            {
                state = SoiState.DeepSpace,
                space = true
            };

            bodies.Add("Sun", sun);

            airlessFallbackSOI = new SOIDefinition()
            {
                state = SoiState.Laythe,
                space = true
            };

            atmosphereFallbackSOI = laythe;

            emptySOI = new SOIDefinition()
            {
                state = SoiState.None,
            };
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

            // - Airspeed.
            AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_airspeed_mps", (float)FlightGlobals.ship_srfSpeed);

            // - Altitude.
            float altitude = (float)active.altitude;
            AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_altitude_meters", altitude);
            //AkSoundEngine.SetRTPCValue("RTPC_ActiveVessel_altitude_kms", altitude * 0.001f);

            // - Effective Throttle. How does the current thrust compare to maximum thrust of all thrusting engines?
            // todo: look at max "final throttle" of all engines where final thrust is > 0 (isThrusting).
            float effectiveThrottle = 0;
            List<DeltaVEngineInfo> engines = active.VesselDeltaV?.GetStage(active.currentStage)?.enginesActiveInStage;
            if (engines != null && engines.Count(e => e.engine.isThrusting) > 0)
            {
                float maxThrust = engines.Sum(e => e.engine.maxThrust);
                float thrust = engines.Sum(e => e.engine.finalThrust);
                effectiveThrottle = maxThrust == 0 ? 0 : thrust / maxThrust;
            }

            AkSoundEngine.SetRTPCValue("Throttle", this.throttle = effectiveThrottle * 100);

            // - Heating using aero fx scalar as a proxy.
            if (aeroFx == null)
                aeroFx = FXMonger.fetch.GetComponent<AerodynamicsFX>();

            float heating = Integrations.Firefly.Installed ? Integrations.Firefly.FxScalar : aeroFx.FxScalar;
            heating = Mathf.Clamp(heating, 0, aeroFx.state);
            AkSoundEngine.SetRTPCValue("Heat", this.heating = heating * 100);

            // - Stable vertical speed. We want to be very confident before triggering music.
            if (lastActive == null || lastActive != active)
            {
                verticalSpeed.Reset();
                srfSpeed.Reset();
            }

            // todo: make sure this is unaffected by timewarp. It should be real time, but frozen by the pause menu.
            verticalSpeed.Update(Time.time, (float)active.verticalSpeed);
            srfSpeed.Update(Time.time, (float)active.srfSpeed);

            // - State.

            if (lastActive != active) // Instant when vessel changes.
                CheckFlightState(active, true);
            else if (Timer - lastFlightStateCheckTime > flightStateCheckMinInterval) // Always perform at a certain interval.
                CheckFlightState(active);

            flightStateFSM.PerFrame();
            lastActive = active;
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

            // - Update SOI state based on SOIDefinition from context.
            wwise.soi.Set(context.soi.state);

            // - Orbit Safety.
            wwise.orbitSafety.Set(context.orbit.PeA > context.minSafeAltitude ? OrbitSafety.Safe : OrbitSafety.Unsafe);

            // - Maneuver nodes.
            SetManeuverNodeStates(vessel);
        }

        private void SetManeuverNodeStates(Vessel vessel)
        {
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
                return soi;
            else
                return laytheMusicEverywhere ? (context.orbit.referenceBody.atmosphere ? atmosphereFallbackSOI : airlessFallbackSOI) : emptySOI;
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
                // laytheMusicEverywhere: Current behaviour is that it will clear only upon switching vessels.
                // Validity is only checked when switching states, not for the current state.
                // Therefore valid flight states are sticky (remain even when invalid) until the next state is found or we switch vessels.
                // That's in order to achieve laythe space music for airless worlds at all times.
                // Otherwise we'd need a system that mapped the space music for an SOI to atmo/ground state.

                wwise.flight.Clear();

                if (flightStateFSM.Current != null)
                    flightStateFSM.ChangeState(null);

                lastGroundAtmoTransition = float.NegativeInfinity;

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

        private void InitFSM()
        {
            flightStateFSM = new FSM();

            // --- States:

            // laytheMusicEverywhere: References to context.orbit.referenceBody.atmosphere need to be removed when more music is added.
            // They're just there to make laytheMusicEverywhere easier.

            // - Space.

            State space = new State
            {
                name = "Space",
                onEntry = () => wwise.flight.Set(FlightState.Space),
                // Precondition: Space enabled and (airless world or above atmosphere).
                precondition = () => context.soi.space && (!context.orbit.referenceBody.atmosphere || context.alt > context.minSafeAltitude),
            };
            flightStateFSM.Add(space);

            // - Atmo.

            void AtmoUpdate()
            {
                if (context.verticalSpeed < -verticalSpeedThreshold)
                    wwise.atmo.Set(AtmoState.Descent);
                else
                    wwise.atmo.Set(AtmoState.Stable);
            }

            State atmo = new State
            {
                name = "Atmosphere",
                onEntry = () => {
                    AtmoUpdate(); // Atmo state itself must be set before the transition to the atmosphere flight state to avoid a dodgy or late transition.
                    wwise.flight.Set(FlightState.Atmosphere);
                    lastGroundAtmoTransition = Timer;
                },
                onUpdate = AtmoUpdate,
                // Precondition: Atmo enabled, atmo world, and inside the atmosphere.
                precondition = () => context.soi.atmo && context.orbit.referenceBody.atmosphere && context.alt <= context.minSafeAltitude,
                // Distinction: Flying.
                distinction = () => AnySituation(Vessel.Situations.FLYING)
            };
            flightStateFSM.Add(atmo);

            // - Ground.

            void GroundUpdate() =>
                wwise.flight.Set(context.sit == Vessel.Situations.PRELAUNCH ? FlightState.None : FlightState.Ground);

            State ground = new State
            {
                name = "Ground",
                onEntry = () => {
                    lastGroundAtmoTransition = Timer;
                    GroundUpdate();
                },
                onUpdate = GroundUpdate,
                perFrame = () =>
                {
                    if (context.active == null)
                        return;

                    // Check near constantly when flying because we want to transition to atmo as soon as possible.
                    // future: this will check continuously for a slow air vehicle like a balloon.
                    if (context.active.situation == Vessel.Situations.FLYING && Timer - lastFlightStateCheckTime < 0.2f)
                    {
                        //Debug.Log("[Rescored]: Checking flight state from Ground perFrame");
                        CheckFlightState(FlightGlobals.ActiveVessel);
                    }
                },
                // Precondition: Atmo enabled, atmo world, and inside the atmosphere.
                precondition = () => context.soi.ground && context.orbit.referenceBody.atmosphere && context.alt <= context.minSafeAltitude,
                // Distinction: Landed/splashed.
                distinction = () => AnySituation(Vessel.Situations.LANDED, Vessel.Situations.SPLASHED, Vessel.Situations.PRELAUNCH)
                    || context.active.Landed || context.active.Splashed
                    // todo: what we mean by alt is alt minus the distance from the lowest point to the reference transform point along the ground up axis.
            };

            flightStateFSM.Add(ground);

            // --- Transitions:

            // - Any to Space.

            var spaceStable = new Transition
            {
                targetState = space,
                condition = () => context.orbit.PeA > context.minSafeAltitude || context.sit == Vessel.Situations.ESCAPING
            };

            atmo.transitions.Add(spaceStable);
            ground.transitions.Add(spaceStable);

            // Sub-conditions.
            bool GroundAtmoCooldown() => Timer - lastGroundAtmoTransition >= groundAtmoCooldown;
            bool IsAscending() => Math.Sign(context.active.verticalSpeed) > 0;
            bool IsDescending() => Math.Sign(context.active.verticalSpeed) < 0;
            bool IsClearlyInFlight() => context.alt > 20 && context.srfSpeed > 20;
            bool IsLiftoff() => IsAscending() && context.forceAgainstGravity >= liftoffForceThreshold;
            bool IsSoftLanding() => IsDescending() && EarlyLanding(earlyLandingCrashTolerance, earlyLandingLeadTime);
            bool IsSettled() => ground.distinction() && context.forceAgainstGravity < liftoffForceThreshold && context.srfSpeed < 5;

            // - Any to Ground.
            var groundStable = new Transition
            {
                targetState = ground,
                // Condition: landed/splashed without upwards force or just about to make a soft landing.
                condition = () => GroundAtmoCooldown() && (IsSettled() || IsSoftLanding())
            };

            atmo.transitions.Add(groundStable);
            space.transitions.Add(groundStable);

            // - Ground to Atmo.
            // We want to be absolutely sure we're ascending and this isn't a kerbal jumping or something.
            ground.transitions.Add(new Transition
            {
                // Condition: unambiguous flight or moving up with significant force against gravity (slow rocket liftoff).
                condition = () => GroundAtmoCooldown() && (IsClearlyInFlight() && atmo.distinction() || IsLiftoff()),
                targetState = atmo
            });

            // - Space to Atmo.
            space.transitions.Add(new Transition
            {
                condition = atmo.distinction,
                targetState = atmo
            });
        }

        #endregion
    }
}