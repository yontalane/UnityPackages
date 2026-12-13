# Dialog UI Toolkit: Architecture

How the Dialog UI Toolkit package is built, for anyone changing its code. For
what each field and member does and how to use it, read [index.md](index.md);
for the dialog system itself, Dialog's
[architecture document](../../com.yontalane.dialog/Documentation~/architecture.md);
for the query system, Query's
[architecture document](../../com.yontalane.query/Documentation~/architecture.md);
for the controls this package builds on, UI Elements'
[architecture document](../../com.yontalane.uielements/Documentation~/architecture.md).
This document doesn't repeat any of them.

The package implements Dialog's `IDialogUI` and Query's `IQueryUI` with UI
Toolkit, in three types and about 2,300 lines. `DialogPane` is a custom
`VisualElement` that draws one line of dialog and reports clicks. `DialogUI`
is the `MonoBehaviour` that implements `IDialogUI`: it feeds a `DialogPane`
each line, types the text out, plays the audio and calls the processor back.
`QueryUI` implements `IQueryUI` by putting a UI Elements `Query` into a
`UIDocument`. What matters most when changing it: `DialogPane` does its own
rich-text handling, character by character, and its tag walk is fragile
([The text engine](#the-text-engine)); `DialogUI` is a near copy of Dialog
UGUI's component with the same lifecycle bugs; and `QueryUI`'s timing around
the callback matters because Dialog opens the next query from inside it.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.dialoguielements`; declares `com.unity.ugui` 2.0.0, `com.yontalane.core` 1.0.40, `com.yontalane.dialog` 1.0.110, `com.yontalane.query` 1.0.19 and `com.yontalane.uielements` 1.0.40 |
| Runtime assembly | `Yontalane.DialogUIElements.Runtime` (`Runtime/`), namespace `Yontalane.DialogUIElements`, references uGUI (`UnityEngine.UI`), Core's, Dialog's, Query's and UI Elements' runtime assemblies, all platforms. There is no Editor assembly |
| Resources | `Runtime/Resources/DialogPane.uss`, loaded by name (`Resources.Load<StyleSheet>("DialogPane")`) |
| Samples | `Samples~/DialogDemo` (a scene with a talk button, an NPC `DialogAgent`, a text-format script, portraits, voices and effects under `Resources/`, and scripts in namespace `Yontalane.Demos.DialogUIElements`) and `Samples~/QueryDemo` (a button that starts a query with random responses) |
| Unity | 6000.0 or later |

**Dependencies that don't match the code.** uGUI is referenced for one
reason: `DialogPane` calls `EventSystem.current`. Core is used for
`Singleton<T>` only. The built-in audio module is used (`AudioSource`) but not
declared. TextMeshPro is not used: the text is a UI Toolkit `Label`.
`package.json`'s `documentationUrl` points at this package's `index.md`.

**What it takes from other packages:**

| From | Used for |
|---|---|
| Dialog | `IDialogUI`; `LineData`, `ResponseData`, `ColorSet`, `SpeakerType`, `IDialogAgent`; `DialogProcessor.GetSpeakerType`, `Instance.DialogAgent`, `Instance.KillDialog()`, and the **internal** static `DialogProcessor.IsPaused` |
| Query | `IQueryUI`, `QueryEventData` |
| UI Elements | `Query` (the element), `IconButton` (every `DialogPane` button), `SelectableButton.OnButtonEvent` |
| Core | `Singleton<T>` |

`IsPaused` is visible only because Dialog's `AssemblyInfo.cs` grants
`InternalsVisibleTo("Yontalane.DialogUIElements.Runtime")`. Renaming the
assembly breaks the build.

**No package depends on this one**, so its public members are API only to
scenes and game code: the three types, `DialogEvent`, `DialogButtonType`,
`PortraitEvent`, and the serialized field names that scenes store.

**Conventions:** components carry `[AddComponentMenu("Yontalane/Dialog UI
Toolkit/…")]` and `[DisallowMultipleComponent]` and derive from `Singleton<T>`;
serialized fields are private, `m_`-prefixed, with a `[Tooltip]`; static fields
are `s_`-prefixed. **The namespace holds a second `DialogUI`:** Dialog's
obsolete `Yontalane.Dialog.DialogUI` has the same name, so a file that imports
both namespaces must qualify it.

## How it fits together

Two independent paths, one per interface. Neither reaches into the other.

**A dialog line.**

1. `DialogProcessor` calls `DialogUI.Initiate(line, lineCompleteCallback,
   replaceInlineText)` for each line.
2. `Initiate` resolves keywords, sets the speaker color and portrait, plays
   the line's sound and voice, rebuilds the response buttons on the
   `DialogPane`, shows the pane, and starts `WriteOut` (typing on) or calls
   `EndLine` (typing off).
3. `WriteOut` hands the pane the speaker and text, then raises
   `MaxVisibleCharacters` one parsed character at a time.
4. `EndLine` reveals everything, shows the responses or enables the continue
   button, and raises `On Display Line`. The skip button's click calls it
   early.
5. A response or continue click reaches `DialogUI.OnClickResponse` through the
   pane's instance events, which calls `lineCompleteCallback` with the
   response's link or `null`. The processor runs the next line synchronously,
   so step 1 for the next line happens inside this click.
6. The close button calls `DialogProcessor.Instance.KillDialog()`; the
   processor calls `Close`, which hides the pane.

**A query.** `QueryProcessor` calls `QueryUI.Initialize(...)`, which builds a
UI Elements `Query` and adds it to the document. The element calls
`ConvertCallback` when the player answers, which converts the event and
calls the processor's callback ([The query side](#the-query-side)).

**Where state lives.** The pane holds what's on screen (text, speaker,
visibility, button state); `DialogUI` holds the current line, its callback and
the typing flags. Nothing is saved in the `UIDocument`: `DialogUI` finds its document and
pane once, in `Start`, and `QueryUI` finds its document on every call. Both components are
`Singleton<T>`, but nothing in the package reads `Instance`; the processors
find them through their own `Dialog UI` and `Query UI` fields, as for every
`IDialogUI` and `IQueryUI`.

## DialogPane

`DialogPane.cs`, `Resources/DialogPane.uss`

`DialogPane` is a `[UxmlElement] partial class` deriving from
`VisualElement`, so it appears in the UI Builder and in UXML as
`Yontalane.DialogUIElements.DialogPane`, with its `[UxmlAttribute]` properties
as kebab-case attributes (`speaker-is-capitalized`).

- **Structure is built in the constructor**, in this order under a frame
  element: portrait field, speaker label, text label, continue button, close
  button, response container, skip button. Every part has a fixed `name`
  (`yontalane-dialog-frame`, `-portrait-field`, `-speaker-field`,
  `-text-field`, `-continue-button`, `-close-button`, `-response-container`,
  `-skip-button`), and the stylesheet selects on those names. The skip button
  is last, so it sits on top: the stylesheet makes it cover the whole frame
  while it's displayed, which also puts it over the close button (for the
  pointer; keyboard focus still reaches it).
  `DialogUI` looks up one part by name, the portrait field, for
  `PortraitEvent.portraitUI`. A game's own stylesheet can restyle any of it
  by those names.
- **The stylesheet** is found by name through `Resources`, so any
  `Resources/DialogPane.uss` in the project can be the one loaded. The
  package's file styles the pane, frame, portrait, text label, skip overlay,
  close button and continue button. It has no rule for the speaker label, the
  response container or the response buttons (those carry the class
  `yontalane-dialog-response-button`), and the demo's stylesheet has none
  either.
- **The constructor sets placeholder content**: speaker `Speaker Name`, the
  Lorem ipsum paragraph and the label `Continue`, so the pane looks like
  something in the UI Builder. `DialogUI.Start` clears the text, speaker and
  portrait; a pane with no `DialogUI` keeps the placeholder.
- **Every text-related setter calls `RefreshTextAndSpeakerFields`**, which
  rewrites both labels from scratch.
- **Visibility has three separate mechanisms.** `IsVisible` sets the pane's own
  `display`, or adds and removes `VisibilityStyleClass` when that is set. The
  portrait, skip button, and response container are each hidden by their own
  inline `display`. The continue button's display is managed by
  `ClearResponses` and `AddResponseButton`: shown with no responses, hidden
  with any. `ContinueButtonInteractable` and `SkipButtonInteractable` use
  `SetEnabled`, so they don't change display.
- **With `VisibilityStyleClass` set, an inline `display: none`** on the pane
  (the demo's UXML has one) still wins over the class.

### Events

Each of the five button kinds has events at two levels, both carrying a
`DialogEvent`: **static** events (`OnClickDialogContinue`,
`OnHighlightDialogResponse`, and so on) fire for every pane, and **instance**
events (`OnClickContinue`, `OnClickSkip`, `OnClickResponse`, `OnClickClose`,
`OnHighlightResponse`, `OnHighlightClose`) fire for that pane only. All are
public delegate *fields*, so `=` drops every other subscriber.

- `DialogUI` subscribes to the **instance** click events and the **static**
  highlight events, which it filters by `dialogEvent.dialogPane`.
- **`OnHighlightContinue` is static**, though its comment says instance and
  its siblings are instance: a subscriber to it hears every pane
  ([Known issues](#known-issues)).
- **Clicks come from the buttons' `clicked`**, registered in the constructor,
  with the event assembled each time from the pane's current `Speaker` and
  `Text`. Only response clicks carry an index and text: the index is the
  button's position in the container when it was added, and the text is the
  label passed to `AddResponseButton`.
- **Highlights come from `SelectableButton.OnButtonEvent`**, a static delegate
  the pane subscribes to in its constructor and never leaves
  ([Known issues](#known-issues)). It reacts to `FocusIn` only, matching the
  target against the continue and close buttons, or any child of the response
  container. A response highlight has `responseIndex` -1 and empty
  `responseText`, so a listener can't tell which response was highlighted. The
  skip button has no highlight event.

### The text engine

`RefreshTextAndSpeakerFields`, `GetParsedTextLength`, `GetFirstWord`

The pane does the typewriter reveal itself, by rebuilding the label text:

- **`RefreshTextAndSpeakerFields` copies the full text up to
  `MaxVisibleCharacters` visible characters.** A rich-text tag (`<` up to the
  next `>`) is copied whole and not counted. After the visible part it
  appends `<alpha=#00>` and the next word (`GetFirstWord`, which stops at
  whitespace or punctuation), so the invisible rest of the word makes the
  label wrap where the finished text will, instead of a word jumping to the
  next line as its last letter arrives. Typing `<b>hi</b> there` gives
  `<b>h<alpha=#00>i` then `<b>hi<alpha=#00>`, then `<b>hi</b> <alpha=#00>there`.
- **`GetParsedTextLength`** walks the same way and returns the visible count,
  which `DialogUI.WriteOut` uses as its loop bound. The two walks must agree.
  They don't on every input ([Known issues](#known-issues)).
- **The tag walk is hand-written** and assumes every `<` begins a tag that
  ends in `>`, and that at most one tag sits between visible characters.
  Anything that breaks those assumptions misbehaves: a stray `<` throws
  `ArgumentOutOfRangeException`, a `<` with a later `>` swallows the text
  between, adjacent tags (`<b><i>`) are counted as visible characters, and a
  tag at the very end of the text is dropped. All four are probed.
- **The pane stays broken after a throw.** The setters assign `m_fullText`
  before refreshing, so after `Text = "a < b"` throws, every later refresh
  throws too until a valid text replaces it.
- **Speaker formatting.** The speaker label is `<b><color=#RRGGBB>` +
  speaker + `SpeakerTextAfter` + `</color></b>` (bold and uppercasing
  optional; the color's alpha is dropped). With `SpeakerIsInline` the same
  string is prefixed to the text label and the speaker label is emptied
  instead of hidden. **The suffix is added even when the speaker is empty**,
  so a line with no speaker shows the bare suffix (`: ` by default).
- **`Speaker` and `Text` hold what was last set**, which is what events carry.
  Through `SetText(speaker, text, count)` that's the string `DialogUI` passed
  (keywords replaced, `%%` converted for the speaker only), not the formatted
  label.
- **Cost:** each refresh is quadratic in the text length (string concatenation
  per character), run once per typed character. Dialog lines are short enough
  that it doesn't show.
- **`SetText` has four overloads** (with or without a speaker, count or a
  show-all flag). Those with a count set `m_maxVisibleCharacters` directly,
  clamped to the raw text length; those with the flag leave the old count
  unless the flag is true.

### Portrait and focus

- **The portrait** is the background image of the portrait field. `SetPortrait`
  and `ClearPortrait` also show or hide the field by default;
  `Portrait`'s setter alone doesn't.
- **`FocusOn…Button`** all go through one method that first makes the
  `EventSystem`'s selected object the GameObject of **the first `UIDocument`
  found in the scene** (`FindAnyObjectByType`, on every call, not this pane's
  own document), then calls `Focus()` on the button. With several
  `UIDocument`s, the wrong one may be selected. With no `EventSystem` it skips
  that step.

## DialogUI

`DialogUI.cs`

### Binding to the pane

`Start` finds the `UIDocument` (the field, else one on the same GameObject,
else any in the scene), then the pane with
`rootVisualElement.Q<DialogPane>(Dialog Pane Name)`. A missing document or
pane logs an error and returns, leaving the component unbound: every later
`Initiate`, `Close` and `IsPaused` throws a `NullReferenceException` on the
null pane.

- **A blank name finds nothing.** `Q` with `null` returns the first
  `DialogPane`, but with `""` it returns null (probed). A field left blank in
  the Inspector holds `""`, since Unity serializes a null string as an empty
  one, so `Dialog Pane Name` must be filled in for any scene that serializes
  the component. The declared default `= null` only helps for a component
  added at runtime.
- **`Start` subscribes** to the pane's skip, continue, response and close
  instance events with `+=` and no unsubscribe, and sets the initial state:
  responses hidden, skip button hidden, continue button disabled, responses
  cleared, text, speaker and portrait cleared. `OnEnable` and `OnDisable`
  subscribe to the static highlight events (for the audio) and unsubscribe.
- **The close button** plays the click sound and calls
  `DialogProcessor.Instance.KillDialog()`.

### Building a line

`Initiate`, `GetSpeakerColor`

- **Required scene setup:** a bound pane. Everything else is optional.
- **Speaker color is chosen from the raw speaker**, before keywords are
  resolved: Dialog's `GetSpeakerType` (a substring test for `player`, then
  `self`), then the first `Speaker Colors` entry whose name is a substring of
  the speaker, then the fallback. An entry with an empty name matches every
  speaker. A line with no speaker keeps the previous line's color.
- **The resolved portrait name is written back into `line.portrait`**, as all
  of Dialog's UIs do ([Dialog: The data
  model](../../com.yontalane.dialog/Documentation~/architecture.md#the-data-model)).
- **Portrait precedence:** `Get Portrait`'s callback, else
  `Resources.Load<Sprite>(line.portrait)`; the pane shows it or clears it;
  then `Set Portrait` runs with a `PortraitEvent` (agent, line, the portrait
  field element, speaker) and may replace the image on the element; the
  field is shown exactly when its image ends up non-null.
- **Sound and voice** each come from their callback (`Get Sound`, `Get Voice`,
  which hand their result to an `Action<AudioClip>` argument), else from
  `Resources`, and play with `PlayOneShot` on the same blast `AudioSource`, so
  they overlap. The typing clips come only from `Resources` or the defaults;
  there's no callback.
- **Response buttons** are cleared and rebuilt every line; each label is the
  keyword-replaced response text through `FormatInlineText`. Clearing is
  immediate (`VisualElement.Clear`), unlike uGUI's deferred `Destroy`, so the
  container is correct when `EndLine` runs.
- **`%%` markup.** `FormatInlineText` turns alternate `%%` into `<` and `>`.
  It's applied to the speaker and to response labels, **not to the line
  text**: a `%%b%%` in a line's text reaches the label literally, and bold in
  line text has to be written as a `<b>` tag. Dialog UGUI applies it to the
  text as well.
- **Nothing hides the response container when a line starts.** After a line
  with responses it stays displayed until `DelayHighlightSkipButton` hides it,
  after one or two `WaitForEndOfFrame`s, so the next line's new buttons sit in
  a visible container until then. Not checked visually.
- **The first focus** goes to the first response if there are any, else to the
  skip button, which is still hidden until the end of the frame
  (`DelayHighlightSkipButton` then shows and focuses it).

### Typing

`WriteOut`, `DelayHighlightSkipButton`

- **Order:** pick the typing clip and the typing-loop clip (line, else default),
  start the loop, `SetText(speaker, text, 0)`, wait for the end of the frame,
  read `GetParsedTextLength`, start `DelayHighlightSkipButton`, then reveal one
  parsed character per iteration.
- **Per character:** wait out pause, set `MaxVisibleCharacters`, raise
  `On Type`, play the typing clip if `Type Sound Delay` × its length has passed
  since the last one (not for a line that is a single blank character), wait
  `Type Character Interval`.
- **Timing is real time** for the interval (`WaitForSecondsRealtime`) but
  `Time.time` for the sound spacing, so under `timeScale` 0 a nonzero `Type
  Sound Delay` stops the typing sound.
- **With typing off, no text is ever set** (see [Known issues](#known-issues)):
  `Initiate` clears the pane's text, only `WriteOut` sets it, and `EndLine`
  reveals characters without setting any. A line shows its speaker and no
  text.
- **`On Start Typing`** is raised by `Initiate` only when typing is on.

### Ending a line

`EndLine`, `SkipWriteOut`

- **`EndLine`** clears `m_writingInProgress`, sets the speaker label, reveals
  all characters, shows the responses, hides the skip button, raises `On
  Display Line`, then focuses the first response, or enables and focuses the
  continue button when there are none. It is not stopped by anything: it runs
  from the end of `WriteOut`, from `Initiate` (typing off), and from the skip
  click.
- **The skip click** (`SkipWriteOut`) plays the click sound, calls
  `StopAllCoroutines` (which also kills a pending `DelayHighlightSkipButton`
  and `CheckForBlastComplete`) and calls `EndLine`. It never stops the
  typing-loop sound ([Known issues](#known-issues)). The skip button is hidden after `EndLine`,
  so unlike Dialog UGUI a second click can't re-run it.
- **`SkipHandler` and `ContinueHandler`** are internal leftovers of the
  obsolete uGUI input handling. `SkipHandler` has no caller;
  `ContinueHandler` is called only by `CheckForBlastComplete`. The 0.15 s
  `HandlerDelay` and `m_canUseContinueHandler` exist only for them.

### Responses and continuing

`OnClickResponse`

- **A response is identified by its text.** The pane's event carries the
  index and the label; `OnClickResponse` treats **an empty label as the
  continue button** and calls back with `null`, otherwise reads
  `m_line.responses[index]`, raises `On Clicked Response Button` (index and
  `ResponseData`) and calls back with its link. A response whose text is empty
  after keyword replacement therefore never follows its link (probed).
- **Before calling back** it stops the blast clip if `Stop Blast After Text`
  is set (so the clip is cut when the player continues, not when the text
  finishes) and plays the click sound.
- **The continue button isn't disabled by its own click.** The next line's
  `Initiate` disables it. After the last line it stays enabled inside the
  hidden pane.

### Pausing

`IsPaused`

- **Pausing is the processor's static flag**; `DialogUI` adds the typing hold
  and, with `Disable Interaction When Paused`, the button lock.
- **`WriteOut` checks the flag once per character**, pausing and resuming the
  typing-loop clip. The blast clip keeps playing.
- **The button lock saves** the skip and continue buttons' enabled state when
  pausing and restores it when unpausing. `IsPaused = true` twice saves the
  already-locked state, so unpausing leaves both disabled
  ([Known issues](#known-issues)). The setter needs a bound pane whenever
  the lock option is on.

### Audio

- **Three static `AudioSource`s** (click, typing loop, blast), each created on
  first use as a child of `Camera.main` and recreated if destroyed.
- **A camera tagged MainCamera must exist** for more than the sounds you set:
  `WriteOut` always ends by stopping the typing-loop source, and
  `OnClickResponse` stops the blast source by default (`Stop Blast After Text`
  is on), so with typing on, or with that default, a scene with no main camera
  throws before the callback runs. Probed: `OnClickResponse` throws a
  `NullReferenceException` in `BlastAudioSource` and the conversation can't
  advance.
- **Auto Continue** starts `CheckForBlastComplete` when a line has a sound or
  voice that loads, once per clip. It never continues
  ([Known issues](#known-issues)).

### Closing

`Close` hides the pane. It doesn't stop coroutines or the typing-loop clip,
disable the continue button, or clear the callback, so a conversation killed
mid-line keeps typing in the hidden pane ([Known issues](#known-issues)).

## The query side

`QueryUI.cs`

`QueryUI` implements `IQueryUI`. The query logic is Query's and the element is
UI Elements' `Query` ([Overlays](../../com.yontalane.uielements/Documentation~/architecture.md#overlays)).

- **`Initialize`** stores the callbacks, the text and description, and a new
  id (a static counter as a string, which becomes `queryId`), finds the
  document (the field, else any `UIDocument`), finds the parent by
  `Query Root` (or the document root if the name matches nothing, including
  blank), creates the `Query` element with `ConvertCallback` as its callback,
  adds it, subscribes to its `OnChangeSelectedButton`, and starts
  `DelayedFocus`. The other overloads fill in an empty description or one
  response and pass `-1` as the initial selection.
- **`initialSelection` is ignored**: the parameter is named `_`, the element
  is built with the constructor that selects the first response, and
  `DelayedFocus` calls `Focus()` with no index. UI Elements' `Query` supports
  an initial index (a constructor overload and `Focus(int)`).
- **`DelayedFocus`** waits for the end of the frame because the element must
  be in a panel for focus to take effect.
- **`ConvertCallback`** builds a `QueryEventData` (`chosenResponse` from the
  element's chosen text, the stored prompt and description, all responses,
  the id) and **calls the callback first**, then unsubscribes from the
  element's `OnChangeSelectedButton` and clears `IsActive`. There is no index:
  `QueryEventData` has none, and the element's `chosenResponseIndex` is
  dropped.
- **Chained queries break because of that order.** When the callback starts
  another query (Dialog does, when a response leads to a query line, if
  dialog isn't paused), the nested `Initialize` runs inside the callback and
  sets `Query` to the new element and `IsActive` to true; when the callback
  returns, `ConvertCallback` unsubscribes from the **new** element and sets
  `IsActive` false. The new query never reports selection changes (the
  handler returns early while inactive), and the first element's handler is
  never removed ([Known issues](#known-issues)).
- **`OnChangeSelectedButton`** reports `chosenResponse` as the button's
  `.text`, which works because the element's default buttons are
  `SelectableButton`s. An override that returned an `IconButton` would
  report an empty string (UI Elements,
  [Controls](../../com.yontalane.uielements/Documentation~/architecture.md#controls)).
- **No guard for a second query while one is open.** `Initialize` overwrites
  `Query` and the callbacks; the first element stays in the tree until
  answered, and answering it calls the *new* callback.
- **`Query` and `IsActive`** are public read-only properties. `Query` isn't
  cleared after the answer, so it can be a stale element.
- **Failure path.** With no `UIDocument` it logs an error and returns after
  storing the callbacks, so the callback never fires and whatever waits on it
  (Dialog) stalls.

## Known issues

Found while writing this document and not yet fixed. Remove an entry in the
release that fixes it. Those marked *probed* were reproduced with a
temporary editor script run in batch mode (a `DialogPane` and a
`DialogUI` bound to it, built in Edit mode); the rest are from reading the
code.

- **With `Use Type Character Interval` off, no line text is shown**
  (*probed*). `Initiate` empties the pane's text and only `WriteOut` sets it;
  `EndLine` doesn't. The speaker appears, the text label holds only the
  transparent suffix, and the conversation continues normally. Present since
  the first version.
- **A `<` with no later `>` in a line's text throws** (*probed*): `Text`,
  `SetText` and every later refresh raise `ArgumentOutOfRangeException` (the
  pane stays broken, above: the next line with a speaker throws out of
  `Initiate`). In a conversation the throw happens inside
  `WriteOut` before its first yield, so the coroutine ends and the line never
  finishes typing; the skip button, shown only by `DelayHighlightSkipButton`,
  is never activated. `a < b > c` instead loses the `< b >` part.
- **Adjacent tags are counted as characters** (*probed*). In
  `<b><i>ab</i></b>` the parsed length is 9, not 2, and the reveal passes
  through half-written tags (`<b><` then `<b><i`) as it types them. Only one
  tag is skipped between visible characters, in both `GetParsedTextLength` and
  `RefreshTextAndSpeakerFields`. Typing sounds also play for the tag
  characters.
- **A tag at the end of the text is dropped** (*probed*): `<b>bold</b>` shows as
  `<b>bold`. Harmless for a closing tag with nothing after it; an opening or
  self-closing tag at the very end is lost.
- **A line with no speaker shows the separator** (*probed*): `: ` by default,
  from `SpeakerTextAfter`, in the speaker label or, with `SpeakerIsInline`,
  ahead of the text.
- **A response with an empty label is treated as continue** (*probed*), so its
  link isn't followed and `On Clicked Response Button` doesn't fire.
- **`%%` markup isn't applied to the line text**, only to the speaker and
  responses, though Dialog UGUI applies it to all three.
- **Auto Continue never continues.** `Initiate` starts `CheckForBlastComplete`
  before it sets `m_writingInProgress`, so its `while` is false on entry (the
  flag is false from the previous line's `EndLine`) and the coroutine ends at
  once. A line with both a sound and a voice starts it twice. Dialog UGUI and
  Dialog's obsolete `DialogUI` have the same loop.
- **Skipping leaves the typing-loop clip playing.** `SkipWriteOut` stops
  `WriteOut` before its `ClickLoopAudioSource.Stop()`, and `EndLine` doesn't
  stop it, so a looping clip keeps going until a later line's typing ends.
- **`Close` mid-typing leaves `WriteOut` running.** After the close button or
  `KillDialog`, the typing sounds continue and the end of the line fires `On
  Display Line` and focuses a hidden continue button. If a new conversation
  starts before then, two `WriteOut` coroutines drive the one pane, and the
  old one's `EndLine` shows the new line's full text and enables continue
  early. `Initiate` doesn't call `StopAllCoroutines`.
- **Pausing twice locks the buttons.** A second `IsPaused = true` saves the
  already-disabled state, so unpausing leaves both disabled. `IsPaused`
  throws if the pane isn't bound, which is the case before `Start`.
- **A blank `Dialog Pane Name` fails** (*probed*): `Q("")` finds no pane, so
  `DialogUI` logs "could not be found" and never binds.
- **`DialogPane` never unsubscribes from `SelectableButton.OnButtonEvent`**: a
  static delegate keeps every pane ever constructed alive (including ones the
  UI Builder creates) and calls each one's handler. UI Elements' `Query` has
  the same flaw. The UI Elements doc lists it.
- **`DialogPane.OnHighlightContinue` is static**, unlike every other
  instance-level event; nothing in the package uses it.
- **`QueryUI` ignores `initialSelection`**, and `QueryEventData` has no
  response index field, so `QueryUI` drops the element's
  `chosenResponseIndex`.
- **A query opened from inside `QueryUI`'s callback loses its selection
  reports** and leaves the first element subscribed (see The query side).
- **Focus goes to the first `UIDocument` in the scene**, not the pane's own.

## Verifying a change

Dialog UI Toolkit has no automated tests. Its test scenes are the two samples:
`DialogDemo` (typing on, Auto Continue off, a pane named `DialogPane` with its
UXML `display: none`, a query root, a Main Camera, a `Dialog UI` and a `Query
UI` object on separate GameObjects) and `QueryDemo`.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`. A renamed assembly shows up here as
   `IsPaused` being inaccessible.
2. **Before changing a member**, search `Packages/` for its uses. Nothing
   outside this package uses these types, but the samples do, and games may.
   Check whether Dialog UGUI's component has the same code.
3. **`DialogPane`'s logic can be probed headless.** Construct a `DialogPane`
   in an editor script run with `-executeMethod`: it works without a panel,
   and the labels are reachable with `Q<Label>("yontalane-dialog-text-field")`.
   That covers `GetParsedTextLength`, the reveal sequence and the speaker
   string. `DialogUI` can be driven the same way by setting its private
   `m_dialogPane` by reflection and, for `Initiate`, assigning
   `DialogProcessor`'s `Instance` (its `Awake` doesn't run in Edit mode) and
   setting `Stop Blast After Text` off to avoid the camera. Note that
   `Yontalane.Dialog.DialogUI` and this package's `DialogUI` clash by name.
   Anything with coroutines (`WriteOut`, `EndLine` from typing) needs Play
   mode.
4. **Presentation needs a person in the Editor,** playing `DialogDemo`:
   typing and the skip button, responses and their navigation, portraits,
   sounds and voices, pausing, the close button, and the settings the sample
   doesn't use (typing off, Auto Continue, an inline speaker, a
   `VisibilityStyleClass`). Chained queries need a script whose response links
   to a query line, with a `selectCallback` listener, and `QueryDemo` for a
   single query.
