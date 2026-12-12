using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LostKingdom
{
    /// <summary>Persistent fade-to-black scene loader with an optional chapter card during the load.</summary>
    public sealed class SceneFlow : MonoBehaviour
    {
        static SceneFlow instance;
        CanvasGroup group;
        TMP_Text title, subtitle;
        Image ornament;
        bool busy;

        public static bool Busy => instance && instance.busy;
        public static float Alpha => instance ? instance.group.alpha : 0f;

        public static SceneFlow Instance
        {
            get
            {
                if (!instance)
                {
                    var go = new GameObject("Scene Flow");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<SceneFlow>();
                    instance.Build();
                }
                return instance;
            }
        }

        void Build()
        {
            var canvas = UIKit.CreateCanvas(transform, "Fade canvas", 900);
            var root = UIKit.Stretch(new GameObject("Fade", typeof(RectTransform), typeof(Image), typeof(CanvasGroup)).GetComponent<RectTransform>(), canvas.transform);
            root.GetComponent<Image>().color = new Color(.012f, .014f, .016f, 1f);
            group = root.GetComponent<CanvasGroup>();
            group.alpha = 0; group.blocksRaycasts = false;
            title = UIKit.Text(root, "", 64, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont);
            UIKit.Place(title.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 30), new Vector2(1400, 90));
            title.characterSpacing = 8;
            ornament = UIKit.Image(root, UIKit.Divider(), new Color(.85f, .7f, .42f, .85f));
            UIKit.Place(ornament.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -22), new Vector2(520, 24));
            subtitle = UIKit.Text(root, "", 26, UIKit.TextDim, TextAlignmentOptions.Center, UIKit.BodyFont);
            UIKit.Place(subtitle.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -68), new Vector2(1200, 60));
            subtitle.fontStyle = FontStyles.Italic;
            SetCard("", "");
        }

        void SetCard(string heading, string line)
        {
            title.text = heading; subtitle.text = line;
            ornament.enabled = !string.IsNullOrEmpty(heading);
        }

        /// <summary>Fades out, loads the scene, optionally shows a chapter card, then fades back in.</summary>
        public static void Load(string scene, string cardTitle = null, string cardSubtitle = null)
        {
            if (Busy) return;
            Instance.StartCoroutine(Instance.LoadRoutine(scene, cardTitle, cardSubtitle));
        }

        public static Coroutine FadeTo(float alpha, float duration) => Instance.StartCoroutine(Instance.Fade(alpha, duration));
        public static void Snap(float alpha) { Instance.group.alpha = alpha; Instance.group.blocksRaycasts = alpha > .5f; }

        IEnumerator LoadRoutine(string scene, string cardTitle, string cardSubtitle)
        {
            busy = true;
            if (AudioDirector.Instance) AudioDirector.Instance.FadeOutAll(1.1f);
            SetCard("", "");
            yield return Fade(1, .9f);
            Time.timeScale = 1;
            bool card = !string.IsNullOrEmpty(cardTitle);
            if (card)
            {
                SetCard(cardTitle.ToUpperInvariant(), cardSubtitle);
                title.alpha = subtitle.alpha = 0;
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .8f) { title.alpha = subtitle.alpha = t; ornament.color = new Color(.85f, .7f, .42f, .85f * t); yield return null; }
                title.alpha = subtitle.alpha = 1;
            }
            float started = Time.unscaledTime;
            var op = SceneManager.LoadSceneAsync(scene);
            if (op == null) { Debug.LogError("Scene not in build settings: " + scene); busy = false; yield return Fade(0, .5f); yield break; }
            while (!op.isDone) yield return null;
            if (card)
            {
                while (Time.unscaledTime - started < 2.2f) yield return null;
                for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / .7f) { title.alpha = subtitle.alpha = t; ornament.color = new Color(.85f, .7f, .42f, .85f * t); yield return null; }
            }
            SetCard("", "");
            busy = false;
            yield return Fade(0, 1.2f);
        }

        IEnumerator Fade(float target, float duration)
        {
            group.blocksRaycasts = true;
            float start = group.alpha;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / Mathf.Max(.01f, duration))
            {
                group.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            group.alpha = target;
            group.blocksRaycasts = target > .5f;
        }
    }
}
