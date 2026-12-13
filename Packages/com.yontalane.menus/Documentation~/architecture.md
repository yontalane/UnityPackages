# Menus: Architecture

How the Menus package is built, for anyone changing its code. For what each
component does and how to set it up, read [index.md](index.md); this
document doesn't repeat it. Menus calls one Core function; Core's own
architecture is in [com.yontalane.core](../../com.yontalane.core/Documentation~/architecture.md).

Menus is a small uGUI menu system: a `MenuManager` owns several `Menu`s,
shows one at a time, and moves a highlight through the active menu's
`Selectable`s using input from a `MenuInput`. It is thin glue over three
things it doesn't own: the `EventSystem` (selection, and clicks through
`Button.onClick`), an `Animator` (the only thing that shows or hides a
menu), and the Input System (reading actions). What matters most when
changing it: the string names that connect scene data to code (GameObject
names, input button names, the Animator parameter), the static events that
every manager shares, and the known issues at the end.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.menus` (declares `com.yontalane.core` 1.0.40 and `com.unity.inputsystem` 1.14.1) |
| Runtime assembly | `Yontalane.Menus.Runtime` (`Runtime/`), root namespace `Yontalane.Menus` (items are in `Yontalane.Menus.Item`), references Input System, `Unity.TextMeshPro` and `Yontalane.Core.Runtime`, all platforms |
| Editor assembly | None |
| Sample | `Samples~/MenusControllerDemo`: scene, Animator and clips, an input actions asset and `InventoryManager` (namespace `Yontalane.Demos.Menus`) |
| Unity | 6000.0 or later |

**Implicit dependencies.** The code uses uGUI (`UnityEngine.UI`,
`UnityEngine.EventSystems`) and TextMeshPro, which ships inside uGUI. The
asmdef references TextMeshPro but not uGUI, and `package.json` declares
neither; Unity compiles the assembly against uGUI anyway
(a project without `com.unity.ugui` fails to compile it). From Core it uses
only `Utility.Highlight`, in `Menu.HighlightActiveSelectable`.

**Conventions.**

- Components carry `[AddComponentMenu("Yontalane/Menus/...")]` (items under
  `Yontalane/Menus/Items/`) and `[DisallowMultipleComponent]`.
- `Menu` exposes its settings as public fields (`selectables`,
  `activeSelectable`, `useNavigation`, `wrapNavigation`,
  `rememberHighlight`); everything else is a private `m_` field with
  `[SerializeField]`.
- **Everything is matched by GameObject name**: `MenuManager.ActivateMenu`,
  `GetMenu`, a connection's `sourceMenu`/`targetMenu`/`sourceButton`,
  `Menu.TryGetItem`, `Menu.Remove`. Duplicates resolve to the first (or, for
  `Remove`, the last) match.
- Three helper components are added at run time and hidden or internal:
  `BetterButton`, `SelectItemAction` and `AddedMenuItem` (see below).

## Who depends on what

Nothing else in this repository uses Menus; a search of `Packages/` and
`Assets/` for `Yontalane.Menus` finds only the package itself. Repeat the
search before changing a public member. Games use its public members, and
scenes hold contracts a rename breaks silently:

- **Animator parameter `Active Menu`** (int, an index into `Menus`), set by
  `MenuManager` on its own GameObject's `Animator`.
- **Button names.** `MenuInput` raises the strings `Accept`, `Cancel`,
  `Face Button North`, `Face Button East`, `Face Button South`,
  `Face Button West`, `Shoulder Left`, `Shoulder Right`, `Start` and
  `Select`. They are matched against a connection's `sourceButton`, against
  item names, and passed to `OnMenuButton`.
- **Serialized fields.** `MenuManager`: `m_menus`, `m_activeMenu`,
  `m_connections` (`Connection`'s public `sourceButton`, `sourceMenu`,
  `targetMenu`). `Menu`: the public fields above, `m_scrollRect`,
  `m_addableItem`. `MenuInput`: `m_actions`, the `m_action...Map` names,
  `m_allowHoldDownMove`. `CycleSelector`: `m_items`, `m_index`, `m_text`,
  `m_previousButton`, `m_nextButton`, `OnChange`. `TextArea`: `m_speed`,
  `m_reverse`. `MenuNavigationOverride`: `m_isNavigable`.
- **Public static events** on `MenuManager` (`OnActivateMenu`,
  `OnMenuItemClick`, `OnMenuItemSelect`, `OnMenuButton`) and `Menu.OnClick`,
  with their delegate signatures. The sample's `InventoryManager` subscribes
  to all four of the `MenuManager` events.

## How it fits together

1. **Setup.** `MenuManager.Awake` sets `Instance`, takes its `Animator` if
   any, fills `m_menus` from its child `Menu`s (including inactive ones) when
   the list is empty, calls `Menu.Initialize` on each, then
   `ActivateMenu(m_activeMenu)`.
2. **Activating a menu.** `ActivateMenu(int)` calls `Menu.Activate(bool)` on
   every menu (true for the chosen one), sets the Animator's `Active Menu`
   parameter, and raises `OnActivateMenu`. `Menu.Activate(true)` makes the
   menu's items interactable, strips their Unity navigation, hooks their
   clicks and highlights one; `Activate(false)` makes them all
   non-interactable and unhooks the clicks. **Menus never shows or hides a
   menu**: with no Animator driving visibility (or something else), every
   menu stays visible, the inactive ones greyed out.
3. **Input.** A `MenuInput` on the manager's GameObject turns Input System
   actions, `PlayerInput` messages or direct calls into
   `MenuInputEvent`s (a move vector, a scroll vector or a button name) on its
   instance event `OnInputEvent`. `MenuManager` and each `InteractableMenuItem`
   subscribe to it.
4. **Moving.** For a move event, `MenuManager` calls the active menu's
   `HighlightNext` (y < 0) or `HighlightPrevious` (y > 0). The menu changes
   its own `activeSelectable` and calls Core's `Highlight()` on that item,
   which selects it in the `EventSystem`. A `SelectItemAction` on the item
   receives `OnSelect` and raises the static `SelectItemAction.OnSelectItem`;
   every `MenuManager` forwards it as `OnMenuItemSelect`.
5. **Clicking.** Menus doesn't detect a submit itself. The `EventSystem`'s
   input module presses the selected `Button`; its `onClick` reaches
   `BetterButton`, then `Menu.ClickResponder`, then the static `Menu.OnClick`.
   Every enabled `MenuManager` handles it: `OnMenuItemClick` first, then the
   first connection whose `sourceMenu` and `sourceButton` match the menu and
   item names calls `ActivateMenu(targetMenu)`.
6. **Named buttons.** For a button event, `MenuManager` does three things in
   order (below): `OnMenuItemClick` for an item *named* like the button,
   a connection whose `sourceButton` is the button name, then `OnMenuButton`.

**Where state lives.** The active menu is `m_activeMenu` (an index) plus each
menu's `IsActive`. The highlighted item is tracked twice: by the
`EventSystem`'s selection, and by `Menu.activeSelectable`, an index the menu
keeps for itself and moves only through its own methods (known issues 5 and
6).

## MenuManager

`Runtime/MenuManager.cs`, `MenuComponent.cs`

- **`MenuComponent`** is the abstract base for `MenuManager`, `Menu` and
  `InteractableMenuItem`. Its `MenuInput` and `MenuManager` properties look
  up the hierarchy (`GetComponentInSelfOrParent`) on first use and cache the
  result, including a null before the hierarchy is built.
- **The four events are static.** Instance state is shared by every manager:
  `OnEnable` subscribes to the static `Menu.OnClick` and
  `SelectItemAction.OnSelectItem`, so each enabled manager sees every
  menu's clicks and selections, not only its own (known issue 4). It also
  subscribes to its own `MenuInput.OnInputEvent`, which is an instance event.
  `Instance` is set in `Awake` and never cleared.
- **Awake's first-selected step** sets `EventSystem.firstSelectedGameObject`
  only when the initial menu already lists its `selectables` in the
  Inspector; an auto-populated one is empty at that point.
  `Menu.Activate` highlights anyway.
- **`Active Menu` has no upper bound**; an index past the end, or no child
  menus at all, throws in `ActivateMenu`.
- **`ActivateMenu(string)`** matches the first menu with that name and does
  nothing if there is none.
- **Event order differs between the two paths.** A click raises
  `OnMenuItemClick`, then switches menus (`OnActivateMenu`). A named button
  raises `OnMenuItemClick` (only for an item named like it), then switches
  menus, then `OnMenuButton` with `m_menus[m_activeMenu]`, which by then is
  the *target* menu (probed: pressing Cancel in a menu "Settings" with a
  Settings-to-Main connection raised `OnActivateMenu(Main)` then
  `OnMenuButton(Main, Cancel)`).
- **A connection's `sourceButton` is either an item name or a button name**,
  matched on different paths: a click matches the clicked item's name; a
  named button matches the input button's name. The sample uses both: a
  `Back Button` item and a `Cancel` input button each lead back to Main.
- **`OnMenuItemClick` for a named button doesn't depend on the highlight.**
  The active menu is searched for an item whose name equals the button name
  (`TryGetItem`), and the event fires if there is one, highlighted or not.
  It doesn't press the item's `Button`, so its `onClick` doesn't run.
- `TryGetMenu` falls back to `GetComponentsInChildren<Menu>()` (no inactive
  ones) when `m_menus` is empty, which only happens before `Awake`.

## Menu

`Runtime/Menu.cs` (also holds `MenuActionEvent`, `SelectItemAction` and
`AddedMenuItem`), `MenuUtility.cs`

**Finding the items.** `Menu.Activate` fills `selectables` from
`GetComponentsInChildren<Selectable>(true)` when the list is empty
(on every `Activate` while the list is empty),
then drops any Selectable that is a descendant of another one, so a Cycle
Selector's own Previous and Next buttons aren't menu items. Two details:

- **The Addable Item template is in the list.** `Activate` switches it on
  for the scan and off again, but `GetComponentsInChildren(true)` finds
  inactive objects anyway, so an auto-populated list always contains it
  (probed: `[A, B, Template]`). It stays inactive; the navigation tests skip
  inactive items (`activeSelf`), while `GetNavigableSelectableIndex`, used for the
  initial highlight, doesn't.
- **The descendant-removal loop is buggy** (known issue 1).

`Initialize` (called once by the manager) adds `AddedMenuItem` to the
template and deactivates it; it looks for a `ScrollRect` on the Menu's own
GameObject only, while `Reset` also looks in children.

**What `Activate` does to items**, for every Selectable in the list:

- Every `Button` gets a `BetterButton` (`BetterButton.GetOrAdd`), whether or
  not the menu is active.
- Active: `RemoveNavigation()` (Unity's `Navigation.Mode.None`, so the
  `EventSystem` won't move between items on its own), `interactable = true`,
  a `SelectItemAction` added if missing and pointed at this menu, and on the
  first activation the click hook. **`interactable = true` overrides
  whatever the item was set to** (known issue 7).
- Inactive: `interactable = false` and the click hook removed.
- If active, `activeSelectable` is moved to the nearest navigable item
  (`GetNavigableSelectableIndex`) and that item is highlighted. With
  `rememberHighlight` off, `activeSelectable` is first reset to the value it
  had at `Initialize`.

**Navigable has two definitions.** `GetNavigableSelectableIndex` (the
initial highlight) accepts an item that is interactable and either has a
`MenuNavigationOverride` with `IsNavigable` on, or has none and the menu's
`useNavigation` is on. `HighlightNext`/`HighlightPrevious` return at once
when `useNavigation` is off, and otherwise accept an item that is active,
interactable and has no override or an override with `IsNavigable` on. So
`MenuNavigationOverride` can remove an item from navigation in a menu that
has navigation, and can give a menu with `useNavigation` off an initial
highlight (with no override, nothing is highlighted: `activeSelectable`
becomes -1), but can't make an item reachable by moving in such a menu.
**A new `MenuNavigationOverride` defaults to not navigable.** (`README.md`'s
roadmap lists this as unconfirmed.)

**`HighlightNext`/`HighlightPrevious`** step `activeSelectable` with
wrapping, skipping items that fail the test; with `wrapNavigation` off, a
step that would wrap restores the starting index. Neither handles an empty
list or a menu where no item passes (known issues 2 and 3). Each call ends in
`HighlightActiveSelectable`: Core's `Highlight()` (`Select`, then
`SetSelectedGameObject`), then `ScrollTo`. One step raises one
`OnMenuItemSelect` (probed).

**`ScrollTo`** converts the item's bounds relative to the `ScrollRect`'s
content into a `verticalNormalizedPosition`. It assumes a vertical list and
estimates from whether the item is in the first or second half; it needs no
layout group but is only as accurate as the item bounds.

**Clicks.** `BetterButton` is `internal` and hides itself (`HideInInspector`
in `Awake`). It listens to its `Button.onClick` from `OnEnable` to
`OnDisable` and raises `OnClick` with the GameObject's name and the label of
the first `TMP_Text` in its children (empty for a legacy `Text`).
`Menu.InitializeListener` removes then adds `ClickResponder`, so a repeated
call can't double-subscribe. Only `Button`s raise `Menu.OnClick`; a Toggle,
Slider, or Cycle Selector never does.

**`SelectItemAction`** (`internal`, in `Menu.cs`) is added at run time. It
implements only `ISelectHandler`, so its public `OnPointerEnter` is never
called (known issue 5).

**Adding and removing** (`#region Adding`):

