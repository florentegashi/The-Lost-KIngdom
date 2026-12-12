using UnityEngine;

namespace LostKingdom
{
    public enum MapMarkerKind { Landmark, Objective, Clue, Rest, Gate, Crystal }

    /// <summary>Something drawn on the parchment map. Objective areas are drawn as loose circles, not exact points.</summary>
    public sealed class MapMarker : MonoBehaviour
    {
        public MapMarkerKind kind = MapMarkerKind.Landmark;
        public string label;
        [Tooltip("Map circle radius in world metres (objective areas).")] public float areaRadius = 0;
        [Tooltip("Only drawn once this region has been discovered (empty = always).")] public MapRegion requiresRegion;
        [Tooltip("Hidden once this progress flag is set, e.g. a solved puzzle (scene-relative).")] public string hideWhenFlag;
        [Tooltip("Only drawn when this progress flag is set (scene-relative).")] public string showWhenFlag;

        public bool Visible
        {
            get
            {
                string scene = Levels.Current != null ? Levels.Current.Scene : "Scene";
                if (requiresRegion && !requiresRegion.Discovered) return false;
                if (!string.IsNullOrEmpty(hideWhenFlag) && GameProgress.HasFlag(scene + "/" + hideWhenFlag)) return false;
                if (!string.IsNullOrEmpty(showWhenFlag) && !GameProgress.HasFlag(scene + "/" + showWhenFlag)) return false;
                return true;
            }
        }
    }
}
