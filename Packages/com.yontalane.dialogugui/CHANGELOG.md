# Changelog

## [Unreleased]

### Fixed

- Auto Continue advances a line with a sound or voice clip once both the text and the line's sound or voice clip have finished, and still does after a skip; before, it never advanced
- With typing off, a line without responses that follows one with responses enables the continue button; before, the conversation was stuck until the skip button was clicked
- Skip Button and Continue Button may be the same button, as documented: it skips while the text types and continues once the line ends, and is made non-interactable (never hidden) after a line that ends with responses
- Inline images appear in the line text with typing off and when the line is skipped before typing starts, and in the Speaker Field; before, the marker text was hidden and no image was shown
- Skipping after a line has ended does nothing; before, it ran the end of the line again, raising On Display Line a second time and adding a duplicate set of response images
- Pausing twice before unpausing no longer leaves the skip and continue buttons non-interactable
- Starting a line without clicking a response or continuing first no longer leaves the previous line's inline images on screen

## [1.0.17] - 2026.07.10

### Changed

- Updated documentation

## [1.0.16] - 2026.07.05

### Added

- DialogUI.IsPaused pauses/resumes dialog, including the typing effect (and its looping typing sound) if a line is mid-type
- DialogUI.Disable Interaction When Paused option to disable the skip/continue buttons while paused

### Changed

- Requires latest version of Dialog package

## [1.0.15] - 2026.07.05

### Added

- DialogUI clears any placeholder text and portrait on start

## [1.0.14] - 2026.02.07

### Added

- Public property for typing speed
- Delegate event for response button click

## [1.0.13] - 2025.12.04

### Added

- Signed package

## [1.0.12] - 2025.11.14

### Added

- Supports blank dialog text node.

## [1.0.11] - 2025.08.28

### Changed

- IDialogResponder starts with existing LineData rather than creating it new from scratch.

## [1.0.10] - 2025.08.28

### Added

- Option to control continue button's interactable state using the Button.interactable property or the GameObject.activeSelf property.

## [1.0.9] - 2025.08.28

### Added

- IDialogResponder can generate new LineData at runtime.

## [1.0.8] - 2025.08.26

### Changed

- Updated required package versions.

## [1.0.7] - 2025.08.26

### Added

- Set dialog count sample script.

## [1.0.6] - 2025.08.09

### Changed

- Requires updated dependency packages.

## [1.0.5] - 2025.08.07

### Changed

- Using query system that separates backend from display.

## [1.0.4] - 2025.08.07
## [1.0.3] - 2025.08.07
## [1.0.2] - 2025.08.07
## [1.0.1] - 2025.08.07

### Changed

* Requires latest version of Dialog package.

## [1.0.0] - 2025.08.07

### Added

* Dialog UI system (using UGUI), formerly part of the Dialog package, now in its own package.