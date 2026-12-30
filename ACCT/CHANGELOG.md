# ACCT Changelog

## 1.5.1

### Updates and Game Progress

- **One-click updates.** In ACCT, update from the startup prompt or **Help → Check for updates…**. You can cancel the download. If installation fails, ACCT restores the previous version. Updates keep your saves, settings, and custom profiles and clean up obsolete, unmodified files.
- **Game Progress links.** In the Database Editor's Game Progress Workspace, use **Link This run...** to link an objective to a Recruitment, Character Clear, or CG step. In ACCT, completing the linked objective also records **Ever** when enabled. **Reset current playthrough** preserves completed Character Clear and CG checkmarks. Readable IDs let you rename linked steps without losing their links or saved checkmarks. ACCT still loads older text-based links and saves. See the [custom game guide](CUSTOM_GAMES.md#linked-checkboxes).
- **Checkbox groups.** In the Database Editor's Game Progress Workspace, use **Checkbox group…** to choose which objectives belong to a summary checkbox. In ACCT, checking the summary checks every member. Clearing it restores your manual checkmarks, even after a restart.

### Interface

- Resize the main window and floating Game Progress by dragging just outside their sides or bottom. Their compact title bars have a matching top edge.
- In ACCT, statistics tables borrow space from neighboring columns for long text, including tables created in the Database Editor for custom profiles. Text wraps when space runs out.
- Reduced flicker when scrolling the **Tags** menu with the mouse wheel. Neutral tags no longer have a leading dot.
- Fixed garbled placeholder text in the search box in dark mode.

### Anchor Mode

- Docked Game Progress no longer shows an extra line along the bottom when placed below the game or beside a panel.
- Fixed the Windows error sound when a game enters fullscreen and ACCT exits Anchor Mode.

### Character data

- Shared recruitment and Character Clear steps stay in sync between the profiles of Aoba Youko and Ichirou, Tsutsui Asagao and Panichi, and Takayama Hami and Rikupechi. Aen and Tate also share their final recruitment checkmark. Existing checkmarks carry over.
- In DaiAkuji, corrected “Randomly named YS League Girl (Midorigaoka)” to **Furutaka Mui**. **Scout YS League Member** recruits a randomly named YS League Girl in patch 1.04. In patch 1.05, the first selection recruits Mui and later selections recruit generic girls.
- In Sengoku Rance, clarified CG unlock conditions and added references to the relevant Character Clear steps.
- In DaiBanchou (Big Bang Age), aligned recruitment windows, Character Clear requirements, and profile notes with the updated wiki.

## 1.5

### DaiAkuji Game Progress

- In ACCT, track campaign milestones, dungeons, rewards, items, global CGs, endings, and New Game+ unlocks. Reset **This run** while keeping **Ever** records. When linked objectives update together, Game Progress summarizes the changes beside **Log…**, which opens the full history.
- In **Game Course**, record your best victory week by ending and mode, and your highest weekly income. **Current week** tracks the ongoing run and includes the Kofun reminder for King Binonon.
- Game Progress follows the app's language and theme. It offers Compact view, collapsible sections, item filters, and Always on top. At narrow widths, tab labels wrap and arrows reveal hidden tabs.

### Database Editor

- Build Game Progress tabs, sections, and objectives in the **Game Progress Workspace** with a live preview. Configure rewards and link profile checklists.
- In **Number settings…**, let counters start blank and keep separate records by category and setup. Reuse objective names and setup choices or enter custom values.
- Link checklist steps in the editor so they share a checkmark in ACCT across Recruitment, Character Clear, or CG. DaiAkuji uses this for all three Ippatsu recruitment pairs.
- Badge acronyms are limited to two characters. The editor and validator flag longer values, and older profiles still load with a valid fallback.
- Choose a built-in font or include a font in the profile folder for ACCT to display. **Save As** copies the font with the profile. In **Metadata → Edit game fields**, bold individual labels in ACCT's character details or select **Bold all labels**.

### Gallery and interface

