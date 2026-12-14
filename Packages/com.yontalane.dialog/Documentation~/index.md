# Dialog

A dialog system. This incorporates branching dialog functionality; dialog display UI is handled through a separate package.

## Structure

For the dialog system to work, you need two singletons in your scene: DialogProcessor and DialogUI. DialogProcessor manages the overall flow; it handles on-the-fly changes to dialog text, it manages branching dialog and stored variables, it manages player response input, and it provides callbacks to external functions depending on the state of your dialog tree. DialogUI handles the visual representation of the dialog: It works with an Animator to show and hide your text box, it plays sounds, it allows you to control whether letters type out in sequence or display all at once, et cetera.

(As mentioned above, note that **dialog display UI is handled through a separate package**.)

You also need one or more DialogAgent objects. The DialogAgent initiates dialog, and it stores the dialog's text script, formatted as a DialogData object. If you're making an RPG and you can talk to various NPCs, each NPC might contain a DialogAgent component. Alternatively, you might have a singleton DialogAgent and switch its script on the fly.

Finally, you have the option to include IDialogResponder objects in your scene. IDialogResponder works with the DialogProcessor and can modify dialog text or run actions based on keywords within the text. DialogAgent inherits from IDialogResponder, but non-agents can be responders as well. For example, a line of dialog might read: `My name is <<speaker>> and I see that you have a lot of <<most common item>>.` The DialogProcessor takes each keyword--designated by double angle brackets--and checks how they should be modified by each IDialogResponder. The DialogAgent, which is a type of responder, replaces `<<speaker>>` with its name. And an inventory manager singleton that also inherits from IDialogResponder might replace `<<most common item>>` with whatever item the player has the most of. So, after processing, the dialog could read: `My name is Lulu and I see that you have a lot of fish.`

Another DialogResponder feature is the ability to replace pieces of text with inline images. Add entries to the `Inline Image Replacement Info` list on a DialogAgent or other responder. For example, you might have an entry where the text is `%S` and the image is an icon of the sun. Now, anywhere in your dialog where `%S` appears, it will be replaced with the sun.

## Dialog Script Format

There are two types of DialogAgent: DialogAgent, that inherits from MonoBehaviour, and ScriptableDialogAgent, that inherits from ScriptableObject. You can use either in your project; both contain the same methods and functionality. (DialogDataContainer is a ScriptableDialogAgent subclass that also exposes its DialogData as a serialized field, so a dialog script can be authored and shared as its own asset.)

Each DialogAgent has a DialogData object. DialogData, which is read in as JSON, is composed of multiple nodes that form together to establish a branching dialog tree. Each node has text data and information for which node to go to next. For example, in its first node, an NPC might ask you for your fish ("May I please have a fish?"). The DialogProcessor checks first if you have fish on you, and if you do, gives you an opportunity to respond "Yes" or "No." So you might have three nodes in total:


```
  "May I please have a fish?"

IF YOU HAVE A FISH AND SAY YES:

  "Thank you, this is the happiest day of my life! Here's something in return!" (PLAYER LOSES ONE FISH AND GAINS ONE JEWEL)

IF YOU HAVE A FISH AND SAY NO:

  "I understand. I am not worthy of your fish."

IF YOU DON'T HAVE A FISH:

  "You don't have a fish!? What a cruel world!"
```

