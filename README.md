# ACCT — AliceSoft Character Completion Tracker

ACCT is a portable Windows tracker for character recruitment, Character Clear, and CG or event progress.

## Quick start

ACCT and the Database Editor require **.NET Framework 4.8 or 4.8.1** on Windows. If it is missing, install the Runtime. [Microsoft .NET Framework 4.8 download](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48)

1. Extract the release folder and run `ACCT.exe`.
2. Open **Game** and choose DaiAkuji, DaiBanchou (Big Bang Age), DaiTeikoku, or Sengoku Rance. DaiAkuji opens by default.
3. Select a character and check off objectives as you complete them. Progress is saved automatically.

![ACCT showing the DaiAkuji character gallery on the left and Aoba Youko’s profile and checklists on the right](docs/acct-screenshot.jpg)

## Features

- **Four included games** — DaiAkuji, DaiBanchou, DaiTeikoku, and Sengoku Rance.
- **Separate progress tracking** — track recruitment, Character Clear, and CGs or events with individual checklists.
- **DaiAkuji Game Progress** — open **Options → Game Progress** to track milestones, dungeons and rewards, collection, endings, and New Game+ setup. **Reset current playthrough** clears the current run and preserves historical records.
- **Searchable character gallery** — find characters by name, pin favorites, change the sort order, and filter by status, affiliation, route, or tags. Use **−** and **+** on the menu bar to choose two, three, or four columns. Drag the divider to adjust the gallery width. The main window remembers your chosen width and column count when you reopen ACCT.
- **Anchor Mode** — place the gallery and character details on either side of a game window, including games you track with a custom profile.
- **Custom game profiles** — use the standalone ACCT Database Editor to create character databases with portraits, checklists, and custom metadata.

## Finding characters

- Search by name or narrow the gallery by status, affiliation, route, or tags. Route filters appear for profiles that define routes. Use the arrow keys to move through the gallery when the search box is out of focus.
- Use **Sorting** to switch between affiliation and alphabetical order. Favorites stay at the top of the results. If affiliation headers are enabled, click a header to collapse its group and the group counter to reopen it. Turn off **Show affiliation headers** under **Sorting** to use the affiliation filter.
- Character notes can flag missable events and other risks. For campaign steps, consult a walkthrough. The bundled databases vary in coverage. See the [game sources](ACCT/GameData/README.md) for references and known gaps.

## Playing with ACCT open

Open the game in windowed mode. Choose **Options → Anchor to AliceSoft Game** for a supported AliceSoft runtime, or **Options → Anchor to any window** to select another application window. Select your game database separately from the **Game** menu.

ACCT places the gallery and details beside the game and follows it when it moves. The minimum gallery width depends on the column count and how the menu fits. The details panel can narrow to 228 px. With **Anchor to any window**, ACCT can shift the game horizontally to make room while preserving its size. Wide statistics tables stack as the details panel narrows.

In Anchor Mode, drag the handle above the Game Progress tabs to a highlighted area to dock it. You can place it beside or within a side panel, or below the game when space allows. Game Progress can also stay in its own window.

**Resize both side panels together:** Hold **Shift** while dragging the bottom edge of either side panel. Press or release **Shift** during the drag to switch between resizing both panels and resizing one panel.

Click the **ACCT** taskbar icon to bring the game and panels forward. Use **Options → Exit Anchor Mode** to restore the usual layout, or **Options → Close ACCT** to quit while anchored.

The interface supports English, Italian, Spanish, Simplified Chinese, and Japanese. Character text uses the language of the database.

## Backing up progress

Keep a copy of the `ProgressSaveFile` folder next to `ACCT.exe`. **Options → Open Progress Folder** opens the active game's save folder. If you move or rename a custom database, ACCT may open a separate progress slot because it identifies custom profiles by their file path.

For a new playthrough, choose **Options → Reset recruitment…** to clear recruitment checkmarks throughout the active profile. Characters who start recruited stay recruited. Use **Options → Reset unfinished Character Clears…** to clear partially completed Character Clear checklists and keep completed ones. Both commands include characters hidden by filters. Shared checkmarks can also clear in linked checklists. Turn on **Options → Don't update linked checkboxes** to edit linked entries independently in character profiles and Game Progress. ACCT remembers this preference between launches.

## Custom games and further help

- **Game → Custom Game…** opens a custom profile. Select its `characters.json` or an accompanying `ui.json` or `game_progress.json`. ACCT reads `routes.json` from the same folder when available.
- Use the standalone **ACCT Database Editor** to create or edit custom profiles. See the [custom game guide](ACCT/CUSTOM_GAMES.md) for setup, JSON formats, and validation.
- See the [thumbnail guide](ACCT/THUMBNAILS.md) for image paths, transparency, and the crop tool.
- See the [changelog](ACCT/CHANGELOG.md) for changes by version.

## Roadmap

- **Current release (1.5.x) — DaiAkuji Game Progress.** Track campaign objectives alongside character progress.
- **Guide foundation.** Build and test the guide system using complex pages from all four games.
- **First complete game — DaiAkuji.** Complete its guides alongside the existing Game Progress.
- **Game-by-game expansion.** Add guides and Game Progress for each remaining game, one at a time.
- **2.0 — Full coverage for all four games.** Guides and campaign tracking for DaiAkuji, DaiBanchou, DaiTeikoku, and Sengoku Rance.

![ACCT 2.0 roadmap: guide foundation, DaiAkuji, and game-by-game expansion](docs/ACCT-2.0-Roadmap.png)
