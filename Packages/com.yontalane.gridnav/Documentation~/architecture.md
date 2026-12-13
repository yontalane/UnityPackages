# Grid Nav: Architecture

How the Grid Nav package is built, for anyone changing its code. For what
`GridNavigator` does and how to call it, read [index.md](index.md); this
document doesn't repeat it.

Grid Nav is one class: a four-direction pathfinder for a 2D grid of cells
that the caller owns. The caller says which cells are walkable through a
callback; `GridNavigator` knows nothing else about the grid. The package is
a single 420-line file plus a sample. What matters most when changing it:
`GridNavigator` calls `nodeIsValid` far more often than the grid has cells
(see [Cost](#cost)), and its search is a flood fill with a path rebuilt by
walking backward, so a change to either half has to keep the other's
assumptions.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.gridnav`; declares `com.unity.inputsystem` 1.14.1 |
| Runtime assembly | `Yontalane.GridNav.Runtime` (`Runtime/`), namespace `Yontalane.GridNav`, no references, all platforms. There is no Editor assembly |
| Sample | `Samples~/GridNavDemo` (namespace `Yontalane.GridNav.Example`), imported through the Package Manager, so it isn't compiled with the package |
| Unity | 6000.0 or later |

**Implicit and unused dependencies.** `GridNavigator` uses only
`UnityEngine` (`Vector2Int`, `Vector2`, `Mathf`). The Input System
dependency is for the sample alone (`GridGenerator` reads `Mouse.current`),
and the sample also uses uGUI (`GridNavAgent`'s `InputField`s), which the
package doesn't declare. The runtime asmdef's `rootNamespace` is
`Yontalane.Dialog`, a copy-paste leftover; the code's namespace is
`Yontalane.GridNav`. Only the IDE's "new script" template reads it.

**Conventions.** The code is organized in `#region`s (structs, delegates,
private variables), every member has an XML doc comment, and private fields
are `m_`-prefixed.

## Who depends on what

Nothing. A search of `Packages/` and `Assets/` finds no use of
`Yontalane.GridNav` outside the package, so every public member can change
without breaking another package. Projects that use the package from
OpenUPM do depend on it, and every version is `1.0.x`: treat `GridNavigator`'s
public members (the constructors, `FindPath`, `FindPathSynchronous`,
`PathCount`, `GetPathNode`, `OnComplete`, `PathingCompleteHandler`) as API.

## How it fits together

A call to `FindPath` or `FindPathSynchronous` runs four private steps in
order on the navigator's own state:

1. **`GenerateGrid`** allocates a fresh `VisitedNode[width, height]`, every
   cell's `visited` set to -1. It runs on every call, so the navigator
   allocates a new array per path.
2. **`SetDistance`** floods outward from the start. `InitialSetup` marks the
   start cell `visited = 0`; then, for `step` from 1 up to the number of
   cells minus one, it scans the whole array and, for each valid cell
   labeled `step - 1`, labels each valid, unlabeled neighbor `step`.
3. **`SetPath`** checks that the end cell is in range, valid and labeled
   above 0, then walks backward from it, one label lower each time, until it
   reaches label 0 (the start). Each step picks among the neighbors
   labeled one lower; the path list is built by inserting at the front.
4. **The result** is `PathCount` and `GetPathNode(i)`, start first, end
   last. `FindPath` also invokes `OnComplete(bool)`; `FindPathSynchronous`
   returns the bool and never invokes it.

The navigator keeps the last path and the visited array between calls, and
one instance isn't safe to share between two searches at once. It's plain
C#, not a `MonoBehaviour`: no `Update`, no coroutine, no threading.

## GridNavigator

`Runtime/GridNavigator.cs`

- **`FindPath` isn't asynchronous.** It runs the whole search inside the
  call and invokes `OnComplete` before returning. A caller can read `PathCount` right
  after `FindPath` returns. `OnComplete` is a public delegate *field*, not
  an `event`: `+=` works, but `=` replaces every other subscriber and
  anyone can invoke it.
- **Grid size is fixed at construction.** The constructors store the size;
  there's no way to resize, so a grid that grows needs a new navigator.
  `nodeIsValid` is expected to return false outside the grid, but the
  search never asks it about cells outside `[0, size)` (the bounds checks
  come first), so the caller's callback needn't range-check.
- **`nodeIsValid` must be pure, fast and stable for the length of a
  search.** It's called for the same cell many times, from `SetDistance`,
  `TestDirection`, `SetVisited`, `FindClosest` and `SetPath`, and the
  search assumes the answers don't change between calls.
- **Step validation is off.** The constructors take `stepIsValid` (for
  walls between two walkable cells) and store it in `m_stepIsValid`, but
  nothing calls it. `TestDirection` has the call commented out in each of
  its four branches. A navigator given a `stepIsValid` that returns false
  everywhere still finds paths, and the callback is never called (probed). The sample's `GridNavAgent.StepIsValid`
  and `GridNode` blockers are written for the feature and have no effect
  either (`GridNode.Awake` clears the blockers, and the line that would
  set them randomly is commented out). Turning it on means calling it from `TestDirection`, which both
  the flood fill (`TestFourDirections`) and the backtrack (`SetPath`) use,
  and for the backtrack the step direction is reversed (it walks from the
  later cell to the earlier one).
- **Four directions only.** Neighbors are tested in the order up, right,
  down, left (`Vector2Int.up` is +y). There are no diagonals and no weights:
  every step costs 1.
- **Which shortest path you get.** All shortest paths have the same length;
  the backtrack picks among the cells one label lower using `FindClosest`,
  which takes the neighbor nearest to the *end* cell by straight-line
  distance, the first in up, right, down, left order on a tie. That bends
  a path toward the straight line to the goal, and a path across an open
  grid comes out as a staircase: from (0,0) to (3,3) it's
  (0,0) (1,0) (1,1) (2,1) (2,2) (3,2) (3,3) (probed).
- **Edge cases** (all probed):
  - Start equal to end is "no path": the end cell's label is 0, and
    `SetPath` requires more than 0. `OnComplete(false)` fires and
    `PathCount` is 0.
  - A start or end cell that `nodeIsValid` rejects is "no path".
  - A failed search clears the previous path: `PathCount` is 0 afterward.
  - A start or end outside the grid throws `IndexOutOfRangeException`, and
    so does a 0-by-0 grid ([Known issues](#known-issues)).
  - An unreachable end (a full wall) is "no path", after the same scan of
    the whole grid as any search.

### Cost

`SetDistance` doesn't keep a frontier. For every step number it scans every
cell and calls `nodeIsValid` on each, and it runs `step` from 1 to
`cells - 1` whether or not anything is left to expand, and without stopping
when it reaches the end. So even a one-step path costs
`cells * (cells - 1)` calls to `nodeIsValid` before the neighbor checks. Measured on an open
grid with the goal next to the start (probed, plain C# with stubbed
`UnityEngine` types):

| Grid | `nodeIsValid` calls | Time |
|---|---|---|
| 20 x 20 | 162,000 | 2 ms |
| 40 x 40 | 2.6 million | 33 ms |
| 80 x 80 | 41 million | 500 ms |

The cost grows with the square of the cell count, and the callback is the
unit: a callback that does a dictionary lookup or reads a component
(the sample's does) multiplies it. A frontier queue, or stopping once the
frontier is empty or the end is labeled, would remove most of it: the
backtrack reads only labels below the end cell's, and those are set by
then. The class comment in the file also suggests A*.

The array allocated per call, and a throwaway `int[cells]` that
`SetDistance` allocates only to read its `Length`, are the other per-search
garbage.

## The sample

`Samples~/GridNavDemo` (`GridGenerator`, `GridNode`, `GridNavAgent`, one
scene). It builds a grid of prefab nodes (`Reset` defaults to 10 x 10). A node is
pathable when `Random.value < m_pathableChance` (default 0.15; the field's
tooltip calls it the likelihood of *blocking*), and (0,0) is always pathable, and a click or typed
coordinate sends the agent along the path one cell per `m_speed` seconds.

- `GridNavAgent` makes its navigator in `Start`, from the generator's array,
  and passes `NodeIsValid` and `StepIsValid`. It keeps `m_startCoord`
  between moves: it's updated to the destination only after a walk
  completes.
- `GridNode.IsPathable` is a material comparison (`sharedMaterial ==
  pathableMaterial`), so the sample's pathability lives in the renderer.
  `NodeIsValid` reads it for every call in [Cost](#cost).
- The coordinates the user types into the two `InputField`s aren't
  range-checked, so an out-of-range value reaches `FindPath` and throws.
- `GridNode` has an unused `using UnityEngine.UIElements;`.

## Known issues

Found while writing this document and not yet fixed. Remove an entry in the
release that fixes it.

- **A start or end outside the grid throws.** `SetPath` reads
  `m_visitedNodes[m_endCoord.x, m_endCoord.y]` on its second statement,
  before the bounds test that follows it, and `InitialSetup` indexes the
  start the same way. `IndexOutOfRangeException` for any coordinate with a
  negative or too-large part, and for any search on a 0-by-0 grid (probed).
  The sample's typed-coordinate fields reach this.
- **The `rootNamespace` of the runtime asmdef is `Yontalane.Dialog`**, not
  `Yontalane.GridNav` (read).

## Verifying a change

Grid Nav has no automated tests; its one test scene is the sample.

1. **Compile** in batch mode with the Editor version in
   `ProjectSettings/ProjectVersion.txt`
   (`Unity -batchmode -nographics -quit -projectPath <repo> -logFile <log>`)
   and search the log for `error CS`. The sample is under `Samples~`, so
   this doesn't compile it; import it into a scratch project, or read the
   sample's calls into `GridNavigator` by hand, when a public member changes.
2. **Logic** can be checked without Unity at all. `GridNavigator.cs` needs
   only `Vector2Int` (with `up`, `right`, `down`, `left`, `+`, an implicit
   conversion to `Vector2`), `Vector2.Distance` and `Mathf.Infinity`, so a
   small console project with stubs for those and the file linked in runs
   thousands of searches per second. That's how the figures above were
   measured. Cases worth keeping in a check: start equal to end, start or
   end invalid, a full wall, a wall with one gap, an adjacent goal on a
   large grid (the call count), and out-of-range coordinates.
3. **The sample's visuals and input** (highlight, click to move, the gizmo
   line) need a person in the Editor.