- `Add(name, label, ...)` and `Add(Action<Selectable>, ...)` clone the
  Addable Item template and return `null` when there isn't one. The label
  goes to the first `TMP_Text` found. The `Action` overload doesn't rename
  the clone (`Name(Clone)`).
- `Add(Selectable, ...)` is the core: it marks the item with a hidden
  `AddedMenuItem`, activates it, runs the same navigation and click setup as
  `Activate` (so the item is interactable **even if the menu is inactive**),
  picks an index (after `targetLocation`, else after the last added item,
  else at the end), inserts it into `selectables`, parents it under the
  template's parent (or the first item's parent, or the Menu), zeroes its
  local transform, and sets its sibling index to `targetLocation`'s plus one,
  or to the list index. **The list index only equals the sibling index when
  the parent holds nothing but the list's items in order**; a header or
  spacer shifts the placement.
- `andHighlight` moves `activeSelectable` to the new item; otherwise
  `andScrollTo` scrolls to it.
- `Remove(name)` walks the list from the end and destroys items that carry
  `AddedMenuItem` (so never the scene's own) whose name matches, only the
  first match unless the name is empty; an empty name (`Clear`) removes every
  added item that is active. `Remove(Selectable)` passes the *name*, so
  with duplicate names it can remove another item (known issue 8). After
  removing, `activeSelectable` is clamped and highlighted, **whether or not
  the menu is active**, so removing an item from a hidden menu moves the
  `EventSystem`'s selection into it.

## Input

`Runtime/MenuInput.cs`

- **Three ways in.** (1) An `InputActionAsset` assigned to `m_actions`:
  `OnEnable` looks up each named action and subscribes, `OnDisable`
  unsubscribes. (2) A `PlayerInput` on the same GameObject, set to Send
  Messages or Unity Events, calling the public `OnMove`, `OnNavigate`,
  `OnScroll` (taking `InputValue`) and the button methods. (3) Direct calls.
  The `m_action...Map` fields are **action names**, despite "Map"; they're
  looked up with `m_actions[name]`, which throws for a name the asset lacks.
  A name is skipped only if blank, so the defaults `Navigate`, `Submit` and
  `Cancel` throw on an asset without them.
- **The whole asset is enabled and disabled.** `OnEnable` ends with
  `m_actions.Enable()` and `OnDisable` with `m_actions.Disable()`, covering
  every map in it, not only the menu actions. An asset shared with gameplay
  controls is switched on with the menu and off with it.
- **Moves are edge-triggered.** `OnMove` records the vector and
  `m_moveIsDown`; `Update` raises one event with each axis rounded to
  -1/0/1 around a 0.35 dead zone, then sets `m_readyToMove` false until the
  input is released. `Allow Hold Down Move` instead sets it true again after
  0.25 s (or when the stick falls inside the dead zone), repeating.
  A move vector is read once per press: `OnMove(Vector2)` ignores new
  vectors while not ready.
- **Asset path subscribes to `started` and `canceled` only** (never
  `performed`) for move and scroll, so the vector is read when the action
  starts, and not again while it's held (known issue 9).
- **Scroll** raises a `MenuInputEvent` every frame while held, with the raw
  vector (no dead zone). `MenuManager` ignores scroll events; `TextArea`
  uses them.
- **Buttons** each raise a `MenuInputEvent` with only `buttonName` set.
  `OnAccept`, `OnSubmit` and `OnConfirm` all raise `Accept`.
- **Time.** `Update` measures the repeat delay with `Time.time` and `TextArea`
  scrolls with `Time.deltaTime`; both stop under `Time.timeScale == 0`, such
  as a pause menu (known issue 10).

## Menu items

`Runtime/Item/`: `InteractableMenuItem.cs`, `CycleSelector.cs`,
`TextArea.cs`, `MenuNavigationOverride.cs`, `BetterButton.cs`

- **`InteractableMenuItem`** subscribes to `MenuInput.OnInputEvent` in
  `OnEnable` (if a `MenuInput` is found above it) and forwards an event to
  the subclass's `OnInputEvent` only when it is the `EventSystem`'s selection.
  `IsSelected` reads `EventSystem.current` without a null check. A subclass
  needs a `Selectable` (the base requires one) and an enclosing `MenuInput`.
- **`CycleSelector`** (a `Selectable` that is not a `Button`, so it gets no
  `BetterButton` and raises no click). Its text comes from `m_text`, or a
  `TMP_Text` on the same GameObject found in `Start` (the tooltip and
  `index.md` say "Text"; it must be TextMeshPro). `RefreshText` has no null
  check, so setting `Items` or `Index` before `Start` with no text assigned
  throws (known issue 11). `Index` raises `OnChange` on every set, including
  from `SelectPrevious` and `SelectNext`, which wrap. `Items`'s setter clamps
  the index; `Index`'s doesn't, and `Value` returns an empty string for an
  out-of-range one. `Start` removes the assigned buttons' navigation and
  adds their click listeners. A left or right move presses the assigned
  button (`ExecuteEvents` submit) when there is one, so a non-interactable
  button blocks it, and otherwise cycles directly.
- **`TextArea`** needs a `ScrollRect` (cached in `Start`) and adds
  `scroll.y * speed * deltaTime` to `verticalNormalizedPosition`, clamped to
  0 to 1.
- **`MenuNavigationOverride`**: see Navigable has two definitions, above.

## The sample

`Samples~/MenusControllerDemo` is a four-menu scene (Main, About, Settings,
Inventory) with one `MenuManager`, an Animator with a clip per menu, and
an input actions asset whose actions are named as `MenuInput`'s defaults
and its optional gamepad slots. All four menus leave `selectables` empty (so all auto-populate), Inventory has
an Addable Item, and Settings has a Cycle Selector with both buttons.
Its connections use both `sourceButton` forms (a `... Button` item and
`Cancel`). `InventoryManager` shows the event API: it reacts to
`OnActivateMenu` and `OnMenuItemSelect` to track the highlighted inventory item,
`OnMenuItemClick` for the Add and Clear buttons, and `OnMenuButton` for
face buttons (West removes, North re-adds). It names new items
`"Item " + a random number from 0 to 99`, which can collide (known issue 8).
It sits in a `Samples~` folder, so Unity compiles it only once imported.

## Known issues

Found but not fixed. Marked *probed* where an Edit-mode batch run reproduced
it, *read* otherwise.

1. **A Cycle Selector as the last item breaks auto-populate** (*probed*).
   `Menu.Activate`'s loop over `selectables` calls `RemoveAt(i)` and then
   keeps comparing against `selectables[i]`. With a Cycle Selector as the
   last Selectable and both Previous and Next buttons beneath it,
   `selectables[i]` is out of range after the removal and `Activate` (so
   `MenuManager.Awake`) throws `ArgumentOutOfRangeException`. It works when
   another Selectable follows (`[Cycle, Other]`) or with one child button.
   After any removal the loop also compares the element that slid into slot
   `i`.
2. **Moving in an empty menu throws** (*probed*). After `Clear()` (or
   removing every item), `HighlightNext` reads `selectables[0]` and throws
   `ArgumentOutOfRangeException`; `HighlightPrevious` reads `selectables[-1]`
   the same way (*read*). The sample's Inventory menu has a Clear button.
3. **Moving never returns when no item qualifies** (*read*). The loop in
   `HighlightNext`/`HighlightPrevious` ends only when the index equals the
   start *at the loop test*, but a wrap lands on the start inside the body.
   A menu whose only (or every) item is inactive, non-interactable or has a
   non-navigable override, including the current one, spins forever and
   freezes the game.
4. **Two enabled `MenuManager`s double every click** (*probed*). Both
   subscribe to the static `Menu.OnClick`, so one click in one manager's
   menu raised `OnMenuItemClick` twice, both times with that menu; the
   second manager also tries its own connections against the same names.
   `OnMenuItemSelect` has the same shape.
5. **Hovering and clicking don't select** (*probed*). `SelectItemAction`
   doesn't implement `IPointerEnterHandler`, so hovering raises no
   `OnMenuItemSelect` (0 events). `RemoveNavigation` sets
   `Navigation.Mode.None`, which `Selectable.OnPointerDown` requires not to
   be, so a pointer press doesn't select either (selection unchanged). Mouse
   clicks still reach `Button.onClick`. `index.md` says selection happens
   "via pointer hover or navigation".
6. **`activeSelectable` isn't synced with the selection** (*probed*). After
   the `EventSystem` selects `i2` by other means, `Menu.activeSelectable`
   still pointed at `i1`, so the next Down moves from the old index.
7. **Activating a menu overrides every item's `interactable`** (*probed*).
   An item set non-interactable in the Inspector (a greyed-out Continue) is
   `true` after `Activate(true)`, and `Menu.Add` does the same.
8. **`Remove(Selectable)` removes by name** (*probed*): with `x1` and `x2`
   both named "Item 7", `Remove(x1)` left `[x1, x3]`, removing `x2`. The
   sample's random names collide.
9. **A stick is read once per press** (*read*). On the asset path only
    `started` and `canceled` are subscribed. For a stick, `started` fires as
    soon as it leaves the center, with a small vector under the 0.35 dead
    zone; nothing reads the larger value later, so no move is raised until the
    stick is released and pressed again. Keys and d-pads give a full-length
    vector at once. Not checked with a device.
10. **Scaled time stops hold-repeat and `TextArea`** (*read*). Under
    `timeScale == 0`, `Time.time` doesn't advance (no repeat) and
    `Time.deltaTime` is 0 (no scroll). `Time.unscaledTime` and
    `unscaledDeltaTime` would work.
11. **`CycleSelector` throws without text** (*read*). With no `m_text` and no
    `TMP_Text` on its GameObject, or when `Items` or `Index` is set before
    `Start`, `RefreshText` throws. `SelectPrevious` on an empty `Items` sets
    the index to -1, and `Value` then reads `Items[-1]`.

## Verifying a change

1. **Compile**: `Unity -batchmode -nographics -quit -projectPath . -logFile
   <log>`, then search for `error CS`.
2. **Headless probes** (an `-executeMethod` script in `Assets/<Probe>/Editor/`,
   deleted afterward) cover the logic in this document, as the *probed* items
   did: build a `MenuManager` with child `Menu`s and `Button`s in code and
   call the methods. Edit mode doesn't run `Awake`/`OnEnable`, so invoke them
   by reflection (`MenuManager.Awake` and `OnEnable`, `BetterButton` if its
   `m_button` is unset, and the `EventSystem`'s own `OnEnable` before
   assigning `EventSystem.current`, or the selection stays empty). Press
   buttons with `Button.onClick.Invoke()`, input with
   `MenuInput.OnCancel()` and the other public methods, and pointers with
   `ExecuteEvents.Execute`. In the probe's assembly, `Menu` is ambiguous with
   `UnityEditor.Menu`, `BetterButton` is `internal` (get it by name), and
   `Destroy` does nothing, so use `DestroyImmediate` for cleanup (`Remove`
   changes the list but doesn't destroy).
3. **Needs a person in the Editor**: the visuals of an Animator switching
   menus, `ScrollTo` placement, real controllers and sticks (issue 9),
   mouse behavior in a running game, and Cycle Selector's buttons.
