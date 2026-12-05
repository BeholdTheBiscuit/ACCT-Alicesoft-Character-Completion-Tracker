# Custom Game Setup Guide

Create a profile with **File → New custom game…** in **ACCT Database Editor**. Enter a game name and choose a folder. Add a character with a **Name**, import a portrait from **Images & extras** if you have one, and choose **Save profile**. In ACCT, choose **Game → Custom Game…** and select the saved `characters.json` or its companion `ui.json`.

Use the sections below when editing JSON directly or looking up a setting.

- [Profile files and image paths](#suggested-folder-layout)
- [Checklists and alternative methods](#checkable-alternative-methods)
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
  images/
    Example_Character.jpg
    alternate-name-icon.png   (optional)
  thumbnails/
    Example_Character.jpg
```

In each character record, set `ImagePath` to a path relative to the folder containing `characters.json`, for example `images/Example_Character.jpg`. ACCT automatically looks for a thumbnail with the same filename in the `thumbnails` folder, for example `thumbnails/Example_Character.jpg`. If found, that file is used for the gallery icon; otherwise ACCT generates the icon from the full-size image using the optional `Thumbnail` crop settings. You can override the automatic location for an individual character with `ThumbnailPath`, also relative to the folder containing `characters.json` (or an absolute path). If an image is missing, ACCT uses its unknown-character placeholder.

When you use **Save profile as…** in the editor, it asks before linking matching files already in the destination's `images/` or `thumbnails/` folders for images missing from the original profile.

`characters.json` is an array of character objects. Start with `[{ "Name": "Example Character" }]` and add the fields you need from this guide. See the [Thumbnail Settings Guide](THUMBNAILS.md) for crop settings, separate details portraits, and the crop tool.

Text fields display ampersands (`&`) as written. In JSON, `&` has no special meaning and does not need escaping; put the ampersand directly in a `Skills` entry, for example `"Name": "Preemptive Strike & Damage 200%"`. Do not replace it with the HTML entity `&amp;`.

Set `"StartsRecruited": true` for a character who is already in the roster when a new run begins. ACCT treats that character as recruited without requiring a recruitment checkbox; any `CaptureRequirements` are shown as information only. Character-clear and CG progress remain separate.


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

Add an optional `StatisticsContent` array to a character record to show a collapsible section below its CG section. Its entries are ordered content blocks, so a section can contain a table, explanatory text, and further tables. A `text` block uses `Text` and may have an optional `Title`. A `table` block uses `Columns` for its headings and `Rows` for its cell values; each row must have exactly one text value per heading. A table can have any number of columns and rows; there is no four-column limit in this format. ACCT divides the available width evenly among the columns and wraps cell text, so tables with many columns or long headings will be cramped or taller. Split unrelated information into separate tables when that makes it easier to read. Values are text so markers such as `R`, `?`, or `3*` are preserved exactly.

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

After loading a game, choose **Options → Validate JSON Files** to check `characters.json` and any `ui.json` and `routes.json` beside it. The report includes file paths, line and column where available, and a summary.

A duplicate key anywhere in `characters.json`, `routes.json`, or `ui.json` blocks loading and is reported as an error by the validator. Keys in the same object count as duplicates even if they differ only in casing, such as `Name` and `name` or `Routes` and `routes`. This includes nested objects such as **Metadata**. The message identifies the key path and the line and column of both occurrences. Keep the intended value and remove the other occurrence before reopening the profile.

- **ERROR** means the data has a structural or value problem ACCT may not handle correctly. The report identifies the character index and field where possible. Fix the JSON shape or value, save the file, then run the check again.
- **WARNING** includes missing or unreadable images. The report names the file, and the profile still opens. A missing optional thumbnail in `thumbnails/` does not produce a warning unless the profile explicitly references it.
- **INFO** messages describe optional data. For example, `ui.json` is optional, so its absence is not an error.
- **CHECKED** means the file was read and inspected. It does not mean that the file passed validation; use the listed errors and the summary to determine the result.

The validator checks JSON syntax and the supported character and UI data structure. It also checks for duplicate character names, expected field types, and missing files referenced by explicit `ImagePath` or `ThumbnailPath` values. It does not require optional game-specific fields or images to be present.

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

## Tooltip font

In **Game settings (ui.json) → Tooltip font**, choose the bundled GoNotoKurrent font, the Windows interface font, or an installed font family that covers your profile's text. The setting applies to the titles, descriptions, and notes in the rich tooltips for skills, metadata, and alternate names.

In JSON, use `"TooltipFontFamily": "Font Family Name"` or `"TooltipFontFamily": "system"`. Omit the property for GoNotoKurrent. If the selected family is missing on another PC, ACCT uses the Windows interface font. The profile stores the family name.

Choose **Preview…** and paste your own sample to see it in the tooltip's title and body styles. Switch fonts in the preview to compare them on the same text. **Use this font** applies the choice to the profile. Choose **Import font…** for a TrueType or OpenType file that Windows can load. The editor places the file in the profile's `fonts` folder and sets `TooltipFontPath` to its relative path. Share the whole profile folder to make that file available without installing it in Windows. Include only font files you have permission to redistribute.

## Skill row visibility

In **Game settings (ui.json) → Character card**, clear **Show skills on character card** to hide the Skill row and its tooltip. The editor writes `"ShowSkillsOnCharacterCard": false` in `ui.json`. Omit the property or set it to `true` to show the row whenever a character has skills.

The setting preserves the `Skills` data. To present ability details elsewhere, add them as text or tables in the collapsible **Statistics** section.

## Custom gallery indicators

In **Game settings**, use **Edit badges…** for indicators below or beside thumbnails and **Edit thumbnail markers…** for indicators drawn over thumbnails. Each category accepts short text of up to three characters and an optional image. **Import image…** copies the image into the profile folder. A missing or unreadable image uses the configured text or the built-in label. The editor saves the two sets independently in `ui.json` as `GalleryMarkers` and `OverlayMarkers`.

In **Edit badges…**, **Import Dark image…** adds an optional image for Dark. Clear its path to use the main image in both themes. ACCT also falls back to the main image if the Dark file is missing or unreadable. The editor stores the optional path as `GalleryMarkers.<category>.DarkImagePath` and includes its file when saving a copy of the profile.
