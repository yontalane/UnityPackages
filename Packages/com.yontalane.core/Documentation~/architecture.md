# Core: Architecture

How the Core package is built, for anyone changing its code. For what each
type does and how to use it, read [index.md](index.md); this document
doesn't repeat it.

Core is a grab bag: small, mostly independent utilities that the other
`com.yontalane.*` packages and games build on. There is no central system or
shared flow. The parts that matter most when you change Core are the few
that other packages call (see [Who depends on what](#who-depends-on-what)),
the serialized field names that saved scenes and assets rely on, and the
known issues listed at the end.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.core` (`package.json` declares no dependencies) |
| Runtime assembly | `Yontalane.Core.Runtime` (`Runtime/`), namespace `Yontalane`, no asmdef references, all platforms |
| Editor assembly | `Yontalane.Core.Editor` (`Editor/`), namespace `YontalaneEditor`, references the runtime assembly, Editor only |
| Unity | 6000.0 or later |

**Implicit dependencies.** The runtime code uses uGUI (`UnityEngine.UI`,
`UnityEngine.EventSystems`), 3D and 2D physics, audio and
`UnityWebRequest` audio downloads. None of these is declared: the asmdef
lists no references and `package.json` no dependencies, yet Unity compiles
the runtime assembly against uGUI anyway. A project that removes
`com.unity.ugui` or one of those built-in modules will fail to compile Core.

**Conventions** shared by every file:

- Components carry `[AddComponentMenu("Yontalane/<Name>")]`, and most carry
  `[DisallowMultipleComponent]`.
- Serialized fields are private, `m_`-prefixed, `[SerializeField]`, with a
  `[Tooltip]`; static fields are `s_`-prefixed. Older types (`Ranges`,
  `LeashTransform.Config`, `CollisionListener`) use public fields instead.
- Several components play sounds at `Camera.main`'s position
  (`AudioPack`, `AnimationSoundPlayer`, `SelectableListener`), so they need
  a camera tagged MainCamera in the scene.

## Who depends on what

Most of Core is used only by games. A handful of types are used by other
packages in this repository, so a change to them must keep those packages
compiling and behaving:

| Core type | Used by |
|---|---|
| `Singleton<T>` | Dialog, Dialog UGUI, Dialog UI Toolkit, Query, Query UGUI (their `DialogUI`, `QueryUI` and `QueryProcessor` singletons) |
| `Utility.Highlight` | Dialog, Dialog UGUI, Query, Query UGUI, Menus. Query UGUI calls `Utility.Highlight(null)` to clear the selection |
| `Utility.RefreshLayoutGroupsImmediateAndRecursive` | Dialog, Dialog UGUI, Query, Query UGUI |
| `SelectableListener` (adds it at runtime, subscribes to `OnChangeSelection`) | Query, Query UGUI |
| `Logger` | UI Elements (`MenuManager`) |
| `SerializableDictionary<T, U>` (subclassed and serialized as `MapPropertyDictionary`) | Layout Tilemap |

Aseprite also declares a dependency on Core and references its runtime
assembly. Find current uses with a search across `Packages/` for the type
name before changing any public member.

Versions are all `1.0.x`, so there is no major version to signal a breaking
change: a dependent pins a minimum Core version and takes whatever is newer.
Treat every public member as API.

## Areas

Each area lists its files, then what isn't obvious from reading them.

### Foundations

`Singleton.cs`, `OptionalSingleton.cs`, `Logger.cs`, `Math.cs`,
`Utility.cs`, `ListExtensions.cs`

- **`Singleton<T>`** assigns `Instance = this` in `Awake`, unconditionally.
  It doesn't destroy duplicates, doesn't persist across scenes and doesn't
  clear `Instance` on destroy; a subclass that wants any of that does it
  itself (`MusicManager` does). The last instance to wake wins. Because
  `Instance` is a Unity object, a destroyed instance compares `== null`.
- **`OptionalSingleton<T>`** is the same, but only registers when the
  subclass's `IsSingleton` returns true, so a component can be either the
  global instance or an ordinary one.
- **`Logger`**: `Log`, `LogWarning` and `LogError` are
  `[Conditional("ENABLE_LOGS")]`, so calls to them (including their
  argument expressions) are compiled out of any assembly that doesn't
  define `ENABLE_LOGS`. The condition is evaluated in the *calling*
  assembly: defining it for Core alone does nothing for UI Elements'
  calls. The `EditorLog*` methods are `#if UNITY_EDITOR` instead.
- **`Utility.Highlight`** calls `Selectable.Select()` and `OnSelect`, then
  sets the `EventSystem`'s selected object. With a null argument it clears
  the selection (but see Known issues).
- **`RefreshLayoutGroupsImmediateAndRecursive`** force-rebuilds every
  `LayoutGroup` under the root, including inactive ones, then the root
  again. It exists for layout groups that don't resize to new content on
  their own; the Dialog and Query UIs call it after changing their text and
  responses.

### Serialization and inspector helpers

Runtime: `SerializableDictionary.cs`, `Ranges.cs`, `LayerAttribute.cs`,
`TagAttribute.cs`. Editor: `SerializableDictionaryDrawer.cs`,
`RangeDrawers.cs`, `LayerAttributeDrawer.cs`, `TagAttributeDrawer.cs`.

- **`SerializableDictionary<T, U>`** stores two parallel lists, `m_keys` and
  `m_values`. **These field names are a serialization contract**: renaming
  either loses the data in every saved scene and asset that holds a
  dictionary (Layout Tilemap's map properties among them), and the drawer
  finds them by name. Lookups are linear scans with `Equals`, and keys
  aren't required to be unique: `Add` appends without checking, `Get`
  returns the first match, `Remove` removes every match, `Set` updates
  every match. `Count` is the shorter list's length, and `FixSize` trims
  the longer list on most calls, so a hand-edited asset with mismatched
  lengths heals itself.
- **`SerializableDictionaryBase_DoNotUse`** exists only so one
  `[CustomPropertyDrawer(..., true)]` can match every closed generic
  `SerializableDictionary<T, U>`; Unity can't target an open generic.
- **The dictionary drawer** keeps its foldout state in `EditorPrefs`, keyed
  by the dictionary's type and the target object's type. Every dictionary of
  the same type on the same component type shares one foldout.
- **`FloatRange` / `IntRange`** are plain serializable classes with public
  `min` and `max`; their drawers and `ClampAttribute`'s drawer find those
  fields by name. Nothing enforces `min <= max`. `ClampAttribute` only
  changes the inspector (a min/max slider); it doesn't clamp values set from
  code.
- **`LayerAttribute`** works on `int` fields and stores the layer number.
  **`TagAttribute`** works on `string` fields (stores the tag name) and on
  `int` fields, where it stores the tag's *index* in the project's tag
  list: reordering or removing tags silently changes which tag an `int`
  field means.

### Audio

`MusicManager.cs`, `MusicSource.cs`, `AudioPack.cs`, `AudioPackPlayer.cs`,
`AnimationSoundPlayer.cs`, `RemoteMusicPlayer.cs`

Three independent ways to play sound: **music** (`MusicManager`, driven by
`MusicSource` or code), **one-shot effects** (`AudioPack`, played from code
or by `AnimationSoundPlayer`), and **streamed music** (`RemoteMusicPlayer`,
unrelated to the other two).

**MusicManager** is a `Singleton` that persists (`DontDestroyOnLoad`) and
creates itself on first `Play` if none is in the scene. A duplicate destroys
itself in `Awake`.

- *Two-slot crossfade.* It owns two child `AudioSource`s and an index to the
  active one. `Stop` starts a fade-out (or stops instantly) on the active
  slot, then flips the index; `Play` calls `Stop` and starts the new clip on
  the now-active, other slot. So a new clip always plays on the slot that
  isn't fading out, which is the crossfade.
- *Fade coroutines are tracked per slot* (`m_fadeCoroutines`) and cancelled
  before a slot is reused. Without this, triggering music faster than a fade
  lets a stale fade-out stop the slot after the new clip was assigned to it
  (fixed in 1.0.47; keep `CancelFade` before every reuse of a slot).
- *State is static*: `CurrentClip`, `CurrentSource`, `IsOn` and
  `GlobalVolume` live in statics, and `IsPlaying` means
  `CurrentClip != null`. `IsOn = false` stops music and makes `Play` a no-op;
  it is not a mute.
- *Playing the current clip again* only updates its volume; it doesn't
  restart.
- *Fades last one second, timed with `Time.time`*, so they follow
  `Time.timeScale` and never finish while the game is paused at time scale
  zero.
- `Play(AudioClip, MusicSource, ...)` is `internal`: it's how `MusicSource`
  records itself as `CurrentSource`, which `MusicSource`'s "stop on destroy"
  checks so a source only stops music it started.

**MusicSource** acts once, in `Start`, according to its play setting. The
`...IfNoMusicIsPlaying` settings read `MusicManager.IsPlaying`, so they
depend on the static state above.

**AudioPack** is a `ScriptableObject` (a clip list and a volume) that also
owns a static pool of `AudioPackPlayer`s under a persistent "Audio Pack
Players" object. Playing takes a player from the pool (or creates one),
moves it to `Camera.main`, and plays; the player deactivates itself one
second after the clip ends and returns to the pool through a callback. The
pool is static, so it outlives scenes and survives across play sessions
when domain reload is off.

**AnimationSoundPlayer** is an animation-event target: the event's object
parameter is an `AudioClip` (volume from the float parameter, 1 if it's 0
or less) or an `AudioPack`. Clips go through `AudioSource.PlayClipAtPoint`,
not the pool.

**RemoteMusicPlayer** downloads each track's URL with
`UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG)` (MP3 only)
and plays it on the track's `AudioSource` or a new child one. `MusicVolume`
and `MusicOn` are virtual, for a subclass to wire into a game's settings.

### Animation events

`AnimationEventBroadcaster.cs`, `AnimationEventTransform.cs` (and
`AnimationSoundPlayer`, above)

These are targets for animation events, whose function names are typed into
animation clips. **Renaming a public method breaks every clip that calls
it**, silently (Unity logs "has no receiver" at runtime).

- **`AnimationEventBroadcaster.AnimationEvent`** forwards one event to a
  serialized `UnityEvent`, a per-instance delegate and a static delegate,
  in that order. The static delegate receives events from every broadcaster
  in the scene, and subscribers must unsubscribe themselves.
- **`AnimationEventTransform`** parses the event's string parameter as
  `"x, y, z"` with `float.TryParse` in the current culture, so a decimal
  point fails to parse on a machine whose locale uses a decimal comma.
  `Rotate` falls back to the float parameter as a yaw angle when the string
  doesn't parse.

### Physics events

`CollisionListener.cs`, `BumpListener.cs`, `CharacterBumpController.cs`

- **`CollisionListener`** forwards Unity's collision, trigger and
  `CharacterController` hit messages to `UnityEvent`s, filtered by a layer
  mask. Its `Reset` sets the mask from `LayerMask.NameToLayer("Everything")`,
  which returns -1 (there's no layer by that name), and -1 happens to be
  the all-layers mask.
- **`CharacterBumpController`** lets a `CharacterController` push
  non-static, non-kinematic rigidbodies (a velocity change scaled by the
  mass ratio and `FORCE_SCALAR`), then raises the static `OnHit`.
- **`BumpListener`** reacts to collisions on its own object with up to three
  responses (event plus optional sound): *land* (relative velocity mostly
  upward), else *bump* (mostly horizontal), and, if enabled, *character
  bump*, which subscribes to `CharacterBumpController.OnHit` and ignores
  hits on other objects. Every listener subscribes to the one static event,
  so each hit runs every listener's handler.

### UI

`SelectableListener.cs` (and `Utility.Highlight`, above)

**`SelectableListener`** plays a sound and raises `OnChangeSelection` (a C#
delegate, used by Query and Query UGUI) and a `UnityEvent` when its object
is selected (`ISelectHandler`). It requires a `Button`, not any
`Selectable`, because `OnChangeSelection` passes the `Button`.

### Leash Transform

Runtime: `LeashTransform.cs`. Editor: `LeashTransformEditor.cs`,
`LeashTransformConfigDrawer.cs`.

`LeashTransform` makes its object follow a target's position, rotation and
scale, each governed by its own `Config` (enabled, offset, space, slack,
smoothing).

- `Start` calls `Initialize`, which with an *Auto* offset type records the
  current offset from the target. Setting `Target` re-runs `Initialize`,
  re-measuring the offsets. Each `Config` keeps its own `SmoothDamp`
  velocity.
- With a `Rigidbody`, `UseRigidbody` on and collisions enabled, position
  and rotation go through `MovePosition` and `MoveRotation`; otherwise they
  set the `Transform` directly. Scale always sets the `Transform`. The
  leash runs in `Update` or `LateUpdate`, not `FixedUpdate`, even on the
  rigidbody path.
- Rotation is leashed in Euler angles, so smoothing across the 0°/360° wrap
  takes the long way round.
- `Bounds` clamps the *target's* position into the bounds before leashing,
  so the object stops at the edge while the target goes past it.
- `Config` has an editor-only `m_name` field that the custom editor sets to
  "Position", "Rotation" and "Scale" and the drawer uses as its label and to
  lock scale to local space. The drawer finds every `Config` field by name.

### Animation Fixer (Editor)

`Editor/AnimationFixer/`: `AnimationFixerWindow.cs` (UI),
`AnimationFixerUtility.cs` (logic), `.uxml` and `.uss`.

An editor window (**Window > Yontalane > Animation Fixer**) that rewrites the
property paths of curves in animation clips.

- **Target resolution** runs every editor update. It prefers the clip open
  in an Animation window, read by reflection into Unity internals
  (`AnimationWindow.m_AnimEditor` → `state` → `activeAnimationClip` and
  `activeRootGameObject`), and falls back to the clips selected in the
  Project window. The reflection handles are cached on first use and each
  step returns null on failure, so a Unity version that renames those
  members degrades to selection-only rather than throwing. Check the names
  against the installed `UnityEditor.dll` when upgrading Unity.
- **Automatic Fix** needs the Animation window's root object. It maps every
  transform path under the root, then, for each curve path that isn't
  valid, takes its last segment (the object name) and rewrites it to the
  one valid path with that name, case-sensitive first, then
  case-insensitive. Ambiguous or unmatched paths are left alone and counted
  as unresolved.
- **Replace** and **Prepend** are plain string operations on every path in
  every targeted clip.
- **Every rewrite goes through `RewritePaths`**: it removes each changed
  curve and re-adds it under the new binding (float and object-reference
  curves both), registers undo per clip, batches with
  `StartAssetEditing`/`StopAssetEditing`, and saves assets only if something
  changed.
- The window loads its UXML and USS from the fixed path
  `Packages/com.yontalane.core/Editor/AnimationFixer/`, so moving those
  files or renaming the package breaks it.

## Known issues

Found while writing this document and not yet fixed. Remove an entry in the
release that fixes it.

- **`LeashTransform` rotation reads the position config's space.** Both
  rotation branches test `m_positionConfig.space` for World and Parent
  where they mean `m_rotationConfig.space`, so rotation in World or Parent
  space only works when position uses the same space.
- **`LeashTransform` with a `Rigidbody` in Local position space** passes the
  computed local position through `transform.TransformPoint`, relative to
  the object itself rather than its parent, so it moves to the wrong place.
- **`SerializableDictionary` is its own enumerator.** `GetEnumerator`
  returns `this`, the position isn't reset when a `foreach` ends, and
  `Reset` sets it to 0 instead of -1. A second `foreach` over the same
  dictionary yields nothing, and nested loops over one dictionary interfere.
- **`SelectableListener.OnPointerEnter` is never called**: the class
  doesn't implement `IPointerEnterHandler`, so hovering doesn't trigger it
  (index.md says it does).
- **`CollisionListener.OnCollision2D` and `OnTrigger2D` never appear in the
  Inspector**: their event classes lack `[Serializable]`, so Unity doesn't
  serialize them, and they stay null unless assigned in code.
- **`Utility.Highlight(null)` throws when there's no `EventSystem`**: the
  null check falls through to `selectable.Select()`.
- **`Random.value` can return exactly 1**, and three places index with
  `Mathf.FloorToInt(count * Random.value)`: `ListExtensions.Shuffle` and
  `MusicManager.Play(AudioPack)` then throw, and `AudioPack.Play()` plays
  nothing. Rare, but real.
- **`RemoteMusicPlayer`** creates a "Music Player" child for every track,
  even one that supplies its own `AudioSource`, and `Stop` never destroys
  those; it treats only connection errors as failures, so after an HTTP
  error it still tries to read the response as a clip.
- **Animation Fixer's Prepend** turns the root object's empty path into the
  prefix itself, so prepending `Body/` gives root curves the invalid path
  `Body/`. **Automatic Fix** can map two broken paths to the same valid
  path, and the second curve then overwrites the first if they animate the
  same property.

## Verifying a change

Core has no automated tests and no test scene in this repository.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`. This compiles every package, which is
   what you want: it catches a break in a package that uses the type you
   changed.
2. **Before changing a public member**, search `Packages/` for its uses
   ([Who depends on what](#who-depends-on-what)).
3. **Logic** that can run outside play mode (`SerializableDictionary`,
   `Ranges`, `Math`, Animation Fixer's path rewriting) can be checked with a
   temporary editor script run through `-executeMethod`. For Animation Fixer,
   create a clip with known bindings, run the utility method, read the
   bindings back.
4. **Runtime behavior** (music crossfades, leashing, collision events, UI
   selection) and the inspector drawers and Animation Fixer window need a
   person in the Editor.
