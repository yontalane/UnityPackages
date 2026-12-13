# Interaction: Architecture

How the Interaction package is built, for anyone changing its code. For
what each component does and how to set one up, read [index.md](index.md);
this document doesn't repeat it.

Interaction is a proximity-interaction system for 3D games: an `Interactor`
(the player or an NPC) finds the nearest `Interactable` in front of it with a
fan of raycasts, and the game asks it to perform an interaction by a type
string. What an interaction *does* lives in `InteractionBase` subclasses,
which the package leaves to the game apart from two samples. It's small
(three runtime files, about 600 lines, plus 290 lines of samples). What
matters most when changing it: the three classes call each other through
fields that are filled in at `Start` or by the game, so the order things
become ready in matters, and several rules (one interaction at a time, type
strings, one highlight flag) are enforced only by how the classes are written.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.interaction`; declares no dependencies |
| Runtime assembly | `Yontalane.Interaction.Runtime` (`Runtime/`), namespace `Yontalane.Interaction`, no references, all platforms. There is no Editor assembly |
| Samples | `Runtime/Samples/` (namespace `Yontalane.Interaction.Samples`): `InteractionSimple`, `InteractionCarry`. They're **inside the runtime assembly**, not under `Samples~`, so they ship in every build and appear in the Add Component menu |
| Unity | 6000.0 or later |

**Implicit dependencies.** The code uses `UnityEngine` physics (`Physics`,
`Rigidbody`, `Collider`), `Animator`, `AudioSource` and `CharacterController`
(in `InteractionSimple`). `package.json` declares none of the built-in
modules for them. `TryKillRigidbodyMovement` writes `Rigidbody.linearVelocity`,
which exists only from Unity 6.

**Conventions.** Components carry `[AddComponentMenu("Yontalane/Interaction/…")]`
and `[DisallowMultipleComponent]`; serialized fields are private (or
`protected` in `InteractionBase`), `m_`-prefixed, with a `[Tooltip]`. Neither
`Interactor` nor `Interactable` has a `Reset`, custom inspector or Editor
code; the Inspector shows the raw fields.

## Who depends on what

Nothing. A search of `Packages/` and `Assets/` finds no use of
`Yontalane.Interaction` outside the package. Projects that use it from OpenUPM
do depend on it, and every version is `1.0.x`: treat the public members of
`Interactor`, `Interactable`, `InteractionBase` and `InteractionInfo` as API.
Two contracts are carried by *strings* that a game's assets hold, and a
rename breaks them silently:

- **`DoEvent`**: animation clips on the interactor call it by name, as an
  Animation Event on `Interactor.DoEvent(AnimationEvent)`. The event must be
  on an object that has the `Interactor` component.
- **`m_interactionType`** (the serialized field name) and the type strings
  a game passes to `TryDoInteraction`. The names of the serialized fields on
  the components are what scenes and prefabs store.

## How it fits together

1. **Setup.** An `Interactable` sits on the same GameObject as the collider
   the interactor's rays will hit. In `Start` it collects every
   `InteractionBase` under its `m_root` (children included) once, and sets
   each one's `Interactable` property to itself. It also collects the
   colliders under `m_root`, minus those on its own GameObject.
2. **Detection.** Every `LateUpdate`, each `Interactor` fans rays out in front
   of it from one or more heights and keeps the nearest `Interactable` hit.
   When that changes, it highlights the new one, un-highlights the old one
   and raises `OnInteractableExit` and `OnInteractableEnter`.
3. **Asking.** The game calls `interactor.TryDoInteraction(type, info)`,
   which forwards to the current `Interactable.TryInteraction(type, info)`.
   That picks the first `InteractionBase` whose `InteractionType` equals
   `type` and calls its `Interact(info)`. It returns true if one matched,
   whether or not `Interact` did anything.
4. **Running.** The interaction owns its state. It sets `IsInteracting`,
   usually locks the interactor (`IsLocked = true`) so detection stops
   changing the target, and does its work, often across several frames.
5. **Feedback.** An animation clip raises `Interactor.DoEvent`, which
   forwards through the interactor's current interactable to the *active*
   interaction's `DoEvent()`. The interaction advances (the sample carry
   switches from picking up to carrying) and eventually clears
   `IsInteracting` and unlocks the interactor.

Nothing in the package draws a highlight: `Interactable` stores a
`Renderer` but never touches it. Highlighting is the static
`Interactable.OnHighlight` event, and a game subscribes to it to draw an
outline or a prompt.

## Interactor

`Runtime/Interactor.cs` (with `InteractionInfo`, declared at its top)

- **The ray fan.** `RAY_COUNT` is 4, and the code casts rays at angles
  `0, ±a/3, ±2a/3, ±a` (7 rays: the `+` loop starts at 1 so the center ray
  isn't cast twice) around `transform.forward`, rotated about Y only, where
  `a` is `m_angle`. A pitched interactor therefore pitches the whole fan.
  It does that from each height in `m_origins` (an offset up from
  `transform.position`, default 0.1 and 0.75), so the default is 14
  `Physics.RaycastAll` calls per interactor per frame, each allocating an
  array.
- **Rays go through everything on the mask.** `RaycastAll` returns every
  hit, and the code keeps only those whose collider has an `Interactable`
  on the same GameObject. A wall between the interactor and the interactable
  doesn't block detection (probed): there's no line-of-sight test. The
  `m_targetLayer` mask filters hits; it can't make a wall opaque.
- **Distance is measured to the object's pivot**, not to the hit point:
  `TryCheckRay` uses `Vector3.Distance(ray.origin, collider.transform.position)`,
  and `CheckNow` uses `Vector3.Distance(transform.position, interactable.transform.position)`
  to pick among origins. A large interactable whose pivot is far from the
  surface can lose to a smaller one beside it. Interactables and
  colliders are matched with `TryGetComponent` on the collider's own object,
  so an `Interactable` on a parent of the collider is never found.
- **State.** `m_currentInteractable` is whatever detection last settled on;
  `m_lockedInteractable` is set only by `IsLocked`.
- **`IsLocked`.** The getter is `m_lockedInteractable != null`. The setter
  stores *the current interactable* (or null), so `IsLocked = true` when
  nothing is in range does nothing and reads back false (probed). While
  locked with a current interactable, `CheckNow` returns at once: no
  detection, no enter or exit events. Unlocking doesn't re-check; the next
  `LateUpdate` does. `TryGetInteractable` falls back to the locked one when
  there's no current one, but locking stores the current one and `CheckNow`
  doesn't change it while locked, so the fallback never returns anything
  the current one wouldn't.
- **Enter and exit order.** On a change, `CheckNow` calls `SetHighlightOff`
  on the old interactable and raises `OnInteractableExit(old)`; only then
  does it assign the new current one, so inside the exit handler
  `TryGetInteractable` still returns the old one. Then it highlights the new
  one (if `m_highlightInteractables`) and raises `OnInteractableEnter(new)`.
  A destroyed current interactable raises no exit event.
- **Nothing runs on disable.** There's no `OnDisable`, so a disabled or
  destroyed interactor leaves its current interactable highlighted
  ([Known issues](#known-issues)).
- **`OnInteractableEnter` and `OnInteractableExit` are public delegate
  fields**, not events: `+=` is fine, `=` drops every other subscriber.
- **`CheckNow` is public** so a game can force a detection pass, for example
  after teleporting.
- **`DoEvent(AnimationEvent _)`** takes the Animation Event argument so
  clips can call it, and ignores it.
- **`InteractionInfo`** is a struct of the interactor, its root transform,
  its animator, and a free `UnityEngine.Object` called `data`. The interactor
  doesn't fill it in: the caller builds it for each `TryDoInteraction`.
  `InteractionBase.IsInteractableAndInfoValid` requires `interactor`,
  `rootTransform` **and `animator`** to be non-null every time, even for an
  interaction that never animates.

## Interactable

`Runtime/Interactable.cs`

- **`Start` does the setup; before it, the object is half-built.**
  `m_interactions` is null until `Start`, so `TryInteraction`,
  `TryGetInteraction`, `TryGetActiveInteraction`, `IsInteracting` and
  `DoEvent` throw if called earlier (read); the interactor doesn't wait for
  an interactable's `Start` before offering it. `m_root` is also required:
  `Start` has no fallback, so an empty `m_root` throws
  `NullReferenceException` (probed), unlike `InteractionBase`'s `m_root`,
  which defaults to its own GameObject.
- **Interactions are collected once.** `GetComponentsInChildren<InteractionBase>`
  skips inactive objects and runs once, so an interaction added later, or on
  an object that was inactive at `Start`, is never registered and never gets
  its `Interactable` property (so its own `IsInteractableAndInfoValid`
  fails).
- **Two roots.** `Interactable.m_root` decides which interactions and
  colliders belong to it. `InteractionBase.m_root` is a separate field: the
  object the interaction moves and takes physics control of (the sample
  carry moves it). They default differently and needn't be the same object.
- **`TryInteraction(type, info)`** looks for an *active* interaction first
  (`TryGetActiveInteraction`, first with `IsInteracting`). Then it walks
  `m_interactions` in component order and calls the first one whose
  `InteractionType` equals `type` and which is either not blocked by an
  active one or is the active one. Consequences, all probed:
  - While an interaction runs, only that interaction can be asked again
    (that's how the carry toggles between pick-up and put-down); another
    type returns false.
  - Two interactions with the same type: only the first is ever called.
  - An interaction left with the default empty type matches `""`.
  - It returns true when a match is found even if `Interact` ignores the
    request (for example, because `info` was invalid).
- **`DoEvent()`** forwards to the active interaction, or does nothing.
- **Highlighting has two flags.** `IsHighlighted` is "the interactor says it's
  the target"; `IsHighlightVisible` is "the interaction allows a highlight
  now" (the samples turn it off while interacting). `SetHighlightOn` does
  nothing when not visible. Setting `IsHighlightVisible` raises
  `OnHighlight(visible, this)` only when the interactable `IsHighlighted`.
  Quirks, probed: hiding a highlighted interactable raises `OnHighlight(false)`
  but leaves `IsHighlighted` true, so the following `SetHighlightOff` raises
  `OnHighlight(false)` a second time; `OnHighlight`'s listeners should be
  idempotent. And there is one `IsHighlighted` flag per interactable, not per
  interactor: when two interactors share a target and one moves away,
  `SetHighlightOff` clears it for both (probed).
- **`OnHighlight` is a static delegate field**, shared by every
  interactable, assigned with `+=`. A static is cleared on a domain reload,
  but not when Enter Play Mode Options turn domain reload off, so a
  subscriber has to unsubscribe.
- **`IgnoreCollision(targetRoot, ignore)`** calls `Physics.IgnoreCollision`
  between each of the interactable's colliders and each *non-trigger*
  collider under `targetRoot`. The interactable's colliders are those under
  `m_root` *excluding the ones on the Interactable's own GameObject*, which
  is the object the interactor's rays hit. With only that one collider, the
  call does nothing (probed); with a collider on a child, it ignores that
  one and not the ray target (probed). The target list is read on each call,
  so the restoring call (`ignore = false`) needs the same `targetRoot`.
  The colliders are collected once, in `Start`.
- **`TryGetInteraction<T>`** finds the first interaction of a C# type;
  `TryGetActiveInteraction` and `IsInteracting` use LINQ and allocate on
  each call.

## InteractionBase

`Runtime/InteractionBase.cs`

- **Subclass contract.** Override `Interact(InteractionInfo)` (abstract);
  override `DoEvent()` if the interaction needs feedback from an animation.
  Set `m_interactionType` (the samples do it in `Reset`) and use
  `IsInteracting` to say whether the interaction is running: the interactable
  uses it for the one-at-a-time rule, so a subclass that forgets to clear it
  blocks every other interaction on that interactable.
- **`Awake` is private and not virtual.** It defaults `m_root` to the
  GameObject. A subclass that declares its own `Awake` hides it, and Unity
  calls only the most derived one, so such a subclass must set `m_root`
  itself. `m_root` is `protected`.
- **`IsInteracting`** is `virtual` with a protected setter; the base class
  never sets it.
- **Protected helpers.** `IsInteractableAndInfoValid(info, includeData)`
  (see InteractionInfo above), `TryKillRigidbodyMovement(go)` (zeroes linear
  and angular velocity unless the body is kinematic, and returns true if
  there's a Rigidbody at all) and `TrySetRigidbodyKinematic(go, flag)`. The
  rigidbody is read from the object passed in, normally `m_root`.
- **`Interactable`** is a public property with a public setter, assigned by
  `Interactable.Start`.

## The samples

`Runtime/Samples/` are working examples of the subclass contract, and they
show the conventions a game's own interactions follow.

- **`InteractionSimple`** (type `Action` from `Reset`) is a toggle. The first
  `Interact` starts it: hide the highlight, ignore collision with the
  interactor, kill the root's rigidbody motion, lock the interactor,
  teleport the interactor (with its Rigidbody and CharacterController
  detection suspended while it moves) to `m_interactPosition` in the
  interaction's local space and `LookAt` along `m_interactDirection`, then set
  the animator triggers. The second `Interact` undoes it and fires the stop
  triggers. `DoEvent` plays an optional clip through an `AudioSource` on the
  same object. It draws a gizmo at the teleport point.
- **`InteractionCarry`** (type `Carry`) has three phases, `PickingUp`,
  `Carrying`, `PuttingDown`, advanced by `Interact` and `DoEvent`. The first
  `Interact` needs `info.data` to be the `Transform` to carry the object
  to (a hard cast, so any other `UnityEngine.Object` throws
  `InvalidCastException`); every `Interact` needs `data` non-null. It locks
  the interactor and sets the animator bool.
  The first `DoEvent` computes an offset from that transform, makes the root
  kinematic and starts the carry; from then on `LateUpdate` copies the
  carry transform's position and rotation onto the root every frame. A
  second `Interact` while carrying sets the bool false, and the next
  `DoEvent` puts the object down: highlight on, interactor unlocked,
  collisions restored, physics back. It reads `m_collider` (from the
  same object if blank) in `DoEvent`, so an object with no collider
  throws there. During `PickingUp` and `PuttingDown` a repeat `Interact`
  does nothing.
- Both rely on the animation calling `Interactor.DoEvent` at the right
  frames, and on the caller having set the interactor's animator in `info`.

## Known issues

Found while writing this document and not yet fixed. Remove an entry in the
release that fixes it.

- **An `Interactable` with an empty `Root` throws in `Start`.**
  `m_root.GetComponentsInChildren` is called with no null check, and the
  field has no default (probed). `InteractionBase` defaults its own root.
- **A destroyed or disabled `Interactor` leaves its target highlighted.**
  Nothing un-highlights `m_currentInteractable` outside `CheckNow`, which
  stops running when the component does, and there's no `OnDisable` or
  `OnDestroy`. `OnHighlight(true)` stays in effect (read).
- **Two interactors that share a target fight over its highlight.** One
  `IsHighlighted` flag per interactable; the first interactor to leave
  switches the highlight off for both (probed).
- **A second `OnHighlight(false)` follows hiding a highlighted
  interactable.** `IsHighlightVisible = false` raises it without clearing
  `IsHighlighted`, and `SetHighlightOff` raises it again (probed).

## Verifying a change

Interaction has no automated tests and no sample scene.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`.
2. **Detection and dispatch can be checked headless** with a throwaway
   `[MenuItem]` script run through `-executeMethod`, in an Edit-mode scene
   (the physics queries work there): build an `Interactor`, an `Interactable`
   on a `BoxCollider` in front of it, and a stub `InteractionBase` subclass;
   set the private `m_root` through reflection, call the private `Start` by
   reflection, call `Physics.SyncTransforms()`, then `CheckNow()` and
   `TryInteraction`. `LateUpdate` never runs in Edit mode, so call
   `CheckNow` yourself, and note that `Destroy` doesn't work there either.
3. **Behavior over time** (the samples' animations, `DoEvent` timing, carry
   physics, highlights drawn by a listener) needs a person in the Editor
   playing a scene.
