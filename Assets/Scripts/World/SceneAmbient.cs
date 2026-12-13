using UnityEngine;
using UnityEngine.Rendering;

namespace LostKingdom
{
    /// <summary>
    /// Applies the scene's flat ambient light at runtime. The ambient light colour only reaches URP through the
    /// ambient probe, which Unity fills in when lighting is generated; generated scenes never bake, so without this
    /// a scene with no sun (the cave) renders its unlit areas pitch black.
    /// </summary>
    public sealed class SceneAmbient : MonoBehaviour
    {
        public Color ambient = new Color(.42f, .46f, .54f);

        void OnEnable() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient);
            RenderSettings.ambientProbe = sh;
        }
    }
}
