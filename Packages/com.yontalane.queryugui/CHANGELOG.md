# Changelog

## [1.0.8] - 2026.12.15

### Fixed

* A clicked response reports its response text, not its button's label, so a string callback gets a real response even when `OnOverrideChoiceInstantiation` relabels the button; a button with no `TMP_Text` no longer throws on click
* Answering a query within a quarter second no longer re-highlights its button afterward, which took the selection from whatever your callback selected; a new query opened that fast no longer gets the old query's highlight

## [1.0.7] - 2026.12.13

### Added

* Fills the chosen response's index (`QueryEventData.chosenIndex`, Query 1.0.23), so Dialog tells apart responses with the same text

### Changed

* Requires Query 1.0.23
* Documented that closing an unanswered query with `Close()` needs `QueryProcessor.Cancel()` too, now that Query refuses a query while another is open

### Fixed

* Hovering a response with the pointer selects it, so the highlighted response, the select callback and Submit always agree

## [1.0.6] - 2026.07.10

### Changed

* Updated documentation

## [1.0.5] - 2026.04.11

### Added

* Allowed overriding of query choice button instantiation

## [1.0.4] - 2026.04.04

### Changed

* Initiating query with no response deselects all other objects

## [1.0.3] - 2026.04.04

### Added

* Can create Query without giving focus

## [1.0.2] - 2025.12.04

### Added

* Signed package

## [1.0.1] - 2025.08.08

### Changed

* OnLoadedUI delegate now generic across different types of UI.

## [1.0.0] - 2025.08.07

### Added

* Query UI system (using UGUI), formerly part of the Query package, now in its own package.