- Use **−** and **+** on the menu bar for two, three, or four gallery columns, including in Anchor Mode. Drag the divider in the main window to resize the gallery. Tiles rearrange on release. Both modes remember width adjustments when switching columns, and the main window restores its gallery width and column count when you reopen ACCT.
- Gallery filters share the available row width. If a filter returns no matches, the details pane keeps the last character in view. **Shift-click** selects a range for checklist, favorite, and sorting actions. **Ctrl-click** selects alternate entries in advanced completion filters.
- Automatically send characters to the bottom based on checklist status, with separate dimming for automatic and manual moves. Use **Options → Don't update linked checkboxes** to edit linked profile and Game Progress checkboxes independently.
- Improved gallery crops, side badges, name wrapping, affiliation headers, and dark portrait placeholders. Thumbnail status markers no longer show tooltips.
- Narrow statistics tables wrap text more cleanly. The **Law** column in **Territory control** gets extra room when needed in DaiAkuji and DaiBanchou.

### Windows and translations

- ACCT has compact title bars and new app icons. Windows repaint more smoothly on opening, restoring, maximizing, and switching themes.
- Dialogs follow ACCT's visual style.
- Interface translations cover more labels, including custom checklist names.

### Anchor Mode

- Game Progress opens below the profile when space allows. Drag the handle above its tabs and release to share either side panel, dock beside it, or dock below the game. If there is too little room, Game Progress opens in a separate window.
- Resize a shared panel from either half or drag its divider to redistribute height. The profile and Game Progress resize live. The profile and side-by-side Game Progress can narrow to 228 px.
- Drag a lower edge to resize it, double-click to return to automatic height, or hold **Shift** to align and resize the panels together. Bottom edges snap within 10 px.
- Panels align with the visible game frame, can extend below short game windows, and can pull away from screen edges. Docked Game Progress keeps its position and scroll position when restored. Anchor Mode also detects the DaiTeikoku executable.

### Character data

- Updated Japanese names and romanizations across all four games and aligned names, recruitment, Character Clear, CG conditions, and notes with the wiki where applicable.
- **DaiAkuji:** Added Kohara Koharu and Tanzawa Shizu, moved informational notes out of checklists, corrected the zoo thresholds to 11 and 31 animals, and made any of the three departure outcomes count for Hasekura Haine and Momoyama Linda.
- **DaiBanchou:** Added White Ninja and Shoutoku Taishi, shortened area labels, and aligned route restrictions, recruitment, Character Clear, and CG requirements with the revised wiki.
- **DaiTeikoku:** Added and expanded biographies, updated portraits, moved recommended fleets to **Other Notes**, and clarified the starting-level threshold for admirals.
- **Sengoku Rance:** Updated all 66 portraits with a green Sayagata background and scroll frame, and reorganized recruitment checklists.

## 1.1.0 · Dark Mode

- Choose **Dark** under **Options → Theme**. ACCT remembers your choice and applies it to the gallery, profiles, filters, tooltips, and JSON validator.
- Scrollbars match across the gallery, profile panel, tag picker, and validator.
- Fixed low contrast in filter selections and gallery badges across both themes.
- In the Database Editor, you can assign a separate portrait badge image for ACCT's Dark theme or use the same image in both themes.
- Expanded the DaiAkuji roster and updated character data.

## 1.0.1 · Anchor Mode

- Added **Anchor to any window**. Choose the tracker profile separately from the window you anchor to.
- In Anchor Mode, the taskbar icon brings ACCT and the game window forward together. The menu wraps and the details panel can narrow.
- Fixed filter popups requiring an extra click to switch in Anchor Mode.
- Fixed missing section content when entering Anchor Mode and profile popups closing after brief focus changes.
- Wide statistics tables stack in narrow panels. DaiAkuji and DaiBanchou show territory control in a separate table.

## 1.0 · First public release

- Track DaiAkuji, DaiBanchou, DaiTeikoku, and Sengoku Rance in ACCT. Recruitment, Character Clear, and CG or event checklists save automatically.
- Search the gallery, mark favorites, and filter by completion, affiliation, tags, or route. Anchor Mode places ACCT beside supported game windows.
- Reset recruitment and unfinished Character Clears separately.
- Create custom profiles in the standalone Database Editor and validate their JSON and assets before using them in ACCT.
- Included English, Italian, Spanish, Simplified Chinese, and Japanese interface languages.
