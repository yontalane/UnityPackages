# Query UGUI: Architecture

How the Query UGUI package is built, for anyone changing its code. For what
each field and member does and how to use it, read [index.md](index.md); for
the query system itself, Query's
[architecture document](../../com.yontalane.query/Documentation~/architecture.md).
This document doesn't repeat either.

Query UGUI is one component, `QueryUI`, which implements Query's `IQueryUI`
with uGUI and TextMeshPro: it writes the prompt, builds a button per
response, shows itself, and reports the highlighted and chosen responses back
to `QueryProcessor`. It's about 390 lines. What matters most when changing
it: it is a near copy of Query's obsolete `QueryUI`, so a bug fixed here may
need fixing there too ([Query: The obsolete QueryUI](../../com.yontalane.query/Documentation~/architecture.md#the-obsolete-queryui));
Dialog sends its query lines here and matches the answer by its text, so the
string `QueryUI` reports as chosen has to be the response string it was
given.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.queryugui`; declares `com.yontalane.core` 1.0.40, `com.yontalane.query` 1.0.19 and `com.unity.inputsystem` 1.14.1 |
| Runtime assembly | `Yontalane.QueryUGUI.Runtime` (`Runtime/`), namespace `Yontalane.QueryUGUI`, references Query's and Core's runtime assemblies, TextMeshPro and Input System, all platforms. There is no Editor assembly |
| Sample | `Samples~/QueryDemo`: a scene, a response button prefab, an Animator controller with the `Query Visible` bool, and `QueryDemo.cs` (namespace `Yontalane.Demos.QueryUGUI`) |
| Unity | 6000.0 or later |

**Implicit and unused dependencies.** uGUI and TextMeshPro, both in
`com.unity.ugui` in Unity 6, are used throughout but not declared in
`package.json`. Input System is declared and referenced by the asmdef, but no
file uses it. `package.json`'s `documentationUrl` points at Query's
`index.md`, not this package's.

**Conventions:** the component carries
`[AddComponentMenu("Yontalane/Query UGUI/Query UI")]` and
`[DisallowMultipleComponent]`; serialized fields are private, `m_`-prefixed,
with a `[Tooltip]`; static fields are `s_`-prefixed.

## Who depends on what

No package references this one's assembly. Dialog UGUI declares it as a
dependency because its `DialogDemo` scene uses this `QueryUI` for the
sample's query lines. Behavior others rely on comes through Query:

- **Dialog** asks queries through `QueryProcessor.InitiateWithDescription`
  and follows the response at `chosenIndex`, so the index must be the
  button's position in `responses`.
- **`QueryUI.OnQueryUILoaded`** is a `QueryUIHandler` (Query's delegate
  type), so changing that type in Query changes this API.

Repeat a search of `Packages/` (and the sample scenes, which reference the
script by GUID) before changing a public member.

## How it fits together

1. `QueryProcessor` resolves its `IQueryUI` (its `Query UI` object, or its
   own object) and calls `QueryUI.Initialize` with the texts, the
   `initialSelection` and two callbacks.
2. `Initialize` stores the callbacks, writes the prompt and description,
   destroys the previous query's buttons, builds new ones, highlights the
   initial selection, shows the window, raises `OnQueryUILoaded`, refreshes
   layout, and sets `m_isOn`.
3. When keyboard or controller navigation moves the selection, a
   `SelectableListener` (Core) on the button calls `OnSelectResponse`, which
   calls the processor's select callback. Hovering a button selects it,
   which then takes the same path.
4. A click calls `OnClickResponse(Button)`, then `OnClickResponse(string)`,
   which plays the click sound, calls `Close`, and only then calls the
   processor's callback. Closing first means a callback that opens another
   query (Dialog's does) finds the UI ready to initialize again.

`QueryUI` is a `Singleton<QueryUI>` (Core), but nothing in this package reads
`Instance`: the processor finds the UI through its own field.

## QueryUI

`Runtime/QueryUI.cs`

**Building the buttons**

- **Each response becomes a fresh button.** The previous query's buttons are
  unsubscribed and `Destroy`ed (so they linger until the end of the frame),
  then new ones are instantiated. There's no pooling: anything returned by
  `OnOverrideChoiceInstantiation` is destroyed when the next query starts.
- **`OnOverrideChoiceInstantiation`** is asked first for every button; if it
  returns `null`, the default path instantiates the primary prefab (index 0,
  when set) or the standard one, sets its first `TMP_Text` child to the
  response, and parents it to the container. With several subscribers, the
  delegate's return value is the last one's.
- **Whatever built the button, `QueryUI` then** names it by its index,
  adds a click listener, adds a `SelectableListener`, and sets explicit
  navigation chained to its neighbors (left/up to the previous, right/down
  to the next; no wraparound). `OnSelectResponse` reads the index back out of
  the name with `int.Parse`, so don't rename the buttons.
- **A query with no responses** builds no buttons and highlights nothing, so
  the player can't answer it. Only `Close` hides it, and the processor
  still counts it open (refusing every other query) until someone calls
  `QueryProcessor.Cancel()`. `Close` can't call `Cancel` itself: the click
  path closes the window before the callback, and a cancel there would
  drop the answer.

**Highlighting**

- **The initial selection is clamped** to the last response; a negative
  value clears the selection instead (`Utility.Highlight(null)`, which
  throws when there's no `EventSystem`: see
  [Core's known issues](../../com.yontalane.core/Documentation~/architecture.md#known-issues)).
- **It's applied twice:** immediately, and again from `DelayedHighlight`
  after `BUTTON_HIGHLIGHT_DELAY` (0.25 s), because an opening animation that
  deactivates the buttons can drop the first highlight. The coroutine is
  never stopped ([Known issues](#known-issues)).
- **`StartCoroutine` runs before the window is shown.** With `Show Type`
  `SetActive`, the component must not sit on the `Root Object` it toggles:
  `Start` deactivates that object, and the next `Initialize` can't start the
  coroutine on an inactive object.
- **Hover and selection arrive through one event.** `SelectableListener`
  raises `OnChangeSelection` for both, so `OnSelectResponse` checks
  `EventSystem.current.alreadySelecting`, true only during a selection
  change. A hover selects the button (if it's interactable and not already
  selected) and returns; the selection that follows calls the select
  callback. Hovering the selected button reports nothing, and hover and
  the selection Submit uses stay one button. A pointer resting on one
  button while the keyboard moves the selection doesn't pull it back until
  the pointer enters a button again.

**Showing and closing**

- **`Show Type`** (Query's `ShowType`): `Animator` sets the bool
  `Query Visible` (hashed once, statically); `SetActive` toggles
  `Root Object`, which `Start` deactivates; `None` does neither, leaving the
  window always visible. A field the chosen type needs but that's empty
  makes show and hide do nothing, silently.
- **`Start` fills in two fields** when they're empty: `Animator` from the
  same object, `Text` from the first `TMP_Text` child. A query initiated
  before this `Start` runs (from another object's `Awake` or `Start`) skips
  them, and with `SetActive` `Start` then hides the window it just showed.
- **`Close` doesn't touch the buttons**; they stay until the next query
  destroys them.
- **`m_isOn`** guards only `OnClickResponse(string)`: a click after `Close`
  is ignored. The select callback has no guard.

**Answering**

- **The chosen response is the button's label**, not the string it was
  built from: `OnClickResponse(Button)` reads the button's first `TMP_Text`
  child and passes that text on. On the default path they're the same
  string ([Known issues](#known-issues)).
- **`OnClickResponse(string)` is public**, so a scene can answer the open
  query with any string, including one that isn't a response. Having no
  button, it reports the first response with that text as `chosenIndex`
  (-1 if none); the button path goes through a private
  `OnClickResponse(string, int)` with the index from the button's name.
- **The event data** carries `prompt` and `description` read back from the
  text fields, the `responses` array as passed in, `chosenResponse`, and
  `chosenIndex` (the button's name, for select and click alike). The
  processor adds `queryId` and checks the index against the text.
- **The click sound** plays through one static `AudioSource`, created on
  first use and parented to `Camera.main`, so a camera tagged MainCamera must
  exist when `Button Click` is set. It's destroyed with that camera and
  recreated on the next click.

## Known issues

Found while writing this document and not yet fixed, all from reading the
code. Remove an entry in the release that fixes it.

- **A button whose label differs from its response reports the label.**
  `OnClickResponse(Button)` passes `GetComponentInChildren<TMP_Text>().text`
  rather than `m_responsesText[index]`, so an `OnOverrideChoiceInstantiation`
  that changes the label text (which its own documentation invites) hands
  the processor a string that isn't a response. `chosenIndex` is still
  right (the processor keeps an in-range index whose text matches no
  response), so Dialog follows the right link, but a string callback gets
  the label. A button with no `TMP_Text` child throws on click. `OnSelectResponse` already uses the index.
- **The delayed highlight outlives its query.** `DelayedHighlight` isn't
  stopped by `Close` or by the next `Initialize`. A query answered within
  0.25 s (pressing Submit on the initial selection) gets its button
  highlighted again after closing, taking the selection from whatever the
  callback selected (`QueryDemo` selects its Go button); with a negative
  initial selection, the selection is cleared instead. A new query opened
  within 0.25 s has the old query's index highlighted.

## Verifying a change

Query UGUI has no automated tests. Its test scene is the `QueryDemo` sample
(`Samples~/QueryDemo/Scenes/Query Demo.unity`); Dialog UGUI's `DialogDemo`
also uses this `QueryUI` for its query lines.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`.
2. **Before changing a public member**, search `Packages/` for its uses
   ([Who depends on what](#who-depends-on-what)), and check whether Query's
   obsolete `QueryUI` has the same code.
3. **Little is checkable headless.** Button building and naming can be
   checked from a temporary editor script that calls `Initialize` on a
   scratch `QueryUI` with stub prefabs, but `Destroy`, coroutines and
   highlighting need Play mode.
4. **Presentation** (showing, hiding, highlighting, navigation, the click
   sound, chained queries) needs a person in the Editor, playing the
   `QueryDemo` sample.
