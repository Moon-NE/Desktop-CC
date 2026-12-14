using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MintUnityFull
{
    internal static class DialogueVerification
    {
        internal static IEnumerator Run(FullPet pet, DesktopShell desktop, string folder, Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(1);
            pet.VerificationOwnsMotion = true;
            desktop.Dock(true);
            pet.SetRelocation(false, 5);
            pet.menu.ConfigureChat(true, 15);
            string path = Path.Combine(folder, "settings-dialogue.xml");
            File.WriteAllText(path, "<mint chatSeconds=\"15\" />");
            var previousSettings = Settings.Load(path);
            check(previousSettings.MintTalkHistory == "" && previousSettings.KeqingTalkHistory == "" &&
                  previousSettings.ChatSeconds == 15, "Earlier chat settings load with fresh topic histories");

            foreach (bool keqing in new[] { false, true })
            {
                pet.SelectCharacter(keqing?"keqing":"mint");
                pet.Motion2.SampleForTest("B1", .5f, 1);
                var catalog = keqing ? CompanionDialogue.Keqing : CompanionDialogue.Mint;
                string legacyRound = string.Join(",", Array.ConvertAll(Array.FindAll(catalog, item => item.AlternateTurns == null), item => item.Id));
                var upgraded = new Settings { MintTalkHistory = legacyRound, KeqingTalkHistory = legacyRound };
                var newTopics = new HashSet<string>();
                var random = new System.Random(24);
                for (int i = 0; i < 8; i++)
                {
                    var next = CompanionDialogue.Draw(keqing, upgraded, random);
                    check(next.AlternateTurns != null && newTopics.Add(next.Id), "Upgrade adds an unseen branching topic to the existing round");
                }
                string last = null;
                foreach (string language in new[] { "zh", "ja", "en" })
                foreach (bool alternateRound in new[] { false, true })
                {
                    pet.SetLanguage(language);
                    var seen = new HashSet<string>();
                    for (int i = 0; i < catalog.Length; i++)
                    {
                        double at = pet.Now + 100;
                        bool arrival = i % 2 == 0;
                        pet.menu.Arrived(at - (arrival ? 2 : 20));
                        var closedWindow = desktop.WindowBounds;
                        pet.Motion2.SampleForTest("B1",1,1);
                        pet.menu.CheckChat(at);
                        check(closedWindow.Equals(desktop.WindowBounds), "Opening conversation preserves native window size and origin");
                        check(pet.menu.Invitation, "A seated character opens a conversation");
                        var history = (keqing ? pet.settings.KeqingTalkHistory : pet.settings.MintTalkHistory).Split(',');
                        string id = history[history.Length - 1];
                        var topic = Array.Find(catalog, item => item.Id == id);
                        string label = id + "/" + language;
                        check(topic != null && seen.Add(id) && id != last, "No repeat within or across rounds: " + label);
                        last = id;
                        bool alternate = alternateRound && topic.AlternateTurns != null;
                        var turns = alternate ? topic.AlternateTurns : topic.Turns;
                        check(turns.Length >= 3, "At least three replies on the selected path: " + label);
                        for (int step = 0; step <= turns.Length; step++)
                        {
                            var expected = step == 0 ? (arrival ? topic.Arrival : topic.Opening) : turns[step - 1].Response;
                            var reply = step == 0 ? topic.Turns[0].Reply.In(language) : step < turns.Length ? turns[step].Reply.In(language) : null;
                            var other = step == 0 && topic.AlternateTurns != null ? topic.AlternateTurns[0].Reply.In(language) : null;
                            check(pet.menu.ConversationLine == expected.In(language) && pet.menu.ConversationReply == reply &&
                                  pet.menu.AlternateReply == other && (other == null || other != reply),
                                  "Localized line and matching reply: " + label + "/" + step);
                            // A repaint measures wrapped text. The next placement applies the new native bounds.
                            yield return new WaitForEndOfFrame();
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            check(pet.menu.PaintedDialogueFits, "Full text and reply fit the bubble: " + label + "/" + step);
                            if (step == 0 && !alternateRound && (id == "field-exam" || id == "festival-letter"))
                                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "choices-" + id + "-" + language + ".png"));
                            pet.menu.ContinueTalk(step == 0 && alternate);
                        }
                        check(pet.menu.ConversationReply == null && pet.menu.ConversationLine == turns[turns.Length - 1].Response.In(language),
                              "The final line stays visible: " + label);
                        desktop.CloseMenu();
                        if (i == catalog.Length / 2)
                        {
                            pet.settings.Save(path);
                            var restored = Settings.Load(path);
                            check(restored.MintTalkHistory == pet.settings.MintTalkHistory && restored.KeqingTalkHistory == pet.settings.KeqingTalkHistory,
                                  "Both topic histories survive a settings reload: " + label);
                            pet.settings = restored;
                        }
                    }
                    check(seen.Count == catalog.Length && seen.Count >= 20, "A complete round covers the expanded catalog: " + language);
                }
            }
        }
    }
}
