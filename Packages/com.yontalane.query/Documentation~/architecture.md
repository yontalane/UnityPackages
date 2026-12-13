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
| Package | `com.yontalane.query`; declares `com.yontalane.core` 1.0.44 and `com.unity.inputsystem` 1.14.1 |
| Runtime assembly | `Yontalane.Query.Runtime` (`Runtime/`), namespace `Yontalane.Query`, references Core's runtime assembly, TextMeshPro and Input System, all platforms. There is no Editor assembly |
| Unity | 6000.0 or later |

**Implicit and unused dependencies.** The asmdef references Input System, but
no file uses it. uGUI and TextMeshPro (`UnityEngine.UI`, `TMPro`), which the
obsolete `QueryUI` uses, are referenced by the asmdef but not declared in
`package.json`, so a project without them fails to compile Query. Removing
the obsolete `QueryUI` would end the need for uGUI and TextMeshPro here.

**Conventions** shared by the files: components carry
`[AddComponentMenu("Yontalane/Query/<Name>")]` and `[DisallowMultipleComponent]`;
serialized fields are private, `m_`-prefixed, with a `[Tooltip]`.

## Who depends on what

Three other packages use Query's public types. A change to any of them must
keep these compiling and behaving:

| Query type | Used by |
|---|---|
| `QueryProcessor.InitiateWithDescription(text, description, responses, initialSelection, Action<string>)` | Dialog (`DialogProcessor.CheckQuery`): the one call site outside the UI packages. It matches the chosen text back to a response, so the string callback must receive `chosenResponse` exactly as passed in |
| `IQueryUI`, `QueryEventData` | Query UGUI (`Yontalane.QueryUGUI.QueryUI`) and Dialog UI Toolkit (`Yontalane.DialogUIElements`' `QueryUI`) implement them |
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
   overload, which resolves the UI, stores the callbacks and calls
   `IQueryUI.Initialize`.
3. The UI builds and shows itself. When the player highlights or chooses a
   response, it calls back into the processor (through delegates the
   processor passed to `Initialize`), not to the caller.
4. `QueryProcessor.Callback` or `SelectCallback` rebuilds the event data with
   the active `Id`, invokes the caller's callback, then raises the matching
   Inspector event.

The processor never shows or hides anything and never learns that a query
is over except through the `Callback` its UI calls.

## QueryProcessor

`QueryProcessor.cs`

- **One slot of state.** `m_callback`, `m_selectCallback`, `m_stringCallback`
  and `Id` are single fields. A second `Initiate` before the first is
  answered replaces the first query's callbacks, which never fire, and the UI
  rebuilds itself over the first query. There's no queue and no cancel.
- **The string-callback overloads** (`Action<string>`) store the callback in
  `m_stringCallback` and pass the static `CallbackConverter` as the real
  callback. `CallbackConverter` reads `Instance.m_stringCallback` when the
  player answers, so it uses whichever string callback was set last. These
  overloads can't carry a `selectCallback`; they also clear the previous one.
- **`Id`** is set on every `Initiate`, never cleared. The overloads with no
  `id` parameter pass the current `Id` along, so they inherit the previous
  query's ID, or `""` if none has run. `Alert` without an ID does the same.
- **`Callback` and `SelectCallback` are public** because they are what the
  processor hands to the UI as delegates, not because callers should invoke
  them. Both copy the event data and overwrite `queryId` with `Id`: a UI's
  own value for it is ignored.
- **Event order.** `Initiate` calls `ui.Initialize` first, then raises
  `On Query Start` (with an empty `chosenResponse`). `Callback` invokes the
  caller's callback first, then `On Query End`. If the callback starts the
  next query (Dialog does when a response leads to another query line), the
  new query's `On Query Start` fires before the old one's `On Query End`.
- **Resolving the UI** happens on every call: `m_queryUI`'s `IQueryUI` if it
  has one, otherwise the one on the processor's own object. A `Query UI`
  object with no `IQueryUI` falls back silently to the attached one.
- **`Alert`** is `Initiate` with `[confirmText, cancelText]`, or just
  `[confirmText]` when `cancelText` is empty. The callback receives the
  label text, not an index, so a caller tells confirm from cancel by
  comparing strings.
- **Responses are identified by text, not index.** `QueryEventData` carries
  `chosenResponse` and the full `responses` array but no index. Two responses
  with the same text are indistinguishable, and Dialog's matching takes the
  first.

## The UI contract

`IQueryUI.cs`, `DataStructures.cs`

`IQueryUI` has one method, `Initialize(text, description, responses,
initialSelection, callback, selectCallback)`. What an implementation must do:

- Show the query, and call `callback` once with the chosen response in
  `chosenResponse`. Fill in `prompt`, `description`, `responses` and
  `chosenResponse`; the processor adds `queryId`.
- Call `selectCallback` when the highlighted response changes. The processor
  always passes one.
- Close itself. Nothing in the processor hides the UI. The callback may open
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
  deactivates the buttons can clear the first one.
- **`OnClickResponse`** is ignored unless `m_isOn`; it plays the click sound
  (an `AudioSource` parented to `Camera.main`, so a MainCamera must exist),
  closes, then invokes the callback.

## Known issues

Found while writing this document and not yet fixed. Remove an entry in the
release that fixes it.

- **A scene with no `QueryProcessor` throws `NullReferenceException`**
  instead of logging the intended error. `Initiate` reads `Instance.m_queryUI`
  on its first line, before the `processor == null || ui == null` check that
  would log "not properly set up", and the `Action<string>` overloads write
  `Instance.m_stringCallback` before calling it.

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
