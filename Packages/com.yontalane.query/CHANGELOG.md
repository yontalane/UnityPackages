# Changelog

## [1.0.23] - 2026.12.13

### Added

- QueryProcessor: `IsOpen` reports whether a query is open, and `Cancel()` ends one without an answer (raising On Query End with an empty response)
- QueryProcessor: the overloads whose callback takes the chosen response as a string accept an optional `selectCallback`, like the others
- QueryEventData: `chosenIndex` gives the chosen response's index, so two responses with the same text can be told apart. QueryUI (obsolete) fills it; a custom `IQueryUI` that doesn't still gets the first response with the chosen text

### Changed

- Requires Core 1.0.49, whose pointer-hover support the obsolete QueryUI's hover fix needs
- QueryProcessor: starting a query while another is open is refused with a warning, instead of replacing it and dropping its callbacks. A query closed without an answer (for example with QueryUI's `Close()`) must now be ended with `QueryProcessor.Cancel()`
- QueryProcessor: a query started without an `id` has an empty `Id`, instead of reusing the previous query's
- Documented the Inspector events, the default `Id` and the string-callback overloads

### Fixed

- QueryUI (obsolete): closing the query, or opening another, cancels the pending delayed highlight so it can't select a button of the wrong query
- QueryUI (obsolete): a clicked response reports its response text, not its button's label
- Declared the uGUI package (which includes TextMeshPro) as a dependency, which the obsolete QueryUI needs
- Removed the unused Input System reference and dependency
- QueryProcessor: `On Query End` fires before the query's callback, so a callback that opens another query sees that query's `On Query Start` after it
- QueryProcessor: starting a query in a scene with no QueryProcessor logs "not properly set up" instead of throwing
- QueryUI (obsolete): hovering a response with the pointer selects it, so the highlighted response, the select callback and Submit always agree

## [1.0.22] - 2026.07.10

### Changed

- Updated documentation

## [1.0.21] - 2026.04.17

### Added

- Inspector-accessible QueryProcessor event delegates

## [1.0.20] - 2026.04.04

### Added

- More variations of the query initialization function

## [1.0.19] - 2025.12.04

### Added

- Signed package

## [1.0.18] - 2025.08.08

### Change

- OnLoadedUI delegate now generic across different types of UI.

## [1.0.17] - 2025.08.07

### Change

- Separating query UI into separate package.

## [1.0.16] - 2025.07.25

### Change

- Supporting Unity 6+.

## [1.0.15] - 2025.02.20

### Fixed

* InitiateWithDescription() now works.

## [1.0.14] - 2025.02.20

### Added

* Initiate query function with description parameter.

## [1.0.13] - 2025.02.20

### Added

* Optional description text.

## [1.0.12] - 2024.05.29

### Fixed

* Response button rotation is zeroed out on instantiation.

## [1.0.11] - 2024.05.19

### Fixed

* Query response button uses explicit navigation even if there's only one button.

## [1.0.10] - 2024.05.17

### Added

* Optionally different prefab for primary response button.

## [1.0.9] - 2024.04.25

### Added

* Added a variant of the query call function to serve as an alert dialog.

# Changelog

## [1.0.8] - 2023.07.28

### Fixed

* Removed broken using statement on script.

## [1.0.7] - 2023.03.04

### Added

* Can set initially selected response.

## [1.0.6] - 2023.02.24

### Added

* Optional callback on select response.

## [1.0.5] - 2023.02.07

### Added

* Returning more data on callback.

## [1.0.4] - 2023.01.28

### Changed

* Made OnClickResponse public.

## [1.0.3] - 2023.01.21

### Fixed

* Refreshing layout group height upon showing.

## [1.0.2] - 2023.01.21

### Added

* Added option to show/hide window using GameObject.SetActive(), Animator, or do nothing.

## [1.0.1] - 2022.12.30

### Changed

* Switched to Text Mesh Pro.

## [1.0.0] - 2021.12.28

### Added

* Query
