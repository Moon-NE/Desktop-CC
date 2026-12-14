namespace MintUnityFull
{
    internal static class ColumbinaDialogue
    {
        static DialogueText Line(string zh, string ja, string en) => new DialogueText(zh, ja, en);
        static DialogueTurn Turn(DialogueText choice, DialogueText answer) => new DialogueTurn(choice, answer);

        // Each opening uses its matching profile recording. The following turns are original desktop conversations.
        internal static readonly DialogueTopic[] Topics = {
            new DialogueTopic("moonlight", Line("要我借你一束月光吗？","月の光が必要？","Allow me to lend you some moonlight."), null,
                Turn(Line("借到什么时候？","いつ返せばいい？","When should I give it back?"),
                     Line("等你读完这一页吧。别折书角，我记得你停在哪个字。","そのページが終わるまで。角は折らなくていいよ。どの字で止まったか、覚えてる。","Until you finish this page. You can leave the corner flat. I remember the word you stopped at.")),
                Turn(Line("那明天接着读。","じゃあ、続きは明日。","Let’s read the rest tomorrow."),
                     Line("好。明天读到这里的时候，换你念给我听。","うん。明日ここまで来たら、今度はあなたが読んで。","All right. When we get to this part tomorrow, will you read it to me?"))),
            new DialogueTopic("rest", Line("你不休息吗？","ちょっと休む？","How about some rest?"), null,
                Turn(Line("陪我坐一小会儿？","少し隣にいてくれる？","Will you sit with me a moment?"),
                     Line("嗯。你刚才一直在敲键盘。停下来以后，雨声忽然好清楚。","うん。さっきまで、ずっとキーを打ってたね。手が止まったら、雨の音がよく聞こえる。","Mm. Your keys have been tapping away. Now that they’re quiet, I can hear the rain.")),
                Turn(Line("好像轻了一点。","少し小降りになったね。","It sounds lighter now."),
                     Line("也许是风转了方向。我们再听一会儿，看哪扇窗先响。","風向きが変わったのかも。もう少し聞こう。次はどの窓かな。","Perhaps the wind turned. Let’s listen a little longer. Which window will it find next?"))),
            new DialogueTopic("surprise", Line("是「惊喜」…对吧？","これって「サプライズ」…？","They call this a \"pleasant surprise\"... right?"), null,
                Turn(Line("给你留了一块饼干。","ビスケット、一枚取っておいたよ。","I saved you a biscuit."),
                     Line("那我掰一半给你。这样你也能有一次惊喜……咦，我是不是说早了？","じゃあ半分あげる。これであなたにもサプライズが……あれ、先に言っちゃった？","Then you can have half. That way you get a surprise too… Oh. Was I supposed to keep that part quiet?")),
                Turn(Line("我可以闭上眼睛。","目を閉じようか。","I could close my eyes."),
                     Line("好。手心朝上。现在猜猜，哪一半有巧克力？","うん。手のひらを上にして。チョコがついてるのはどっちだと思う？","Yes. Hold out your hand. Now, which half do you think has the chocolate?"))),
            new DialogueTopic("travel", Line("会出去很久吗？","長旅になるの？","Will we be gone long?"), null,
                Turn(Line("只走到窗边。","窓辺までだよ。","Only as far as the window."),
                     Line("这样也算散步呢。那从这边走吧，我听见一只鸟。","それも散歩だね。じゃあ、こっちから。鳥の声がしたの。","That still counts as a walk. Let’s go this way. I heard a bird.")),
                Turn(Line("它飞走了。","飛んでいっちゃった。","It flew away."),
                     Line("可我记住它唱的头两个音了。下次它来，我想问问后面怎么唱。","でも、最初の二音は覚えたよ。また来たら、その続きを教えてほしいな。","But I remember its first two notes. Next time it visits, I’d like to learn the rest.")))
        };
    }
}
