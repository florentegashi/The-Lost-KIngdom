using UnityEngine;

namespace LostKingdom
{
    /// <summary>Wall slit that fires darts across a corridor at a fixed rhythm.</summary>
    public sealed class DartTrap : MonoBehaviour
    {
        public float interval = 1.8f, phase, speed = 16f, range = 9f;
        public Material dartMaterial;
        float clock;

        void Start() { clock = phase; }

        void Update()
        {
            clock += Time.deltaTime;
            if (clock < interval) return;
            clock -= interval;
            var dart = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dart.name = "Dart";
            Destroy(dart.GetComponent<Collider>());
            dart.transform.SetPositionAndRotation(transform.position, transform.rotation * Quaternion.Euler(90, 0, 0));
            dart.transform.localScale = new Vector3(.035f, .22f, .035f);
            if (dartMaterial) dart.GetComponent<Renderer>().sharedMaterial = dartMaterial;
            dart.AddComponent<Dart>().Launch(transform.forward * speed, range / speed);
            var p = PlayerMovement.Instance;
            if (p && (p.transform.position - transform.position).sqrMagnitude < 300) AudioDirector.Instance.PlayAt(Sfx.TrapWhoosh, transform.position, .4f, 1.5f, 16);
        }
    }
}
