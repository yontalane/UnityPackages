# Changelog

## [1.0.114] - 2026.12.14

### Added

- Node levels: the number of `#` before a node's name is its level (`## Leave` is `Leave` at level 2), stored in `NodeData.level`. Use levels to mark out sections of a script, such as volumes, chapters and scenes
- A node with no lines passes straight on to the next node in the script, so headings can sit one above another (`### Volume 1`, `## Chapter 1`, `# Intro`)
- `DialogProcessor.TryJumpToNode(nodeName)` and `TryJumpToNode(nodeName, level)` jump a running dialog to the start of a node
- `DialogProcessor.TryGetCurrentNode` gives the node the dialog most recently entered, at any level or at a given level, and stays readable after the dialog ends until the next one starts
- `InitiateDialogAt(nodeName, level, lineIndex)` and `InitiateDialogAt(speaker, nodeName, level, lineIndex, onExitDialog)` on both agents
- `DialogProcessor.DialogState.level`

### Changed

- Requires Core 1.0.49
- A node name with no `#` (in a link, a response, a query, `==>`, an agent's start node or the API) finds a level-1 node first, then a node of any level by that name, fewest `#` first. A name with `#` finds only a node at exactly that level. Links in existing scripts keep reaching the same nodes
- A line starting `##` now makes a node named without the `#`s, at level 2, where before it made a node whose name started with `#`. Code that reached such a node by passing `"#Leave"` to the API now passes `"##Leave"`, or `"Leave"` with level 2. Links and names in JSON now read leading `#` as a level too, so a JSON node whose name starts with `#` can't be reached

## [1.0.113] - 2026.12.14

### Changed

- `package.json` now declares uGUI (`com.unity.ugui` 2.0.0, which includes TextMeshPro), which Dialog already needed, so the Package Manager won't let a project remove it out from under Dialog

### Fixed

- DialogProcessor: a line with `exit` and no speaker or text exits instead of advancing
- DialogProcessor: `InitiateDialogAt` clamps its line index, and does nothing for an agent with no nodes
- DialogProcessor: a line builder on a node's last line ends the conversation instead of throwing
- ScriptableDialogAgent: the line builder passes the line to its listeners instead of `null`
- TextDataConverter: an empty link target (`- Yes =>`) loads as no link instead of failing the whole script
- TextDataConverter: `IF FUNCTION:` keeps everything after the first comma as its parameter
- TextDataConverter: scripts with CRLF line endings no longer leave `\r` in joined (`--`) lines
- DataStorage: `ExportToText` writes `delimiterA` between a key and its value, so it round-trips with `ImportFromText`
- DialogUI (obsolete): the skip and continue tooltips say they must be different buttons, and `Start` warns if they're the same
- DialogUI (obsolete): pausing twice no longer leaves the skip and continue buttons disabled
- TextDataConverter: `==> NODE` sets the start node (it was read as `> NODE` and ignored), and a script converted again keeps its own start unless the agent names one
- TextDataConverter: keywords are recognized only in their full form, so speaker names such as `Countess` and `???` are spoken lines, and a response may contain a colon. This changes how such lines parse: a line that used to be dropped or misread may now appear in the dialog
- TextDataConverter: a line starting with `\` is always a spoken line, so a speaker can be named like a keyword (`\Do: Re`)
- TextDataConverter: a line the parser skips logs a warning naming the script and line number
- DialogProcessor: `KillDialog` with no conversation running does nothing, instead of repeating the last exit's events and callback
- DialogProcessor: a conversation started within 0.15 s of another's exit, for example from its exit callback, stays active
- DialogProcessor: `Math` and `Compare` read and write numbers with the invariant culture, so `1.5` means the same on every system. A value saved on a system that uses a decimal comma reads differently afterward
- DialogUI (obsolete): Auto Continue continues once the text and the line's sound or voice clip have finished
- DialogUI (obsolete): with typing off, a line ignores the previous line's response buttons, so a line with no responses shows the continue button, and the highlighted response is one of the line's own
- DialogProcessor: `ifDialogCount` accepts `<=`, `>=`, `!=` and `==` as well as `<`, `>` and `=`, so `COUNT >= 3 => X` in the text format works. A test that can't be read is false, with a warning, instead of making the jump after it run every time
- DialogProcessor: the current agent's Inline Image Replacement Info reaches the UI whether or not the agent is in the processor's Responders list, so a ScriptableDialogAgent's images work
- DialogUI (obsolete): skipping after a line has ended no longer ends the line again, which doubled its response images and its On Display Line event
- DialogUI (obsolete): inline images appear in the line text with typing off and when the line is skipped before typing starts, and in the speaker field, where until now the marker text was hidden and no image was shown

## [1.0.112] - 2026.12.13

### Changed

- Requires Query 1.0.23

### Fixed

- DialogProcessor: a query's response is found by its index, not its text, so two responses with the same text each lead to their own node, and a response whose keywords change before it's answered still advances
- DialogProcessor: a dialog that ends while its query is open, for example through `KillDialog`, cancels that query, so Query doesn't refuse every query after it

## [1.0.111] - 2026.07.10

### Changed

- Updated documentation

## [1.0.110] - 2026.07.05

### Changed

- DialogProcessor.IsPaused is now internal; pausing dialog is now controlled via IsPaused on your IDialogUI implementation (e.g. DialogUI in the DialogUGUI/DialogUIElements packages)

## [1.0.109] - 2026.07.05

### Added

- DialogUI clears any placeholder text and portrait on start

## [1.0.108] - 2026.07.05

### Added

- DialogProcessor.IsPaused pauses/resumes dialog before it starts or between lines

## [1.0.107] - 2026.04.16

### Added

- Added overflow check on DialogProcessor query response

## [1.0.106] - 2026.04.16

### Added

- Added overflow check on DialogProcessor query response

## [1.0.105] - 2026.04.16

### Fixed

- DialogProcessor resetting line to 0 when InitiatingAt

## [1.0.104] - 2026.04.16

### Fixed

- DialogProcessor trying to use Instance.Agent before initialized

## [1.0.103] - 2026.04.16

### Fixed

- DialogAgent was not InitiatingAt() in DialogProcessor 

## [1.0.102] - 2026.04.16

### Added

- Overloads for DialogAgent.InitiateDialogAt()

## [1.0.101] - 2026.04.16

### Added

- Can initiate dialog at non-starting node and line

## [1.0.100] - 2026.04.04

### Added

- Can set initially selected query response from dialog text script.

## [1.0.99] - 2026.03.10

### Added

- Option to get the current dialog state with the most recent text line.

## [1.0.98] - 2026.03.09

### Added

- Can set the current dialog state.

## [1.0.97] - 2026.03.09

### Added

- Can retrieve information about current dialog state.

## [1.0.96] - 2026.02.28

### Changed

- Changed the name of the obsolete Dialog UI

## [1.0.95] - 2026.02.07

### Fixed

- Confirming DataStorage exists before doing anything with it

## [1.0.94] - 2026.02.07

### Fixed

- Wrapping dialog data list in struct for export to JSON

## [1.0.93] - 2026.02.07

### Fixed

- Returned false when trying to get valid dialog data var

## [1.0.92] - 2026.02.07

### Changed

- Changed how DataStorageVars are serialized

## [1.0.91] - 2026.02.07

### Changed

- Changed how DataStorageVars are serialized

## [1.0.90] - 2026.02.07

### Changed

- Changed how DataStorageVars are serialized

## [1.0.89] - 2026.02.06

### Fixed

- Made DataStorage serializable

## [1.0.88] - 2026.02.06

### Added

- More access to dialog data storage

## [1.0.87] - 2026.02.06

### Added

- Can export dialog vars to custom text format

## [1.0.86] - 2026.02.06

### Fixed

- Null checking DataStorage.Vars 

## [1.0.85] - 2025.12.04

### Added

- Signed package

## [1.0.84] - 2025.11.22

### Added

- DialogPorcessor supports inline variables

## [1.0.83] - 2025.11.22

### Fixed

- Fixed notation in text-based dialog to allow for equal sign in parameter

## [1.0.82] - 2025.11.22

### Fixed

- Fixed notation in text-based dialog to allow for equal sign in parameter

## [1.0.81] - 2025.11.22

### Added

- Arithmatic functions in DialogProcessor

## [1.0.80] - 2025.11.14

### Added

- Supports blank dialog text node.

## [1.0.79] - 2025.08.28

### Changed

- IDialogResponder starts with existing LineData rather than creating it new from scratch.

## [1.0.78] - 2025.08.28

### Added

- IDialogResponder can generate new LineData at runtime.

## [1.0.77] - 2025.08.26

### Added

- Added ability to add to dialog count value.

## [1.0.76] - 2025.08.26

### Added

- Added ability to set dialog count value.

## [1.0.75] - 2025.08.07

### Fixed

- Dialog text displayed for one frame.

### Changed

- Using query system that separates backend from display.

## [1.0.74] - 2025.08.07

### Changed

- DataStorage does not seek list by ref.

### Added

- DataStorage can return pairs as dictionary.

## [1.0.73] - 2025.08.07

### Added

- Added back functionality to DataStorage class.

## [1.0.72] - 2025.08.07

### Changed

- This package's obsolete DialogUI implements the IDialogUI interface.

## [1.0.71] - 2025.08.07

### Changed

- Marked this package's DialogUI class as obsolete; transitioning to the DialogUGUI package.

## [1.0.70] - 2025.08.07

### Changed

- Moved display UI to a separate package

## [1.0.69] - 2025.07.30

### Added

- Inline images

## [1.0.68] - 2025.07.27

### Fixed

- Skipping line does not show all text

## [1.0.67] - 2025.07.27

### Fixed

- Dialog breaks when receiving an empty portrait name

## [1.0.66] - 2025.07.27

### Changed

- UI uses maxVisibleCharacters for cleaner line wrapping
- Supports standard rich text tag notation

## [1.0.65] - 2025.07.27

### Added

- Fields and methods from MonoBehaviour DialogAgent now in ScriptableDialogAgent as well

## [1.0.64] - 2025.07.26

### Added

- Can import and export dialog data

### Changed

- Dialog storage data format (behind the scenes)

## [1.0.63] - 2025.07.26

### Added

- Can play looping audio while text is being typed

## [1.0.62] - 2025.07.25

### Added

- Text data includes voice and other speaker display/audio

### Changed

- Sample uses text data rather than json

## [1.0.61] - 2025.07.25

### Fixed

- Portraits were not displaying.

## [1.0.60] - 2025.07.25

### Change

- Supporting Unity 6+.

### Added

- Optional typing sound delay.

## [1.0.59] - 2025.07.21

### Changed

* Removed rewind functionality for now.

## [1.0.58] - 2025.07.20

### Fixed

* Fixed issue in which rewind history broke on functional (non-text) dialog nodes.

## [1.0.57] - 2025.07.19

### Fixed

* Made rewind button accessible in inspector.

## [1.0.56] - 2025.07.19

### Added

* Rewind button functionality.

## [1.0.55] - 2025.03.25

### Fixed

* Line joiner code caused infinite loop. Fixed.

## [1.0.54] - 2025.03.24

### Added

* TextDataConverter supports line joiners for splitting a single line over multiple lines.

## [1.0.53] - 2025.03.11

### Changed

* TextDataConverter confirms an dialog line before entering response mode.

## [1.0.52] - 2025.03.01

### Added

* DialogAgent's TextData and StaticText are publicly accessible.

## [1.0.51] - 2025.02.20

### Fixed

* Supports query box description text.

## [1.0.50] - 2025.02.20

### Added

* Supports query box description text.

## [1.0.49] - 2025.02.20

### Added

* Supports query box description text.

## [1.0.48] - 2025.02.18

### Fixed

* Parsing error in query from text script.

## [1.0.47] - 2025.02.18

### Fixed

* Script text file is visible in the inspector.

## [1.0.46] - 2025.02.18

### Changed

* Allowing earlier Unity version.

## [1.0.45] - 2025.02.18

### Added

* You can initiate a query popup from simple script.

## [1.0.44] - 2024.09.05

### Changed

* Fixed bug with optional speaker field.

## [1.0.43] - 2024.09.05

### Added

* Dialog UI supports an optional speaker name text field.

## [1.0.42] - 2024.08.29

### Added

* |: creates a mid-text linebreak.

## [1.0.41] - 2024.06.12

### Added

* Can set static text at runtime.

## [1.0.40] - 2024.06.12

### Added

* Can manually clear dialog data in agent.

## [1.0.39] - 2024.06.10

### Added

* Running portrait text through replaceInLineText().
* If simple-text portrait is [] then it is replaced by the speaker name.

## [1.0.38] - 2024.06.10

### Fixed

* Response button navigation would sometimes break.

## [1.0.37] - 2024.06.09

### Added

* Can set portrait from simple text.

## [1.0.36] - 2024.05.29

### Added

* Can use custom event to set portrait.

## [1.0.35] - 2024.05.29

### Fixed

* Response button rotation is zeroed out on instantiation.

## [1.0.34] - 2024.05.19

### Changed

* Updated dependency versions.

## [1.0.33] - 2024.05.19

### Fixed

* Fixed null reference in sample scene.

## [1.0.32] - 2024.05.17

### Changed

* Updated dependency versions.

## [1.0.31] - 2024.04.30

### Fixed

* Minor documentation fix.

## [1.0.30] - 2024.04.25

### Changed

* Updated dependency versions.

## [1.0.29] - 2024.04.10

### Fixed

* DO now works without a parameter.

## [1.0.28] - 2024.04.10

### Fixed

* SetData() resets the current data.

## [1.0.27] - 2024.04.10

### Changed

* SET uses equal sign instead of colon.

## [1.0.26] - 2024.04.10

### Changed

* DO uses comma instead of colon to delineate between function and parameter.

## [1.0.25] - 2024.04.10

### Fixed

* Multiple dialogs were all using the same script. Removed 1.0.23 addition, at least for now.

## [1.0.24] - 2024.04.10

### Added

* Invoking events on start and end typing line.

## [1.0.23] - 2024.04.09

### Changed

* Not re-parsing simple text data if already done.

## [1.0.22] - 2024.04.09

### Added

* Documentation for speakerless text.

## [1.0.21] - 2024.04.09

### Fixed

* Custom start node wasn't working.

## [1.0.20] - 2024.04.09

### Added

* Documentation for simplified text data format.

## [1.0.19] - 2024.04.09

### Added

* DialogAgent can accept a new, simplified text data format.

## [1.0.18] - 2024.04.03

### Added

* DialogAgent Data can be set publically.

## [1.0.17] - 2023.09.05

### Added

* More styling options for the dialog speaker.

## [1.0.16] - 2023.07.28

### Fixed

* Set Editor AssemblyDef to target the editor only.

## [1.0.15] - 2023.05.08

### Changed

* When writing out dialog, Dialog UI waits one frame before highlighting skip button.

## [1.0.14] - 2023.05.02

### Changed

* Dialog Data text field is now a text area.

## [1.0.13] - 2023.04.30

### Added

* Dialog Agent can accept data in additional formats.

## [1.0.12] - 2023.01.30

### Fixed

* Null check for dialog function result.

## [1.0.11] - 2023.01.30

### Added

* More speaker color options.

## [1.0.10] - 2023.01.19

### Fixed

* Refresh layout groups not working on skip.

## [1.0.9] - 2023.01.19

### Added

* Option to automatically refresh layout groups.

## [1.0.8] - 2023.01.19

### Added

* Added option for line break after speaker name.

## [1.0.7] - 2023.01.19

### Added

* You can customize the string that is displayed between the speaker's name and the dialog text.
* Added new line command: `exit`. Exits dialog when set to true.

## [1.0.6] - 2023.01.18

### Changed

* DialogUI now has a static Instance accessor.
* DialogProcessor automatically calls Close() and InstantiateLine() in DialogUI.
* DialogProcessor will not try to process a line if NodeData is null.
* Add DisplayName field to DialogAgent.

## [1.0.5] - 2023.01.17

### Added

* Added ScriptableObject variation of DialogAgent.

## [1.0.4] - 2023.01.17

### Changed

* Changed abstract class DialogResponder to interface IDialogResponder.

## [1.0.3] - 2022.12.30

### Changed

* Switched to Text Mesh Pro.

## [1.0.2] - 2022.01.15

## [1.0.1] - 2022.01.15

## [1.0.0] - 2022.01.05

### Added

* Dialog
* DialogProcessor has public `KillDialog()` function.