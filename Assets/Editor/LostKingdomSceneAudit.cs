using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    // Batch-mode audit: dumps the saved MysticForest scene so changes can be planned against real data.
    public static class LostKingdomSceneAudit
    {
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MysticForest.unity");
            var sb = new StringBuilder();
            sb.AppendLine("ROOTS");
            foreach (var root in scene.GetRootGameObjects())
            {
                var b = Bounds(root);
                sb.AppendLine($"  {root.name} active={root.activeSelf} children={root.GetComponentsInChildren<Transform>(true).Length} comps=[{string.Join(",", root.GetComponents<Component>().Where(c => c).Select(c => c.GetType().Name))}] bounds={b.center:F0}/{b.size:F0}");
                foreach (Transform child in root.transform)
                    sb.AppendLine($"     - {child.name} ({child.GetComponentsInChildren<Transform>(true).Length}) [{string.Join(",", child.GetComponents<Component>().Where(c => c && !(c is Transform)).Select(c => c.GetType().Name))}] pos={child.position:F1}");
            }
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToList();
            sb.AppendLine("WORLD TEXT");
            foreach (var go in all.Where(g => g.GetComponent<TextMesh>() || g.GetComponent<TMPro.TextMeshPro>()))
                sb.AppendLine($"  {Path(go)} text='{(go.GetComponent<TextMesh>() ? go.GetComponent<TextMesh>().text : go.GetComponent<TMPro.TextMeshPro>().text)}'");
            sb.AppendLine("SUSPECT NAMES");
            string[] keys = { "wall", "boundary", "barrier", "sign", "arrow", "board", "border", "fence", "edge", "invisible", "label", "marker", "lantern" };
            foreach (var go in all.Where(g => keys.Any(k => g.name.ToLowerInvariant().Contains(k))))
                sb.AppendLine($"  {Path(go)} active={go.activeInHierarchy} renderer={(bool)go.GetComponent<Renderer>()} collider={(bool)go.GetComponent<Collider>()} pos={go.transform.position:F1} scale={go.transform.lossyScale:F1}");
            sb.AppendLine("KEY COMPONENTS");
            foreach (var type in new[] { typeof(Camera), typeof(Light), typeof(Terrain), typeof(Canvas), typeof(CharacterController), typeof(Animator), typeof(AudioSource), typeof(UnityEngine.Rendering.Volume), typeof(ParticleSystem), typeof(MonoBehaviour) })
            {
                var comps = all.SelectMany(g => g.GetComponents(type)).Where(c => c).ToList();
                if (type == typeof(MonoBehaviour))
                {
                    foreach (var grp in comps.GroupBy(c => c.GetType().FullName)) sb.AppendLine($"  MB {grp.Key} x{grp.Count()} e.g. {Path(grp.First().gameObject)}");
                    continue;
                }
                sb.AppendLine($"  {type.Name} x{comps.Count}: {string.Join(" | ", comps.Take(8).Select(c => Path(c.gameObject)))}");
            }
            var missing = all.Count(g => g.GetComponents<Component>().Any(c => c == null));
            sb.AppendLine($"Missing script components: {missing}");
            sb.AppendLine($"Total objects: {all.Count}  Renderers: {all.Count(g => g.GetComponent<Renderer>())}");
            var animators = all.Select(g => g.GetComponent<Animator>()).Where(a => a).ToList();
            foreach (var a in animators) sb.AppendLine($"  Animator {Path(a.gameObject)} avatar={(a.avatar ? a.avatar.name + " human=" + a.avatar.isHuman : "none")} ctrl={(a.runtimeAnimatorController ? a.runtimeAnimatorController.name : "none")}");
            sb.AppendLine($"RenderPipeline: {UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline?.name}  fog={RenderSettings.fog} {RenderSettings.fogMode} skybox={RenderSettings.skybox?.name}");
            System.IO.File.WriteAllText("Logs/SceneAudit.txt", sb.ToString());
        }

        static string Path(GameObject g) { var s = g.name; var t = g.transform.parent; while (t) { s = t.name + "/" + s; t = t.parent; } return s; }
        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }
    }
}
