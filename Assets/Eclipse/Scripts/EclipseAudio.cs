using System.Collections.Generic;
using UnityEngine;

namespace Eclipse
{
    public enum EclipseMood { Menu, CrimsonHollows, BellSanctum, DrownedAqueduct, SilentSpire, HavenVillage, Boss, Credits }

    // Procedural dark-gothic BGM pad/ambience + crisp movement & world SFX.
    // All clips are generated once in memory and automatically scaled by AudioListener.volume.
    public sealed class EclipseAudio : MonoBehaviour
    {
        public static EclipseAudio Instance { get; private set; }
        const string MusicPrefKey = "Eclipse.Music";
        public static bool MusicEnabled => PlayerPrefs.GetInt(MusicPrefKey, 1) == 1;

        const int SampleRate = 22050;
        AudioSource bgmA, bgmB, sfx;
        bool activeA = true;
        float crossfade = 1f;
        EclipseMood currentMood = (EclipseMood)(-1);

        readonly Dictionary<EclipseMood, AudioClip> moodClips = new Dictionary<EclipseMood, AudioClip>();
        readonly HashSet<AudioClip> proceduralClips = new HashSet<AudioClip>();
        bool currentClipIsCustom;
        AudioClip jumpClip, doubleJumpClip, dashClip, grappleClip, shrineClip, chestClip, mapOpenClip, mapCloseClip;
        AudioClip parryClip, bellClip, shatterClip, menuTickClip;

        void Awake()
        {
            Instance = this;
            bgmA = CreateLoopSource("BGM_A");
            bgmB = CreateLoopSource("BGM_B");
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;

            jumpClip = MakeSweep("Jump", .12f, 240f, 520f, .16f, .18f);
            doubleJumpClip = MakeSweep("DoubleJump", .16f, 420f, 880f, .22f, .12f);
            dashClip = MakeSweep("Dash", .14f, 680f, 180f, .15f, .48f);
            grappleClip = MakeSweep("Grapple", .13f, 920f, 1480f, .18f, .20f);
            shrineClip = MakeChord("Shrine", .85f, new[] { 293.66f, 440f, 587.33f, 880f }, .22f);
            chestClip = MakeArpeggio("Chest", .42f, new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, .22f);
            mapOpenClip = MakeSweep("MapOpen", .09f, 340f, 540f, .12f, .25f);
            mapCloseClip = MakeSweep("MapClose", .08f, 480f, 280f, .11f, .22f);
            parryClip = MakeChord("Parry", .28f, new[] { 1180f, 1760f, 2640f }, .30f);
            bellClip = MakeChord("PogoBell", .58f, new[] { 659.25f, 987.77f, 1318.5f }, .26f);
            shatterClip = MakeSweep("Shatter", .18f, 1650f, 380f, .14f, .52f);
            menuTickClip = MakeSweep("MenuTick", .045f, 740f, 960f, .14f, .06f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var c in proceduralClips) if (c) Destroy(c);
            proceduralClips.Clear();
            moodClips.Clear();
            DestroyClip(jumpClip); DestroyClip(doubleJumpClip); DestroyClip(dashClip);
            DestroyClip(grappleClip); DestroyClip(shrineClip); DestroyClip(chestClip);
            DestroyClip(mapOpenClip); DestroyClip(mapCloseClip);
            DestroyClip(parryClip); DestroyClip(bellClip); DestroyClip(shatterClip); DestroyClip(menuTickClip);
        }

