#if UNITY_EDITOR || LK_ONLINE_TEST
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LostKingdom.Testing
{
    /// <summary>
    /// Editor-only automated play-through. Started by LostKingdom.EditorTools.PlaythroughTest in play mode: plays the
    /// whole game from the title screen to the ending through simulated input and direct interactions, checks each
    /// mechanic, captures screenshots to Logs/Playtest and reports every console error. Only in the editor and in the test
    /// builds (BuildTools.BuildOnlineTest*), never in the released game.
    /// </summary>
    public sealed class PlaythroughDriver : MonoBehaviour
    {
        public static int Failures, Passes;
        static readonly List<string> Errors = new List<string>();
        static readonly List<string> Report = new List<string>();
        public static Action<int> OnFinished;

        DemoInput.Simulation sim;
        PlayerMovement P => PlayerMovement.Instance;
        GameManager Game => GameManager.Instance;

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Application.logMessageReceived += OnLog;
            sim = new DemoInput.Simulation();
            DemoInput.Simulated = sim;
            Creature.Passive = true; Creature.LastWarning = null; // creatures only fight during the combat checks
            Directory.CreateDirectory("Logs/Playtest");
        }

        void OnDestroy() { Application.logMessageReceived -= OnLog; DemoInput.Simulated = null; Creature.Passive = false; }

        // Average and slowest frame rate while a level is being played.
        string measured; int frames; float seconds, slowest;

        void Update()
        {
            string level = Game && Game.IsPlaying && !SceneFlow.Busy ? SceneManager.GetActiveScene().name : null;
            if (level != measured)
            {
                if (measured != null && seconds > 5) Note($"{measured}: {frames / seconds:0} frames per second on average over {seconds:0} s, slowest frame {slowest * 1000:0} ms");
                measured = level; frames = 0; seconds = slowest = 0; return;
            }
            if (level == null) return;
            frames++; seconds += Time.unscaledDeltaTime; slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
        }

        static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                Errors.Add(type + ": " + message + "\n" + stack);
        }

        static void Check(bool ok, string what)
        {
            if (ok) Passes++; else Failures++;
            string line = (ok ? "PASS " : "FAIL ") + what;
            Report.Add(line);
            Debug.Log("LKTEST " + line);
        }

        static void Note(string what) { Report.Add("NOTE " + what); Debug.Log("LKTEST NOTE " + what); }

        IEnumerator Start()
        {
            float started = Time.realtimeSinceStartup;
            yield return Guard(Menu(), "menu");
            yield return Guard(Forest(), "forest");
            yield return Guard(Cave(), "cave");
            yield return Guard(Temple(), "temple");
            yield return Guard(Ending(), "ending");
            Check(Errors.Count == 0, "no console errors or exceptions during the play-through (" + Errors.Count + ")");
            foreach (var e in Errors) Debug.Log("LKTEST ERROR " + e.Replace("\n", " | "));
            Report.Insert(0, $"Play-through finished in {Time.realtimeSinceStartup - started:0}s: {Passes} passed, {Failures} failed, {Errors.Count} console errors");
            File.WriteAllLines("Logs/Playtest/report.txt", Report);
            Debug.Log("LKTEST " + Report[0]);
            OnFinished?.Invoke(Failures);
        }

        IEnumerator Guard(IEnumerator routine, string stage)
        {
            // Runs a stage; an exception inside it fails that stage but the run continues.
            while (true)
            {
                object current;
                try { if (!routine.MoveNext()) break; current = routine.Current; }
                catch (Exception e) { Check(false, stage + " stage threw " + e.GetType().Name + ": " + e.Message); Debug.LogException(e); yield break; }
                yield return current;
            }
        }

        // ---------------- helpers ----------------
        IEnumerator WaitUntil(Func<bool> condition, float timeout, string what)
        {
            float t = 0;
            while (!condition() && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            Check(condition(), what);
        }

        static IEnumerator Wait(float seconds) { float t = 0; while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; } }

        IEnumerator Ready(string scene)
        {
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == scene && Game && Game.IsPlaying && !SceneFlow.Busy, 90, scene + " loads and becomes playable");
            yield return Wait(1f);
        }

        /// <summary>Feeds camera-relative movement so the adventurer walks along a world direction.</summary>
        IEnumerator Walk(Vector3 worldDir, float seconds, bool sprint = false)
        {
            float t = 0;
            while (t < seconds)
            {
                var cam = Camera.main.transform;
                Vector3 f = cam.forward; f.y = 0; f.Normalize(); Vector3 r = cam.right; r.y = 0; r.Normalize();
                Vector3 d = worldDir; d.y = 0; d.Normalize();
                sim.move = new Vector2(Vector3.Dot(d, r), Vector3.Dot(d, f)); sim.sprint = sprint;
                t += Time.deltaTime; yield return null;
            }
            sim.move = Vector2.zero; sim.sprint = false;
        }

        void Place(Vector3 pos, Vector3 face)
        {
            P.Teleport(pos, Quaternion.LookRotation(new Vector3(face.x, 0, face.z)));
            if (Game.cameraRig) Game.cameraRig.SnapBehindTarget();
        }

        static IEnumerator Shot(string name)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // browser-test.mjs photographs the page itself when it reads this line.
            Debug.Log("LKTEST SHOT " + name); yield return Wait(1f); yield break;
