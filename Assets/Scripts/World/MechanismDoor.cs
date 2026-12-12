using System.Collections.Generic;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// Stone door or portcullis that slides open. Opens permanently when activated, or while enough pressure plates
    /// power it (requiredPower). Optionally sets the next objective the first time it opens.
    /// </summary>
    public sealed class MechanismDoor : MonoBehaviour, IActivatable, ISwitchable
    {
        public Vector3 openOffset = new Vector3(0, -4.2f, 0);
        public float openSpeed = 1.6f;
        public int requiredPower = 1;
        public bool latchOpen;
        [TextArea] public string openedObjective;
        public string openedNotice;

        readonly HashSet<Object> power = new HashSet<Object>();
        Vector3 closed; bool open, latched, announced; float lastSound;

        void Awake() { closed = transform.localPosition; }

        public void Activate() { latched = true; SetOpen(true); }

        public void SetPowered(Object source, bool powered)
        {
            if (powered) power.Add(source); else power.Remove(source);
            bool want = power.Count >= requiredPower;
            if (want && latchOpen) latched = true;
            SetOpen(want || latched);
        }

        void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            if (Time.time - lastSound > .3f) { lastSound = Time.time; AudioDirector.Instance.PlayAt(Sfx.StoneGrind, transform.position, .9f, .8f); }
            var cam = GameManager.Instance ? GameManager.Instance.cameraRig : null;
            if (cam) cam.AddShake(.05f, .6f);
            if (open && !announced)
            {
                announced = true;
                var game = GameManager.Instance;
                if (game)
                {
                    if (!string.IsNullOrEmpty(openedNotice)) game.Notify(openedNotice, Sfx.PuzzleSolved);
                    if (!string.IsNullOrEmpty(openedObjective)) game.SetObjective(openedObjective);
                }
            }
        }

        void Update()
        {
            Vector3 target = closed + (open ? openOffset : Vector3.zero);
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, openSpeed * Time.deltaTime);
        }
    }
}