        public static void SetMusicEnabled(bool enabled)
        {
            PlayerPrefs.SetInt(MusicPrefKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            if (!Instance) return;
            if (!enabled)
            {
                if (Instance.bgmA) Instance.bgmA.volume = 0f;
                if (Instance.bgmB) Instance.bgmB.volume = 0f;
            }
            else
            {
                Instance.crossfade = 0f;
            }
        }

        static void DestroyClip(AudioClip clip) { if (clip) Destroy(clip); }

        AudioSource CreateLoopSource(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            src.volume = 0f;
            return src;
        }

        static AudioClip LoadCustomMusic(EclipseMood mood)
        {
            if (mood == EclipseMood.Menu) return Resources.Load<AudioClip>("Eclipse/Music/MenuMusic");
            if (mood == EclipseMood.Credits) return Resources.Load<AudioClip>("Eclipse/Music/CreditsMusic");
            if (mood == EclipseMood.Boss)
            {
                var boss = Resources.Load<AudioClip>("Eclipse/Music/BossMusic");
                if (boss) return boss;
            }
            return Resources.Load<AudioClip>("Eclipse/Music/GameMusic");
        }

        public void SetMood(EclipseMood mood)
        {
            if (mood == currentMood) return;
            currentMood = mood;
            if (!moodClips.TryGetValue(mood, out var clip) || !clip)
            {
                clip = LoadCustomMusic(mood);
                if (!clip)
                {
                    clip = BuildMoodClip(mood);
                    proceduralClips.Add(clip);
                }
                moodClips[mood] = clip;
            }
            var currentSrc = activeA ? bgmA : bgmB;
            if (currentSrc && currentSrc.clip == clip && currentSrc.isPlaying)
            {
                currentClipIsCustom = !proceduralClips.Contains(clip);
                return;
            }
            currentClipIsCustom = !proceduralClips.Contains(clip);
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            activeA = !activeA;
            var incoming = activeA ? bgmA : bgmB;
            incoming.clip = clip;
            incoming.loop = true;
            incoming.volume = MusicEnabled ? .05f : 0f;
            incoming.Play();
            crossfade = 0f;
            Debug.Log("[EclipseAudio] Mood=" + mood + " Clip=" + clip.name + " Custom=" + currentClipIsCustom + " LoadState=" + clip.loadState + " Playing=" + incoming.isPlaying + " MusicEnabled=" + MusicEnabled + " ListenerVol=" + AudioListener.volume);
        }

        void Update()
        {
            if (!MusicEnabled)
            {
                if (bgmA && bgmA.volume > 0f) bgmA.volume = 0f;
                if (bgmB && bgmB.volume > 0f) bgmB.volume = 0f;
                return;
            }
            var incoming = activeA ? bgmA : bgmB;
            var outgoing = activeA ? bgmB : bgmA;
            if (incoming && incoming.clip && !incoming.isPlaying)
            {
                if (incoming.clip.loadState == AudioDataLoadState.Unloaded) incoming.clip.LoadAudioData();
                incoming.Play();
            }
            float targetVol = currentClipIsCustom
                ? (currentMood == EclipseMood.Menu || currentMood == EclipseMood.Credits ? .65f : .55f)
                : (currentMood == EclipseMood.Boss ? .24f : currentMood == EclipseMood.Menu || currentMood == EclipseMood.Credits ? .20f : .17f);
            if (crossfade < 1f)
            {
                crossfade = Mathf.Min(1f, crossfade + Time.unscaledDeltaTime / 1.25f);
                if (incoming) incoming.volume = Mathf.SmoothStep(0f, targetVol, crossfade);
                if (outgoing) outgoing.volume = Mathf.SmoothStep(targetVol, 0f, crossfade);
                if (crossfade >= 1f && outgoing && outgoing.isPlaying) outgoing.Stop();
            }
            else if (incoming && Mathf.Abs(incoming.volume - targetVol) > .01f)
            {
                incoming.volume = targetVol;
            }
        }

        public static void PlayJump(bool doubleJump) { if (Instance) Instance.PlayOne(doubleJump ? Instance.doubleJumpClip : Instance.jumpClip, doubleJump ? .42f : .34f); }
        public static void PlayDash() { if (Instance) Instance.PlayOne(Instance.dashClip, .40f); }
        public static void PlayGrapple() { if (Instance) Instance.PlayOne(Instance.grappleClip, .38f); }
        public static void PlayShrine() { if (Instance) Instance.PlayOne(Instance.shrineClip, .55f); }
        public static void PlayChest() { if (Instance) Instance.PlayOne(Instance.chestClip, .50f); }
        public static void PlayMap(bool open) { if (Instance) Instance.PlayOne(open ? Instance.mapOpenClip : Instance.mapCloseClip, .30f); }
        public static void PlayParry() { if (Instance) Instance.PlayOne(Instance.parryClip, .62f); }
        public static void PlayBell() { if (Instance) Instance.PlayOne(Instance.bellClip, .52f); }
        public static void PlayShatter() { if (Instance) Instance.PlayOne(Instance.shatterClip, .46f); }
        public static void PlayMenuTick() { if (Instance) Instance.PlayOne(Instance.menuTickClip, .16f); }

        void PlayOne(AudioClip clip, float vol)
        {
            if (sfx && clip) sfx.PlayOneShot(clip, vol);
        }

        static AudioClip BuildMoodClip(EclipseMood mood)
        {
            // Seamless 8-second dark gothic ambient drone/chord loop.
            const float seconds = 8f;
            int count = Mathf.RoundToInt(SampleRate * seconds);
            var data = new float[count];
            float[] notes;
            float windAmount = .08f, pulseHz = 0f;
            switch (mood)
            {
                case EclipseMood.Menu:            notes = new[] { 146.83f, 174.61f, 220.00f, 261.63f }; windAmount = .06f; break; // Dm7
                case EclipseMood.CrimsonHollows:  notes = new[] { 130.81f, 155.56f, 196.00f, 233.08f }; windAmount = .13f; break; // Cm7
                case EclipseMood.BellSanctum:     notes = new[] { 123.47f, 146.83f, 185.00f, 220.00f }; windAmount = .09f; break; // Bm7
                case EclipseMood.DrownedAqueduct: notes = new[] { 110.00f, 130.81f, 164.81f, 196.00f }; windAmount = .15f; break; // Am7
                case EclipseMood.SilentSpire:     notes = new[] { 164.81f, 196.00f, 246.94f, 293.66f }; windAmount = .14f; break; // Em7
                case EclipseMood.HavenVillage:    notes = new[] { 174.61f, 220.00f, 261.63f, 329.63f }; windAmount = .05f; break; // Fmaj7
                default:                          notes = new[] { 110.00f, 130.81f, 155.56f, 220.00f }; windAmount = .08f; pulseHz = 2.0f; break; // Boss Adim
            }

            // Snap frequencies to integer cycles over the loop duration for click-free seamless looping.
            float[] snapped = new float[notes.Length];
            for (int n = 0; n < notes.Length; n++)
                snapped[n] = Mathf.Max(1f, Mathf.Round(notes[n] * seconds)) / seconds;

            var rng = new System.Random((int)mood * 997 + 17);
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / seconds;
                float swell = .72f + .28f * Mathf.Sin(u * Mathf.PI * 2f);
                float pad = 0f;
                for (int n = 0; n < snapped.Length; n++)
                {
                    float f = snapped[n];
                    float w = n == 0 ? .36f : n == 1 ? .26f : .19f;
                    pad += (Mathf.Sin(2f * Mathf.PI * f * t) + .22f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)) * w;
                }
                if (pulseHz > 0f)
                {
                    float beat = Mathf.Pow(.5f + .5f * Mathf.Sin(2f * Mathf.PI * pulseHz * t), 3f);
                    pad *= .65f + .55f * beat;
                    pad += Mathf.Sin(2f * Mathf.PI * (snapped[0] * .5f) * t) * .28f * beat;
                }
                // Soft low-passed wind/water texture
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * (mood == EclipseMood.DrownedAqueduct ? .045f : .022f);
                float windMod = .65f + .35f * Mathf.Sin(u * Mathf.PI * 4f + 1.1f);
                float sample = (pad * swell * .42f) + (lp * windAmount * windMod);
                data[i] = Mathf.Clamp(sample, -.85f, .85f);
            }

