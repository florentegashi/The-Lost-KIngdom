# Mystic Forest asset and lighting setup

## Folder layout

```text
Assets/
  ExternalAssets/
    Trees/                     FBX tree meshes and their textures
    Rocks/                     FBX rocks, ruins, and boulders
    Textures/                  Poly Haven PBR texture sets
    TerrainLayers/             Generated Unity TerrainLayer assets
    Character/
      Animations/              Mixamo FBX animation files
      Materials/               Character materials and texture maps
      MysticForestPlayer.controller
  Settings/                    URP assets and generated volume/particle materials
  Runtime/                     ForestAtmosphereManager and MixamoPlayerController
  Editor/                      Setup, import, terrain, and animator tools
```

Download free assets from Poly Haven (CC0), Unity Asset Store (check each package licence), or Fab (check the asset's current licence). Import the files into the matching folder above. The project includes a tree import postprocessor for both `Assets/Art/Trees` and `Assets/ExternalAssets/Trees`; it offsets roots down 0.2 m, makes a narrow trunk capsule, and builds LOD groups when meshes use `_LOD0`, `_LOD1`, and `_LOD2` suffixes. Check the capsule radius and height against the actual trunk after import.

Useful starting points: [Poly Haven Fir Tree 01](https://polyhaven.com/a/fir_tree_01), [Poly Haven Forest Ground 01 PBR set](https://polyhaven.com/a/forrest_ground_01), [Poly Haven Rock 01 PBR set](https://polyhaven.com/a/rock_01), and the [Unity Asset Store vegetation catalogue](https://assetstore.unity.com/listing?f-ec_category=3d+%3E+vegetation). Poly Haven asset pages provide CC0 downloads; Asset Store packages use their displayed licence and may have render-pipeline limits. For Mixamo, download the character and animations at [mixamo.com](https://www.mixamo.com/) as FBX for Unity.

## Environment setup

1. Confirm the active Quality and Graphics settings use a URP asset and an active Universal Renderer.
2. Run **LostKingdom > Setup Realistic Atmosphere**. This creates a global volume with ACES, Bloom (threshold 0.9, intensity 1.2), and Vignette (0.28); Exponential Squared teal fog at density 0.025; soft shadow directional key and rim lights; drifting spore and mist systems; and an inactive restored-wisp system.
3. The tool adds URP's Screen Space Ambient Occlusion renderer feature to each renderer asset under `Assets/Settings` when found, with increased intensity and radius for visible contact shadows. Review its quality and performance in those renderer assets. SSAO is a URP renderer feature, not a Volume override in this project configuration.
4. To run the curse-lift, put `ForestAtmosphereManager` on a scene object and call `RestoreForest()` when Crystal 1 is collected. For the existing `CrystalCollectible`, add this call next to `GameManager.Instance.CollectCrystal()` or wire an equivalent UnityEvent. Assign foliage renderers to `bioluminescentFoliage` for emission and confirm the foliage shader supports `_EmissionColor`.
5. Fog in URP is distance fog, not physically volumetric scattering. The low mist and particle motes supply local depth cues; use a compatible volumetric fog renderer feature/package if true volumetrics are required.

## Terrain and external nature assets

1. Copy each PBR set into `Assets/ExternalAssets/Textures`, keeping material terms in filenames, for example `moss_albedo`, `moss_normal`, `moss_roughness`; repeat for `dirt` and `wet_rock`.
2. In Unity, albedo is set to sRGB and normal maps are set to **Texture Type: Normal map** by the helper. Roughness maps are linear data; Unity Terrain's `maskMapTexture` expects packed metallic, ambient occlusion, height, and smoothness channels, so pack/invert roughness into smoothness before saving a file with `mask` in its name. The helper only assigns a matching packed mask map and leaves it empty otherwise.
3. Run **LostKingdom > Create Mystic Forest Terrain Layers**. It creates Forest Moss Grass, Dirt Trail, and Wet Rock layers and assigns matching albedo/normal maps by filename. Adjust the tiling on the Terrain component, then paint moss/grass across the forest floor, dirt along the trail, and wet rock on ravines and ruin bases.
4. Drag tree and rock prefabs onto uneven terrain and inspect roots, pivots, and trunk-only collision. The import offset is a starting point; asset scale and mesh-origin differences may need per-prefab adjustment.

## Mixamo character quick start

1. In Mixamo, download the character and each animation as **FBX for Unity**. Download the character mesh once; animation FBXs can omit the mesh and use the same character/skin setting.
2. Select the character FBX in Unity. In **Rig**, choose **Humanoid**, **Create From This Model**, then **Apply**. Open **Configure** and resolve any red/misaligned bone mappings. Set animation FBXs to Humanoid with the same avatar or use **Copy From Other Avatar** and select the character avatar.
3. On animation clips, enable **Loop Time** for Idle, Walk, Run, and Falling Idle. Leave Jump Start, Landing, and Pick Up/Interact non-looping. Apply root motion only if the movement controller is changed to use it; `MixamoPlayerController` currently moves the CharacterController directly.
4. Put the Mixamo animation FBXs in `Assets/ExternalAssets/Character/Animations`. Use recognizable clip names containing `idle`, `walk`, `run`, `jump_start`, `falling_idle`, `landing`, and `pickup` or `interact`. Run **LostKingdom > Build Mixamo Animator** to build `MysticForestPlayer.controller` and populate matching states.
5. Add a CharacterController, `PlayerInteraction`, and `MixamoPlayerController` to the player root, assign the Animator and camera, and assign footstep clips and dust. Remove the old `RealisticPlayerController` and `PlayerMovement` components so only one script drives the CharacterController. Set the Animator's Controller to the generated controller. Add the player model as a child with its feet at the root origin, then tune CharacterController height/radius/center to the imported avatar. Crystal interaction, fragments, hazards, checkpoints, portal completion, and minimap targeting recognize `MixamoPlayerController`.
6. The controller reads WASD/arrow keys, Left Shift, and Space through the project's Input System helper. Ground layers must be included in `groundMask`; surface tags/layers/material names containing Grass, Wood, or Stone/Rock select the matching footstep.
7. Optionally add Animation Events named `FootstepEvent` to the walk/run foot contacts. If you use those events, set `footstepInterval` high enough to avoid duplicate timed footsteps.

The generated controller uses `Speed` (0–1), `IsGrounded`, `Jump`, and `Collect`. Assign the matching Mixamo clips before play. The player model is not bundled in the repository, so import a licensed/free character FBX and follow these scene hookup steps.
