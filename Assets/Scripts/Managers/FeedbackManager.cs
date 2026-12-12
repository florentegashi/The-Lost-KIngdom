using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace LostKingdom
{
    public sealed class FeedbackManager : MonoBehaviour
    {
        public static FeedbackManager Instance { get; private set; }
        public Image flashOverlay; public TMP_Text toastText; public Transform shakeCamera; public AudioSource audioSource; public AudioClip checkpointClip, hazardClip, crystalClip, portalClip, poisonAlarmClip;
        public ParticleSystem jumpDust, checkpointParticles, crystalParticles;
        Coroutine flashRoutine;
        void Awake()
        {
            Instance = this;
            if (!poisonAlarmClip) poisonAlarmClip = Resources.Load<AudioClip>("Audio/PoisonAlarm");
        }
        public void Land(float speed) { if (jumpDust) jumpDust.Play(); if (speed > 8) StartCoroutine(Shake(.12f, .12f)); }
        public void Checkpoint() { if (checkpointParticles) checkpointParticles.Play(); if (checkpointClip && audioSource) audioSource.PlayOneShot(checkpointClip); Toast("Checkpoint Reached"); }
        public void Hazard() { if (hazardClip && audioSource) audioSource.PlayOneShot(hazardClip); Flash(new Color(.7f, .03f, .05f, .5f), .35f); StartCoroutine(Shake(.28f, .2f)); }
        public void MushroomPoisoned(AudioSource fallbackAudio)
        {
            var source = audioSource ? audioSource : fallbackAudio;
            if (source && poisonAlarmClip) source.PlayOneShot(poisonAlarmClip, 1.15f);
            else if (source && hazardClip) source.PlayOneShot(hazardClip, 1.15f);
            Flash(new Color(.92f, .06f, .2f, .4f), .28f);
            StartCoroutine(Shake(.2f, .12f));
        }
        public IEnumerator Crystal() { if (crystalParticles) crystalParticles.Play(); if (crystalClip && audioSource) audioSource.PlayOneShot(crystalClip); float old = Time.timeScale; Time.timeScale = .12f; yield return new WaitForSecondsRealtime(.1f); Time.timeScale = old; Toast("The Forest awakens! Head to the Portal"); }
        public IEnumerator Portal() { if (portalClip && audioSource) audioSource.PlayOneShot(portalClip); Flash(Color.white, 1); yield return new WaitForSecondsRealtime(1); }
        public void Toast(string message) { if (!toastText) return; toastText.text = message; toastText.gameObject.SetActive(true); CancelInvoke(nameof(HideToast)); Invoke(nameof(HideToast), 3); }
        void HideToast() { if (toastText) toastText.gameObject.SetActive(false); }
        public void Flash(Color color, float duration) { if (!flashOverlay) return; if (flashRoutine != null) StopCoroutine(flashRoutine); flashRoutine = StartCoroutine(FlashRoutine(color, duration)); }
        IEnumerator FlashRoutine(Color color, float duration) { flashOverlay.color = color; for (float t = 0; t < duration; t += Time.unscaledDeltaTime) { color.a = Mathf.Lerp(color.a, 0, Time.unscaledDeltaTime * 8); flashOverlay.color = color; yield return null; } flashOverlay.color = new Color(color.r, color.g, color.b, 0); }
        IEnumerator Shake(float duration, float amplitude) { if (!shakeCamera) yield break; var follow = shakeCamera.GetComponent<ThirdPersonCamera>(); if (follow) { follow.AddShake(amplitude, duration); yield break; } var t = shakeCamera; Vector3 basePos = t.localPosition; for (float e = 0; e < duration; e += Time.unscaledDeltaTime) { t.localPosition = basePos + Random.insideUnitSphere * amplitude * (1 - e / duration); yield return null; } t.localPosition = basePos; }
        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
