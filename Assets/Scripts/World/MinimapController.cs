using UnityEngine;
using System.Collections.Generic;
namespace LostKingdom
{
    [System.Serializable]
    public sealed class MinimapWorldMarker { public Transform target; public RectTransform icon; }
    public sealed class MinimapController : MonoBehaviour
    {
        public Transform target; public Camera mapCamera; public RectTransform playerArrow; public float height = 35, followSharpness = 8;
        public RectTransform markerArea;
        public List<MinimapWorldMarker> markers = new List<MinimapWorldMarker>();
        void LateUpdate()
        {
            if (!target || !mapCamera) return;
            if (GameManager.Instance) mapCamera.enabled = GameManager.Instance.State == GameManager.GameState.Playing || GameManager.Instance.State == GameManager.GameState.Paused;
            Vector3 p = target.position; var desired = new Vector3(p.x, p.y + height, p.z);
            mapCamera.transform.position = Vector3.Lerp(mapCamera.transform.position, desired, 1 - Mathf.Exp(-followSharpness * Time.unscaledDeltaTime));
            mapCamera.transform.rotation = Quaternion.Euler(90, 0, 0);
            if (playerArrow) playerArrow.localEulerAngles = new Vector3(0, 0, -target.eulerAngles.y);
            if (!markerArea) return;
            foreach (var marker in markers)
            {
                if (marker == null || !marker.target || !marker.icon) continue;
                Vector3 viewport = mapCamera.WorldToViewportPoint(marker.target.position);
                bool visible = viewport.z > 0;
                marker.icon.gameObject.SetActive(visible);
                if (!visible) continue;
                marker.icon.anchoredPosition = new Vector2((Mathf.Clamp01(viewport.x) - .5f) * markerArea.rect.width, (Mathf.Clamp01(viewport.y) - .5f) * markerArea.rect.height);
            }
        }
    }
}
