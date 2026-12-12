using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace DeliveryLife
{
    /// <summary>
    /// Central audio: every clip is synthesized procedurally once in Awake
    /// (sine/harmonic tones and shaped noise — no audio assets required),
    /// one-shots play through a pool of 8 sources, music crossfades between
    /// menu / explore / delivery states, ambience loops underneath, and the
    /// engine loop pitch/volume follow player speed.
    ///
    /// Mixer: if the builder supplies an AudioMixer + groups, sources are
    /// routed to them and SetVolumes also drives the exposed parameters
    /// ("MusicVolume", "SFXVolume", "VehicleVolume", "EnvironmentVolume",
    /// "VoiceVolume", in dB). Without a mixer, volumes are applied directly
    /// to the sources from the volume fields — identical audible behaviour.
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

        public string MusicState { get { return _musicState; } }

        private const int SampleRate = 44100;
        private const int OneShotPoolSize = 8;

        private readonly Dictionary<string, AudioClip> _clips =
            new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private readonly AudioSource[] _oneShots = new AudioSource[OneShotPoolSize];
        private int _oneShotIndex;
        private AudioSource _musicA;
        private AudioSource _musicB;
        private AudioSource _ambience;
        private AudioSource _engine;
        private bool _musicOnA = true;
        private string _musicState = "menu";
        private float _musicTargetVolume = 0.5f;
        private float _musicTargetPitch = 0.94f;
        private float _engineLevel;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            SynthesizeClips();
            BuildSources();

            AudioClip music = GetClip("MusicLoop");
            if (music != null)
            {
                _musicA.clip = music;
                _musicB.clip = music;
                _musicA.Play();
            }
            AudioClip ambience = GetClip("AmbienceLoop");
            if (ambience != null)
            {
                _ambience.clip = ambience;
                _ambience.Play();
            }
            AudioClip engine = GetClip("EngineLoop");
            if (engine != null)
            {
                _engine.clip = engine;
                _engine.Play();
            }
            ApplyVolumes();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------
        // Public API
        // ------------------------------------------------------------------

        /// <summary>Plays a 2D one-shot cue by name (Click, Order, Accept,
        /// Pickup, Success, Fail, Violation, Cash, LevelUp, Horn, Bell).</summary>
        public void Play(string cue)
        {
            PlayInternal(cue, Vector3.zero, false);
        }

        /// <summary>Plays a positional one-shot cue in the world.</summary>
        public void PlayAt(string cue, Vector3 position)
        {
            PlayInternal(cue, position, true);
        }

        private void PlayInternal(string cue, Vector3 position, bool positional)
        {
            if (string.IsNullOrEmpty(cue)) return;
            AudioClip clip = GetClip(cue);
            if (clip == null) return;
            AudioSource source = _oneShots[_oneShotIndex];
            _oneShotIndex = (_oneShotIndex + 1) % OneShotPoolSize;
            if (source == null) return;
            source.transform.position = positional ? position : transform.position;
            source.spatialBlend = positional ? 0.85f : 0f;
            source.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
            source.volume = sfxVolume;
            source.PlayOneShot(clip);
        }

        /// <summary>Music states: "menu" (soft/slow), "explore" (normal),
        /// "delivery" (louder/faster). Crossfades between two music sources.</summary>
        public void SetMusicState(string state)
        {
            if (string.IsNullOrEmpty(state)) return;
            string normalized = state.ToLowerInvariant();
            if (normalized == _musicState) return;
            _musicState = normalized;

            switch (normalized)
            {
                case "delivery":
                    _musicTargetVolume = 0.85f;
                    _musicTargetPitch = 1.06f;
                    break;
                case "explore":
                    _musicTargetVolume = 0.65f;
                    _musicTargetPitch = 1.0f;
                    break;
                default: // menu
                    _musicState = "menu";
                    _musicTargetVolume = 0.45f;
                    _musicTargetPitch = 0.94f;
                    break;
            }

            // Crossfade: start the idle source at the same playback position
            // (same loop) and let Update blend volumes/pitch.
            AudioSource incoming = _musicOnA ? _musicB : _musicA;
            AudioSource outgoing = _musicOnA ? _musicA : _musicB;
            if (incoming != null && outgoing != null && incoming.clip != null)
            {
                incoming.timeSamples = outgoing.timeSamples;
                incoming.volume = 0f;
                if (!incoming.isPlaying) incoming.Play();
                _musicOnA = !_musicOnA;
            }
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

        /// <summary>Applies volume fields to sources and (if present) mixer.</summary>
        public void ApplyVolumes()
        {
            if (_ambience != null) _ambience.volume = environmentVolume * 0.5f;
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

        public AudioClip GetClip(string cue)
        {
            AudioClip clip;
            return _clips.TryGetValue(cue, out clip) ? clip : null;
        }

        // ------------------------------------------------------------------
        // Per-frame: music crossfade + engine
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            AudioSource active = _musicOnA ? _musicA : _musicB;
            AudioSource fading = _musicOnA ? _musicB : _musicA;
            float target = musicVolume * _musicTargetVolume;
            if (active != null)
            {
                active.volume = Mathf.MoveTowards(active.volume, target, dt * 0.8f);
                active.pitch = Mathf.MoveTowards(active.pitch, _musicTargetPitch, dt * 0.25f);
            }
            if (fading != null && fading.volume > 0f)
            {
                fading.volume = Mathf.MoveTowards(fading.volume, 0f, dt * 0.8f);
                if (fading.volume <= 0.001f && fading.isPlaying) fading.Pause();
            }

            UpdateEngine(dt);
        }

        private void UpdateEngine(float dt)
        {
            if (_engine == null) return;
            float speedNorm = 0f;
            bool hasVehicle = vehicle != null && vehicle.HasVehicle;
            if (hasVehicle) speedNorm = vehicle.SpeedNormalized;
            float targetLevel = hasVehicle ? 0.22f + 0.6f * speedNorm : 0f;
            _engineLevel = Mathf.MoveTowards(_engineLevel, targetLevel, dt * 2.5f);
            _engine.volume = vehicleVolume * _engineLevel;
            _engine.pitch = 0.75f + speedNorm * 1.35f;
            if (_engineLevel > 0.001f && !_engine.isPlaying) _engine.Play();
        }

        // ------------------------------------------------------------------
        // Source construction
        // ------------------------------------------------------------------

        private void BuildSources()
        {
            _musicA = MakeSource("MusicA", musicGroup, true);
            _musicB = MakeSource("MusicB", musicGroup, true);
            _musicB.volume = 0f;
            _ambience = MakeSource("Ambience", environmentGroup, true);
            _engine = MakeSource("Engine", vehicleGroup, true);
            _engine.volume = 0f;
            for (int i = 0; i < OneShotPoolSize; i++)
                _oneShots[i] = MakeSource("OneShot" + i, sfxGroup, false);
        }

        private AudioSource MakeSource(string sourceName, AudioMixerGroup group, bool loop)
        {
            GameObject go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            if (group != null) source.outputAudioMixerGroup = group;
            return source;
        }

        // ------------------------------------------------------------------
        // Procedural clip synthesis (once, in Awake)
        // ------------------------------------------------------------------

        private void SynthesizeClips()
        {
            // Short UI / feedback cues as note sequences (freq Hz, seconds).
            AddClip("Click", ToneSequence(new[] { 880f }, new[] { 0.06f }, 0.5f, Wave.Triangle));
            AddClip("Order", ToneSequence(new[] { 659f, 880f }, new[] { 0.12f, 0.18f }, 0.55f, Wave.Sine));
            AddClip("Accept", ToneSequence(new[] { 523f, 659f, 784f }, new[] { 0.09f, 0.09f, 0.16f }, 0.55f, Wave.Triangle));
            AddClip("Pickup", ToneSequence(new[] { 587f, 880f }, new[] { 0.09f, 0.14f }, 0.55f, Wave.Sine));
            AddClip("Success", ToneSequence(new[] { 523f, 659f, 784f, 1047f }, new[] { 0.11f, 0.11f, 0.11f, 0.28f }, 0.6f, Wave.Triangle));
            AddClip("Fail", ToneSequence(new[] { 392f, 330f, 262f }, new[] { 0.16f, 0.16f, 0.3f }, 0.55f, Wave.Sine));
            AddClip("Violation", ToneSequence(new[] { 220f, 220f }, new[] { 0.14f, 0.2f }, 0.65f, Wave.Square));
            AddClip("LevelUp", ToneSequence(new[] { 523f, 659f, 784f, 1047f, 1319f }, new[] { 0.1f, 0.1f, 0.1f, 0.1f, 0.34f }, 0.6f, Wave.Triangle));
            AddClip("Bell", BellTone(1568f, 0.7f));
            AddClip("Cash", CashJingle());
            AddClip("Horn", HornTone(0.45f));
            AddClip("EngineLoop", EngineLoop());
            AddClip("MusicLoop", MusicLoop());
            AddClip("AmbienceLoop", AmbienceLoop());
        }

        private void AddClip(string cue, AudioClip clip)
        {
            if (clip != null) _clips[cue] = clip;
        }

        private enum Wave { Sine, Triangle, Square }

        private static float WaveSample(Wave wave, float phase)
        {
            // phase in cycles
            switch (wave)
            {
                case Wave.Triangle:
                    float frac = phase - Mathf.Floor(phase);
                    return frac < 0.5f ? frac * 4f - 1f : 3f - frac * 4f;
                case Wave.Square:
                    return Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? 0.6f : -0.6f;
                default:
                    return Mathf.Sin(phase * Mathf.PI * 2f);
            }
        }

        private AudioClip ToneSequence(float[] freqs, float[] durations, float volume, Wave wave)
        {
            float total = 0f;
            for (int i = 0; i < durations.Length; i++) total += durations[i];
            int samples = Mathf.Max(1, Mathf.RoundToInt(total * SampleRate));
            float[] data = new float[samples];
            int offset = 0;
            for (int n = 0; n < freqs.Length; n++)
            {
                int count = Mathf.RoundToInt(durations[n] * SampleRate);
                for (int i = 0; i < count && offset + i < samples; i++)
                {
                    float t = (float)i / SampleRate;
                    float env = Envelope(i, count, 0.008f, 0.35f);
                    float value = WaveSample(wave, freqs[n] * t)
                        + 0.25f * Mathf.Sin(freqs[n] * 2f * t * Mathf.PI * 2f);
                    data[offset + i] = value * env * volume * 0.8f;
                }
                offset += count;
            }
            return MakeClip(data);
        }

        private static float Envelope(int index, int count, float attackSeconds, float decayFraction)
        {
            float attack = attackSeconds * SampleRate;
            float a = attack > 0f ? Mathf.Clamp01(index / attack) : 1f;
            float decayStart = count * (1f - decayFraction);
            float d = index <= decayStart
                ? 1f
                : 1f - (index - decayStart) / Mathf.Max(1f, count - decayStart);
            return a * Mathf.Clamp01(d);
        }

        private AudioClip BellTone(float freq, float seconds)
        {
            int samples = Mathf.RoundToInt(seconds * SampleRate);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float decay = Mathf.Exp(-t * 6f);
                data[i] = (Mathf.Sin(freq * t * Mathf.PI * 2f)
                    + 0.4f * Mathf.Sin(freq * 2.76f * t * Mathf.PI * 2f)) * decay * 0.45f;
            }
            return MakeClip(data);
        }

        private AudioClip CashJingle()
        {
            // Bright coin arpeggio with a noise sparkle.
            float[] freqs = { 1319f, 1568f, 2093f };
            float[] durations = { 0.07f, 0.07f, 0.22f };
            AudioClip clip = ToneSequence(freqs, durations, 0.5f, Wave.Sine);
            return clip;
        }

        private AudioClip HornTone(float seconds)
        {
            int samples = Mathf.RoundToInt(seconds * SampleRate);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Envelope(i, samples, 0.02f, 0.25f);
                float value = WaveSample(Wave.Square, 370f * t) * 0.5f
                    + WaveSample(Wave.Square, 466f * t) * 0.5f;
                data[i] = value * env * 0.5f;
            }
            return MakeClip(data);
        }

        private AudioClip EngineLoop()
        {
            // 1s loop, fundamental 55 Hz (integer cycles -> seamless).
            int samples = SampleRate;
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float saw = 2f * (55f * t - Mathf.Floor(0.5f + 55f * t));
                float sub = Mathf.Sin(55f * t * Mathf.PI * 2f);
                float harmonic = Mathf.Sin(110f * t * Mathf.PI * 2f) * 0.4f;
                data[i] = (saw * 0.35f + sub * 0.5f + harmonic) * 0.5f;
            }
            return MakeClip(data);
        }

        private AudioClip MusicLoop()
        {
            // 8s chord arpeggio: C - Am - F - G, soft triangle plucks + pad.
            float[][] chords =
            {
                new[] { 261.6f, 329.6f, 392f, 523.3f },
                new[] { 220f, 261.6f, 329.6f, 440f },
                new[] { 174.6f, 220f, 261.6f, 349.2f },
                new[] { 196f, 246.9f, 293.7f, 392f },
            };
            float chordSeconds = 2f;
            int samples = Mathf.RoundToInt(chordSeconds * chords.Length * SampleRate);
            float[] data = new float[samples];
            for (int c = 0; c < chords.Length; c++)
            {
                int chordStart = Mathf.RoundToInt(c * chordSeconds * SampleRate);
                // Arpeggio: 8 eighth-notes per chord.
                for (int step = 0; step < 8; step++)
                {
                    float freq = chords[c][step % chords[c].Length] * (step >= 4 ? 2f : 1f);
                    int noteStart = chordStart + Mathf.RoundToInt(step * (chordSeconds / 8f) * SampleRate);
                    int noteSamples = Mathf.RoundToInt(0.42f * SampleRate);
                    for (int i = 0; i < noteSamples && noteStart + i < samples; i++)
                    {
                        float t = (float)i / SampleRate;
                        float env = Mathf.Exp(-t * 7f);
                        data[noteStart + i] += WaveSample(Wave.Triangle, freq * t) * env * 0.22f;
                    }
                }
                // Pad: chord root + fifth, slow attack.
                int padSamples = Mathf.RoundToInt(chordSeconds * SampleRate);
                for (int i = 0; i < padSamples && chordStart + i < samples; i++)
                {
                    float t = (float)i / SampleRate;
                    float env = Mathf.Sin(Mathf.Clamp01(t / chordSeconds) * Mathf.PI);
                    data[chordStart + i] += (Mathf.Sin(chords[c][0] * 0.5f * t * Mathf.PI * 2f)
                        + 0.6f * Mathf.Sin(chords[c][2] * 0.5f * t * Mathf.PI * 2f)) * env * 0.1f;
                }
            }
            // Short crossfade at the loop seam.
            int fade = Mathf.RoundToInt(0.05f * SampleRate);
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                int tail = samples - fade + i;
                data[tail] = data[tail] * w + data[i] * (1f - w);
            }
            return MakeClip(data);
        }

        private AudioClip AmbienceLoop()
        {
            // 4s smoothed-noise city hush with a wrap crossfade.
            int samples = 4 * SampleRate;
            float[] data = new float[samples];
            float smoothed = 0f;
            var rng = new System.Random(12345);
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                smoothed += (white - smoothed) * 0.02f;
                // Gentle slow swell so it does not feel static.
                float swell = 0.75f + 0.25f * Mathf.Sin(i / (float)samples * Mathf.PI * 4f);
                data[i] = smoothed * swell * 0.6f;
            }
            int fade = Mathf.RoundToInt(0.25f * SampleRate);
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                int tail = samples - fade + i;
                data[tail] = data[tail] * w + data[i] * (1f - w);
            }
            return MakeClip(data);
        }

        private AudioClip MakeClip(float[] data)
        {
            AudioClip clip = AudioClip.Create("Procedural", data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