DialogData contains an array of NodeData. NodeData has a **name**, a **level** (1 unless set; see [Node levels](#node-levels)) and an array of LineData, and LineData is where most of the dialog information is stored. (Because games often display dialog one line at a time, dialog is divided into discrete, line-by-line items rather than being a single, giant wall of text.)

LineData contains the following data for displaying dialog:

* string **speaker**: Game dialog is generally presented as a conversation between the player and an NPC. So for each line, we check if the speaker is the player or the DialogAgent (NPC). The dialog system also supports conversations involving multiple NPCs.
* string **text**: The line of dialog.
* string **portrait**: The name of the portrait graphic to display.
* string **typing**: The name of the sound effect to play as each character is typed out.
* string **typingLoop**: The name of the sound effect to loop while the characters are typed out.
* string **sound**: The name of the sound to play when the line begins.
* string **voice**: The name of the voice line audio clip to play.
* string **link**: The name of the next dialog node to go to when this one is finished.
* ResponseData[] **responses**: The player's response options. Each ResponseData object contains **text** (the text of the response) and **link** (the dialog node to go to if this response is chosen).
* string **data**: Optional data to be used in custom code.

LineData is sometimes purely functional, almost acting as lines of code. Functional LineData won't use `speaker` or `text`, but instead will make use of the following:

* string **ifDialogCount**: If you have spoken to this DialogAgent *x* times. The value of this string takes the format [operator][number], e.g. `>2`. The operators are `<`, `<=`, `>`, `>=`, `=` (or `==`) and `!=`. A value that can't be read is a false test, with a warning in the Console.
* string **setDialogCount**: Assigns a new value to this DialogAgent's dialog count, e.g. `3`.
* string **addDialogCount**: Adds to this DialogAgent's dialog count, e.g. `1` or `-1`.
* string **ifFunction**: Send a query to all your IDialogResponder objects. Takes the format [query name]::[parameter]=[desired result], e.g. `Possesses::Apple=true`.
  * `ifFunction` also supports basic mathematical comparisons. For example, you can say: `Compare::AppleCount>3=true`. Either operand (in this case `AppleCount` and `3`) can be a defined variable or a literal value. Accepted operators are `==`, `!=`, `<=`, `>=`, `<`. and `>`. You can call `Compare` for float values and `CompareInt` for integer values. (`CompareFloat`/`CompareF`/`Comparef` are aliases for `Compare`; `CompareI`/`Comparei` are aliases for `CompareInt`.)
  * When creating the code for `ifFunction` in a DialogResponder, note that `DialogFunction()` returns true if it can process the request and false if it cannot. If `DialogFunction()` is able to process a request and determines that the result is false, then `result` will be set to false, but the function will return true. See the example below.
  


```c#
public bool DialogFunction(string call, string parameter, out string result)
{
  switch (call)
  {
    case "Possesses":
      result = (Inventory.Contains(parameter)).ToString();
      return true;
      break;
  }
  result = null;
  return false;
}
```

* string **ifVar**: Check whether the DialogProcessor has set a particular variable. [variable name]=[desired result], e.g. `joinedTheTeam=true`.
* bool **elseIf**: Setting this to true makes a LineData object act purely as an "else" line in code, ignoring all other LineData fields: it holds no condition of its own. When the `if` line before it was true, the dialog skips from this line to the next `elseIf` or `endIf`; when it was false, the dialog continues from the line after this one. For an "else if", follow it with another `if` LineData object. Ifs can't be nested: a false `if` skips ahead to the first `elseIf` or `endIf` after it, whichever `if` that belongs to.
* bool **endIf**: Setting this to true makes a LineData object act purely as an "end if" line in code, ignoring all other LineData fields. Must follow an `if` or `elseIf` LineData object.
* bool **exit**: Setting this to true exits the dialog as soon as this line is reached. Other LineData fields are ignored.
* VarData **setVar**: VarData contains a **key** string and a **value** string. Have the DialogProcessor store a value.
* QueryData **query**: Displays a modal input dialog to the player. QueryData contains a **text** string (the input box's prompt), an optional **description** string (shown underneath the prompt), a ResponseData array called **responses**, and an **initialSelection** int (the index of the response highlighted by default). The chosen response is found by its position, so two responses may share the same text and still lead to different nodes. Only one query can be open at a time, so a query line reached while another query is open is refused (Query logs a warning); a dialog that ends while its own query is open, for example through `KillDialog`, cancels that query.
* string **callFunction**: Calls a function in your IDialogResponder objects. Takes the format [function name]::[parameter], e.g. `GiveToPlayer::Apple`.
  * `callFunction` also supports basic arithmetic. For example, you can say: `Math::AppleCount=AppleCount+3`. The item on the left side of the equal sign (`AppleCount`) is a variable. The two operands on the right side of the equal sign (`AppleCount` and `3`) can be defined variables or literal values. Accepted operators are `+`, `-`, `*`, `/`. `^`. and `%`. You can call `Math` for float values and `MathInt` for integer values. (`MathFloat`/`MathF`/`Mathf` are aliases for `Math`; `MathI`/`Mathi` are aliases for `MathInt`.)
  * The example above also supports the notation `Math::AppleCount+=3`. All operators are accepted.
  * `callFunction` also recognizes one function built into the DialogProcessor itself: `DisableDialog`, which disables the current DialogAgent (sets its `enabled` to `false`).

* string **lineBuilderFunction**: Calls a function in your IDialogResponder objects. The IDialogResponder can build and return new LineData, thus changing the script on the fly. The built line replaces **the line after this one**: that line's own text and fields are skipped (though its `link` still applies). If no responder builds a line, the line after this one runs as written.

The demo scene embedded in this package includes dialog data that shows all of this functionality in action.

### Simple Text Format

The DialogData object has an alternate simplified text format that is not JSON. Although it's not quite as versatile as the JSON format, you can still do a lot with it, and it's easier to read and understand.

It looks like this:

```
// This is a comment.

// This indicates the starting node:
==> Basic Convo

// This is a node:
#Basic Convo

  // ifVar is IF: VAR = VAL => NODE
  IF: talked to=true => Already Talked
  
  // setVar is SET: VAR = VAL
  SET: talked to=true

  // Basic dialog is SPEAKER: TEXT
  // If you don't want a speaker, just start the line with a colon.
  Arm Dude: Hey there.

  // callFunction is DO: FUNC, PARAM
  DO: Cutscene, Arm Dude

  // portait can be set by SPEAKER [PORTRAIT]: TEXT
  Arm Dude [Arm Dude Contemplative]: I know what you're thinking.

  // Responses are - TEXT => NODE
  // An empty portrait [] is replaced by the speaker name text
  // Dialog supports rich text
  
  Arm Dude []: Yes, this is a metal arm. No, I am not "happy to see you."
    - That's <i>weird</i>, man. => Deep Convo
    - cya. => Done

#Deep Convo

  Arm Dude: Cold, bro. Cold.

  // A modal query popup is ?: TEXT && RESPONSE => NODE && RESPONSE => NODE...
  
  ?: Just leave? && Yes => Done && No => Mind
  
  // The long form version of the query popup is ?: [SETTINGS] TITLE || DESCRIPTION && RESPONSE => NODE && RESPONSE => NODE...
  // ?: [Initial Selection = 1] What to do... || Just leave? && Yes => Done && No => Mind

#Mind

  // You can still use double brackets.
  // |: creates a mid-text linebreak.
  
  <<player>>: Hey, look.|:Gotta speak my mind.

  Arm Dude: You're all right.

#Done

  // Using key/value pairs, you can populate the speaker brackets
  // with any or all of the following display data:
  // * Portrait graphic asset name
  // * Voice audio clip asset name
  // * Sound audio clip asset name
  // * Typing audio clip asset name
  // * Typing Loop audio clip asset name
  
  Arm Dude [Portrait = Arm Dude Tired, Voice = Allrighty, Sound = Bang, Typing = TelegraphClick, Typing Loop = TelegraphHum]: All righty.
  
  // This jumps to another node:
  => Done Part Two

#Done Part Two

  Arm Dude: Bye now.

#Already Talked

  // ifDialogCount is COUNT OPERATOR VAL => NODE
  COUNT > 3 => Other Already Talked

  // ifFunction is IF FUNCTION: FUNC, PARAM = RESULT => NODE
  // -- joins lines together. Use this to break up a single line.
  
  IF FUNCTION:
  -- Randomness, time = true =>
  -- Other Already Talked

  Arm Dude: Later.

#Other Already Talked

  Arm Dude: G'day.
```

A few additional pieces of Simple Text Format syntax aren't shown in the example above:

* `SET COUNT: value` (or `SETCOUNT: value`) is equivalent to `setDialogCount`.
* `ADD COUNT: value` (or `ADDCOUNT: value`) is equivalent to `addDialogCount`.
* `IF FUNCTION:` can also be written as `IF FUNC:` or `IFF:`.
* `DO:` can also be written as `!:`.
* `LINE: function name` sets the `lineBuilderFunction`. The line that follows it is replaced by the built line, or runs as written if nothing builds one.
* `EXIT` on a line by itself ends the dialog there.
* `COUNT` accepts the same operators as `ifDialogCount`: `COUNT >= 3 => NODE`.
* A query is written `?: TEXT && RESPONSE => NODE && RESPONSE => NODE`; the colon is optional when the line has `&&`. Inside square brackets before the text, `[Initial Selection = 1]` chooses the response highlighted first, and `[Initial Selection = ?]` chooses one at random, e.g. `?: [Initial Selection = ?] Just leave? && Yes => Done && No => Mind`. `||` after the text adds a description.
* `==> NODE` sets the starting node. A start node given to the DialogAgent (its Text Data Start) overrides it.
* Keywords are recognized by their full form, so most speaker names that begin like a keyword are read as speakers: `COUNT` needs a comparison operator after it (`Countess: Hi` is a spoken line), a `?` query needs `&&` (`???: Who's there?` is a spoken line), and a response may contain a colon (`- Note: yes => Next`). Keywords that are a word and a colon (`DO:`, `LINE:`, `SET:`, `IF:`, `IFF:`, `?:`, and so on) are always keywords; to use one as a speaker name, start the line with a backslash: `\Do [Portrait = Do]: Re mi fa.`
* A line that can't be read (a keyword line that isn't in its form, a response with no line before it, a line before the first node, or a line with no colon) is skipped with a warning in the Console naming the script and line number.

### Node levels

A node's level is the number of `#` before its name: `# Intro` is level 1, `## Leave` is level 2, and so on. Spaces after the `#` don't matter, so `##Leave` and `## Leave` are the same node. Levels let you mark out sections of a script, such as volumes, chapters and scenes, which game code can jump to and ask about.

```
### Volume 1
## Chapter 1
# Intro
Guide: Welcome.
- Leave => Leave
- Start over => ### Volume 1
```

* **Every heading starts a new node.** When a node's lines run out the dialog ends, as before; it doesn't run on into the next heading.
* **An empty node passes through.** A node with no lines (blank lines and comments don't count) moves straight on to the next node in the script, and the one after that if it's empty too. Above, starting at `### Volume 1` runs `Intro`. An empty node at the end of the script ends the dialog.
* **Naming a node.** Wherever you name a node (`=>`, responses, `IF`-style lines, queries, `==>`, a DialogAgent's start node, the API), a name with no `#` means a level-1 node, and if there isn't one by that name, a node of any level by that name, fewest `#` first. A name with `#` means exactly that level: `=> ##Leave` finds only `## Leave`. So `# Leave` and `## Leave` are two different nodes.
* In JSON, a node's level is its `level` field; a node without one is level 1.

## Starting and Reading Dialog State

Call `InitiateDialog` on a DialogAgent to start at its starting node. To start somewhere else, call `InitiateDialogAt(nodeName, lineIndex)` (or `InitiateDialogAt(speaker, nodeName, lineIndex)`), optionally with an exit callback, or `InitiateDialogAt(nodeName, level, lineIndex)` (or `InitiateDialogAt(speaker, nodeName, level, lineIndex, onExitDialog)`) to name a node's level separately. A node name finds its node as in a script ([Node levels](#node-levels)): `"Leave"`, `"##Leave"` and `"## Leave"` all work. If the node isn't found, it starts at the starting node instead, and a line index past the node's last line starts at the last line.

To jump a running dialog to the start of a node, call `DialogProcessor.TryJumpToNode(nodeName)`, or `TryJumpToNode(nodeName, level)` to look only at that level.

`DialogProcessor.TryGetCurrentNode(out nodeName)` gives the node the dialog most recently entered, at any level (`TryGetCurrentNode(out nodeName, out level)` gives its level too), and `TryGetCurrentNode(level, out nodeName)` gives the most recent node at that level: in the example above, after the dialog passes from `### Volume 1` into `Intro`, level 3 gives `Volume 1` and level 2 gives `Chapter 1`. Every node passed through counts. The answer stays readable after the dialog ends, until the next dialog starts, so it can go into a save game; resuming with `InitiateDialogAt(nodeName, level, 0)` re-runs the node's opening lines, such as the ones that set a scene or music.

While dialog is running, `DialogProcessor.TryGetDialogState(out state)` reports the current node name and level, its `NodeData` and the line index, which you can store for a save game. By default it reports the most recent line that has text; pass `false` to get the current line even if it's purely functional. `DialogProcessor.TrySetDialogState(nodeName, lineIndex)` (also `SetDialogState`, and overloads taking a line index alone, a `NodeData` or a state) jumps the running dialog there and runs that line. They do nothing when no dialog is active. They don't close a line or query the UI is showing, so call them between lines.

## Data Storage

Dialog variables from `ifVar`, `setVar`, and `ifDialogCount` are stored behind the scenes by the DataStorage static class. These variables are universal; this means that if you `setVar` in one DialogAgent's dialog, and then check `ifVar` on the same variable name in another DialogAgent's dialog, you will get the result set in the initial script.

Every DataStorage variable is also a keyword: `<<name>>` in dialog text prints the variable's value, so a `setVar` of `gold` to `5` lets a line say `You have <<gold>> gold.`

If you want to save and load the dialog state, use `DataStorage.ExportToJson()` and `DataStorage.ImportFromJson(string json)`. For a plain-text save, `DataStorage.ExportToText()` and `DataStorage.ImportFromText(string text)` write and read `key=value` pairs separated by commas; both take optional delimiters (`ExportToText(":", ";")`). A key or value containing a delimiter won't round-trip, and importing replaces the current storage.

Numbers in `Math` and `Compare` calls, and the values they store, always use a period as the decimal separator, whatever the system's language.

## Deprecated DialogUI

This package contains a legacy `DialogUI` MonoBehaviour (a UGUI implementation of `IDialogUI`). It is marked `Obsolete` and will be removed from this package in a future update. For a UGUI dialog UI, use the `com.yontalane.dialogugui` package's `DialogUI` instead; for UI Toolkit, use `com.yontalane.dialoguielements`.

## Pausing Dialog

Pausing dialog is controlled at the UI level. See the documentation for the `com.yontalane.dialogugui` or `com.yontalane.dialoguielements` package, depending on which one you're using.