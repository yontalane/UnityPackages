# Query

A modal query/input-box system. It displays a prompt (and, optionally, a description) along with any number of response options generated on the fly, and invokes a callback with the response the player chose.

This package's logic is UI-agnostic; the actual on-screen presentation is provided by a separate package that implements `IQueryUI` — for example `com.yontalane.queryugui` (UGUI) or `com.yontalane.dialoguielements` (UI Toolkit).

## Structure

To use the query system, you need a singleton `QueryProcessor` somewhere in your scene. Assign a GameObject containing a component that implements `IQueryUI` to `QueryProcessor`'s `Query UI` field, or attach the `IQueryUI` component directly to the same GameObject as `QueryProcessor`.

Start a query with one of the static `QueryProcessor.Initiate(...)` methods (or `QueryProcessor.InitiateWithDescription(...)` if you also want a description shown under the main prompt). `QueryProcessor` forwards the call to your `IQueryUI` implementation's `Initialize(...)` method, which is responsible for building and displaying the on-screen UI and, once the player responds, invoking the `callback` delegate it received from `QueryProcessor` (and, as the player highlights different responses along the way, the `selectCallback` delegate).

For a simple confirm/cancel or single-button "OK" prompt, use `QueryProcessor.Alert(...)`, a convenience wrapper around `Initiate(...)`.

### QueryProcessor

* `static void` **Initiate(...)**: Starts a query and displays it via the assigned `IQueryUI`. This comes in many overloads: with or without a caller-supplied `id` (a string identifying this particular query, useful for telling multiple queries apart; if omitted, the query inherits the `Id` of the previous query, or an empty string if there was none), with or without a `description` (use `InitiateWithDescription` for the long form), with or without an `initialSelection` index (which response is highlighted by default; defaults to `0`), and with a callback that receives either the full `QueryEventData` or just the chosen response's text as a plain string. Every overload accepts an optional `selectCallback`, invoked with the `QueryEventData` of the highlighted response as it changes, whichever type the main callback takes.
* `static void` **InitiateWithDescription(...)**: Same as `Initiate`, but always takes a `description` string to display underneath the main prompt.
* `static void` **Alert(...)**: Convenience overloads for a simple confirm/cancel (or single "OK" button) prompt, built on top of `Initiate`.
* `string` **Id**: The active query's unique ID — the `id` value most recently passed to `Initiate`.

`QueryProcessor` also exposes three events in the Inspector (each receives a `QueryEventData`), so a scene can react without code:

* **On Query Start**: Raised when a query opens, after the UI has been initialized. `chosenResponse` is empty.
* **On Query Change Selection**: Raised when the highlighted response changes but hasn't yet been chosen, right after the query's `selectCallback`.
* **On Query End**: Raised when the player chooses a response, before the query's `callback`. If that callback opens another query, its On Query Start follows this event.

Only one query can be open at a time: starting a second before the first is answered replaces it, and the first query's callbacks never fire.

### IQueryUI

Implement this interface on the component that actually displays a query's UI on-screen:

* `void` **Initialize(string text, string description, string[] responses, int initialSelection, Action&lt;QueryEventData&gt; callback, Action&lt;QueryEventData&gt; selectCallback)**: Called by `QueryProcessor` to build and show the query UI. Invoke `callback` once the player chooses a response, and, optionally, `selectCallback` whenever the highlighted response changes but hasn't yet been chosen.

### QueryEventData

The data passed to a query's callbacks:

* string **prompt**: The query's main prompt text.
* string **description**: The query's description text, if any.
* string[] **responses**: All of the response options that were offered.
* string **chosenResponse**: The text of the response that was chosen (or, for `selectCallback`, the one currently highlighted).
* string **queryId**: The query's unique ID.

### ShowType

Used by `IQueryUI` implementations to decide how to show and hide the query window: `None`, `Animator` (drive an `Animator` bool parameter named `Query Visible`), or `SetActive` (toggle a root GameObject's active state).

## Deprecated QueryUI

This package also contains a legacy `QueryUI` MonoBehaviour (a UGUI implementation of `IQueryUI`). It is marked `Obsolete` and will be removed from this package in a future update. Hovering one of its responses with the pointer selects it. For a UGUI query UI, use the `com.yontalane.queryugui` package's `QueryUI` instead; for UI Toolkit, use `com.yontalane.dialoguielements`.
