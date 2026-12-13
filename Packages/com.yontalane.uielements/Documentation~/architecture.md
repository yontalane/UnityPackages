# UI Elements: Architecture

How the UI Elements package is built, for anyone changing its code. For what
each field and member does and how to use it, read [index.md](index.md); this
document doesn't repeat it.

UI Elements is two things in one package. The larger is a menu system for UI
Toolkit: `MenuManager`, an abstract component that finds a scene's
`UIDocument`, wires up the menus named in its inspector, and handles
switching, focus, input actions and sound. The rest is a set of standalone
`VisualElement` controls (`SelectableButton`, `IconButton`, `ToggleButton`,
`CycleSelector`, `ScrollViewAuto`) and overlays (`Notification`, `Query`),
which `MenuManager` knows about but doesn't need. It's about 4,400 lines of
runtime code (1,900 of them `MenuManager.cs`) and 560 of Editor code. What
matters most when changing it: games subclass `MenuManager`, so its protected
members and serialized names are API; the menu system finds everything by
UXML element name, and decides which menu is active from the inline
`display` style, not from a stored value; and focus is moved by code in
several places, each guarded so a menu appearing doesn't play the navigation
sound.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.uielements`; declares `com.yontalane.core` 1.0.41, `com.unity.ugui` 2.0.0, `com.unity.inputsystem` 1.14.1 and the `uielements`, `ui` and `imgui` modules |
| Runtime assembly | `Yontalane.UIElements.Runtime` (`Runtime/`), namespace `Yontalane.UIElements`, references Core, uGUI and Input System, all platforms |
| Editor assembly | `Yontalane.UIElements.Editor` (`Editor/`), namespace `YontalaneEditor.UIElements`, Editor only; references the runtime assembly, Core, uGUI, `UnityEditor.UI` and Input System, though its code uses only the runtime assembly and Input System |
| Sample | `Samples~/UIElementsDemo`: a scene, `MainMenu.uxml` / `SettingsMenu.uxml` / `InventoryItem.uxml`, a stylesheet, `PanelSettings`, an input actions asset, three sound effects, and two `MenuManager` subclasses (`MainMenu`, `SettingsMenu`) in namespace `YontalaneDemos.UIElements` |
| Unity | 6000.0 or later. The controls use `[UxmlElement]` and `[UxmlAttribute]`, so their classes are `partial` and the UXML attribute names come from the property names |

**What the runtime uses from other packages.** From Core, only `Logger`
(`LogError`, `LogWarning`). From uGUI, only `EventSystem`. From Input System,
`InputActionAsset` and `InputAction` in `MenuManager` and `ControlInput`.
It also uses the built-in audio module (`AudioClip`, `AudioSource`), which
`package.json` doesn't declare.

**Conventions:** serialized fields are private, `m_`-prefixed, with a
`[Tooltip]`; the config types (`ControlInput`, `Listeners`, `Sounds`,
`GlobalMenu`, `MenuCollection`) are `[Serializable]` structs with a
`#if UNITY_EDITOR` field `editorExpanded` that their drawers use. The
package defines a type named `ClickEvent`, which a file importing both
`Yontalane.UIElements` and `UnityEngine.UIElements` can't write bare.

## Who depends on what

Only Dialog UI Toolkit (`com.yontalane.dialoguielements`, which declares
UI Elements 1.0.40 as its floor and references the runtime assembly)
depends on this package. What it uses, from a search of its sources:

- **`Query`**, in `QueryUI`: the constructor `Query(header, text, responses,
  callback)`, `OnChangeSelectedButton`, `Responses` and `Focus()`. It reads
  `QueryEvent.chosenResponseText` and `allResponses` and **ignores**
  `chosenResponseIndex`. Dialog matches the chosen *text* against the
  conversation's responses, so what `Query` reports as that text matters
  (Overlays → Query).
- **`SelectableButton`**: the type of the button its select callback reads
  `.text` from, and the static `OnButtonEvent`, which `DialogPane`
  subscribes to with `+=` and never removes.
