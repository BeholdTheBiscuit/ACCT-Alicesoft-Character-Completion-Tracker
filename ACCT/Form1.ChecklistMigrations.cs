using System;
using System.Collections.Generic;
using System.Linq;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private static void MigrateRewrittenChecklistSteps(string gameId, CharacterProgress saved, Character target)
        {
            switch (gameId + "/" + target.Name)
            {
                case "daiakuji/Komiya Yoko":
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("Put Yume and Youko in the same location and they escape. (Does not happen in \"Ehavilla route\")",
                         "Put Yume and Yoko in the same location and they escape. (Does not happen in \"Ehavilla route\")"),
                        ("Put Yume and Youko in the same location. After 2 events talk to Youko again.",
                         "Put Yume and Yoko in the same location. After 2 events talk to Yoko again."));
                    break;
                case "daiakuji/Yume":
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("Put Yume and Youko in the same location and they escape. (Does not happen in \"Ehavilla route\")",
                         "Put Yume and Yoko in the same location and they escape. (Does not happen in \"Ehavilla route\")"),
                        ("Put Yume and Youko in the same location. After 2 events talk to Youko again.",
                         "Put Yume and Yoko in the same location. After 2 events talk to Yoko again."),
                        ("Talk to Youko.",
                         "Talk to Yoko."));
                    break;
                case "daiakuji/Big Arthur":
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("Recruit Calikorirli and he will join the following turn",
                         "Recruit Calicoliluri and he will join the following turn"));
                    break;
                case "daiakuji/Tenkai Umine":
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("Complete the event \"Female Pirates~ 女の子海賊隊～\" in Nankou twice. She can now be fought in Panaji",
                         "Complete the \"Observe Girl Pirates\" and \"Meet with Girl Pirates\" events (女の子海賊隊) in Nankou twice. She can " +
                            "then be fought in Panaji."),
                        ("Capture her and H her 3 times",
                         "Capture her and use Seduce three times."));
                    break;
                case "daiakuji/Calicoliluri":
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("H her twice",
                         "Use Seduce twice"));
                    break;
                case "daiakuji/Mizuumi Kazuki":
                    RenameRewrittenSteps(saved.CGRequirements, target.CGRequirements,
                        ("Send Akuji for the third \"Hanny Engineering (bribes)\" event.",
                         "Complete \"Hanny Engineering (Bribe) ハニー土木（裏金取り）\" for the third time."),
                        ("Send Akuji for the second \"Hanny Engineering (bribes)\" event.",
                         "Complete \"Hanny Engineering (Bribe) ハニー土木（裏金取り）\" for the second time. This is the first of two CGs earned " +
                            "by completing the event three times."));
                    break;
                case "daiakuji/Takega Satsu":
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("When starting a new game you'll be given the choice of getting her route.",
                         "Start a new game and choose Satsu's Wish."));
                    break;
                case "daiakuji/White Wolf Dan":
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("Talk to him",
                         "Talk to him once to start his personal event chain."));
                    break;
                case "daiakuji/Furutaka Mui":
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("With fewer than 10 subordinates, select \"Scout YS League Member\" in Midorigaoka to recruit the YS League Girl.",
                         "With fewer than 10 subordinates, select \"Scout YS League Member\" in Midorigaoka. The event appears only after Shimamoto Jun has joined."));
                    break;
                case "daibanchou/Doctor Ravi":
                    RenameRewrittenSteps(saved.CGRequirements, target.CGRequirements,
                        ("CG [9-4-3] — Final obscene-dream CG: cure all the girls, wait for the automatic event, follow the story " +
                            "and complete the starred event in Saporo.",
                         "CG [9-4-3] — Final treatment: cure all ten girls and fully repay BS Finance. After the start-of-turn " +
                            "events, get the dream-treatment device at the Saporo research institute. Win the final treatment battle at " +
                            "the hospital on a later turn."));
                    break;
                case "daibanchou/Shirayuri Sayuri":
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("In the Nation Chapter, start a turn with Zanma Rouga below 19 HP to trigger Sayuri’s recruitment.",
                         "In the Nation Chapter, start a turn with Zanma Rouga below 20 HP to trigger Sayuri’s recruitment."));
                    break;
                case "daibanchou/Senpuuji Yuuna":
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("Speak to her 3 times in the Conversation Phase.",
                         "Speak to her three times in the Conversation Phase."),
                        ("Speak to her in the Conversation Phase after her level has been raised about 10 times (Value on right side " +
                            "should be at or above 149).",
                         "Speak to her in the Conversation Phase after at least ten level-ups. The EXP value on the right must be at " +
                            "least 149."));
                    break;
                case "daibanchou/Shinoda Kansuke":
                    // The old first tank and strongest tank checkboxes describe separate results.
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("After suppressing Nihon Bridge, trigger the event Kansube Goes Shopping.",
                         "After suppressing Nihon Bridge, trigger \"Kansuke Goes Shopping\"."),
                        ("After suppressing Akibahara, trigger the event Kansube Goes Shopping.",
                         "After suppressing Akibahara, trigger \"Kansuke Goes Shopping\"."),
                        ("Speak to him in the Conversation Phase 5 times until he makes the strongest tank.",
                         "After the initial request, speak to him five times with at least 300 BP each time. The fifth tank is the " +
                            "strongest."),
                        ("Speak to him a few times in the Conversation Phase until he completes a tank. This costs you 300 BP.",
                         "Speak to him in the Conversation Phase to get the 300 BP request. Speak to him again with at least 300 BP " +
                            "to complete the first tank at that cost."));
                    break;
                case "daibanchou/Takabane Sae":
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("Defeat her and you will be given two choices.",
                         "Defeat Takabane Sae in the Death Match and choose whether to imprison or release her."));
                    break;
                case "daibanchou/Tanzawa Nina":
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("Buy out ALL the items (last item made available ~turn 55) in the Tantan Shop located in Akibahara.",
                         "Buy all the items at the Tantan Shop in Akibahara."));
                    break;
                case "daibanchou/Touma Kanata":
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("This character clear is obtained before recruiting Touma. While fighting in the Shin Juku region, Zanma " +
                            "Gou will provide information about him. Then two events should happen between Touma and Mitamazuka Youki " +
                            "during the Independent's turn. Do not capture or kill Youki before both events or you will miss this star.",
                         "Before recruiting Touma, hear Zanma Gou's report while fighting in Shin Juku. Once Touma appears at his " +
                            "shop, wait for the two Touma and Mitamazuka Youki events during the Independents' turns."));
                    break;
                case "daibanchou/Cat Banchou":
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("Once you have the cat food persuade him in the Prison Phase. (Not true, you still can get the cat food " +
                            "even after you get Hawaiian vacation ticket from Idagawa Ren's ability and 2 persuasion required) (You can " +
                            "also get the cat food from Interrogation)",
                         "Persuade him twice in the Prison Phase once you have the cat food. The first attempt plays his refusal " +
                            "scene."),
                        ("Afterwards, buy any 3 items in Akibahara by triggering the event \"Shopping: Tantan HQ\". (You can buy more) " +
                            "These 3 items cannot be the last 3 items, for what you are aiming for is a good customer lucky draw by " +
                            "Tanzawa Nina.",
                         "Trigger \"Shopping: Tantan HQ\" in Akibahara and buy at least three items."),
                        ("After at least 3 draws, when you leave, Tanzawa Nina will give you cat food as a frequent customer reward.",
                         "Leave the shop after your third purchase to receive cat food from Tanzawa Nina."));
                    break;
                case "daibanchou/Sion":
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("After clearing the previous star, station Sion along with Zanma Rouga on Aomory for an event. Then station " +
                            "them together in any region for a second event.",
                         "After the fourth star, station Sion in Aomory for an event. Then station her with Zanma Rouga in any " +
                            "region for a second event."),
                        ("Trigger the event \"Date with Sion\" in Aomory. Her love level must be above 7 for this one.",
                         "Trigger \"Date with Sion\" in Aomory when her love level is exactly 7."),
                        ("Obtain her ending.",
                         "Obtain Sion's ending. She must have the highest love level among the heroines when you enter the Demon " +
                            "World in Shin Juku."));
                    break;
                case "daibanchou/Kongomaru Aya":
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("Start of turn event during the Nation Chapter when you have over 5000 BP and 0 debt.",
                         "In the Nation Chapter, start a turn with at least 5,000 BP and no debt."),
                        ("Start of turn event when you have less than 99 BP and her loyalty is at 90% or above. You will gain 300 " +
                            "BP. This event has incredibly low priority, so if you're trying to clear her, you might need to " +
                            "purposefully clear out other start of turn events to make space for this one.",
                         "In the Nation Chapter, after speaking to Aya twice in the Conversation Phase, start a turn with 99 BP or " +
                            "less and her loyalty at 90% or higher. The event grants 300 BP."),
                        ("Start of turn event during the Nation Chapter. You must have Hotta Daigo in your team (might need to " +
                            "station her with Daigo).",
                         "In the Nation Chapter, after speaking to Aya twice in the Conversation Phase, station her with normal " +
                            "Hotta Daigo for a start-of-turn event."),
                        ("Start of turn event during the Nation Chapter when you have over 2000 BP and 0 debt.",
                         "In the Nation Chapter, start a turn with at least 2,000 BP and no debt."));
                    break;
                case "daibanchou/Iori":
                    RenameRewrittenSteps(saved.Requirements, target.Requirements,
                        ("Event auto-triggered at the beginning of a turn after her XP is at or above 109.",
                         "With Kyoudou Senna in the army, wait for the start-of-turn event once Iori's EXP needed for the next level " +
                            "reaches 109 (two level-ups)."),
                        ("Event auto-triggered at the beginning of a turn after she levels several time more.",
                         "See the intermediate start-of-turn events at EXP 113 and 117, then the fourth-star event at EXP 121 (five " +
                            "level-ups)."));
                    break;
                case "sengokurance/Kojika Yamanaka":
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("Conquer the Mouri Clan.",
                         "Conquer the Mouri Clan after Kojika's chain of events."));
                    break;
                case "sengokurance/Motonari Mouri":
                    // The old checkbox confirms that the curse was lifted, with no record of the intermediate steps.
                    RenameRewrittenSteps(saved.CaptureRequirements, target.CaptureRequirements,
                        ("Lift Motonari's curse.",
                         "Wait for the event on Mouri’s turn that confirms the curse is lifted."));
                    break;
            }
        }

        private static void RenameRewrittenSteps(List<RequirementProgress> saved, List<CharacterRequirement> target,
            params (string Previous, string Current)[] rewrites)
        {
            if (saved == null || target == null) return;

            foreach (var rewrite in rewrites)
            {
                if (!target.Any(step => step != null && step.IsCheckable &&
                    string.Equals(step.Description, rewrite.Current, StringComparison.OrdinalIgnoreCase))) continue;
                if (saved.Any(step => string.Equals(step?.Description, rewrite.Current, StringComparison.OrdinalIgnoreCase))) continue;

                var previous = saved.FirstOrDefault(step =>
                    string.Equals(step?.Description, rewrite.Previous, StringComparison.OrdinalIgnoreCase));
                if (previous != null) previous.Description = rewrite.Current;
            }
        }
    }
}
