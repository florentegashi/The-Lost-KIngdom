using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LostKingdom
{
    /// <summary>
    /// Browser builds draw everything on one thread, so thousands of separate objects are the main cost. This skips objects
    /// that are so small and far away that they would cover only a few pixels. Colliders, lights and game logic are not touched.
    /// </summary>
    public sealed class DistantDetail : MonoBehaviour
    {
        struct Item { public Renderer renderer; public Vector3 centre; public float reach; public bool hidden; }

        const int PerFrame = 1200;
        readonly List<Item> items = new List<Item>();
        int next;
        bool high;
        // What the level itself asks for, so that changing the quality back and forth never goes beyond it.
        readonly List<(Terrain terrain, float trees, float detail, float error)> terrains = new List<(Terrain, float, float, float)>();

#if UNITY_WEBGL && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            var go = new GameObject("Distant detail"); DontDestroyOnLoad(go); go.AddComponent<DistantDetail>();
        }
#endif

        void OnEnable() { SceneManager.sceneLoaded += Collect; }
        void OnDisable() { SceneManager.sceneLoaded -= Collect; }

        void Collect(Scene scene, LoadSceneMode mode)
        {
            items.Clear(); next = 0;
            terrains.Clear();
            foreach (var t in Terrain.activeTerrains) terrains.Add((t, t.treeDistance, t.detailObjectDistance, t.heightmapPixelError));
            LightenTerrain();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                // Only scenery that was combined at build time: it never moves, so its place can be remembered.
                if (!r.isPartOfStaticBatch) continue;
                var bounds = r.bounds; float size = bounds.size.magnitude;
                if (size > 12) continue; // Trees, walls and rocks that shape the view always stay.
                items.Add(new Item { renderer = r, centre = bounds.center, reach = size });
            }
        }

        /// <summary>Most triangles belong to the trees on the terrain. Far ones stand in fog behind nearer trunks.</summary>
        void LightenTerrain()
        {
            high = GameSettings.HighQuality;
            QualitySettings.lodBias = high ? 1 : .7f; // Trees change to their simpler versions a little sooner.
            foreach (var (terrain, trees, detail, error) in terrains)
            {
                if (!terrain) continue;
                // At this distance the fog of the level covers about two thirds (light) or nine tenths (high) of an object.
                float fog = RenderSettings.fog && RenderSettings.fogDensity > 0 ? (high ? 1.5f : 1.05f) / RenderSettings.fogDensity : 5000;
                terrain.treeDistance = Mathf.Min(trees, Mathf.Max(fog, 120));
                terrain.heightmapPixelError = Mathf.Max(error, high ? 5 : 8);
                terrain.detailObjectDistance = Mathf.Min(detail, high ? 80 : 45);
            }
        }

        void LateUpdate()
        {
            if (high != GameSettings.HighQuality) LightenTerrain();
            var cam = Camera.main; if (!cam || items.Count == 0) return;
            Vector3 eye = cam.transform.position;
            // Distance per metre of object size at which it covers roughly 1.5 % (light) or 1 % (high) of the picture's height.
            float perMetre = (GameSettings.HighQuality ? 100f : 65f) * .55f / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            for (int n = Mathf.Min(PerFrame, items.Count); n > 0; n--)
            {
                if (next >= items.Count) next = 0;
                var item = items[next];
                float limit = item.reach * perMetre; if (item.hidden) limit *= .93f; // A small gap keeps objects from flickering at the edge.
                bool hide = (item.centre - eye).sqrMagnitude > limit * limit;
                if (hide != item.hidden && item.renderer) { item.renderer.forceRenderingOff = hide; item.hidden = hide; items[next] = item; }
                next++;
            }
        }
    }
}
