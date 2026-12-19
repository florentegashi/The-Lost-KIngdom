using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// Persistent audio manager: crossfaded music and ambience beds plus pooled one-shot effects.
    /// Clips are synthesized on a worker thread the first time they are requested, then cached.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, Task<float[]>> Pending = new Dictionary<string, Task<float[]>>();

        AudioSource musicA, musicB, ambA, ambB, ui;
        readonly List<AudioSource> pool = new List<AudioSource>();
        bool musicOnA = true, ambOnA = true;
        Music currentMusic = Music.None; Ambience currentAmbience = Ambience.None;
        float musicLevel = 1, ambienceLevel = 1, duck = 1;
        Coroutine musicFade, ambFade;

        public static AudioDirector Ensure()
        {
            if (Instance) return Instance;
            var go = new GameObject("Audio Director");
            DontDestroyOnLoad(go);
            return go.AddComponent<AudioDirector>();
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            musicA = Source("Music A"); musicB = Source("Music B"); ambA = Source("Ambience A"); ambB = Source("Ambience B"); ui = Source("UI");
            foreach (var s in new[] { musicA, musicB, ambA, ambB }) s.loop = true;
            for (int i = 0; i < 12; i++) pool.Add(Source("Sfx " + i));
            GameSettings.Apply();
            // Warm up the most common effects so the first click or footstep is not silent.
            foreach (var s in new[] { Sfx.UIHover, Sfx.UIClick, Sfx.Jump, Sfx.Land, Sfx.Notify, Sfx.Hurt, Sfx.Whoosh, Sfx.CrowCaw, Sfx.BatScreech }) Request(s);
        }

        AudioSource Source(string name)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; s.ignoreListenerPause = true;
            return s;
        }

        // ---------------- clip cache ----------------
        static string Key(Sfx s) => "sfx/" + s;
        static string Key(Music m) => "music/" + m;
        static string Key(Ambience a) => "amb/" + a;

        static void Request(Sfx s) => Request(Key(s), () => SoundBank.Generate(s));
        static void Request(string key, System.Func<float[]> generator)
        {
            if (Clips.ContainsKey(key) || Pending.ContainsKey(key)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            Pending[key] = Task.FromResult(generator()); // Browsers have no worker threads: Task.Run would never finish.
#else
            Pending[key] = Task.Run(generator);
#endif
        }

        static AudioClip TryGet(string key, int rate)
        {
            if (Clips.TryGetValue(key, out var clip)) return clip;
            if (Pending.TryGetValue(key, out var task) && task.IsCompleted)
            {
                Pending.Remove(key);
                if (task.IsFaulted) { Debug.LogException(task.Exception); return null; }
                var data = task.Result;
                clip = AudioClip.Create(key, data.Length, 1, rate, false);
                clip.SetData(data, 0);
                Clips[key] = clip;
                return clip;
            }
            return null;
        }

        /// <summary>Blocks until a clip exists (used for very short clips or during loading screens).</summary>
        static AudioClip GetNow(string key, int rate, System.Func<float[]> generator)
        {
            var clip = TryGet(key, rate);
            if (clip) return clip;
            Request(key, generator);
            Pending[key].Wait();
            return TryGet(key, rate);
        }

        public static AudioClip GetSfx(Sfx s) => GetNow(Key(s), SoundBank.SfxRate, () => SoundBank.Generate(s));

        /// <summary>Starts background synthesis for a level's beds so they are ready when needed.</summary>
        public static void Prewarm(Music m, Ambience a)
        {
            if (m != Music.None) Request(Key(m), () => SoundBank.Generate(m));
            if (a != Ambience.None) Request(Key(a), () => SoundBank.Generate(a));
        }

        // ---------------- beds ----------------
        public void PlayMusic(Music m, float fade = 3f)
        {
            if (m == currentMusic) return;
            currentMusic = m;
            if (musicFade != null) StopCoroutine(musicFade);
            musicFade = StartCoroutine(Crossfade(true, m == Music.None ? null : Key(m), () => SoundBank.Generate(m), fade));
        }

        public void PlayAmbience(Ambience a, float fade = 3f)
        {
            if (a == currentAmbience) return;
            currentAmbience = a;
            if (ambFade != null) StopCoroutine(ambFade);
            ambFade = StartCoroutine(Crossfade(false, a == Ambience.None ? null : Key(a), () => SoundBank.Generate(a), fade));
        }

        IEnumerator Crossfade(bool music, string key, System.Func<float[]> generator, float fade)
        {
            AudioClip clip = null;
            if (key != null)
            {
                Request(key, generator);
                while (!(clip = TryGet(key, SoundBank.LongRate))) yield return null;
            }
            var from = music ? (musicOnA ? musicA : musicB) : (ambOnA ? ambA : ambB);
            var to = music ? (musicOnA ? musicB : musicA) : (ambOnA ? ambB : ambA);
            if (music) musicOnA = !musicOnA; else ambOnA = !ambOnA;
            float fromStart = from.volume;
            if (clip) { to.clip = clip; to.volume = 0; to.time = 0; to.Play(); }
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / Mathf.Max(.05f, fade))
            {
                from.volume = fromStart * (1 - t);
                if (clip) to.volume = Target(music) * t;
                yield return null;
            }
            from.Stop(); from.volume = 0;
            if (clip) to.volume = Target(music);
        }

        float Target(bool music) => music ? GameSettings.MusicVolume * .7f * musicLevel * duck : .85f * ambienceLevel;

        public void RefreshVolumes()
        {
            var m = musicOnA ? musicA : musicB; if (m.isPlaying) m.volume = Target(true);
            var a = ambOnA ? ambA : ambB; if (a.isPlaying) a.volume = Target(false);
        }

        /// <summary>Temporarily lowers music, e.g. while a crystal fanfare plays.</summary>
        public void Duck(float amount, float seconds) { StartCoroutine(DuckRoutine(amount, seconds)); }
        IEnumerator DuckRoutine(float amount, float seconds)
        {
            duck = amount; RefreshVolumes();
            yield return new WaitForSecondsRealtime(seconds);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / 1.5f) { duck = Mathf.Lerp(amount, 1, t); RefreshVolumes(); yield return null; }
            duck = 1; RefreshVolumes();
        }

        public void FadeOutAll(float seconds)
        {
            currentMusic = Music.None; currentAmbience = Ambience.None;
            if (musicFade != null) StopCoroutine(musicFade);
            if (ambFade != null) StopCoroutine(ambFade);
            musicFade = StartCoroutine(Crossfade(true, null, null, seconds));
            ambFade = StartCoroutine(Crossfade(false, null, null, seconds));
        }

        public void SetAmbienceLevel(float level) { ambienceLevel = level; RefreshVolumes(); }

        // ---------------- one-shots ----------------
        public void Play(Sfx s, float volume = 1f, float pitch = 1f)
        {
            var clip = GetSfx(s); if (!clip) return;
            var src = FreeSource(); src.spatialBlend = 0; src.pitch = pitch; src.volume = volume; src.clip = clip; src.Play();
        }

        public void PlayAt(Sfx s, Vector3 position, float volume = 1f, float pitch = 1f, float maxDistance = 40f)
        {
            var clip = GetSfx(s); if (!clip) return;
            var src = FreeSource(); src.transform.position = position; src.spatialBlend = .85f; src.minDistance = 2; src.maxDistance = maxDistance; src.rolloffMode = AudioRolloffMode.Linear;
            src.pitch = pitch; src.volume = volume; src.clip = clip; src.Play();
        }

        public void PlayUI(Sfx s) { var clip = GetSfx(s); if (clip) ui.PlayOneShot(clip, s == Sfx.UIHover ? .25f : .5f); }

        AudioSource FreeSource()
        {
            foreach (var s in pool) if (!s.isPlaying) return s;
            var oldest = pool[0]; pool.RemoveAt(0); pool.Add(oldest); return oldest;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
