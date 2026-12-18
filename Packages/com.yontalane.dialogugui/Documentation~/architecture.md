# Dialog UGUI: Architecture

How the Dialog UGUI package is built, for anyone changing its code. For what
each field and member does and how to use it, read [index.md](index.md); for
the dialog system itself, Dialog's
[architecture document](../../com.yontalane.dialog/Documentation~/architecture.md).
This document doesn't repeat either.

Dialog UGUI is one component, `DialogUI`, which implements Dialog's
`IDialogUI` with uGUI and TextMeshPro: for each line `DialogProcessor` hands
it, it builds the speaker header, portrait, sounds and response buttons,
types the text out, then waits for the player and calls the processor back.
It's about 1,250 lines, nearly all in `DialogUI.cs`. What matters most when
changing it: it's a near copy of Dialog's obsolete `DialogUI`, so a bug fixed
here may need fixing there too
([Dialog: The obsolete DialogUI](../../com.yontalane.dialog/Documentation~/architecture.md#the-obsolete-dialogui));
it reaches into Dialog's internals, which only this assembly name may see;
and a line's state is split between a coroutine and `EndLine`, which can run
more than once per line.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.dialogugui`; declares `com.unity.ugui` 2.0.0, `com.yontalane.core` 1.0.40, `com.yontalane.dialog` 1.0.110 and `com.yontalane.queryugui` 1.0.2 |
| Runtime assembly | `Yontalane.DialogUGUI.Runtime` (`Runtime/`), namespace `Yontalane.DialogUGUI`, references Dialog's, Query's and Core's runtime assemblies and TextMeshPro, all platforms. There is no Editor assembly |
| Sample | `Samples~/DialogDemo`: a scene, JSON and text-format scripts, portraits, sounds and voices under `Resources/`, button prefabs, Animator controllers, and scripts in namespace `Yontalane.Demos.Dialog` (an `NPC` agent with a custom inspector, a game and inventory manager, an `IconManager` for inline images) |
| Unity | 6000.0 or later |

**Dependencies that don't match the code.** Query UGUI is declared but not
referenced: the sample scene uses its `QueryUI` for query lines. Query's
assembly is referenced but nothing in the runtime uses it. `package.json`'s
`documentationUrl` points at Dialog's `index.md`, not this package's.

**Dialog's internals.** `DialogUI.IsPaused` forwards to the internal
`DialogProcessor.IsPaused`, which this assembly can see only because Dialog's
`AssemblyInfo.cs` grants `InternalsVisibleTo("Yontalane.DialogUGUI.Runtime")`.
Renaming the assembly breaks the build. The rest of what it uses from Dialog
is public: Dialog's
[Who depends on what](../../com.yontalane.dialog/Documentation~/architecture.md#who-depends-on-what)
lists it.

**No package depends on this one**, so its public members are API only to
scenes and game code: `DialogUI`, `Extensions` (public, with only internal
members) and the serialized field names that scenes store.

**Conventions:** the component carries
`[AddComponentMenu("Yontalane/Dialog UGUI/Dialog UI")]` and
`[DisallowMultipleComponent]`; serialized fields are private, `m_`-prefixed,
with a `[Tooltip]`; static fields are `s_`-prefixed.

## How it fits together

1. `DialogProcessor` calls `Initiate(line, lineCompleteCallback,
   replaceInlineText)` for each line it shows.
2. `Initiate` resets the continue button, builds the colored speaker header,
   resolves keywords in the speaker, text and portrait, destroys the last
   line's inline images, sets the portrait, plays the line's sound and voice,
   rebuilds the response buttons (hidden), and sets the Animator's
   `Dialog Visible`.
3. With `Use Type Character Interval` on, the `WriteOut` coroutine types the
   text; otherwise `Initiate` calls `EndLine` at once. The skip button's
   click (`SkipWriteOut`) stops the typing and calls `EndLine` early.
4. `EndLine` writes the final text, raises `On Display Line`, and shows the
   responses (highlighting the first) or enables the continue button.
5. A response button or the continue button calls `OnClickResponse`, which
   calls `lineCompleteCallback` with the response's link or `null`. The
   processor runs the next line synchronously, so step 1 for the next line
   happens inside this click.
6. When the conversation ends, the processor calls `Close`.

`DialogUI` is a `Singleton<DialogUI>` (Core), but nothing reads `Instance`
except game code (`index.md`'s pausing example): the processor finds the UI
through its own `Dialog UI` field.

## Building a line

`Runtime/DialogUI.cs`: `Initiate`, `GetSpeakerColor`

- **Required fields.** `Start` adds listeners to `Skip Button` and
  `Continue Button` and clears `Text Field` without null checks, so all three
  must be set. `Dialog Root` must be set while `Refresh Layout Groups` is on.
  The other scene fields are optional.
- **The speaker header** is one rich-text string: color tag, optional bold,
  the resolved speaker (optionally uppercased), the separator, then
  `Speaker Line Breaks` newlines. It's written to `Speaker Field` if set,
  otherwise prefixed to the text.
- **Speaker color is chosen from the raw speaker**, before keywords are
  resolved: Dialog's `GetSpeakerType` (a case-sensitive substring test for
  `player`, then `self`), so `<<player>>` matches; then the first
  `Speaker Colors` entry whose name is a substring of the speaker; then the
  fallback. An entry with an empty name matches every speaker.
- **The resolved portrait is written back** into `line.portrait`, as all of
  Dialog's UIs do (Dialog's
  [The data model](../../com.yontalane.dialog/Documentation~/architecture.md#the-data-model)).
- **Portrait precedence:** `Get Portrait`'s callback, else
  `Resources.Load<Sprite>(line.portrait)`; then `Set Portrait` runs and may
  change `Portrait`'s sprite. The container is shown exactly when the sprite
  ends up non-null. An `AspectRatioFitter` on the portrait gets the sprite's
  ratio. Nothing happens unless both `Portrait Container` and `Portrait` are
  set.
- **Sound and voice** each come from their callback, else `Resources`, and
  both play on the same blast `AudioSource`. The typing clips come only from
  `Resources` or the defaults; there's no callback for them.
- **Response buttons** are destroyed and rebuilt every line, with the
  container hidden until `EndLine`. Each gets its label from the resolved,
  `%%`-formatted response text and explicit navigation chained to its
  neighbors. The old buttons are detached from the container before their
  `Destroy`, which is deferred to the end of the frame: with typing off,
  `EndLine` runs in the same frame and must count and highlight only this
  line's buttons, and the response indices depend on it too.
- **`%%` markup.** `FormatInlineText` turns alternate `%%` into `<` and `>`,
  so `%%b%%bold%%/b%%` becomes a TextMeshPro tag. It's applied to the speaker
  header and response labels, and to the text only in `EndLine`: while
  `WriteOut` types, the text's `%%` markers are typed out literally.

## Typing

`WriteOut`, `DelayHighlightSkipButton`

- **Visible characters, not substrings.** The full text is set once and
  `maxVisibleCharacters` advances over TextMeshPro's *parsed* text, so rich
  tags never show half-typed. The count starts after the inline speaker
  header, which appears at once.
- **The first frame is spent waiting** (`WaitForEndOfFrame`) before the
  inline images are laid out and typing starts, so TextMeshPro has a mesh to
  measure.
- **Timing is real time** (`WaitForSecondsRealtime`), so `Time.timeScale`
  doesn't slow or stop typing; pausing does
  ([Pausing](#pausing)).
- **Per character:** raise `On Type`, play the typing clip if
  `Type Sound Delay` × its length has passed since the last one (not for a
  line that is a single blank character), refresh layout under `Dialog Root`
  if enabled, and reveal any inline image whose marker has been reached.
- **The skip button is highlighted** at the end of the line's first frame.

## Ending a line

`EndLine`, `SkipWriteOut`

- **`EndLine` rewrites the text** from `m_speaker` and `m_text` with `%%`
  formatting, makes the inline images `WriteOut` hasn't
  ([Inline images](#inline-images)), shows every character and raises
  `On Display Line`.
- **Responses or continue.** If the response container has children, it's
  shown and its first child highlighted; otherwise the continue button is
  enabled (by `interactable` or by `SetActive`, per
  `Continue Button Active Method`) and highlighted.
- **`EndLine` isn't idempotent, and runs again on every skip click.** The
  skip button's listener calls `SkipWriteOut` unconditionally, and nothing
  disables a separate skip button after a line ends (except pausing), so a later
  click re-runs `EndLine`: `On Display Line` fires again and response inline
  images are created again ([Known issues](#known-issues)).
- **`SkipWriteOut` calls `StopAllCoroutines`**, which also stops any layout
  or inline-image refresh still waiting for the end of the frame. It
  restarts a running auto continue, so skipping the text still continues
  once the line's audio ends ([Audio](#audio)).
- **`SkipHandler` and `ContinueHandler`** are internal leftovers of the
  obsolete `DialogUI`'s input handling. `SkipHandler` has no caller;
  `ContinueHandler` is called only by `CheckForBlastComplete`. Both test the
  continue button through `Extensions.GetActive`, which reads `interactable`
  or `activeSelf` per `Continue Button Active Method` (and is false for a
  button inactive in the hierarchy). `ContinueHandler` also returns while the
  line types, since a button shared with skip is shown then.

## Responses and continuing

`OnClickResponse`, `Extensions.cs`, `DataStructures.cs`

- **A response is found by its button's sibling index** in the container,
  which must hold nothing but the response buttons.
- **`OnClickResponse`** destroys the inline images, stops the blast clip
  when `Stop Blast After Text` is set (so the clip is cut when the player
  continues, not when the text finishes), plays the click sound, raises
  `On Clicked Response Button` (responses only), then calls
  `lineCompleteCallback`. It has no guard: a second continue after the
  conversation ends calls the processor again, which ignores it because it
  has no node.
- **The continue button isn't disabled by its own click**; the next line's
  `Initiate` disables it. After the last line it stays enabled and selected
  inside the closed UI.
- **`ButtonActiveMethod`** (internal) chooses how the continue button is
  shown: `Interactable` (0) or `Active` (10). A separate skip button is never
  shown or hidden.
- **One button may be both skip and continue** (`SkipAndContinueShared`:
  the two fields hold the same `Button`). `Start` then gives it a single
  listener, `OnClickSkipOrContinue`, which skips while `m_writingInProgress`
  and continues after, unless the line has responses. `Initiate` shows it
  (per `Continue Button Active Method`) and makes it interactable, instead of
  hiding it. `EndLine` makes it non-interactable when it shows responses,
  whatever the method: never deactivated, since a frame used as the button
  may contain the text and the response buttons, and deactivating it would
  hide them (`interactable` doesn't reach a `Selectable`'s children). Dialog's obsolete `DialogUI` doesn't support this;
  its tooltips say the two must differ.

## Inline images

`PrepareInlineImages`, `RefreshInlineImages`, `DestroyInlineImages`

Inline images replace a marker string in the text (supplied by
`IDialogResponder.GetInlineImageInfo`, through
`DialogProcessor.Instance.GetInlineImageInfo`) with an `Image` laid over it.

- **The marker stays in the text**, wrapped in a transparent color tag, so
  TextMeshPro reserves its space and the image covers it.
- **The images are separate GameObjects** parented to the text's root
  canvas, anchored by *viewport* position computed through `Camera.main`.
  That's why they work only on a Screen Space - Camera canvas rendered by the
  main camera, which `PrepareInlineImages` warns about. They don't follow the
  text if it moves without a refresh.
- **Images are created only where a list is passed in.** `WriteOut` makes
  the line text's images after its first frame and sets the per-line
  `m_textImagesCreated` (cleared in `Initiate`). `EndLine` makes them when
  that's still false (typing off, or a skip before the first frame), and
  always makes the speaker field's and each response label's. So a separate
  speaker field's images appear when the line ends, not as it types:
  making them in `WriteOut` would need `RefreshInlineImages` to tell the
  speaker's indexes from the text's, since it reveals by the text's.
- **`WriteOut` types `m_text` without `FormatInlineText`**, while `EndLine`
  formats it; with `%%` markup and inline images in one line, the images
  `WriteOut` placed may sit by a different parsed text than the one shown
  after the line ends.
- **Positions come from parsed-text indexes**, so the image list depends on
  the text not changing between `PrepareInlineImages` and
  `RefreshInlineImages`.
- **The image list is static**, shared by every `DialogUI`. A response
  click and `Close` destroy its images. `Initiate` clears the list *before*
  its own `DestroyInlineImages` call, which so finds nothing: images still
  alive when a line starts without a click or `Close` are orphaned.

## Pausing

`IsPaused`

- **Pausing is the processor's static flag**; `DialogUI` adds the typing
  hold and, with `Disable Interaction When Paused`, the button lock.
- **`WriteOut` checks the flag once per character**, pausing and resuming the
  typing-loop clip. The blast clip (sound and voice) keeps playing.
- **The button lock saves** both buttons' `interactable` when pausing and
  restores it when unpausing. Setting `IsPaused = true` twice saves the
  already-locked state ([Known issues](#known-issues)). It changes only
  `interactable`, so with the `Active` method a continue button hidden by
  `SetActive` stays hidden.

## Audio

- **Three static `AudioSource`s** (click, typing loop, blast), each created
  on first use and parented to `Camera.main`, and recreated if that camera is
  destroyed. `WriteOut` always touches the typing-loop source, so with typing
  on, a camera tagged MainCamera must exist even when no clips are set.
- **Auto Continue** only starts `CheckForBlastComplete` when a line has a
  sound or voice that loads: one coroutine per line however many clips play
  (`m_autoContinueRoutine`). It continues through `ContinueHandler` once
  the text is done, the blast source has stopped and dialog isn't paused,
  whichever comes last; a line with responses waits for one, since its
  continue button is hidden. `Initiate` sets `m_writingInProgress` before
  starting it and stops the previous line's; `Close` stops it too. A line
  with no clip never auto-continues, though the tooltip says "after
  finishing the current" line; the obsolete `DialogUI` behaves the same.

## Closing

`Close` clears `Dialog Visible`, destroys the inline images and stops auto
continue. It doesn't stop other coroutines or the typing loop, hide the buttons, or clear the callback,
so a conversation killed mid-line finishes typing in the hidden UI and
enables its continue button.

## Known issues

Found while writing this document and not yet fixed, all from reading the
code. Remove an entry in the release that fixes it.

- **`Initiate` orphans the previous line's inline images** when no response
  click, continue or `Close` destroyed them first: it clears the list before
  `DestroyInlineImages` ([Inline images](#inline-images)).
- **Inline images vanish while a query shows.** A query line doesn't call
  `Initiate`, so the previous line's text stays up, but the click that got
  there (`OnClickResponse`) destroyed its images (cause read, not yet
  confirmed).
- **A skip click after the line ends duplicates response images.** Each
  `EndLine` creates a new image per response marker without removing the
  previous ones, and raises `On Display Line` again.
- **Pausing twice locks the buttons.** A second `IsPaused = true` before
  unpausing saves the already-disabled `interactable` values, so unpausing
  leaves both buttons disabled.

## Verifying a change

Dialog UGUI has no automated tests. Its test scene is the `DialogDemo`
sample (`Samples~/DialogDemo/Scenes/Dialog Demo.unity`), which has typing
on, Auto Continue off, separate skip and continue buttons, the continue
button shown by `SetActive`, the speaker inline (no speaker field), a
Screen Space - Camera canvas, and inline images through `IconManager`.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`. A renamed assembly shows up here as
   `IsPaused` being inaccessible.
2. **Before changing a member**, search `Packages/` for its uses, and check
   whether Dialog's obsolete `DialogUI` has the same code.
3. **Pure logic** (`FormatInlineText`, `GetSpeakerColor`, the header string)
   can be checked headless from a temporary editor script calling the private
   methods by reflection. Almost everything else depends on coroutines,
   deferred `Destroy`, TextMeshPro meshes and `Camera.main`, which need Play
   mode.
4. **Presentation** needs a person in the Editor, playing the `DialogDemo`
   sample: typing, skip and continue, responses and their navigation,
   portraits, sounds and voices, inline images, pausing, and the settings
   the sample doesn't use (typing off, Auto Continue, the `Interactable`
   method, a speaker field).
