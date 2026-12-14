# Query: Architecture

How the Query package is built, for anyone changing its code. For what each
type does and how to use it, read [index.md](index.md); this document
doesn't repeat it.

Query is a UI-agnostic modal prompt: a caller asks a question with a list of
responses, and gets the chosen response back in a callback. The package holds
only the logic and the contract; the on-screen presentation lives in other
packages that implement `IQueryUI`. It's small (four files, about 650 lines),
and almost every line is either an overload of `QueryProcessor.Initiate` or
the obsolete `QueryUI`. What matters most when changing it: `IQueryUI.Initialize`
and `QueryEventData` are implemented by two other packages (see
[Who depends on what](#who-depends-on-what)), and `QueryProcessor` keeps all of
its state in one slot, so it can hold only one query at a time.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.query`; declares `com.unity.ugui` 2.0.0 and `com.yontalane.core` 1.0.49 (the first whose `SelectableListener` reports pointer hover) |
| Runtime assembly | `Yontalane.Query.Runtime` (`Runtime/`), namespace `Yontalane.Query`, references Core's runtime assembly and TextMeshPro, all platforms. There is no Editor assembly |
| Unity | 6000.0 or later |

**uGUI.** `com.unity.ugui` (which includes TextMeshPro: `UnityEngine.UI`,
`TMPro`) is declared because the obsolete `QueryUI` uses it. Removing the
obsolete `QueryUI` would end the need for it here.

**Conventions** shared by the files: components carry
`[AddComponentMenu("Yontalane/Query/<Name>")]` and `[DisallowMultipleComponent]`;
serialized fields are private, `m_`-prefixed, with a `[Tooltip]`.

## Who depends on what

Three other packages use Query's public types. A change to any of them must
keep these compiling and behaving:

| Query type | Used by |
|---|---|
| `QueryProcessor.InitiateWithDescription(id, text, description, responses, initialSelection, Action<QueryEventData>)` | Dialog (`DialogProcessor.CheckQuery`): the one call site outside the UI packages. It follows the link of the response at `chosenIndex`, so the index must match the `responses` it passed in |
| `IQueryUI`, `QueryEventData` | Query UGUI (`Yontalane.QueryUGUI.QueryUI`) and Dialog UI Toolkit (`Yontalane.DialogUIElements`' `QueryUI`) implement them; both fill `chosenIndex` (from 1.0.23) |
| `ShowType`, `QueryUIHandler` | Query UGUI (the `OnQueryUILoaded` static) |
| `QueryProcessor` | both packages' `QueryDemo` samples |

Dependents pin minimums: Dialog `1.0.20`, Query UGUI and Dialog UI Toolkit
`1.0.19`. Every version is `1.0.x`, so nothing signals a breaking change:
treat every public member as API. Repeat the search for a type's uses across
`Packages/` before changing it.

## How it fits together

1. A scene holds one `QueryProcessor`, a `Singleton<QueryProcessor>` (Core).
   Its `Query UI` field points at the object holding the UI; if that's
   empty, the processor looks for an `IQueryUI` on its own object.
2. A caller invokes a static `QueryProcessor.Initiate`, `InitiateWithDescription`
   or `Alert`. Every overload funnels into one method, the
   `Initiate(id, text, description, responses, initialSelection, callback, selectCallback)`
   overload, which resolves the UI, refuses the query if one is open, stores
   the callbacks, marks the query open and calls `IQueryUI.Initialize`.
3. The UI builds and shows itself. When the player highlights or chooses a
   response, it calls back into the processor (through delegates the
   processor passed to `Initialize`), not to the caller.
4. `QueryProcessor.Callback` or `SelectCallback` rebuilds the event data with
   the active `Id` and raises the matching Inspector event and the caller's
   callback (`Callback` raises its event first, `SelectCallback` its callback
   first).

The processor never shows or hides anything and never learns that a query
is over except through the `Callback` its UI calls, or a `Cancel` call.

## QueryProcessor

`QueryProcessor.cs`

- **One query at a time.** `m_callback`, `m_selectCallback`, `m_openQuery`
  (the Start event's data, reused for a cancel's End) and `Id` are single
  fields, guarded by `m_isOpen`. `Initiate` sets it after the setup check;
  while it's set, another `Initiate` logs a warning and returns without
  touching the UI or the fields. `EndQuery` clears it and both callbacks,
  returning the callback for `Callback` to invoke. Once a query is closed,
  `Callback` and `SelectCallback` ignore calls, so a late or second answer
  from a UI fires nothing.
- **`Cancel`** ends the open query without an answer and raises
  `On Query End` with `m_openQuery`'s data. It's the only way out of a
  query whose UI closed without calling back (the UGUI `QueryUI`s' public
  `Close()`, Dialog's `KillDialog` mid-query, which calls it). Nothing calls
  it automatically: if a query's UI goes away unanswered, every later query
  is refused until someone does.
- **The string-callback overloads** (`Action<string>`) wrap the callback in
  a closure (`ConvertCallback`) that passes `chosenResponse`, so a refused
  call changes nothing. Their optional `selectCallback` passes straight
  through, typed as `Action<QueryEventData>` like the other overloads'.
- **`Id`** is set on every `Initiate`, never cleared. The overloads with no
  `id` parameter, `Alert`'s included, pass `""`.
- **`Callback` and `SelectCallback` are public** because they are what the
  processor hands to the UI as delegates, not because callers should invoke
  them. Both copy the event data and overwrite `queryId` with `Id`: a UI's
  own value for it is ignored. Both also pass `chosenIndex` through
  `ResolveIndex`, below.
- **`ResolveIndex`** keeps a UI's `chosenIndex` when it names a response
  whose text is `chosenResponse`. Otherwise it uses the first response with
  that text, which is what a UI written before 1.0.23 gets, since it leaves
  the index at the struct default, 0. If no response has that text (a
  button label that differs from its response, UI Elements' cancel), an
  index in range is kept and anything else becomes -1. The empty
  `m_openQuery` that `On Query Start` and `Cancel` report has -1.
- **Event order.** `Initiate` calls `ui.Initialize` first, then raises
  `On Query Start` (with an empty `chosenResponse`). `Callback` closes the
  query, raises `On Query End`, then invokes the caller's callback, so a callback
  that starts the next query (Dialog does when a response leads to another
  query line) fires the new `On Query Start` after the old `On Query End`.
- **No processor or no UI** logs "not properly set up" and returns, without
  calling the callback.
- **Resolving the UI** happens on every call: `m_queryUI`'s `IQueryUI` if it
  has one, otherwise the one on the processor's own object. A `Query UI`
  object with no `IQueryUI` falls back silently to the attached one.
- **`Alert`** is `Initiate` with `[confirmText, cancelText]`, or just
  `[confirmText]` when `cancelText` is empty. Its callbacks are all
  `Action<string>` and receive the label text, so a caller tells confirm
  from cancel by comparing strings, and `On Query End` is the only place an
  alert's `chosenIndex` shows.
- **Responses are identified by index** (`chosenIndex`, from 1.0.23), so two
  responses with the same text stay apart. The string-callback overloads
  pass only the text, so for them they don't.

## The UI contract

`IQueryUI.cs`, `DataStructures.cs`

`IQueryUI` has one method, `Initialize(text, description, responses,
initialSelection, callback, selectCallback)`. What an implementation must do:

- Show the query, and call `callback` once with the chosen response in
  `chosenResponse`. Fill in `prompt`, `description`, `responses`,
  `chosenResponse` and `chosenIndex` (the response's index in `responses`);
  the processor adds `queryId` and checks the index (`ResolveIndex`).
- Call `selectCallback` when the highlighted response changes. The processor
  always passes one.
- Close itself. Nothing in the processor hides the UI. A UI, or its caller,
  that closes a query without an answer calls `QueryProcessor.Cancel()`, or
  the processor keeps refusing new queries. The callback may open
  another query (Dialog's does), so an implementation must be ready to be
  initialized again from inside `callback`: Query UGUI closes first, then
  calls back; Dialog UI Toolkit calls back first, then clears its active flag.
- Treat `initialSelection` as the implementation's choice. Query UGUI clamps
  it to the last response and treats a negative value as "highlight
  nothing"; Dialog UI Toolkit ignores it.

`ShowType` (`None`, `Animator`, `SetActive`) and `QueryUIHandler` aren't part
of the contract: `IQueryUI` doesn't use them. They sit in this package so the
UGUI implementations (this package's obsolete one and Query UGUI's) share them.
`QueryEventData` is a struct, so a UI that stores one holds a copy.

## The obsolete QueryUI

`QueryUI.cs`

`Yontalane.Query.QueryUI` is the original UGUI implementation, marked
`[Obsolete]` since the split into Query UGUI (1.0.17). It remains so
existing scenes keep working. Query UGUI's `QueryUI` is nearly a copy of it
that has gained `ChoiceInstantiationData` and `OnOverrideChoiceInstantiation`
for custom buttons; this one has not. Fix bugs in both or neither, and add
features only to Query UGUI.

- **Show and hide** by `ShowType`: `Animator` sets the bool `Query Visible`,
  `SetActive` toggles the root object (and `Start` deactivates it),
  `None` does nothing.
- **Buttons** are instantiated per query from the primary prefab (index 0) or
  the standard one, named by their index, with explicit left/up and
  right/down navigation chained between neighbors. `OnSelectResponse` reads
  the index back out of the button's name with `int.Parse`, so don't rename
  them.
- **Selection callbacks** come from a `SelectableListener` (Core) added to
  each button at runtime, subscribed to `OnChangeSelection`, which fires on
  both selection and hover. `OnSelectResponse` tells them apart by
  `EventSystem.current.alreadySelecting` (true only during a selection
  change): a hover selects the hovered button if it's interactable and not
  already selected, and returns; the selection that follows reports it. So
  hover and the selection Submit uses stay one button, and hovering the
  selected button reports nothing.
- **Highlighting** the initial selection runs twice: immediately, and again
  after `BUTTON_HIGHLIGHT_DELAY` (0.25 s), because an Animator that
  deactivates the buttons can clear the first one. `Close` and the next
  `Initialize` stop the pending second run (`m_delayedHighlight`), so it
  can't highlight a button of a closed or replaced query.
- **`OnClickResponse(Button)`** reports `m_responsesText[index]`, the index
  read from the button's name like `OnSelectResponse`, not the button's label,
  which a prefab may change.
- **`chosenIndex`** comes from the button's name, like the text, for both
  select and click. The public `OnClickResponse(string)` has only text, so it
  passes the first response with that text.
- **`OnClickResponse`** is ignored unless `m_isOn`; it plays the click sound
  (an `AudioSource` parented to `Camera.main`, so a MainCamera must exist),
  closes, then invokes the callback.

## Verifying a change

Query has no automated tests. Its only test scenes are the `QueryDemo`
samples in Query UGUI and Dialog UI Toolkit (`Samples~/QueryDemo`), which
exercise Query through each UI.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`. This compiles Query UGUI, Dialog and
   Dialog UI Toolkit too, which is what catches a broken `IQueryUI` or
   overload.
2. **Before changing a public member**, search `Packages/` for its uses
   ([Who depends on what](#who-depends-on-what)).
3. **Processor logic** (overload routing, which `Id` and callback reach the
   UI, event order) can be checked headless with a temporary editor script
   that adds a `QueryProcessor` and a stub `IQueryUI` to a scratch object,
   calls `Initiate`, then invokes the delegates the stub received. Run it
   through `-executeMethod`, and delete it afterward.
4. **Presentation** (showing, hiding, highlighting, navigation, click sound)
   needs a person in the Editor, playing a scene with a Query UI.