            var clip = AudioClip.Create("EclipseMood_" + mood, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeSweep(string name, float seconds, float fStart, float fEnd, float toneGain, float noiseGain)
        {
            int count = Mathf.RoundToInt(SampleRate * seconds);
            var data = new float[count];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0f, lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float u = (float)i / count;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Pow(1f - u, .8f);
                float freq = Mathf.Lerp(fStart, fEnd, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * .18f;
                data[i] = (Mathf.Sin(phase) * toneGain + lp * noiseGain) * env;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeChord(string name, float seconds, float[] freqs, float gain)
        {
            int count = Mathf.RoundToInt(SampleRate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / count;
                float env = Mathf.Min(1f, u / .04f) * Mathf.Pow(1f - u, 1.8f);
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++)
                    s += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * (1f / freqs.Length);
                data[i] = s * gain * env;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeArpeggio(string name, float seconds, float[] freqs, float gain)
        {
            int count = Mathf.RoundToInt(SampleRate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / count;
                int idx = Mathf.Min(freqs.Length - 1, Mathf.FloorToInt(u * freqs.Length));
                float localU = (u * freqs.Length) - idx;
                float env = Mathf.Min(1f, localU / .08f) * Mathf.Pow(1f - localU, 1.3f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * freqs[idx] * t) + .3f * Mathf.Sin(4f * Mathf.PI * freqs[idx] * t)) * gain * env;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
