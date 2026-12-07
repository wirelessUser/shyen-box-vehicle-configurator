// ════════════════════════════════════════════════════════════════════════════════════════════
//  SHYEN BOX Vehicle Configurator — by AppFan Media
//  Copyright (C) 2026 AppFan Media
//
//  This program is free software: you can redistribute it and/or modify it under the terms of the
//  GNU General Public License version 3, with the additional terms and the Unity exception in
//  NOTICE.md (GPLv3 section 7). It is distributed WITHOUT ANY WARRANTY. See the GNU General Public
//  License (LICENSE) for details, or <https://www.gnu.org/licenses/>.
//
//  Additional terms: keep this notice and the in-app "Powered by SHYEN BOX · AppFan Media" credit,
//  mark modified versions, and do not use the SHYEN BOX or AppFan Media names for your own product.
//  Closed-source or attribution-free use needs a commercial licence from AppFan Media.
// ════════════════════════════════════════════════════════════════════════════════════════════

using System.Collections;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// Sound for the whole configurator, synthesised at runtime (no audio files, nothing extra to download):
    ///  • UI clicks, option-select chimes, camera whooshes, door thunks, light power-ups, scene swells,
    ///  • an original ambient cinematic score (32-second seamless loop) that plays during the Guided Tour,
    ///    ducks under the narration voice and fades in and out.
    /// Replace any clip with your own by assigning it in the Inspector. Sound on/off is remembered per device.
    /// </summary>
    [RequireComponent(typeof(ConfiguratorManager))]
    public class ConfiguratorAudio : MonoBehaviour
    {
        public static ConfiguratorAudio Instance { get; private set; }

        [Header("Volume")]
        [Range(0f, 1f)] public float masterVolume = 0.9f;
        [Range(0f, 1f)] public float musicVolume = 0.42f;
        [Range(0f, 1f)] public float sfxVolume = 0.7f;

        [Header("Optional custom clips (leave empty to use the built-in synthesised sounds)")]
        public AudioClip music;
        public AudioClip click, select, whoosh, chime, door, lightsOn, sceneChange, success;

        public bool Enabled { get; private set; } = true;

        private const string PrefKey = "SB_Sound";
        private AudioSource sfx, musicSource;
        private ConfiguratorManager manager;
        private float musicTarget, duckUntil;
        private bool lastDoors, lastLights;
        private Vector3 lastCamPos;
        private float camSpeed, lastWhoosh;
        private bool generatingMusic;

        // ------------------------------------------------------------------ static helpers (safe if no instance)

        public static void Click() => Instance?.Play(Instance.click, 0.35f, Random.Range(0.97f, 1.03f));
        public static void Select() => Instance?.Play(Instance.select, 0.45f);
        public static void Chime() => Instance?.Play(Instance.chime, 0.5f);
        public static void Success() => Instance?.Play(Instance.success, 0.5f);
        public static void Whoosh() => Instance?.PlayWhoosh();

        /// <summary>Lower the music for a few seconds (narration).</summary>
        public static void Duck(float seconds) { if (Instance != null) Instance.duckUntil = Time.unscaledTime + seconds; }

        public static void MusicOn(bool on)
        {
            if (Instance == null) return;
            Instance.musicTarget = on ? 1f : 0f;
            if (on) Instance.EnsureMusic();
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
            manager = GetComponent<ConfiguratorManager>();
            Enabled = PlayerPrefs.GetInt(PrefKey, 1) == 1;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false; sfx.spatialBlend = 0f;
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false; musicSource.loop = true; musicSource.spatialBlend = 0f; musicSource.volume = 0f;

            if (click == null) click = Synth.Click();
            if (select == null) select = Synth.Select();
            if (whoosh == null) whoosh = Synth.Whoosh();
            if (chime == null) chime = Synth.Chime();
            if (door == null) door = Synth.Door();
            if (lightsOn == null) lightsOn = Synth.PowerUp();
            if (sceneChange == null) sceneChange = Synth.Swell();
            if (success == null) success = Synth.Success();
        }

        private void OnEnable()
        {
            manager.ConfigurationChanged += OnConfig;
            if (manager.environment != null) manager.environment.Changed += OnScene;
        }

        private void OnDisable()
        {
            manager.ConfigurationChanged -= OnConfig;
            if (manager.environment != null) manager.environment.Changed -= OnScene;
        }

        private void Start()
        {
            lastDoors = manager.AnyPartOpen;
            lastLights = manager.LightsOn;
            // Prepare the score in the background (after the intro) so it is ready when the tour starts.
            StartCoroutine(PrepareLater());
        }

        private IEnumerator PrepareLater()
        {
            yield return new WaitForSecondsRealtime(3f);
            EnsureMusic();
        }

        public void SetEnabled(bool on)
        {
            Enabled = on;
            PlayerPrefs.SetInt(PrefKey, on ? 1 : 0);
            PlayerPrefs.Save();
            if (!on) sfx.Stop();
        }

        private float configMuteUntil;
        private void OnConfig()
        {
            if (Time.unscaledTime < configMuteUntil) return;
            configMuteUntil = Time.unscaledTime + 0.08f; // one chime per change, even when rules cascade
            Select();
        }

        private void OnScene(EnvironmentPreset p) => Play(sceneChange, 0.5f);

        private void Update()
        {
            // Music fade / duck.
            float duck = Time.unscaledTime < duckUntil ? 0.5f : 1f;
            float target = Enabled ? musicTarget * musicVolume * masterVolume * duck : 0f;
            musicSource.volume = Mathf.MoveTowards(musicSource.volume, target, Time.unscaledDeltaTime * 0.35f);
            if (musicSource.volume <= 0.0001f && musicTarget <= 0f && musicSource.isPlaying) musicSource.Pause();
            else if (target > 0f && !musicSource.isPlaying && musicSource.clip != null) musicSource.Play();

            // Doors and lights (whatever triggered them: toolbar, tour, clicking the vehicle, web API).
            if (manager.Rig != null)
            {
                bool doors = manager.AnyPartOpen;
                if (doors != lastDoors) { lastDoors = doors; Play(door, 0.6f, doors ? 1f : 0.85f); }
                bool lights = manager.LightsOn;
                if (lights != lastLights) { lastLights = lights; if (lights) Play(lightsOn, 0.45f); else Play(click, 0.4f, 0.7f); }
            }

            // Camera whoosh on fast moves (view jumps, stepping inside).
            var cam = manager.cameraController != null ? manager.cameraController.Camera : null;
            if (cam != null)
            {
                var p = cam.transform.position;
                float speed = (p - lastCamPos).magnitude / Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                if (speed > 3.5f && camSpeed < 1.2f && Time.unscaledTime - lastWhoosh > 0.9f && Time.unscaledTime > 1f) PlayWhoosh();
                camSpeed = Mathf.Lerp(camSpeed, speed, 0.5f);
                lastCamPos = p;
            }
        }

        private void Play(AudioClip c, float volume, float pitch = 1f)
        {
            if (!Enabled || c == null || sfx == null) return;
            sfx.pitch = pitch;
            sfx.PlayOneShot(c, volume * sfxVolume * masterVolume);
        }

        private void PlayWhoosh()
        {
            lastWhoosh = Time.unscaledTime;
            Play(whoosh, 0.38f, Random.Range(0.92f, 1.08f));
        }

        private void EnsureMusic()
        {
            if (musicSource.clip != null || generatingMusic) return;
            if (music != null) { musicSource.clip = music; return; }
            StartCoroutine(GenerateMusic());
        }

        private IEnumerator GenerateMusic()
        {
            generatingMusic = true;
            float[] data = null;
            yield return Synth.Score(d => data = d);
            var clip = AudioClip.Create("SHYEN BOX Score", data.Length, 1, Synth.MusicRate, false);
            clip.SetData(data, 0);
            musicSource.clip = clip;
            generatingMusic = false;
        }

        // ================================================================== synthesis

        private static class Synth
        {
            private const int Rate = 44100;
            public const int MusicRate = 32000;
            private const float TwoPi = Mathf.PI * 2f;
            private static System.Random rnd = new System.Random(5);
            private static float Noise() => (float)(rnd.NextDouble() * 2.0 - 1.0);

            private static AudioClip Make(string name, float seconds, System.Func<float, float> f)
            {
                int n = Mathf.CeilToInt(seconds * Rate);
                var d = new float[n];
                for (int i = 0; i < n; i++) d[i] = f(i / (float)Rate);
                Normalize(d, 0.9f);
                var c = AudioClip.Create(name, n, 1, Rate, false);
                c.SetData(d, 0);
                return c;
            }

            private static void Normalize(float[] d, float peak)
            {
                float m = 0.0001f;
                foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v));
                float k = peak / m;
                for (int i = 0; i < d.Length; i++) d[i] *= k;
            }

            private static float Bell(float t, float f, float decay) =>
                t < 0f ? 0f : Mathf.Exp(-t * decay) * (Mathf.Sin(TwoPi * f * t) + 0.35f * Mathf.Sin(TwoPi * f * 2.76f * t) * Mathf.Exp(-t * decay * 1.5f) + 0.12f * Mathf.Sin(TwoPi * f * 5.4f * t) * Mathf.Exp(-t * decay * 3f)) * Mathf.Clamp01(t * 400f);

            public static AudioClip Click() => Make("Click", 0.06f, t =>
                Mathf.Exp(-t * 90f) * (Mathf.Sin(TwoPi * 2200f * t) * 0.7f + Noise() * 0.25f * Mathf.Exp(-t * 300f)));

            public static AudioClip Select() => Make("Select", 0.6f, t =>
                Bell(t, 880f, 9f) * 0.8f + Bell(t - 0.075f, 1318.5f, 8f));

            public static AudioClip Chime() => Make("Chime", 1.8f, t =>
                Bell(t, 1046.5f, 3.2f) * 0.8f + Bell(t - 0.12f, 1568f, 3f) * 0.6f + Bell(t - 0.24f, 2093f, 3.5f) * 0.35f);

            public static AudioClip Success() => Make("Success", 1.2f, t =>
                Bell(t, 523.25f, 5f) + Bell(t - 0.09f, 659.25f, 5f) + Bell(t - 0.18f, 783.99f, 5f) + Bell(t - 0.27f, 1046.5f, 4f));

            public static AudioClip Door()
            {
                float lp = 0f;
                return Make("Door", 0.55f, t =>
                {
                    float f = Mathf.Lerp(85f, 48f, Mathf.Clamp01(t * 4f));
                    float body = Mathf.Sin(TwoPi * f * t) * Mathf.Exp(-t * 11f);
                    lp += (Noise() - lp) * 0.08f;
                    float thump = lp * Mathf.Exp(-t * 30f) * 2.2f;
                    float latch = t > 0.06f ? Mathf.Sin(TwoPi * 3100f * t) * Mathf.Exp(-(t - 0.06f) * 160f) * 0.25f : 0f;
                    return body + thump + latch;
                });
            }

            public static AudioClip PowerUp() => Make("PowerUp", 0.7f, t =>
            {
                float k = Mathf.Clamp01(t / 0.45f);
                float f = Mathf.Lerp(260f, 880f, k * k);
                float env = Mathf.Clamp01(t * 30f) * Mathf.Exp(-Mathf.Max(0f, t - 0.35f) * 9f);
                return env * (Mathf.Sin(TwoPi * f * t) + 0.3f * Mathf.Sin(TwoPi * 2f * f * t)) + Bell(t - 0.42f, 1760f, 7f) * 0.4f;
            });

            public static AudioClip Whoosh()
            {
                float lp = 0f, bp = 0f;
                return Make("Whoosh", 0.9f, t =>
                {
                    float k = t / 0.9f;
                    float cutoff = Mathf.Lerp(0.02f, 0.22f, Mathf.Sin(k * Mathf.PI));
                    lp += (Noise() - lp) * cutoff;
                    bp += (lp - bp) * cutoff * 0.5f;
                    float env = Mathf.Sin(k * Mathf.PI);
                    return (lp - bp) * env * env * 3f;
                });
            }

            public static AudioClip Swell()
            {
                float lp = 0f;
                return Make("Swell", 2.2f, t =>
                {
                    float k = t / 2.2f;
                    float env = Mathf.Sin(Mathf.Pow(k, 0.7f) * Mathf.PI);
                    lp += (Noise() - lp) * Mathf.Lerp(0.01f, 0.08f, env);
                    float pad = Mathf.Sin(TwoPi * 220f * t) + 0.7f * Mathf.Sin(TwoPi * 329.63f * t) + 0.5f * Mathf.Sin(TwoPi * 440.4f * t);
                    return env * (lp * 1.6f + pad * 0.18f);
                });
            }

            /// <summary>
            /// Original ambient score in A minor: warm detuned pads, sub bass pulse and a soft echoing arpeggio.
            /// 8 chords × 4 s = 32 s, seamless loop. Generated across frames so it never stalls the app.
            /// </summary>
            public static IEnumerator Score(System.Action<float[]> done)
            {
                const float chordLen = 4f;
                float[][] chords =
                {
                    new[] { 220f, 261.63f, 329.63f, 440f },   // Am
                    new[] { 174.61f, 220f, 261.63f, 349.23f }, // F
                    new[] { 261.63f, 329.63f, 392f, 523.25f }, // C
                    new[] { 196f, 246.94f, 293.66f, 392f },   // G
                    new[] { 220f, 261.63f, 329.63f, 440f },   // Am
                    new[] { 174.61f, 220f, 261.63f, 349.23f }, // F
                    new[] { 146.83f, 220f, 293.66f, 349.23f }, // Dm
                    new[] { 164.81f, 207.65f, 246.94f, 329.63f }, // E
                };
                float loop = chords.Length * chordLen;
                int n = Mathf.RoundToInt(loop * MusicRate);
                var d = new float[n];
                const float beat = 60f / 84f;
                int chunk = MusicRate / 4;

                for (int start = 0; start < n; start += chunk)
                {
                    int end = Mathf.Min(n, start + chunk);
                    for (int i = start; i < end; i++)
                    {
                        float t = i / (float)MusicRate;
                        float s = 0f;
                        // Pads: each chord swells in and overlaps the next (wrapping round for a seamless loop).
                        for (int c = 0; c < chords.Length; c++)
                        {
                            float local = Mathf.Repeat(t - c * chordLen + 1.2f, loop) - 1.2f; // starts 1.2 s early (crossfade)
                            if (local < -1.2f || local > chordLen + 1.8f) continue;
                            float env = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.2f, 1.0f, local)) *
                                        (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(chordLen - 0.2f, chordLen + 1.8f, local)));
                            if (env <= 0f) continue;
                            float pad = 0f;
                            var ch = chords[c];
                            for (int k = 0; k < ch.Length; k++)
                            {
                                float f = ch[k];
                                pad += Mathf.Sin(TwoPi * f * t) + 0.6f * Mathf.Sin(TwoPi * (f * 1.004f) * t) + 0.18f * Mathf.Sin(TwoPi * f * 2f * t);
                            }
                            // Sub bass on the root, gently pulsing on the beat.
                            float pulse = 0.65f + 0.35f * Mathf.Exp(-Mathf.Repeat(t, beat) * 5f);
                            float bass = Mathf.Sin(TwoPi * ch[0] * 0.5f * t) * pulse;
                            s += env * (pad * 0.05f + bass * 0.22f);
                        }
                        // Arpeggio: chord tones an octave up, eighth notes, plucked.
                        float eighth = beat * 0.5f;
                        int step = Mathf.FloorToInt(t / eighth);
                        float nt = t - step * eighth;
                        var cur = chords[Mathf.FloorToInt(t / chordLen) % chords.Length];
                        int[] pattern = { 0, 2, 1, 3, 2, 1, 3, 2 };
                        float af = cur[pattern[step % pattern.Length]] * 2f;
                        float fadeIn = Mathf.Clamp01((t - 4f) / 4f) + (t > loop - 4f ? 0f : 0f);
                        s += Mathf.Exp(-nt * 6f) * Mathf.Clamp01(nt * 300f) * (Mathf.Sin(TwoPi * af * t) + 0.25f * Mathf.Sin(TwoPi * af * 3f * t)) * 0.07f * Mathf.Max(fadeIn, 0.35f);
                        d[i] = s;
                    }
                    yield return null;
                }

                // Stereo-less "space": a soft echo, wrapped so the loop stays seamless.
                int delay = Mathf.RoundToInt(beat * 0.75f * MusicRate);
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 0; i < n; i++) d[i] += d[(i - delay + n) % n] * 0.28f;
                    yield return null;
                }
                Normalize(d, 0.8f);
                done(d);
            }
        }
    }
}
