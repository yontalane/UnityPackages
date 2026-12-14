# Changelog

## [1.0.49] - 2026.12.13

### Changed

- `package.json` now declares the packages Core already needed: uGUI and the Audio, Physics, Physics 2D and UnityWebRequestAudio modules, so the Package Manager won't let a project remove them out from under Core

### Fixed

- LeashTransform: rotation in World or Parent space now reads the rotation config's space instead of the position config's
- LeashTransform: with a Rigidbody and Local position space, the object now moves to the right place (the local position converts through the parent, not the object itself)
- CollisionListener: the OnCollision2D and OnTrigger2D events now appear in the Inspector
- Utility.Highlight: passing null no longer throws when the scene has no EventSystem
- ListExtensions.Shuffle, MusicManager.Play(AudioPack) and AudioPack.Play: random indexes can no longer land one past the end of the list
- SelectableListener: hovering the button with the pointer now plays the clip and invokes the events, as documented
- SerializableDictionary: every `foreach` now starts at the first pair, so you can loop over a dictionary more than once and nest loops over it; `Reset` now resets to before the first pair
- Animation Fixer: Prepend no longer gives root-object curves a trailing `/` (prepending `Body/` now puts them on `Body`)
- Animation Fixer: Automatic Fix leaves a path unresolved when its match is already animated in the clip or matched by another broken path, so it never overwrites a curve; unresolved paths are counted once each
- RemoteMusicPlayer: a "Music Player" child is created only for a track with no AudioSource of its own, and a failed download of any kind (including an HTTP error) now logs a warning and plays nothing

## [1.0.48] - 2026.07.12

### Added

- Documented previously-undocumented features: AnimationEventBroadcaster, AnimationSoundPlayer, AudioPack, AudioPackPlayer, Singleton, OptionalSingleton, MusicManager, MusicSource, RemoteMusicPlayer, RemoteMusicPlayerTrack, LayerAttribute, TagAttribute, ListExtensions, and Utility.LayerCount
- Overview text for every documented feature, plus sample code for property attributes

### Fixed

- IntRange's documentation listed the wrong constructor name
- LeashTransform documentation was missing the Rigidbody, useBounds, and bounds properties

## [1.0.47] - 2026.07.09

### Fixed

- MusicManager: fixed a race condition where a stale fade-out/fade-in coroutine could stop and clear an AudioSource slot after it had already been reassigned to a new clip, causing music to silently fail to play when Play Music was triggered multiple times in quick succession (faster than the 1-second crossfade). Fade coroutines are now tracked per audio source slot and cancelled before that slot is reused.

## [1.0.46] - 2026.07.06

### Added

- Animation Fixer editor window (Window > Yontalane > Animation Fixer) for fixing broken AnimationClip property paths, automatically or via manual search/replace/prepend.

## [1.0.45] - 2026.04.29

### Added

- AnimationEventBroadcaster broadcasts more event types

## [1.0.44] - 2026.04.07

### Changed

- Changing MusicManager.GlobalVolume while music is playing changes the current audio level

## [1.0.43] - 2026.04.04

### Changed

- Utility.Highlight() can now accept a null parameter

## [1.0.42] - 2026.04.02

### Added

- Added MusicPlayer: Plays and crossfades looping AudioClips across scenes 

## [1.0.41] - 2025.12.31

### Changed

- RemoteMusicPlayer: Waiting for music to load before creating AudioSource

## [1.0.40] - 2025.12.04

### Added

- Signed package

## [1.0.39] - 2025.12.04

### Added

- Signed package

## [1.0.38] - 2025.08.23

### Added

- Added option to use existing AudioSource in RemoteMusicPlayer track.

## [1.0.37] - 2025.07.25

### Change

- Supporting Unity 6+.

## [1.0.36] - 2025.07.21

### Added

- Added tooltips and summaries to most core fields and functions.

## [1.0.35] - 2025.05.26

### Added

- RemoteMusicPlayer can be extended and has hookup for basic music settings.

## [1.0.34] - 2025.03.28

### Added

- RemoteMusicPlayer supports per-track volume and loop settings.

## [1.0.33] - 2025.03.28

### Added

