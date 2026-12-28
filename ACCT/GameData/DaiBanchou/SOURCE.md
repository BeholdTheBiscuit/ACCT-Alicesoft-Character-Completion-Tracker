# DaiBanchou character database

## Sources

Character data is based on the AliceSoft Wiki pages [Big Bang Age: Character walkthrough](https://alicesoft.miraheze.org/wiki/Big_Bang_Age:Character_walkthrough), saved from revision 168869 (last edited 27 March 2026), and [Big Bang Age: Character stats](https://alicesoft.miraheze.org/wiki/Big_Bang_Age:Character_stats), saved from revision 167898. Both pages identify their content as available under the Creative Commons Attribution-ShareAlike 4.0 International license (CC BY-SA 4.0). Adapted wiki text retains attribution and the same license; the ACCT application code is separate.

The 1.5 database incorporates the revised seven chapters of the character walkthrough. Selected recruitment thresholds, route restrictions, reward prices, and event conditions were checked against the original Japanese game scripts and English patch terminology.

Route availability was reviewed against the [Conquest walkthrough](https://alicesoft.miraheze.org/wiki/Big_Bang_Age:Conquest_walkthrough) and the Character walkthrough.

White Ninja and Shoutoku Taishi use base statistics from the character table in `0001.DAT` inside `大番長DA.ald` (IDs 177 and 279). Their recruitment checklists follow the Kyou deployment and Shinoda Kansuke's conversation logic in `大番長.ain`.

The portraits for White Ninja and Shoutoku Taishi come from `cg0426.QNT` and `cg0420.QNT` in `大番長GA.ald`. Shoutoku Taishi shares the Tank #5 portrait, which depicts the crew member.

## Data mapping

- The database contains 93 character records. Chapter headings are stored in the `area` metadata field and used for grouping and filtering.
- Recruitment steps are stored in `CaptureRequirements`. Actionable steps are checkable. Notes and conditions appear without a checkbox. An alternative can replace the preceding step or the whole checklist through `AlternativeScope`.
- Character-clear steps are stored in `Requirements`. Notes belonging to a clear remain in that section.
- CG entries are stored in `CGList`; related notes remain with their CG entries. General character notes are stored in `OtherNotes`.
- Character abilities use `Skills`, with ability names separated from their tooltip descriptions.
- `StatisticsContent` contains the Stats and Types tables for all 93 records. The original 91 records use the wiki's values. In the Types table, bold categories are represented as Character Type and underlined categories as Type Advantage. Relevant footnotes from the Character stats page appear beneath the tables for affected characters.
- The wiki's Bond and Range values are stored under `loyaltyType` and `range` in `Metadata`. `routes.json` defines Senna’s and Kunagi’s routes.
- Supplied character portraits are stored in the image folders. The portrait canvases preserve the source aspect ratio and use an appropriate fill for transparent or non-transparent source backgrounds. Characters without a dedicated portrait use the generic unknown-character image.

Wiki pages and game details may change. Check the linked sources and the game version when a detail needs confirmation.
