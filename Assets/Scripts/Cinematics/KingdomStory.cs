using System;
using System.Collections;
using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// The opening story and the ending, told with camera moves over the kingdom diorama.
    /// Each beat is short: one line of narration while the camera shows what the line says.
    /// </summary>
    public sealed class KingdomStory : MonoBehaviour
    {
        public KingdomDiorama world;
        public Camera cam;
        CinematicOverlay overlay;
        bool skipped;

        public bool Running { get; private set; }

        void EnsureOverlay() { if (!overlay) overlay = CinematicOverlay.Create(transform); }

        // ---------------- camera helpers ----------------
        IEnumerator Move(Vector3 fromPos, Vector3 toPos, Vector3 fromLook, Vector3 toLook, float seconds, float fovFrom = 45, float fovTo = 45)
        {
            for (float t = 0; t < 1 && !skipped; t += Time.unscaledDeltaTime / seconds)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                cam.transform.position = Vector3.Lerp(fromPos, toPos, e);
                cam.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(fromLook, toLook, e) - cam.transform.position);
                cam.fieldOfView = Mathf.Lerp(fovFrom, fovTo, e);
                CheckSkip();
                yield return null;
            }
        }

        IEnumerator Orbit(Vector3 center, float radius, float height, float fromDeg, float toDeg, float seconds, Vector3 lookOffset)
        {
            for (float t = 0; t < 1 && !skipped; t += Time.unscaledDeltaTime / seconds)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, Mathf.SmoothStep(0, 1, t)) * Mathf.Deg2Rad;
                cam.transform.position = center + new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius);
                cam.transform.rotation = Quaternion.LookRotation(center + lookOffset - cam.transform.position);
                CheckSkip();
                yield return null;
            }
        }

        IEnumerator Wait(float seconds) { for (float t = 0; t < seconds && !skipped; t += Time.unscaledDeltaTime) { CheckSkip(); yield return null; } }
        IEnumerator Blend(float from, float to, float seconds) { for (float t = 0; t < 1 && !skipped; t += Time.unscaledDeltaTime / seconds) { world.SetGolden(Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t))); yield return null; } world.SetGolden(to); }
        void CheckSkip() { if (overlay && overlay.SkipProgress >= 1) skipped = true; }

        // ---------------- intro ----------------
        public IEnumerator PlayIntro(Action onFinished)
        {
            Running = true; skipped = false;
            EnsureOverlay(); overlay.SetVisible(true); overlay.AllowSkip = true; overlay.SetBars(true);
            var audio = AudioDirector.Instance;
            yield return SceneFlow.FadeTo(1, .8f);
            world.SetGolden(1); world.ResetCrystals(); world.SetCrystalsVisible(true, 1);
            for (int i = 0; i < 3; i++) world.SetBeacon(i, false);
            if (world.curseStorm) world.curseStorm.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (world.adventurer) world.adventurer.gameObject.SetActive(false);
            audio?.PlayMusic(Music.Menu, 2); audio?.PlayAmbience(Ambience.Forest, 2);
            Vector3 c = world.castle.position, crystal = world.castleCrystalAnchor.position;
            cam.transform.position = c + new Vector3(-150, 70, -190);
            cam.transform.LookAt(c + Vector3.up * 20);
            SceneFlow.FadeTo(0, 1.6f);

            // 1. The kingdom in its golden age.
            overlay.Narrate("Long ago, a kingdom flourished beneath the light of three ancient crystals.", 4.2f);
            yield return Move(c + new Vector3(-150, 70, -190), c + new Vector3(-70, 42, -105), c + Vector3.up * 20, c + Vector3.up * 26, 7.5f, 50, 42);

            // 2. The crystals above the high keep.
            overlay.Narrate("Their radiance kept the forests green, the mountains alive\nand the temples filled with song.", 4f);
            yield return Orbit(crystal, 26, 4, -30, 40, 7f, Vector3.zero);

            // 3. The curse.
            if (!skipped)
            {
                audio?.Play(Sfx.CurseBoom, .9f); audio?.PlayMusic(Music.Temple, 4); audio?.PlayAmbience(Ambience.Night, 3);
                if (world.curseStorm) world.curseStorm.Play(true);
                overlay.Narrate("Then a curse fell upon the land.\nIn a single night, its light was extinguished.", 4.2f);
                StartCoroutine(Blend(1, 0, 5f));
                StartCoroutine(FlickerCrystals(5f));
            }
            yield return Move(crystal + new Vector3(30, 6, -28), crystal + new Vector3(60, 22, -70), crystal, crystal + Vector3.down * 6, 7f, 42, 50);

            // 4. The crystals are torn away in three directions.
            if (!skipped)
            {
                audio?.Play(Sfx.Whoosh, .8f);
                overlay.Narrate("The three crystals were torn apart\nand scattered to the far corners of the kingdom.", 4.2f);
                StartCoroutine(ScatterCrystals(4.5f));
            }
            yield return Move(c + new Vector3(0, 120, -160), c + new Vector3(0, 190, -230), c + Vector3.up * 10, c + new Vector3(0, -10, 60), 7.5f, 55, 62);
            if (world.curseStorm) world.curseStorm.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            // 5. Where they fell.
            string[] lines = { "One lies hidden deep within the Mystic Forest...", "...another beneath the mountain, guarded by the Ancient Cave...", "...and the last within the Lost Temple, where the old kings prayed." };
            for (int i = 0; i < 3 && !skipped; i++)
            {
                var info = Levels.All[i];
                var l = world.landmarks[i].position;
                world.SetBeacon(i, true);
                audio?.Play(Sfx.Shimmer, .5f);
                overlay.Narrate(lines[i], 3.3f);
                overlay.Caption(info.Title, info.Tagline, 2.6f);
                Vector3 dir = (l - c); dir.y = 0; dir.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                yield return Move(l - dir * 70 + side * 25 + Vector3.up * 34, l - dir * 50 - side * 8 + Vector3.up * 22, l + Vector3.up * 6, l + Vector3.up * 8, 5.2f, 48, 40);
            }

            // 6. The adventurer.
            if (!skipped && world.adventurer)
            {
                world.adventurer.gameObject.SetActive(true);
                if (world.adventurerAnimator) world.adventurerAnimator.SetFloat("Speed", .35f);
                StartCoroutine(WalkAdventurer(9f));
                overlay.Narrate("Centuries later, a lone adventurer reaches the edge of the forgotten kingdom.", 4.4f);
                var a = world.adventurer;
                yield return Move(a.position + a.forward * 3.5f + a.right * 1.6f + Vector3.up * 1.4f, a.position - a.forward * 5f + a.right * 1.2f + Vector3.up * 2.1f,
                                  a.position + Vector3.up * 1.5f, a.position + a.forward * 40 + Vector3.up * 6, 8.5f, 38, 50);
            }

            // 7. The mission.
            if (!skipped)
            {
                overlay.Caption("Restore the Light", "Find the three crystals. Return them to the kingdom.", 3.2f);
                yield return Wait(4.6f);
            }
            overlay.ClearNarration();
            Running = false;
            onFinished?.Invoke();
        }

        IEnumerator FlickerCrystals(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = 1 - t / seconds;
                world.SetCrystalsVisible(true, k * (Mathf.PerlinNoise(t * 9, 0) > .35f ? 1 : .2f));
                yield return null;
            }
        }

        IEnumerator ScatterCrystals(float seconds)
        {
            var start = new Vector3[3];
            for (int i = 0; i < 3; i++) { start[i] = world.crystals[i].position; if (world.crystalTrails[i]) world.crystalTrails[i].Play(); }
            world.SetCrystalsVisible(true, .7f);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / seconds)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 end = world.landmarks[i].position + Vector3.up * 4;
                    Vector3 mid = (start[i] + end) * .5f + Vector3.up * 60;
                    float e = Mathf.SmoothStep(0, 1, t);
                    world.crystals[i].position = Vector3.Lerp(Vector3.Lerp(start[i], mid, e), Vector3.Lerp(mid, end, e), e);
                }
                yield return null;
            }
            world.SetCrystalsVisible(false);
            for (int i = 0; i < 3; i++) if (world.crystalTrails[i]) world.crystalTrails[i].Stop();
        }

        IEnumerator WalkAdventurer(float seconds)
        {
            var a = world.adventurer; Vector3 from = a.position, to = world.adventurerPathEnd ? world.adventurerPathEnd.position : from + a.forward * 10;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / seconds)
            {
                a.position = Vector3.Lerp(from, to, t);
                yield return null;
            }
        }

        // ---------------- ending ----------------
        public IEnumerator PlayEnding(Action onFinished)
        {
            Running = true; skipped = false;
            EnsureOverlay(); overlay.SetVisible(true); overlay.AllowSkip = true; overlay.SetBars(true);
            var audio = AudioDirector.Instance;
            world.SetGolden(0); world.SetCrystalsVisible(false);
            if (world.adventurer) world.adventurer.gameObject.SetActive(false);
            for (int i = 0; i < 3; i++) world.SetBeacon(i, true);
            audio?.PlayMusic(Music.Menu, 2); audio?.PlayAmbience(Ambience.Night, 2);
            Vector3 c = world.castle.position;
            cam.transform.position = c + new Vector3(0, 150, -220); cam.transform.LookAt(c);
            SceneFlow.FadeTo(0, 1.5f);

            overlay.Narrate("The three crystals have been found.", 3.4f);
            yield return Move(c + new Vector3(0, 150, -220), c + new Vector3(-40, 120, -190), c, c + Vector3.up * 10, 5f, 60, 58);

            if (!skipped)
            {
                audio?.Play(Sfx.Whoosh, .8f);
                overlay.Narrate("Drawn home by an ancient promise,\nthey return to the heart of the kingdom.", 4.2f);
                StartCoroutine(ReturnCrystals(5f));
            }
            yield return Move(c + new Vector3(-40, 120, -190), c + new Vector3(-30, 60, -110), c + Vector3.up * 10, world.castleCrystalAnchor.position, 6f, 58, 46);

            if (!skipped)
            {
                audio?.Play(Sfx.CrystalCollect, 1f); audio?.PlayMusic(Music.Victory, 3); audio?.PlayAmbience(Ambience.Forest, 4);
                for (int i = 0; i < 3; i++) world.SetBeacon(i, false);
                StartCoroutine(Blend(0, 1, 6f));
                overlay.Narrate("The curse breaks. Light floods the valleys once more.", 4.4f);
            }
            yield return Orbit(world.castleCrystalAnchor.position, 40, 8, 200, 290, 8f, Vector3.down * 10);

            if (!skipped)
            {
                overlay.Narrate("The forgotten kingdom awakens, and its name will be remembered.", 4f);
                yield return Move(c + new Vector3(-160, 60, -160), c + new Vector3(-210, 90, -230), c + Vector3.up * 30, c + Vector3.up * 40, 7f, 50, 55);
            }
            world.SetGolden(1); world.SetCrystalsVisible(true, 1);
            overlay.ClearNarration(); overlay.SetBars(false); overlay.AllowSkip = false;
            Running = false;
            onFinished?.Invoke();
        }

        IEnumerator ReturnCrystals(float seconds)
        {
            world.SetCrystalsVisible(true, 1);
            var start = new Vector3[3];
            for (int i = 0; i < 3; i++) { start[i] = world.landmarks[i].position + Vector3.up * 4; world.crystals[i].position = start[i]; if (world.crystalTrails[i]) world.crystalTrails[i].Play(); }
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / seconds)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 end = world.CrystalHome(i);
                    Vector3 mid = (start[i] + end) * .5f + Vector3.up * 70;
                    float e = Mathf.SmoothStep(0, 1, t);
                    world.crystals[i].position = Vector3.Lerp(Vector3.Lerp(start[i], mid, e), Vector3.Lerp(mid, end, e), e);
                }
                yield return null;
            }
            for (int i = 0; i < 3; i++) { world.crystals[i].position = world.CrystalHome(i); if (world.crystalTrails[i]) world.crystalTrails[i].Stop(); }
        }

        public void HideOverlay() { if (overlay) { overlay.SetBars(false); overlay.ClearNarration(); overlay.SetVisible(false); } }
    }
}
