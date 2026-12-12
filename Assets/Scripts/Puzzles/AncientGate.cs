using System.Collections;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>Massive two-leaf stone and timber gate sealed by old magic; swings open when its seal is broken.</summary>
    public sealed class AncientGate : MonoBehaviour, IActivatable
    {
        public Transform leftLeaf, rightLeaf;
        public float openAngle = 92f, duration = 4f;
        public Renderer seal;
        public Light innerLight;
        public ParticleSystem dust;
        public bool IsOpen { get; private set; }

        void Awake() { if (innerLight) innerLight.enabled = false; }

        public void Activate() { if (!IsOpen) StartCoroutine(Open()); }

        IEnumerator Open()
        {
            IsOpen = true;
            if (seal) { Vfx.SetGlow(seal, new Color(.5f, .95f, 1f) * 6f); Vfx.Burst(seal.transform.position, new Color(.55f, .95f, 1f), 70, 5f, .2f, 1.6f); }
            AudioDirector.Instance.PlayAt(Sfx.CurseBoom, transform.position, .5f, 1.4f, 80);
            yield return new WaitForSeconds(.6f);
            if (seal) seal.enabled = false;
            AudioDirector.Instance.PlayAt(Sfx.StoneGrind, transform.position, 1f, .6f, 80);
            if (dust) dust.Play();
            if (innerLight) innerLight.enabled = true;
            Quaternion l0 = leftLeaf ? leftLeaf.localRotation : Quaternion.identity, r0 = rightLeaf ? rightLeaf.localRotation : Quaternion.identity;
            for (float t = 0; t < 1; t += Time.deltaTime / duration)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                if (leftLeaf) leftLeaf.localRotation = l0 * Quaternion.Euler(0, -openAngle * e, 0);
                if (rightLeaf) rightLeaf.localRotation = r0 * Quaternion.Euler(0, openAngle * e, 0);
                if (innerLight) innerLight.intensity = e * 6f;
                var cam = GameManager.Instance ? GameManager.Instance.cameraRig : null;
                if (cam && t < .8f) cam.AddShake(.025f, .1f);
                yield return null;
            }
        }
    }
}
