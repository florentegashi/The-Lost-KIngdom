using System.Collections;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>Old stone that shakes, then falls shortly after being stepped on, and later returns.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class CrumblingPlatform : MonoBehaviour, IUnsafeGround, IResettable
    {
        [Min(0)] public float warningTime = 1.1f, respawnTime = 4f, shakeAmplitude = .06f;
        Vector3 home; Quaternion homeRotation; bool busy; Collider col;

        void Awake() { home = transform.position; homeRotation = transform.rotation; col = GetComponent<Collider>(); }
        public void StepOn() { if (!busy && gameObject.activeInHierarchy) StartCoroutine(Collapse()); }

        public void ResetState()
        {
            StopAllCoroutines(); busy = false; col.enabled = true;
            transform.SetPositionAndRotation(home, homeRotation);
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = true;
        }

        IEnumerator Collapse()
        {
            busy = true;
            AudioDirector.Instance.PlayAt(Sfx.StoneGrind, transform.position, .6f, 1.3f);
            for (float t = 0; t < warningTime; t += Time.deltaTime)
            { transform.position = home + Random.insideUnitSphere * shakeAmplitude * (t / warningTime); yield return null; }
            col.enabled = false;
            Vfx.Burst(transform.position, new Color(.45f, .4f, .34f, .8f), 24, 1.2f, .25f, 1.4f);
            Vector3 v = Vector3.zero; Vector3 spin = Random.onUnitSphere * 90;
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            { v += Physics.gravity * Time.deltaTime; transform.position += v * Time.deltaTime; transform.Rotate(spin * Time.deltaTime); yield return null; }
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            yield return new WaitForSeconds(respawnTime);
            ResetState();
        }
    }
}
