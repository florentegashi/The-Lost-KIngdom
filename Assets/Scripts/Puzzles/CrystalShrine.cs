using System.Collections;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>Pedestal holding a level's crystal. Hidden until a puzzle reveals it (unless startRevealed); taking it ends the level.</summary>
    public sealed class CrystalShrine : InteractionTarget, IActivatable
    {
        public Transform crystal;
        public Light crystalLight;
        public Color color = new Color(.5f, 1f, .7f);
        public bool startRevealed;
        [Tooltip("Creatures that must all fall before the crystal can be taken.")]
        public Creature[] guardians = new Creature[0];
        public bool GuardiansDefeated { get { foreach (var g in guardians) if (g && g.Alive) return false; return true; } }
        public float hiddenDepth = 2.2f, hoverHeight = 1.35f;

        bool revealed, taken; Vector3 restPos; ParticleSystem aura;

        public override string Prompt => "Take the " + (Levels.Current != null ? Levels.Current.CrystalName : "crystal");
        public override bool Available => revealed && !taken && GuardiansDefeated;
        public override bool Gesture => false;

        void Start()
        {
            restPos = crystal.localPosition + Vector3.up * hoverHeight;
            aura = Vfx.Aura(crystal, color, .7f, 14);
            Vfx.SetGlow(crystal, color * 2.5f);
            if (startRevealed) { revealed = true; crystal.localPosition = restPos; }
            else { crystal.localPosition = restPos + Vector3.down * hiddenDepth; crystal.gameObject.SetActive(false); if (crystalLight) crystalLight.enabled = false; }
        }

        public void Activate() { if (!revealed) StartCoroutine(Reveal()); }

        IEnumerator Reveal()
        {
            revealed = true;
            crystal.gameObject.SetActive(true);
            if (crystalLight) crystalLight.enabled = true;
            AudioDirector.Instance.PlayAt(Sfx.Shimmer, transform.position, 1f, .8f, 60);
            Vector3 from = crystal.localPosition;
            for (float t = 0; t < 1; t += Time.deltaTime / 3f) { crystal.localPosition = Vector3.Lerp(from, restPos, Mathf.SmoothStep(0, 1, t)); yield return null; }
            crystal.localPosition = restPos;
            Vfx.Burst(crystal.position, color, 50, 3f);
        }

        void Update()
        {
            if (!revealed || taken) return;
            crystal.Rotate(0, 35 * Time.deltaTime, 0, Space.World);
            crystal.localPosition = new Vector3(restPos.x, restPos.y + Mathf.Sin(Time.time * 1.4f) * .12f, restPos.z);
            if (crystalLight) crystalLight.intensity = 3.2f + Mathf.Sin(Time.time * 2.3f) * .5f;
        }

        public override void Interact(PlayerMovement actor)
        {
            if (!Available || !GameManager.Instance) return;
            taken = true;
            GameManager.Instance.CollectCrystal(this);
        }

        /// <summary>Crystal rises, spins faster, floods the area with light and dissolves into the adventurer.</summary>
        public IEnumerator PlayCollect(Transform player)
        {
            Vector3 start = crystal.position;
            for (float t = 0; t < 1; t += Time.deltaTime / 2.2f)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                crystal.position = start + Vector3.up * (1.2f * e);
                crystal.Rotate(0, (40 + 600 * e) * Time.deltaTime, 0, Space.World);
                if (crystalLight) crystalLight.intensity = 3 + 14 * e;
                yield return null;
            }
            Vfx.Burst(crystal.position, color, 140, 7f, .22f, 2f);
            Vfx.Burst(crystal.position, Color.white, 60, 4f, .12f, 1.2f);
            if (GameManager.Instance && GameManager.Instance.cameraRig) GameManager.Instance.cameraRig.AddShake(.08f, .4f);
            Vector3 s0 = crystal.localScale, top = crystal.position, target = player.position + Vector3.up * 1.2f;
            for (float t = 0; t < 1; t += Time.deltaTime / .7f)
            {
                crystal.position = Vector3.Lerp(top, target, t * t);
                crystal.localScale = s0 * Mathf.Lerp(1, .1f, t);
                yield return null;
            }
            crystal.gameObject.SetActive(false);
            if (aura) aura.Stop();
            Vfx.Burst(target, color, 60, 2.5f, .1f, 1.5f);
            if (crystalLight) { for (float t = 0; t < 1; t += Time.deltaTime / 1.5f) { crystalLight.intensity = Mathf.Lerp(17, 0, t); yield return null; } crystalLight.enabled = false; }
        }
    }
}
