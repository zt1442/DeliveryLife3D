using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeliveryLife
{
    /// <summary>
    /// Composition root and game-flow owner. Awake order per CONTRACTS.md:
    /// save.Load -> economy wiring -> apply settings/quality/volumes ->
    /// vehicle select -> traffic start -> Splash -> Loading -> MainMenu
    /// (or SaveRecovery when the backup save was used), with passive income
    /// collected and shown on the PassiveEarnings screen when it is &gt; 0.
    ///
    /// Also owns pause (timeScale + order timer + events), graphics quality
    /// application, and central event reactions (music state, courier
    /// gestures, feedback audio/VFX/shake). Builder-wired public refs are
    /// preferred; any left empty are resolved once in Awake as a fallback.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        [Header("Builder-wired services")]
        public GameConfig config;
        public SaveService save;
        public EconomyService economy;
        public OrderManager orders;
        public ViolationTracker violations;
        public BusinessService business;
        public AchievementService achievements;
        public TrafficManager traffic;
        public AudioManager audioManager;
        public VfxManager vfx;
        public UIManager ui;

        [Header("Builder-wired player")]
        public VehicleController vehicle;
        public InputReader input;
        public CameraRig cameraRig;
        public CourierAnimator courier;
        public GpsGuide gps;
        public PerformanceMonitor performance;

        [Header("Flow")]
        public float splashSeconds = 1.2f;
        public float loadingSeconds = 0.8f;
        public bool autoStartFlow = true;

        public bool IsPaused { get; private set; }
        public bool FlowComplete { get; private set; }
        public int PendingPassiveIncome { get; private set; }
        public int CurrentQuality { get; private set; }

        private bool _eventsSubscribed;
        private UniversalRenderPipelineAsset _pipelineClone;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            ResolveMissingRefs();

            // 1) Load save (atomic + backup fallback inside SaveService).
            if (save != null) save.Load();

            // 2) Economy wiring (init = ensure its serialized refs are set).
            if (economy != null)
            {
                if (economy.config == null) economy.config = config;
                if (economy.save == null) economy.save = save;
            }
            if (orders != null)
            {
                if (orders.config == null) orders.config = config;
                if (orders.economy == null) orders.economy = economy;
                if (orders.violations == null) orders.violations = violations;
            }

            // 3) Settings, quality, volumes.
            ApplySettings();

            // 4) Vehicle select from save.
            SelectSavedVehicle();

            // 5) Traffic.
            if (traffic != null)
            {
                traffic.ApplyQuality(CurrentQuality);
                traffic.StartTraffic();
            }

            SubscribeEvents();
            Time.timeScale = 1f;
            IsPaused = false;
        }

        private void Start()
        {
            if (autoStartFlow) StartCoroutine(SplashFlow());
            else FlowComplete = true;
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            if (Instance == this) Instance = null;
        }

        private void ResolveMissingRefs()
        {
            if (save == null) save = FindFirstObjectByType<SaveService>();
            if (economy == null) economy = FindFirstObjectByType<EconomyService>();
            if (orders == null) orders = FindFirstObjectByType<OrderManager>();
            if (violations == null) violations = FindFirstObjectByType<ViolationTracker>();
            if (business == null) business = FindFirstObjectByType<BusinessService>();
            if (achievements == null) achievements = FindFirstObjectByType<AchievementService>();
            if (traffic == null) traffic = FindFirstObjectByType<TrafficManager>();
            if (audioManager == null) audioManager = AudioManager.Instance != null
                ? AudioManager.Instance : FindFirstObjectByType<AudioManager>();
            if (vfx == null) vfx = VfxManager.Instance != null
                ? VfxManager.Instance : FindFirstObjectByType<VfxManager>();
            if (ui == null) ui = UIManager.Instance != null
                ? UIManager.Instance : FindFirstObjectByType<UIManager>();
            if (vehicle == null) vehicle = FindFirstObjectByType<VehicleController>();
            if (input == null) input = FindFirstObjectByType<InputReader>();
            if (cameraRig == null) cameraRig = FindFirstObjectByType<CameraRig>();
            if (courier == null) courier = FindFirstObjectByType<CourierAnimator>();
            if (gps == null) gps = FindFirstObjectByType<GpsGuide>();
            if (performance == null) performance = FindFirstObjectByType<PerformanceMonitor>();
        }

        // ------------------------------------------------------------------
        // Startup flow
        // ------------------------------------------------------------------

        private IEnumerator SplashFlow()
        {
            Show(ScreenId.Splash);
            if (cameraRig != null) cameraRig.SetMenuShowcase(null);
            if (audioManager != null) audioManager.SetMusicState("menu");
            yield return new WaitForSecondsRealtime(splashSeconds);

            Show(ScreenId.Loading);
            yield return new WaitForSecondsRealtime(loadingSeconds);

            // Passive income is credited on collect; keep the amount so the
            // PassiveEarnings screen can display what was earned offline.
            PendingPassiveIncome = economy != null ? economy.CollectPassiveIncome() : 0;

            FlowComplete = true;
            if (save != null && save.RecoveredFromBackup)
            {
                Show(ScreenId.SaveRecovery);
            }
            else if (PendingPassiveIncome > 0)
            {
                Show(ScreenId.PassiveEarnings);
                if (audioManager != null) audioManager.Play("Cash");
            }
            else
            {
                Show(ScreenId.MainMenu);
            }
        }

        private void Show(ScreenId screen)
        {
            UIManager manager = ui != null ? ui : UIManager.Instance;
            if (manager != null) manager.Show(screen);
        }

        // ------------------------------------------------------------------
        // Settings / quality / vehicle
        // ------------------------------------------------------------------

        /// <summary>Applies saved volumes, accessibility flags and quality.</summary>
        public void ApplySettings()
        {
            SaveData data = save != null ? save.Data : null;
            if (data == null)
            {
                ApplyQuality(1);
                return;
            }
            if (audioManager != null) audioManager.SetVolumes(data);
            if (vfx != null) vfx.reducedMotion = data.reducedMotion;
            if (cameraRig != null) cameraRig.reducedMotion = data.reducedMotion;
            if (courier != null) courier.reducedMotion = data.reducedMotion;
            ApplyQuality(data.graphicsQuality);
            if (performance != null)
                performance.manualQualityCap = CurrentQuality;
        }

        /// <summary>Persists current settings after applying them.</summary>
        public void SaveSettings()
        {
            ApplySettings();
            if (save != null) save.Save();
        }

        /// <summary>
        /// Applies a graphics quality level (0 Low, 1 Medium, 2 High):
        /// Unity quality level (when it exists), shadows, LOD bias, pixel
        /// lights, anti-aliasing, target frame rate and traffic population.
        /// Does not write the save; use SetQuality for the settings screen.
        /// </summary>
        public void ApplyQuality(int quality)
        {
            int q = Mathf.Clamp(quality, 0, 2);
            CurrentQuality = q;

            if (q < QualitySettings.names.Length)
                QualitySettings.SetQualityLevel(q, true);

            // Reconstruction v1.1: presets genuinely differ in render
            // scale, shadow resolution/distance/cascades, MSAA and HDR
            // (applied to a runtime clone of the URP asset below, so the
            // authored asset on disk is never mutated by Play mode).
            switch (q)
            {
                case 0: // Low: stable 30 FPS target on weak devices
                    QualitySettings.shadows = UnityEngine.ShadowQuality.HardOnly;
                    QualitySettings.shadowDistance = 35f;
                    QualitySettings.lodBias = 0.7f;
                    QualitySettings.pixelLightCount = 0;
                    QualitySettings.antiAliasing = 0;
                    Application.targetFrameRate = 30;
                    break;
                case 2: // High
                    QualitySettings.shadows = UnityEngine.ShadowQuality.All;
                    QualitySettings.shadowDistance = 110f;
                    QualitySettings.lodBias = 1.5f;
                    QualitySettings.pixelLightCount = 2;
                    QualitySettings.antiAliasing = 4;
                    Application.targetFrameRate = 60;
                    break;
                default: // Medium
                    QualitySettings.shadows = UnityEngine.ShadowQuality.All;
                    QualitySettings.shadowDistance = 65f;
                    QualitySettings.lodBias = 1f;
                    QualitySettings.pixelLightCount = 1;
                    QualitySettings.antiAliasing = 2;
                    Application.targetFrameRate = 60;
                    break;
            }
            ApplyPipelinePreset(q);
            QualitySettings.anisotropicFiltering = q == 0
                ? AnisotropicFiltering.Disable
                : AnisotropicFiltering.Enable;

            if (traffic != null) traffic.ApplyQuality(q);
            if (performance != null)
            {
                if (performance.bootstrap == null) performance.bootstrap = this;
                performance.currentQuality = q;
            }
        }

        /// <summary>
        /// URP preset table (renderScale / shadow map / cascades /
        /// MSAA / HDR / soft shadows). Applied to a cloned pipeline
        /// asset so authored Mobile/PC assets stay untouched.
        /// </summary>
        private void ApplyPipelinePreset(int q)
        {
            var active = GraphicsSettings.currentRenderPipeline
                as UniversalRenderPipelineAsset;
            if (active == null) return;
            if (_pipelineClone == null)
            {
                _pipelineClone = Instantiate(active);
                _pipelineClone.name = active.name + "_RuntimePreset";
                GraphicsSettings.defaultRenderPipeline = _pipelineClone;
            }
            switch (q)
            {
                case 0:
                    _pipelineClone.renderScale = 0.65f;
                    _pipelineClone.shadowDistance = 35f;
                    _pipelineClone.shadowCascadeCount = 1;
                    _pipelineClone.mainLightShadowmapResolution = 1024;
                    _pipelineClone.msaaSampleCount = 1;
                    _pipelineClone.supportsHDR = false;
                    SetSoftShadows(false);
                    break;
                case 2:
                    _pipelineClone.renderScale = 1f;
                    _pipelineClone.shadowDistance = 110f;
                    _pipelineClone.shadowCascadeCount = 4;
                    _pipelineClone.mainLightShadowmapResolution = 2048;
                    _pipelineClone.msaaSampleCount = 4;
                    _pipelineClone.supportsHDR = true;
                    SetSoftShadows(true);
                    break;
                default:
                    _pipelineClone.renderScale = 0.85f;
                    _pipelineClone.shadowDistance = 65f;
                    _pipelineClone.shadowCascadeCount = 2;
                    _pipelineClone.mainLightShadowmapResolution = 2048;
                    _pipelineClone.msaaSampleCount = 2;
                    _pipelineClone.supportsHDR = true;
                    SetSoftShadows(true);
                    break;
            }
        }

        // supportsSoftShadows is read-only in the URP API; the backing
        // serialized field on our runtime clone is set via reflection.
        private void SetSoftShadows(bool soft)
        {
            if (_pipelineClone == null) return;
            var field = typeof(UniversalRenderPipelineAsset).GetField(
                "m_SoftShadowsSupported",
                System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Instance);
            if (field != null) field.SetValue(_pipelineClone, soft);
        }

        /// <summary>Settings-screen entry point: apply + persist quality.</summary>
        public void SetQuality(int quality)
        {
            ApplyQuality(quality);
            if (performance != null)
                performance.NotifyManualQuality(CurrentQuality);
            if (save != null && save.Data != null)
            {
                save.Data.graphicsQuality = CurrentQuality;
                save.Save();
            }
        }

        private void SelectSavedVehicle()
        {
            if (vehicle == null) return;
            if (vehicle.economy == null) vehicle.economy = economy;
            if (vehicle.courier == null) vehicle.courier = courier;
            VehicleType type = VehicleType.Bicycle;
            if (save != null && save.Data != null && !string.IsNullOrEmpty(save.Data.selectedVehicle))
            {
                VehicleType parsed;
                if (Enum.TryParse(save.Data.selectedVehicle, out parsed)) type = parsed;
            }
            vehicle.SetVehicle(type);
        }

        /// <summary>Garage/shop entry point: switch + persist the vehicle.</summary>
        public void SelectVehicle(VehicleType type)
        {
            if (vehicle != null) vehicle.SetVehicle(type);
            if (save != null && save.Data != null)
            {
                save.Data.selectedVehicle = type.ToString();
                save.Save();
            }
        }

        // ------------------------------------------------------------------
        // Pause / flow control (public, builder-wireable)
        // ------------------------------------------------------------------

        /// <summary>Central pause: timeScale, order timer, input, event.</summary>
        public void SetPaused(bool paused)
        {
            if (IsPaused == paused && Time.timeScale == (paused ? 0f : 1f)) return;
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (orders != null) orders.Paused = paused;
            if (input != null)
            {
                input.inputEnabled = !paused;
                if (paused) input.ClearTouch();
            }
            GameEvents.RaisePausedChanged(paused);
        }

        public void PauseGame()
        {
            SetPaused(true);
            Show(ScreenId.Pause);
        }

        public void ResumeGame()
        {
            SetPaused(false);
            UIManager manager = ui != null ? ui : UIManager.Instance;
            if (manager != null) manager.Back();
        }

        public void TogglePause()
        {
            if (IsPaused) ResumeGame();
            else PauseGame();
        }

        /// <summary>Enters gameplay HUD with explore music and live traffic.</summary>
        public void StartGameplay()
        {
            SetPaused(false);
            if (traffic != null) traffic.StartTraffic();
            if (audioManager != null) audioManager.SetMusicState("explore");
            if (cameraRig != null) { cameraRig.SetFollowMode(); cameraRig.SnapToTarget(); }
            if (gps != null) gps.RefreshNow();
            Show(ScreenId.Hud);
        }

        public void ReturnToMainMenu()
        {
            SetPaused(false);
            if (audioManager != null) audioManager.SetMusicState("menu");
            if (cameraRig != null) cameraRig.SetMenuShowcase(null);
            Show(ScreenId.MainMenu);
        }

        private void Update()
        {
            if (!FlowComplete || input == null) return;
            if (input.ConsumePause()) TogglePause();
            else if (input.ConsumeMap()) Show(ScreenId.CityMap);
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && save != null) save.Save();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && save != null) save.Save();
        }

        // ------------------------------------------------------------------
        // Central event reactions
        // ------------------------------------------------------------------

        private void SubscribeEvents()
        {
            if (_eventsSubscribed) return;
            _eventsSubscribed = true;
            GameEvents.OrderOffered += OnOrderOffered;
            GameEvents.OrderAccepted += OnOrderAccepted;
            GameEvents.OrderPickedUp += OnOrderPickedUp;
            GameEvents.OrderCompleted += OnOrderCompleted;
            GameEvents.OrderFailed += OnOrderFailed;
            GameEvents.ViolationRecorded += OnViolationRecorded;
            GameEvents.VehicleChanged += OnVehicleChanged;
        }

        private void UnsubscribeEvents()
        {
            if (!_eventsSubscribed) return;
            _eventsSubscribed = false;
            GameEvents.OrderOffered -= OnOrderOffered;
            GameEvents.OrderAccepted -= OnOrderAccepted;
            GameEvents.OrderPickedUp -= OnOrderPickedUp;
            GameEvents.OrderCompleted -= OnOrderCompleted;
            GameEvents.OrderFailed -= OnOrderFailed;
            GameEvents.ViolationRecorded -= OnViolationRecorded;
            GameEvents.VehicleChanged -= OnVehicleChanged;
        }

        private Vector3 PlayerPosition()
        {
            return vehicle != null ? vehicle.transform.position : Vector3.zero;
        }

        private void OnOrderOffered(Order order)
        {
            if (audioManager != null) audioManager.Play("Order");
        }

        private void OnOrderAccepted(Order order)
        {
            if (audioManager != null)
            {
                audioManager.Play("Accept");
                audioManager.SetMusicState("delivery");
            }
            if (gps != null) gps.RefreshNow();
        }

        private void OnOrderPickedUp(Order order)
        {
            if (courier != null) courier.Play("Pickup");
            if (audioManager != null) audioManager.Play("Pickup");
            if (vfx != null) vfx.PlayPickup(PlayerPosition());
            if (gps != null) gps.RefreshNow();
        }

        private void OnOrderCompleted(Order order)
        {
            if (courier != null) courier.Play("Celebrate");
            if (audioManager != null)
            {
                audioManager.Play("Success");
                audioManager.Play("Cash");
                audioManager.SetMusicState("explore");
            }
            if (vfx != null) vfx.PlayDelivery(PlayerPosition());
            if (gps != null) gps.RefreshNow();
        }

        private void OnOrderFailed(Order order)
        {
            if (audioManager != null)
            {
                audioManager.Play("Fail");
                audioManager.SetMusicState("explore");
            }
            if (gps != null) gps.RefreshNow();
        }

        private void OnViolationRecorded(ViolationRecord record)
        {
            if (audioManager != null) audioManager.Play("Violation");
            if (cameraRig != null) cameraRig.Shake(0.35f);
            if (vfx != null) vfx.PlayViolation(PlayerPosition(), record.type, record.fine);
            Vibrate();
        }

        private void OnVehicleChanged(VehicleType type)
        {
            if (cameraRig != null) cameraRig.Recenter();
        }

        private void Vibrate()
        {
            if (save != null && save.Data != null && save.Data.vibration)
            {
#if UNITY_ANDROID || UNITY_IOS
                Handheld.Vibrate();
#endif
            }
        }
    }
}
