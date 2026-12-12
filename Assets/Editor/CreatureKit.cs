using UnityEditor;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    /// <summary>Builds the cursed creatures (bats and black crows) from simple procedural parts.</summary>
    public static class CreatureKit
    {
        static Mesh Wing(string key, Vector2[] outline)
        {
            var mesh = new Mesh();
            var v = new Vector3[outline.Length + 1]; v[0] = Vector3.zero;
            for (int i = 0; i < outline.Length; i++) v[i + 1] = new Vector3(outline[i].x, 0, outline[i].y);
            var tris = new int[(outline.Length - 1) * 3];
            for (int i = 0; i < outline.Length - 1; i++) { tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2; }
            var uv = new Vector2[v.Length]; for (int i = 0; i < v.Length; i++) uv[i] = new Vector2(v[i].x, v[i].z);
            mesh.vertices = v; mesh.triangles = tris; mesh.uv = uv; mesh.RecalculateNormals();
            return WorldKit.SaveMesh(mesh, key);
        }

        static Material TwoSided(Material m) { m.SetFloat("_Cull", 0); m.doubleSidedGI = true; EditorUtility.SetDirty(m); return m; }

        static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = rot ?? Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        static Creature Body(string name, Transform parent, Vector3 pos, Creature.Kind kind)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var col = go.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = .55f;
            var c = go.AddComponent<Creature>(); c.kind = kind;
            return c;
        }

        public static Creature Bat(Transform parent, Vector3 roost, string name = "Cursed bat")
        {
            var c = Body(name, parent, roost, Creature.Kind.Bat);
            c.health = 1; c.cruiseSpeed = 5f; c.diveSpeed = 12f; c.roostHeight = 3.8f;
            var fur = WorldKit.Plain("Bat fur", new Color(.09f, .07f, .07f), .15f);
            var membrane = TwoSided(WorldKit.Plain("Bat wing", new Color(.13f, .09f, .09f), .25f));
            var eye = WorldKit.Glowing("Creature eyes", new Color(1f, .12f, .05f), 3f);
            var sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx"); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var t = c.transform;
            Part("Body", t, sphere, fur, Vector3.zero, new Vector3(.22f, .2f, .34f));
            Part("Head", t, sphere, fur, new Vector3(0, .04f, .2f), Vector3.one * .17f);
            Part("Ear", t, cube, fur, new Vector3(.05f, .14f, .2f), new Vector3(.03f, .1f, .04f), Quaternion.Euler(0, 0, -15));
            Part("Ear", t, cube, fur, new Vector3(-.05f, .14f, .2f), new Vector3(.03f, .1f, .04f), Quaternion.Euler(0, 0, 15));
            Part("Eye", t, sphere, eye, new Vector3(.04f, .06f, .28f), Vector3.one * .03f);
            Part("Eye", t, sphere, eye, new Vector3(-.04f, .06f, .28f), Vector3.one * .03f);
            var wing = Wing("BatWing", new[] { new Vector2(0, .1f), new Vector2(-.3f, .16f), new Vector2(-.62f, .12f), new Vector2(-.5f, -.02f), new Vector2(-.66f, -.1f), new Vector2(-.36f, -.06f), new Vector2(-.3f, -.18f), new Vector2(-.12f, -.1f), new Vector2(0, -.12f) });
            c.leftWing = new GameObject("Left wing").transform; c.leftWing.SetParent(t, false); c.leftWing.localPosition = new Vector3(-.08f, .03f, 0);
            Part("Membrane", c.leftWing, wing, membrane, Vector3.zero, Vector3.one);
            c.rightWing = new GameObject("Right wing").transform; c.rightWing.SetParent(t, false); c.rightWing.localPosition = new Vector3(.08f, .03f, 0);
            Part("Membrane", c.rightWing, wing, membrane, Vector3.zero, new Vector3(-1, 1, 1));
            t.localScale = Vector3.one * 1.35f;
            return c;
        }

        public static Creature Crow(Transform parent, Vector3 roost, string name = "Black crow")
        {
            var c = Body(name, parent, roost, Creature.Kind.Crow);
            c.health = 2; c.cruiseSpeed = 4.2f; c.diveSpeed = 10f; c.roostHeight = 5f; c.roostRadius = 7f;
            var feathers = TwoSided(WorldKit.Plain("Crow feathers", new Color(.035f, .035f, .045f), .5f));
            var beak = WorldKit.Plain("Crow beak", new Color(.12f, .11f, .1f), .4f);
            var eye = WorldKit.Glowing("Creature eyes", new Color(1f, .12f, .05f), 3f);
            var sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx"); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var t = c.transform;
            Part("Body", t, sphere, feathers, Vector3.zero, new Vector3(.2f, .2f, .42f));
            Part("Head", t, sphere, feathers, new Vector3(0, .07f, .24f), Vector3.one * .15f);
            Part("Beak", t, cube, beak, new Vector3(0, .05f, .35f), new Vector3(.04f, .04f, .14f), Quaternion.Euler(8, 0, 45));
            Part("Eye", t, sphere, eye, new Vector3(.055f, .1f, .28f), Vector3.one * .028f);
            Part("Eye", t, sphere, eye, new Vector3(-.055f, .1f, .28f), Vector3.one * .028f);
            var tail = Wing("CrowTail", new[] { new Vector2(-.06f, 0), new Vector2(-.1f, -.26f), new Vector2(0, -.3f), new Vector2(.1f, -.26f), new Vector2(.06f, 0) });
            Part("Tail", t, tail, feathers, new Vector3(0, .02f, -.18f), Vector3.one, Quaternion.Euler(-8, 0, 0));
            var wing = Wing("CrowWing", new[] { new Vector2(0, .12f), new Vector2(-.3f, .14f), new Vector2(-.58f, .08f), new Vector2(-.74f, -.02f), new Vector2(-.6f, -.1f), new Vector2(-.5f, -.06f), new Vector2(-.42f, -.16f), new Vector2(-.3f, -.1f), new Vector2(-.2f, -.18f), new Vector2(0, -.1f) });
            c.leftWing = new GameObject("Left wing").transform; c.leftWing.SetParent(t, false); c.leftWing.localPosition = new Vector3(-.08f, .05f, .02f);
            Part("Feathers", c.leftWing, wing, feathers, Vector3.zero, Vector3.one);
            c.rightWing = new GameObject("Right wing").transform; c.rightWing.SetParent(t, false); c.rightWing.localPosition = new Vector3(.08f, .05f, .02f);
            Part("Feathers", c.rightWing, wing, feathers, Vector3.zero, new Vector3(-1, 1, 1));
            t.localScale = Vector3.one * 1.3f;
            return c;
        }

        /// <summary>A flock that guards a crystal: it must be defeated before the crystal can be taken.</summary>
        public static Creature[] Guardians(Transform parent, Vector3 centre, int bats, int crows, CrystalShrine shrine, float radius = 6f)
        {
            var g = WorldKit.Group("Crystal guardians", parent);
            var list = new Creature[bats + crows];
            for (int i = 0; i < list.Length; i++)
            {
                float a = i / (float)list.Length * Mathf.PI * 2;
                Vector3 p = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius * .6f;
                var c = i < bats ? Bat(g, p, "Guardian bat") : Crow(g, p, "Guardian crow");
                c.roostRadius = radius; c.aggroRadius = radius + 9; c.leashRadius = radius + 20; c.guards = shrine;
                c.transform.position = p + Vector3.up * c.roostHeight;
                list[i] = c;
            }
            if (shrine) shrine.guardians = list;
            return list;
        }

        /// <summary>A few creatures roosting at a place along the way.</summary>
        public static void Flock(Transform parent, Vector3 centre, int bats, int crows, float radius = 7f)
        {
            var g = WorldKit.Group("Creatures", parent);
            for (int i = 0; i < bats + crows; i++)
            {
                float a = i / (float)(bats + crows) * Mathf.PI * 2;
                Vector3 p = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius * .5f;
                var c = i < bats ? Bat(g, p) : Crow(g, p);
                c.roostRadius = radius; c.transform.position = p + Vector3.up * c.roostHeight;
            }
        }
    }
}
