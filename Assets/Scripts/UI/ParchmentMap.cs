using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LostKingdom
{
    /// <summary>
    /// Full-screen hand-drawn parchment map (M / Tab / HUD button). Shows the level illustration, veils areas that
    /// have not been explored, names discovered areas, draws landmarks and loose circles around objective areas,
    /// lists copied clue carvings, and marks the adventurer's live position and facing.
    /// </summary>
    public sealed class ParchmentMap : MonoBehaviour
    {
        public static readonly Color Ink = new Color(.24f, .15f, .08f);
        static readonly Color Red = new Color(.55f, .12f, .08f);
        static Sprite parchment, arrow, ring, dot;

        GameManager game;
        CanvasGroup group;
        RectTransform content, player;
        readonly List<(MapRegion region, Image veil, TMP_Text label)> regions = new List<(MapRegion, Image, TMP_Text)>();
        readonly List<(MapMarker marker, RectTransform icon)> markers = new List<(MapMarker, RectTransform)>();
        RectTransform clueStrip;
        TMP_Text title;
        Vector2 size = new Vector2(1300, 780);

        public static ParchmentMap Create(Transform root, GameManager game)
        {
            var rt = UIKit.Stretch(UIKit.Rect(root, "Parchment map"), root);
            var map = rt.gameObject.AddComponent<ParchmentMap>();
            map.game = game;
            map.Build(rt);
            return map;
        }

        void Build(RectTransform rt)
        {
            group = rt.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0; group.blocksRaycasts = group.interactable = false;
            var shade = UIKit.Image(rt, UIKit.VignetteSprite(), new Color(0, 0, 0, .92f), "Shade"); UIKit.Stretch(shade.rectTransform, rt); shade.raycastTarget = true;
            var dim = UIKit.Image(rt, null, new Color(0, 0, 0, .55f), "Dim"); UIKit.Stretch(dim.rectTransform, rt);

            var sheet = UIKit.Image(rt, ParchmentSprite(), Color.white, "Sheet");
            UIKit.Place(sheet.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 10), new Vector2(1560, 990));
            sheet.type = Image.Type.Simple;

            title = UIKit.Text(sheet.transform, "", 40, Ink, TextAlignmentOptions.Center, UIKit.TitleFont);
            title.characterSpacing = 14;
            UIKit.PlacePivot(title.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -34), new Vector2(1000, 56));
            var rule = UIKit.Image(sheet.transform, UIKit.Divider(), new Color(Ink.r, Ink.g, Ink.b, .7f), "Rule");
            UIKit.PlacePivot(rule.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -88), new Vector2(380, 18));

            content = UIKit.Rect(sheet.transform, "Drawing");
            UIKit.Place(content, new Vector2(.5f, .5f), new Vector2(0, -6), size);
            var lm = LevelMap.Instance;
            if (lm && lm.illustration)
            {
                var raw = new GameObject("Illustration", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                raw.transform.SetParent(content, false); UIKit.Stretch(raw.rectTransform, content);
                raw.texture = lm.illustration; raw.color = new Color(1, 1, 1, .92f); raw.raycastTarget = false;
                // Keep the world aspect ratio inside the drawing area.
                Vector2 world = lm.worldMax - lm.worldMin;
                float aspect = world.x / Mathf.Max(1, world.y);
                size = aspect > size.x / size.y ? new Vector2(size.x, size.x / aspect) : new Vector2(size.y * aspect, size.y);
                content.sizeDelta = size;
            }
            title.text = lm ? lm.mapTitle.ToUpperInvariant() : (game.Level != null ? game.Level.Title.ToUpperInvariant() : "MAP");

            foreach (var r in FindObjectsByType<MapRegion>(FindObjectsSortMode.None)) AddRegion(r);
            foreach (var m in FindObjectsByType<MapMarker>(FindObjectsSortMode.None)) AddMarker(m);

            player = UIKit.Rect(content, "You");
            var halo = UIKit.Image(player, UIKit.GlowSprite(), new Color(.75f, .2f, .1f, .5f), "Halo");
            UIKit.Place(halo.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(70, 70));
            var a = UIKit.Image(player, ArrowSprite(), Red, "Arrow");
            UIKit.Place(a.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(34, 40));
            player.sizeDelta = new Vector2(40, 40);

            clueStrip = UIKit.Rect(sheet.transform, "Clues");
            UIKit.PlacePivot(clueStrip, new Vector2(0, 0), new Vector2(0, 0), new Vector2(80, 30), new Vector2(700, 70));

            var legend = UIKit.Text(sheet.transform, "<b>M</b>  close     ·     <color=#8c2a1a>red arrow</color>  you     ·     <color=#8c2a1a>circles</color>  areas of interest", 20, new Color(Ink.r, Ink.g, Ink.b, .85f), TextAlignmentOptions.BottomRight);
            UIKit.PlacePivot(legend.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-80, 36), new Vector2(900, 30));
        }

        Vector2 MapPos(Vector3 world)
        {
            var lm = LevelMap.Instance;
            Vector2 uv = lm ? lm.ToMap(world) : new Vector2(.5f, .5f);
            return new Vector2((uv.x - .5f) * size.x, (uv.y - .5f) * size.y);
        }

        void AddRegion(MapRegion r)
        {
            var lm = LevelMap.Instance; if (!lm) return;
            Rect w = r.WorldRect;
            Vector2 a = MapPos(new Vector3(w.xMin, 0, w.yMin)), b = MapPos(new Vector3(w.xMax, 0, w.yMax));
            var veil = UIKit.Image(content, UIKit.SoftSprite(), new Color(.86f, .77f, .6f, .9f), "Veil " + r.displayName);
            veil.type = Image.Type.Sliced;
            UIKit.Place(veil.rectTransform, new Vector2(.5f, .5f), (a + b) * .5f, (b - a) + new Vector2(40, 40));
            var label = UIKit.Text(content, r.displayName, 22, Ink, TextAlignmentOptions.Center, UIKit.TitleFont);
            label.characterSpacing = 3;
            UIKit.Place(label.rectTransform, new Vector2(.5f, .5f), (a + b) * .5f + new Vector2(0, (b - a).y * .5f - 22), new Vector2(Mathf.Max(220, (b - a).x), 30));
            regions.Add((r, veil, label));
        }

        void AddMarker(MapMarker m)
        {
            var icon = UIKit.Rect(content, "Marker " + m.label);
            Vector2 p = MapPos(m.transform.position);
            UIKit.Place(icon, new Vector2(.5f, .5f), p, new Vector2(30, 30));
            switch (m.kind)
            {
                case MapMarkerKind.Objective:
                {
                    var lm = LevelMap.Instance;
                    float r = lm ? m.areaRadius / (lm.worldMax.x - lm.worldMin.x) * size.x : 40;
                    var c = UIKit.Image(icon, RingSprite(), new Color(Red.r, Red.g, Red.b, .85f), "Circle");
                    UIKit.Place(c.rectTransform, new Vector2(.5f, .5f), Vector2.zero, Vector2.one * Mathf.Max(40, r * 2));
                    break;
                }
                case MapMarkerKind.Crystal:
                {
                    var c = UIKit.Image(icon, UIKit.CrystalSprite(), Ink, "Crystal");
                    UIKit.Place(c.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(20, 34));
                    break;
                }
                case MapMarkerKind.Clue:
                {
                    var c = UIKit.Image(icon, DotSprite(), Ink, "Clue");
                    UIKit.Place(c.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(16, 16));
                    var g = UIKit.Image(icon, RingSprite(), Ink, "Ring");
                    UIKit.Place(g.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(30, 30));
                    break;
                }
                case MapMarkerKind.Rest:
                {
                    var c = UIKit.Image(icon, UIKit.DiamondSprite(), new Color(.62f, .38f, .1f), "Rest");
                    UIKit.Place(c.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(16, 16));
                    break;
                }
                default:
                {
                    var c = UIKit.Image(icon, UIKit.DiamondSprite(), Ink, "Mark");
                    UIKit.Place(c.rectTransform, new Vector2(.5f, .5f), Vector2.zero, m.kind == MapMarkerKind.Gate ? new Vector2(26, 26) : new Vector2(20, 20));
                    break;
                }
            }
            if (!string.IsNullOrEmpty(m.label))
            {
                var t = UIKit.Text(icon, m.label, m.kind == MapMarkerKind.Objective ? 21 : 19, m.kind == MapMarkerKind.Objective ? Red : Ink, TextAlignmentOptions.Center);
                t.fontStyle = FontStyles.Italic;
                float below = m.kind == MapMarkerKind.Objective ? 0 : -26;
                UIKit.Place(t.rectTransform, new Vector2(.5f, .5f), new Vector2(0, below), new Vector2(260, 28));
            }
            markers.Add((m, icon));
        }

        public void Show(bool visible)
        {
            if (visible) Refresh();
            group.alpha = visible ? 1 : 0; group.blocksRaycasts = group.interactable = visible;
        }

        void Refresh()
        {
            foreach (var (region, veil, label) in regions)
            {
                bool known = region.Discovered;
                veil.enabled = !known;
                label.color = known ? Ink : new Color(Ink.r, Ink.g, Ink.b, .35f);
                label.text = known ? region.displayName : "Unexplored";
            }
            foreach (var (marker, icon) in markers) icon.gameObject.SetActive(marker && marker.Visible);

            foreach (Transform c in clueStrip) Destroy(c.gameObject);
            var clues = FindObjectsByType<ClueStone>(FindObjectsSortMode.None);
            System.Array.Sort(clues, (x, y) => x.order.CompareTo(y.order));
            int shown = 0;
            foreach (var clue in clues)
            {
                if (!clue.Read) continue;
                var cell = UIKit.Rect(clueStrip, "Clue");
                UIKit.PlacePivot(cell, new Vector2(0, 0), new Vector2(0, 0), new Vector2(shown * 92, 0), new Vector2(80, 70));
                var g = UIKit.Image(cell, Glyphs.Sprite(clue.glyph), Ink, "Glyph");
                UIKit.PlacePivot(g.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(48, 48));
                for (int i = 0; i < clue.order; i++)
                {
                    var n = UIKit.Image(cell, UIKit.DiamondSprite(), Ink, "Notch");
                    UIKit.Place(n.rectTransform, new Vector2(.5f, 0), new Vector2((i - (clue.order - 1) * .5f) * 13, 8), new Vector2(9, 9));
                }
                shown++;
            }
            if (shown > 0)
            {
                var head = UIKit.Text(clueStrip, "COPIED CARVINGS", 16, new Color(Ink.r, Ink.g, Ink.b, .8f), TextAlignmentOptions.BottomLeft, UIKit.TitleFont);
                head.characterSpacing = 6;
                UIKit.PlacePivot(head.rectTransform, new Vector2(0, 1), new Vector2(0, 0), new Vector2(0, 4), new Vector2(400, 24));
            }
        }

        void Update()
        {
            if (group.alpha < .01f || !game || !game.player) return;
            Transform p = game.player.transform;
            player.anchoredPosition = MapPos(p.position);
            player.localEulerAngles = new Vector3(0, 0, -p.eulerAngles.y);
            float pulse = 1 + Mathf.Sin(Time.unscaledTime * 4) * .08f;
            player.localScale = Vector3.one * pulse;
        }

        // ---------------- generated art ----------------
        public static Sprite ParchmentSprite()
        {
            if (parchment) return parchment;
            const int w = 512, h = 330;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Parchment" };
            var px = new Color[w * h];
            Color baseCol = new Color(.87f, .78f, .6f), stain = new Color(.7f, .56f, .36f), burn = new Color(.32f, .2f, .1f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)h;
                    float n = Mathf.PerlinNoise(u * 6, v * 4) * .5f + Mathf.PerlinNoise(u * 18 + 3, v * 12 + 7) * .3f + Mathf.PerlinNoise(u * 60, v * 40) * .2f;
                    Color c = Color.Lerp(baseCol, stain, Mathf.SmoothStep(.45f, .85f, n));
                    float edge = Mathf.Min(Mathf.Min(u, 1 - u) * w / h, Mathf.Min(v, 1 - v));
                    float ragged = edge + (Mathf.PerlinNoise(u * 30, v * 30) - .5f) * .035f;
                    c = Color.Lerp(c, burn, Mathf.SmoothStep(.09f, .0f, ragged) * .85f);
                    float alpha = ragged < .012f ? 0 : 1;
                    px[y * w + x] = new Color(c.r, c.g, c.b, alpha);
                }
            tex.SetPixels(px); tex.Apply(true);
            return parchment = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f));
        }

        static Sprite ArrowSprite()
        {
            if (arrow) return arrow;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Vector2 a = new Vector2(32, 62), b = new Vector2(6, 4), c = new Vector2(32, 18), d = new Vector2(58, 4);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var p = new Vector2(x + .5f, y + .5f);
                    bool inside = InTri(p, a, b, c) || InTri(p, a, c, d);
                    tex.SetPixel(x, y, new Color(1, 1, 1, inside ? 1 : 0));
                }
            tex.Apply();
            return arrow = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f));
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
        static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

        static Sprite RingSprite()
        {
            if (ring) return ring;
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float ang = Mathf.Atan2(y - 64, x - 64);
                    float wobble = Mathf.Sin(ang * 3) * 1.2f + Mathf.Sin(ang * 7 + 1) * .6f;
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(64, 64)) - (58 + wobble);
                    // Hand-inked: dashed stroke.
                    float dash = Mathf.Sin(ang * 18) > -.4f ? 1 : 0;
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(2.2f - Mathf.Abs(d)) * dash));
                }
            tex.Apply();
            return ring = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f));
        }

        static Sprite DotSprite()
        {
            if (dot) return dot;
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(14 - Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(16, 16)))));
            tex.Apply();
            return dot = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f));
        }
    }
}
