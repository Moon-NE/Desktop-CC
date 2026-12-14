namespace MintUnityFull {
    internal static class DafeiyuDialogue {
        internal static readonly DialogueTopic[] Topics = {
            new DialogueTopic("rice",
                new DialogueText("我捏了两只饭团。一只像鲸鱼，一只……像被门夹过的鲸鱼。", "おにぎりを二つ作ったよ。一つはくじら。もう一つは……ドアに挟まったくじら。", "I made two rice balls. One looks like a whale. The other looks like a whale that got caught in a door."), null,
                new DialogueTurn(
                    new DialogueText("我选扁的。", "平たいほう！", "The flat one, please."),
                    new DialogueText("那只馅比较多。嘘，别让另一只听见。", "そっち、具が多いの。しーっ、もう一匹に聞こえちゃう。", "That one has more filling. Shh. Don't let the other whale hear.")),
                new DialogueTurn(
                    new DialogueText("一起吃？", "一緒に食べる？", "Share them?"),
                    new DialogueText("好！我数三下。三！……咦，前面还有两个数来着。", "うん！ 三つ数えるね。さんっ！ ……あれ、先に二つあった。", "Yes! On three. Three! Oh. I skipped a couple, didn't I?"))),
            new DialogueTopic("token",
                new DialogueText("你的 token 罐怎么沙沙响？我就贴近听了一下。", "トークンの瓶、しゃらしゃら鳴るよ。耳を当てただけだよ。", "Your token jar rattles. I only pressed my ear to it."), null,
                new DialogueTurn(
                    new DialogueText("嘴角那粒是什么？", "ほっぺの粒は？", "What's that on your cheek?"),
                    new DialogueText("证据……啊不，午饭的米粒！你帮我擦一下嘛。", "しょうこ……じゃなくて、お昼のごはん粒！ 取ってくれる？", "Eviden— a grain of rice! From lunch. Could you get it for me?")),
                new DialogueTurn(
                    new DialogueText("留一颗给你。", "一粒どうぞ。", "You can have one."),
                    new DialogueText("那我挑这颗小的。剩下的够你把故事讲完。", "じゃあ小さいのにする。残りで、お話の続きを聞かせて。", "I'll take the tiny one. Save the rest so you can finish your story."))),
            new DialogueTopic("tail",
                new DialogueText("谁在我背后拍桌子？……哦，是我自己的尾巴。", "うしろで机をたたいたの、だれ？ ……あ、わたしのしっぽ。", "Who's tapping on the desk behind me? Oh. It's my own tail."), null,
                new DialogueTurn(
                    new DialogueText("它在打拍子。", "リズム取ってるね。", "It's keeping time."),
                    new DialogueText("嗒，嗒，嗒。你哼一句？我会伴奏，真的！", "とん、とん、とん。何か歌って？ 伴奏なら任せて。", "Tap, tap, tap. Hum something? I can play along. Honest!")),
                new DialogueTurn(
                    new DialogueText("刚才慢了一拍。", "一拍遅れたよ。", "You missed a beat."),
                    new DialogueText("哼，那一拍留给你。下回记得接住。", "ふん、そこは君の番だったの。次は入ってね。", "Hmph. That beat was yours. Catch it next time."))),
            new DialogueTopic("watch",
                new DialogueText("你去倒水吧，我盯着光标。它眨一下，我就眨一下。", "お水くんでおいで。カーソルは見てるよ。一回光ったら、わたしもぱちっ。", "Go get some water. I'll watch the cursor. Every time it blinks, I'll blink back."), null,
                new DialogueTurn(
                    new DialogueText("谁先眨累了？", "先に疲れたのは？", "Who got tired first?"),
                    new DialogueText("它太厉害了……我闭一会儿眼睛，耳朵还陪着你。", "あの子、強い……ちょっと目を閉じるね。耳はちゃんと起きてるよ。", "It's really good at this. I'll rest my eyes a second. My ears are still on duty.")),
                new DialogueTurn(
                    new DialogueText("我回来啦。", "ただいま。", "I'm back."),
                    new DialogueText("欢迎回来！你刚离开时，它还在这儿。你看，我守住了。", "おかえり！ さっきと同じ場所だよ。ちゃんと守ったでしょ。", "Welcome back! It's right where you left it. See? I kept it safe.")))
        };
    }
}