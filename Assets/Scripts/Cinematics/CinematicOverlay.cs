using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LostKingdom
{
    /// <summary>Letterbox bars, narration lines, location captions and a hold-to-skip indicator.</summary>
    public sealed class CinematicOverlay : MonoBehaviour
    {
        RectTransform top, bottom;
        TMP_Text narration, caption, captionSub, skipLabel;
        Image skipRing, captionRule;
        CanvasGroup group;
        float bars, barsTarget;
        Coroutine narrationRoutine, captionRoutine;
        public float SkipProgress { get; private set; }
        public bool AllowSkip = true;

        public static CinematicOverlay Create(Transform parent)
        {
            var canvas = UIKit.CreateCanvas(parent, "Cinematic overlay", 500);
            var overlay = canvas.gameObject.AddComponent<CinematicOverlay>();
            overlay.Build(canvas.transform);
            return overlay;
        }

        void Build(Transform root)
        {
            group = gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = false;
            var vignette = UIKit.Image(root, UIKit.VignetteSprite(), new Color(0, 0, 0, .75f), "Vignette"); UIKit.Stretch(vignette.rectTransform, root);
            top = UIKit.Image(root, null, Color.black, "Letterbox top").rectTransform;
            UIKit.PlacePivot(top, new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(4000, 0));
            bottom = UIKit.Image(root, null, Color.black, "Letterbox bottom").rectTransform;
            UIKit.PlacePivot(bottom, new Vector2(.5f, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(4000, 0));

            narration = UIKit.Text(root, "", 36, UIKit.TextMain, TextAlignmentOptions.Center, UIKit.BodyFont);
            UIKit.PlacePivot(narration.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(1500, 120));
            narration.fontStyle = FontStyles.Italic; narration.lineSpacing = 8;
            var shadow = narration.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0, .8f); shadow.effectDistance = new Vector2(2, -2);

            caption = UIKit.Text(root, "", 54, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont);
            UIKit.Place(caption.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 250), new Vector2(1400, 80));
            caption.characterSpacing = 10;
            captionRule = UIKit.Image(root, UIKit.Divider(), new Color(.87f, .73f, .45f, 0), "Caption rule");
            UIKit.Place(captionRule.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 202), new Vector2(460, 22));
            captionSub = UIKit.Text(root, "", 26, UIKit.TextDim, TextAlignmentOptions.Center, UIKit.BodyFont);
            UIKit.Place(captionSub.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 164), new Vector2(1200, 50));
            captionSub.fontStyle = FontStyles.Italic;
            caption.alpha = captionSub.alpha = 0;

            var skip = UIKit.Rect(root, "Skip");
            UIKit.PlacePivot(skip, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-60, 40), new Vector2(260, 46));
            skipRing = UIKit.Image(skip, UIKit.GlowSprite(), UIKit.Gold, "Ring");
            skipRing.type = Image.Type.Filled; skipRing.fillMethod = Image.FillMethod.Radial360; skipRing.fillAmount = 0;
            UIKit.PlacePivot(skipRing.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), Vector2.zero, new Vector2(40, 40));
            skipLabel = UIKit.Text(skip, "HOLD SPACE TO SKIP", 17, UIKit.TextDim, TextAlignmentOptions.MidlineRight, UIKit.TitleFont);
            UIKit.PlacePivot(skipLabel.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-52, 0), new Vector2(240, 40));
            skipLabel.alpha = .7f;
        }

        public void SetBars(bool on) => barsTarget = on ? 1 : 0;
        public void SetVisible(bool visible) { group.alpha = visible ? 1 : 0; }

        void Update()
        {
            bars = Mathf.MoveTowards(bars, barsTarget, Time.unscaledDeltaTime * 1.2f);
            float h = Mathf.SmoothStep(0, 1, bars) * 118;
            top.sizeDelta = new Vector2(4000, h); bottom.sizeDelta = new Vector2(4000, h);
            if (AllowSkip && DemoInput.SkipHeld) SkipProgress = Mathf.Min(1, SkipProgress + Time.unscaledDeltaTime / 1.1f);
            else SkipProgress = Mathf.Max(0, SkipProgress - Time.unscaledDeltaTime * 2);
            skipRing.fillAmount = SkipProgress;
            skipLabel.gameObject.SetActive(AllowSkip);
            skipRing.gameObject.SetActive(AllowSkip);
        }

        /// <summary>Shows a narration line with a soft fade; returns when it has faded out.</summary>
        public Coroutine Narrate(string text, float hold)
        {
            if (narrationRoutine != null) StopCoroutine(narrationRoutine);
            return narrationRoutine = StartCoroutine(NarrateRoutine(text, hold));
        }

        IEnumerator NarrateRoutine(string text, float hold)
        {
            narration.text = text;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .9f) { narration.alpha = t; yield return null; }
            narration.alpha = 1;
            yield return new WaitForSecondsRealtime(hold);
            for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / .8f) { narration.alpha = t; yield return null; }
            narration.alpha = 0;
        }

        public void ClearNarration() { if (narrationRoutine != null) StopCoroutine(narrationRoutine); narration.alpha = 0; }

        public Coroutine Caption(string title, string sub, float hold)
        {
            if (captionRoutine != null) StopCoroutine(captionRoutine);
            return captionRoutine = StartCoroutine(CaptionRoutine(title, sub, hold));
        }

        IEnumerator CaptionRoutine(string title, string sub, float hold)
        {
            caption.text = title.ToUpperInvariant(); captionSub.text = sub;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .8f) { SetCaptionAlpha(t); yield return null; }
            SetCaptionAlpha(1);
            yield return new WaitForSecondsRealtime(hold);
            for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / .8f) { SetCaptionAlpha(t); yield return null; }
            SetCaptionAlpha(0);
        }

        void SetCaptionAlpha(float a) { caption.alpha = a; captionSub.alpha = a * .9f; captionRule.color = new Color(.87f, .73f, .45f, a * .8f); }
    }
}
