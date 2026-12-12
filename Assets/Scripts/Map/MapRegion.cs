using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// A named area of a level. Entering it for the first time "discovers" it: the parchment map stops veiling it
    /// and the area name is announced.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class MapRegion : MonoBehaviour
    {
        public string regionId = "region";
        public string displayName = "Unnamed Glade";
        public bool discoveredAtStart;

        string Key => (Levels.Current != null ? Levels.Current.Scene : "Scene") + "/region/" + regionId;
        public bool Discovered => discoveredAtStart || GameProgress.IsDiscovered(Key);

        /// <summary>World-space XZ rectangle (min, max) of this region.</summary>
        public Rect WorldRect
        {
            get
            {
                var b = GetComponent<BoxCollider>().bounds;
                return Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
            }
        }

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            var game = GameManager.Instance;
            if (!other.GetComponentInParent<PlayerMovement>() || !game || !game.ui) return;
            if (discoveredAtStart || !GameProgress.Discover(Key)) return;
            AudioDirector.Instance.Play(Sfx.Discover, .7f);
            game.ui.ShowRegion(displayName);
        }
    }
}
