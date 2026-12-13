# Aseprite: Architecture

How the Aseprite package is built, for anyone changing its code. For what
each layer, field and member does and how to use it, read
[index.md](index.md); this document doesn't repeat it.

Aseprite hooks Unity's Aseprite Importer (`com.unity.2d.aseprite`). When a
`.aseprite` file imports as an animated sprite, an `AssetPostprocessor` reads
the file's layers a second time, turns layers named *collision*, *trigger*,
*point* and *root* into colliders, point objects and root motion, keys them
into the clips Unity generated, and adds an `AsepriteAnimationBridge` that
plays those clips and raises their events at run time. It's about 4,500
lines, much of it doc comments: 2,700 in the Editor assembly, 1,700 in the
runtime, 150 in the sample. What matters most when changing it: Unity's importer has already
multiplied every cel's alpha by its opacity before this package sees it
([Detecting art](#detecting-art)); every position is converted from
Aseprite's top-left pixel space by one formula repeated in five places
([Coordinates](#coordinates)); and the imported clips call three bridge
methods by name, so renaming one breaks every imported asset until it's
reimported.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.aseprite`; declares `com.yontalane.core` 1.0.41, `com.unity.2d.aseprite` 1.1.9 and `com.unity.inputsystem` 1.14.1 |
| Runtime assembly | `Yontalane.Aseprite.Runtime` (`Runtime/`), namespace `Yontalane.Aseprite`, no references, all platforms |
| Editor assembly | `Yontalane.Aseprite.Editor` (`Editor/`), namespace `YontalaneEditor.Aseprite`, references the runtime assembly, Core's runtime, and Unity's `Unity.2D.Aseprite.Editor` and `Unity.2D.Aseprite.Common`; Editor only |
| Sample | `Samples~/AsepriteImportDemo`: a scene, `Fencer.aseprite` (all four functional layer types, four tags, frame durations from 30 to 120 ms) and `Hat.aseprite`, an Input Actions asset, and `Player.cs`, which plays clips from input, moves on `OnMotion` (x only) and logs each trigger's `framesOn` |
| Unity | 6000.0 or later. This repo resolves `com.unity.2d.aseprite` 3.0.2; the line numbers below are from that version |

**Dependencies that don't match the code.** Nothing in the package uses
Core: the Editor assembly references it, the runtime doesn't, and no Core
type appears in either. The Input System is used only by the sample's
`Player.cs`, which has no asmdef, so it compiles into the importing
project's `Assembly-CSharp`. The declared `com.unity.2d.aseprite` floor is
1.1.9; the code has only been run against 3.x here.

**No package depends on this one**, so its public types are API only to game
code and to the assets it generates. Those assets hold two contracts:

- **Animation events by method name.** Every imported clip calls
  `OnAsepriteRootMotion(string)`, `OnAsepriteAnimationStart(AnimationEvent)`
  and `OnAsepriteAnimationComplete(AnimationEvent)` on the bridge
  (`AsepriteAnimationUtility.AddOnStartEvent`, `AddOnCompleteEvent`;
  `FrameProcessor.TryGenerateRootMotion`). The names are written with
  `nameof`, so a rename compiles, but clips imported before it keep the old
  name until reimported.
- **The bridge's serialized fields.** The importer writes `m_spriteObjectInfo`,
  `m_animationLengths`, `m_frameBounds`, `m_colliders`, `m_triggers` and
  `m_points` into the imported prefab. Renaming one loses its data in every
  scene that overrides the prefab, until reimport.

**Conventions:** most Editor types are `internal`, and the pipeline's steps
are extension methods on `ImportFileData`, `ImportEventArgs` or
`AnimationClip`, so it reads as a chain of calls. `CustomAsepriteImporter`,
`AsepriteSettingsProvider` and `FileDataBuilder` are `public`, the last with
only internal members. Static fields are `s_`-prefixed scratch lists reused
between calls (and one piece of state that shouldn't be: see
[Root motion](#root-motion)). `AssetProcesser.cs` is spelled that way.

## How it fits together

All of the import runs inside Unity's import of the file, in one
`AsepriteImporter.OnPostAsepriteImport` callback.

1. `CustomAsepriteImporter.OnPreprocessAsset` subscribes to the importer's
   `OnPostAsepriteImport`. Unity raises it after it has built the texture,
   sprites, prefab, clips and controller, but before they're saved.
2. `FileDataBuilder.PrepareFileData` builds an `ImportFileData` from the event
   args, in this order, each step needing the ones before it:
   1. `GetMainObject`: wraps Unity's prefab root in a new root
      ([The imported object](#the-imported-object)).
   2. `GetAnimations`: one `AnimationData` per Aseprite tag, and each tag's
      length in milliseconds.
   3. `GetLayerData`: one `LayerData` per layer, classified by name.
   4. `GetFrameRects`: the bounds of each frame's ordinary art.
   5. `GetAssetObjects`: every object added to the import so far (the clips
      are found here by name).
   6. `FixAnimations`: moves Unity's sprite curves to the new child and
      stretches each clip to its tag's full length.
   7. `MakeColliders`, `MakePoints`: one child object per functional layer.
   8. `AddAnimationBridge`: adds the bridge, fills its object lists and
      `FrameBounds`.
3. `AssetProcesser.ProcessAsepriteAsset` keys the clips: a backward pass over
   the frames for colliders, triggers and points, a forward pass for root
   motion, then start and complete events on every clip.
4. `FileDataBuilder.AddSpriteObjectInfo` and `AddAnimationLengthInfo` copy the
   metadata gathered in step 3 and step 2.2 onto the bridge.

At run time the bridge is an ordinary component: game code calls `Play`, the
Animator plays the generated clips, and the clips' events call back into the
bridge, which raises `OnMotion`, `OnStart` and `OnComplete`
([The bridge](#the-bridge)).

## The imported object

`GetMainObject` runs only when the main object is a `GameObject` with a
`SpriteRenderer`, which is what Unity's importer builds in **Animated Sprite**
mode with **Merge Frame** layer import. It then:

- creates a new root, adds it to the import and makes it the main object,
  under the original root's name;
- reparents Unity's root under it and renames that `Sprite`;
- moves the controller from the `Sprite` object's Animator to a new Animator
  on the root, and disables the old one (it stays, empty).

The result, for a file with a collision layer and a point layer:

```
<file name>         Animator, AsepriteAnimationBridge
  Sprite            SpriteRenderer, Animator (disabled)
    <collision>     BoxCollider2D (disabled)
    <point>         (inactive)
```

Every curve the package writes is bound relative to the root: the sprite at
`Sprite` (`AsepriteAnimationUtility.SpriteBinding`), each functional object
at `Sprite/<layer name>` (`GetBindingPath`). Root motion animates the
`Sprite` transform's position, so the colliders and points move with the
art, and their offsets, `FrameBounds` and `firstFrame` are all in the
`Sprite` object's local space.

In any other import mode the package does nothing useful. Sprite Sheet and
Tile Set imports have no `GameObject` main object and no clips, so nothing
is built. Individual Layers mode fails the import (Known issues).

## Reading the file

The package reads the parsed file, `args.importer.asepriteFile`, not Unity's
`Layer` and `Cell` structures, so it sees every layer and every cel in the
file, whatever Unity's import settings filter out.

**Layers.** `GetLayerData` adds one `LayerData` per `LayerChunk`, in file
order, so a list index equals a `CellChunk.layerIndex`. Group layers are
included. The name decides the type: lowercased, it's tested for
`trigger`, then `collision`, then `point`, then `root`, as substrings, and
the first match wins. So `HitboxCollisionTrigger` is a trigger, and
`Rooftop` and `Disappointed` are functional layers. A group whose name
matches gets an object too, which never turns on, since groups have no cels.

- **Guides:** a functional layer is a guide if its lowercased name contains
  `guide` or it starts with `-` (`LayerData.isGuide`). Guides get no object
  and no keys; collision, trigger and point guides still get a
  `SpriteObjectInfo` entry ([Colliders, triggers and points](#colliders-triggers-and-points)).
- **The opacity warning** is the only place visibility is read: a functional
  layer with the Visible flag and opacity above 5%
  (`FUNCTIONAL_LAYER_OPACITY_WARNING_THRESHOLD`) logs a warning, since its art
  shows in the merged sprite. Detection itself doesn't check visibility.

**Tags.** `GetAnimations` reads every `TagsChunk` into `AnimationData`
(`fromFrame`, `toFrame`, both inclusive; Unity's own `Tag` makes `toFrame`
exclusive). A tag's clip is found by name among the import's objects
(`TryGetAnimationClip`), which works because Unity names each clip after its
tag. A frame belongs to the first tag that contains it
(`TryGetAnimationForFrame`); frames outside every tag are skipped. Loop
direction is ignored, as Unity's importer ignores it.

**Time.** Every time the package keys comes from Aseprite's frame durations,
not from the clip: `GetFrameTime` sums `frameDuration` (milliseconds) from
the file's start to the frame, minus the same sum to the tag's first frame.
Before 1.0.51 times came from the clip's sprite keys, which Unity doesn't
write for frames with no visible art, so such frames lost their timing.

## Detecting art

`AsepriteFileUtility.TryGetRect` scans a cel's pixels for the bounding box
of everything above `PIXEL_COLOR_MIN` (0.05), in Aseprite's pixel space
(origin top-left, Y down; `max` exclusive). It's called two ways:

- **Functional layers, by color** (`useAlpha: false`): a pixel counts if its
  brightest RGB channel reaches the threshold. Black art is invisible to it.
- **Ordinary layers, by alpha** (`useAlpha: true`), for `GetFrameRects` only.

**Why functional layers can't use alpha.** Unity's importer bakes opacity
into the pixels before this package sees them. In `AsepriteImporter.cs`
(around lines 552–559), `cell.image = cellChunk.image` shares one
`NativeArray`, and `TextureTasks.AddOpacity` then writes
`color.a *= cell.opacity * layer.opacity` through it. So `CellChunk.image`,
read in `OnPostAsepriteImport`, has opacity-scaled alpha, and a functional
layer at the recommended 0% opacity has alpha 0 everywhere. RGB is
untouched, which is why detection uses it (since 1.0.50; before that, only
the red channel). Two consequences for anyone changing detection:

- **Test against Unity's pipeline, not the raw file.** The `.aseprite` file
  on disk has no opacity applied, so a check against its bytes passes where
  the import fails. A switch to alpha detection once broke every functional
  layer this way.
- **For alpha that ignores opacity**, read the file again with the public
  `AsepriteReader.ReadFile(assetPath)`.

**Linked cels have no pixels.** A `CellChunk` of type `LinkedCell` carries
only `linkedToFrame`; its `image` is an empty array, so `TryGetRect` finds
nothing and the frame is treated as empty. Unity's importer resolves linked
cels itself (`CellTasks`), so they look right in the sprite (Known issues).

## Coordinates

Every position the package writes is converted from a pixel rect in
Aseprite's space to the `Sprite` object's local space by the same steps:
take the rect's center, subtract `canvas size × pivot`, flip Y against the
canvas height, divide by the importer's pixels per unit. The code is
repeated, not shared, in `FrameProcessor.TryGenerateCollisionBoxes` (offset),
`TryGeneratePoint`, `TryGenerateRootMotion`,
`FileDataBuilder.ToLocalRect` (`FrameBounds`) and
`AsepriteFileUtility.SetFirstFrame` (which works from the bottom-left
corner, not the center). A change to one belongs in all five.

- **The pivot** is the importer's file-level pivot
  (`AsepriteFileUtility.GetPivot`: the nine alignments, else
  `customPivotPosition`), as a fraction of the canvas. That assumes the
  importer's pivot space is Canvas; nothing checks it.
- **Sizes** are the rect's pixel size over pixels per unit.

## Colliders, triggers and points

`MakeColliders` and `MakePoints` create one child of `Sprite` per non-guide
functional layer, named after the layer, starting disabled (a collider) or
inactive (a point), and remember them for the bridge's lists.

`AssetProcesser.ProcessAsepriteAsset` then walks the frames **backward**
(`IterateThroughChunks` with `rootMotion: false`). For each functional cel
with art in a tagged frame, `ProcessChunkForFrame` finds its rect, tag and
clip, and `FrameProcessor` keys:

- **On at this frame:** `m_Enabled = 1` on the collider, or `m_IsActive = 1`
  on the point.
- **Off at the next frame,** unless the next frame already has a key. That
  check is why the pass runs backward: frame *n+1*'s on key is written
  before frame *n* looks for it. The last frame of a tag gets no off key.
- **Position:** a collider's `m_Offset` and `m_Size`, or a point's
  `m_LocalPosition`, with constant tangents.

After both passes, `EnsureBoolPropertiesBeginOff` adds an off key at time 0
to every `enabled` or `isActive` curve that has no key there, so an object
whose layer is empty on a tag's first frame starts off.

**Metadata.** Each keyed cel, guide or not, also calls `AddInfo` and
`SetFirstFrame`, building the `SpriteObjectInfo` list the bridge gets:

- Entries are keyed by **layer name only**, so two layers with one name share
  an entry (and a binding path).
- `framesOn` holds **1-based** frame numbers within the tag, `timesOn` the
  matching seconds from the tag's start. Both are inserted at the front, so
  the backward pass leaves them ascending.
- `length` is the tag's frame count; `duration` is the clip's length, which
  after `FixAnimations` equals the tag's duration.
- `firstFrame` is overwritten on every keyed cel, so the backward pass leaves
  the earliest tagged frame with art, across all tags.

`SpriteObjectAnimationInfo.GetKeyframePeriods` merges consecutive
`framesOn` into `ActivationPeriod`s, each frame adding `FrameDuration`
(`duration / length`), the tag's average frame length.

## Root motion

The second, **forward** pass (`rootMotion: true`) calls
`FrameProcessor.TryGenerateRootMotion` for each non-guide root cel. It
converts the cel's center to local space and then:

- keys the `Sprite` transform's position to minus that point, so the root
  stays at the GameObject's origin while the art moves around it;
- adds an `OnAsepriteRootMotion` event at the frame's time, with the string
  `"<frame in tag, 0-based>,<dx>,<dy>"`, the change since the previous root
  frame. The bridge parses it back and raises `OnMotion`.

The previous root is kept in a static, `s_previousRoot`, and reset whenever
the clip name changes, so **the first root frame of each tag is measured
from the pivot**: if the root isn't drawn at the pivot on that frame, every
start of the clip (and every loop) moves the character by that offset. In
the sample, Fencer's root sits 1 px above the pivot, so each clip's first
event carries a y motion of 1/48 unit, which `Player` ignores.

Frames with no root cel (or a linked one) get no key and no event; the
position holds from the last key.

## Fixing up the clips

`FileDataBuilder.FixAnimations`, before any keys are written:

- **Moves the sprite curves.** Unity bound `m_Sprite` and `m_Enabled` to the
  root (path `""`); they move to `Sprite`, which is where the renderer now is.
- **Stretches each clip to its tag** (`ExtendSpriteFramesToEnd`): adds a
  final sprite key at the tag's end minus one clip frame, repeating the last
  sprite, unless one is already there. Unity's clips run at 100 fps, and its
  own `DuplicateLastFrame` subtracts one frame for the same reason: the
  animation system adds one. A clip whose frames have no visible art gets a
  single `null` key first, so it still has a length.

After keying, every clip gets two events (`AddOnStartEvent`,
`AddOnCompleteEvent`): at 0 and at `clip.length`, each with the clip's name,
length and looping flag. Unity skips a time-0 event when a clip is played
from a later time, which is why `TryPlay` sets `CurrentAnimation` itself
(1.0.53).

**Animation lengths** come from `GetAnimations`: the sum of the tag's frame
durations, stored as milliseconds and converted to seconds when copied to
the bridge.

## The bridge

`AsepriteAnimationBridge` (`Runtime/AsepriteAnimationBridge.cs`) requires an
Animator and is added by the importer, though it can be added by hand.
`Animator` and `SpriteRenderer` are looked up on first use; the renderer is
the first `SpriteRenderer` in the object or its children.

**Playing a clip** (`TryPlay`):

1. If motion trees are included and a tree has that id, it only sets the
   tree as current and returns; the tree takes effect at the next
   `LateUpdate` or `Step`.
2. Otherwise it finds the clip by name in the controller's
   `animationClips` (`TryGetAnimationClip`, which also accepts a tree id and
   returns the tree's first clip).
3. A looping clip whose name equals `CurrentAnimation` is left alone unless
   `restartLoop` is set; `TryPlay` returns `false` without changing
   anything, including a motion tree that's playing.
4. It calls `Animator.Play(clip.name, -1, startTime)` on its own Animator and
   on each of `SynchronizedAnimators`, and sets `CurrentAnimation`.

Two assumptions there: **the state name equals the clip name**, which holds
for the controller Unity generates, not necessarily for one made by hand;
and **`startTime` is normalized time** (0 to 1), as `Animator.Play` takes it,
not seconds.

**Motion trees** (`ApplyMotionTree`) run every `LateUpdate`, or in `Step`
under manual update. They ask `OnRequestMotionTreeValue` for a value (the
`KeyFloatPair` is a class, so listeners write into it), clamp it to 0–1,
split the range evenly between the tree's clips, and call `Animator.Play`
on the chosen clip at the value's position within its slice. So a tree
scrubs its clips rather than playing them: playback time comes only from
the value. A `MotionTreeEntry` resolves to its `clip`, or else to a clip in
the controller with its `name`.

**Manual update** (`ManualUpdate`, `Step`) isn't serialized. Turning it on
disables the Animators with `keepAnimatorStateOnDisable` set; `Step` applies
the tree, then updates the synchronized Animators, then the bridge's own,
so a clip change made from the main Animator's events reaches all of them
in the same step. `Step`'s warning when manual update is off goes through
`DebugUtility`, so it shows only with debug logging on.

**The events** come from the clips: `OnAsepriteRootMotion` splits its string
on commas and parses each part with the current culture;
`OnAsepriteAnimationStart` sets `CurrentAnimation` and raises `OnStart`;
`OnAsepriteAnimationComplete` raises `OnComplete`. The three `UnityEvent`s
are serialized fields, so a bridge added with `AddComponent` outside
deserialization has them `null`.

**Gizmos** (`OnDrawGizmos`, Editor only) draw the enabled colliders and
triggers and the active points in the colors from the settings.

## Settings and logging

`AsepriteSettings` is a `ScriptableSingleton` saved to
`ProjectSettings/YontalaneAsepriteSettings.asset`, compiled only in the
Editor (`#if UNITY_EDITOR`), so the runtime code that reads it (`DebugUtility`,
the gizmos) is Editor-only too. `AsepriteSettingsProvider` shows it under
Project Settings > Yontalane > Aseprite with its default inspector and saves
on change. `DebugUtility.Log`, `LogWarning` and `LogError` print only in the
Editor, only with `debugSettings.log` on, and only messages containing
`debugSettings.filter` when it's set. Import-time messages don't use it:
the opacity warning and `PrepareFileData`'s null-file error go straight to
`Debug`.

## Unused code

Left from earlier versions; nothing calls them. Delete rather than fix:

- `AssetProcesser.HideEmptyLayerObjects` (its call is commented out) and the
  `s_remainingLayers` list it would read, which the passes still fill.
- In `AsepriteAnimationUtility`: `GetDurationOfSingleFrame` (which divides
  length by frame rate, not a frame duration), `TryGetSprite`, the
  `ObjectReferenceKeyframe` helpers (`TryGetFrameTime`, `GetFrameTime`,
  the nearest, next-nearest and previous-nearest finders, `SetSpriteFrame`),
  `IndexOfKey(AnimationClip, …)`, `TryGetActiveKey` and `TryGetEnabledKey`.
- `ImportFileData.rootObject`, `animator` and the parameterless constructor;
  `ImportFrameData.previousTime`, `previousFrameIndex` and `frameRect`.

## Known issues

Found while writing this document and not yet fixed. *Probed* ones were
reproduced in a batch-mode import of the sample's `Fencer.aseprite`; the
rest are from reading the code. Remove an entry in the release that fixes
it.

- **Linked cels on functional layers count as empty** (*probed*: Fencer's
  `RootMotion` frames 1–3 are linked to frame 0, and its Idle clip gets a
  root event only on frame 0). For a root layer that's harmless, since a
  linked cel doesn't move. For a collision, trigger or point layer, the
  frame before a linked cel keys the object off, so it's off for every
  linked frame. `TryGetRect` reads `CellChunk.image`, which a linked cel
  doesn't have; resolving it means reading the cel at `linkedToFrame`.
- **Individual Layers import fails** (*probed*: "Failed to import file …
  Object reference not set to an instance of an object"). The root has no
  `SpriteRenderer` when there's more than one layer, so `GetMainObject`
  returns without setting `spriteObject`, and `MakeColliders` dereferences
  it. The collider created first is left in the asset, unparented.
- **Root motion depends on the locale** (*probed*: with the culture set to
  de-DE, a motion of (0.5, −0.25) is written as `3,0,5,-0,25` and arrives as
  (0, 5)). `TryGenerateRootMotion` formats the floats with the current
  culture and `OnAsepriteRootMotion` parses them with it; a decimal comma
  splits the string wrongly, at import on a machine using one and at run
  time on a device using one.
- **`HasAnimation(name, includeMotionTrees: false)` still finds motion
  trees** (*probed*). Its last line calls the `TryGetAnimationClip` overload
  that includes them.
- **`GetKeyframePeriods` uses the average frame length** (*probed*: in
  Fencer's Lunge, `AttackTrigger` is on for one 50 ms frame, and its period's
  `length` is 0.044 s). Where frame durations vary, `length` and `EndTime`
  are wrong; `startTime` is right, since it comes from `timesOn`.
- **`AddOrReplaceKey` never replaces** (*probed*). `curve.keys[i].value = …`
  changes a copy of the key array. Nothing hits it today, since no key is
  written twice at one time, except with two functional layers of one name.
- *(read)* **`Stop` doesn't stop the animation.** It calls
  `Animator.StopPlayback`, which ends the Animator's recorder playback mode,
  not the current state. It does stop a motion tree.
- *(read)* **`TryPlay` can't end a motion tree with one of its own clips.**
  While a tree plays, its clips' start events set `CurrentAnimation`, so
  `TryPlay` of a looping clip by that name returns `false` (step 3 above)
  and the tree keeps playing.
- *(read)* **`s_previousRoot` survives between imports.** It's reset only
  when the clip name changes, so if the first tag with root art in one
  import has the same name as the last in the previous import (reimporting a
  one-tag file, say), its first event is measured from the previous import's
  last root instead of the pivot.
- *(read)* **Overlapping tags:** a frame in more than one tag is keyed only
  in the first tag's clip; the others get no colliders, points or root
  motion for it.
- *(read)* **Duplicate tag names fail the import**: `GetAnimations` adds each
  name to a `Dictionary` with `Add`, which throws on the second.
- *(read)* **A tag longer than 65.535 s gets a wrong length**: `GetAnimations`
  sums the durations in a `ushort`.
- *(read)* **`FrameBounds` counts hidden layers**: `GetFrameRects` takes every
  ordinary layer's art, visible or not, while Unity leaves hidden layers out
  of the sprite unless Import Hidden Layers is on.
- *(read)* **Two functional layers with one name** share a `SpriteObjectInfo`
  entry and a binding path: both objects are created, but only one is
  animated, with both layers' keys.

## Verifying a change

Aseprite has no automated tests, and the repo's test scenes don't use it.
Its test case is the sample (`Samples~/AsepriteImportDemo`), which isn't
imported into this project.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`.
2. **Before reading Unity's importer**, open the version this project
   resolved (`Library/PackageCache/com.unity.2d.aseprite@*`), not one
   remembered: the opacity and linked-cel behavior above live there.
3. **The import can be checked headless.** Copy `Fencer.aseprite` and its
   `.meta` into a temporary folder under `Assets/`, giving the `.meta` a new
   `guid`, and add an editor script that calls
   `AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate)`, loads the
   main `GameObject`, and logs its hierarchy, the bridge's lists, and each
   clip's curves (`AnimationUtility.GetCurveBindings`) and events. Run it
   with `-executeMethod`. Force the import: a change to the Editor scripts
   doesn't invalidate the cached import, so without it a before-and-after
   comparison shows the same output. To try another importer setting, edit
   it in the copied `.meta`. Delete the folder afterward.
4. **Runtime logic** (`OnAsepriteRootMotion`, `HasAnimation`,
   `TryGetAnimationClip`, `GetKeyframePeriods`) can be called from the same
   script on an instance of the imported prefab. Playback, motion trees,
   manual update, events firing and gizmos need Play mode: open the sample
   scene and play it.
