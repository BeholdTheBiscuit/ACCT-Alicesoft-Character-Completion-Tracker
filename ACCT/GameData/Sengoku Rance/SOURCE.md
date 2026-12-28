# Sengoku Rance character database

## Sources

The database is based on the AliceSoft Wiki pages [Sengoku Rance: Character clears](https://alicesoft.miraheze.org/wiki/Sengoku_Rance:Character_clears), [Walkthrough](https://alicesoft.miraheze.org/wiki/Sengoku_Rance:Walkthrough), [Commanders](https://alicesoft.miraheze.org/wiki/Sengoku_Rance:Commanders), [Commanders/All](https://alicesoft.miraheze.org/wiki/Sengoku_Rance:Commanders/All), [Skills](https://alicesoft.miraheze.org/wiki/Sengoku_Rance:Skills), and the [CG Guide](https://alicesoft.miraheze.org/wiki/Sengoku_Rance:CG_Guide). Sill's CG details also use the [GameFAQs walkthrough](https://gamefaqs.gamespot.com/pc/936089-sengoku-rance/faqs/58210).

## Data mapping

- The database contains 66 records, including Rance, Sill, and Hibachi.
- Numbered character-clear steps are stored in `Requirements`. Recruitment information from the walkthrough is stored in `HowToObtain` and `CaptureRequirements`.
- CG entries are stored in `CGList` as character-specific checklist items. Notes and requirements associated with a CG remain with that entry. General character notes are stored in `OtherNotes`.
- Commander type, special skills, and affiliation come from the commander-category pages. Ability names and tooltip descriptions are stored separately in `Skills`.
- `StatisticsContent` contains the commander-stat and parameter tables. Bold values identify statistics that are particularly high for the character's commander type. Relevant table notes are included with the statistics.
- `Metadata` stores the clan or group, commander class, and other profile fields. The `affiliation` field groups Leazas and Zeth characters under Foreigner. Route names and character availability are recorded in `routes.json` and `AvailableRoutes`.
- All 66 character portraits use 186 × 220 px portraits extracted from Sengoku Rance, including Gekkou and Hibachi. The gallery files use the green Sayagata background. Each separate details portrait adds an opaque scroll frame over the cropped edges. The sets are stored in `images/sayagata-scroll/` and `images/sayagata-scroll/details/`.

The wiki and walkthrough details may change. Check the linked sources and the game version when a detail needs confirmation.