#else
            yield return null; // WaitForEndOfFrame never resumes in batch mode
            var cam = Camera.main; if (!cam) yield break;
            const int w = 1600, h = 900;
            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new Dictionary<Canvas, RenderMode>();
            foreach (var c in canvases) if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { modes[c] = c.renderMode; c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + .05f; }
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture; cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render(); cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev; cam.targetTexture = prevTarget; RenderTexture.ReleaseTemporary(rt);
            foreach (var kv in modes) { kv.Key.renderMode = kv.Value; }
            File.WriteAllBytes("Logs/Playtest/" + name + ".png", tex.EncodeToPNG());
            Destroy(tex);
#endif
        }

        static T Find<T>() where T : UnityEngine.Object => FindAnyObjectByType<T>();

        // ---------------- stages ----------------
        IEnumerator Menu()
        {
            // The play-through tests the game itself, so PlaythroughTest selects a separate device slot: no account, and no real save is touched.
            GameProgress.Erase();
            yield return WaitUntil(() => Find<MainMenuController>() != null, 30, "title screen loads");
            yield return Wait(3f);
            yield return Shot("01_title");
            var menu = Find<MainMenuController>();
            Check(GameProgress.IsUnlocked(0) && !GameProgress.IsUnlocked(1) && !GameProgress.IsUnlocked(2), "Levels menu: only Level 1 is open at the start");
            menu.OpenLevels();
            yield return Wait(.8f);
            yield return Shot("01b_levels_menu");
            var levelsField = typeof(MainMenuController).GetField("levels", BindingFlags.Instance | BindingFlags.NonPublic);
            var close = typeof(MainMenuController).GetMethod("CloseOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
            close.Invoke(menu, new object[] { levelsField.GetValue(menu), true });
            yield return Wait(.5f);
            var begin = typeof(MainMenuController).GetMethod("BeginNewGame", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(begin != null, "title screen exposes the New Game action");
            begin.Invoke(menu, null);
            yield return Wait(9f);
            yield return Shot("02_intro_story");
            yield return Wait(9f);
            yield return Shot("03_intro_story_curse");
            sim.skip = true;
            yield return Ready("MysticForest");
            sim.skip = false;
        }

        IEnumerator Forest()
        {
            yield return Shot("10_forest_start");
#if UNITY_WEBGL && !UNITY_EDITOR
            // browser-test.mjs clicks into the game and then takes the mouse away, as Escape does in a browser.
            Debug.Log("LKTEST TAKE MOUSE");
            yield return WaitUntil(() => Game.State == GameManager.GameState.Paused, 15, "taking the mouse away in the browser pauses the game");
            Game.SetPaused(false); yield return Wait(.5f);
#endif
            CheckMovingPartsVisible("forest");
            // Losing: three defeats end the game; "Try again" restarts the level.
            Check(Game.Lives == 3, "the adventurer starts the level with 3 lives");
            for (int i = 0; i < 3; i++)
            {
                yield return Wait(1.3f);
                P.Damage(P.Health, P.transform.position + Vector3.forward, 0);
                if (i < 2) { yield return WaitUntil(() => Game.IsPlaying && P.Health == P.maxHealth, 12, "defeat " + (i + 1) + " sends the adventurer back with " + (2 - i) + " lives left"); Check(Game.Lives == 2 - i, "lives counter shows " + Game.Lives); }
            }
            yield return WaitUntil(() => Game.State == GameManager.GameState.GameOver, 6, "the third defeat is Game Over");
            yield return Wait(2f);
            yield return Shot("09_game_over");
            Game.RestartLevel();
            yield return WaitUntil(() => SceneFlow.Busy, 5, "Try again reloads the level");
            yield return Ready("MysticForest");
            Check(Game.Lives == 3 && P.Health == P.maxHealth, "after Try again the level starts fresh with 3 lives");
            yield return TreeCollision();
            Check(P.Health == P.maxHealth, "adventurer starts at full health");
            // Walking and running.
            Vector3 start = P.transform.position;
            var anim = P.animator;
            float speedParam = 0;
            var walk = StartCoroutine(Walk(Vector3.forward, 2.5f, true));
            for (float t = 0; t < 2.4f; t += Time.deltaTime) { if (anim) speedParam = Mathf.Max(speedParam, anim.GetFloat("Speed")); yield return null; }
            yield return Shot("11_forest_running");
            yield return walk;
            float moved = Vector3.Distance(start, P.transform.position);
            Check(moved > 8, $"adventurer runs with simulated input ({moved:0.0} m in 2.5 s)");
            Check(speedParam > .6f, $"run animation is driven by speed (Speed peaked at {speedParam:0.00})");
            // Jumping.
            yield return Wait(.3f);
            float y0 = P.transform.position.y; float peak = y0;
            sim.jump = true;
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { peak = Mathf.Max(peak, P.transform.position.y); yield return null; }
            Check(peak - y0 > .8f, $"jump lifts the adventurer ({peak - y0:0.00} m)");
            Check(P.IsGrounded, "adventurer lands after the jump");
            // Map.
            sim.map = true; yield return Wait(.6f);
            Check(Game.State == GameManager.GameState.Map, "M opens the parchment map");
            yield return Shot("12_forest_map");
            sim.map = true; yield return Wait(.6f);
            Check(Game.State == GameManager.GameState.Playing, "M closes the map");
            // Pause.
            sim.pause = true; yield return Wait(.5f);
            Check(Game.State == GameManager.GameState.Paused && Time.timeScale == 0, "Escape pauses the game");
            yield return Shot("13_pause_menu");
            sim.pause = true; yield return Wait(.5f);
            Check(Game.State == GameManager.GameState.Playing && Time.timeScale == 1, "Escape resumes");

            // Camera: it must turn only with the mouse, never by itself.
            var camT = Camera.main.transform;
            Quaternion before = camT.rotation;
            yield return Walk(new Vector3(1, 0, 1), 3f, true);
            float drift = Quaternion.Angle(before, camT.rotation);
            Check(drift < .5f, $"the camera does not turn by itself while the adventurer runs ({drift:0.00} deg)");
            before = camT.rotation;
            yield return Wait(2f);
            drift = Quaternion.Angle(before, camT.rotation);
            Check(drift < .1f, $"the camera stays exactly where it is when the adventurer stops ({drift:0.00} deg)");
            sim.look = new Vector2(30, 0);
            yield return Wait(.5f);
            sim.look = Vector2.zero;
            float turned = Quaternion.Angle(before, camT.rotation);
            yield return Wait(1f);
            float settle = Quaternion.Angle(before, camT.rotation) - turned;
            Check(turned > 2 && Mathf.Abs(settle) < .1f, $"moving the mouse turns the camera ({turned:0.0} deg) and it holds when the mouse stops");

            // Boundary: walk east into the forest edge for several seconds.
            Place(new Vector3(108, 0, 12) + Vector3.up * (EditorHeight(108, 12) + .3f), Vector3.right);
            yield return Wait(.5f);
            yield return Walk(Vector3.right, 5f, true);
            float ex = P.transform.position.x / 120f, ez = (P.transform.position.z - 12) / 150f;
            float e = Mathf.Sqrt(ex * ex + ez * ez);
            Check(e < 1.04f, $"invisible boundary keeps the adventurer inside the forest (ellipse {e:0.00})");
            yield return Shot("14_forest_edge");

            // Falling: drop the adventurer below the world.
            int hp = P.Health;
            Place(new Vector3(0, -30, -100), Vector3.forward);
            yield return Wait(4.5f);
            Check(P.Health == hp - 1 && P.transform.position.y > -5 && Game.IsPlaying, $"falling costs one heart and returns the adventurer to safety (health {P.Health})");

            // Clues.
            int readCount = 0;
            foreach (var clue in FindObjectsByType<ClueStone>(FindObjectsSortMode.None))
            {
                Place(clue.transform.position + clue.transform.rotation * Vector3.back * 2f, clue.transform.position - (clue.transform.position + clue.transform.rotation * Vector3.back * 2f));
                yield return Wait(.6f);
                clue.Interact(P);
                yield return Wait(1.2f);
                if (clue.order == 1) yield return Shot("15_forest_clue_card");
                Check(clue.Read, "carving '" + clue.clueId + "' can be read");
                if (++readCount == 2)
                {
                    sim.map = true; yield return Wait(.8f);
                    var map = FindObjectsByType<ParchmentMap>(FindObjectsSortMode.None).FirstOrDefault();
                    var letters = map ? map.GetComponentsInChildren<RectTransform>(true).Where(rt => rt.name.StartsWith("Carving ")).ToArray() : new RectTransform[0];
                    Check(letters.Length == FindObjectsByType<ClueStone>(FindObjectsSortMode.None).Length && letters.All(lt => lt.gameObject.activeInHierarchy), $"every old carving is marked on the map as a letter ({letters.Length})");
                    yield return Shot("15b_forest_map_carvings");
                    sim.map = true; yield return Wait(.6f);
                }
            }
            Check(Game.Objective.StartsWith("Wake the Circle"), "objective advances once every carving is read: " + Game.Objective);

            // Puzzle: wrong stone first, then the right order.
            var puzzle = Find<SequencePuzzle>();
            var wrong = puzzle.solution[3];
            Place(wrong.transform.position + Vector3.back * 2.2f, Vector3.forward);
            yield return Wait(.4f);
            wrong.Interact(P); yield return Wait(.8f);
            Check(!wrong.Lit, "a stone woken out of order goes dark again");
            foreach (var node in puzzle.solution)
            {
                Vector3 toNode = node.transform.position - puzzle.transform.position; toNode.y = 0;
                Place(node.transform.position - node.transform.forward * -2.2f, -node.transform.forward);
                yield return Wait(.5f);
                node.Interact(P);
                yield return Wait(.9f);
            }
            yield return WaitUntil(() => puzzle.Solved, 5, "the Circle of Stones accepts Leaf, River, Moon, Sun");
            var gate = Find<AncientGate>();
            yield return WaitUntil(() => gate.IsOpen, 10, "the ancient gate opens");
            var leafRenderer = gate.leftLeaf.GetComponentInChildren<Renderer>();
            Check(!leafRenderer.isPartOfStaticBatch, "the gate leaves are free to move (not frozen by static batching)");
            Vector3 LeafCentre() { var b = new Bounds(gate.leftLeaf.position, Vector3.zero); foreach (var r in gate.leftLeaf.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds); return b.center; }
            Vector3 leafStart = LeafCentre();
            yield return Wait(2.5f);
            yield return Shot("16a_forest_gate_opening");
            yield return Wait(4f);
            yield return Shot("16_forest_gate_open");
            float swung = Vector3.Angle(gate.leftLeaf.right, Vector3.right), leafMoved = Vector3.Distance(LeafCentre(), leafStart);
            Check(swung > 80 && leafMoved > 1.5f, $"the gate leaves visibly swing open ({swung:0}°, leaf moved {leafMoved:0.0} m)");
            var shrine = Find<CrystalShrine>();
            Check(!Find<Inscription>(), "no verse sends the crystal elsewhere: it waits in the sanctuary");
            Check(Vector3.Distance(shrine.transform.position, gate.leftLeaf.position) < 45 && shrine.transform.position.z > gate.leftLeaf.position.z + 10, "the crystal rests behind the gate, at the end of the level");
            sim.map = true; yield return Wait(.9f);
            yield return Shot("18_forest_map_crystal");
            sim.map = true; yield return Wait(.6f);
            // Walk through the open gate into the sanctuary.
            Vector3 gateFront = new Vector3(0, 0, 92); gateFront.y = EditorHeight(gateFront.x, gateFront.z) + .3f;
            Place(gateFront, Vector3.forward);
            yield return Walk(Vector3.forward, 4.5f, true);
            Check(P.transform.position.z > 104, "the adventurer walks through the open gate (z " + P.transform.position.z.ToString("0.0") + ")");
            yield return Shot("17_forest_sanctuary");
            Place(shrine.transform.position + Vector3.back * 3f + Vector3.down * 1.5f, Vector3.forward);
            yield return Wait(4f);
            yield return FightGuardians(shrine, "forest");
            yield return Shot("19_forest_crystal");
            shrine.Interact(P);
            yield return Wait(3.5f);
            yield return Shot("19_crystal_collected");
            yield return WaitUntil(() => GameProgress.HasCrystal(0), 10, "crystal 1 is saved");
            yield return Ready("AncientCave");
        }

        string Under() => Physics.Raycast(P.transform.position + Vector3.up * .5f, Vector3.down, out var h, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? h.collider.name + " (" + h.collider.GetType().Name + ") at " + h.point.y.ToString("0.00") : "nothing";

/// <summary>Lets the guardians attack, swings the sword at them until all have fallen, and checks both directions of the fight.</summary>
        IEnumerator FightGuardians(CrystalShrine shrine, string where)
        {
            Check(shrine.guardians.Length > 0 && !shrine.Available, where + ": guardians keep the crystal until they fall");
            Check(Creature.LastWarning != null, where + ": the guardians call out as the adventurer approaches (" + Creature.LastWarning + ")");
            Creature.Passive = false;
            int hurt = 0; int lastHealth = P.Health; float t = 0, swing = 0; bool shot = false;
            while (!shrine.GuardiansDefeated && t < 60)
            {
                if (P.Health < lastHealth) hurt++;
                if (P.Health < P.maxHealth) { P.Heal(); Game.ui.SetHealth(P.Health, P.maxHealth); }
                lastHealth = P.Health;
                swing -= Time.deltaTime;
                if (swing <= 0 && Game.IsPlaying && (t > 5f || hurt > 0)) { sim.attack = true; swing = .6f; } // let them strike first
                if (!shot && t > 2.2f) { shot = true; yield return Shot(where + "_fight"); }
                t += Time.deltaTime; yield return null;
            }
            Creature.Passive = true; Creature.LastWarning = null;
            Check(hurt > 0, where + ": the creatures dive and strike the adventurer (" + hurt + " hits)");
            Check(shrine.GuardiansDefeated, $"{where}: the sword brings down every guardian ({t:0}s)");
            yield return Wait(1.5f);
            Check(shrine.Available, where + ": the crystal can be taken once the guardians have fallen");
        }

/// <summary>Runs the adventurer straight at a few tree trunks and checks that the bark stops them.</summary>
        IEnumerator TreeCollision()
        {
            var terrain = Terrain.activeTerrain; var data = terrain.terrainData;
            Vector3 home = P.transform.position; int tested = 0, inside = 0; string worst = "";
            foreach (var tree in data.treeInstances)
            {
                var proto = data.treePrototypes[tree.prototypeIndex].prefab;
                var cap = proto.GetComponent<CapsuleCollider>(); if (!cap) continue;
                Vector3 at = Vector3.Scale(tree.position, data.size) + terrain.transform.position;
                if ((at - home).magnitude > 60 || tree.widthScale < .9f) continue;
                float radius = cap.radius * tree.widthScale;
                Vector3 dir = Quaternion.Euler(0, tested * 97, 0) * Vector3.forward;
                Vector3 start = at - dir * (radius + 3f); start.y = terrain.SampleHeight(start) + terrain.transform.position.y + .3f;
                if (Mathf.Abs(start.y - at.y) > 1.2f) continue;
                Place(start, dir);
                yield return Walk(dir, 1.8f, true);
                Vector3 d = P.transform.position - at; d.y = 0;
                float gap = d.magnitude - radius; // the adventurer's own capsule keeps a further ~0.3 m
                if (gap < 0) { inside++; worst += $" {proto.name} {gap:0.00}"; }
                if (++tested >= 6) break;
            }
            Check(tested >= 4 && inside == 0, $"tree trunks stop the adventurer ({tested} trees tested{(inside > 0 ? ", inside:" + worst : "")})");
            Place(home, Vector3.forward); yield return Wait(.5f);
        }

/// <summary>
        /// Crosses the Chasm of Echoes the way a player does, with only stick and jump: run, jump at each edge,
        /// wait on the last pillar for the slab, ride it, then hop the crumbling stones before they fall.
        /// </summary>
        IEnumerator CrossChasm()
        {
            P.Heal(); Game.ui.SetHealth(P.Health, P.maxHealth);
            Place(new Vector3(0, .3f, 48), Vector3.forward);
            yield return Wait(1f);
            int falls = 0, hp0 = P.Health; float t = 0; float lowest = 0; string log = "";
            bool shot = false;
            while (t < 45 && P.transform.position.z < 95)
            {
                Vector3 pos = P.transform.position; lowest = Mathf.Min(lowest, pos.y);
                if (pos.y < -4) { falls++; log += $" fell at z {pos.z:0.0};"; sim.move = Vector2.zero; float w = 0; while (w < 8 && !(Game.IsPlaying && P.transform.position.y > -2)) { w += Time.unscaledDeltaTime; yield return null; } P.Heal(); t += 3; continue; }
                bool ground(Vector3 at) => Physics.Raycast(at + Vector3.up * .6f, Vector3.down, 1.6f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                Vector3 dir; bool go = true;
                if (!shot && pos.z > 70) { shot = true; yield return Shot("21a_cave_chasm_bridge"); }
                // Steer back onto the crossing line.
                dir = (new Vector3(-pos.x * .6f, 0, 1)).normalized;
                var cam = Camera.main.transform; Vector3 f = cam.forward; f.y = 0; f.Normalize(); Vector3 r = cam.right; r.y = 0; r.Normalize();
                sim.move = go ? new Vector2(Vector3.Dot(dir, r), Vector3.Dot(dir, f)) : Vector2.zero; sim.sprint = false;
                if (go && P.IsGrounded && !ground(pos + Vector3.forward * 1.1f)) sim.jump = true;
                t += Time.deltaTime; yield return null;
            }
            sim.move = Vector2.zero; sim.sprint = false;
            Check(P.transform.position.z > 93 && falls == 0, $"a player can cross the Chasm of Echoes by running and jumping ({t:0}s, falls {falls}{log})");
            yield return Wait(1f);
        }

/// <summary>Moving things must not be static-batched, or their picture stays put while their collider moves.</summary>
        void CheckMovingPartsVisible(string level)
        {
            var movers = new List<Component>();
            movers.AddRange(FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None)); movers.AddRange(FindObjectsByType<PushableBlock>(FindObjectsSortMode.None));
            movers.AddRange(FindObjectsByType<MechanismDoor>(FindObjectsSortMode.None)); movers.AddRange(FindObjectsByType<AncientGate>(FindObjectsSortMode.None));
            movers.AddRange(FindObjectsByType<CrumblingPlatform>(FindObjectsSortMode.None)); movers.AddRange(FindObjectsByType<SwingingObstacle>(FindObjectsSortMode.None));
            movers.AddRange(FindObjectsByType<TimedHazard>(FindObjectsSortMode.None)); movers.AddRange(FindObjectsByType<PressurePlate>(FindObjectsSortMode.None));
            int renderers = 0; var frozen = new List<string>();
            foreach (var m in movers) foreach (var r in m.GetComponentsInChildren<Renderer>(true)) { renderers++; if (r.isPartOfStaticBatch) frozen.Add(m.name + "/" + r.name); }
            Check(renderers > 0 && frozen.Count == 0, $"{level}: every moving part is drawn where it really is ({movers.Count} movers, {renderers} meshes{(frozen.Count > 0 ? ", frozen: " + string.Join(", ", frozen.Take(6)) : "")})");
        }

        static float EditorHeight(float x, float z)
        {
            var t = Terrain.activeTerrain; return t ? t.SampleHeight(new Vector3(x, 0, z)) + t.transform.position.y : 0;
        }

        IEnumerator Cave()
        {
            yield return Shot("20_cave_start");
            CheckMovingPartsVisible("cave");
            yield return CrossChasm();
            Check(FindObjectsByType<CrumblingPlatform>(FindObjectsSortMode.None).Length == 2, "the broken bridge has only two crumbling stones");
            // Crumbling stones give way.
            yield return Wait(4f); // let the stones the crossing used come back
            foreach (var cp in FindObjectsByType<CrumblingPlatform>(FindObjectsSortMode.None)) cp.ResetState();
            var crumble = Find<CrumblingPlatform>();
            var col = crumble.GetComponent<Collider>();
            Place(crumble.transform.position + Vector3.up * .7f, Vector3.forward);
            yield return Wait(.5f);
            Note("on crumbling stone: under " + Under() + ", grounded " + P.IsGrounded + ", collider " + (col ? col.GetType().Name + " on " + col.name : "none"));
            yield return Wait(2.6f);
            Check(!col.enabled, "a crumbling stone falls after being stood on");
            yield return Wait(1f);
            yield return WaitUntil(() => Game.IsPlaying && P.transform.position.y > -5 && P.IsGrounded, 10, "after the fall the adventurer is back at the last resting place");

            // Hall of Blades: run the length of it and see that traps can hurt.
            P.Heal(); Game.ui.SetHealth(P.Health, P.maxHealth);
            Place(new Vector3(0, .3f, 104), Vector3.forward);
            yield return Wait(.5f);
            int before = P.Health;
            yield return Walk(Vector3.forward, 2.8f, false);
            yield return Shot("22_cave_blades");
            yield return Walk(Vector3.forward, 5f, true);
            Note($"Hall of Blades run-through: health {before} -> {P.Health} (hits depend on timing)");
            yield return Wait(3f);

            // Hall of Weights: push a block, then complete the plates.
            P.Heal(); Game.ui.SetHealth(P.Health, P.maxHealth);
            var blocks = FindObjectsByType<PushableBlock>(FindObjectsSortMode.None);
            Array.Sort(blocks, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            var west = blocks[0];
            Vector3 b0 = west.transform.position;
            Place(b0 + Vector3.left * 1.7f + Vector3.down * .6f, Vector3.right);
            yield return Wait(.4f);
            yield return Walk(Vector3.right, 3.5f);
            float pushed = west.transform.position.x - b0.x;
            Check(pushed > 2f, $"the adventurer pushes a heavy block ({pushed:0.0} m)");
            yield return Shot("23_cave_push");
            var plates = FindObjectsByType<PressurePlate>(FindObjectsSortMode.None);
            Array.Sort(plates, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            var door = Find<MechanismDoor>(); float doorY = door.transform.position.y;
            west.transform.position = plates[0].transform.position + Vector3.up * 1f;
            yield return Wait(1f);
            Check(door.transform.position.y > doorY - .1f, "one weighted plate is not enough");
            blocks[1].transform.position = plates[1].transform.position + Vector3.up * 1f;
            var latch = Find<PowerLatch>();
            yield return WaitUntil(() => latch.Fired, 3, "two weighted plates wake the mechanism");
            yield return Wait(5f);
            Check(door.transform.position.y < doorY - 5, "the sealed door sinks open");
            yield return Shot("24_cave_door_open");
            // Ferry ride.
            MovingPlatform ferry = null;
            foreach (var mp in FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None)) if (mp.name.Contains("ferry")) ferry = mp;
            Check(ferry && ferry.running, "the stone ferry wakes with the door");
            Place(new Vector3(0, .3f, 215.5f), Vector3.forward);
            yield return Wait(.5f);
            yield return WaitUntil(() => ferry.transform.position.z < 221.6f, 40, "the ferry returns to the near shore");
            Place(ferry.transform.position + Vector3.up * .5f, Vector3.forward);
            yield return Wait(1f);
            yield return Shot("25_cave_ferry");
            yield return WaitUntil(() => P.transform.position.z > 235, 20, "the ferry carries the adventurer across the lake");
            var shrine = Find<CrystalShrine>();
            Place(shrine.transform.position + Vector3.back * 2.6f, Vector3.forward);
            yield return Wait(1f);
            yield return Shot("26_cave_crystal");
            yield return FightGuardians(shrine, "cave");
            shrine.Interact(P);
            yield return WaitUntil(() => GameProgress.HasCrystal(1), 15, "crystal 2 is saved");
            yield return Ready("LostTemple");
        }

        IEnumerator Temple()
        {
            yield return Shot("30_temple_start");
            CheckMovingPartsVisible("temple");
            // Mirrors: east 6 turns, south 4, west 3.
            var mirrors = FindObjectsByType<BeamMirror>(FindObjectsSortMode.None);
            var turns = new Dictionary<string, int> { { "Mirror east", 6 }, { "Mirror south", 4 }, { "Mirror west", 3 } };
            foreach (var m in mirrors)
            {
                Place(m.transform.position + Vector3.back * 2.2f + Vector3.up * .2f, Vector3.forward);
                yield return Wait(.4f);
                for (int i = 0; i < turns[m.name]; i++) { m.Interact(P); yield return Wait(.85f); }
            }
            var receiver = Find<BeamReceiver>();
            yield return WaitUntil(() => GameProgress.HasFlag("LostTemple/sun-disc"), 6, "the sunbeam reaches the sun-disc through three mirrors");
            Place(new Vector3(-10, .3f, -50), new Vector3(1, 0, 1));
            yield return Wait(7.5f);
            var door = Find<MechanismDoor>();
            Check(door.transform.position.y < -2, "the inner gate sinks");
            yield return Shot("31_temple_beam");
            // Fire vents.
            Place(new Vector3(0, .3f, -10), Vector3.forward);
            yield return Wait(1f);
            yield return Shot("32_temple_vents");
            Place(new Vector3(3, .3f, -30), new Vector3(-.3f, 0, 1));
            yield return Wait(1f);
            yield return Shot("32a_temple_court_steps");
            Place(new Vector3(-3, .3f, 38), new Vector3(.35f, 0, 1));
            yield return Wait(1.2f);
            yield return Shot("32b_temple_logs");
            // Murals.
            foreach (var clue in FindObjectsByType<ClueStone>(FindObjectsSortMode.None))
            {
                Vector3 front = clue.transform.position + clue.transform.rotation * Vector3.back * 1.8f; front.y = .3f;
                Place(front, clue.transform.position - front);
                yield return Wait(.5f);
                clue.Interact(P); yield return Wait(.8f);
                Check(clue.Read, "mural '" + clue.clueId + "' can be read");
            }
            yield return Shot("33_temple_mural");
            Check(Game.Objective.StartsWith("Step on the seals"), "temple objective advances after the murals: " + Game.Objective);
            // Seals: one wrong step burns, then the right order.
            var puzzle = Find<SequencePuzzle>();
            SequenceNode Seal(Glyph g) { foreach (var n in FindObjectsByType<SequenceNode>(FindObjectsSortMode.None)) if (n.glyph == g) return n; return null; }
            Vector3 safe = new Vector3(0, .3f, 70);
            Place(safe, Vector3.forward); yield return Wait(.6f);
            int hp = P.Health;
            Place(Seal(Glyph.Moon).transform.position + Vector3.up * .3f, Vector3.forward); yield return Wait(1f);
            Check(P.Health == hp - 1, "a wrong seal burns the adventurer");
            Place(safe, Vector3.forward); yield return Wait(1.3f);
            foreach (var g in new[] { Glyph.Star, Glyph.Eye, Glyph.Flame, Glyph.Sun })
            {
                Place(Seal(g).transform.position + Vector3.up * .3f, Vector3.forward); yield return Wait(1f);
                Place(safe, Vector3.forward); yield return Wait(.5f);
            }
            yield return WaitUntil(() => puzzle.Solved, 5, "the kings' seals accept Star, Eye, Flame, Sun");
            var shrine = Find<CrystalShrine>();
            Place(shrine.transform.position + Vector3.back * 3f, Vector3.forward);
            yield return Wait(4f);
            yield return FightGuardians(shrine, "temple");
            yield return Shot("34_temple_crystal");
            shrine.Interact(P);
            yield return WaitUntil(() => GameProgress.HasCrystal(2), 15, "crystal 3 is saved");
        }

        IEnumerator Ending()
        {
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu" && !SceneFlow.Busy, 60, "the ending plays on the title scene");
            yield return Wait(10f);
            yield return Shot("40_ending_restored");
            yield return Wait(12f);
            yield return Shot("41_ending_late");
            sim.skip = true;
            yield return Wait(8f);
            sim.skip = false;
            yield return Shot("42_victory");
            Check(GameProgress.Data.completed, "the journey is marked complete");
            Check(GameProgress.IsUnlocked(1) && GameProgress.IsUnlocked(2), "Levels menu: all three levels are open after the journey");
            var menu = Find<MainMenuController>();
            menu.OpenLevels(); yield return Wait(.8f);
            yield return Shot("43_levels_unlocked");
            menu.PlayLevel(1);
            yield return Ready("AncientCave");
            Check(Game.Level != null && Game.Level.Index == 1, "Levels menu starts Level 2 directly");
        }
    }
}
#endif
