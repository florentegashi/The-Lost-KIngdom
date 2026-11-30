using System.Collections;
using UnityEngine;
namespace LostKingdom
{
    [RequireComponent(typeof(Collider), typeof(Rigidbody))]
    public sealed class CrumblingPlatform : MonoBehaviour
    {
        [Min(0)] public float warningTime = 1.5f, respawnTime = 4f, shakeAmplitude = .08f, shakeFrequency = 24f;
        Rigidbody body; Vector3 home; Quaternion homeRotation; bool activePlatform;
        void Awake() { home = transform.position; homeRotation = transform.rotation; body = GetComponent<Rigidbody>(); if (body) body.isKinematic = true; }
        void OnCollisionEnter(Collision c) { if (c.collider.GetComponentInParent<RealisticPlayerController>() || c.collider.GetComponentInParent<PlayerMovement>() || c.collider.GetComponentInParent<MixamoPlayerController>()) StepOn(); }
        public void StepOn() { if (!activePlatform) StartCoroutine(Collapse()); }
        IEnumerator Collapse() { activePlatform = true; float t = 0; while (t < warningTime) { t += Time.deltaTime; transform.position = home + Random.insideUnitSphere * shakeAmplitude * (t / Mathf.Max(.01f, warningTime)); yield return null; } if (body) { body.isKinematic = false; body.useGravity = true; } else { var col = GetComponent<Collider>(); col.enabled = false; } yield return new WaitForSeconds(respawnTime); if (body) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.isKinematic = true; } else GetComponent<Collider>().enabled = true; transform.SetPositionAndRotation(home, homeRotation); activePlatform = false; }
    }
}
