# ACCT Database Editor

Create or edit character data, interface settings, routes, and Game Progress objectives for an ACCT game profile. The editor leaves the player's progress files untouched.

## Quick start

The editor requires **.NET Framework 4.8 or 4.8.1** on Windows. If it is missing, install the Runtime. [Microsoft .NET Framework 4.8 download](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48)

1. Run `ACCTDatabaseEditor.exe`. Choose **File → New custom game…**, enter a game name, and choose a folder.
2. Fill in the first character or click **Add character** to add another. **Name** is the only required character field.
3. To add a portrait, open **Images & extras** and use **Import image…** on the **Gallery image** row. This copies the image into the profile folder.
4. Choose **File → Save profile**. Use **Open profile folder** to find the saved files, then select `characters.json` in **Game → Custom Game…** in ACCT.

For an existing profile, choose **File → Open game profile…** and select its `characters.json`, `ui.json`, `routes.json`, or `game_progress.json`. Keep the profile files and images together in the same folder. In ACCT, choose **Help → Custom Game Setup Guide** for the JSON format and examples.

## Editing a profile

- **Checklists, notes & CGs** keeps the recruitment introduction and steps together. Use **Entry type** to choose an ordinary step, an informational note, an alternative to the preceding step, or an alternative to the whole checklist.
- **Link step…** beside **Entry type** shares a checkmark with an entry in Recruitment, Character Clear, or CG / Events. Use it on ordinary steps and alternatives with a defined scope. Checking or clearing either entry updates the shared checkmark. The **Duplicate** button creates independent checklist entries in the copied character.
- **Routes** defines route names and assigns them to the selected character. Leave the selection empty for availability on every route. Renaming a route updates character assignments.
- **Images & extras** uses the gallery image for both views by default. Set **Details image** for a separate portrait or **Thumbnail** for a ready-made gallery crop.
- **Game settings (ui.json)** manages labels, the alternate-name icon, affiliation grouping, tooltip fonts, Skill row visibility, and gallery indicators. **Edit ui.json…** gives access to the raw settings.
- **File → Game Progress Workspace…** edits tabs, sections, objectives, and their rules with a live preview. Choose **Apply workspace**, then **Save profile** to write `game_progress.json`. Keep the bundled `ACCT.exe` next to the editor so Preview can use the same renderer as ACCT.
- Choose **Done** in checklist and Statistics dialogs to keep your edits in the open profile. Closing those dialogs with **X** discards their edits. **Save profile** writes changes to disk.

### Formatting

Select text and use **B** or **I** in notes, biographies, checklist entries, tooltip descriptions, and Statistics. In a table, start editing the cell before selecting text. For example, apply both styles to `5*`, then click either button again to remove just that style. The footnote asterisk stays visible.

### Translating an interface label

In **Game settings (ui.json)** choose **Add translation**, then select **Section label**, **Character clear**, and **Italian**. Enter the title in **Text** and save. The **Game name** row stays unchanged. ACCT uses the language-specific text first, then **Default**, then its built-in title.

Existing translations can be edited in the **Text** column. The table groups saved rows by label and language. If a new row duplicates an existing translation, saving stops and the row stays at the bottom so you can correct it.

### Metadata and Biography

Use **Metadata → Edit game fields…** to set up fields for the character card, **Tags**, and **Biography**. These visibility settings are independent. To add notes to skills, define the fields with **Edit skill metadata fields…** and enter their values in the skill editor. Renaming a skill metadata key updates the skills that use it.

Use **Biography order…** to arrange the visible fields. For example, start with **Sex → Race → Age**. Hide **Race** and move **Age** above **Sex**. Showing **Race** again gives **Age → Race → Sex**. Hidden fields keep their slots and new fields go at the end. Deleting a field and clicking **Apply** clears its slot. Recreating the key after **Apply** adds it at the end, even before you save. Recreating it before **Apply** keeps the slot.

Before removing a field, clear any **Tag group key** that points to it, choose a different **Affiliations field** if it supplies that filter, and remove its values from each character. Removing the last value also clears that character's reference to the field.

## Validation and saving

**File → Validate profile** checks the open data and the saved profile files. Save runs validation too. Errors stop the save. Missing or unreadable images and tooltip fonts produce warnings and the profile can still open and save. The tooltip uses a fallback font when it cannot load the imported one.

If a reward points to a counter milestone with a threshold of zero, **Apply workspace** and **Save profile** are blocked. Restore a positive threshold or update the link in **Reward links…**.

Duplicate JSON keys within the same object, including keys that differ only in casing, block loading. The diagnostic gives the path and both line and column positions. In **Character JSON**, if a metadata value contains both `"Text": "Scout"` and `"Text": "Commander"`, delete the member you want to discard and keep the surrounding fields. Then choose **Apply JSON to selected character** and save.

**Save profile** writes the files together and keeps the previous versions as `.bak` files. **Save profile as…** copies the profile and its assets to another folder, including thumbnails that ACCT finds by matching filenames in `thumbnails/`. If an asset's filename is already in use, the editor gives the copy a new name and updates its path in the copied profile. If the destination already has profile JSON files, the editor lists what it will replace and backs up those files.

When the source has no Game Progress, the editor can keep the destination's `game_progress.json`. If that file links to characters or checklist entries missing from the source profile, saving stops and lists the invalid targets. Choose an empty folder or open the destination profile, revise or remove the listed links in **Game Progress Workspace…**, then save the destination profile and retry the copy.

If the destination has matching files in `images/` or `thumbnails/` for images missing from the original profile, **Use images** links those files in the copy. **Continue without** keeps the original choice of images. **Cancel** leaves the destination files and your open edits as they are. For matching by character name, use a unique filename such as `Aoba_Youko.jpg` for **Aoba Youko**.

If the destination also contains the alternate-name icon or tooltip font referenced by the profile but missing from the source folder, the same prompt lists those files. **Use existing files** keeps the matching files linked in the copy. **Continue without** lets ACCT use its fallback for the missing icon or font.

When leaving a profile with unsaved changes, **Cancel** keeps the profile and edits open. **Save** writes the edits before continuing. **Discard changes and continue** leaves the saved JSON files as they are. Imported images and fonts are copied immediately and remain in the profile folder. **Esc** and **X** in that prompt work like **Cancel**.

**Character JSON** keeps a separate draft for each character while the profile is open, including characters hidden by search. Use **Apply JSON to selected character** before saving a draft to the profile. When leaving with unapplied drafts, **Cancel** keeps them open. If the profile also has other unsaved edits, **Save and discard drafts** saves those edits before leaving.

### If another window has saved the profile

The editor lists the files that changed on disk and offers three choices.

- **Cancel** keeps your unsaved edits open.
- **Save a copy…** saves your version in another folder and preserves the other window's work.
- **Overwrite anyway** replaces the saved profile with your version, including fields you did not edit. The replaced files are kept as `.bak` backups.

## Building from source

Open `ACCTDatabaseEditor.csproj` in Visual Studio with the .NET Framework 4.8 targeting pack. The executable and this README are copied to `bin\Debug` or `bin\Release`, depending on the build configuration.
