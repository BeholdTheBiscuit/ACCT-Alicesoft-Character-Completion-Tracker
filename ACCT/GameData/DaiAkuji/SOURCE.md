# DaiAkuji character database

## Sources

Recruitment, character clears, routes, and CG details draw on the saved AliceSoft Wiki [Walkthrough](https://alicesoft.miraheze.org/wiki/Daiakuji:Walkthrough), [Character clears](https://alicesoft.miraheze.org/wiki/Daiakuji:Character_clears), and [CG guide](https://alicesoft.miraheze.org/wiki/Daiakuji:CG_guide). Individual character pages supply alternate names and romanizations where available. The character records were also reviewed against the revised Character clears text to retain recruitment steps, conditions, and related notes.

Initial statistics and event-specific recruitment changes were checked against the extracted English game scripts. The review also covered unit templates, source versions, discrepancies with the guides, and in-game terminology.

Keep the existing Randomly named YS League Girl (Midorigaoka) entry when aligning with the wiki. The Furutaka Mui comparison is intentionally excluded from future wiki audits.

The bundled `game_progress.json` uses the walkthrough and CG guide for campaign milestones, dungeons and rewards, collection, and endings. The zoo objectives track rewards at 11 and 31 animals. The GAL Burger epilogue is tracked as a Game Progress objective.

## Data mapping

- The database contains 120 character records. `Metadata` holds affiliations, range, capture region, loyalty and class information, with field definitions in `ui.json`.
- Recruitment, character clears, and CGs use `CaptureRequirements`, `Requirements`, and `CGList`. Introductory recruitment text can also appear in `HowToObtain`. Route names are maintained in `routes.json`.
- `StatisticsContent` uses source-verified initial values or identified unit-template values where applicable. Available portraits and thumbnails are stored in `images/` and `thumbnails/`.
