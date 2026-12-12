using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// A trap that cycles between hidden and armed (rising floor spikes, temple flame jets). The moving part slides
    /// between two local offsets and its <see cref="Hazard"/> only hurts while extended, so timing is readable.
    /// </summary>
    public sealed class TimedHazard : MonoBehaviour, IResettable
    {
        public Transform movingPart;
        public Vector3 hiddenOffset = new Vector3(0, -.9f, 0);
        public float period = 3f, activeTime = 1.1f, phase;
        public ParticleSystem effect;
        public Hazard hazard;
        public Sfx sound = Sfx.TrapWhoosh;

        Vector3 home; bool wasActive; float clock;

        void Awake() { if (movingPart) home = movingPart.localPosition; clock = phase; }

        public void ResetState() { clock = phase; }

        void Update()
        {
            clock += Time.deltaTime;
            float t = Mathf.Repeat(clock, period);
            // 0.18 s warning rumble before extending, quick out, slower retract.
            float warn = period - .35f;
            bool active = t < activeTime;
            float ext = active ? Mathf.Clamp01(t / .08f) * (1 - Mathf.Clamp01((t - activeTime + .25f) / .25f)) : 0;
            if (movingPart)
            {
                Vector3 jitter = t > warn ? Random.insideUnitSphere * .02f : Vector3.zero;
                movingPart.localPosition = Vector3.Lerp(home + hiddenOffset, home, ext) + jitter;
            }
            if (hazard) hazard.armed = ext > .5f;
            if (active && !wasActive)
            {
                if (effect) effect.Play();
                var listener = PlayerMovement.Instance;
                if (listener && (listener.transform.position - transform.position).sqrMagnitude < 400) AudioDirector.Instance.PlayAt(sound, transform.position, .55f, Random.Range(.9f, 1.1f), 25);
            }
            if (!active && wasActive && effect) effect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            wasActive = active;
        }
    }
}
