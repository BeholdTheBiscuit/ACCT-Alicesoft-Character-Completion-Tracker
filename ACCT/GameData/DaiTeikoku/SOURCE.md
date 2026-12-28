# DaiTeikoku character database

## Sources

The database uses the AliceSoft Wiki pages [Daiteikoku: Characters](https://alicesoft.miraheze.org/wiki/Daiteikoku:Characters), [Daiteikoku: Admirals](https://alicesoft.miraheze.org/wiki/Daiteikoku:Admirals), [Daiteikoku: Events](https://alicesoft.miraheze.org/wiki/Daiteikoku:Events), and [Daiteikoku: Guides](https://alicesoft.miraheze.org/wiki/Daiteikoku:Guides). Individual character pages provide additional affiliation, identity, recruitment, ability, biography, and note details. The biographies also draw on the Characters and Admirals pages. Recommended fleet formations appear in Other Notes.

The commander fleet data is based on the Japanese wiki's [Daiteikoku commander abilities table](https://alice.xfu.jp/doku.php?id=%E5%A4%A7%E5%B8%9D%E5%9B%BD%3A%E8%83%BD%E5%8A%9B%E4%B8%80%E8%A6%A7). Its command values, four fleet-slot modifiers, initial levels, level-up modifiers, and initial fleets are rendered in English in the database.

Fleet data was compared with the game scripts, and some discrepancies remain under review. Route availability also draws on the [Endings guide](https://alicesoft.miraheze.org/wiki/Daiteikoku:Endings).

## Data mapping

- The roster contains 92 records. The `area` metadata field uses the character affiliation or roster faction heading.
- `HowToObtain` and `CaptureRequirements` contain recruitment information from the Admirals, character, and Guides pages.
- Character abilities use `Skills`, with each ability name separated from its tooltip description.
- `Metadata` holds identity details such as age, race, sex, Japanese name, and romanization. Fields configured for Biography appear before the `Biography` text. Selected biographies also use the [Japanese Wikipedia entry](https://ja.wikipedia.org/wiki/大帝国) and [AliceSoft's Azteca Empire character page](https://enquete.alicesoft.com/daiteikoku/chr09.html).
- `StatisticsContent` contains Fleet Statistics where the source provides data. The table records command points, growth rate, fleet-slot modifiers, initial level, and starting fleet. For variable initial levels in the standard campaign, the game counts the star systems controlled when the admiral joins. The thresholds are level 1 at 5–9, level 2 at 10–14, level 3 at 15–19, level 4 at 20–25, and level 5 at 26 or more. Below 5, the admiral keeps their current level, normally 0.
- Event entries from the Events page are stored in `CGList` and displayed under the game's Events section. `OtherNotes` contains general character notes and commentary.
- The database uses recruitment and Events objectives. Route definitions are in `routes.json`, with documented availability restrictions in `AvailableRoutes`.
- For 33 characters, including Rasshara and Mau Mau, the original 227 × 400 px wiki JPG supplies both the portrait and the gallery crop. Additional profiles, including Vichy, use supplied JPGs with the blue grid already in the image. Where an individual page was unavailable, the record uses roster, event, and guide material.

Wiki content and game details may change. Check the linked sources and the game version when a detail needs confirmation.
