# Mystic Forest production setup

This guide targets the existing Unity 6 URP project and `Assets/Scenes/MysticForest.unity`. It retains the current fragment gate, `GameManager`, `UIManager`, `PlayerInteraction`, and `ForestRestoration`; the scripts in this upgrade extend that scene instead of asking you to rebuild its level logic.

## 1. Project folders and hierarchy

Recommended content layout:

```text
Assets/
  Art/Characters/{Models,Materials,Animations}
  Art/Environment/MysticForest/{Trees,Rocks,Ruins,Bridges,Crystals}
  Audio/{Music,Ambience,UI,Gameplay}
  Materials/{Environment,VFX}
  Prefabs/{Player,Environment,Gameplay,VFX,UI}
  Scenes/{Menus,MysticForest,AncientCave,LostTemple}
  Scripts/{Camera,Collectibles,Interactions,Managers,Player,UI,World}
  Settings/Rendering
  UI/{Fonts,Icons,Thumbnails}
```

Keep the existing level hierarchy and organize added objects under roots like these:

```text
MysticForest
  Environment (modular trees, rocks, ruins, fallen trunk, bridges)
  Gameplay (crumbling platforms, swinging traps, swamp triggers, checkpoints)
  Objectives (fragments, First Magic Crystal, Level 2 Portal)
  Lighting (Directional Light, reflection probes, dust/spores)
  Player (CharacterController, PlayerMovement, PlayerInteraction, Animator)
  Main Camera
  Minimap Camera
  Canvas (existing menu/HUD + minimap + feedback overlay)
  GameManager
```

The current `MysticForest` is built/upgraded at runtime by `ForestLevelUpgrade` from `GameManager.Start`. Keep that component's existing environment and gate setup intact when replacing art. Place the new crumbling, swing, swamp and checkpoint prefabs along the existing ravine route; don't position them over the legacy route's spawn or current fragment positions without checking the scene.

## 2. Blender to Unity asset pipeline

1. Work in meters. Set Blender Units to Metric, Unit Scale 1. Apply rotation and scale (`Ctrl+A`) before export. Model modular pieces around a clear origin: tree trunks at base center, rocks at grounded center, bridge segments at one snap end, ruins at floor level. Use consistent snap increments (0.5 or 1 m).
2. Apply transforms to mesh objects. Name meshes and materials consistently (`MF_Tree_Dead_A`, `MF_Rock_Moss_A`, `MF_Ruin_Pillar_A`, `MF_Bridge_Wood_A`, `MF_Crystal_First`). Keep collision meshes separate and low polygon; prefix them `UCX_` only if exporting a matching FBX collision hull.
3. Export selected meshes as FBX, apply modifiers, disable leaf bones, use `-Z Forward / Y Up`, scale 1. For humanoids, export the armature and mesh together, use the Mixamo-compatible skeleton, bake animation only when exporting clips, and keep the same avatar hierarchy across clips.
4. In Unity FBX import settings use Scale Factor 1, Convert Units enabled, Blend Shapes as needed, Normals Import or Calculate (weighted normals for hard-surface ruins), and Generate Lightmap UVs for static environment meshes. Set the humanoid rig to Humanoid, Avatar Definition Create From This Model; set animation clips to their intended loop/root-motion settings.
5. Make Unity materials with URP/Lit. Author base color, normal, metallic, and roughness (invert Blender roughness convention only if your source map needs conversion). Keep material slots few and use trim sheets/atlases for modular kits. Enable emission on crystal materials and assign bloom through the URP Volume; emission alone does not create a visible glow halo.
6. Add simple colliders in Unity: MeshCollider (Convex off) only for static environment, Box/Capsule colliders for moving and interactive objects. Mark static environment as Static for light baking. Add reflection probes around the ruin/crystal vista.

Asset checklist: cursed/dead trees, mossy rocks, stone ruin steps/pillars, a narrow fallen trunk, modular wooden bridge, glowing mushrooms, crystal with cyan emission, stone checkpoint totems, and portal frame. Use LOD Groups for large foliage/ruins and occlusion culling for dense tree pockets.

## 3. Lighting, fog, post processing

The project uses URP (`com.unity.render-pipelines.universal`). In **Project Settings > Graphics**, keep the URP Pipeline Asset assigned. In the Universal Renderer asset enable post-processing and Depth Texture. Add a Global Volume with Tonemapping (ACES), Bloom (moderate threshold/intensity), Color Adjustments, and SSAO if the renderer supports the installed URP version. Enable Post Processing on the gameplay camera.