- AudioPack for player a random sound.
- RemoteMusicPlayer for playing music from a web source.
- AnimationSoundPlayer for playing an AudioPack from an animation.
- AnimationEventaBroadcaster for broadcasting an event from an animation.

## [1.0.32] - 2024.06.05

### Added

- Added a lerp method to ranges.

## [1.0.31] - 2024.04.09

### Added

- Another way to initialize LeashTransform.

## [1.0.30] - 2024.04.09

### Added

- Public getters for LeashTransform config vars.

## [1.0.29] - 2023.06.30

### Added

- OptionalSingleton class.

## [1.0.28] - 2023.06.07

### Added

- TagAttribute can affect strings as well as ints.

### Changed

### Fixed

## [1.0.27] - 2023.06.07

### Added

- TagAttribute - Attribute for displaying int as popup of tags in inspector.

### Changed

### Fixed

## [1.0.26] - 2023.06.06

### Added

- LeashTransform can now be restricted to bounds.

### Changed

### Fixed

## [1.0.25] - 2023.06.06

### Added

- LeashTransform can now be restricted to bounds.

### Changed

### Fixed

## [1.0.24] - 2023.06.06

### Added

- LayerAttribute; static LayerCount getter.

### Changed

### Fixed

## [1.0.23] - 2023.06.06

### Added

- LayerAttribute; static LayerCount getter.

### Changed

### Fixed

## [1.0.22] - 2023.06.04

### Added

- Added List.Shuffle().

### Changed

### Fixed

## [1.0.21] - 2023.05.27

### Added

### Changed

### Fixed

- Can set Target on LeashTransform.

## [1.0.20] - 2023.05.27

### Added

- Can set Target on LeashTransform.

### Changed

### Fixed

## [1.0.19] - 2023.05.04

### Added

- Added Singleton.

### Changed

### Fixed

## [1.0.18] - 2023.02.24

### Added

- Added delegate to SelectableListener.

### Changed

### Fixed

## [1.0.17] - 2023.02.24

### Added

- Added SelectableListener.

### Changed

### Fixed

## [1.0.16] - 2022.07.25

### Added

### Changed

### Fixed

- Editor scripts should no longer be included in build.

## [1.0.15] - 2022.06.23

### Added

* Clamp Attribute for Float Range and Int Range

### Changed

### Fixed

## [1.0.14] - 2022.06.16

### Added

* Logger

### Changed

### Fixed

## [1.0.13] - 2022.06.05

### Added

* Character Bump Controller

### Changed

### Fixed

## [1.0.12] - 2022.06.02

### Added

* Animation Event Transform
* Bump Listener

### Changed

### Fixed

## [1.0.11] - 2022.05.24

### Added

* Added parent space option to Leash Transform.

### Changed

### Fixed

## [1.0.10] - 2022.05.21

### Added

### Changed

### Fixed

* Added Rigidbody toggle to Leash Transform's Inspector.

## [1.0.9] - 2022.05.21

### Added

* Added a toggle to Leash Transform for leashing using Rigidbody.

### Changed

### Fixed

## [1.0.8] - 2022.05.19

### Added

### Changed

* Converted Collision Listener delegates to Unity Events.
* Added Layer Mask filter to Collision Listener.

### Fixed

## [1.0.7] - 2022.05.19

### Added

* Collision Listener now includes ControllerColliderHit.

### Changed

### Fixed

## [1.0.6] - 2022.05.17

### Added

* Leash Transform can be initialized in code at runtime.

### Changed

### Fixed

## [1.0.5] - 2022.05.17

### Added

* Leash scale.
* Leash local/world space option.

### Changed

### Fixed

## [1.0.4] - 2022.05.17

### Added

### Changed

* Minor changes.

### Fixed

## [1.0.3] - 2022.05.16

### Added

* Leash Transform

### Changed

### Fixed

## [1.0.2] - 2022.02.16

### Added

* Collision Listener

### Changed

### Fixed

## [1.0.1] - 2022.01.14

### Added

### Changed

* Detailed documentation
* Small tweaks to SerializableDictionary

### Fixed

## [1.0.0] - 2021.12.22

### Added

* Math
  * Including simple vector math.
* Serializable Dictionary
* Float Range
* Int Range

### Changed

### Fixed
