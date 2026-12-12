using UnityEngine;

namespace LostKingdom
{
    /// <summary>A sun-disc that fills with light while the beam touches it; once full it powers its targets for good.</summary>
    public sealed class BeamReceiver : MonoBehaviour
    {
        public string receiverId = "sun-disc";
        public float chargeTime = 1.2f;
        public Renderer disc;
        public Light glow;
        public MonoBehaviour[] targets;
        public Color color = new Color(1f, .8f, .4f);
        float charge, lastFed; bool done;

        string Flag => (Levels.Current != null ? Levels.Current.Scene : "Scene") + "/" + receiverId;

        void Start()
        {
            if (glow) glow.enabled = false;
            Vfx.SetGlow(disc ? (Component)disc : this, Color.black);
            if (GameProgress.HasFlag(Flag)) Complete(true);
        }

        public void Feed(float dt) { lastFed = Time.time; if (!done) charge += dt; }

        void Update()
        {
            if (done) return;
            if (Time.time - lastFed > .1f) charge = Mathf.Max(0, charge - Time.deltaTime * 2);
            float k = Mathf.Clamp01(charge / chargeTime);
            Vfx.SetGlow(disc ? (Component)disc : this, color * (k * 3f));
            if (k >= 1) Complete(false);
        }

        void Complete(bool silent)
        {
            done = true;
            GameProgress.SetFlag(Flag);
            Vfx.SetGlow(disc ? (Component)disc : this, color * 4f);
            if (glow) glow.enabled = true;
            if (!silent)
            {
                AudioDirector.Instance.PlayAt(Sfx.PuzzleSolved, transform.position, .9f);
                Vfx.Burst(transform.position, color, 60, 3.5f);
            }
            foreach (var t in targets) if (t is IActivatable a) a.Activate();
        }
    }
}
