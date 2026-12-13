# Layout Tilemap: Architecture

How the Layout Tilemap package is built, for anyone changing its code. For
what each component does and how to use it, read [index.md](index.md); this
document doesn't repeat it.

Layout Tilemap turns a 2D `UnityEngine.Tilemaps` level into a 3D scene at
runtime. A designer paints a Grid with one or more Tilemaps, names the tiles,
drops marker objects on it, and saves it as a prefab in a `Resources` folder.
`MapBuilder.LoadMap` instantiates it, replaces each tile and each marker with
a same-named prefab from `Resources`, hands the caller a `MapData` describing
what it built, and destroys the 2D map. The package is about 1,000 lines:
one 550-line builder, a few small components, and an Editor assembly that
holds only a settings page and a property drawer. What matters most when
changing it: tiles and entities are placed by **two different pieces of
coordinate code** that agree only for a Grid with the XZY cell swizzle, a cell
size of 1, and a map parent at the origin ([Coordinates](#coordinates)),
which is the only setup its sample covers.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.layouttilemap`; declares `com.yontalane.core` 1.0.40, `com.unity.2d.tilemap` 1.0.0 and `com.unity.inputsystem` 1.14.1 |
| Runtime assembly | `Yontalane.LayoutTilemap.Runtime` (`Runtime/`), namespace `Yontalane.LayoutTilemap`, references Core's runtime assembly and `Unity.2D.Tilemap.Editor`, all platforms |
| Editor assembly | `Yontalane.LayoutTilemap.Editor` (`Editor/`), namespace `YontalaneEditor.LayoutTilemap`, references the runtime assembly, Editor platform only |
| Sample | `Samples~/LayoutTilemapDemo` (namespace `Yontalane.Demos.LayoutTilemap`), imported through the Package Manager |
| Unity | 6000.0 or later |

**Implicit and unused dependencies.**

- The runtime code compiles against `UnityEngine.TilemapModule`
  (`Tilemap`, `Grid`, `TileBase`) and `UnityEngine.CoreModule`; the built-in
  Tilemap module isn't declared in `package.json`. `com.unity.2d.tilemap` is
  the package that adds the Tile Palette for painting.
- The runtime asmdef references the GUID of `Unity.2D.Tilemap.Editor`, an
  **Editor-only** assembly, and the compiler's response file for the runtime
  assembly lists it. No runtime type uses it. What a player build does with a
  runtime assembly that references an Editor-only one hasn't been checked
  ([Known issues](#known-issues)).
- Input System is declared for the sample alone (`Player` uses
  `PlayerInput`). Neither assembly references it.
- Editor code lives in the runtime assembly in two places: all of
  `LayoutTilemapSettings.cs`, and `MapEntity.OnDrawGizmos`, are wrapped in
  `#if UNITY_EDITOR`. They're there because the Editor assembly depends on the
  runtime one, not the reverse, and the gizmo needs the settings.
- `Editor/LayoutTilemapSettings.uss` is in the Editor folder and no code
  loads it.

**Conventions.** Components carry `[AddComponentMenu("Yontalane/Layout Tilemap/…")]`
and `[DisallowMultipleComponent]`; serialized fields are private,
`m_`-prefixed, with a `[Tooltip]`. Almost everything public is a data
struct or a component with no behavior of its own, and `MapBuilder` is the
only class that does work.

## Who depends on what

No other package depends on Layout Tilemap. Layout Tilemap depends on Core
for one type:

| Core type | Used for |
|---|---|
| `SerializableDictionary<T, U>` | `MapPropertyDictionary` subclasses it with `string` keys and `MapPropertyValue` values; every `MapProperties` component serializes one, and `EntityData.properties` and `MapData.properties` expose it. Core's architecture doc records that its field names (`m_keys`, `m_values`) are a serialization contract, which this package's saved Grid prefabs depend on. The package calls only `TryGet`, but its callers get Core's whole API, including its non-unique keys |

Every version is `1.0.x`, so nothing signals a breaking change: treat
`MapBuilder`, the data structs, `TileDataCollection`, the three components
and `MapUtilities.MapLocalToGridLocal` as API. A search of `Packages/` and
`Assets/` finds no other use of `Yontalane.LayoutTilemap`.

## How it fits together

`MapBuilder.LoadMap` is synchronous. Everything below happens inside the
call, and the callback is invoked just before it returns.

1. **Find a Grid.** Three overloads: `LoadMap(callback)` uses the
   `m_mapToLoad` field; `LoadMap(callback, name)` calls
   `Resources.Load<Grid>(name)` (falling back to `m_mapToLoad` for an empty
   name), instantiates the prefab and renames the instance to `name`;
   `LoadMap(callback, grid)` takes a Grid directly. The first two end in the
   third. A missing prefab or a null grid logs an error and returns **without
   calling the callback**.
2. **Instance or prefab.** The Grid overload instantiates its argument when
   `grid.gameObject.scene` is invalid or has an empty name (a prefab asset,
   or an object in an unsaved scene), or when the scene's name equals the
   grid's name ([Known issues](#known-issues)). Otherwise it builds from the
   object it was given, **and destroys it at the end**. Either way the
   instance's position, rotation and scale are reset to origin, zero, one.
3. **One pass per Tilemap**, in the order `GetComponentsInChildren<Tilemap>`
   returns them (hierarchy order, inactive objects skipped). The first
   Tilemap's `cellBounds` become the map's origin, `m_gridBounds`.
   For each Tilemap:
   - A new list is added to the `TileDataCollection`, and a container
     GameObject named after the Tilemap is created under the map parent,
     marked static, at the offset between this Tilemap's bounds and the first
     one's.
   - **Tiles.** Every cell in the bounds becomes a `TileData` (`exists`
     false for an empty cell). For a tile that exists, if `m_loadTileResources`
     is on, a prefab named after the *tile asset* (`TileBase.name`) is
     instantiated under the container. The cell also grows the map's bounds.
   - **Entities.** Each `MapEntity` under the Tilemap becomes an `EntityData`
     (name, position, rotation, optional collider bounds, its properties).
     If `m_loadEntityResources` is on, a prefab named after the *GameObject*
     is instantiated under the map parent, and `EntityData.gameObject` is it.
   - **Persistent objects.** Each `PersistentObject` under the Tilemap is
     cloned under the map parent, keeping its rotation, scale and static flag.
4. **Destroy and report.** `mapData.mapParent` is set, the source Grid is
   destroyed with `Destroy`, and the callback gets the `MapData`. `Destroy`
   is deferred to the end of the frame, so inside the callback the source
   Tilemaps, `MapEntity` components and persistent originals still exist,
   and `EntityData.entity` is a live reference that turns null after the
   frame. Everything else in `MapData` is plain data and survives.

If the map parent field is empty, `LoadMap` assigns the builder's own
transform to it and keeps it, so a later `LoadMap` on the same builder
builds under that transform too. Nothing clears a previous build: loading
twice into one parent leaves both maps in it.

## MapBuilder

`Runtime/MapBuilder.cs`

- **Scratch state lives in fields.** The Tilemap array, the current tile,
  prefab and instance, the bounds and the offsets are all private fields,
  not locals. `LoadMap` isn't reentrant; a callback that calls `LoadMap` is
  safe only because the callback runs after the last use of those fields.
- **Prefab lookup** (`CreateObject`) is shared by tiles and entities: one
  `Resources.Load<GameObject>(name)` by exact name, cached in
  `m_loadedPrefabs` for the life of the component. A tile and an entity with
  the same name get the same prefab. **A name with no prefab is silent**:
  `CreateObject` returns null with no log and doesn't cache the miss, so a
  misspelled tile builds nothing and every cell using it repeats the
  `Resources.Load`.
- **Created objects are forced to scale one.** `CreateObject` sets
  `localScale = Vector3.one`, so a prefab's own scale is discarded for
  tiles and entities; only persistent objects keep scale. Rotation is
  `Vector3.zero` for tiles and the source entity's `localEulerAngles` for
  entities.
- **Tilemap z layers are ignored.** `GetTilesBlock(bounds)` returns one
  entry per cell per layer, and the code indexes it as
  `x + y * size.x`, so only the lowest z layer of each Tilemap is read.
- **What an entity needs.** Its prefab is found by `entity.name`, so a
  duplicate named `Blue (1)` finds nothing. `entityData.gameObject` is null
  when the prefab is missing or entity resources are off, and the sample
  `GameManager` dereferences it unguarded. A `MapEntity` that also carries a
  `PersistentObject` is both built and cloned.
- **Entity bounds.** If the entity has a `Collider`, `hasBounds` is true and
  `bounds` runs from `collider.bounds.min` to `max`, each converted into the
  Tilemap's local space and then through `MapLocalToGridLocal`. That goes
  through `LocalToCell`, so both corners snap to a cell origin and a
  collider that ends partway into a cell loses that cell. Without a
  collider the bounds is a zero-size box at the entity's position.
  The code reads `collider.bounds` right after instantiating the Grid;
  whether the value is current then, without a physics sync, hasn't been
  checked in Play mode.
- **Entity position and bounds snap to cells.** An entity at local `(2.7, 0,
  1.3)` in a Tilemap with unit cells reports position `(2, 0, 1)` (probed), the
  same as the tile in cell `(2, 1)`. The `localPosition` and `eulerAngles`
  fields are raw. Tile positions are cell origins too (`CellToWorld`, no
  half-cell offset).
- **`TileData.worldPosition`, `EntityData.position` and `MapData.bounds`**
  are not world positions. They're positions in the *map's own frame*: the
  frame whose origin is the first Tilemap's lowest cell, before the map
  parent's transform ([Coordinates](#coordinates)). Their XML comments call
  them world positions.
- **`MapData.bounds`** is built tile by tile from `new Bounds(tilePosition,
  tilemap.cellSize)` and is wrong in four ways ([Known issues](#known-issues)).

### Coordinates

There are two independent position calculations. Anything that changes one
must change the other.

**Tiles** use Unity's own conversion: for the cell at index `(x, y)` in the
Tilemap's bounds, `tilemap.CellToWorld(new Vector3Int(x, y, 0))`. The index
is relative to *that Tilemap's* lowest cell, so a Tilemap whose bounds start
at cell `(3, 2)` has its first tile at `(0, 0)`. It places the prefab at that
position, under a container GameObject placed at `(offset.x, offset.z, offset.y)`,
where `offset` is this Tilemap's bounds position minus the first Tilemap's.
The container uses `transform.position` (a world position, set after
parenting).

**Entities and persistent objects** use `MapUtilities.MapLocalToGridLocal(tilemap,
localPosition, firstTilemapBounds, swizzle)`:

1. `tilemap.LocalToCell(localPosition)` gives a cell.
2. `a.x = tilemap.localPosition.x + (cell.x - bounds.xMin) * cellSize.x`;
   `a.y = tilemap.localPosition.z + (cell.y - bounds.yMin) * cellSize.y`;
   `a.z = tilemap.localPosition.y + (cell.z - bounds.zMin) * cellSize.z`. Note
   the y and z of the Tilemap's own offset are swapped.
3. The result is `a` rearranged by the Grid's `cellSwizzle` (a six-way
   `switch`).

For the XZY swizzle, with a cell size of 1 and all Tilemaps at the Grid's
origin, both calculations give the same point, which is the only case the
package's sample covers. Probed with two Tilemaps (the second one's bounds
starting at cell (3, 2)):

| Setup | Tile prefab (second Tilemap) | Entity in the same cell |
|---|---|---|
| XZY, cell size 1 | (3, 0, 2) | (3, 0, 2) |
| XZY, cell size 2 | (3, 0, 2) | (6, 0, 4) |
| XYZ, cell size 1 | (3, 0, 2) | (3, 2, 0) |

The container's offset is in cells (`BoundsInt` converted to `Vector3`, never
multiplied by `cellSize`) and its axis order is fixed at XZY, while
`MapLocalToGridLocal` scales by cell size and honors the swizzle. For the
first Tilemap the offset is zero, so a single-Tilemap map is right in all
three setups.

**The map parent.** Entities and persistent objects are parented to the map
parent and positioned with `localPosition`, so they follow the parent's
position, rotation and scale. Tile containers are parented to it too, but
their `position` is set in world space, so they don't. With the map parent
at `(10, 0, 0)`, a tile prefab came out at world `(0, 0, 0)` and the entity
in the same cell at `(11, 0, 0)` (probed).

`MapLocalToGridLocal` is public and takes the bounds as an argument, so a
game can convert a point in a source Tilemap itself. It throws away
everything within a cell: it returns the *cell's* position.

## Data types

`Runtime/MapBuilder.cs` (declared at its top)

- **`TileData`, `EntityData`, `MapData`** are structs (value copies; a
  caller that keeps a `MapData` keeps its `List<EntityData>` and
  `TileDataCollection` by reference). `EntityData.entity` is the source
  component, destroyed at the end of the frame ([How it fits
  together](#how-it-fits-together)); `properties` is the same dictionary object
  the component held, which stays valid.
- **`TileDataCollection`** is a list of Tilemaps, each a list of rows, each a
  list of `TileData`: `[tilemap][row = y][column = x]`, row and column
  counted from the Tilemap's own lowest cell. The builder adds every row and
  every cell, empty ones included, so each Tilemap is rectangular and an
  empty cell is `exists = false` with a null name. Indexes aren't comparable
  between Tilemaps whose bounds differ.
  - Out-of-range reads return `-1` counts, `default`, or `false`; the
    exception is a negative column index: `TryGetTileData` only compares the
    column to the row's count, so `-1` passes and the list read throws
    `ArgumentOutOfRangeException` (probed).
  - `GetNamesArray` and `GetExistArray` return `[x, y]` arrays sized to the
    longest row by the row count, built by calling a lambda per cell. An
    out-of-range Tilemap index returns null.
  - The `Add*` methods create the Tilemap and row they need if none exists.
- **`MapPropertyValue`** holds one value of every type at once, plus a
  `type` tag; nothing enforces that only the tagged field is read, so
  `properties.TryGet("Tilt", out v) && v.boolValue` works for a property
  whose type is `Bool` and silently returns false for one that isn't.
  `MapPropertyDictionary` is Core's dictionary, so duplicate keys are
  possible and `Get` returns the first.

## Authoring components

- **`MapEntity`** requires `MapProperties` and caches it lazily. Its only
  other member is the Scene-view gizmo (`OnDrawGizmos`, Editor only): nested
  wire spheres around the position, a line and a sphere at the end of
  `transform.forward`, and the collider's box. It draws dozens of wire
  spheres per entity per repaint. Its settings come from
  `LayoutTilemapSettings.instance.GetData(name)`.
- **`MapProperties`** wraps one `MapPropertyDictionary`. One on the Grid's
  root becomes `MapData.properties`; `MapEntity` requires one, which becomes
  `EntityData.properties`. A Grid with none gets a new empty dictionary.
  Nothing reads one on a plain Tile or Tilemap.
- **`PersistentObject`** is a tag. Its object is cloned whole, subtree
  included, so any component on it comes along.

## Editor

`Editor/`, plus `Runtime/LayoutTilemapSettings.cs`.

- **`LayoutTilemapSettings`** is a `ScriptableSingleton` stored at
  `ProjectSettings/LayoutTilemapSettings.asset` in the consuming project.
  `defaultData` is the gizmo style;
  `specialCaseData` is a list of name-to-style overrides. `GetData(name)`
  returns the first entry whose `name` **contains the entity's name** (the
  test is `namedData.name.Contains(name)`, so the entry's name has to contain
  the entity's, not the other way round). An entity `Bluefellow (1)` doesn't
  match an entry `Bluefellow`; entity `Blue` does, and so does an empty name
  (probed).
- **`LayoutTilemapSettingsProvider`** adds Project Settings > Yontalane >
  Layout Tilemap. It makes a cached `Editor` for the singleton, draws its
  default Inspector and calls `Save()` on any change.
- **`MapPropertyValueDrawer`** is internal. It draws the `type` enum in the
  left half of the row and one field, picked by comparing the enum's name
  string, in the right half. It finds fields by name (`stringValue`,
  `floatValue`, …), so renaming a `MapPropertyValue` field breaks it, and
  also loses saved data.

## The sample

`Samples~/LayoutTilemapDemo`: a scene, a `Map` prefab under
`Maps/Resources` (a Grid with the **XZY** swizzle and cell size
`(1, 1, 0)`, two entities named `Bluefellow` and `Redfellow`), tile assets
and palette under `Maps/Tiles`, and prefabs named after them
(`Dirt`, `Grass`, `Rock`, `Water`, `Tile`, `Bluefellow`, `Redfellow`) under
`Resources`. `GameManager` calls `LoadMap` in `Start` and tilts every entity
whose `Tilt` property is true; `Player` moves with `PlayerInput`. It's the
only configuration that's been exercised by hand.

## Known issues

Found while writing this document and not yet fixed. Remove an entry in the
release that fixes it. Each is marked *probed* (reproduced in an Edit-mode
batch run) or *read*.

- **`MapData.bounds` is wrong** (probed, except where noted). It starts as a
  default `Bounds` at the origin, and only the very first cell of the first
  Tilemap ever replaces it, so any map whose first cell is empty has bounds
  that include the world origin. Each tile's box is centered on its cell's
  origin corner, not its center, so the box extends half a cell past the
  low edges. The tile positions fed to it have no container offset, so
  tiles on a second Tilemap are counted at positions relative to that
  Tilemap's own corner. And
  the box size is `Tilemap.cellSize` in Grid order, not swizzled, so on an
  XZY Grid the height and depth are the wrong axes (read; the sample's cell
  size `(1, 1, 0)` gives zero depth).
- **A second Tilemap's tile prefabs are offset wrongly** unless the Grid is
  XZY with a cell size of 1: the container offset ignores `cellSize` and
  assumes XZY, so tiles and entities of that Tilemap disagree (probed, table
  in [Coordinates](#coordinates)).
- **Tile containers ignore the map parent's transform** while entities and
  persistent objects follow it (probed for entities; persistent objects use
  the same `localPosition` code, read).
- **A scene named like the map re-instantiates it and leaks the first
  instance.** `LoadMap(callback, name)` instantiates the prefab, and the Grid
  overload then compares the instance's scene name with the grid's name. With the
  open scene named the same as the map, it cloned the
  instance again: `MapData.name` came out `<name>(Clone)` and the first
  instance stayed in the scene (probed). The same clause applies to an
  instance a caller passes in. An unsaved scene (empty name) clones too,
  which leaves the caller's own object behind.
- **`TryGetTileData` and `GetTileData` throw for a negative column index**
  instead of returning false or `default` (probed). The XML doc says out of
  range returns `default`.
- **`LayoutTilemapSettings.GetData` matches names backward**: the entry's
  name must contain the entity's name, so `Blue` and the empty string match
  an entry `Bluefellow` and `Bluefellow (1)` doesn't (probed).
- **The runtime asmdef references `Unity.2D.Tilemap.Editor`**, an
  Editor-only assembly that nothing in the runtime code uses (read: the GUID
  resolves to that assembly, and the compiler's response file lists it). Not
  checked in a player build.
- **`TileData.worldPosition` and `EntityData.position` aren't world
  positions**, though their XML comments say so. They're in the map's frame,
  before the map parent (probed: parent at `(10, 0, 0)`, entity `position`
  `(1, 0, 0)`, instance at world `(11, 0, 0)`).
- **`Editor/LayoutTilemapSettings.uss` is unused** (read).

## Verifying a change

Layout Tilemap has no automated tests; its test scene is the sample.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`. The sample is under `Samples~`, so it
   isn't compiled; its two scripts are small enough to check by reading when a
   public member changes.
2. **`LoadMap` can be run headless in Edit mode** with a throwaway
   `[MenuItem]` script run through `-executeMethod`, which is how the probed
   results above were made:
   - Build a scene in code: a `Grid` (set `cellSwizzle` and `cellSize`), child
     Tilemaps with tiles from `ScriptableObject.CreateInstance<Tile>()` named
     as the prefabs, and child `MapEntity` objects.
   - **Call `Tilemap.CompressBounds()` on each Tilemap.** `cellBounds` includes
     the cell `(0, 0)` until it's compressed, so a Tilemap built in code
     doesn't have the bounds a painted one saved from the palette would.
   - Save empty prefabs named like the tiles and entities into a temporary
     `Resources` folder, and refresh the AssetDatabase.
   - Add a `MapBuilder`, call `LoadMap(callback, grid)` with the scene
     instance, and log `TileData`, `EntityData`, `MapData.bounds` and the
     built objects' world positions in the callback.
   - `Destroy` logs an error in Edit mode and leaves the source Grid in the
     scene, so remove it (and the built objects) with `DestroyImmediate`
     between cases. Delete the temporary assets afterward and restore
     `UnityPackages.slnx` if the batch run rewrote it.
   - Scene-name behavior needs a saved scene with the map's name.
3. **Sample and Scene-view behavior** (the gizmos, the Project Settings page,
   the property drawer, the demo's movement, anything depending on
   `collider.bounds` right after instantiation) needs a person in the Editor,
   and a Play-mode check for the collider bounds.
