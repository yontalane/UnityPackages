# Dialog: Architecture

How the Dialog package is built, for anyone changing its code. For what each
type does and how to use it, and for the script formats as users write them,
read [index.md](index.md); this document doesn't repeat it.

Dialog runs branching conversations. An agent loads a script (JSON, a
`DialogDataContainer` asset, a one-line string, or the simple text format)
into a `DialogData` tree of nodes and lines. `DialogProcessor` walks that tree
one line at a time, runs the functional lines itself, and hands each line
meant to be shown to an `IDialogUI` implementation, which lives in another
package. The flow is parse, then process, then present.

What matters most when changing it: a line's *kind* isn't declared anywhere.
`DialogProcessor.RunLine` decides it from which fields are filled, in a fixed
order ([Running a line](#running-a-line)), and the text format exists to fill
those fields. The UI packages implement `IDialogUI` and reach into
`DialogProcessor` ([Who depends on what](#who-depends-on-what)). And the
processor is a recursive, synchronous state machine with one slot of state
for everything.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.dialog`; declares `com.unity.ugui` 2.0.0 (uGUI, which includes TextMeshPro: `UnityEngine.UI`, `TMPro`), `com.yontalane.core` 1.0.49 and `com.yontalane.query` 1.0.23. Two public types need uGUI: `PortraitEvent` holds an `Image`, and `InlineImageReplacementPostProcessingInfo` holds a `TMP_Text` and an `Image`; so does the obsolete `DialogUI`. Core is used only by the obsolete `DialogUI` (`Singleton<T>`, `Utility.RefreshLayoutGroupsImmediateAndRecursive`, the `Highlight` extension); nothing else in Dialog touches it |
| Runtime assembly | `Yontalane.Dialog.Runtime` (`Runtime/`), namespace `Yontalane.Dialog`, references Core's and Query's runtime assemblies and TextMeshPro, all platforms. `AssemblyInfo.cs` grants `InternalsVisibleTo` to `Yontalane.DialogUGUI.Runtime` and `Yontalane.DialogUIElements.Runtime` |
| Editor assembly | `Yontalane.Dialog.Editor` (`Editor/`), namespace `YontalaneEditor.Dialog`, references the runtime assembly, Editor only |
| Unity | 6000.0 or later |

**Conventions** shared by the files: components carry
`[AddComponentMenu("Yontalane/Dialog/<Name>")]`; serialized fields are
private, `m_`-prefixed, with a `[Tooltip]`; static fields are `s_`-prefixed.
The data classes (`DialogData`, `NodeData`, `LineData` and their parts) use
public camelCase fields instead, because those names are the JSON format.

## Who depends on what

Two packages build on Dialog. A change to any of these must keep them
compiling and behaving:

| Dialog member | Used by |
|---|---|
| `IDialogUI`, `LineData`, `ResponseData` | Dialog UGUI's and Dialog UI Toolkit's `DialogUI` implement the interface ([The UI contract](#the-ui-contract)) |
| `DialogProcessor.IsPaused` (internal) | Both UIs' `IsPaused` properties forward to it, through `InternalsVisibleTo`. Renaming either assembly breaks this |
| `DialogProcessor.Instance.DialogAgent`, `IDialogAgent` | Both UIs pass the current agent to their portrait, sound and voice events |
| `DialogProcessor.GetSpeakerType`, `SpeakerType`, `ColorSet`, `PortraitEvent` | Both UIs, for speaker coloring and portrait events |
| `DialogProcessor.Instance.GetInlineImageInfo`, `InlineImageReplacementInfo`, `InlineImageReplacementPostProcessingInfo` | Dialog UGUI only. Dialog UI Toolkit has no inline images |
| `DialogProcessor.Instance.KillDialog` | Dialog UI Toolkit's close button |
| `DialogAgent` (subclassed, overriding `DialogFunction` and `GetKeyword`), `IDialogResponder`, `DialogProcessor.IsActive`, `DialogProcessor.PlayerName` | Both packages' `DialogDemo` samples. The sample `GameManager` checks `IsActive` before starting a conversation |

Dialog calls out to one package: `Query.QueryProcessor.InitiateWithDescription`
for query lines, and it matches the chosen response *text* back to a response
([Queries](#queries)).

Both UI packages pin Dialog `1.0.110`. Every version is `1.0.x`, so nothing
signals a breaking change: treat every public member, and the internal
`IsPaused`, as API. Repeat the search for a member's uses across `Packages/`
before changing it.

## How it fits together

1. **Load.** A caller calls `InitiateDialog` (or `InitiateDialogAt`) on a
   `DialogAgent` (a component) or a `ScriptableDialogAgent` (an asset). If
   the agent has no data yet, it builds a `DialogData` from its input type.
   For the text format, `TextDataConverter.Convert` parses the `TextAsset`.
2. **Start.** The agent calls the internal static
   `DialogProcessor.InitiateDialog(agent, onExit)`. The processor (found with
   `FindAnyObjectByType` and cached in a static) picks the start node, adds 1
   to the agent's dialog count, raises the start events, and calls `RunLine`.
3. **Run.** `RunLine` looks at the current `LineData`. Functional lines
   (set a variable, call a function, test a condition, jump) are handled on
   the spot and advance straight to the next line by calling `AdvanceLine`,
   which calls `RunLine` again. A line with text goes to
   `IDialogUI.Initiate(line, AdvanceLine, ReplaceInlineText)`, and the
   processor stops there. A query line goes to Query, and the processor stops
   there too.
4. **Present.** The UI shows the line, resolving `<<keywords>>` through the
   `ReplaceInlineText` delegate. When the player continues, it calls the
   `AdvanceLine` delegate with the chosen response's link, or `null`.
5. **Advance.** `AdvanceLine(link)` moves to the linked node, or the current
   line's own link, or the next line, then calls `RunLine`. Steps 3 to 5
   repeat.
6. **Exit.** Running off the end of a node, or `KillDialog`, calls
   `ExitDialog`, which closes the UI and invokes the exit events and the
   caller's callback.

Everything from step 2 until the processor stops at a displayed line or a
query is one synchronous call chain.

## Agents and loading

`DialogAgent.cs`, `ScriptableDialogAgent.cs`, `DialogDataContainer.cs`,
`IDialogAgent.cs`, `IDialogResponder.cs`, `DataStructures.cs`

- **The two agents are copies.** `ScriptableDialogAgent` repeats
  `DialogAgent` line for line, with a backing field for `enabled` (a
  component has its own) and a private `Data` setter. Within each class,
  `InitiateDialog` and `InitiateDialogAt` repeat the same loading `switch`,
  so the loading code exists four times. Change all four.
- **Data loads lazily and stays.** `Data` is built on the first
  `InitiateDialog` and reused while it's non-null and not "empty" (no
  `start`, `windowType`, `data` or nodes). The setters (`SetTextData`,
  `SetStaticText`, `TextData`, `StaticText`) and `ClearData` null it to force
  a reload. Inspector edits after the first conversation don't apply until
  then.
- **Per input type:** `Data` takes the container's `DialogData` object
  itself, not a copy. `Json` parses with `JsonUtility` on each load. `String`
  builds a one-node, one-line script, and its speaker is the `speaker`
  argument of the call that loaded it, so later calls' speakers are ignored.
  `TextData` goes through the converter, which caches
  ([The text format](#the-text-format)).
- **`ID` is the dialog-count key** in `DataStorage`: the object's `name` for
  every input type but `String`, whose agents all share `"Static Dialog"`
  (`DialogAgent.STATIC_ID`). Counts live in the same store as script
  variables, so a variable with an agent's name is its count, and two
  agents with the same object name share one.
- **`DialogDataContainer` derives from `ScriptableDialogAgent`**, so a data
  asset is also a full agent with its own unused input fields.
- **`enabled`** is set to `false` by the built-in `DisableDialog` function,
  but nothing in Dialog reads it: `InitiateDialog` runs regardless. A game
  that honors it checks it before calling.
- **The line builder** (`m_lineBuilder`, a `LineBuilder` UnityEvent) is
  invoked synchronously; a listener reports success by calling the
  `Action<bool>` it's given before returning.
- **`DialogFunction` and `GetKeyword` are virtual** on both agents; that's
  how a game adds per-NPC functions and keywords (the samples' `NPC`).
  `GetInlineImageInfo` and `GetLineDataBuilderResult` aren't.

## The data model

`DialogData.cs`

`DialogData` holds `start` and `nodes`; `NodeData` holds `name`, `level` and `lines`;
`LineData` holds everything else. The field names are the JSON format and the
serialized form of `DialogDataContainer` assets, so renaming one breaks every
script and asset.

- **A `LineData` is a bag of optional fields**, not a typed record. One line
  can set a variable, call a function and show text all at once (in JSON).
  Which of its fields take effect, and which are ignored, is decided by
  `RunLine`'s order.
- **`DialogData.windowType`, `DialogData.data`, `NodeData.data` and
  `LineData.data`** are never read by Dialog. They're for game code (and
  the agents' "empty" check).
- **`LineData.GetClone()` is shallow**: `responses`, `setVar` and `query`
  are shared with the original.
- **The UI receives the live `LineData`** from the tree, not a copy, and all
  three UI implementations write `line.portrait` back after keyword
  replacement. A `<<keyword>>` in a portrait is replaced in the data the
  first time the line is shown.
- **`NodeData.level`** is the number of `#` before the name in the text
  format. A JSON node or an older serialized asset without it reads as 0,
  so code reads the `Level` property, which treats anything below 1 as 1.
- **Nodes are found by address** (`DialogProcessor.TryGetNode`): a name,
  case-sensitive, with optional leading `#` that give the level. With
  `#`s, only a node at that level matches. Without, a level-1 node wins,
  else the lowest-level node by that name; within a level the first in the
  file wins. Duplicates are not detected. `GetNodeAddress(name, level)`
  builds an address, which is how the level overloads reach the string
  ones. A node whose own name starts with `#` (possible only in JSON) can't
  be addressed.

## The text format

`TextDataConverter.cs`

The converter is an internal static class with static parse buffers, called
only by the agents. Users' view of the syntax is in index.md; this is how the
parser reads it.

**Pipeline.** `Convert(asset, start)`:

1. Returns a cached result if this `TextAsset` was converted before (below).
2. Splits the text on `\n`.
3. **Joins continuation lines:** any line whose trimmed text starts with `--`
   is appended (minus the `--`) to the raw line before it, scanning from the
   bottom. This runs before anything else, so it also joins onto comments
   and onto whatever line came before.
4. Reads each trimmed, non-blank line and appends `LineData` to the current
   node. In order: a `/` comment is skipped; `==>` sets the script's start
   (only before the first node; after it, the line warns); a leading `\`
   is removed and marks the line **escaped**; an unescaped `#` opens a node
   whose level is the count of leading `#`s;
   any other line before the first node warns. Then an unescaped line is
   tested against the keywords in the table below, **first match wins**;
   failing those, it's a response if it starts with `-` and contains `=>`,
   else a spoken line if it contains `:`, else it warns. An escaped line
   skips the keyword and response tests and goes straight to the
   spoken-line parse.

| Line starts with (case-insensitive) | Produces |
|---|---|
| `=>` | A line with only `link` |
| `COUNT`, optional whitespace, then `<`, `>`, `=` or `!` | Three lines: `ifDialogCount` (spaces removed, e.g. `>3`), `link`, `endIf` |
| `SET COUNT`, `SETCOUNT`, not followed by a letter | `setDialogCount` (`=` and `:` stripped) |
| `ADD COUNT`, `ADDCOUNT`, not followed by a letter | `addDialogCount` (same) |
| `SET:` | `setVar`, if the rest splits on `=` into exactly two parts |
| `IF FUNCTION:`, `IF FUNC:`, `IFF:` | Three lines: `ifFunction` as `FUNC::PARAM=RESULT`, `link`, `endIf`. The result is after the *last* `=`; the parameter is everything after the first comma |
| `IF:` | Three lines: `ifVar` as `VAR=VALUE`, `link`, `endIf`. The condition must contain exactly one `=` |
| `DO:`, `!:` | `callFunction` as `FUNC::PARAM`, split at the *first* comma |
| `LINE:` | `lineBuilderFunction` |
| `?:`, or `?` on a line containing `&&` | `query` ([below](#queries-in-the-text-format)) |
| `EXIT` (the whole line) | A line with only `exit` |

**What follows from the order:**

- **Keywords are matched by their shape, so most speaker names pass.**
  `Countess: Hi`, `Count: Hi`, `Setcounter: Hi` and `???: Who's there?` are
  spoken lines. Keywords that are exactly a word and a colon (`DO:`,
  `LINE:`, `SET:`, `IF:`, `IFF:`, `?:`, …) stay reserved: `Do: Re` is a
  function call, and `\Do: Re` is a spoken line with speaker `Do`. The
  anchors design must not give a leading `\` another meaning.
- **A response may contain a colon** (`- Note: yes => X`): the response
  test comes before the spoken-line test.
- **`#` opens a node only at the start of a line.** The leading `#`s are
  the level and the trimmed rest is the name, so `##Foo` and `## Foo` are
  `Foo` at level 2. A heading with no name still makes a node named `""`.
- **Links keep their `#`s** (`FormatLink` only trims), and the processor
  resolves them when it follows one, so text and JSON links obey the same
  rules. This covers `=>`, responses, `IF`-style lines, query responses and
  `==>`.
- **Every `IF`-style line is a jump**, expanded to if/link/endIf, so the
  text format can't express a block of lines under a condition, `elseIf`, or
  a condition and text on the same line. JSON can.
- **Every dropped line logs a warning** (`WarnDropped`), with the asset as
  its context and the line's number in the file: a keyword line not in its
  form (a `SET:` without one `=`, an `IF:` without `=>`, a query missing a
  `=>` on any response, an empty `=>`), a response with no line before it in
  its node, a line before the first node, `==>` after it, and a line that's
  none of the above. Line numbers survive `--` joins: `s_lineNumbers` is kept
  in step with the lines, and a joined line reports its first line.
  `SET COUNT`/`ADD COUNT` and `DO:`/`LINE:` never fail.

### Spoken lines

Everything before the first `:` is the speaker part; everything after it,
trimmed, is the text. `|:` in the text becomes a newline, and empty text
becomes a single space, so the line still counts as a displayed line. In the
speaker part, the *last* `[...]` holds display data: `[]` sets the portrait
to the speaker name; a single value without `=` is the portrait; otherwise
it's comma-separated `key = value` pairs with case-insensitive keys
`Portrait`, `Sound`, `Voice`, `Typing` and `Typing Loop` (or `TypingLoop`).
Unknown keys are ignored.

### Responses

A `- TEXT => NODE` line attaches to the most recent `LineData`, whatever its
kind, splitting at the first `=>`. Any new line resets the list, so
responses must directly follow their line (blank lines and comments are
fine).

### Queries in the text format

`?: [SETTINGS] TEXT || DESCRIPTION && RESPONSE => NODE && …`. Splits on `&&`
(at least one response required), then `||` for the description, then pulls
the last `[...]` out of the prompt as settings: comma-separated
`key = value`, where any key containing `select` sets `initialSelection` to an
integer, or to a random index for `?`. The prompt isn't re-trimmed after the
settings are removed, so it keeps the space that followed them. Response
links keep their `#`s, as other links do.

### The cache

`s_conversions` maps each `TextAsset` to its first result and is never
cleared. The cached result holds the script's own start (its `==>`, or
empty). Every call, the first included, returns a new `DialogData` that
**shares the cached nodes and lines** and takes the caller's `start` when
it's non-empty, otherwise the script's. So agents that share a script share its
line objects (and any portrait the UI rewrote), a random `[select = ?]` is
rolled once per asset per session, and editing a script during Play mode
changes nothing until the domain reloads.

## DialogProcessor

`DialogProcessor.cs`

A `MonoBehaviour` and an `IDialogResponder`, not a Core `Singleton`:
`Instance` is found lazily with `FindAnyObjectByType` and cached in a static.
It has `[DisallowMultipleComponent]` but nothing stops a second processor
elsewhere in the scene.

**State** is one slot of everything: the current agent, node, line index,
exit callback, pending built line (`m_tempLineData`) and pending resume
action. `m_nodeHistory` lists every node entered (below), is cleared when
a conversation starts, and outlives its exit: `TryGetCurrentNode` reads it
from the end.

**Entering a node.** Every way into a node (both starts, both
`TrySetDialogState` paths, both links in `AdvanceLine`) goes through
`EnterNode`, which appends the node to the history and, while the node has
no lines, moves to the next node in `nodes` and appends that too, starting
at line 0. The line index is clamped to the node it lands on. An empty
node at the end of `nodes` stays current, and `RunLine` exits.
`SkipEmptyNodes` makes the same walk without side effects, so
`InitiateDialogAt` and `TrySetDialogState` can refuse a node that only
leads to empty ones before anything changes.

### Starting

- **`InitiateDialog`** starts at the node named by `Data.start`, or the first
  node if that isn't found. With no nodes it does nothing, and no exit
  events fire. It doesn't check whether a conversation is already running:
  a second call replaces the first, whose exit callback never fires.
- **Order:** add 1 to the dialog count, set agent and node, invoke the
  `Initiate Dialog` UnityEvent, then the `OnInitiateDialog` delegate, *then*
  set `IsActive`, stop the previous exit's delayed `IsActive` reset
  ([Exiting](#exiting)), store the exit callback, then `RunLine`. Start
  listeners see `IsActive == false`. The callback is stored before the first
  line runs, so a conversation that exits at once still invokes it.
  The count is incremented before the first line runs, so a script's
  `COUNT` test sees 1 during the first conversation.
- **`InitiateDialogAt(agent, node, line)`** falls back to the start node, or
  the first node, when the named node is missing or neither it nor a node
  after it has lines (with a warning). The agents' level overloads build
  the address and call the string ones. The line index is clamped to the node's lines, and an agent
  with no nodes does nothing.
- **`TrySetDialogState` / `SetDialogState`** jump an *active* conversation to
  a node and line: they clamp the index and call `RunLine` immediately.
  `TryJumpToNode` is the same at line 0. The `NodeData` and `DialogState`
  overloads address the node by name and level; the line-only overload
  stays in the current node object, so a same-named node at another level
  can't capture it. They
  don't tell the UI to stop the current line or close an open query; a
  query answered afterward advances from whatever line is then current.
- **`TryGetDialogState`** with `textLineOnly` (the default) reports the most
  recent line at or before the current one that has text. Its `level` is
  the current node's; a `DialogState` built before the field existed has
  level 0, which `TrySetDialogState(state)` treats as a bare name.
- **`TryGetCurrentNode`** reads `m_nodeHistory`, active or not: the last
  entry, or the last entry at the given level. It needs only the
  processor, so it answers after the conversation exits.

### Running a line

`RunLine` handles the current line in this order. The first matching step
decides the line's kind; later fields on that line are ignored.

| # | Condition | Action |
|---|---|---|
| 1 | Paused | Store `RunLine` as the pending resume; stop |
| 2 | A built line is pending | Show it ([Line builders](#line-builders)); stop |
| 3 | Index outside the node | `ExitDialog` |
| 4 | Always | Side effects, in order: `setVar`, `setDialogCount`, `addDialogCount`, `callFunction` |
| 5 | `lineBuilderFunction` handled | Advance, then show the built line |
| 6 | `ifVar` set | True: advance. False: skip ([Conditionals](#conditionals)) |
| 7 | `ifFunction` set | Same |
| 8 | `query` has text and responses | Open the query; stop |
| 9 | `ifDialogCount` set | Same as 6 (an unparsable one is false) |
| 10 | `elseIf` | Skip to the next `elseIf` or `endIf`, then past it |
| 11 | `endIf` | Advance |
| 12 | No speaker and no text | Advance (this is where pure link lines jump) |
| 13 | `exit` | `ExitDialog` |
| 14 | Otherwise | Show: `IDialogUI.Initiate`, then the `Initiate Line` UnityEvent |

- **Side effects run on every line**, including if-lines and lines shown to
  the player, before the line's kind is decided.
- **The `exit` step comes before the empty-line step**, so a line with
  `exit` and nothing else exits.
- **A displayed line's text is never shown if the line is also an if-line
  or a query**: steps 6–9 return first.
- **Recursion.** Every functional line calls `AdvanceLine`, which calls
  `RunLine`, so a run of functional lines nests that deep on the stack, and
  a cycle of nodes with no displayed line or query (`#A` holding only
  `=> A`) recurses until the stack overflows.

### Advancing and links

`AdvanceLine(link)`: if `link` names a node, enter it at line 0; else if the
current line's own `link` names a node, enter that; else go to the next line.
Then `RunLine`.

- **Unknown link names fall through silently** to the next line, so a typo
  in a link continues the current node instead of failing.
- **A line's own `link` is followed whenever it advances**, which is why an
  if-line with a `link` (JSON) jumps when true, and why a displayed line's
  `link` applies after it's shown unless a response's link is passed.
- `AdvanceLine` checks the line index before reading the current line's link, so a line builder on a node's last line advances past the end and `RunLine` exits.

### Conditionals

`ifVar`, `ifFunction` and `ifDialogCount` lines share one scheme: **true**
advances to the next line (or follows the if-line's own `link`); **false**
calls `PassOverIf`, which skips forward to the next `elseIf` or `endIf` line
and advances past it. Reaching an `elseIf` from a true branch skips forward
the same way.

- **`elseIf` is a bare "else"**: it holds no condition. An else-if is an
  `elseIf` line followed by another if-line.
- **No nesting.** `PassOverIf` stops at the first `elseIf` or `endIf`,
  whatever if-line it belongs to.
- **A false if-line with no `elseIf` or `endIf` after it** skips to the end
  of the node, which ends the conversation.
- **`ifVar`** is `KEY=VALUE`, split on `=` (exactly two parts, not
  trimmed), compared exactly with the stored string. A missing variable is
  false.
- **`ifFunction`** accepts `NAME::PARAM=RESULT`, `NAME::PARAM`, `NAME=RESULT`
  or `NAME`, splitting the result at the last `=`. Parameter and result go
  through keyword replacement; the result and the function's return are
  lowercased and compared. With no `=RESULT`, the test is true only when the
  function returns `null` or empty. The first handler that returns `true`
  decides it ([Responders](#responders-functions-and-keywords)); if none
  does, the test is false.
- **`ifDialogCount`** is an operator (`<`, `<=`, `>`, `>=`, `=`, `==` or
  `!=`) and an integer, compared with the current agent's dialog count. A
  value that doesn't parse is a false test with a warning: step 9 still
  matches, so a text-format `COUNT` line's jump doesn't run.

### Responders, functions and keywords

The processor gathers responders once, in `Start`: every component
implementing `IDialogResponder` on the GameObjects in its `Responders` list.
Responders added later, or on other objects, are never consulted. The
current agent is consulted separately, whether or not it's in the list.

| Call | Who is asked | Rule |
|---|---|---|
| `callFunction` | Processor, agent, every listed responder except the current agent | Broadcast: all are called, return values ignored |
| `ifFunction` | Processor, agent, every listed responder | First to return `true` decides |
| `lineBuilderFunction` | Processor (always `false`), agent, listed responders except the agent | First to return `true` wins |
| `<<keyword>>` | Processor, agent, listed responders | First to return `true` wins |
| Inline images | Agent, then listed responders except the agent | All contribute |

- **Built-in functions** in the processor's `DialogFunction`: `DisableDialog`,
  and the `Math*` and `Compare*` families, which go to `DialogMath`
  ([DataStorage and DialogMath](#datastorage-and-dialogmath)). They're still
  broadcast to the agent and responders after the processor runs them.
- **Built-in keywords:** `player` (only when `PlayerName` is set), `self`
  (the agent's `DisplayName`), then **every `DataStorage` key**, so any
  script variable or dialog count prints with `<<name>>`.
- **`ReplaceInlineText`** repeatedly takes the first `<<` and the first
  `>>`. An unresolved keyword loses its brackets and keeps its name. It
  rescans from the start after each replacement, so a value containing
  `<<…>>` is expanded too, and a value that expands to itself loops forever.
  It stops when the first `>>` comes before the first `<<`. It reads
  `DialogAgent`, so resolving a keyword after the conversation exits
  throws.
- **`GetSpeakerType`** is a case-sensitive substring test: a speaker
  containing `player` is `Player`, else containing `self` is `Self`.

### Line builders

A line with `lineBuilderFunction` replaces **the line after it**. `RunLine`
clones the builder line (with the builder name cleared) and offers the clone
to the handlers. If one returns `true`, the processor advances (to the next
line, or the builder line's own `link`) and `RunLine` shows the built clone
*instead of* that line. When the built line completes, `AdvanceLine` moves on
from the line it replaced, so the replaced line is skipped entirely: its text,
its side effects and its kind, though its own `link` still applies. If no
handler returns `true`, the builder line is an empty line and the next line
runs as written, so the next line is the builder's fallback.

The handler gets the clone of the builder line, not the line it replaces.

### Queries

`CheckQuery` replaces keywords in the prompt, description and response texts
and calls `QueryProcessor.InitiateWithDescription` with the script's
`initialSelection`, passing an empty `id` and a `QueryEventData` callback.
The dialog UI isn't told; what stays on screen is up to it. The responses go
to Query in the script's order, so `OnQueryResponse` takes the
`QueryEventData`'s `chosenIndex` (Query 1.0.23) straight into the line's
`responses` and calls `AdvanceLine` with that response's link. Two responses
with the same text each keep their own link, and keywords that resolve
differently by answer time don't matter. An index out of range (-1: no
response matched, such as UI Elements' cancel) does nothing, as an
unmatched text did before. Query runs the callback synchronously, so a
response that leads straight to another query opens it from inside the first
query's callback (Query closes a query before its callback, so the next one
isn't refused).

Query refuses a query while another is open, so `m_isQueryOpen` records
whether Query accepted this processor's query (`IsOpen` was false just
before the call). `OnQueryResponse` clears it. `ExitDialog` calls
`QueryProcessor.Cancel()` while it's set, so a conversation killed mid-query
doesn't leave Query refusing every later query; `CheckQuery` does the same
for a query a restarted conversation left open. Cancel ends the query in
Query only: the query's window stays on screen if the UI doesn't close it,
and an answer from it is ignored. A query line reached while someone else's
query is open is refused, and the conversation waits on a query that never
opened.

### Pausing

`IsPaused` is an internal static, set by the UIs' public `IsPaused`. While
it's set, `RunLine`, `InitiateDialog` and `InitiateDialogAt` store themselves
in the single `m_pendingResume` slot and return; clearing `IsPaused` runs
that action. The last deferred call wins. `AdvanceLine` isn't deferred, so
the line index moves before `RunLine` defers. Pausing the typing effect is
the UI's job. Being static, the pause survives scene loads.

### Exiting

`ExitDialog` (also `KillDialog`) cancels its open query, if any
([Queries](#queries)), clears the agent and node, closes the UI,
then invokes the `Exit Dialog` UnityEvent, the `OnExitDialog` delegate and the
caller's callback, in that order. The callback is taken and cleared first, so
it runs once, and a conversation that the exit events or the callback start
keeps its own. `KillDialog` does nothing when no agent is set, so with no
conversation running it neither closes the UI nor fires anything.
`IsActive` stays true for 0.15 s of real time afterward: a coroutine
(`m_delayedExit`), started only when the processor's GameObject is active,
clears it ("to ensure the dialog UI is closed", per its comment). Starting a
conversation stops it, so chaining a conversation from an exit callback
keeps `IsActive` true.

## DataStorage and DialogMath

`DataStorage.cs`, `DialogMath.cs`

**`DataStorage`** is a public static list of string key/value pairs, shared by
every agent and conversation, never cleared by Dialog, and so kept across
scene loads. It holds script variables, `Math` results and dialog counts
together. Lookups are linear and return the first match; `Add` doesn't check
for an existing key (only `SetValue` does), and `ImportFromText` uses `Add`,
so repeated keys there produce duplicates. `ImportFromJson` replaces the
whole store. `ExportToText` writes `delimiterA` between a key and its value.

**`DialogMath`** is internal extension methods on `string`, called only by
the processor's built-in functions.

- **Assignment** (`Math`, `MathInt`): tries compound forms first (`+=`, `-=`,
  `/=`, `*=`, `%=`, `^=`; the left side must already be a stored number),
  then `TARGET = A op B` with `+ - / * % ^`, creating `TARGET` if needed.
  Results are written back to `DataStorage` as strings.
- **Comparison** (`Compare`, `CompareInt`): operators tried in the order
  `==`, `<=`, `>=`, `!=`, `<>`, `=`, `<`, `>`. Equality uses
  `Mathf.Approximately`.
- **Operands** are a stored variable if one by that name parses as a number,
  otherwise a literal. The operator is found with `IndexOf` and must not be
  the first character, and only the first two pieces of a split are used:
  `A + B + C` computes `A + B`, and subtraction with a negative literal
  (`-3 - B`, `B - -3`) fails.
- **The `Int` variants** round both operands and the result.
- **Parsing and formatting use the invariant culture** (`NumberStyles.Float`,
  `CultureInfo.InvariantCulture`), so `1.5` in a script or in `DataStorage`
  reads the same on every system. The processor's `Math` function formats
  its result the same way.

## The UI contract

`IDialogUI.cs`

`IDialogUI` has `IsPaused`, `Initiate(line, lineCompleteCallback,
replaceInlineText)` and `Close()`. The processor finds the implementation on
its `Dialog UI` object, falling back to its own object; with neither, it logs
an error at each line and the conversation stalls. What an implementation
must do:

- **Show the line and call `lineCompleteCallback` exactly once** when the
  player continues: with the chosen `ResponseData.link`, or `null` when there
  are no responses. The callback runs the next line synchronously, so
  `Initiate` (or `Close`) can be re-entered from inside it.
- **Resolve keywords itself**, through `replaceInlineText`, for whatever it
  displays. The processor passes raw `LineData`.
- **Forward `IsPaused`** to `DialogProcessor.IsPaused` (all three do), and
  pause its own typing.
- **Not** handle queries: those go to Query's UI.

Where the existing implementations differ, from reading them:

- **Dialog UGUI** and the obsolete `DialogUI` here are near copies; Dialog
  UGUI has since gained a few options, such as a response-click event. Both find the
  chosen response by its button's sibling index and lay out inline images
  from `DialogProcessor.Instance.GetInlineImageInfo`.
- **Dialog UI Toolkit** finds the response by the index its pane reports,
  has no inline images, and its close button calls `KillDialog`.
- **All three** replace keywords in speaker, text, portrait and response
  texts, and write the replaced portrait back into the `LineData`
  ([The data model](#the-data-model)).

## The obsolete DialogUI

`DialogUI.cs`

`Yontalane.Dialog.DialogUI` is the original UGUI implementation (about 1,200
lines), marked `[Obsolete]` since its move to Dialog UGUI, and kept so
existing scenes work. Fix bugs in both or neither, and add features only to
Dialog UGUI. Its skip and continue buttons must be different buttons (`Start`
warns if they're the same), and pausing it twice keeps the buttons' original
`interactable` values. Auto Continue runs once per line that plays a sound or
voice clip (`StartAutoContinue`): it waits until the text has finished, the
clip has stopped and dialog is unpaused, whichever comes last, then
continues (a line with responses still waits for a choice); a new line or `Close` stops it, so it can't continue a later
line; a skip restarts a running one after `StopAllCoroutines`, so it still waits for the clip. A new line detaches the previous line's response buttons before
destroying them (`Destroy` is deferred), so `EndLine`, with typing off,
counts and highlights only the new line's buttons, and a button's sibling
index is its response index. Skip does nothing once the line has ended
(`m_writingInProgress` is false), so the line's end events run once. Inline
images: `WriteOut` makes the line text's images after its first frame
(`m_textImagesCreated`), and `EndLine` makes them when it hasn't (typing off,
or a skip before then), plus the speaker field's, which only `EndLine` makes;
so a separate speaker field's images appear when the line ends, not as it
types. It's the only reason Dialog needs Core and most of the reason it
needs uGUI and TextMeshPro; removing it would leave the two public types that
name `Image` and `TMP_Text` (see [At a glance](#at-a-glance)).

## Editor

`Editor/DialogAgentEditor.cs`, `Editor/ScriptableDialogAgentEditor.cs`

Two identical inspectors, differing only in target type, that show the input
field matching the agent's input type. They switch on `enumValueIndex`
(0 `Data`, 1 `Json`, 2 `String`, anything else `TextData`), not the enum's
value (`TextData` is 40), so a new `DialogAgentInputType` value lands in the
`TextData` branch unless the switch changes too. `OnInspectorGUI` calls
`ApplyModifiedProperties` but never `serializedObject.Update()` first.

## Known issues

Found while writing this document and not yet fixed. Remove an entry in the
release that fixes it. Those marked *probed* were reproduced with a
temporary editor script; the rest are from reading the code.

## Verifying a change

Dialog has no automated tests. Its test scenes are the `DialogDemo` samples
in Dialog UGUI and Dialog UI Toolkit (`Samples~/DialogDemo`); Dialog UI
Toolkit's uses a text-format script (`Data/SampleDialog.txt`).

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`. This compiles both UI packages too,
   which catches a broken `IDialogUI` or a renamed internal.
2. **Before changing a public member**, search `Packages/` for its uses
   ([Who depends on what](#who-depends-on-what)).
3. **The parser and the processor can be checked headless.** A temporary
   editor script run through `-executeMethod` can call the internal
   `TextDataConverter.Convert(TextAsset, string)` by reflection on a
   `new TextAsset(text)` and dump the resulting lines. For flow, put a
   `DialogProcessor` and a stub `IDialogUI` (one that records each line and
   keeps the callback) on a scratch object, give a `DialogAgent` a script,
   call `InitiateDialog`, then invoke the recorded callback repeatedly and
   compare the lines shown. The stub must live in a runtime (non-Editor)
   folder, or `AddComponent` can't attach it. Query lines need a
   `QueryProcessor` and a stub `IQueryUI` as well. Delete the scripts
   afterward and recompile.
4. **Presentation** (typing, portraits, sounds, inline images, pausing,
   response buttons) needs a person in the Editor, playing a `DialogDemo`
   sample.
