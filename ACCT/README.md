# ACCT — AliceSoft Character Completion Tracker

ACCT is a portable Windows tracker for character recruitment, Character Clear, and CG or event progress.

## Quick start

ACCT and the Database Editor require **.NET Framework 4.8 or 4.8.1** on Windows. If it is missing, install the Runtime. [Microsoft .NET Framework 4.8 download](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48)

1. Extract the release folder and run `ACCT.exe`.
2. Open **Game** and choose DaiAkuji, DaiBanchou, DaiTeikoku, or Sengoku Rance. DaiAkuji opens by default.
3. Select a character and check off objectives as you complete them. Progress is saved automatically.

![ACCT showing the DaiAkuji character gallery on the left and Aoba Youko’s profile and checklists on the right](docs/acct-screenshot.jpg)

## Features

- **Four included games** — DaiAkuji, DaiBanchou, DaiTeikoku, and Sengoku Rance.
- **Separate progress tracking** — track recruitment, Character Clear, and CGs or events with individual checklists.
- **Searchable character gallery** — find characters by name, pin favorites, change the sort order, and filter by status, affiliation, route, or tags.
- **Anchor Mode** — place the gallery and character details on either side of a game window, including games you track with a custom profile.
- **Custom game profiles** — use the standalone ACCT Database Editor to create character databases with portraits, checklists, and custom metadata.

## Finding characters

- Search by name or narrow the gallery by status, affiliation, route, or tags. Route filters appear for profiles that define routes. Use the arrow keys to move through the gallery when the search box is out of focus.
- Use **Sorting** to switch between affiliation and alphabetical order. Favorites stay at the top of the results. If affiliation headers are enabled, click a header to collapse its group and the group counter to reopen it. Turn off **Show affiliation headers** under **Sorting** to use the affiliation filter.
- Character notes can flag missable events and other risks. For campaign steps, consult a walkthrough. The bundled databases vary in coverage. See the [game sources](GameData/README.md) for references and known gaps.

## Playing with ACCT open

Open the game in windowed mode. Choose **Options → Anchor to AliceSoft Game** for a supported AliceSoft runtime, or **Options → Anchor to any window** to select another application window. Select your game database separately from the **Game** menu.

ACCT places the gallery and details on either side of the game and follows it when it moves. **Anchor to any window** needs 315 px for the gallery and at least 280 px for the details. ACCT can shift the game horizontally to make room while preserving its size. Wide statistics tables split into stacked blocks as the details panel narrows.

Click the **ACCT** taskbar icon to bring the game and panels forward. Use **Options → Exit Anchor Mode** to restore the usual layout, or **Options → Close ACCT** to quit while anchored.

The interface supports English, Italian, Spanish, Simplified Chinese, and Japanese. Character text uses the language of the database.

## Backing up progress

Keep a copy of the `ProgressSaveFile` folder next to `ACCT.exe`. **Options → Open Progress Folder** opens the active game's save folder. If you move or rename a custom database, ACCT may open a separate progress slot because it identifies custom profiles by their file path.

For a new playthrough, choose **Options → Reset recruitment…** to clear recruitment checkmarks throughout the active profile. Characters who start recruited stay recruited. Use **Options → Reset unfinished Character Clears…** to clear partially completed Character Clear checklists and keep completed ones. Both commands include characters hidden by filters and preserve all CG or event progress.

## Custom games and further help

- **Game → Custom Game…** opens a custom profile. Select its `characters.json` or the accompanying `ui.json`.
- Use the standalone **ACCT Database Editor** to create or edit custom profiles. See the [custom game guide](CUSTOM_GAMES.md) for setup, JSON formats, and validation.
- See the [thumbnail guide](THUMBNAILS.md) for image paths, transparency, and the crop tool.
