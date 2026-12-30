# Custom Game Setup Guide

Create a profile with **File → New custom game…** in **ACCT Database Editor**. Enter a game name and choose a folder. Add a character with a **Name**, import a portrait from **Images & extras** if you have one, and choose **Save profile**. In ACCT, choose **Game → Custom Game…** and select the saved `characters.json` or a companion file such as `ui.json` or `game_progress.json`.

Use the sections below to configure your profile in the editor or look up a JSON setting.

- [Profile files and image paths](#suggested-folder-layout)
- [Game Progress counters and personal statistics](#game-progress-counters-and-personal-statistics)
- [Checklists and alternative methods](#checkable-alternative-methods) and [linked checkboxes](#linked-checkboxes)
- [Interface labels and translations](#customizing-the-custom-games-interface-labels)
- [Character metadata](#character-metadata) and [statistics](#adding-statistics-notes-and-multiple-tables)
- [Validation](#validating-profile-files) and [skills and tooltips](#skills-and-tooltip-descriptions)
- [Routes](#route-filtering) and [starting completion](#characters-completed-from-the-start)
- [Other Events](#other-events) and [Biography](#biography)
- [Affiliations](#affiliations-field), [tooltip fonts](#tooltip-font), [Skill row visibility](#skill-row-visibility), and [gallery indicators](#custom-gallery-indicators)

## Suggested folder layout

```text
My Custom Game/
  characters.json
  ui.json                 (optional)
  routes.json             (optional)
  game_progress.json      (optional)
  images/
    Example_Character.jpg
    alternate-name-icon.png   (optional)
  thumbnails/             (optional)
    Example_Character.jpg
  fonts/                  (optional)
```

In each character record, set `ImagePath` to a path relative to the folder containing `characters.json`, for example `images/Example_Character.jpg`. ACCT automatically looks for a thumbnail with the same filename in the `thumbnails` folder, for example `thumbnails/Example_Character.jpg`. If found, that file is used for the gallery icon; otherwise ACCT generates the icon from the full-size image using the optional `Thumbnail` crop settings. You can override the automatic location for an individual character with `ThumbnailPath`, also relative to the folder containing `characters.json` (or an absolute path). If an image is missing, ACCT uses its unknown-character placeholder. Under **Images & extras**, set **Details image** (`DetailImagePath`) to use a separate image in the right panel.

When you use **Save profile as…** in the editor, it asks before linking matching files already in the destination's `images/` or `thumbnails/` folders for images missing from the original profile.

If the source has no Game Progress, **Save profile as…** can keep the destination's `game_progress.json`. Every link in that file must point to a character and checklist entry available in the profile being copied. If the editor lists missing targets, choose an empty folder or open the destination profile and use **Game Progress Workspace…** to revise or remove the listed links. Apply and save those changes, then retry **Save profile as…** from the source profile.

`characters.json` is an array of character objects. Start with `[{ "Name": "Example Character" }]` and add the fields you need from this guide. See the [Thumbnail Settings Guide](THUMBNAILS.md) for crop settings, separate details portraits, and the crop tool.

Text fields display ampersands (`&`) as written. In JSON, `&` has no special meaning and does not need escaping; put the ampersand directly in a `Skills` entry, for example `"Name": "Preemptive Strike & Damage 200%"`. Do not replace it with the HTML entity `&amp;`.

Set `"StartsRecruited": true` for a character who is already in the roster when a new run begins. ACCT treats that character as recruited without requiring a recruitment checkbox; any `CaptureRequirements` are shown as information only. Character-clear and CG progress remain separate.

## Game Progress counters and personal statistics

1. In the Database Editor, open **File → Game Progress Workspace…**. Select a tab and section, such as **Campaign → Personal statistics**.
2. In **Contents**, use **Add… → Counter** below **Objectives**. Give the counter a **Title** and add a **Description** if the player needs a reminder.
3. Choose **This run** for a value that clears with **Reset current playthrough**, or **Ever** for a value that survives the reset. A current week counter is a **This run** value. A highest weekly income record is an **Ever** value.
4. With the counter selected, open **Number settings…** above **Title**. Turn on **Leave blank until a value is entered** to display an empty field for an unset value. In Game Progress, clearing the field or entering zero clears an optional value.

### Separate records by category or setup

Use the selectors in **Number settings…** to give the same counter a separate **Ever** value for each category, or for each combination of category and setup.

| Setting | Choose a profile source | Enter your own values |
| --- | --- | --- |
| **Category source** | Select a section to use its objective names. | Choose **Custom values** and enter one unique label per row under **Custom category values**. |
| **Setup menu** | Select an existing setup menu to reuse its choices. | Choose **Custom values** and enter one unique label per row under **Custom setup values**. |

Use **Category caption** and **Setup caption** to name the selectors in Game Progress. Leave **Setup menu** on **None** to save one record per category. Leave both sources on **None** for a single numeric field.

For example, create a **Best victory week** counter. Set **Category source** to the section that lists your endings, then choose **Custom values** in **Setup menu** and enter `Standard` and `Challenge` on separate rows. Name the selectors `Ending` and `Mode`. In Game Progress, choosing an ending and mode retrieves the number for that combination. Enter a new value when you improve the record. To rename a custom value while keeping its saved number, edit its label in the existing row.

In the built-in DaiAkuji profile, **Game Course** uses the **Route endings** section and the **New game mode** setup menu for **Best victory week**. **Highest weekly income** has one historical value, and **Current week** has a separate value for the active run with the reminder for King Binonon at Kofun 12F.

Choose **Apply** in **Number settings…**, then **Apply workspace** and **File → Save profile** to write the configuration to `game_progress.json` next to `characters.json`. Enter the numbers in **Options → Game Progress** in ACCT.


## Linked checkboxes

In the character's Recruitment, Character Clear, or CG checklist, select a checkable entry and choose **Link step…**. Select the target character, checklist, and entry. ACCT shares the checkmark across the group. In JSON, linked profile entries have the same `SharedStepId`. When you use **Duplicate** in the roster, the copied checklist entries start with independent checkmarks. Use **Link step…** to link an entry in the copy.

The **Game Progress Workspace** can link objectives through prerequisites and reward rules. For a dungeon, use **Reward links…** and choose a floor. **Automatic recruitment…** can target recruitment, and **Automatic CG / Clear…** can target those profile checklist steps.

For a regular Game Progress checkbox, select **Link This run…** to link it to a profile checklist step. When you apply the workspace, the editor assigns a readable `Id` to any linked step that needs one. It suggests the ID from the step text and adds `-2`, `-3`, and so on when the ID is already in use. The editor keeps IDs that you entered by hand and IDs on steps whose text you later edit. **Save profile** writes the linked files together.

If you edit JSON directly, give the step an `Id` that is unique across all checklists in the profile. Reference the same value with `CaptureStepId` for recruitment, `ProfileClearId` for Character Clear, or `ProfileCgId` for CG. For example, a requirement with `"Id": "maid-cemetery-fiendish-pot"` can be linked with `"Character": "Archfriend", "CaptureStepId": "maid-cemetery-fiendish-pot"`. Keep the ID when changing the description. `SharedStepId` still identifies a shared checkmark across profiles, and that group can have only one Game Progress link.

Older text links (`CaptureStep`, `ProfileClear`, and `ProfileCg`) still load. Opening an older profile in the editor upgrades unambiguous text links when you next save. A link with an explicit ID always uses that ID. A recruitment link that targets the entire checklist can still use the character name alone.

A reward linked to a counter milestone needs that milestone to keep a positive **Threshold**. To make the milestone manual, change or remove its reward link in **Reward links…** before applying the workspace with a threshold of zero.

Players can choose **Options → Don't update linked checkboxes** in ACCT to edit linked checkboxes independently. The profile keeps its link definitions. Turning the option off restores their automatic behavior.

## Checkbox groups in Game Progress

1. Open **File → Game Progress Workspace…**. Create the member checkboxes, then create or select the checkbox you want to use as the summary.
2. With the summary selected, choose **Checkbox group…** and check the objectives you want to include. You can pick standalone checkboxes across tabs and sections. Each member must track every column the summary tracks, **Ever**, **This run**, or both.
3. Choose **Apply**, then **Apply workspace** and **File → Save profile**. To remove the group later, clear the member selection in **Checkbox group…** and apply the changes.

In ACCT, the summary checks itself when all its members are checked. Checking it manually temporarily checks all the members in that column. Clearing it restores the manual marks, even after restarting ACCT. If three out of ten were checked manually, those same three remain checked.

## Checkable alternative methods

In the editor, select **Alternative to the preceding step** or **Alternative to the entire checklist** in **Entry type**.

- **Preceding step** offers a second way to satisfy the nearest preceding ordinary checklist step. Complete either method, then complete the remaining steps.
- **Entire checklist** satisfies the section containing the alternative. An alternative in Character Clear completes Character Clear. Recruitment and CG progress are evaluated in their own sections.
- Each method keeps its own checkbox. Checking an alternative leaves the other checkboxes as they were. Unchecking it recalculates completion from the remaining checked methods.

Example with an alternative to the first step:

```json
"Requirements": [
  { "Description": "First method" },
  { "Description": "Another method", "AlternativeScope": "previousStep" },
  { "Description": "Final required step" }
]
```

Check entries 1 and 3, or entries 2 and 3, to complete this Character Clear.

Example with an alternative to the whole Character Clear:

```json
"Requirements": [
  { "Description": "Normal method, first step" },
  { "Description": "Normal method, final step" },
  { "Description": "Complete using another method", "AlternativeScope": "wholeSection" }
]
```

Check entries 1 and 2, or entry 3 alone. The same format works in `CaptureRequirements` and structured `CGList` entries. Omit `IsNote` and `IsAlternative` for these checkable alternatives. Existing `IsAlternative: true` entries without a scope retain their informational behavior.

Use `"AlternativeScope": "previousStep"` on a checkbox to offer another way to satisfy the nearest preceding checklist step. Notes and other alternatives can appear in between. Use `"AlternativeScope": "wholeSection"` to satisfy that section in one action. Checking either method preserves each individual checkbox. Removing the check recalculates progress from the remaining choices.

`CGList` uses the same entry format as `Requirements` and `CaptureRequirements`. A plain string from an older database remains a checkbox. New entries can be objects: `Description` is the displayed text; `IsNote: true` makes it informational text without a checkbox; `IsAlternative: true` also displays it without a checkbox; and `SubNotes` adds nested bullets under that entry. Omit flags when they are false. For example:

```json
"CGList": [
  { "Description": "Unlock the first scene.", "IsDone": false },
  { "Description": "The next scenes require the festival event.", "IsNote": true },
  {
    "Description": "Optional CG route notes:",
    "IsNote": true,
    "SubNotes": ["First condition", "Second condition"]
  }
]
```

Keep CG-specific unlock conditions and explanations with that CG entry; reserve `OtherNotes` for notes that do not belong to a particular CG. Recruitment, Character Clear, and CG/event checkmarks are saved separately; automatic completion in this build requires every applicable checklist section to be complete. Notes and Biography do not count. Existing progress remains associated with checkbox entries by their description when notes are added.

## Customizing the custom game's interface labels

Place an optional `ui.json` beside `characters.json` to customize the custom game's window title, affiliation filter, section headings, standard character-field labels, and the alternate-name button icon. Each label can have translations keyed by interface language (`en`, `it`, `es`, `ja`, or `zh`). `default` is used when the selected language has no translation; omitted keys keep ACCT's built-in label. These settings affect only the custom game and do not change the text stored in character records.

Custom games use a neutral blue information icon beside the character name when alternate-name details are available. To use a flag or any other icon, provide one image file and set `alternateNameIconPath` in `ui.json` to its path relative to that file. For example, a Brazilian game could use `images/flags/brazil.png`; another custom game can point to a different country's flag. The chosen icon applies to the whole custom game, so there is no built-in list of country flags to install or maintain. PNG is recommended, including transparent PNGs; ACCT scales the image to fit the button while preserving its proportions. If the path is omitted or the image cannot be loaded, ACCT uses the blue information icon. The built-in AliceSoft games keep their Japanese-flag icon.

```json
{
  "alternateNameIconPath": "images/alternate-name-icon.png"
}
```

```json
{
  "gameName": {
    "default": "My Custom Game",
    "en": "My Custom Game",
    "it": "Il mio gioco",
    "es": "Mi juego"
  },
  "affiliationFilterLabels": {
    "all": {
      "default": "All Chapters",
      "en": "All Chapters",
      "it": "Tutti i capitoli",
      "es": "Todos los capítulos",
      "ja": "すべての章",
      "zh": "所有章节"
    },
    "selected": {
      "default": "Chapters ({count})",
      "en": "Chapters ({count})",
      "it": "Capitoli ({count})",
      "es": "Capítulos ({count})",
      "ja": "章 ({count})",
      "zh": "章节（{count}）"
    }
  },
  "sectionLabels": {
    "howToObtain": { "default": "Recruitment", "it": "Reclutamento" },
    "characterClear": { "default": "Character Events", "it": "Eventi personaggio" },
    "cgList": { "default": "Events and CG List", "it": "Eventi e lista CG" },
    "otherNotes": { "default": "Notes", "it": "Note" },
    "statistics": { "default": "Starting Stats", "it": "Statistiche iniziali" },
    "biography": { "default": "Biography", "it": "Biografia" }
  },
  "characterFieldLabels": {
    "area": { "default": "Chapter", "it": "Capitolo" },
    "loyaltyType": { "default": "Bond", "it": "Legame" },
    "range": { "default": "Attack Range", "it": "Portata" },
    "skill": { "default": "Special Skill", "it": "Abilità speciale" },
    "captureRegion": { "default": "Recruitment Region", "it": "Regione di reclutamento" }
  }
}
```

The `gameName` is shown in the application window title. The `sectionLabels` keys include `howToObtain`, `characterClear`, `cgList`, `otherNotes`, `statistics`, and `biography`; use `characterFieldLabels.skill` for the Skill caption. Labels for metadata such as area and range belong to their `MetadataFields` definitions. The affiliation-filter keys are `all` and `selected`; the selected label replaces `{count}` with the number of checked affiliations. `alternateNameIconPath` is a single relative image path, not a translated label. You can include only the settings you need. For example, a `ui.json` containing only `affiliationFilterLabels` remains valid.

## Character metadata

In **ACCT Database Editor**, choose **Metadata → Edit game fields…** to define fields and set whether each one appears on the character card or in **Tags**. Select a field in the **Metadata** tab and add one row per value. Each value can have a tooltip description. ACCT displays the values on one line separated by commas when space permits and opens one shared tooltip when you click the underlined value.

Enable **Bold profile label** for a field, or use **Bold all labels** to apply it to all fields. This affects labels on the character card. In JSON, set `BoldProfileLabel` to `true` in the field definition.

In `ui.json`, define each field in `MetadataFields`:

```json
{
  "MetadataFields": [
    { "Key": "area", "Label": { "default": "Affiliation" } },
    { "Key": "captureRegion", "Label": { "default": "Capture Region" } },
    { "Key": "recruitmentMethod", "Label": { "default": "Recruitment method" }, "VisibleInProfile": false }
  ]
}
```

In `characters.json`, use the same keys in each character's `Metadata`:

```json
{
  "Name": "Example Character",
  "Metadata": [
    { "Key": "area", "Values": [{ "Text": "Owari" }] },
    { "Key": "captureRegion", "Values": [
      { "Text": "Event" },
      { "Text": "Igarashi territory", "Description": "Available after the initial deployment." }
    ] },
    { "Key": "recruitmentMethod", "Values": [{ "Text": "Event" }] }
  ]
}
```

By default, **Affiliations** uses the field with key `area`. Use **Affiliations field** in Game settings to choose another field. Keep keys stable when renaming labels. Card order follows `MetadataFields`, with the Skill row inserted after up to two metadata rows. Labels such as **Japanese name** and **Romanization** appear in the alternate-name popup. Set `IncludeInFilters` to `false` to keep a field out of **Tags**, or `VisibleInProfile` to `false` to keep the field off the character card. Both flags default to `true`. **Filter group** (`FilterGroup`) puts a field's tags under another defined field, for example to show loyalty changes in **Loyalty Type**. Characters may omit `Metadata` entirely if they have no metadata.

## Adding statistics, notes, and multiple tables

Add an optional `StatisticsContent` array to a character record to show a collapsible section below its CG section. Its entries are ordered content blocks, so a section can contain a table, explanatory text, and further tables. A `text` block uses `Text` and may have an optional `Title`. A `table` block uses `Columns` for its headings and `Rows` for its cell values. Each row must have exactly one text value per heading. Tables can have any number of columns and rows. Values are text so markers such as `R`, `?`, or `3*` are preserved exactly.

ACCT starts with equal column widths. When a heading or cell value needs extra space to fit on one line, its column can borrow room from neighboring columns with space to spare. If the table still lacks room, the text wraps within its cell. Split unrelated information into separate tables when that makes it easier to read.

```json
"StatisticsContent": [
  {
    "Type": "table",
    "Title": "Commander Stats",
    "Columns": ["MOVE", "ATK", "DEF", "INT", "SPD"],
    "Rows": [["3*", "5*", "4*", "5*", "4*"]]
  },
  {
    "Type": "table",
    "Title": "Other Parameters",
    "Columns": ["SRC", "NEG", "CON", "CST", "LVL", "CAP"],
    "Rows": [
      ["3", "1", "1", "1", "40", "99"],
      ["2", "4", "0", "2", "25", "50"]
    ]
  },
  {
    "Type": "text",
    "Text": "R means that the stat is generated randomly."
  },
  {
    "Type": "text",
    "Text": "Stats that can be increased through SAT Bonuses or character clears are marked with asterisks."
  }
]
```

The recognized Sengoku Rance headings `MOVE`, `ATK`, `DEF`, `INT`, `SPD`, `SRC`, `NEG`, `CON`, `CST`, `LVL`, and `CAP` show their full meaning in a tooltip. Other headings appear as written. Omit `StatisticsContent` or use an empty array (`"StatisticsContent": []`) when a character has no statistics. You can rename the section with `"statistics": { "default": "Starting Stats" }` inside `ui.json`'s `sectionLabels` object.

The validator checks that `StatisticsContent` is an array of `text` or `table` blocks, that table headings and cells are text, and that each row has the same number of cells as its column headings.

Statistics text blocks, column headings, and table cells support `**bold**`, `*italic*`, and `***bold italic***`. In **Edit statistics…**, select text in the block or inside a cell before using **B** or **I**. Existing whole-cell bold values and footnote markers such as `5*` keep their meaning.

ACCT stores progress, collapsible-section preferences, the selected game, and its generated thumbnail cache in `ProgressSaveFile` next to the application. Keep this folder when moving or backing up ACCT. The thumbnail cache is recreated automatically if deleted. Custom databases placed in the app's `CustomGames` folder travel with the application. Each custom profile folder uses the database folder's name (or the JSON filename when it is not named `characters.json`) plus a short unique suffix, for example `Profile_A-12AB34CD56`. Moving or renaming a custom database file makes it a new profile for progress storage.

## Validating profile files

After loading a game, choose **Options → Validate JSON Files** to check `characters.json` and any `ui.json`, `routes.json`, and `game_progress.json` beside it. Game Progress validation reports invalid field types and missing or ambiguous links to character checklists. The report includes file paths, line and column where available, and a summary.

A duplicate key anywhere in `characters.json`, `routes.json`, or `ui.json` blocks loading and is reported as an error by the validator. Keys in the same object count as duplicates even if they differ only in casing, such as `Name` and `name` or `Routes` and `routes`. This includes nested objects such as **Metadata**. The message identifies the key path and the line and column of both occurrences. Keep the intended value and remove the other occurrence before reopening the profile.

- **ERROR** means the data has a structural or value problem ACCT may not handle correctly. The report identifies the character index and field where possible. Fix the JSON shape or value, save the file, then run the check again.
- **WARNING** includes missing or unreadable images. The report names the file, and the profile still opens. A missing optional thumbnail in `thumbnails/` does not produce a warning unless the profile explicitly references it.
- **INFO** messages describe optional data. For example, `ui.json` is optional, so its absence is not an error.
- **CHECKED** means the file was read and inspected. It does not mean that the file passed validation; use the listed errors and the summary to determine the result.

The validator checks JSON syntax and the supported character and UI data structure. It also checks for duplicate character names, expected field types, and missing files referenced by explicit `ImagePath`, `DetailImagePath`, or `ThumbnailPath` values. It does not require optional game-specific fields or images to be present.

## Skills and tooltip descriptions

Use the `Skills` array to store each ability name and description. ACCT displays the names beside the Skill label. Click the underlined text to open the shared tooltip.

```json
"Skills": [
  {
    "Name": "Explorer",
    "Description": "Will discover areas, events, items, etc., in regions where Gou is stationed."
  },
  {
    "Name": "Gou's Ardent Fist",
    "Description": "3 Stamina. Pre-emptive strike for 1.5x damage. +20 Evasion. Only available in the final battle."
  }
]
```

Each `Name` is required; `Description` may be empty or omitted. Every character can use an empty `Skills` array when it has no abilities. In the standalone editor, **Edit skill names + tooltips** edits this structure.
```json
{
  "SkillMetadataFields": [
    {
      "Key": "AvailableByDefault",
      "Label": "Availability",
      "Type": "Boolean",
      "ShowTrueValue": false,
      "FalseTooltipText": "Parentheses indicate that this ability is not available by default."
    }
  ]
}
```

The matching skill entry can store `"Metadata": { "AvailableByDefault": false }`. When present and `ShowInTooltip` is enabled (the default), configured metadata appears after the skill descriptions at the end of the shared tooltip. Set `"ShowInTooltip": false` to retain a field in the data and editor without displaying it in ACCT. `ShowTrueValue` defaults to `true`; set it to `false` when the positive state is implicit. `TrueTooltipText` and `FalseTooltipText` are optional; without them, visible boolean values display as `Label: Yes` or `Label: No`.

## Route filtering

Place an optional `routes.json` beside `characters.json`:

```json
{
  "Routes": ["Route A", "Route B", "Route C"]
}
```

When at least one route is defined, ACCT shows a multi-select Route popup next to Affiliations, with a search box and checkboxes. **All Routes** is the default. Selecting several routes shows characters available on **any** selected route (OR); selecting all routes or clearing the selection restores All Routes. With no route manifest, or an empty route list, the filter is hidden.

Each character may have `AvailableRoutes`:

```json
{
  "Name": "Shared Character",
  "AvailableRoutes": ["Route A", "Route B"]
}
```

Omit `AvailableRoutes` or set it to `[]` for unrestricted availability. A non-empty list limits the card to those routes. Names must use the spelling defined in `routes.json`; comparison is case-insensitive. The validator checks the manifest's unique, non-empty names, the character field's array structure, and references to undefined routes.

Route filtering combines with search, affiliations, and status filters. Favorites remain at the top and bypass search, affiliation, and status restrictions, but they still have to pass the route filter. Sorting and completion rules are unchanged by route selection.

Use route tags for the character's availability, not just for the route on which a particular Character Clear or CG can be completed. Keep those specific conditions as annotations in `Requirements` or `CGList`; recruitment timing and conditions belong in `CaptureRequirements`. Do not exclude a character from an entire route merely because recruitment becomes unavailable after a later event, if earlier recruitment remains possible or unconfirmed.

In the unified editor, the Routes tab edits both the manifest and character assignments. Renaming a route updates its character assignments. Opening a custom database in ACCT automatically reads its adjacent routes.json; this file does not need to be opened separately.

## Characters completed from the start

`StartsCompleted` is an optional Boolean stored explicitly in `characters.json`:

```json
{
  "Name": "Story Character",
  "HowToObtain": "N/A",
  "CaptureRequirements": [],
  "Requirements": [],
  "CGList": [],
  "StartsCompleted": true
}
```

With `"StartsCompleted": true`, ACCT keeps the character completed and disables the completion button, including when older saved progress says otherwise. It marks the character's status; it does not populate individual checklist entries. The flag can be changed in the JSON or with **Starts fully completed** in the editor.

Use this explicit flag for a non-recruitable character with no character-clear or CG/event objectives. `N/A` or `NA` in `HowToObtain` is display text only: ACCT does not infer `StartsCompleted` from it. Omit the flag or set it to `false` to use this build's normal completion rules. If you later add trackable objectives, remove the flag or set it to `false` so the character can be tracked normally.

`StartsRecruited` is separate: it indicates an initial roster member and removes the need to tick recruitment steps. It does not itself set the explicit `StartsCompleted` flag. Use a JSON Boolean (`true`/`false`), not the string `"true"`; the validator checks both flags' types.

## Other Events

Use the optional `OtherEvents` text field in `characters.json` for character events outside recruitment, Character Clear, and CGs. The section appears only when the field contains text and starts collapsed. Its contents are informational and have no effect on completion. Use `SectionLabels.otherEvents` in `ui.json` to rename the heading.

## Biography

`VisibleInBiography` is an optional boolean in a field's `MetadataFields` definition in `ui.json`. In **ACCT Database Editor**, enable **Show in biography** under **Metadata → Edit game fields…**. Use **Biography order…** in the same window to reorder those fields. The selected fields appear before the biography text. A character with at least one of those values can have a Biography section even when its `Biography` text is empty. **Show in profile** and **Include in Tags** are independent of these settings.

`BiographyFieldOrder` is an optional array in `ui.json` containing unique metadata field keys. It applies only to Biography. Fields omitted from the array follow in `MetadataFields` order. If the array is omitted, all Biography fields follow `MetadataFields` order.

The optional `Biography` field is a text value in the character record.

```json
{
  "Name": "Example Character",
  "Biography": "A short personal description.\n\nA second paragraph."
}
```

ACCT displays Biography as the **last collapsible section**, after Other Notes. It starts collapsed unless a saved section preference says otherwise. It stays hidden when the character has neither biography text nor a value configured to appear there. Biography has no checkboxes and never contributes to progress or completion. Use `\n` for a line break in JSON and `\n\n` between paragraphs. The editor accepts ordinary Enter key line breaks.

Edit it in the editor's **Biography** tab or directly in `characters.json`. Both validators expect a text value. The app's validation report identifies the field and source line/column where available.

**Biography**, **Other Notes**, and the recruitment introduction support inline emphasis. So do descriptions and nested bullets in recruitment, Character Clear, and CG checklists. In the editor, select a phrase and use **B** or **I**. In JSON, write `**bold**`, `*italic*`, or `***bold italic***` around complete words or phrases on one line. Standalone asterisks and suffixes like `32*` stay visible. The editor escapes literal asterisks within a formatted selection. ACCT ignores emphasis markers when matching saved checkmarks. Underlining is reserved for interactive text.

The same syntax works in the `Description` of a skill or metadata value. In the editor, format the skill description in **Edit skill names + tooltips…**. For a metadata value, select its row and choose **Edit tooltip…**.

The title has English, Italian, Spanish, Chinese, and Japanese translations; the biography content remains exactly in the database's language. Custom profiles can rename the heading through `SectionLabels.biography` in ui.json, for example:

```json
{
  "SectionLabels": {
    "biography": {
      "en": "Biography",
      "it": "Biografia",
      "es": "Biografía",
      "zh": "人物传记",
      "ja": "人物紹介"
    }
  }
}
```

Among the bundled games, only DaiTeikoku currently contains biographies. Custom games can use the same optional field. Keep personal history in Biography, gameplay instructions in their recruitment/Character Clear/CG sections, and general gameplay comments in Other Notes.



## Affiliations field

In **Game settings (ui.json) → Affiliations field**, choose an existing metadata field to supply the menu's choices. For example, define a field with key `faction` and use `"AffiliationFieldKey": "faction"` in `ui.json`. Two characters can share the affiliation **Foreigner** while their **Area** values remain different.

ACCT uses each value in the configured field as a separate affiliation. Characters with an empty or missing value appear under **General**. The field's card visibility and inclusion in **Tags** are independent of its use here. Omit `AffiliationFieldKey` to use the default Area grouping.

## ACCT interface font

In **Game settings (ui.json) → ACCT interface font**, choose an installed font or select **Import font…** to bundle a TrueType or OpenType file. The editor copies an imported file into the profile’s `fonts` folder. **Save As** copies it with the profile. Share the entire folder, including `fonts`, so others can open the profile without installing the font separately. Include only files you have permission to redistribute.

In JSON, use `"InterfaceFontFamily": "Tahoma"` for an installed family or `"InterfaceFontPath": "fonts/MyFont.ttf"` for a bundled font. ACCT tries the file first if both are set. Choose **ACCT default** to restore the usual interface font. A missing or unreadable bundled file falls back to the configured family or the default. You can still configure rich tooltips separately.

**Performance.** Fonts with very large glyph sets can add noticeable lag, especially while resizing the window. In the same DaiAkuji test on Windows, Tahoma (about 4,450 glyphs) took about **38–39 ms** per resize step, including when loaded from a file. Go Noto Kurrent Regular (about 65,000 glyphs) took about **217–220 ms**. Use a font that covers your profile’s text and test resizing and character selection before sharing it.

## Tooltip font

In **Game settings (ui.json) → Tooltip font**, choose the bundled GoNotoKurrent font, the Windows interface font, or an installed font family that covers your profile's text. The setting applies to the titles, descriptions, and notes in the rich tooltips for skills, metadata, and alternate names.

In JSON, use `"TooltipFontFamily": "Font Family Name"` or `"TooltipFontFamily": "system"`. Omit the property for GoNotoKurrent. If the selected family is missing on another PC, ACCT uses the Windows interface font. The profile stores the family name.

Choose **Preview…** and paste your own sample to see it in the tooltip's title and body styles. Switch fonts in the preview to compare them on the same text. **Use this font** applies the choice to the profile. Choose **Import font…** for a TrueType or OpenType file that Windows can load. The editor places the file in the profile's `fonts` folder and sets `TooltipFontPath` to its relative path. Share the whole profile folder to make that file available without installing it in Windows. Include only font files you have permission to redistribute.

## Skill row visibility

In **Game settings (ui.json) → Character card**, clear **Show skills on character card** to hide the Skill row and its tooltip. The editor writes `"ShowSkillsOnCharacterCard": false` in `ui.json`. Omit the property or set it to `true` to show the row whenever a character has skills.

The setting preserves the `Skills` data. To present ability details elsewhere, add them as text or tables in the collapsible **Statistics** section.

## Custom gallery indicators

In **Game settings**, use **Edit badges…** for indicators below or beside thumbnails and **Edit thumbnail markers…** for indicators drawn over thumbnails. Set an acronym of up to two characters even if you use an image. ACCT uses it in narrow controls and tooltips, and when an image is unavailable. **Import image…** copies the image into the profile folder. The editor saves the acronym as `Text` in the relevant marker set, `GalleryMarkers` or `OverlayMarkers`. ACCT prefers a valid acronym from the current marker layout, then checks the other set and finally uses the built-in default. Shorten any longer acronyms in existing profiles to use them again.

The full names in the completion menus, filters, progress overlays, and reset prompts come from `sectionLabels.howToObtain`, `sectionLabels.characterClear`, and `sectionLabels.cgList`. Use the default title or set translations for the languages supported by your profile.

In **Edit badges…**, **Import Dark image…** adds an optional image for Dark. Clear its path to use the main image in both themes. ACCT also falls back to the main image if the Dark file is missing or unreadable. The editor stores the optional path as `GalleryMarkers.<category>.DarkImagePath` and includes its file when saving a copy of the profile.
