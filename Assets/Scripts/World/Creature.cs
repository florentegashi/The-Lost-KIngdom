using System.Collections;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// A cursed flying creature (bat or black crow). It circles its roost, dives at the adventurer when they come
    /// close, strikes once, then climbs away before the next dive. One or two sword hits bring it down.
    /// Creatures listed as a shrine's guardians must all fall before its crystal can be taken.
    /// </summary>
    public sealed class Creature : MonoBehaviour, IResettable
    {
        public enum Kind { Bat, Crow }

        /// <summary>Automated tests can calm every creature while they check other systems.</summary>
        public static bool Passive;

        public Kind kind;
        [Min(1)] public int health = 1;
        public float roostRadius = 6f, roostHeight = 4.5f, aggroRadius = 13f, leashRadius = 30f;
        public float cruiseSpeed = 4.5f, diveSpeed = 11f;
        public Transform leftWing, rightWing;
        public Renderer[] renderers;
        [Tooltip("Shrine this creature guards, if any.")]
        public CrystalShrine guards;

        public bool Alive => hp > 0;
        Vector3 home; int hp; float angle, phase, cooldown, flap;
        enum Mode { Circle, Dive, Climb }
        Mode mode; Vector3 climbTarget;
        static float nextCrowCall, nextBatCall; bool warned;

        void Awake()
        {
            home = transform.position - Vector3.up * roostHeight; hp = health; // placed at flying height above its roost
            angle = Random.value * 360f; phase = Random.value * 10f;
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>();
        }

        public void ResetState()
        {
            // After the adventurer respawns, the living return to their roost; the fallen stay down.
            if (!Alive) return;
            mode = Mode.Circle; cooldown = 2.5f;
            transform.position = home + Vector3.up * roostHeight;
        }

        void Update()
        {
            if (!Alive) return;
            var game = GameManager.Instance; var player = PlayerMovement.Instance;
            if (game && game.State != GameManager.GameState.Playing && game.State != GameManager.GameState.Cinematic) return;
            float dt = Time.deltaTime;
            flap += dt * (kind == Kind.Bat ? 16f : 9f) * (mode == Mode.Dive ? .6f : 1f);
            float wing = Mathf.Sin(flap) * (kind == Kind.Bat ? 55f : 40f);
            if (leftWing) leftWing.localRotation = Quaternion.Euler(0, 0, wing);
            if (rightWing) rightWing.localRotation = Quaternion.Euler(0, 0, -wing);
            cooldown -= dt;

            Vector3 chest = player ? player.transform.position + Vector3.up * 1.2f : home;
            Warn(player, chest);
            bool canHunt = !Passive && player && game && game.IsPlaying && player.Health > 0
                           && Vector3.Distance(chest, home) < leashRadius;
            Vector3 target; float speed;
            switch (mode)
            {
                case Mode.Dive:
                    if (!canHunt) { mode = Mode.Circle; goto default; }
                    target = chest; speed = diveSpeed;
                    if (Vector3.Distance(transform.position, chest) < .9f)
                    {
                        player.Damage(1, transform.position, 4f);
                        Climb(chest);
                    }
                    break;
                case Mode.Climb:
                    target = climbTarget; speed = cruiseSpeed * 1.4f;
                    if (Vector3.Distance(transform.position, climbTarget) < 1f) mode = Mode.Circle;
                    break;
                default:
                    angle += dt * (cruiseSpeed / Mathf.Max(1, roostRadius)) * Mathf.Rad2Deg;
                    Vector3 centre = canHunt && Vector3.Distance(chest, transform.position) < aggroRadius ? new Vector3(chest.x, home.y, chest.z) : home;
                    target = centre + Quaternion.Euler(0, angle, 0) * Vector3.forward * roostRadius + Vector3.up * (roostHeight + Mathf.Sin(Time.time * 1.3f + phase) * .8f);
                    speed = cruiseSpeed;
                    if (canHunt && cooldown <= 0 && Vector3.Distance(chest, transform.position) < aggroRadius)
                    {
                        mode = Mode.Dive; cooldown = Random.Range(2.4f, 4f);
                        AudioDirector.Instance?.PlayAt(Sfx.Whoosh, transform.position, .5f, kind == Kind.Bat ? 1.6f : 1.1f, 25);
                    }
                    break;
            }
            Vector3 step = Vector3.MoveTowards(transform.position, target, speed * dt) - transform.position;
            if (step.sqrMagnitude > 1e-6f)
            {
                transform.position += step;
                Vector3 flat = step; flat.y *= .4f;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat.normalized), 1 - Mathf.Exp(-8f * dt));
            }
        }

/// <summary>Crows caw and bats screech as the adventurer draws near, so the player can ready the sword.</summary>
        void Warn(PlayerMovement player, Vector3 chest)
        {
            if (!player || !AudioDirector.Instance) return;
            float d = Vector3.Distance(chest, transform.position);
            if (d > aggroRadius + 14) { warned = false; return; }
            ref float next = ref (kind == Kind.Crow ? ref nextCrowCall : ref nextBatCall);
            bool closing = mode != Mode.Climb && (!warned || d < aggroRadius);
            if (!closing || Time.time < next) return;
            warned = true;
            next = Time.time + Random.Range(kind == Kind.Crow ? 3.5f : 3f, 6f);
            AudioDirector.Instance.PlayAt(kind == Kind.Crow ? Sfx.CrowCaw : Sfx.BatScreech, transform.position, kind == Kind.Crow ? .95f : .8f, Random.Range(.92f, 1.08f), 60);
            LastWarning = kind;
        }
        /// <summary>The last creature kind that called out (read by the automated play-through).</summary>
        public static Kind? LastWarning;

        void Climb(Vector3 from)
        {
            mode = Mode.Climb;
            Vector3 away = transform.position - from; away.y = 0;
            if (away.sqrMagnitude < .01f) away = Random.insideUnitSphere; away.y = 0;
            climbTarget = from + away.normalized * (roostRadius + 2) + Vector3.up * (roostHeight + 1.5f);
        }

        /// <summary>A sword hit. Returns true if the creature fell.</summary>
        public bool Hit(Vector3 from)
        {
            if (!Alive) return false;
            hp--;
            AudioDirector.Instance?.PlayAt(Sfx.Hurt, transform.position, .6f, kind == Kind.Bat ? 1.8f : 1.4f, 30);
            Vfx.Burst(transform.position, new Color(.35f, .3f, .4f), 14, 1.2f);
            if (hp > 0) { Climb(from); return false; }
            StartCoroutine(Fall());
            if (guards && guards.GuardiansDefeated && GameManager.Instance)
                GameManager.Instance.Notify("The crystal's guardians have fallen");
            return true;
        }

        IEnumerator Fall()
        {
            var col = GetComponent<Collider>(); if (col) col.enabled = false;
            Vector3 v = Vector3.up * 2f;
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                v += Physics.gravity * Time.deltaTime;
                transform.position += v * Time.deltaTime;
                transform.Rotate(220 * Time.deltaTime, 0, 160 * Time.deltaTime);
                if (Physics.Raycast(transform.position + Vector3.up * .3f, Vector3.down, .35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) break;
                yield return null;
            }
            Vfx.Burst(transform.position, new Color(.2f, .2f, .25f), 24, 1.6f);
            gameObject.SetActive(false);
        }
    }
}
