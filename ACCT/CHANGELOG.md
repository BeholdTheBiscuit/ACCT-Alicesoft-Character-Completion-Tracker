# ACCT Changelog

## 1.5

### DaiAkuji Game Progress

- Track campaign milestones, dungeons and rewards, items, global CGs, endings, and New Game+ unlocks. Sections summarize **Ever** and **This run** records, and resetting the current run keeps lifetime records.
- Record your best victory week by ending and mode and your highest weekly income in **Game Course**. A separate **Current week** counter includes the Kofun reminder for King Binonon.
- Linked objectives update together. A compact correction banner summarizes changes, and **Log…** opens the history.
- Game Progress follows ACCT's language and theme and offers Compact view, collapsible sections, item filters, and Always on top.
- The window can narrow to match ACCT's details pane and shrink to 300 px in height. Tabs wrap their labels when needed, and round arrows reveal tabs that are out of view.

### Database Editor

- **Game Progress Workspace** lets you build tabs, sections, and objectives with a live preview. Configure counters, reward choices, and links to character checklists.
- **Number settings…** lets counters start blank and keep separate historical records by category and optional setup. Reuse objective names and setup choices from the profile, or enter custom values for either selector.
- The live preview shares Game Progress's scrolling tabs, description wrapping, and correction banner.
- Share checkmarks across Recruitment, Character Clear, and CG entries. DaiAkuji uses this for all three Ippatsu recruitment pairs.
- Badge and thumbnail marker acronyms are limited to two characters. The editor and ACCT's JSON validator flag longer values. Existing profiles still load and use a valid alternate or built-in acronym.
- Custom profiles can select an ACCT interface font or bundle a `.ttf` or `.otf` in the profile’s `fonts` folder. **Save As** carries the imported font with the profile.
- In **Metadata** > **Edit game fields**, use **Bold profile label** for individual metadata labels or **Bold all labels** to select them all. The formatting applies to the labels in the upper-right character card.

### Gallery and interface

- The main window and Game Progress draw their controls together when opening or returning from the taskbar to reduce flicker.
- When you maximize either window or restore its previous size, the current layout stays visible until the new one is ready.
- Switching between Light and Dark updates the main window and Game Progress together, including their title bars.
- The visible affiliation, Tags, and route filter buttons share the full width of the gallery's filter row. When Tags is the only button, it fills the row.
- The **Tags** menu draws the **Must have** and **Exclude if it has** labels and their dropdowns together to reduce flicker when opening the menu in the main window or Anchor Mode.
- Use **−** and **+** on the menu bar to choose two, three, or four gallery columns. The column count changes on click and carries over between the normal window and Anchor Mode.
- Drag the divider between the gallery and the profile to resize the gallery in the main window. The tiles rearrange on release. The gallery uses the same width limits as in Anchor Mode, including a minimum of 300 px for four columns when the menu fits.
- During the session, the normal window and Anchor Mode each remember how far you widened the gallery from its minimum. Changing columns applies that offset to the new minimum, and switching back restores your chosen width if the other layout had to limit it.
- When a search or filter returns no matches, the details pane keeps the last character in view. A multiple selection narrows to that character so actions affect only the visible profile.
- The two-column layout shows larger portraits. In the normal window, portraits stay within the 100 px thumbnail resolution.
- The main window can shrink vertically to just below the profile action buttons. The minimum height adjusts when the buttons wrap onto two rows.
- **Shift-click** selects a range. Complete or clear the chosen checklist scope, manage favorites, or send the selection to the bottom and restore it.
- **Ctrl-click** in advanced completion filters to select every other available checkbox.
- Enable **Options → Don't update linked checkboxes** to edit linked checkboxes independently in character profiles and Game Progress. ACCT remembers this setting between launches.
- Automatically send characters to the bottom of the gallery based on checklist status, with separate dimming options for automatic and manual moves.
- Aligned gallery thumbnail margins and adjusted 17 DaiAkuji thumbnail crops. Tightened spacing around side badges and reduced the font size for wide acronyms below or beside thumbnails.
- In the side badge layout, every portrait gives up 2 px of width, leaving 1 px of padding on each side of the badge text and keeping the tiles aligned.
- Side badge text uses Arial Narrow at 10 px and scales down for wide acronyms such as `WW`.
- Hovering over gallery thumbnails no longer opens the status marker tooltip.
- Character names wrap within the tile when the gallery narrows. Names align left with side badges and center in the space after the status icon in the other layouts.
- The gallery reaches the bottom of the window. Affiliation headers extend across the tile when only a sliver of the selection border would remain visible beside them.
- Fixed missing portraits and loading placeholders using Light colors in Dark Mode.
- Darkened the gray overlay on completed portraits in Dark Mode.
- Matched the colors of Statistics, collapsible headers, and profile buttons to Game Progress.
- Fixed vertical alignment and clipping of wrapped text in statistics table cells when the details panel is narrow.
- In DaiAkuji and DaiBanchou, the **Law** column in **Territory control** widens only when needed to keep values such as **Excellent** on one line.
- Restyled the Anchor Mode window picker, reset confirmations, notices, and copyable errors in Light and Dark. Refined menu borders and hover highlights.
- ACCT, Game Progress, and dialogs with custom title bars use slimmer captions without a program icon. The minimize, maximize, restore, and close controls follow the selected theme and repaint immediately when it changes.
- Fixed the Character Clear label in the Scope menu so it stays translated after selection.
- Fixed hardcoded checklist names in completion menus, filters, progress overlays, and reset prompts. Compact controls now use the profile's configured acronyms.
- Completed missing interface translations across the five supported languages, including the theme and Anchor Mode menus, status badges, and Game Progress controls.
- New ACCT and Database Editor app icons. Open this file from **Help → Changelog**.