- **`IconButton`**: `DialogPane` builds its continue, skip, close and
  response buttons from it, using `Text`, a style class and `enableRichText`.

Games subclass `MenuManager` and place the controls in UXML. Repeat the
search before changing a public member: `grep` `Packages/` for the name, and
note that a game's own code won't show up there.

## How it fits together

A scene has a `UIDocument` (the UXML tree) and one `MenuManager` subclass.
The manager's inspector names its menus by UXML element name; that name is
the only link between configuration and tree.

1. **`Awake`** copies the input actions asset, finds the `UIDocument`,
   validates subordinates, then for each menu registers click, cancel,
   side-navigation and focus-sound callbacks on the elements inside it.
2. **`Start`** calls `Activate` (unless `ActivateOnStart` is false): hide
   every subordinate's menus, then `SetMenu(firstMenu)`.
3. **`SetMenu`** records which element has focus in the menu being left,
   sets `style.display` on every menu, calls `OnDisplayMenu`, and starts
   `DelayedFocusElement`, which focuses something at the end of the frame.
4. **Events** then drive it. A click goes through `OnClickInternal` (which
   may call `SetMenu`) to `OnClick` and `Listeners.onClick`. Cancel goes
   through `OnCancelInternal`. The input actions drive `Navigate` (navigation
   overrides), `TabInDirection` (global menu tabs) and `OnButtonInput`.
5. **Runtime changes** (`Add`, `Insert`, `Remove`, `RegisterDynamicElement`,
   `SetText`, `SetFocus`) edit the tree and register what `Awake` would have.

Where state lives: the active menu is **not stored**; `IndexOfActiveMenu`
returns the first menu whose root's *inline* `style.display` isn't `None`.
A menu `SetMenu` has never touched has no inline value, so counts as active
until `Activate` hides it. The remembered focus is `Menu.focusItem`, written
back into the serialized `m_menus.menus` array at runtime. `m_ignoreFocus`,
`m_sourceIsGlobal` and `m_sourceIsSubordinate` are transient flags
(Showing a menu). `m_dominant` is set once, in `Awake`.

## Menu data

Files: `Runtime/MenuManagerDataStructures.cs`, `Runtime/Menu.cs`,
`Runtime/NavigationOverride.cs`.

- A `Menu` is a struct holding a name, its `MenuItem`s, cancel target,
  `blockSideNavigation`, `hasGlobalMenu`, `addableContainer`,
  `defaultAddableItemTemplate` and `focusItem`. The global menu is also a
  `Menu`, inside `GlobalMenu`.
- `MenuItem.type` says where a click goes: `Normal` is a menu in this
  manager, `Subordinate` is a menu in `subordinates[targetSubordinate]`,
  `Dominant` is a menu in the manager this one is subordinate to. A menu's
  cancel target is a `MenuItem` and goes through the same three cases.
- An item needs an entry in `items` only to *navigate* or to carry
  `navigationOverrides`. Every Button and Toggle in the menu's tree gets click
  handling regardless; an item with no entry, or no `targetMenu`, reports
  `ClickData.inUse == false` to `OnClick`.
- Serialized names are API for scenes and for the drawers, which look them up
  with `FindPropertyRelative("…")`. Renaming a field breaks the drawers with
  a null reference, not a compile error.
- `NavigationOverride` is a class, the only reference type in the data.

## Setup: `Awake` and registration

File: `Runtime/MenuManager.cs`, regions Navigation and Clicks.

- **Private copy of the input actions.** `Awake` replaces `m_input.actions`
  with `Instantiate(actions)`, so a `PlayerInput` elsewhere that applies a
  binding mask to the shared asset can't filter this menu's bindings. The
  `InputActions` accessor therefore returns the *copy*, not the asset you
  assigned. `OnEnable` enables the whole copy and subscribes the configured
  actions; `OnDisable` unsubscribes but doesn't disable or destroy it.
