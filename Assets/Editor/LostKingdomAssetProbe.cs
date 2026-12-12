using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    // Batch-mode probe of imported third-party assets (clip names, hierarchy, renderers).
    public static class LostKingdomAssetProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh();
            var sb = new StringBuilder();
            foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { "Assets/ExternalAssets/Character/Quaternius" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                sb.AppendLine("== " + path);
                var all = AssetDatabase.LoadAllAssetsAtPath(path);
                var avatar = all.OfType<Avatar>().FirstOrDefault();
                sb.AppendLine($"  avatar={(avatar ? avatar.name + " valid=" + avatar.isValid + " human=" + avatar.isHuman : "none")}");
                var clips = all.OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
                sb.AppendLine($"  clips({clips.Count}): " + string.Join(", ", clips.Select(c => $"{c.name}[{c.length:F2}{(c.isLooping ? ",L" : "")}]")));
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go)
                {
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r is SkinnedMeshRenderer sk && sk.sharedMesh) sb.AppendLine($"    mesh {sk.sharedMesh.name} sub={sk.sharedMesh.subMeshCount} verts={sk.sharedMesh.vertexCount} shapes=" + string.Join("/", Enumerable.Range(0, sk.sharedMesh.blendShapeCount).Select(i => sk.sharedMesh.GetBlendShapeName(i)))); sb.AppendLine($"  renderer {r.name} ({r.GetType().Name}) mats={r.sharedMaterials.Length} bounds={r.bounds.size:F2}" + (r is SkinnedMeshRenderer s ? $" bones={s.bones.Length} root={(s.rootBone ? s.rootBone.name : "-")}" : ""));
                    }
                    var head = go.GetComponentsInChildren<Transform>(true).Where(t => t.name.ToLower().Contains("head") || t.name.ToLower().Contains("spine") || t.name == "root").Select(t => t.name);
                    sb.AppendLine("  bones: " + string.Join(",", head));
                }
            }
            System.IO.File.WriteAllText("Logs/AssetProbe.txt", sb.ToString());
        }
    }
}
