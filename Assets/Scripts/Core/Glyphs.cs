using System.Collections.Generic;
using UnityEngine;

namespace LostKingdom
{
    public enum Glyph { Sun, Moon, Leaf, Water, Star, Mountain, Flame, Eye }

    /// <summary>
    /// Ancient rune symbols drawn procedurally as anti-aliased strokes. The same glyph textures are carved
    /// (emissive) into puzzle stones and shown in the clue/notification UI, so clues and mechanisms always match.
    /// </summary>
    public static class Glyphs
    {
        static readonly Dictionary<(Glyph, int), Texture2D> Textures = new Dictionary<(Glyph, int), Texture2D>();
        static readonly Dictionary<Glyph, Sprite> Sprites = new Dictionary<Glyph, Sprite>();

        public static string Name(Glyph g) => g switch
        {
            Glyph.Sun => "Sun", Glyph.Moon => "Moon", Glyph.Leaf => "Leaf", Glyph.Water => "River", Glyph.Star => "Star",
            Glyph.Mountain => "Mountain", Glyph.Flame => "Flame", _ => "Eye"
        };

        public static Sprite Sprite(Glyph g)
        {
            if (Sprites.TryGetValue(g, out var s) && s) return s;
            var tex = Texture(g, 128);
            return Sprites[g] = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f));
        }

        /// <summary>White glyph on transparent background (alpha = stroke coverage).</summary>
        public static Texture2D Texture(Glyph g, int size)
        {
            if (Textures.TryGetValue((g, size), out var cached) && cached) return cached;
            var segments = Strokes(g);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Glyph " + g, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float width = .075f, aa = 2.2f / size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1);
                    float d = float.MaxValue;
                    for (int i = 0; i < segments.Count; i += 2) d = Mathf.Min(d, SegmentDistance(p, segments[i], segments[i + 1]));
                    float a = Mathf.Clamp01((width + aa - d) / (2 * aa));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply(true, false);
            Textures[(g, size)] = tex;
            return tex;
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        static List<Vector2> Strokes(Glyph g)
        {
            var s = new List<Vector2>();
            void Line(Vector2 a, Vector2 b) { s.Add(a); s.Add(b); }
            void Poly(params Vector2[] pts) { for (int i = 0; i + 1 < pts.Length; i++) Line(pts[i], pts[i + 1]); }
            void Arc(Vector2 c, float r, float from, float to, int steps = 28)
            {
                for (int i = 0; i < steps; i++)
                {
                    float a0 = Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad, a1 = Mathf.Lerp(from, to, (i + 1) / (float)steps) * Mathf.Deg2Rad;
                    Line(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r);
                }
            }
            switch (g)
            {
                case Glyph.Sun:
                    Arc(Vector2.zero, .34f, 0, 360);
                    for (int i = 0; i < 8; i++) { float a = i * 45 * Mathf.Deg2Rad; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); Line(d * .52f, d * (i % 2 == 0 ? .84f : .72f)); }
                    break;
                case Glyph.Moon:
                    Arc(Vector2.zero, .68f, 55, 305, 40);
                    Arc(new Vector2(.32f, 0), .55f, 82, 278, 34);
                    break;
                case Glyph.Leaf:
                    Arc(new Vector2(.45f, -.1f), .8f, 112, 205, 24);
                    Arc(new Vector2(-.45f, .1f), .8f, -68, 25, 24);
                    Line(new Vector2(-.3f, -.75f), new Vector2(.32f, .75f));
                    Line(new Vector2(-.05f, -.12f), new Vector2(.28f, -.2f)); Line(new Vector2(.08f, .2f), new Vector2(-.22f, .25f));
                    break;
                case Glyph.Water:
                    for (int row = -1; row <= 1; row++)
                    {
                        var pts = new Vector2[17];
                        for (int i = 0; i < pts.Length; i++) { float x = Mathf.Lerp(-.78f, .78f, i / 16f); pts[i] = new Vector2(x, row * .42f + Mathf.Sin(x * 7.5f) * .1f); }
                        Poly(pts);
                    }
                    break;
                case Glyph.Star:
                    {
                        var pts = new Vector2[6];
                        for (int i = 0; i < 6; i++) { float a = (90 + i * 144) * Mathf.Deg2Rad; pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .8f; }
                        Poly(pts);
                    }
                    break;
                case Glyph.Mountain:
                    Poly(new Vector2(-.85f, -.55f), new Vector2(-.3f, .45f), new Vector2(0, -.05f), new Vector2(.35f, .65f), new Vector2(.85f, -.55f));
                    Line(new Vector2(-.85f, -.55f), new Vector2(.85f, -.55f));
                    Poly(new Vector2(.18f, .34f), new Vector2(.35f, .42f), new Vector2(.52f, .34f));
                    break;
                case Glyph.Flame:
                    Arc(new Vector2(0, -.25f), .45f, 180, 360, 20);
                    Poly(new Vector2(-.45f, -.25f), new Vector2(-.35f, .2f), new Vector2(-.08f, .45f), new Vector2(0, .85f), new Vector2(.12f, .5f), new Vector2(.38f, .25f), new Vector2(.45f, -.25f));
                    Poly(new Vector2(-.12f, -.4f), new Vector2(-.15f, -.05f), new Vector2(0, .2f), new Vector2(.12f, -.05f), new Vector2(.12f, -.4f));
                    break;
                default:
                    Arc(new Vector2(0, -.55f), .9f, 38, 142, 24);
                    Arc(new Vector2(0, .55f), .9f, 218, 322, 24);
                    Arc(Vector2.zero, .2f, 0, 360, 18);
                    break;
            }
            return s;
        }
    }
}
