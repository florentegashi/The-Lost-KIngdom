using UnityEngine;

namespace LostKingdom
{
    /// <summary>Small runtime particle effects shared by pickups, puzzles and hazards.</summary>
    public static class Vfx
    {
        static Material spark;
        public static Material Spark => spark ? spark : spark = Resources.Load<Material>("LostKingdomSpark");

        public static ParticleSystem Burst(Vector3 position, Color color, int count = 40, float speed = 3f, float size = .14f, float life = 1f)
        {
            var go = new GameObject("Burst"); go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = .5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life); main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size); main.startColor = color; main.gravityModifier = -.05f;
            var emission = ps.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, count) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .25f;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = new Gradient { colorKeys = new[] { new GradientColorKey(color, 0), new GradientColorKey(color, 1) }, alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) } };
            var r = ps.GetComponent<ParticleSystemRenderer>(); if (Spark) r.sharedMaterial = Spark;
            ps.Play(); Object.Destroy(go, life + 1);
            return ps;
        }

        /// <summary>Looping soft motes around a point (crystal auras, magic seals).</summary>
        public static ParticleSystem Aura(Transform parent, Color color, float radius = .7f, float rate = 12, float size = .08f)
        {
            var go = new GameObject("Aura"); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = 1.8f; main.startSpeed = .2f; main.startSize = size; main.startColor = color; main.maxParticles = 80;
            var emission = ps.emission; emission.rateOverTime = rate;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = radius;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = new Gradient { colorKeys = new[] { new GradientColorKey(color, 0), new GradientColorKey(color, 1) }, alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .3f), new GradientAlphaKey(0, 1) } };
            var r = ps.GetComponent<ParticleSystemRenderer>(); if (Spark) r.sharedMaterial = Spark;
            ps.Play();
            return ps;
        }

        /// <summary>Sets emission on all renderers below root without creating material instances.</summary>
        public static void SetGlow(Component root, Color color)
        {
            if (!root) return;
            var block = new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                r.GetPropertyBlock(block); block.SetColor("_EmissionColor", color); r.SetPropertyBlock(block);
            }
        }
    }
}