For broad distance haze use **Window > Rendering > Lighting > Environment > Fog** (Exponential or Exponential Squared), start with color `#1A2421` and density around `0.008` then tune against the actual camera and scale. URP does not provide built-in volumetric height fog in every renderer/version; use a compatible URP fog volume/shader asset if true height fog is required. Avoid relying on the built-in RenderSettings fog alone for volumetric beams. Fake god rays with a few angled spotlights, cone meshes and dust particles if no volumetric package is installed.

Set the key directional light to soft shadows, moderate intensity and a cool tint. Add low-rate world-space dust/spore particles with collision disabled and long lifetimes. `ForestRestoration` already handles a smooth ambient, fog, sun and material color transition when the existing crystal flow completes; set its restored target hues toward warm `#FFD27D` and enable nearby emissive tree/mushroom groups through its `restoredLights` reference. Confirm every shader used by the existing `ForestRestoration` color lerp exposes the expected color properties.

## 4. Player and animation setup

Use one locomotion controller at a time. For the existing MysticForest scene keep `PlayerMovement` active until the authored character has been verified. To use `RealisticPlayerController`, remove/disable `PlayerMovement`, add the new controller, and retain `PlayerInteraction` on the same root (the interaction script now triggers the `Interact` Animator trigger when present). Assign the camera Transform, Animator, ground mask, audio clips and dust system. Assign the Humanoid avatar on the Animator and use an idle/walk/run 1D blend tree driven by float `Speed` (0 idle, ~0.5 walk, 1 run); add bool `Grounded`, float `VerticalSpeed`, and triggers `Jump`, `Land`, `Interact`. Connect Jump to jump start, airborne state via Grounded/VerticalSpeed, and Land back to locomotion. Disable Apply Root Motion for this CharacterController setup.

`GameManager` now discovers either player type to establish the initial checkpoint. `PlayerInteraction` remains necessary because the current crystal and gate inherit `InteractionTarget`. `CursedSwamp` and `CheckpointSystem` support both player types. The old `ForestCheckpoint` remains usable with `PlayerMovement`; replace its trigger with `CheckpointSystem` for the new controller.

## 5. Prefab wiring and challenge setup

### Crumbling platforms

Create a stone mesh prefab with a non-trigger BoxCollider and `CrumblingPlatform`. Set warning to 1.5 s, respawn to 4 s. The script shakes, drops the platform (a Rigidbody is optional), disables collision during the fall, then restores its original pose. If using Rigidbody, make it kinematic initially and ensure the collider is not a trigger.

### Swinging log or vine

Put a pivot at the swing hinge, parent the log/vine under it, put a collider on the obstacle and add `SwingingObstacle` to the pivot or colliding body. Tune axis, amplitude, frequency, knockback and lift. The player needs no Rigidbody; knockback is applied to the controller. Avoid a trigger-only collider if physical contact is desired.

### Swamp and checkpoints

Make swamp water a trigger volume with `CursedSwamp`; it flashes the overlay and respawns at the current GameManager checkpoint. Place `CheckpointSystem` on a trigger volume around each totem, assign a separate respawn marker, emissive rune renderer and point light. Checkpoint state is session-local; the current manager stores the active position in memory.

Place the hidden crystal path beyond the normal trail: a narrow fallen trunk, stepped ruin blocks, then the existing `CrystalCollectible` at its end. The existing crystal is gated by the five light fragments and opens the existing magical gate, so preserve that prerequisite unless the design is deliberately changed.

## 6. Main menu and level selection