### Anchor Mode

- Open **Game Progress** in Anchor Mode to dock it below the character profile when there is room. Drag the handle above the tabs to a highlighted destination. Game Progress can share a panel with the gallery or profile, dock beside either one, or sit below the game. It moves on release and stays in a separate window if there is no room to dock.
- Drag the divider to share height between Game Progress and the gallery or profile. Resize the shared width from either half, or resize a side-by-side Game Progress panel from its outer edge. Side-by-side layouts can use Game Progress's 228 px minimum width. Below the game, its content can shrink to 270 px.
- A panel shared with Game Progress can extend below the game and divides its height evenly when the minimum heights allow it.
- When starting Anchor Mode with limited horizontal space, ACCT favors the right panel while preserving the gallery's minimum width. It can shift the game sideways without resizing it.
- Resize the gallery from its left edge. The gallery rearranges its tiles when the drag ends and keeps **Progress Overlay** on the first menu row. It narrows when the game moves left.
- When only one side touches the screen edge, moving the game away keeps that side's width so the panels can pull away from the edge.
- When you move the game up, panels at the bottom of the screen keep their height and move away from the edge with it.
- The column buttons sit at the bottom right of the anchored menu.
- Docked Game Progress follows the other panels when the game or ACCT is minimized and preserves its dock position and scroll positions on restore.
- Clicking the gallery search field gives ACCT keyboard focus. Click the game to resume playing.
- **Status**, **Scope**, and advanced completion filters open next to their buttons.
- In Anchor Mode, the gallery, character profile, and Game Progress switch themes together, whether Game Progress is docked or floating.
- The panels start at the top of the game's visible frame. Beside shorter games, the gallery and the standalone profile can extend to 500 px when space permits. Automatic extensions stop 8 px above the bottom of the screen's usable area.
- The profile and Game Progress resize live as you drag their outer edges. When you adjust the height of the gallery or profile, the content stays in view and the scrollbar updates as you drag.
- Drag the bottom edge of either side panel to adjust its height independently. Double-click the edge to return to the automatic height.
- Hold **Shift** while dragging a bottom edge to align and resize the gallery, profile, and any Game Progress panel docked beside them or below the game. You can press or release **Shift** mid-drag to switch between joint and independent resizing.
- Statistics tables redraw more smoothly as you resize the anchored profile. The scrollbar and its arrows follow the right edge as you adjust the panel’s width.
- Bottom edges snap into alignment within 10 px, including when Game Progress is docked beside either panel or below the game.
- The right panel can narrow to 228 px with either anchoring option. Anchor Mode also detects `Daiteikoku.exe`.