- **One `UIDocument`.** `FindAnyObjectByType<UIDocument>()` picks one; a
  scene with several is ambiguous. Subordinates find it the same way, so with
  one document in the scene a manager and its subordinates share it.
  `Query.Focus` does the same.
- **Registration is by element type, once.** `RegisterClick(Menu)` queries
  the menu's subtree for Buttons and Toggles (excluding a `CycleSelector`'s
  inner buttons), every `BindableElement` that isn't a Button, and every
  `CycleSelector`; `RegisterNavigation` adds the focus-sound callback for a
  fixed list of control types. An element type missing from those lists gets
  no sound and no cancel handling. Elements added later are covered only by
  `RegisterDynamicElement` (below).
- **Cancel and side navigation run per element**, as `NavigationCancelEvent`
  and `NavigationMoveEvent` callbacks that call `OnCancelInternal` and
  `OnSideNavigationInternal`. If the result says to block, the handler calls
  `StopPropagation` and `focusController.IgnoreEvent`, so UI Toolkit's own
  handling doesn't also run. `StopPropagation` doesn't stop other callbacks
  on the same element (Known issues → Toggle items).
- **Global menu items are made unfocusable.** `RegisterClick` sets
  `focusable = false` on Buttons and Toggles in the global menu, so they
  respond to the pointer and to tab input but never take focus.
- **The empty-menu fallback.** `RegisterEmptyMenuFallback` makes a menu's
  *root* focusable while it has no interactive descendant
  (`HasInteractiveDescendant`), keeps that current through attach and detach
  events, and handles cancel on the root, so Back works on a menu that is
  only text. `HasInteractiveDescendant` skips a ScrollView's `Scroller` and a
  `CycleSelector`'s inner buttons. Each attach or detach re-queries the whole
  subtree; the comment on it says that's fine at normal sizes.
- **Plain ScrollViews scroll by key.** `RegisterScrollViewKeyScrolling`
  moves `scrollOffset` 40 px per direction when a plain `ScrollView` (not a
  subclass such as `ScrollViewAuto`) is itself the event target, for menus
  whose only content is scrolling text.
- **Validation is partial.** The subordinate loop rejects a null or
  self-referencing subordinate, a subordinate that lists this manager as its
  own subordinate, and an out-of-range `targetSubordinate`, each with
  `LogError` and a `return` that skips all registration. The checks sit inside
  the loop over subordinates, so a manager with none checks nothing, and
  `m_dominant` is assigned only there (Known issues → Item validation).

## Showing a menu

`SetMenu(string)` is the one place a menu becomes visible. Its parts:

- It reads and clears the one-shot flags `m_sourceIsGlobal` and
  `m_sourceIsSubordinate`, then calls `GetActiveMenuAndRecordCurrentFocus`,
  which stores the focused element's name in the outgoing menu's `focusItem`.
- An empty name hides everything. The global menu's name (or the constant
  `GLOBAL`) hides every regular menu and returns, leaving the global menu as
  it was. A name that matches no menu hides every regular menu and shows the
  global menu.
- For the target it sets `display: flex`, calls `OnDisplayMenu`, starts
  `DelayedFocusElement`, and shows or hides the global menu per the target's
  `hasGlobalMenu`. Every other menu gets `display: none`.

**Focus memory.** `SetMenu` clears the target's `focusItem` before showing
it, except in three cases, which are the only ways a menu's remembered focus
survives:

| Arriving by | Focus kept? |
|---|---|
| The source menu's own cancel target (`menu == sourceMenu.cancelTarget.targetMenu`) | Yes |
| A `Dominant` item or cancel target, returning to the dominant manager (`m_sourceIsSubordinate`) | Yes |
| Tab input (`m_sourceIsGlobal`) with `GlobalMenu.resetFocus` false | Yes |
| Anything else, including a click on a global menu item | No: cleared |

