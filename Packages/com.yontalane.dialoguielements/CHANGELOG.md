# Changelog

## [1.0.13] - 2026.12.13

### Added

- QueryUI: fills the chosen and highlighted response's index (`QueryEventData.chosenIndex`, Query 1.0.23), so Dialog tells apart responses with the same text

### Changed

- Requires Query 1.0.23

## [1.0.12] - 2026.07.10

### Changed

- Updated documentation

## [1.0.11] - 2026.07.05

### Added

- DialogUI.IsPaused pauses/resumes dialog, including the typing effect (and its looping typing sound) if a line is mid-type
- DialogUI.Disable Interaction When Paused option to disable the skip/continue buttons while paused
- DialogPane.SkipButtonInteractable

### Changed

- Requires latest version of Dialog package

## [1.0.10] - 2026.07.05

### Added

- DialogUI clears any placeholder text and portrait on start

## [1.0.9] - 2026.02.07

### Added

- Public property for typing speed
- Delegate event for response button click

## [1.0.8] - 2025.12.04

### Added

- Signed package

## [1.0.7] - 2025.11.14

### Added

- Supports blank dialog text node.

## [1.0.6] - 2025.08.28

### Changed

- IDialogResponder starts with existing LineData rather than creating it new from scratch.

## [1.0.5] - 2025.08.28

### Added

- IDialogResponder can generate new LineData at runtime.

## [1.0.4] - 2025.08.27

### Added

- Option to set DialogPane visibility using style class.

## [1.0.3] - 2025.08.26

### Changed

- Updated required package versions.

## [1.0.2] - 2025.08.26

### Added

- Set dialog count sample script.

## [1.0.1] - 2025.08.25

### Added

* Dialog UI system using UI Toolkit. Works with Yontalane's UIElements and Dialog packages.

## [1.0.0] - 2025.08.09

### Added

* Query UI system using UI Toolkit. Works with Yontalane's UIElements and Query packages.