The current `UIManager` owns the in-level menu and `MainMenuManager` handles settings/quit. Add an intro panel and a level-select panel to the menu Canvas. Intro content: title, concise lore (“An ancient curse has stolen the kingdom's light. Cross the Mystic Forest, then recover three Magic Crystals to awaken the Lost Kingdom.”) and Continue/Play button. Level select has three cards with thumbnail, name, short description and lock icon.

Attach `MainMenuManager` to the existing menu object or a menu controller object. Assign `introPanel`, `levelSelectPanel`, card buttons and lock labels. Wire Continue to `ContinueToLevelSelect`; card buttons to `LoadLevel1`, `LoadLevel2`, `LoadLevel3`. Set scene names in the component to exact Build Settings names. Add all three scenes under **File > Build Profiles > Scene List**. Level 1 is always available. Level 2 checks `Level1Completed`, written after Mystic Forest restoration/portal completion; Level 3 checks `Level2Completed`, which the Ancient Cave completion flow must set. Add real thumbnail sprites and descriptions as UI children of each card.

For an intro camera, use a second camera or Timeline dolly path aimed at a forest vista. Disable gameplay input while menu panels are active. Wire the existing Play button to `GameManager.Play` when using the current in-scene menu; use level card methods when starting from a separate title scene.

## 7. Minimap and action feedback

Create a 512x512 RenderTexture (depth 16), a top-down Orthographic Camera with its own culling mask, and a dedicated `Minimap` layer for terrain/object icon proxies. Keep player/crystal/portal/checkpoint world meshes out of that camera if using UI-only icons. Set the camera Target Texture to the RenderTexture and use a RawImage in the HUD top-right. For a circular map, use a circular Image as a Mask parent and the RawImage as its child; for square, use a bordered RawImage. Attach `MinimapController` to a HUD object, assign player target, map camera and the arrow RectTransform. Set Orthographic Size to cover roughly 25–35 world meters. Add separate icon objects for the crystal, portal and checkpoints; pulse the crystal icon with a small UI animation and toggle portal icon when activated.

Put `FeedbackManager` on a persistent scene object. Assign the full-screen Image overlay (transparent, raycast target off), HUD toast TMP text, camera transform, audio source and optional particle/audio assets. Keep the overlay above world UI but below modal menu panels. The script provides landing dust/shake, checkpoint chime/toast, hazard red flash/shake, crystal hit-stop/toast, and portal white-out. `GameManager` calls crystal and portal feedback; `RealisticPlayerController` calls landing feedback; checkpoint and swamp scripts call their respective feedback methods. Add extra event hooks to `PlayerMovement` if continuing to use that legacy controller and you want landing dust/shake.

## 8. Inspector wiring checklist

- `GameManager`: existing UI, ForestRestoration, collection audio; player starts within walkable spawn; `maxPoison` matches legacy mushroom balance.
- `ForestRestoration`: sun, ground/leaves materials, restored light group. Confirm target materials use runtime-supported color properties.
- Player root: CharacterController dimensions match the model, `PlayerInteraction`, one movement controller, Animator/Avatar. Use an Ignore Raycast layer only if the existing camera collision mask is configured accordingly.
- `CrumblingPlatform`: collider plus kinematic Rigidbody, warning 1.5, respawn 4.
- `SwingingObstacle`: pivot rotation axis, angle, period, log collider.
- `CursedSwamp`: trigger volume spans the pit floor, not the normal walkway.
- `CheckpointSystem`: trigger, respawn marker clear of geometry, rune renderer/light.
- `CrystalCollectible`: preserve its existing `MagicalGate` reference and interaction trigger; emissive URP material and particle aura.
- `MinimapController`: player Transform, top-down camera, arrow; camera has RenderTexture and minimap layer mask.
- `FeedbackManager`: canvas overlay/toast, gameplay camera, audio and particles.
- `MainMenuManager`: panel/button references and exact scene names; all scenes included in Build Settings.

## Scripts added/updated

Added `RealisticPlayerController`, `CrumblingPlatform`, `SwingingObstacle`, `CursedSwamp`, `LevelExitPortal`, `CheckpointSystem`, `MinimapController`, and `FeedbackManager`. Updated `GameManager` to discover the humanoid controller and unlock Level 2 after the portal is entered, updated `PlayerInteraction` to trigger the interaction animation, and expanded `MainMenuManager` with intro/level-select and lock handling. Existing `CrystalCollectible`, `ForestRestoration`, `UIManager`, `PlayerMovement`, and gate logic remain the source of the currently playable fragment flow.

## Integrated Level 1 status and limits

`UIManager` creates the level card screen, top-right minimap RenderTexture/camera, live player/crystal/portal/checkpoint markers, pause control, feedback flash and toast during scene startup. The existing menu camera slowly pans while the game is in its menu state. Level 1's card starts the existing scene; levels 2 and 3 read saved completion keys and remain locked until their prerequisites are met.

The ravine gains an optional side branch with two crumbling stones and an oscillating log. These are runtime additions from `ForestLevelUpgrade`, so they appear in the existing MysticForest scene without replacing its baked forest geometry. The five light fragments still open the sanctuary gate. Collecting the First Crystal restores the forest and activates a separate Level 2 Portal beyond the dais; entering that portal writes `Level1Completed` and opens the completion panel. The legacy adventurer controller emits generated fallback footstep audio and dust puffs, with surface-specific pitch variation. Replace this fallback with recorded grass, wood and stone clips when those assets are available.

This checkout contains only `MysticForest` and `SampleScene`; it does not contain Ancient Cave or Lost Temple scenes. The level cards and unlock persistence work, and selecting an unlocked missing level shows a notice instead of throwing a scene-load error. Blender is not available on the development PATH, so no new FBX models were authored during this pass; the existing forest art remains intact, and the Blender export checklist above is ready for imported assets.

The C# project compiled with `dotnet build Assembly-CSharp.csproj --no-restore` (0 warnings, 0 errors after cleanup). Unity Play Mode and visual scene QA remain necessary to confirm the rendered layout and collisions in the Editor.