`m_sourceIsGlobal` is set only by `TabInDirection`, so `resetFocus` governs
tab input, not pointer clicks on the global menu.

**`DelayedFocusElement`** (a coroutine on the manager) waits for the end of
the frame, and returns if the menu has since been hidden by a later
`SetMenu` in the same frame. Then, with `m_ignoreFocus` set, it sets the
`EventSystem`'s selected object to the document's GameObject and focuses, in
order:

1. the element named by `focusItem`;
2. the first element that is focusable, can grab focus and isn't inside a
   `Scroller`, skipping the root itself (a query on the root returns the root
   first; 1.0.70 fixed a bug caused by that);
3. a plain `ScrollView` with overflow, which it forces focusable;
4. the menu root, if the empty-menu fallback made it focusable.

`m_ignoreFocus` makes the focus-sound callback return, so a menu appearing
is silent. It is cleared explicitly at each exit, not by the first
`FocusInEvent`: the sequence can raise one or two real focus events.
`SetFocus` uses the same guard. `SetFocus` and `Query.Focus` also set the
selected object first; the code gives no reason beyond that
`SetSelectedGameObject` can itself move panel focus.

## Clicks, cancel and side navigation

- **`OnClickInternal`** switches menus first (`SetMenu`, or `HideAllMenus`
  plus the other manager's `SetMenu`), then plays the click sound, calls the
  abstract `OnClick`, then raises `Listeners.onClick`. So
  `OnClick` runs with the new menu already showing. A Toggle clicks only when
  its value becomes true.
- **`OnCancelInternal`** with a cancel target switches menus, plays the cancel
  sound, raises `onCancel` and always blocks the event. Without one it calls
  the virtual `OnCancel`, whose `blockEvent` decides; the cancel sound and
  `onCancel` don't fire then.
- **Side navigation** calls `OnSideNavigation`; the event is blocked if the
  override says so or the menu has `blockSideNavigation`.
- **`CycleSelector` is special-cased.** Cancel is forwarded as for any item.
  Left and right are forwarded only when its `LeftRightNav` is off, since
  with it on the selector cycles itself and a forward would double-handle.
  Its `OnValueSelected` plays the click sound only, deliberately not the full
  `OnClickInternal`, so cycling a value can't switch menus.
- **Subordinates.** Clicking into a subordinate calls `HideAllMenus()` on
  *this* manager, which hides its own global menu too; tabbing into one uses
  `HideAllMenus(false)` and keeps it. Activating a manager hides only its
  direct subordinates' menus.

## Input actions

- **`Navigate`** runs on the directional action's `performed`. It reads one
  axis (y before x, deadzone 0.1), raises `onNavigationInput`, and if the
  focused element's name matches an item with a `NavigationOverride` for that
  direction, focuses the override's target. It doesn't stop UI Toolkit's own
  navigation, which runs from its own events; the override is a second focus
  move from a separate path. It acts only if the manager has an active menu
  with a non-null `items`.
- **Every enabled manager listens**, but each acts only when one of its own
  menus is displayed.
- **`TabInDirection`** needs at least two global items and an active menu that
  either has `hasGlobalMenu` or belongs to a subordinate. It finds the global
  item whose `targetMenu` equals the active menu's *name* (the type and
  subordinate index aren't compared), steps in the direction with wrap-around,
  skips `Dominant` items and items whose target doesn't resolve, sets
  `m_sourceIsGlobal`, and switches. `UpdateGlobalMenuHighlight` sets each
  `ToggleButton`'s `Value` in the global menu, so global items are expected to
  be `ToggleButton`s; other element types are skipped.
- **`OnButtonInput`** is a virtual that receives the action for each name in
  `ControlInput.buttons`. `SimpleMenuManager` doesn't override it; its
  `OnButton` event is the click event for items that don't navigate.

## Addable items

`Add`, `Insert`, `AddRange`, `Remove`, `Clear` and `TryGetContainer` work on
the menu's addable container (the element named by `addableContainer`, else
the menu root).

