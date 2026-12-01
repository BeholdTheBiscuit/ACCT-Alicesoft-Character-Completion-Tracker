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
- **Anchor Mode** — place the gallery and character details on either side of a supported game window.
- **Custom game profiles** — use the standalone ACCT Database Editor to create character databases with portraits, checklists, and custom metadata.

## Finding characters

- Search by name or narrow the gallery by status, affiliation, route, or tags. Route filters appear for profiles that define routes. Use the arrow keys to move through the gallery when the search box is out of focus.
- Use **Sorting** to switch between affiliation and alphabetical order. Favorites stay at the top of the results. If affiliation headers are enabled, click a header to collapse its group and the group counter to reopen it. Turn off **Show affiliation headers** under **Sorting** to use the affiliation filter.
- Character notes can flag missable events and other risks. For campaign steps, consult a walkthrough. The bundled databases vary in coverage. See the [game sources](ACCT/GameData/README.md) for references and known gaps.

## Playing with ACCT open

Open a supported AliceSoft game in windowed mode, then choose **Options → Anchor to AliceSoft Game**. ACCT places the gallery and character details beside the game and follows its window. Use **Exit Anchor Mode** to restore the usual layout.

The interface supports English, Italian, Spanish, Simplified Chinese, and Japanese. Character text uses the language of the database.

## Backing up progress

Keep a copy of the `ProgressSaveFile` folder next to `ACCT.exe`. **Options → Open Progress Folder** opens the active game's save folder. If you move or rename a custom database, ACCT may open a separate progress slot because it identifies custom profiles by their file path.

## Custom games and further help

- **Game → Custom Game…** opens a custom profile. Select its `characters.json` or the accompanying `ui.json`.
- Use the standalone **ACCT Database Editor** to create or edit custom profiles. See the [custom game guide](ACCT/CUSTOM_GAMES.md) for setup, JSON formats, and validation.
- See the [thumbnail guide](ACCT/THUMBNAILS.md) for image paths, transparency, and the crop tool.

## Roadmap

- **1.5 — Campaign objective tracking.** Track campaign objectives from start to finish in at least one of the included games.
- **2.0 — Full coverage for all four games.** Complete campaign objective tracking for DaiAkuji, DaiBanchou, DaiTeikoku, and Sengoku Rance.
- **After 2.0 — Walkthroughs.** Add step-by-step guides to complement the campaign tracker.

![ACCT roadmap from version 1.5 through post-2.0 walkthroughs](docs/ACCT-2.0-Roadmap.png)