### Character data

- Added and updated Japanese names and romanizations across DaiAkuji, DaiBanchou, DaiTeikoku, and Sengoku Rance. Added Tougou Maki's age (6) to her biography in DaiTeikoku.
- Moved informational notes out of DaiAkuji's Character Clear checklists.
- Added DaiAkuji profiles and portraits for Kohara Koharu and Tanzawa Shizu. Kohara starts completed. Shizu shares the Kuromon truce clear with Kawahara Iori and has her own CG checklist for the abduction route.
- Any of the three departure outcomes now completes the joint Character Clear for Hasekura Haine and Momoyama Linda.
- Aligned DaiAkuji recruitment, Character Clear and CG requirements, profile notes, and names and event labels with the wiki's English patch terminology. Corrected the zoo reward thresholds to 11 and 31 animals.
- Removed the Nation Chapter prefix from DaiBanchou Area labels.
- Added White Ninja and Shoutoku Taishi to DaiBanchou with portraits, stats, and recruitment steps. Shortened the PGG and NPI area labels.
- Separated DaiBanchou recruitment and CG notes from their checklist steps. Doctor Ravi's notes now show an example enemy lineup at 80% infection.
- Aligned Big Bang Age (DaiBanchou) recruitment, Character Clear requirements, CG conditions, and terminology with the revised wiki walkthrough. Clarified route restrictions, the Legendary Croquette Bread's 999 BP price, and Shimiko and Sayuri's recruitment threshold of below 20 HP for Rouga.
- Standardized **None** and **N/A** for skills.
- DaiTeikoku's fleet statistics now give the level-5 threshold for admirals with a variable starting level. They start at level 5 when you control at least 26 star systems.
- Aligned DaiTeikoku character names, recruitment and event requirements, and skill descriptions with the wiki.
- Updated eight DaiTeikoku portraits, adjusted thumbnail crops, and removed unused copies. Portrait filenames now follow the character names.
- Added and expanded DaiTeikoku biographies. Moved recommended fleet formations and Giga Macro's ending commentary to **Other Notes**.
- Aligned Sengoku Rance character names, recruitment conditions, and event requirements with the wiki. Reorganized Kojika Yamanaka's and Motonari Mouri's recruitment checklists.
- Updated all 66 Sengoku Rance portraits with the extracted small portraits and a green Sayagata background. The detail panel uses a scroll frame that covers the cropped edges.

## 1.1.0 · Dark Mode

- Added a Dark theme under **Options → Theme**. ACCT remembers your choice between launches.
- Applied Dark Mode to the gallery, profiles, filter popups, tooltips, and JSON validator.
- Matched scrollbars across the gallery, profile panel, tag picker, and validator.
- Fixed low contrast in filter selections and gallery badges across both themes.
- Added optional Dark images for portrait badges in the Database Editor. A badge can use the same image in both themes.
- Expanded the DaiAkuji roster and updated character data.

## 1.0.1 · Anchor Mode

- Added **Anchor to any window**. Choose the tracker profile separately from the window you anchor to.
- Fixed the taskbar icon failing to bring ACCT and the game window forward together in Anchor Mode. The menu wraps and the details panel can narrow.
- Fixed filter popups requiring an extra click to switch in Anchor Mode.
- Fixed sections losing content when entering Anchor Mode and profile popups closing during brief focus changes.
- Wide statistics tables stack in narrow panels. DaiAkuji and DaiBanchou show territory control in a separate table.

## 1.0 · First public release

- Released ACCT with profiles for DaiAkuji, DaiBanchou, DaiTeikoku, and Sengoku Rance. Recruitment, Character Clear, and CG or event checklists save automatically.
- Added gallery search, favorites, and filters by completion, affiliation, tags, or route. Anchor Mode places the tracker beside supported game windows.
- Added separate resets for recruitment and unfinished Character Clears.
- Released the standalone Database Editor for custom profiles, with JSON and asset validation.
- Included English, Italian, Spanish, Simplified Chinese, and Japanese interface languages.