- `Insert` clones a `VisualTreeAsset` (the item's, else the menu's default)
  into the container, then expects **exactly one** element: extras are
  removed with a logged error. It sets the element's name, puts `text` on the
  element named by `label` (else on the element if it's a `TextElement`; the
  `ScrollViewAuto` branch also sets a Toggle's `label`), registers a Button or
  Toggle with `RegisterClick`, and moves the element to `index` by removing
  and re-inserting it.
- When the container is a `ScrollViewAuto`, every operation goes through its
  own `Add` / `Insert` / `Remove` / `RemoveAt` / `Clear` / `CloneTreeAsset`,
  which register the item for up/down list navigation. Plain `VisualElement`
  calls on it would bypass that (ScrollViewAuto → below).
- Only Buttons and Toggles are registered. A `CycleSelector` or other control
  in a template needs `RegisterDynamicElement`, which also recomputes the
  menu root's `focusable`. Neither path adds the focus-sound callback
  (Known issues → Added items).
- `Remove(menu, item)` finds the item with `Q`, which also matches nested
  descendants, then removes it from the container directly, so give
  addable items unique names and remove direct children only.
- `Insert` casts `Children()` to `List<VisualElement>`, which depends on what
  Unity returns.

## Subclassing

`Awake`, `Start`, `OnEnable` and `OnDisable` are `protected virtual` and do
real work: an override must call `base`, as the sample's `MainMenu.Start`
does. The abstract `OnClick` is required. Virtual hooks: `OnCancel`,
`OnSideNavigation`, `OnDisplayMenu`, `OnButtonInput`, and the
`ActivateOnStart` property. Protected helpers: `SetMenu(string)`,
`HideAllMenus`, `TryGetMenu` (the four-argument overload), `Sounds`. All of
these are API for game subclasses, as is `GLOBAL_MENU`; `CANCEL_EVENT` is
declared and unused.

`SimpleMenuManager` is the no-subclass option: `OnClick` raises `OnMenuItem`
and `OnButton` unless the click already navigated. It declares its own
private `Reset` (Known issues → Reset).

## Controls

Files: `SelectableButton.cs`, `IconButton.cs`, `ToggleButton.cs`,
`CycleSelector.cs`, `ScrollViewAuto.cs`.

**The button family** is one inheritance chain: `Button` → `SelectableButton`
→ `IconButton` → `ToggleButton`.

- `SelectableButton` keeps `m_hasFocus`, `m_pointerIsIn` and a `ButtonState`
  (`Normal`, `Hover`, `Active`) driven **only by pointer events**; focus
  doesn't change the state, only `hasFocus`. Each change calls the static
  `OnButtonEvent`. It's a delegate *field*, not an `event`: any code can
  invoke it, or assign `=` and drop every other subscriber. Nothing resets it
  between Play sessions when domain reload is off.
- `IconButton` adds two children named `icon` and `label` and keeps its text
  in the label, **blanking the inherited `text`**. A caller that reads
  `.text` from an `IconButton` gets an empty string (Overlays → Query).
  Icon size, gap and side are applied as inline styles; `with-text`,
  `with-image` and `image-on-right` are state classes the stylesheets use.
- `ToggleButton` toggles `Value` on `clicked`, and `Value`'s setter raises
  `OnChange` **even when the value didn't change**. `SetValueWithoutNotify`
  skips it. The `checked` class carries the look. The global menu's
  highlighting sets `Value` on every global item at every menu change, so
  each global item's `OnChange` fires on every menu change. The button's own `clicked` handler is
  registered in its constructor, so it runs before `MenuManager`'s.

**`CycleSelector`** is a `VisualElement` that implements
`INotifyValueChanged<string>`, not a `BindableElement`: a label, a previous
button, a value label and a next button, with its own `choices` list and
index.

- Changing `index` (and so `value`) sends a `ChangeEvent<string>`, except
  while it has no panel, since the UXML `index` attribute applies during
  construction and no listener can exist yet. `SetValueWithoutNotify` and the
  choices-editing methods never send one, even when the shown value changes.
  `OnValueSelected` fires only from `SelectPrevious` and `SelectNext`, i.e.
  user interaction.
- Both labels stop the `ChangeEvent<string>` Unity raises when their `text`
  changes, since `RefreshLabel` sets text on every change to the choices and
  those events were reaching listeners as fake selections (changelog 1.0.81).
  Don't remove the `StopPropagation` calls.
- With `LeftRightNav` on (default) the selector handles left and right itself
  and its buttons aren't focusable; off, the buttons are focusable and the
  developer wires navigation. `MenuManager` checks the flag (Clicks).
- Both buttons use the sprite `Resources/RightArrow`; the stylesheet sets the
  previous button's direction.

**`ScrollViewAuto`** is a `ScrollView` that steps focus between its direct
children on up and down.

- It keeps `m_registeredChildren` and listens for `NavigationMoveEvent` on
  each. Up and down move to the next child that `canGrabFocus`, **wrapping at
  the ends**, call `ScrollToChild`, and stop the event so geometry-based
  navigation can't move focus. So the list can't be left by up or down; use a
  `NavigationOverride` on its items (`MenuManager.Navigate` runs
  independently of the stopped event). Left and right aren't handled.
- Children authored in UXML are registered on `AttachToPanelEvent`, and only
  when `Application.isPlaying`. Children added through its `Add`, `Insert`,
  `AddRange`, `CloneTreeAsset` register at once.
- `Add`, `Insert`, `Remove`, `RemoveAt`, `Clear` and `Children` are declared
  `new`, so they apply only when called on a `ScrollViewAuto`-typed reference.
  Called through `ScrollView` or `VisualElement`, the base versions skip
  registration, and a removed child stays in the registered list.
- `ScrollToChild` resets the offset to the top if the content fits;
  otherwise it centers the child vertically.

## Overlays

Files: `Notification.cs`, `Query.cs`. Neither attaches itself: the caller adds
the element to the tree (the sample does `Document.rootVisualElement.Add`).

**`Notification`** is a header and optional body that slide in from the right.

- The constructor with a `UIDocument` picks a **slot**, the first unused
  number among the `Notification`s *already in that document's tree*, and sets
  `style.top` from it. Two created before either is added get the same slot.
  The slide is a USS transition on the `shown` class.
- With a document it starts `DelayedShow` on the `UIDocument`: end of frame,
  add `shown`, wait `Duration`, remove it, wait one second, call `Remove()`.
  Without one it shows immediately and never dismisses. The waits are
  `WaitForSeconds`, so they stop while `Time.timeScale` is 0, and the
  coroutine dies if the `UIDocument` is disabled, leaving the notification up.

**`Query`** is a full-screen dimmed layer (its stylesheet's `:root` rule is
`position: absolute` at 100% size) holding a frame with a header, text and
response buttons.

- `Responses`' setter clears and rebuilds the buttons. For each response it
  calls the static `OnOverrideChoiceInstantiation` if set, passing a
  `ChoiceInstantiationData`; the delegate must add the returned button to
  `buttonContainer` itself. If it returns null a default `SelectableButton` is
  made and added. Each button gets `clicked`, a cancel handler and a
  navigation handler.
- **The `Responses` getter and `QueryEvent.chosenResponseText` read each
  button's `.text`**, not the strings passed in. An override that changes the
  label changes what the callback and Dialog's matching see, and an override
  returning an `IconButton` yields empty strings (above).
- `ButtonLabel`'s getter **sets** the default `OK` response when there are
  none.
- Navigation: up and left go to the previous button, down and right to the
  next, wrapping, calling `SetOnNavigate`'s callback. The handler stops every
  move event, so focus can't leave the dialog by navigation. Cancel responds
  with index -1 and the text `Query.CANCEL` ("Cancel"), only if `CanCancel`
  (default false); otherwise the event isn't handled and bubbles on.
- `OnRespond` calls the callback, then `RemoveFromHierarchy`. The element can
  be added again and reused, as the sample does.
- The constructor's `initialSelection` calls `Focus(index)` **before the
  element is in a panel**, so the button focus can't take effect: add the
  query, then call `Focus()`. `Focus` also sets the `EventSystem`'s selected object to the
  document's, and throws if an `EventSystem` exists and no `UIDocument` does.
  `Focus` is `new`, not an override.
- Nothing stops `MenuManager`'s input actions while a query is up: tab input
  and `OnButtonInput` still fire, and the menu behind keeps its focus
  handlers.

## `SoundPlayer`

Static helper. `Play(clip)` creates a GameObject with a
`PersistentAudioPlayer` (internal, `DontDestroyOnLoad`) at the main camera's
position, plays the clip and destroys the object after `clip.length + 2`
seconds with `WaitForSeconds`. Under `Time.timeScale == 0` (a pause menu) the
sound plays but the objects accumulate until time resumes. The
`[DisallowMultipleComponent]` and `[AddComponentMenu]` attributes on this
static class do nothing.

## Resources and styling

Every control loads its stylesheet by name with `Resources.Load` in its
constructor and adds it to the element: `YontalaneSelectableButton`,
`YontalaneIconButton`, `YontalaneToggleButton`, `YontalaneCycleSelector`,
`YontalaneNotification` and `YontalaneQuery` (all in `Runtime/Resources/`),
and the sprite `RightArrow`. Names are the contract: renaming a file breaks
the control with no compile error, and another `Resources` asset with the same
name in a consuming project can be found first. The Editor drawers load
`Menu` from `Editor/Resources/`, a generic name with the same risk.
`Notification` and `Query` style themselves through `:root`.

## The Editor assembly

Seven property drawers, all UI Toolkit (`CreatePropertyGUI`). The five for
`MenuCollection`, `ControlInput`, `GlobalMenu`, `Listeners` and `Sounds` share
the base class `MenuPropertyDrawerUIE`, a collapsible section whose
open/closed state is the struct's `editorExpanded` field. `MenuUIE` and
`MenuItemUIE` stand alone.

- Headers differ from the names `index.md` uses: `GlobalMenuUIE` shows
  "Wrapper Menu" and `ControlInputUIE` shows "Extra Inputs".
- `ControlInputUIE` fills its three dropdowns with `map/action` paths from the
  assigned asset; "None" writes an empty string.
- `MenuUIE` shows the cancel-target fields by toggling classes, and sets
  `hasGlobalMenu` to true whenever it's false, without showing the field
  (Known issues → `hasGlobalMenu`).
- `MenuCollectionUIE`'s first-menu dropdown lists menus by name, so
  duplicate names resolve to the first match.

## Known issues

Found while writing this document and not yet fixed. The first three were
reproduced with a headless probe (Verifying a change); the rest are from
reading, and none was run. Remove an entry in the release that fixes it.

- **Toggle items are handled twice** *(probed)*. A `Toggle` is both a
  Button-or-Toggle (`RegisterClick(menu, element)`) and a `BindableElement`
  (`RegisterBindableNavigation`), so `Awake` registers its cancel and
  side-navigation callbacks twice. One cancel on a Toggle called `OnCancel`
  twice; one right move called `OnSideNavigation` twice (a Button, Slider
  and `CycleSelector` called each once). With a cancel target, the target's
  sound and `onCancel` fire twice, and the second `SetMenu` sees the target
  as the source menu, which the focus rules above treat as a forward move, so
  Back from a Toggle doesn't restore focus (that last step is from reading).
  Elements added at runtime go through one path only, so aren't doubled.
- **A new `SimpleMenuManager` has no input defaults** *(probed)*. Its private
  `Reset` hides `MenuManager`'s, which sets `UI/Navigation`, `UI/TabLeft` and
  `UI/TabRight`. A newly added `SimpleMenuManager` has an empty
  `directionalInput` (a `MenuManager` subclass got `UI/Navigation`), so
  navigation overrides and `onNavigationInput` do nothing until it's set.
- **Every `Query` leaks a subscription** *(probed)*. The constructor adds a
  lambda to the static `SelectableButton.OnButtonEvent` and never removes it:
  three queries left three subscribers. Each keeps its `Query` alive and runs
  on every button event in the app. `DialogPane` in Dialog UI Toolkit does the
  same.
- **Added items get no navigation sound or `onNavigation`.** Only `Awake`'s
  `RegisterNavigation` adds the focus callback; `Insert` and
  `RegisterDynamicElement` don't, so addable items are silent where
  authored items aren't.
- **`Add` with no template throws.** `Insert` logs "Could not find template."
  and continues, so `template.CloneTree` (or `CloneTreeAsset(null)`) throws a
  `NullReferenceException`.
- **Addable Toggles in a plain container don't get their label.** Only the
  `ScrollViewAuto` branch of `Insert` sets `Toggle.label` from `text`.
- **`Notification.Remove` can throw.** It calls `parent.Remove(this)`, so
  `Remove()` before the notification is added throws, and so does the end of
  `DelayedShow` after the caller already dismissed it with `Remove()`.
- **Item validation only runs with subordinates.** The checks in `Awake` sit
  inside the loop over `subordinates`. With none, a `Subordinate` item with
  any `targetSubordinate` throws `IndexOutOfRangeException` when clicked, and
  a `Dominant` item or cancel target on a manager that is nobody's subordinate
  throws `NullReferenceException` (`m_dominant` is null). After a failed
  check, `Awake` returns with no click or navigation registered and only a
  logged error.
- **`Menu.focusItem` can't seed a menu's initial focus.** `index.md` and the
  field's tooltip say it can. `Activate` reaches `SetMenu` with no source menu
  that has the target as its cancel target, and
  `GetActiveMenuAndRecordCurrentFocus` has already overwritten the first
  menu's `focusItem`, so the seeded value is cleared before
  `DelayedFocusElement` reads it. It survives only for the three arrivals in
  Showing a menu.
- **`hasGlobalMenu` can't be turned off in the Inspector.** `MenuUIE` sets it
  to true whenever it's false and shows no field for it, so every menu in the
  inspector shows the global menu. `index.md` describes it as a setting.

## Verifying a change

UI Elements has no automated tests. Its test scene is the `UIElementsDemo`
sample (`Samples~/UIElementsDemo/Scenes/UI Elements Demo.unity`, imported
through the Package Manager), which has a main menu, an inventory with a
`ScrollViewAuto` and addable items, a settings menu, a `Query` and
`Notification`, and sounds.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`.
2. **Before changing a member**, search `Packages/` for its uses
   (Who depends on what).
3. **Event registration can be checked headless.** The three probed issues
   above came from a temporary `-executeMethod` script that wrote a small
   UXML into `Assets/`, created a `PanelSettings` and a `UIDocument` (which
   builds a panel in Edit mode), put a stub `MenuManager` subclass counting
   `OnCancel` and `OnSideNavigation` on another GameObject, set its private
   fields through `SerializedObject`, called `Awake` through a public wrapper,
   and sent `NavigationCancelEvent` and `NavigationMoveEvent` to elements.
   The stub class must live in a runtime folder, not under `Editor/`. The
   same script can add components with `ObjectFactory.AddComponent` to check
   `Reset`, and count `SelectableButton.OnButtonEvent` subscribers.
4. **Everything timed or visual needs a person in the Editor**, playing the
   sample: `DelayedFocusElement` waits for the end of the frame and
   `Notification` and `SoundPlayer` use `WaitForSeconds`; focus, sounds,
   stylesheets, the global menu's tabs and highlight, the controls'
   appearance, and the Inspector drawers can't be seen headless.
