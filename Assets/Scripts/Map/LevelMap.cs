using UnityEngine;

namespace LostKingdom
{
    /// <summary>Describes the drawn parchment map of a level: the world rectangle it covers and its illustration.</summary>
    public sealed class LevelMap : MonoBehaviour
    {
        public static LevelMap Instance { get; private set; }
        public Texture2D illustration;
        public Vector2 worldMin = new Vector2(-150, -150), worldMax = new Vector2(150, 150);
        public string mapTitle = "Mystic Forest";

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>World XZ position to 0..1 map coordinates.</summary>
        public Vector2 ToMap(Vector3 world) => new Vector2(Mathf.InverseLerp(worldMin.x, worldMax.x, world.x), Mathf.InverseLerp(worldMin.y, worldMax.y, world.z));
    }
}
