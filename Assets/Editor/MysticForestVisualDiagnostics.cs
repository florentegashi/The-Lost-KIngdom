using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostKingdom.Editor
{
    public static class MysticForestVisualDiagnostics
    {
        [MenuItem("LostKingdom/Diagnose Mystic Forest Visual Issues")]
        public static void Diagnose()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.GetActiveScene().path != "Assets/Scenes/MysticForest.unity")
                EditorSceneManager.OpenScene("Assets/Scenes/MysticForest.unity", OpenSceneMode.Single);

            var report = new StringBuilder();
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            int invalidShaders = 0, magentaMaterials = 0, missingScripts = 0;
            foreach (var renderer in renderers)
            {
                var assignedMaterials = renderer.sharedMaterials;
                if (assignedMaterials.Length == 0 || assignedMaterials.Any(material => !material))
                    report.AppendLine($"NULL MATERIAL | {renderer.name} @ {renderer.transform.position:F2} | bounds={renderer.bounds} | slots={assignedMaterials.Length}");
                foreach (var material in assignedMaterials)
                {
                    if (!material) continue;
                    var shader = material.shader;
                    if (!shader || !shader.isSupported)
                    {
                        invalidShaders++;
                        report.AppendLine($"UNSUPPORTED MATERIAL | {renderer.name} @ {renderer.transform.position:F2} | {material.name} | shader={(shader ? shader.name : "<missing>")}");
                    }
                    Color baseColor = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                        : material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                    if (baseColor.r > .78f && baseColor.g < .25f && baseColor.b > .68f)
                    {
                        magentaMaterials++;
                        report.AppendLine($"MAGENTA MATERIAL | {renderer.name} @ {renderer.transform.position:F2} | {material.name} | shader={(shader ? shader.name : "<missing>")} | color={baseColor}");
                    }
                    Color emission = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
                    if (emission.r > .7f && emission.g < .3f && emission.b > .45f)
                        report.AppendLine($"PINK EMISSION | {renderer.name} @ {renderer.transform.position:F2} | bounds={renderer.bounds} | material={material.name} | emission={emission}");
                }
            }

            foreach (var transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (transform.GetComponents<Component>().Any(component => !component))
                {
                    missingScripts++;
                    report.AppendLine($"MISSING COMPONENT | {transform.name} @ {transform.position:F2}");
                }
            }

            var floor = GameObject.Find("Forest entrance ground");
            var naturalFloor = GameObject.Find("Forest entrance ground natural surface");
            var path = GameObject.Find("Continuous winding forest path");
            DescribeRenderer(report, "GROUND", floor);
            DescribeRenderer(report, "NATURAL GROUND", naturalFloor);
            DescribeRenderer(report, "PATH", path);
            foreach (var transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                string name = transform.name.ToLowerInvariant();
                if (!(name.Contains("ground") || name.Contains("path") || name.Contains("road") || name.Contains("trail"))) continue;
                if (transform.TryGetComponent<Renderer>(out var renderer))
                    DescribeRenderer(report, "GROUND/PATH OBJECT", transform.gameObject);
            }
            foreach (var renderer in renderers)
            {
                if (renderer.gameObject.name.IndexOf("foliage", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    renderer.gameObject.name.IndexOf("needle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    renderer.transform.root.name == "Mystic Forest outer grove v2")
                {
                    string mats = string.Join(",", renderer.sharedMaterials.Where(m => m).Select(m =>
                    {
                        Color color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                        return m.name + "=" + color;
                    }));
                    report.AppendLine($"TREE FOLIAGE | {renderer.name} | root={renderer.transform.root.name} | mats={mats}");
                }
                Vector3 size = renderer.bounds.size;
                float wide = Mathf.Max(size.x, size.z);
                if (size.y < 1f || wide > .8f || size.y / Mathf.Max(.001f, wide) < 4f) continue;
                string materialNames = string.Join(",", renderer.sharedMaterials.Where(m => m).Select(m => m.name));
                report.AppendLine($"SLENDER MESH | {renderer.name} @ {renderer.transform.position:F2} | bounds={renderer.bounds} | materials={materialNames}");
            }
            foreach (var mushroom in Object.FindObjectsByType<PoisonMushroom>(FindObjectsInactive.Exclude))
            {
                report.AppendLine($"MUSHROOM | {mushroom.name} @ {mushroom.transform.position:F2} scale={mushroom.transform.lossyScale}");
                foreach (var renderer in mushroom.GetComponentsInChildren<Renderer>(true))
                    report.AppendLine($"  PART | {renderer.name} @ {renderer.transform.position:F2} | bounds={renderer.bounds} | material={(renderer.sharedMaterial ? renderer.sharedMaterial.name : "<none>")}");
            }
            report.AppendLine($"SUMMARY | visible renderers={renderers.Length} | unsupported material slots={invalidShaders} | magenta materials={magentaMaterials} | objects with missing scripts={missingScripts}");
            File.WriteAllText("Logs/MysticForestVisualDiagnostics.txt", report.ToString());
            Debug.Log("Mystic Forest visual diagnostics written to Logs/MysticForestVisualDiagnostics.txt\n" + report);
        }

        static void DescribeRenderer(StringBuilder report, string label, GameObject obj)
        {
            if (!obj) { report.AppendLine($"{label} | <not found>"); return; }
            var renderer = obj.GetComponent<Renderer>();
            var filter = obj.GetComponent<MeshFilter>();
            var collider = obj.GetComponent<Collider>();
            report.AppendLine($"{label} | enabled={(renderer && renderer.enabled)} | material={(renderer && renderer.sharedMaterial ? renderer.sharedMaterial.name : "<none>")} | shader={(renderer && renderer.sharedMaterial && renderer.sharedMaterial.shader ? renderer.sharedMaterial.shader.name : "<none>")} | bounds={(renderer ? renderer.bounds.ToString() : "<none>")} | mesh={(filter && filter.sharedMesh ? filter.sharedMesh.name : "<none>")} | collider={(collider ? collider.GetType().Name + " enabled=" + collider.enabled : "<none>")}");
        }
    }
}
