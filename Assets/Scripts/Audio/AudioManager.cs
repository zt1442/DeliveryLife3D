using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace DeliveryLife
{
    /// <summary>
    /// Professional procedural audio (polished vertical slice). All clips
    /// are synthesized once (original, no audio assets) and peak-normalized
    /// with a soft limiter, so nothing clips.
    ///
    /// Music (distinct loops, 1.2 s crossfades): MenuMusic cheerful theme
    /// (C-G-Am-F, melody + bass + light drums), ExploreMusic relaxed urban,
    /// DeliveryMusic upbeat driving loop plus a separate TensionLoop layer
    /// whose level follows deadline urgency (SetDeadlineUrgency, or auto
    /// from the active order), GarageMusic soft indoor electronic.
    /// States: menu / explore / delivery / garage (restaurant/hq alias).
    ///
    /// SFX inventory vs GDD (see RequiredCues): UI click/open/close/back/
    /// select, order incoming/accept/decline/cancel, waypoint/route/
    /// arrival, pickup/handover/greeting/doorbell/kitchen, success/fail
    /// stingers, cash/coins/purchase/insufficient, violation buzz/fine,
    /// level-up/achievement/unlock/hire/income, bell/chain/pedal/brake/
    /// tires/horn/indicator/ignition/door, drone takeoff/land/battery,
    /// footsteps/mount/crossing signal, splash sting, countdown warning,
    /// per-vehicle loops (bicycle chain, e-bike whine, scooter/motorcycle/
    /// car/van engines, drone propeller) and city ambience (traffic bed +
    /// birds). One-shots: pooled 12 sources, per-cue cooldowns so alerts
    /// never stack intrusively, spatial option via PlayAt.
    ///
    /// Mixer: builder groups (Music/SFX/Vehicle/Environment/Voice) are
    /// used when wired and SetVolumes drives the exposed dB parameters;
    /// without a mixer the volume fields are applied directly — identical
    /// audible behaviour, persisted via SaveData.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Builder-wired (mixer optional)")]
        public AudioMixer mixer;
        public AudioMixerGroup musicGroup;
        public AudioMixerGroup sfxGroup;
        public AudioMixerGroup vehicleGroup;
        public AudioMixerGroup environmentGroup;
        public AudioMixerGroup voiceGroup;
        public VehicleController vehicle;
        public SaveService save;

        [Header("Volumes 0..1 (mirrors SaveData; SetVolumes updates)")]
        public float musicVolume = 0.8f;
        public float sfxVolume = 0.8f;
        public float vehicleVolume = 0.8f;
        public float environmentVolume = 0.8f;
        public float voiceVolume = 0.8f;

        [Header("Mix")]
        public float musicCrossfadeSeconds = 1.2f;
        public float tensionMaxVolume = 0.5f;

        [SerializeField] private OrderManager orders;

        public string MusicState { get { return _musicState; } }
        public bool IsInitialized { get { return _initialized; } }
        public int CueCount { get { return _clips.Count; } }
        public float DeadlineUrgency { get { return _urgency; } }

        /// <summary>Every cue the GDD inventory requires (QAHarness checks).</summary>
        public static readonly string[] RequiredCues =
        {
            "Click", "Open", "Close", "Back", "Select",
            "Order", "Accept", "Decline", "Cancel",
            "Waypoint", "RouteUpdate", "Arrival",
            "Pickup", "Handover", "Greeting", "Doorbell", "Kitchen",
            "Success", "Fail", "Violation", "Fine",
            "Cash", "Coins", "Purchase", "InsufficientFunds",
            "LevelUp", "Achievement", "Unlock", "Hire", "Income",
            "Bell", "Chain", "Pedal", "Brake", "Tires", "Horn", "Indicator",
            "Ignition", "Door", "DroneTakeoff", "DroneLand", "BatteryWarning",
            "Footstep", "Mount", "CrossingSignal", "SplashSting", "CountdownWarning",
            "MenuMusic", "ExploreMusic", "DeliveryMusic", "GarageMusic", "TensionLoop",
            "AmbienceLoop", "BicycleLoop", "EBikeLoop", "ScooterLoop",
            "MotorcycleLoop", "CarLoop", "VanLoop", "DroneLoop", "EngineLoop",
            "MusicLoop"
        };

        private const int SampleRate = 44100;
        private const int OneShotPoolSize = 12;

        private readonly Dictionary<string, AudioClip> _clips =
            new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _peaks =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _lastPlayed =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly AudioSource[] _oneShots = new AudioSource[OneShotPoolSize];
        private int _oneShotIndex;
        private AudioSource _musicA, _musicB, _tension, _ambience, _engine;
        private bool _musicOnA = true;
        private string _musicState = "menu";
        // Browser autoplay policy: WebGL AudioContext starts suspended
        // until a user gesture. Music is deferred until first pointer/
        // key interaction, then the pending state starts (Unity also
        // resumes the context on gesture; this avoids silent-playing
        // sources and a volume pop).
        private bool _audioUnlocked;
        private string _pendingMusicState;
        private float _musicTargetVolume = 0.55f;
        private float _urgency;
        private float _urgencyOverride = -1f;
        private float _engineLevel;
        private VehicleType _engineVehicle = (VehicleType)(-1);
        private bool _wasBraking;
        private bool _initialized;
        private bool _createdSources;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Synthesizes clips + builds sources (idempotent). Public so the
        /// editor QA harness can verify the cue inventory without Play mode.
        /// </summary>
        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            SynthesizeClips();
            BuildSources();
            AudioClip music = GetClip(MusicClipForState(_musicState));
            if (music != null)
            {
                _musicA.clip = music;
                _musicA.volume = musicVolume * _musicTargetVolume;
                _musicA.Play();
            }
            AudioClip tension = GetClip("TensionLoop");
            if (tension != null) { _tension.clip = tension; _tension.volume = 0f; _tension.Play(); }
            AudioClip ambience = GetClip("AmbienceLoop");
            if (ambience != null) { _ambience.clip = ambience; _ambience.Play(); }
            ApplyVolumes();
        }

        /// <summary>
        /// Editor-test cleanup: destroys synthesized clips/sources created by
        /// EnsureInitialized so a harness run leaves the scene untouched.
        /// </summary>
        public void ReleaseSynthesizedForTest()
        {
            if (!_initialized) return;
            foreach (KeyValuePair<string, AudioClip> pair in _clips)
                if (pair.Value != null) DestroyImmediate(pair.Value);
            _clips.Clear();
            _peaks.Clear();
            if (_createdSources)
            {
                for (int i = transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = transform.GetChild(i);
                    if (child.name.StartsWith("Audio_", StringComparison.Ordinal))
                        DestroyImmediate(child.gameObject);
                }
            }
            _musicA = _musicB = _tension = _ambience = _engine = null;
            for (int i = 0; i < _oneShots.Length; i++) _oneShots[i] = null;
            _initialized = false;
            _createdSources = false;
        }

        // ------------------------------------------------------------ public
        public void Play(string cue) { PlayInternal(cue, Vector3.zero, false); }
        public void PlayAt(string cue, Vector3 position) { PlayInternal(cue, position, true); }

        public bool HasCue(string cue)
        {
            return cue != null && _clips.ContainsKey(CanonicalCue(cue));
        }

        /// <summary>Peak amplitude 0..1 of a synthesized cue (-1 if missing).</summary>
        public float GetClipPeak(string cue)
        {
            float peak;
            return cue != null && _peaks.TryGetValue(CanonicalCue(cue), out peak) ? peak : -1f;
        }

        public AudioClip GetClip(string cue)
        {
            if (cue == null) return null;
            AudioClip clip;
            return _clips.TryGetValue(CanonicalCue(cue), out clip) ? clip : null;
        }

        /// <summary>Aliases so UI/bootstrap callers can use natural names.</summary>
        public static string CanonicalCue(string cue)
        {
            if (string.IsNullOrEmpty(cue)) return cue;
            switch (cue.ToLowerInvariant())
            {
                case "ui_click": case "tap": return "Click";
                case "ui_open": case "panelopen": return "Open";
                case "ui_close": case "panelclose": return "Close";
                case "orderincoming": case "incoming": return "Order";
                case "orderaccept": return "Accept";
                case "handoverdone": return "Handover";
                case "successsting": return "Success";
                case "failsting": case "failure": return "Fail";
                case "buzz": case "warning": return "Violation";
                case "register": case "cashregister": return "Cash";
                case "coin": return "Coins";
                case "insufficient": case "error": return "InsufficientFunds";
                case "levelup": return "LevelUp";
                default: return cue;
            }
        }

        private static float CooldownFor(string cue)
        {
            switch (cue)
            {
                case "Click": case "Select": return 0.04f;
                case "Violation": case "CountdownWarning": return 0.9f;
                case "Order": return 1.5f;
                case "Bell": case "Horn": return 0.35f;
                case "Brake": return 1.2f;
                case "Footstep": case "Pedal": case "Chain": return 0.18f;
                default: return 0.12f;
            }
        }

        private void PlayInternal(string cue, Vector3 position, bool positional)
        {
            if (string.IsNullOrEmpty(cue)) return;
            EnsureInitialized();
            string key = CanonicalCue(cue);
            AudioClip clip = GetClip(key);
            if (clip == null) return;

            float now = Time.unscaledTime;
            float last;
            if (_lastPlayed.TryGetValue(key, out last) && now - last < CooldownFor(key))
                return; // limit repeated alerts (GDD)
            _lastPlayed[key] = now;

            // Prefer an idle pooled source; steal round-robin otherwise.
            AudioSource source = null;
            for (int i = 0; i < OneShotPoolSize; i++)
            {
                AudioSource candidate = _oneShots[(_oneShotIndex + i) % OneShotPoolSize];
                if (candidate != null && !candidate.isPlaying) { source = candidate; break; }
            }
            if (source == null) source = _oneShots[_oneShotIndex];
            _oneShotIndex = (_oneShotIndex + 1) % OneShotPoolSize;
            if (source == null) return;

            source.transform.position = positional ? position : transform.position;
            source.spatialBlend = positional ? 0.85f : 0f;
            source.pitch = UnityEngine.Random.Range(0.98f, 1.02f);
            source.volume = CueVolume(key);
            source.PlayOneShot(clip);
        }

        private float CueVolume(string cue)
        {
            switch (cue)
            {
                case "Greeting": case "Kitchen": case "Doorbell":
                    return voiceVolume * 0.9f;
                case "Bell": case "Chain": case "Pedal": case "Brake": case "Tires":
                case "Horn": case "Indicator": case "Ignition": case "Door":
                case "DroneTakeoff": case "DroneLand": case "BatteryWarning":
                    return vehicleVolume;
                case "Footstep": case "CrossingSignal":
                    return environmentVolume;
                default:
                    return sfxVolume;
            }
        }

        /// <summary>
        /// Music states: menu / explore / delivery / garage (restaurant,
        /// hq alias garage). Crossfades between two sources.
        /// </summary>
        public void SetMusicState(string state)
        {
            if (string.IsNullOrEmpty(state)) return;
            EnsureInitialized();
            string normalized = state.ToLowerInvariant();
            if (normalized == "restaurant" || normalized == "hq") normalized = "garage";
            if (normalized != "menu" && normalized != "explore"
                && normalized != "delivery" && normalized != "garage")
                normalized = "menu";
            if (!_audioUnlocked && Application.platform == RuntimePlatform.WebGLPlayer)
            {
                _pendingMusicState = normalized;
                _musicState = normalized;
                return;
            }
            if (normalized == _musicState && _musicA != null && _musicA.clip != null
                && (_musicA.isPlaying || _musicB.isPlaying))
                return;
            _musicState = normalized;
            _musicTargetVolume = normalized == "delivery" ? 0.8f
                : normalized == "explore" ? 0.62f
                : normalized == "garage" ? 0.45f : 0.55f;
            if (normalized != "delivery") _urgencyOverride = -1f;

            AudioClip clip = GetClip(MusicClipForState(normalized));
            AudioSource incoming = _musicOnA ? _musicB : _musicA;
            AudioSource outgoing = _musicOnA ? _musicA : _musicB;
            if (incoming == null || clip == null) return;
            if (incoming.clip != clip) incoming.clip = clip;
            incoming.volume = 0f;
            incoming.pitch = 1f;
            if (!incoming.isPlaying) incoming.Play();
            if (outgoing != null && !outgoing.isPlaying && outgoing.volume <= 0.001f)
                outgoing.volume = 0f;
            _musicOnA = !_musicOnA;
        }

        private static string MusicClipForState(string state)
        {
            switch (state)
            {
                case "delivery": return "DeliveryMusic";
                case "explore": return "ExploreMusic";
                case "garage": return "GarageMusic";
                default: return "MenuMusic";
            }
        }

        /// <summary>0..1 deadline tension layer level; -1 restores auto.</summary>
        public void SetDeadlineUrgency(float urgency)
        {
            _urgencyOverride = urgency < 0f ? -1f : Mathf.Clamp01(urgency);
        }

        public void SetVolumes(SaveData data)
        {
            if (data == null) return;
            musicVolume = Mathf.Clamp01(data.musicVolume);
            sfxVolume = Mathf.Clamp01(data.sfxVolume);
            vehicleVolume = Mathf.Clamp01(data.vehicleVolume);
            environmentVolume = Mathf.Clamp01(data.environmentVolume);
            voiceVolume = Mathf.Clamp01(data.voiceVolume);
            ApplyVolumes();
        }

        public void ApplyVolumes()
        {
            if (_ambience != null) _ambience.volume = environmentVolume * 0.55f;
            if (mixer != null)
            {
                mixer.SetFloat("MusicVolume", ToDecibels(musicVolume));
                mixer.SetFloat("SFXVolume", ToDecibels(sfxVolume));
                mixer.SetFloat("VehicleVolume", ToDecibels(vehicleVolume));
                mixer.SetFloat("EnvironmentVolume", ToDecibels(environmentVolume));
                mixer.SetFloat("VoiceVolume", ToDecibels(voiceVolume));
            }
        }

        private static float ToDecibels(float linear)
        {
            return linear <= 0.001f ? -80f : Mathf.Log10(linear) * 20f;
        }

        // ------------------------------------------------------------ update
        private void Update()
        {
            if (!_initialized) return;
            float dt = Time.unscaledDeltaTime;

            if (!_audioUnlocked
                && (Input.GetMouseButtonDown(0) || Input.touchCount > 0
                    || Input.anyKeyDown))
            {
                _audioUnlocked = true;
                if (!string.IsNullOrEmpty(_pendingMusicState))
                {
                    string pending = _pendingMusicState;
                    _pendingMusicState = null;
                    _musicState = "";
                    SetMusicState(pending);
                }
            }

            AudioSource active = _musicOnA ? _musicA : _musicB;
            AudioSource fading = _musicOnA ? _musicB : _musicA;
            float target = musicVolume * _musicTargetVolume;
            float fadeRate = dt / Mathf.Max(0.05f, musicCrossfadeSeconds);
            if (active != null)
                active.volume = Mathf.MoveTowards(active.volume, target, fadeRate);
            if (fading != null && fading.volume > 0f)
            {
                fading.volume = Mathf.MoveTowards(fading.volume, 0f, fadeRate);
                if (fading.volume <= 0.001f && fading.isPlaying) fading.Pause();
            }

            UpdateTension(dt);
            UpdateEngine(dt);
            UpdateBrakeCue();
        }

        private void UpdateTension(float dt)
        {
            float wanted = 0f;
            if (_urgencyOverride >= 0f)
            {
                wanted = _urgencyOverride;
            }
            else if (_musicState == "delivery")
            {
                if (orders == null) orders = OrderManager.Instance;
                if (orders != null && orders.Current != null && orders.HasActiveOrder)
                {
                    float remaining = orders.Current.timeRemaining;
                    wanted = remaining >= 30f ? 0f
                        : Mathf.Clamp01(1f - remaining / 30f);
                }
            }
            _urgency = Mathf.MoveTowards(_urgency, wanted, dt * 0.8f);
            if (_tension != null)
                _tension.volume = musicVolume * tensionMaxVolume * _urgency;
        }

        private void UpdateEngine(float dt)
        {
            if (_engine == null) return;
            bool hasVehicle = vehicle != null && vehicle.HasVehicle;
            if (hasVehicle && vehicle.CurrentType != _engineVehicle)
            {
                _engineVehicle = vehicle.CurrentType;
                AudioClip clip = GetClip(VehicleLoopFor(_engineVehicle));
                if (clip != null && _engine.clip != clip)
                {
                    _engine.clip = clip;
                    if (!_engine.isPlaying) _engine.Play();
                }
            }
            float speedNorm = hasVehicle ? vehicle.SpeedNormalized : 0f;
            bool bicycleLike = _engineVehicle == VehicleType.Bicycle
                || _engineVehicle == VehicleType.EBike;
            float targetLevel = !hasVehicle ? 0f
                : bicycleLike ? speedNorm * 0.75f          // chain only while moving
                : 0.2f + 0.62f * speedNorm;                // idle + rev
            _engineLevel = Mathf.MoveTowards(_engineLevel, targetLevel, dt * 2.5f);
            _engine.volume = vehicleVolume * _engineLevel;
            _engine.pitch = _engineVehicle == VehicleType.Drone
                ? 0.9f + speedNorm * 0.5f
                : 0.78f + speedNorm * 1.25f;
            if (_engineLevel > 0.001f && !_engine.isPlaying) _engine.Play();
        }

        private static string VehicleLoopFor(VehicleType type)
        {
            switch (type)
            {
                case VehicleType.Bicycle: return "BicycleLoop";
                case VehicleType.EBike: return "EBikeLoop";
                case VehicleType.Scooter: return "ScooterLoop";
                case VehicleType.Motorcycle: return "MotorcycleLoop";
                case VehicleType.Car: return "CarLoop";
                case VehicleType.Van: return "VanLoop";
                case VehicleType.Drone: return "DroneLoop";
                default: return "EngineLoop";
            }
        }

        private void UpdateBrakeCue()
        {
            if (vehicle == null) return;
            bool braking = vehicle.brakeInput && vehicle.SpeedMs > 3f;
            if (braking && !_wasBraking) Play("Brake");
            _wasBraking = vehicle.brakeInput;
        }

        // ------------------------------------------------------------ sources
        private void BuildSources()
        {
            _musicA = MakeSource("Audio_MusicA", musicGroup, true);
            _musicB = MakeSource("Audio_MusicB", musicGroup, true);
            _musicB.volume = 0f;
            _tension = MakeSource("Audio_Tension", musicGroup, true);
            _tension.volume = 0f;
            _ambience = MakeSource("Audio_Ambience", environmentGroup, true);
            _engine = MakeSource("Audio_Engine", vehicleGroup, true);
            _engine.volume = 0f;
            for (int i = 0; i < OneShotPoolSize; i++)
                _oneShots[i] = MakeSource("Audio_OneShot" + i, sfxGroup, false);
            _createdSources = true;
        }

        private AudioSource MakeSource(string sourceName, AudioMixerGroup group, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            if (group != null) source.outputAudioMixerGroup = group;
            return source;
        }

        // ---------------------------------------------------------- synthesis
        private enum Wave { Sine, Triangle, Square, Saw }

        private void SynthesizeClips()
        {
            // UI / orders.
            AddClip("Click", Tones(new[] { 920f }, new[] { 0.05f }, 0.45f, Wave.Triangle));
            AddClip("Open", Tones(new[] { 587f, 880f }, new[] { 0.07f, 0.12f }, 0.5f, Wave.Triangle));
            AddClip("Close", Tones(new[] { 880f, 587f }, new[] { 0.07f, 0.12f }, 0.5f, Wave.Triangle));
            AddClip("Back", Tones(new[] { 659f, 494f }, new[] { 0.07f, 0.11f }, 0.5f, Wave.Triangle));
            AddClip("Select", Tones(new[] { 784f, 1047f }, new[] { 0.06f, 0.1f }, 0.5f, Wave.Sine));
            AddClip("Order", Tones(new[] { 659f, 880f, 659f, 880f },
                new[] { 0.11f, 0.14f, 0.11f, 0.2f }, 0.55f, Wave.Sine));
            AddClip("Accept", Tones(new[] { 523f, 659f, 784f },
                new[] { 0.09f, 0.09f, 0.18f }, 0.55f, Wave.Triangle));
            AddClip("Decline", Tones(new[] { 494f, 392f }, new[] { 0.1f, 0.16f }, 0.5f, Wave.Sine));
            AddClip("Cancel", Tones(new[] { 440f, 349f, 262f },
                new[] { 0.1f, 0.1f, 0.2f }, 0.5f, Wave.Sine));
            // Navigation / delivery.
            AddClip("Waypoint", Tones(new[] { 1047f }, new[] { 0.09f }, 0.45f, Wave.Sine));
            AddClip("RouteUpdate", Tones(new[] { 784f, 988f },
                new[] { 0.07f, 0.11f }, 0.45f, Wave.Sine));
            AddClip("Arrival", Tones(new[] { 784f, 1047f, 1319f },
                new[] { 0.09f, 0.09f, 0.2f }, 0.55f, Wave.Triangle));
            AddClip("Pickup", Tones(new[] { 587f, 880f, 1175f },
                new[] { 0.08f, 0.08f, 0.16f }, 0.55f, Wave.Sine));
            AddClip("Handover", Tones(new[] { 880f, 1175f, 1568f },
                new[] { 0.08f, 0.08f, 0.2f }, 0.55f, Wave.Triangle));
            AddClip("Greeting", Tones(new[] { 523f, 659f }, new[] { 0.12f, 0.18f }, 0.45f, Wave.Sine));
            AddClip("Doorbell", Bell(1319f, 0.8f));
            AddClip("Kitchen", NoiseBurst(0.5f, 0.18f, 0.02f, 0.5f, 777));
            // Results / economy.
            AddClip("Success", ChordSting(new[] { 523f, 659f, 784f, 1047f }, 0.9f, true));
            AddClip("Fail", Tones(new[] { 392f, 330f, 262f },
                new[] { 0.18f, 0.18f, 0.38f }, 0.55f, Wave.Sine));
            AddClip("Violation", Buzz(0.38f));
            AddClip("Fine", Tones(new[] { 220f, 185f }, new[] { 0.14f, 0.24f }, 0.55f, Wave.Square));
            AddClip("Cash", CashRegister());
            AddClip("Coins", Tones(new[] { 1568f, 2093f, 2637f },
                new[] { 0.06f, 0.06f, 0.18f }, 0.5f, Wave.Sine));
            AddClip("Purchase", CashRegister());
            AddClip("InsufficientFunds", Tones(new[] { 185f, 185f },
                new[] { 0.13f, 0.2f }, 0.55f, Wave.Square));
            AddClip("LevelUp", Tones(new[] { 523f, 659f, 784f, 1047f, 1319f, 1568f },
                new[] { 0.1f, 0.1f, 0.1f, 0.1f, 0.1f, 0.36f }, 0.6f, Wave.Triangle));
            AddClip("Achievement", ChordSting(new[] { 659f, 880f, 1109f, 1319f }, 0.8f, true));
            AddClip("Unlock", Tones(new[] { 440f, 660f, 880f, 1320f },
                new[] { 0.09f, 0.09f, 0.09f, 0.24f }, 0.55f, Wave.Triangle));
            AddClip("Hire", Tones(new[] { 587f, 740f, 880f },
                new[] { 0.09f, 0.09f, 0.2f }, 0.5f, Wave.Triangle));
            AddClip("Income", Tones(new[] { 988f, 1319f, 1760f },
                new[] { 0.07f, 0.07f, 0.22f }, 0.5f, Wave.Sine));
            AddClip("SplashSting", ChordSting(new[] { 392f, 523f, 659f, 784f }, 1.1f, true));
            AddClip("CountdownWarning", Tones(new[] { 988f, 988f },
                new[] { 0.09f, 0.14f }, 0.55f, Wave.Square));
            // Vehicles / world.
            AddClip("Bell", Bell(2093f, 0.7f));
            AddClip("Chain", NoiseBurst(0.22f, 0.3f, 0.005f, 0.35f, 4242));
            AddClip("Pedal", NoiseBurst(0.14f, 0.22f, 0.005f, 0.3f, 5151));
            AddClip("Brake", BrakeSqueal());
            AddClip("Tires", NoiseBurst(0.4f, 0.16f, 0.06f, 0.3f, 6161));
            AddClip("Horn", Horn(0.45f));
            AddClip("Indicator", Tones(new[] { 1568f }, new[] { 0.05f }, 0.4f, Wave.Square));
            AddClip("Ignition", Ignition());
            AddClip("Door", NoiseBurst(0.28f, 0.5f, 0.01f, 0.6f, 7171));
            AddClip("DroneTakeoff", Sweep(220f, 880f, 0.9f, 0.4f));
            AddClip("DroneLand", Sweep(880f, 220f, 0.9f, 0.4f));
            AddClip("BatteryWarning", Tones(new[] { 1175f, 1175f, 1175f },
                new[] { 0.09f, 0.09f, 0.16f }, 0.5f, Wave.Square));
            AddClip("Footstep", NoiseBurst(0.1f, 0.4f, 0.004f, 0.35f, 8181));
            AddClip("Mount", NoiseBurst(0.3f, 0.25f, 0.02f, 0.4f, 9191));
            AddClip("CrossingSignal", Tones(new[] { 1319f, 1319f },
                new[] { 0.08f, 0.12f }, 0.4f, Wave.Sine));

            // Music + loops.
            AddClip("MenuMusic", Song(MenuChords, 96f, 0.30f, 0.16f, true, 0));
            AddClip("ExploreMusic", Song(ExploreChords, 82f, 0.22f, 0.10f, false, 1));
            AddClip("DeliveryMusic", Song(DeliveryChords, 126f, 0.30f, 0.20f, true, 2));
            AddClip("GarageMusic", Song(GarageChords, 88f, 0.20f, 0.10f, false, 3));
            AddClip("MusicLoop", GetClip("MenuMusic")); // legacy alias
            AddClip("TensionLoop", Tension());
            AddClip("AmbienceLoop", Ambience());
            AddClip("BicycleLoop", ChainLoop());
            AddClip("EBikeLoop", MotorLoop(110f, 0.35f, true));
            AddClip("ScooterLoop", MotorLoop(82.5f, 0.5f, false));
            AddClip("MotorcycleLoop", MotorLoop(68.75f, 0.65f, false));
            AddClip("CarLoop", MotorLoop(55f, 0.55f, false));
            AddClip("VanLoop", MotorLoop(49.5f, 0.6f, false));
            AddClip("DroneLoop", DroneLoopClip());
            AddClip("EngineLoop", GetClip("CarLoop")); // legacy alias
        }

        private static readonly float[][] MenuChords =
        {
            new[] { 261.6f, 329.6f, 392f }, new[] { 196f, 246.9f, 293.7f },
            new[] { 220f, 261.6f, 329.6f }, new[] { 174.6f, 220f, 261.6f }
        };
        private static readonly float[][] ExploreChords =
        {
            new[] { 220f, 261.6f, 329.6f }, new[] { 174.6f, 220f, 261.6f },
            new[] { 261.6f, 329.6f, 392f }, new[] { 196f, 246.9f, 293.7f }
        };
        private static readonly float[][] DeliveryChords =
        {
            new[] { 261.6f, 329.6f, 392f }, new[] { 174.6f, 220f, 261.6f },
            new[] { 196f, 246.9f, 293.7f }, new[] { 220f, 261.6f, 329.6f }
        };
        private static readonly float[][] GarageChords =
        {
            new[] { 293.7f, 349.2f, 440f }, new[] { 246.9f, 293.7f, 370f },
            new[] { 220f, 277.2f, 329.6f }, new[] { 196f, 246.9f, 293.7f }
        };

        private void AddClip(string cue, AudioClip clip)
        {
            if (clip == null) return;
            // Aliased clips (MusicLoop/EngineLoop) share an existing clip
            // object: copy its measured peak instead of the last-made one.
            float peak = _lastPeak;
            foreach (KeyValuePair<string, AudioClip> pair in _clips)
            {
                float existing;
                if (pair.Value == clip && _peaks.TryGetValue(pair.Key, out existing))
                {
                    peak = existing;
                    break;
                }
            }
            clip.name = cue;
            _clips[cue] = clip;
            _peaks[cue] = peak;
        }

        private static float WaveSample(Wave wave, float phase)
        {
            switch (wave)
            {
                case Wave.Triangle:
                    float frac = phase - Mathf.Floor(phase);
                    return frac < 0.5f ? frac * 4f - 1f : 3f - frac * 4f;
                case Wave.Square:
                    return Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? 0.55f : -0.55f;
                case Wave.Saw:
                    return 2f * (phase - Mathf.Floor(0.5f + phase));
                default:
                    return Mathf.Sin(phase * Mathf.PI * 2f);
            }
        }

        private AudioClip Tones(float[] freqs, float[] durations, float volume, Wave wave)
        {
            float total = 0f;
            for (int i = 0; i < durations.Length; i++) total += durations[i];
            float[] data = new float[Mathf.Max(1, Mathf.RoundToInt(total * SampleRate))];
            int offset = 0;
            for (int n = 0; n < freqs.Length; n++)
            {
                int count = Mathf.RoundToInt(durations[n] * SampleRate);
                for (int i = 0; i < count && offset + i < data.Length; i++)
                {
                    float t = (float)i / SampleRate;
                    float env = Envelope(i, count, 0.008f, 0.4f);
                    data[offset + i] = (WaveSample(wave, freqs[n] * t)
                        + 0.22f * Mathf.Sin(freqs[n] * 2f * t * Mathf.PI * 2f))
                        * env * volume * 0.8f;
                }
                offset += count;
            }
            return MakeClip(data, 0.89f);
        }

        private static float Envelope(int index, int count, float attackSeconds, float decayFraction)
        {
            float attack = Mathf.Max(1f, attackSeconds * SampleRate);
            float a = Mathf.Clamp01(index / attack);
            float decayStart = count * (1f - decayFraction);
            float d = index <= decayStart ? 1f
                : 1f - (index - decayStart) / Mathf.Max(1f, count - decayStart);
            return a * Mathf.Clamp01(d);
        }

        private AudioClip ChordSting(float[] freqs, float seconds, bool rising)
        {
            int samples = Mathf.RoundToInt(seconds * SampleRate);
            float[] data = new float[samples];
            for (int n = 0; n < freqs.Length; n++)
            {
                int start = Mathf.RoundToInt(n * 0.09f * SampleRate);
                for (int i = start; i < samples; i++)
                {
                    float t = (float)(i - start) / SampleRate;
                    float env = Mathf.Exp(-t * (rising ? 3.2f : 4f));
                    data[i] += (WaveSample(Wave.Triangle, freqs[n] * t)
                        + 0.3f * Mathf.Sin(freqs[n] * 2f * t * Mathf.PI * 2f)) * env * 0.32f;
                }
            }
            return MakeClip(data, 0.89f);
        }

        private AudioClip Bell(float freq, float seconds)
        {
            int samples = Mathf.RoundToInt(seconds * SampleRate);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                data[i] = (Mathf.Sin(freq * t * Mathf.PI * 2f)
                    + 0.4f * Mathf.Sin(freq * 2.76f * t * Mathf.PI * 2f)
                    + 0.15f * Mathf.Sin(freq * 5.4f * t * Mathf.PI * 2f))
                    * Mathf.Exp(-t * 6f) * 0.45f;
            }
            return MakeClip(data, 0.89f);
        }

        private AudioClip Buzz(float seconds)
        {
            int samples = Mathf.RoundToInt(seconds * SampleRate);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float gate = (i / (SampleRate / 14)) % 2 == 0 ? 1f : 0.35f;
                data[i] = WaveSample(Wave.Square, 196f * t) * gate
                    * Envelope(i, samples, 0.01f, 0.3f) * 0.6f;
            }
            return MakeClip(data, 0.89f);
        }

        private AudioClip CashRegister()
        {
            // Mechanical clunk + coin arpeggio.
            float[] data = new float[Mathf.RoundToInt(0.55f * SampleRate)];
            var rng = new System.Random(2024);
            float smoothed = 0f;
            int clunk = Mathf.RoundToInt(0.09f * SampleRate);
            for (int i = 0; i < clunk; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                smoothed += (white - smoothed) * 0.25f;
                data[i] = smoothed * Envelope(i, clunk, 0.004f, 0.7f) * 0.7f;
            }
            float[] freqs = { 1319f, 1568f, 2093f, 2637f };
            for (int n = 0; n < freqs.Length; n++)
            {
                int start = clunk + Mathf.RoundToInt(n * 0.06f * SampleRate);
                int count = Mathf.RoundToInt(0.24f * SampleRate);
                for (int i = 0; i < count && start + i < data.Length; i++)
                {
                    float t = (float)i / SampleRate;
                    data[start + i] += Mathf.Sin(freqs[n] * t * Mathf.PI * 2f)
                        * Mathf.Exp(-t * 11f) * 0.4f;
                }
            }
            return MakeClip(data, 0.89f);
        }

        private AudioClip NoiseBurst(float seconds, float smoothing, float attack,
            float volume, int seed)
        {
            int samples = Mathf.RoundToInt(seconds * SampleRate);
            float[] data = new float[samples];
            var rng = new System.Random(seed);
            float smoothed = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                smoothed += (white - smoothed) * Mathf.Clamp01(smoothing);
                data[i] = smoothed * Envelope(i, samples, attack, 0.65f) * volume * 1.6f;
            }
            return MakeClip(data, 0.89f);
        }

        private AudioClip BrakeSqueal()
        {
            int samples = Mathf.RoundToInt(0.55f * SampleRate);
            float[] data = new float[samples];
            var rng = new System.Random(3131);
            float smoothed = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float freq = 2400f - 700f * (i / (float)samples);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                smoothed += (white - smoothed) * 0.08f;
                data[i] = (Mathf.Sin(freq * t * Mathf.PI * 2f) * 0.22f + smoothed * 0.5f)
                    * Envelope(i, samples, 0.03f, 0.5f);
            }
            return MakeClip(data, 0.8f);
        }

        private AudioClip Horn(float seconds)
        {
            int samples = Mathf.RoundToInt(seconds * SampleRate);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                data[i] = (WaveSample(Wave.Square, 370f * t) * 0.5f
                    + WaveSample(Wave.Square, 466f * t) * 0.5f)
                    * Envelope(i, samples, 0.02f, 0.25f) * 0.5f;
            }
            return MakeClip(data, 0.89f);
        }

        private AudioClip Ignition()
        {
            int samples = Mathf.RoundToInt(0.8f * SampleRate);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float freq = t < 0.45f ? 55f + 30f * Mathf.Sin(t * 40f) : 55f + (t - 0.45f) * 160f;
                data[i] = WaveSample(Wave.Saw, freq * t) * 0.3f
                    * Envelope(i, samples, 0.02f, 0.35f);
            }
            return MakeClip(data, 0.89f);
        }

        private AudioClip Sweep(float fromFreq, float toFreq, float seconds, float volume)
        {
            int samples = Mathf.RoundToInt(seconds * SampleRate);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float freq = Mathf.Lerp(fromFreq, toFreq, t);
                phase += freq / SampleRate;
                data[i] = (Mathf.Sin(phase * Mathf.PI * 2f)
                    + 0.4f * Mathf.Sin(phase * 2f * Mathf.PI * 2f))
                    * Envelope(i, samples, 0.05f, 0.4f) * volume;
            }
            return MakeClip(data, 0.89f);
        }

        /// <summary>
        /// Four-chord loop: pad + bass pattern + plucked melody arpeggio +
        /// optional light drums (kick/hat). Two passes of the progression
        /// with a varied melody octave so the loop feels composed.
        /// </summary>
        private AudioClip Song(float[][] chords, float bpm, float melodyVol,
            float drumVol, bool drums, int variant)
        {
            float beat = 60f / bpm;
            float bar = beat * 4f;
            int bars = chords.Length * 2;
            int samples = Mathf.RoundToInt(bar * bars * SampleRate);
            float[] data = new float[samples];
            int[] melodyPattern = { 0, 1, 2, 1, 2, 0, 1, 2 };

            for (int b = 0; b < bars; b++)
            {
                float[] chord = chords[b % chords.Length];
                int barStart = Mathf.RoundToInt(b * bar * SampleRate);
                int barSamples = Mathf.RoundToInt(bar * SampleRate);

                // Pad.
                for (int i = 0; i < barSamples && barStart + i < samples; i++)
                {
                    float t = (float)i / SampleRate;
                    float env = Mathf.Sin(Mathf.Clamp01(t / bar) * Mathf.PI);
                    float pad = 0f;
                    for (int n = 0; n < chord.Length; n++)
                        pad += Mathf.Sin(chord[n] * t * Mathf.PI * 2f);
                    data[barStart + i] += pad / chord.Length * env * 0.13f;
                }

                // Bass on beats 1 + 3 (plus syncopation for delivery).
                for (int beatIndex = 0; beatIndex < 4; beatIndex++)
                {
                    if (beatIndex % 2 == 1 && variant != 2) continue;
                    int start = barStart + Mathf.RoundToInt(beatIndex * beat * SampleRate);
                    AddPluck(data, start, chord[0] * 0.5f, beat * 0.9f, 0.30f, Wave.Triangle);
                }

                // Melody eighth-notes.
                for (int step = 0; step < 8; step++)
                {
                    if (variant == 1 && step % 2 == 1) continue; // explore: sparser
                    int note = melodyPattern[(step + variant) % melodyPattern.Length];
                    float freq = chord[note] * (b >= chords.Length ? 2f : 1f) * 2f;
                    int start = barStart + Mathf.RoundToInt(step * beat * 0.5f * SampleRate);
                    AddPluck(data, start, freq, beat * 0.55f, melodyVol, Wave.Triangle);
                }

                if (drums)
                {
                    for (int beatIndex = 0; beatIndex < 4; beatIndex++)
                    {
                        int start = barStart + Mathf.RoundToInt(beatIndex * beat * SampleRate);
                        if (beatIndex == 0 || beatIndex == 2) AddKick(data, start, drumVol);
                        AddHat(data, start + Mathf.RoundToInt(beat * 0.5f * SampleRate), drumVol * 0.5f);
                    }
                }
            }
            CrossfadeLoop(data, 0.04f);
            return MakeClip(data, 0.85f);
        }

        private void AddPluck(float[] data, int start, float freq, float seconds,
            float volume, Wave wave)
        {
            int count = Mathf.RoundToInt(seconds * SampleRate);
            for (int i = 0; i < count && start + i < data.Length; i++)
            {
                float t = (float)i / SampleRate;
                data[start + i] += WaveSample(wave, freq * t)
                    * Mathf.Exp(-t * 6f) * volume;
            }
        }

        private void AddKick(float[] data, int start, float volume)
        {
            int count = Mathf.RoundToInt(0.16f * SampleRate);
            float phase = 0f;
            for (int i = 0; i < count && start + i < data.Length; i++)
            {
                float t = i / (float)count;
                phase += Mathf.Lerp(130f, 48f, t) / SampleRate;
                data[start + i] += Mathf.Sin(phase * Mathf.PI * 2f)
                    * Mathf.Exp(-t * 5f) * volume;
            }
        }

        private void AddHat(float[] data, int start, float volume)
        {
            int count = Mathf.RoundToInt(0.05f * SampleRate);
            var rng = new System.Random(1000 + start);
            float prev = 0f;
            for (int i = 0; i < count && start + i < data.Length; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float high = white - prev; // crude high-pass
                prev = white;
                data[start + i] += high * Mathf.Exp(-i / (float)count * 6f) * volume * 0.6f;
            }
        }

        private AudioClip Tension()
        {
            // Minor pulse layer: heartbeat kick + tremolo strings (Am).
            int samples = 4 * SampleRate;
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float tremolo = 0.6f + 0.4f * Mathf.Sin(t * Mathf.PI * 4f);
                data[i] = (Mathf.Sin(220f * t * Mathf.PI * 2f)
                    + 0.7f * Mathf.Sin(261.6f * t * Mathf.PI * 2f)
                    + 0.5f * Mathf.Sin(329.6f * t * Mathf.PI * 2f))
                    * tremolo * 0.16f;
            }
            for (int beatIndex = 0; beatIndex < 8; beatIndex++)
                AddKick(data, Mathf.RoundToInt(beatIndex * 0.5f * SampleRate), 0.35f);
            CrossfadeLoop(data, 0.05f);
            return MakeClip(data, 0.85f);
        }

        private AudioClip Ambience()
        {
            // City bed: smoothed traffic noise + slow swells + bird chirps.
            int samples = 8 * SampleRate;
            float[] data = new float[samples];
            var rng = new System.Random(12345);
            float smoothed = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                smoothed += (white - smoothed) * 0.015f;
                float swell = 0.72f + 0.28f * Mathf.Sin(i / (float)samples * Mathf.PI * 4f);
                data[i] = smoothed * swell * 0.55f;
            }
            // Birds: short descending chirps at fixed points in the loop.
            float[] chirpTimes = { 0.7f, 2.3f, 3.9f, 5.6f, 7.1f };
            for (int c = 0; c < chirpTimes.Length; c++)
            {
                int start = Mathf.RoundToInt(chirpTimes[c] * SampleRate);
                int count = Mathf.RoundToInt(0.16f * SampleRate);
                float phase = 0f;
                for (int i = 0; i < count && start + i < samples; i++)
                {
                    float t = i / (float)count;
                    phase += Mathf.Lerp(3400f, 2600f, t) / SampleRate;
                    data[start + i] += Mathf.Sin(phase * Mathf.PI * 2f)
                        * Mathf.Sin(t * Mathf.PI) * 0.12f;
                }
            }
            CrossfadeLoop(data, 0.3f);
            return MakeClip(data, 0.8f);
        }

        private AudioClip ChainLoop()
        {
            // Bicycle chain/pedal clicks, 1 s seamless.
            int samples = SampleRate;
            float[] data = new float[samples];
            var rng = new System.Random(6060);
            for (int click = 0; click < 8; click++)
            {
                int start = click * samples / 8;
                int count = Mathf.RoundToInt(0.03f * SampleRate);
                float smoothed = 0f;
                for (int i = 0; i < count && start + i < samples; i++)
                {
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    smoothed += (white - smoothed) * 0.35f;
                    data[start + i] += smoothed * Mathf.Exp(-i / (float)count * 5f) * 0.5f;
                }
            }
            return MakeClip(data, 0.8f);
        }

        private AudioClip MotorLoop(float fundamental, float grit, bool electric)
        {
            int samples = SampleRate;
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float value = Mathf.Sin(fundamental * t * Mathf.PI * 2f) * 0.5f
                    + WaveSample(Wave.Saw, fundamental * t) * grit * 0.4f
                    + Mathf.Sin(fundamental * 2f * t * Mathf.PI * 2f) * 0.25f;
                if (electric)
                    value += Mathf.Sin(fundamental * 6f * t * Mathf.PI * 2f) * 0.18f;
                data[i] = value * 0.55f;
            }
            return MakeClip(data, 0.85f);
        }

        private AudioClip DroneLoopClip()
        {
            int samples = SampleRate;
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float chop = 0.75f + 0.25f * Mathf.Sin(180f * t * Mathf.PI * 2f);
                data[i] = (Mathf.Sin(180f * t * Mathf.PI * 2f) * 0.4f
                    + Mathf.Sin(360f * t * Mathf.PI * 2f) * 0.25f
                    + Mathf.Sin(540f * t * Mathf.PI * 2f) * 0.12f) * chop * 0.6f;
            }
            return MakeClip(data, 0.85f);
        }

        private static void CrossfadeLoop(float[] data, float seconds)
        {
            int fade = Mathf.Min(data.Length / 2, Mathf.RoundToInt(seconds * SampleRate));
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                int tail = data.Length - fade + i;
                data[tail] = data[tail] * w + data[i] * (1f - w);
            }
        }

        /// <summary>Soft-limit + peak-normalize, then create the clip.</summary>
        private AudioClip MakeClip(float[] data, float targetPeak)
        {
            float peak = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                // Soft clipper keeps dense mixes musical, never harsh.
                float x = data[i];
                data[i] = x / (1f + Mathf.Abs(x) * 0.6f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            if (peak > 0.001f)
            {
                float gain = targetPeak / peak;
                // Only normalize up for quiet cues; loud ones just limit.
                if (gain > 1f) gain = Mathf.Min(gain, 2.2f);
                for (int i = 0; i < data.Length; i++) data[i] *= gain;
                peak *= gain;
            }
            var clip = AudioClip.Create("Procedural", data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            _lastPeak = peak;
            return clip;
        }

        private float _lastPeak;
    }
}
