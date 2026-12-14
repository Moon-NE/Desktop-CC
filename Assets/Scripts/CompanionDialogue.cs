using System;
using System.Collections.Generic;

namespace MintUnityFull
{
    internal sealed class DialogueText
    {
        readonly string zh, ja, en;

        internal DialogueText(string zh, string ja, string en)
        {
            this.zh = zh;
            this.ja = ja;
            this.en = en;
        }

        internal string In(string language) => language == "zh" ? zh : language == "ja" ? ja : en;
    }

    internal sealed class DialogueTurn
    {
        internal readonly DialogueText Reply, Response;

        internal DialogueTurn(DialogueText reply, DialogueText response)
        {
            Reply = reply;
            Response = response;
        }
    }

    internal sealed class DialogueTopic
    {
        internal readonly string Id;
        internal readonly DialogueText Opening, Arrival;
        internal readonly DialogueTurn[] Turns;
        internal readonly DialogueTurn[] AlternateTurns;

        internal DialogueTopic(string id, DialogueText opening, DialogueText arrival, params DialogueTurn[] turns)
        {
            Id = id;
            Opening = opening;
            Arrival = arrival ?? opening;
            Turns = turns;
        }

        internal DialogueTopic(string id, DialogueText opening, DialogueTurn[] turns, DialogueTurn[] alternateTurns)
            : this(id, opening, (DialogueText)null, turns)
        {
            AlternateTurns = alternateTurns;
        }
    }

    internal static class CompanionDialogue
    {
        internal static DialogueTopic Draw(bool keqing, Settings settings, Random random)
        {
            return Draw(keqing ? "keqing" : "mint",settings,random);
        }

        internal static DialogueTopic Draw(string actor, Settings settings, Random random)
        {
            bool keqing = actor == "keqing";
            var catalog = actor == "columbina" ? ColumbinaDialogue.Topics : actor == "dafeiyu" ? DafeiyuDialogue.Topics : actor == "lacrimosa" ? LacrimosaDialogue.Topics : keqing ? Keqing : Mint;
            var history = actor == "columbina" ? settings.MoonTalkHistory : actor == "dafeiyu" ? settings.FishTalkHistory : actor == "lacrimosa" ? settings.LacrimosaTalkHistory : keqing ? settings.KeqingTalkHistory : settings.MintTalkHistory;
            var seen = new List<string>(history.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            var remaining = Array.FindAll(catalog, item => !seen.Contains(item.Id));
            if (remaining.Length == 0)
            {
                string last = seen[seen.Count - 1];
                remaining = catalog.Length == 1 ? catalog : Array.FindAll(catalog, item => item.Id != last);
                seen.Clear();
            }
            var topic = remaining[random.Next(remaining.Length)];
            seen.Add(topic.Id);
            string updated = string.Join(",", seen);
            if (actor == "columbina") settings.MoonTalkHistory = updated;
            else if (actor == "dafeiyu") settings.FishTalkHistory = updated;
            else if (actor == "lacrimosa") settings.LacrimosaTalkHistory = updated;
            else if (keqing) settings.KeqingTalkHistory = updated;
            else settings.MintTalkHistory = updated;
            return topic;
        }

        internal static readonly DialogueTopic[] Mint =
        {
            new DialogueTopic("scent-alias",
                new DialogueText("给你留一张空白名牌。今天想当什么味道的人？先说好，普通姓名我可不收！", "名札を一枚あげる。今日はどんな匂いの人になりたい？ 普通の名前は受け付けませーん！", "Here's a blank name tag. What would you like to smell like today? No ordinary names allowed!"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("剥开的橘子。", "むきたてのみかん。", "Fresh orange."),
                        new DialogueText("得叫「第一瓣」。剥开橘子总想先递别人一瓣，你刚好坐在我旁边嘛。", "じゃあ「ひと房目」だね。みかんをむいたら最初のひと房は誰かにあげたくなるし、隣には君がいるし。", "First Slice, then. Peel an orange and you want to share the first piece. Look who's sitting beside me.")),
                    new DialogueTurn(
                        new DialogueText("最后一瓣呢？", "最後のひと房は？", "And the last slice?"),
                        new DialogueText("那是我的出题费！哎，怎么这瓣还有一小瓣连着？", "それは出題料！ あれ、このひと房、ちっちゃいのがもう一個くっついてる。", "That's my fee for inventing the name! Hang on. There's a tiny extra slice stuck to this one.")),
                    new DialogueTurn(
                        new DialogueText("一人一半。", "半分こしよう。", "Split it."),
                        new DialogueText("嘿，那我也有名牌啦。你是第一瓣，我是「刚好还有一瓣」。", "えへへ、私にも名札ができた。君が「ひと房目」で、私は「もうひと房あった」！", "Now I get a name tag too. You're First Slice. I'm Hey, There's One More!"))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("新书的纸味。", "新しい本の匂い。", "Fresh paper."),
                        new DialogueText("闭眼一闻，像书刚翻开、还没人写过的那一页。我能抢第一行吗？", "目を閉じると、まだ誰も書いてない最初のページみたい。最初の一行、私がもらっていい？", "Smells like opening a book nobody's written in yet. Can I have the very first line?")),
                    new DialogueTurn(
                        new DialogueText("你打算写什么？", "何を書くの？", "What goes there?"),
                        new DialogueText("「本页发现一位愿意听薄荷说话的人。」嗯，听起来像正经的调查记录。", "「このページで、ミントの話を聞いてくれる人を発見」。うん、立派な調査記録っぽい。", "“Found someone on this page who'll listen to Mint.” Sounds like a respectable field note to me.")),
                    new DialogueTurn(
                        new DialogueText("签在哪儿？", "サインはどこ？", "Where do I sign?"),
                        new DialogueText("这儿！咱俩各签一边，中间留白。下次见面还有地方写。", "ここ！ 左右に一人ずつ。真ん中は次に会ったときのために空けとこ。", "Right here! One name on each side. Leave the middle blank for the next time we meet."))
                }),

            new DialogueTopic("field-exam",
                new DialogueText("我拿到复习卡啦。可可，你当一回考官？一看见满页小字，我的耳朵就先投降了。", "復習カード持ってきたよ。ね、試験官やって！ 細かい字が並ぶと耳のほうが先に降参しちゃう。", "I've got my flash cards. Be my examiner? One page of tiny print and even my ears give up."),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("演一遍。", "実演しよう。", "Act it out."),
                        new DialogueText("好！这个橡皮是练习用的异象。我看见什么，就跟搭档说什么。你听懂就点点头。", "よし！ この消しゴムが練習用の異象ね。見えたことを相棒に伝えるから、わかったらうなずいて。", "Okay! This eraser is our pretend anomaly. I'll tell my partner what I see. Nod when you've got it.")),
                    new DialogueTurn(
                        new DialogueText("它滚下桌了。", "机から転がった。", "It rolled off."),
                        new DialogueText("目击者薄荷报告：它是被我的袖口带下去的。橡皮清白，我补写！", "目撃者ミントより報告。落としたのは私の袖でした。消しゴムは無実！ 書き足すね！", "Eyewitness report from Mint. My sleeve knocked it down. The eraser is innocent. Adding that bit!")),
                    new DialogueTurn(
                        new DialogueText("这题我给满分。", "これは満点。", "Full marks."),
                        new DialogueText("快把分数写在卡背面！考前要是慌，我就翻过来，想想那块无辜的橡皮。", "カードの裏に点数書いて！ 本番で焦ったら、あの無実の消しゴムを思い出すよ。", "Put the mark on the back! If I freeze on exam day, I'll remember our innocent little eraser."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("你来出题。", "出題してみて。", "Quiz me instead."),
                        new DialogueText("第一题：搭档在报告上写了「好大」。你读完知道有多大吗？", "第一問。相棒の報告には「でっかい」って書いてある。これで大きさ、伝わる？", "Question one. Your partner wrote “huge” in a report. How huge is that, exactly?")),
                    new DialogueTurn(
                        new DialogueText("得有东西比。", "何かと比べたい。", "Compared to what?"),
                        new DialogueText("对！「跟食堂的汤勺一样大」就清楚多了。糟糕，你把我自己的错题答出来了。", "正解！ 「食堂のおたまくらい」ならわかるよね。あっ、それ私が間違えた問題だった。", "Exactly! “The size of a canteen ladle” tells us something. Hey, you just solved the one I got wrong.")),
                    new DialogueTurn(
                        new DialogueText("换你再答一次。", "今度は答える番。", "Your turn now."),
                        new DialogueText("汤勺那么大！这回脑子里有个圆圆的勺子，字没跑掉。再来一题！", "おたまくらい！ 今度は頭に丸いおたまが浮かんで、言葉が逃げなかった。もう一問！", "Ladle-sized! This time I saw the round scoop in my head and the words stayed put. Another card!"))
                }),

            new DialogueTopic("two-scoops",
                new DialogueText("碎雪的试吃勺只剩两把，莓果那盒和薄荷那盒，你先挑。别看我的尾巴，它已经替我选了。", "アイスの試食スプーンが二本。ベリーとミント、先に選んで。私のしっぽは見ちゃだめ。もう決めてるから。", "Two tasting spoons left. Berry or mint? You pick first. Don't look at my tail. It's cast its vote."),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("莓果给我。", "ベリーがいい。", "Berry for me."),
                        new DialogueText("咦，你把脸皱起来了。是酸得厉害，还是偷偷吃到了最大那颗？", "あれ、そんな顔して。すっぱかった？ それともいちばん大きい実が当たった？", "Oh, that face! Terribly tart, or did you find the biggest berry?")),
                    new DialogueTurn(
                        new DialogueText("酸得精神了。", "目が覚めた。", "Woke me right up."),
                        new DialogueText("那我给它起名叫「早班第一口」！分我一点，我周一特别需要这个表情。", "じゃあ名前は「早番のひと口目」！ 少しちょうだい。月曜の朝にその顔、欲しい。", "Early Shift, First Bite! Give me a taste. I could use that expression on a Monday morning.")),
                    new DialogueTurn(
                        new DialogueText("这颗分你。", "この実をどうぞ。", "Have this berry."),
                        new DialogueText("嘶！耳朵是不是竖得笔直？下次拍证件照之前，我知道吃什么了。", "すっぱ！ 耳、ぴんって立ってる？ 次に証明写真を撮る前は、これで決まりだね。", "Ooh! Are my ears standing straight up? I know what to eat before my next ID photo."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("我要薄荷味。", "ミント味で。", "Mint for me."),
                        new DialogueText("那我吃莓果。你现在可是全桌唯一有资格回答「薄荷尝起来像不像薄荷」的人。", "私はベリーね。これで「ミントはミントらしい味か」に答えられるのは、ここでは君だけ！", "Berry for me. That makes you the only person at this table qualified to say if mint tastes like Mint.")),
                    new DialogueTurn(
                        new DialogueText("比你安静些。", "君より静かかな。", "It's quieter."),
                        new DialogueText("冰柜里的我当然安静啦。要是冰淇淋也会说话，你觉得它第一句会喊什么？", "冷凍庫の私は静かだよ！ アイスがしゃべれたら、最初に何て言うと思う？", "Freezer me would be quiet! If that ice cream could talk, what would it say first?")),
                    new DialogueTurn(
                        new DialogueText("快点，我要化了！", "早く、溶けちゃう！", "Hurry, I'm melting!"),
                        new DialogueText("很像我！尤其是夏天出外勤的我。好好好，两位薄荷都同意你赶紧吃。", "私っぽい！ 特に真夏の外勤中の私。二人のミントからお願い、早く食べてあげて。", "That's me on summer patrol! Both Mints officially request that you eat up."))
                }),

            new DialogueTopic("bonito",
                new DialogueText("卜多力的章鱼烧到手！我这次有计划：在它凉一点之前，你负责分散我的注意力。", "たこ焼き買えた！ 今度こそ作戦があるよ。ちょっと冷めるまで、私の気をそらして。", "Takoyaki acquired! This time I have a plan. Distract me until it's cool enough."),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("看，木鱼花在跳。", "かつお節が踊ってる。", "The flakes dance!"),
                        new DialogueText("左边那片的舞步最厉害。你猜它会先谢幕，还是我会先忍不住？", "左の一枚、踊りがうまいね。あれが先にお辞儀するか、私が先に手を出すか。", "The one on the left has the best moves. Think it'll take a bow before I give in?")),
                    new DialogueTurn(
                        new DialogueText("它先鞠躬了。", "今、お辞儀した。", "It bowed first."),
                        new DialogueText("有请评委薄荷……等一下，你帮我把这一颗拨开，看看里面还冒不冒热气？", "審査員ミントの出番……の前に、一個割ってみて。中はまだ湯気が出てる？", "Judge Mint takes the stage… actually, split one open for me. Is it still steaming inside?")),
                    new DialogueTurn(
                        new DialogueText("再看一支舞。", "もう一曲待とう。", "One more dance."),
                        new DialogueText("听评委搭档的！我把酱汁点个小圆圈，给最后那片木鱼花画个舞台。", "相棒審査員に賛成！ ソースを丸くたらして、最後の一枚に舞台を作ろっと。", "My fellow judge has spoken! A little ring of sauce for our last dancer's stage."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("数一数有几颗。", "何個あるか数えよう。", "Count them first."),
                        new DialogueText("一、二……六颗。你三我三。哎，刚才我为什么把最大那颗往你这边拨了？", "一、二……六個。三つずつね。あれ、いちばん大きいの、私いつの間にそっちに寄せた？", "One, two… six. Three apiece. When did I nudge the biggest one over to your side?")),
                    new DialogueTurn(
                        new DialogueText("你想换回来？", "交換する？", "Trade it back?"),
                        new DialogueText("不换。我刚进组那会儿，聚餐总有人把大颗的偷偷推给我。原来手真的会自己动！", "いいよ。入ったばかりの頃、先輩たちが大きいのをこっそりくれたの。手って勝手に動くんだね！", "Nah. When I was new, someone always nudged the big one my way. Turns out your hand just does that!")),
                    new DialogueTurn(
                        new DialogueText("谢谢薄荷前辈。", "ミント先輩、どうも。", "Thanks, Senior Mint."),
                        new DialogueText("嘿，再喊一遍？让我听仔细点。嗯，这颗也凉好了，开动！", "えへへ、もう一回呼んで？ ちゃんと聞きたい。よし、こっちも冷めた。いただきます！", "Heh. Say that again? I want to hear it properly. Mine's cooled down, too. Dig in!"))
                }),

            new DialogueTopic("empty-frame",
                new DialogueText("想到上回那只爱听夸奖的画框，我就好奇：要是给你一个空框，你会往里放什么？", "褒め言葉が好きだったあの額縁、思い出すなあ。空っぽの額があったら、君は何を入れる？", "Remember that frame that loved a compliment? If I handed you an empty frame, what would you put in it?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("一张收据。", "レシートを一枚。", "A receipt."),
                        new DialogueText("我猜背后有故事！先别念价钱，给我一个线索：那天是一个人去的吗？", "さては思い出の品だね！ 値段はいいからヒントちょうだい。その日、一人で行ったの？", "There's a story there! Skip the price. One clue first. Were you on your own?")),
                    new DialogueTurn(
                        new DialogueText("两个人平分的。", "二人で半分こ。", "We split the bill."),
                        new DialogueText("那我想把框摆斜一点，让你俩写在背面的算式也露出来。肯定算得特别认真。", "じゃ、額を少し傾けたいな。裏に二人で書いた計算も見えるように。きっと真剣に割ったんだ。", "I'd tilt the frame so we could see the sums you two scribbled on the back. Bet you took that division seriously.")),
                    new DialogueTurn(
                        new DialogueText("只写了「我请」。", "「おごり」って一言。", "It says “my treat.”"),
                        new DialogueText("哎呀，收据上是两份，背面是一个人抢着请。标题有了：《下回轮到我》。", "あ、表は二人分で、裏は片方のおごり！ 題が決まったよ。『次は私の番』。", "Two orders on the front, one volunteer on the back! Title found. My Turn Next Time."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("留空，给风。", "風を飾りたい。", "Frame the breeze."),
                        new DialogueText("好大的口气，我喜欢。那风经过的时候，怎么让人知道它来参展了？", "大きく出たね、好きだなあ。じゃ、風が展覧会に来たって、どうしたらわかる？", "Ambitious. I like it. How will visitors know when the breeze turns up for its exhibition?")),
                    new DialogueTurn(
                        new DialogueText("挂一小段线。", "糸を一本垂らす。", "Hang a thread."),
                        new DialogueText("线动啦！这次真的不是我吹的，你看，我两边脸颊都鼓着呢。", "糸が揺れた！ 今のは私じゃないよ。ほら、ほっぺ両方ふくらませてるもん。", "It moved! That wasn't me blowing, honest. Look, both cheeks are puffed out.")),
                    new DialogueTurn(
                        new DialogueText("可以呼吸啦。", "息していいよ。", "You can breathe."),
                        new DialogueText("呼！那这一阵算我俩合作的。作品名就叫《薄荷憋不住的第三秒》。", "ぷはっ！ 今の風は合作ね。題は『ミントが息を止められた三秒間』！", "Phew! That gust was a joint effort. Three Whole Seconds of Mint Holding Her Breath."))
                }),

            new DialogueTopic("spare-pencil",
                new DialogueText("明天有个新人头一次跟二组出勤。我想偷偷塞样东西给她。铅笔和小纸条，你选哪个？", "明日、二課の外勤に初めて出る子がいるの。そっと何か渡したいんだ。鉛筆とメモ、どっちにする？", "Someone new is coming on our patrol tomorrow. I want to slip her something. A pencil or a little note?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("削好的铅笔。", "削った鉛筆。", "A sharp pencil."),
                        new DialogueText("对哦，要那种一拿到就能用的。刚入组的时候，最怕大家都等我翻口袋。", "手に取ったらすぐ書けるやつね。入りたての頃、ポケットを探る間みんなに待たれるのが苦手だったな。", "Ready to write. Good call. When I was new, I hated everyone waiting while I searched my pockets.")),
                    new DialogueTurn(
                        new DialogueText("系个小标记。", "目印をつけよう。", "Give it a marker."),
                        new DialogueText("黄线怎么样？借出去再还回来，远远一看就认得。等等，咱们为什么只准备一支？", "黄色い糸はどう？ 貸しても返ってきたらすぐわかる。待って、なんで一本だけなんだろ。", "Yellow thread? Easy to spot when it comes back. Hang on. Why are we only packing one?")),
                    new DialogueTurn(
                        new DialogueText("另一支给你。", "もう一本は君に。", "One for you, too."),
                        new DialogueText("被你看穿啦。有备份的薄荷前辈和有铅笔的新人，明天谁也不用翻口袋。", "ばれたか。予備を持ったミント先輩と、鉛筆を持った新人。明日は二人とも探し物なし！", "You know me. Senior Mint with a spare, rookie with a pencil. No pockets to turn out tomorrow."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("写张小纸条。", "メモを書こう。", "A little note."),
                        new DialogueText("我开头写了三遍「别紧张」，越看越紧张。你第一次见我时，想听什么？", "「緊張しないで」を三回書き直して、私まで緊張してきた。初めて私に会うなら、何て言われたい？", "I've rewritten “don't be nervous” three times. Now I'm nervous. What would you want to hear on meeting me?")),
                    new DialogueTurn(
                        new DialogueText("午饭坐我旁边。", "お昼、隣においで。", "Sit with me at lunch."),
                        new DialogueText("哇，这句我看到就会笑。再画个食堂的简图，她不用开口问路就找得到。", "わ、それなら私もにやけちゃう。食堂までの地図も描こう。聞かなくても来られるように。", "Oh, I'd smile at that. I'll draw the way to the canteen too. No need to ask anyone for directions.")),
                    new DialogueTurn(
                        new DialogueText("桌上画什么？", "机の上は何描く？", "What's on the table?"),
                        new DialogueText("两份午餐，还有一条画出了纸条的尾巴。她找到我，就知道是谁写的了。", "お昼を二人分と、紙からはみ出すしっぽ。私を見つけたら、差出人もわかるよ。", "Two lunches and a tail curling off the edge of the note. When she spots me, she'll know who wrote it."))
                }),

            new DialogueTopic("lucky-cap",
                new DialogueText("瓶盖上又中了奖！如果好运也有排班表，它一定只肯在我买汽水的时候上班。", "また当たりのふた！ 運にも勤務表があるなら、私がソーダを買うときしか出勤してないよ。", "Another winning cap! If luck has a shift schedule, mine only clocks in when I buy soda."),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("把瓶盖带去考试。", "試験に持っていく？", "Exam lucky charm?"),
                        new DialogueText("上次带了护身符，题目还是不认识我。这回让瓶盖当书签，至少能找到错题。", "前のお守りじゃ問題のほうが私を知らんぷりしたよ。今度はしおりにすれば、間違えたページには戻れる。", "Last time I brought a charm, the questions still acted like strangers. As a bookmark this cap could at least find my mistakes.")),
                    new DialogueTurn(
                        new DialogueText("夹在哪一页？", "どこにはさむ？", "Which page?"),
                        new DialogueText("夹我最不想翻的那一页。你把书合上，我来试试……啪，真一翻就到了！", "いちばん開きたくないページ。閉じてみて。えいっ……ほんとに一発で開いた！", "The page I least want to see. Close the book. Now… pop! Straight to it!")),
                    new DialogueTurn(
                        new DialogueText("好运上班了。", "運も出勤したね。", "Luck clocked in."),
                        new DialogueText("还加班了！我把这题念完再去兑奖，给它挣一瓶下班汽水。", "残業までしてる！ この問題を読んでから交換に行こう。お疲れさまの一本だ。", "Overtime, even! I'll finish this question before we trade it in. Luck's earned an after-work drink."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("另一瓶给谁？", "もう一本は誰に？", "Who gets the extra?"),
                        new DialogueText("给今天没抽中的人。比方说……旁边这位两手空空的搭档？", "今日は当たりを引いてない人。たとえば……両手が空いてる、そこの相棒とか？", "Someone who hasn't won today. My empty-handed partner sitting right here, perhaps?")),
                    new DialogueTurn(
                        new DialogueText("我来拧瓶盖。", "私が開けるね。", "I'll open it."),
                        new DialogueText("慢着，我猜这回写的是「谢谢惠顾」。再中一瓶的话，我们得给冰箱排班了。", "待って、今度は「またどうぞ」だと予想！ もう一本当たったら、冷蔵庫にも勤務表が要るよ。", "Wait, I predict “thanks for trying.” One more winner and we'll need shifts for the fridge too.")),
                    new DialogueTurn(
                        new DialogueText("真的谢谢惠顾。", "ほんとに外れだ。", "It says thanks."),
                        new DialogueText("那正好。一个赢来两瓶，一个让游戏收场。碰个杯，分工完美！", "ちょうどいいね。私は二本に増やして、君はゲームを締めた。乾杯、いいコンビ！", "Perfect. I got us two drinks, you brought the game to a close. Nice teamwork. Cheers!"))
                }),

            new DialogueTopic("after-hours",
                new DialogueText("交班啦！我把工作牌翻过去了。现在你想找一个人聊聊天，我来替你想第一句话。", "引き継ぎ完了！ 名札も裏返したよ。誰かとおしゃべりしたいなら、最初のひと言を一緒に考えよ。", "Shift handed over, badge turned round! Pick someone you'd like to chat with. Let's find an opening line."),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("食堂的大叔。", "食堂のおじさん。", "The canteen cook."),
                        new DialogueText("问他今天的汤要搅几圈。他一说起汤勺，连眉毛都会跟着转。", "今日のスープは何回混ぜるの、って聞いてみて。おたまの話になると、眉毛まで一緒に動くよ。", "Ask how many stirs today's soup needs. When he talks about his ladle, even his eyebrows get involved.")),
                    new DialogueTurn(
                        new DialogueText("那你猜几圈？", "何回だと思う？", "What's your guess?"),
                        new DialogueText("我猜到他觉得香菜分匀为止。要是他把勺递过来，你敢不敢接？", "香草がまんべんなく散るまでかな。おたまを渡されたら、やってみる？", "Till the herbs are spread around, I bet. If he offers you the ladle, will you take it?")),
                    new DialogueTurn(
                        new DialogueText("你扶着碗。", "器を持ってて。", "Hold my bowl."),
                        new DialogueText("遵命。咱俩这顿饭还没吃上，倒先从客人混成帮厨了！", "了解。まだひと口も食べてないのに、お客からお手伝いに出世しちゃったね！", "Bowl secured. Haven't had a bite and we've already been promoted from customers to kitchen crew!"))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("没见过的店主。", "初対面の店主さん。", "A new shopkeeper."),
                        new DialogueText("先看柜台上哪件东西修过。店主舍不得换掉的，往往最有话说。", "まず、カウンターで修理してあるものを探そ。買い替えずに使ってる物って、話が詰まってるんだよ。", "Look for something repaired on the counter. If they chose to mend it, there's usually a story.")),
                    new DialogueTurn(
                        new DialogueText("那只缺口杯？", "あの欠けたカップ？", "That chipped cup?"),
                        new DialogueText("好眼力！可别第一句就问怎么摔的。要是我，我会问它以前装过最好喝的是什么。", "目のつけどころ、いいね！ いきなり落とした理由は聞かないよ。私なら、今まで何を入れたらいちばんおいしかったか聞く。", "Good eye! Don't lead with how it broke. I'd ask what the best thing they ever drank from it was.")),
                    new DialogueTurn(
                        new DialogueText("那你呢？", "君だったら？", "What about you?"),
                        new DialogueText("现在这杯白水。嘿，因为轮到别人问我了！你这不是已经会开场了嘛。", "今飲んでるこの水。ふふ、今度は私が聞かれる番だったから！ もう話しかけるの、上手じゃん。", "This plain water right now. Because somebody thought to ask me! See? You already know how to start."))
                }),

            new DialogueTopic("calico",
                new DialogueText("你猜，今天我遇见了几只猫？", "今日、猫に何匹会ったと思う？", "Guess how many cats I saw today."),
                new DialogueText("回来啦！猜猜我一路数了多少只猫？", "ただいま！ 帰り道で猫を何匹見たと思う？", "I'm back! Guess how many cats I spotted."),
                new DialogueTurn(
                    new DialogueText("三只？", "三匹？", "Three?"),
                    new DialogueText("我也以为是三只！直到第三只转过身来……是那只花猫又抄近路啦。", "私も三匹だと思ったの！ でも振り向いたのは、さっきの三毛。近道したなあ。", "So did I! Then the third one turned around. Same calico. She knew a shortcut!")),
                new DialogueTurn(
                    new DialogueText("下回跟着它？", "次はついていく？", "Follow her?"),
                    new DialogueText("成交！它当向导，我给你画地图。", "決まり！ 猫が案内係で、地図は私が描くね。", "Deal! She can lead. I'll draw you a map.")),
                new DialogueTurn(
                    new DialogueText("起点画在哪？", "出発点はどこ？", "Where do we start?"),
                    new DialogueText("鱼摊。终点我先用铅笔写……十有八九还是鱼摊。", "魚屋さん。ゴールは鉛筆で書いとくね。たぶん同じ魚屋さんだから。", "The fish stall. I'll pencil in the finish. Odds are it's the fish stall again."))),

            new DialogueTopic("pastry-train",
                new DialogueText("你看，窗框像不像小火车的轨道？", "ね、窓枠が線路みたい！", "See those window frames? Tiny train tracks!"),
                new DialogueText("给你留了个好位置！从这儿看过去，窗框像不像列车的轨道？", "特等席、とっといたよ！ ここから見ると、窓枠が線路みたい。", "Saved you a seat! From here, the window frames look like train tracks."),
                new DialogueTurn(
                    new DialogueText("下一站去哪儿？", "次の駅はどこ？", "What's the next stop?"),
                    new DialogueText("海特洛的点心铺！本趟列车的车票嘛……讲个笑话就行！", "おやつ屋さん行きでーす！ 切符の代わりに、面白い話をひとつどうぞ！", "Next stop, a pastry shop in Hethereau! Fare's one good joke.")),
                new DialogueTurn(
                    new DialogueText("我可以赊账吗？", "ツケでもいい？", "Can I owe you one?"),
                    new DialogueText("当然！熟客待遇，先上车！", "もちろん！ 常連さんは先に乗って！", "Of course! Regulars ride first. Hop aboard!")),
                new DialogueTurn(
                    new DialogueText("几时发车？", "発車はいつ？", "When do we go?"),
                    new DialogueText("等我把车铃学像点。叮咚……糟糕，这听起来像点心烤好了！", "発車ベルの練習中。チーン……あれ？ 焼き上がりの音になっちゃった！", "As soon as I get the bell right. Ding! Oops. That sounds like the pastries are done."))),

            new DialogueTopic("missing-crunch",
                new DialogueText("面包店门口挂了张纸：谁偷走了今天第一声咔嚓？", "パン屋さんの貼り紙、見て。「朝いちばんのカリッを盗んだのは誰？」だって。", "The bakery put up a notice. Who stole the first crunch of the morning?"),
                null,
                new DialogueTurn(
                    new DialogueText("有目击证人吗？", "目撃者は？", "Any witnesses?"),
                    new DialogueText("有，我！我刚咬下去，老板就把牌子翻过来了。", "いるよ、私！ ひと口かじった瞬間、店主さんが札を裏返したの。", "Me! The instant I bit into my roll, the baker flipped the sign.")),
                new DialogueTurn(
                    new DialogueText("背面写的什么？", "裏には何て？", "What did it say?"),
                    new DialogueText("「抓到啦，请评价。」我嘴里全是面包，只好竖两个大拇指。", "「つかまえた。お味は？」だって。口いっぱいで、両手の親指を立てたよ。", "“Caught you. How is it?” My mouth was full, so I gave him two thumbs up.")),
                new DialogueTurn(
                    new DialogueText("那我的呢？", "私の分は？", "Any left for me?"),
                    new DialogueText("袋子里这半个！我把最响的尖尖留给你了。", "袋の中に半分あるよ！ いちばんカリッとする端っこ、残しといた。", "Half a roll, right here in the bag. I saved you the crunchy tip."))),

            new DialogueTopic("umbrella",
                new DialogueText("我借出去的黄伞今天回来了，多了一只鸭子。", "貸してた黄色い傘が帰ってきたよ。アヒルが一羽増えてた。", "My yellow umbrella came back today with a duck."),
                null,
                new DialogueTurn(
                    new DialogueText("活的鸭子？", "生きてるの？", "A live duck?"),
                    new DialogueText("要真是活的，我就给它起名叫伞队长！是有人在伞柄上系了只纸鸭子。", "生きてたら傘隊長って呼ぶのに！ 持ち手に紙のアヒルが結んであったの。", "I'd have named it Captain Brolly! Someone tied a paper duck to the handle.")),
                new DialogueTurn(
                    new DialogueText("上面有字吗？", "何か書いてある？", "Any writing?"),
                    new DialogueText("翅膀里面藏着「谢谢」。字都没湿，撑伞的人可小心了。", "羽の内側に「ありがとう」って。字がにじんでないの。大事に持ってくれたんだね。", "There's a thank-you under its wing. The ink didn't run. They must've held it so carefully.")),
                new DialogueTurn(
                    new DialogueText("队长住哪儿？", "隊長のおうちは？", "Where will it live?"),
                    new DialogueText("先住我口袋。下次借伞，我也折一只，让队长带个新队员出门。", "今は私のポケット。次に貸すときはもう一羽折って、隊長に新人を紹介するね。", "My pocket for now. Next time I lend the umbrella, I'll fold the captain a new recruit."))),

            new DialogueTopic("mystery-tune",
                new DialogueText("有首歌我哼了半天，只记得最后是「叮、叮」。", "朝から歌ってるのに、最後の「チン、チン」しか思い出せないの。", "I've been humming a tune all morning. All I remember is ding, ding."),
                null,
                new DialogueTurn(
                    new DialogueText("在哪儿听的？", "どこで聞いたの？", "Where'd you hear it?"),
                    new DialogueText("海特洛那条有洗衣店的小街。我经过时，隔壁的小孩也跟着哼呢。", "コインランドリーのある通りだよ。近所の子も一緒に口ずさんでたの。", "On the street with the laundromat. A kid next door was humming it too.")),
                new DialogueTurn(
                    new DialogueText("洗好了？", "洗い終わりの音？", "Laundry's done?"),
                    new DialogueText("啊！难怪第二段要等四十分钟才响。你破案啦！", "あっ！ だから二番まで四十分もかかったんだ。謎が解けた！", "Oh! That explains the forty-minute wait for verse two. You cracked it!")),
                new DialogueTurn(
                    new DialogueText("要唱副歌吗？", "サビも歌う？", "Got a chorus?"),
                    new DialogueText("有！「袜子两只进，袜子一只出。」唉，这句是亲身经历。", "あるよ。「靴下ふたつ、出たのはひとつ」。これはね、実話なんだ。", "Yep! Two socks go in, one sock comes out. Alas, that bit's autobiographical."))),

            new DialogueTopic("directions",
                new DialogueText("有人问我去花店怎么走，我差点说「在很香的地方左转」。", "花屋への道を聞かれて、「いい匂いのところを左」って言いかけちゃった。", "Someone asked for the florist. I nearly said, “Turn left where it smells nice.”"),
                null,
                new DialogueTurn(
                    new DialogueText("这招不灵吗？", "それじゃ迷う？", "Would that work?"),
                    new DialogueText("平时灵！偏偏今天旁边在烤蒜香面包，比花还香。", "いつもはね！ でも今日は隣でガーリックパンを焼いてて、お花に勝っちゃった。", "Usually! Today the place next door was baking garlic bread. It beat the flowers hands down.")),
                new DialogueTurn(
                    new DialogueText("后来怎么说的？", "何て言い直した？", "What did you say?"),
                    new DialogueText("找门口穿黄雨靴的那盆薄荷。嘿，那可是我帮店主挑的靴子。", "黄色い長靴に植わったミントが目印、って。あの長靴、私が一緒に選んだんだ。", "Look for the mint growing in a yellow rain boot. I helped the florist pick that boot.")),
                new DialogueTurn(
                    new DialogueText("另一只靴子呢？", "もう片方は？", "And the other boot?"),
                    new DialogueText("在面包店种着蒜！这么一说，左右脚倒是都找着工作了。", "パン屋さんでニンニクを育ててるよ！ 左右そろって就職だね。", "Growing garlic at the bakery! Both boots found a job on the same street."))),

            new DialogueTopic("taste-test",
                new DialogueText("闭眼尝汽水，我居然把梨味说成了星期天。", "目を閉じてソーダを飲んだら、梨味なのに「日曜日！」って答えちゃった。", "I tasted a soda blind and guessed Sunday. It was pear."),
                null,
                new DialogueTurn(
                    new DialogueText("星期天什么味？", "日曜ってどんな味？", "Sunday tastes like…?"),
                    new DialogueText("就是睡醒不用赶车，咬一口冰凉的梨，汁顺着手腕往下流那种！", "寝坊しても平気な朝に、冷えた梨をかじって、手首まで果汁がたれる感じ！", "Like waking up with no bus to catch and biting a cold pear so juicy it drips down your wrist.")),
                new DialogueTurn(
                    new DialogueText("那周一呢？", "月曜は？", "And Monday?"),
                    new DialogueText("柠檬！第一口酸得耳朵都竖起来，第二口……咦，还想喝。", "レモン！ ひと口目は耳が立つほど酸っぱくて、ふた口目は……あれ、おいしい。", "Lemon! The first sip makes my ears stand up. The second… hey, that's pretty good.")),
                new DialogueTurn(
                    new DialogueText("给我留哪瓶？", "どれをくれる？", "Which one's mine?"),
                    new DialogueText("星期天呀。没人规定今天不能先过一小口星期天。", "日曜日のほう。今日だって、ひと口ぶん日曜があっていいでしょ？", "Sunday, of course. You can have a little sip of Sunday any day."))),

            new DialogueTopic("lost-glove",
                new DialogueText("值班时捡到一只小手套，五个指尖五种颜色。", "当番中に小さな手袋を拾ったよ。指先が五本とも違う色なの。", "I found a tiny glove on duty. Every fingertip was a different color."),
                null,
                new DialogueTurn(
                    new DialogueText("怎么找主人？", "どうやって探すの？", "How'd you find them?"),
                    new DialogueText("我把手套举起来挥了挥。街对面立刻有一只彩虹小手冲我挥回来！", "高く掲げて振ってみたの。そしたら通りの向こうから、虹色の手が振り返してくれた！", "I held it up and waved. A little rainbow hand waved back from across the street!")),
                new DialogueTurn(
                    new DialogueText("两只凑齐啦？", "これで一組？", "A matching pair?"),
                    new DialogueText("嗯！小朋友还教我，每个指头有名字。绿色的居然叫「不吃青菜」。", "うん！ 指に名前までついてたよ。緑の指はなんと「野菜きらい」。", "Yep! The kid had named every finger. The green one was called Won't Eat Greens.")),
                new DialogueTurn(
                    new DialogueText("红色的呢？", "赤い指は？", "And the red one?"),
                    new DialogueText("「替它吃掉」！哈，这两根手指肯定坐一张饭桌。", "「かわりに食べる」だって！ この二本、食卓では隣同士だね。", "I'll Eat Yours! I bet those two sit together at dinner."))),

            new DialogueTopic("puddle",
                new DialogueText("今天我拍到了一座倒过来的海特洛，连车灯都在天上。", "今日は逆さまの街を撮ったよ。車のライトまで空に浮いてるの。", "I got a photo of Hethereau upside down. Even the headlights are in the sky."),
                null,
                new DialogueTurn(
                    new DialogueText("从哪里拍的？", "どこで撮ったの？", "Where did you stand?"),
                    new DialogueText("蹲在一小摊雨水前面。为了等一盏绿灯，我跟旁边的鸽子蹲了好久。", "小さな水たまりの前。信号が青になるまで、ハトと並んでしゃがんでたよ。", "Beside a little puddle. A pigeon and I squatted there waiting for the light to turn green.")),
                new DialogueTurn(
                    new DialogueText("鸽子也入镜了？", "ハトも写った？", "Is the pigeon in it?"),
                    new DialogueText("只有一只大脚丫！它踩进来，半座城都抖成了波浪。", "大きな足だけ！ 一歩踏み込んだら、街の半分が波になっちゃった。", "Just one enormous foot! It stepped in and half the city rippled away.")),
                new DialogueTurn(
                    new DialogueText("这张要留吗？", "その写真、残す？", "Keeping that shot?"),
                    new DialogueText("当然。绿灯天天有，巨型鸽子巡视海特洛可不天天有。", "もちろん。青信号は毎日見られるけど、巨大バトの街歩きは今日だけだもん。", "Of course. Green lights happen every day. Giant pigeons on patrol don't."))),

            new DialogueTopic("paper-map",
                new DialogueText("我试着靠记忆画街区图，结果先把所有小吃摊画完了。", "記憶だけで街の地図を描いてみたら、真っ先に屋台が全部そろっちゃった。", "I tried drawing our neighborhood from memory. The food stalls all went in first."),
                null,
                new DialogueTurn(
                    new DialogueText("路画了吗？", "道は描いた？", "Any roads yet?"),
                    new DialogueText("还没。不过从烤饼到冰茶这段我闭着眼都认得，顺着香味就行。", "まだ。でも焼きたてのパンからアイスティーの店までなら、匂いだけで行けるよ。", "Not yet. But I could get from the hot flatbread to the iced tea by smell alone.")),
                new DialogueTurn(
                    new DialogueText("加个图例吧？", "凡例をつけようか？", "Add a map key?"),
                    new DialogueText("好！一颗星是好吃，两颗星是值得排队。这个小板凳该怎么标？", "いいね！ 星一つはおいしい、二つは並んでも食べたい。じゃ、このベンチの印は？", "One star for tasty, two for worth the line. What mark should this little bench get?")),
                new DialogueTurn(
                    new DialogueText("画两个杯子。", "カップを二つ。", "Draw two cups."),
                    new DialogueText("懂了。这里适合两个人坐下来，把手里的冰茶喝完。", "そっか。ここは二人で座って、アイスティーを飲みきる場所だね。", "Got it. A spot for two to sit and finish their iced tea."))),

            new DialogueTopic("night-sounds",
                new DialogueText("给你出道听力题。夜里的街口，什么东西一响，我就知道该回家了？", "音当てしよ！ 夜の交差点で、何が鳴ったら私は帰ろうって思うでしょう？", "A sound quiz! What noise at the corner tells me it's time to head home?"),
                null,
                new DialogueTurn(
                    new DialogueText("末班车？", "終バス？", "The last bus?"),
                    new DialogueText("差一点，是面摊老板收碗。最后两只碗叠起来，声音特别清脆。", "惜しい！ 麺屋さんの片づけ。最後のお椀を二つ重ねると、いい音がするの。", "Close! It's the noodle seller stacking his last two bowls. They make the clearest little clink.")),
                new DialogueTurn(
                    new DialogueText("然后就走啦？", "すぐ帰るの？", "Off home then?"),
                    new DialogueText("得等一声「明天见」。我有次忘了喊，老板隔着半条街把我叫回去补上了。", "「また明日」って言ってからね。一度忘れたら、通りの向こうから呼び戻されたよ。", "After we say “see you tomorrow.” I forgot once. He called me halfway back down the street to say it.")),
                new DialogueTurn(
                    new DialogueText("那我也说一声。", "私も言っておくね。", "I'll say it too."),
                    new DialogueText("明天见！咦，咱俩明明还坐在一块儿……那就算提前练习啦。", "また明日！ ……あれ、まだ隣にいるね。今のは予行練習ってことで！", "See you tomorrow! Oh, we're still sitting together. Call that a rehearsal."))),

            new DialogueTopic("detective-stamp",
                new DialogueText("今天的巡查笔记上，多了一枚梅花形的印章。", "今日の巡回ノートに、梅の花みたいなハンコが増えたよ。", "My patrol notes have a new stamp shaped like a little blossom."),
                null,
                new DialogueTurn(
                    new DialogueText("谁给盖的？", "誰が押したの？", "Who stamped it?"),
                    new DialogueText("水果摊那只狗。它刚踩过洒出来的蓝莓汁，一爪按在「一切正常」旁边。", "果物屋さんの犬。こぼれたブルーベリーの汁を踏んで、「異常なし」の横にぺたり。", "The fruit seller's dog. It stepped in blueberry juice and planted a paw beside my all-clear.")),
                new DialogueTurn(
                    new DialogueText("报告怎么写？", "報告には何て？", "What did you write?"),
                    new DialogueText("现场有一名热心协查员，报酬已用挠下巴结清。", "現場で一名の協力を得た。報酬はあごをなでて支払い済み、と。", "One local assistant helped with the inspection. Paid in full with chin scratches.")),
                new DialogueTurn(
                    new DialogueText("它满意吗？", "満足してた？", "Happy with the pay?"),
                    new DialogueText("相当满意。它把另一只爪也递过来了，大概想加个班。", "大満足。もう片方の前足も出してきたよ。残業したかったのかな。", "Very. It offered me the other paw. I think it wanted overtime.")))
        };

        internal static readonly DialogueTopic[] Keqing =
        {
            new DialogueTopic("worn-pin",
                new DialogueText("摊主问我要不要换根新发簪。我看了看这道磨痕，倒觉得旧的更称手。你想知道它的哪桩用处？", "店主に新しいかんざしを勧められたわ。でも、この擦れたところが手になじむの。何に使ってきたか、聞きたい？", "A merchant offered me a new hairpin. This worn spot fits my hand rather well. Which use would you like to hear about?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("歇脚时的。", "休憩のとき。", "At a rest stop."),
                        new DialogueText("山风大，图纸总卷。我把簪子横放在纸角，一小块地方便够咱们看清下一段路。", "山では風で地図が丸まるの。端にかんざしを横に置けば、狭い岩の上でも次の道を確かめられるわ。", "Mountain wind curls a map. Lay the pin across one corner and even a narrow rock gives us room to read the next stretch.")),
                    new DialogueTurn(
                        new DialogueText("另一个角呢？", "反対の角は？", "The other corner?"),
                        new DialogueText("通常用我的手。今天倒有人可以分担。你压住这里，有没有发现一条铅笔细线？", "普段は私の手で押さえるけど、今日は手伝いがいるわね。ここ、鉛筆の細い線が見える？", "Usually my hand. Today I have help. Hold that corner. Can you see the fine pencil line?")),
                    new DialogueTurn(
                        new DialogueText("通向小溪。", "小川に続いてる。", "It leads to a stream."),
                        new DialogueText("嗯，那儿适合歇脚。下次我们把新走的路也画上去。这根簪子还得再用几年。", "ええ、休むのにいい場所よ。次は二人で歩いた道も書き足しましょう。このかんざし、まだ何年も必要ね。", "A good place to rest. Next time we'll add the path we walk together. I'll need this pin a few years yet."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("回城以后的。", "街に戻ってから。", "Back in town."),
                        new DialogueText("从发间抽下来那一下，我就知道今天走得有多远。越累，解开头发时就越舒服。", "髪から抜く瞬間に、その日どれほど歩いたかわかるの。疲れた日ほど、髪をほどくのが気持ちいいわ。", "When I take it out, I can tell how far I've walked. The longer the day, the better it feels to let my hair down.")),
                    new DialogueTurn(
                        new DialogueText("今晚走远了吗？", "今日は遠くまで？", "A long walk today?"),
                        new DialogueText("还好。倒是坐在这儿才发现，簪头夹着一小片松针。看来山路跟我一起回城了。", "まあまあね。今気づいたけど、先に松葉が一本。山道まで一緒に帰ってきたみたい。", "Far enough. I've just noticed a pine needle caught in the tip. A bit of the mountain came back with me.")),
                    new DialogueTurn(
                        new DialogueText("夹进游记里？", "紀行文にはさむ？", "Keep it in a journal?"),
                        new DialogueText("好主意。磨痕留在簪上，松针留在这一页。日后不看日期，我也认得是哪一趟。", "いいわね。擦れた跡はかんざしに、松葉はこのページに。日付を見なくても、どの旅かわかるわ。", "Good idea. The mark stays on the pin, the needle on this page. I won't need a date to remember the trip."))
                }),

            new DialogueTopic("festival-letter",
                new DialogueText("旅行者，我想邀你去看海灯。我刚写了两版开头，一版很正式，一版只写了五个字。你先听哪版？", "旅人、海灯祭の灯りを一緒に見たいの。手紙の書き出しを二つ考えたわ。改まった方と、ひと言だけの方。どちらから？", "Traveler, I'd like to see the festival lights with you. I wrote two openings, one formal and one only a few words long. Which first?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("听正式的。", "改まった方。", "The formal one."),
                        new DialogueText("「关于今夜沿街灯景的观赏安排……」嗯，你已经笑了。连我都听出来像张告示。", "「今宵の灯りの観覧予定について……」ええ、もう笑ってるわね。自分で聞いても掲示板みたいだわ。", "“Regarding this evening's arrangements for viewing the lights…” You're smiling already. It does sound like a public notice.")),
                    new DialogueTurn(
                        new DialogueText("把开头划掉。", "書き出しを消そう。", "Cross that bit out."),
                        new DialogueText("好。我只留下桥的位置。那儿能瞧见两岸的灯，而且不用踮脚。再加什么？", "そうね。橋の場所だけ残すわ。背伸びしなくても両岸の灯りが見えるの。あとは？", "Agreed. I'll keep the location of the bridge. You can see both banks without standing on tiptoe. What else?")),
                    new DialogueTurn(
                        new DialogueText("签你的名字。", "名前を書いて。", "Sign your name."),
                        new DialogueText("刻晴。好，这两个字落下来，总算像我请你去看灯了。", "刻晴、と。ええ、これでようやく私からあなたへの誘いになったわ。", "Keqing. There. With my own name on it, it finally feels like I'm the one inviting you."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("那五个字。", "短い方。", "The short one."),
                        new DialogueText("「留了个好位。」写完才想到，这句话像是已经笃定你会来。", "「いい場所、取ってあるわ」。書いてから気づいたの。来てくれると決めつけたみたいね。", "“Saved you a good spot.” It only occurred to me afterward that I'd rather assumed you were coming.")),
                    new DialogueTurn(
                        new DialogueText("我会赴约。", "行くわ。", "I'll be there."),
                        new DialogueText("那我就敢写下一句了。想看第一盏亮起来，得比街上的锣声早一点到。", "それなら続きを書けるわ。最初の一灯がともるところを見るなら、通りの銅鑼より少し早く来て。", "Then I can write the next line. Come a little before the gong if you want to see the very first lamp light up.")),
                    new DialogueTurn(
                        new DialogueText("带点心吗？", "お菓子も持ってく？", "Bring a snack?"),
                        new DialogueText("带两人份吧。我来占位置，你来挑点心。这封信就照这么寄。", "二人分お願い。私は場所を取って、あなたはお菓子を選ぶ。この手紙、これで出すわ。", "Something for two, please. I'll find the spot, you choose the snacks. That's a letter I can send."))
                }),

            new DialogueTopic("break-bell",
                new DialogueText("你把同一行看了三遍。我去把窗开一点。你想自己安静片刻，还是也让我把笔放下？", "同じ行を三度読んでいたわね。少し窓を開けましょう。一人で静かにしたい？ それとも私にも筆を置いてほしい？", "You've read that line three times. I'll open the window a little. Some quiet on your own, or shall I put my brush down too?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("帮我留个记号。", "目印をお願い。", "Mark my place."),
                        new DialogueText("用这张空白纸遮住下面的字，只露出你停下的那行。回来就不用从头找了。", "白い紙で下を覆って、止まった行だけ見せておくわ。戻ったときに探さずに済むでしょう。", "I'll cover the lines below with this slip and leave yours showing. No hunting for your place when you come back.")),
                    new DialogueTurn(
                        new DialogueText("纸上画个什么？", "何か描いてくれる？", "Draw me something?"),
                        new DialogueText("画一扇开着的窗吧。诚然有些方正……我平时画平面图的机会多一些。", "開いた窓はどう？ 少し四角ばっているけど……ふだんは間取り図を描く方が多いもの。", "An open window. A rather square one, admittedly. I get more practice drawing floor plans.")),
                    new DialogueTurn(
                        new DialogueText("窗边加个人。", "窓辺に一人。", "Add someone there."),
                        new DialogueText("好。这几笔是你，旁边这条线是窗台。纸先替你坐一会儿。", "いいわ。この数筆があなた、隣の一本が窓台。しばらく絵のあなたに座っていてもらいましょう。", "These few strokes are you. That line is the sill. Your paper self can hold your place awhile."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("你也放下笔。", "一緒に休もう。", "You take a break too."),
                        new DialogueText("倒让你抓到了。我手里确实还握着笔。听，已经搁在笔架上了。", "見つかったわね。確かにまだ握っていたわ。ほら、今、筆置きに置いた音がしたでしょう。", "Caught me. I was still holding it. There, that little tap was my brush going onto its rest.")),
                    new DialogueTurn(
                        new DialogueText("手上还有墨。", "手に墨がついてる。", "Ink on your hand."),
                        new DialogueText("难怪刚才杯耳上多了个小月牙。给我看看你的手……好，杯子上的印子确实是我的。", "さっき湯飲みの取っ手に小さな三日月がついたわけね。あなたの手も見せて。ええ、私の跡だわ。", "That explains the crescent on the cup handle. Let me see your hand… yes, the print is definitely mine.")),
                    new DialogueTurn(
                        new DialogueText("我去拿手巾。", "手ぬぐいを取るね。", "I'll get a cloth."),
                        new DialogueText("谢谢。你看，一起歇一会儿也有好处，总算有人赶在我摸脸之前发现了。", "ありがとう。二人でひと息つくと、顔に触る前に誰かが気づいてくれるのね。", "Thank you. There is something to be said for company on a break. Someone spots the ink before I touch my face."))
                }),

            new DialogueTopic("glazed-cups",
                new DialogueText("难得来一趟夜市。我瞧中两个茶杯，同样的价钱，一个握着稳，一个釉色漂亮。你替我试哪个？", "せっかくの夜市だもの。気になる湯飲みが二つあるわ。同じ値段で、一つは持ちやすく、一つは釉薬がきれい。どちらを試す？", "A rare evening at the market. Two cups caught my eye. Same price. One sits firmly in the hand, the other has a lovely glaze. Which shall we try?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("试试手感。", "持ち心地を試す。", "Try the grip."),
                        new DialogueText("空杯拿着都轻巧。我请店家倒了半杯水，你再用一只手端起来看看。", "空ならどちらも軽いわ。店主に半分だけ水を入れてもらったの。片手で持ってみて。", "They both feel light empty. I asked for half a cup of water. Try lifting it one-handed now.")),
                    new DialogueTurn(
                        new DialogueText("这个不会滑。", "これは滑らない。", "This one stays put."),
                        new DialogueText("因为拇指落下的地方留了一小片粗面。做杯子的人大概每天也用它喝茶。", "親指が当たるところだけ少しざらついているの。作った人も毎日これでお茶を飲むのかもしれないわね。", "There's a small unglazed patch right under your thumb. I suspect the potter drinks from one of these every day.")),
                    new DialogueTurn(
                        new DialogueText("摆在案头吧。", "机に置こう。", "For your desk?"),
                        new DialogueText("嗯。看卷宗时腾得出一只手，热茶也端得稳。这样的周到，值得花摩拉。", "そうね。書類を片手に、熱いお茶も安定して持てる。こういう気遣いにはモラを払いたいわ。", "Yes. One hand for the paperwork, one steady hand for the tea. That's care worth paying for."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("转给我看釉色。", "釉の色を見せて。", "Turn it in the light."),
                        new DialogueText("朝灯转半圈。刚才是青灰色，现在杯口多了一道很淡的金色。看见了吗？", "灯りの方へ半回転。青灰色だった縁に、うっすら金色が出てきたわ。見える？", "Half a turn toward the lamp. It was blue-gray a moment ago. There's a fine gold line around the rim now. See it?")),
                    new DialogueTurn(
                        new DialogueText("像天亮的时候。", "夜明けみたい。", "Just like daybreak."),
                        new DialogueText("你这么一说，我反而想拿它喝晚茶。天都黑了，手边还留着一线晨光。", "そう言われると、夕方に使いたくなるわ。暗くなっても、手元に朝の光がひと筋残るもの。", "Now I want it for evening tea. The sky could be quite dark and I'd still have a little daylight in my hands.")),
                    new DialogueTurn(
                        new DialogueText("挑定了？", "決まりね？", "Made your choice?"),
                        new DialogueText("定了。今天是我自己逛街，挑个每天看了会喜欢的，就已经很合算了。", "ええ。今日は私の買い物よ。毎日眺めてうれしいなら、それで十分いい買い物だわ。", "I have. I'm shopping for myself today. Something I'll enjoy looking at every evening is excellent value."))
                }),

            new DialogueTopic("porters-eye",
                new DialogueText("如果只能问一个人，想知道码头早上哪里最挤，你会找记账的人，还是找搬货的人？", "朝の波止場でいちばん混む場所を一人にだけ聞くなら、帳面をつける人と荷運びの人、どちらにする？", "One question to find the morning bottleneck at the docks. Would you ask the clerk or the porter?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("先问记账的。", "帳場で聞く。", "Ask the clerk."),
                        new DialogueText("他能告诉你最多的货什么时候到。可两张单子记的时辰一样，车未必同时进门。", "荷が集中する時刻はわかるわね。ただ、二枚の伝票が同じ時刻でも、荷車が同時に門を通るとは限らないわ。", "He'll know when most goods arrive. Two entries in the same hour don't mean two carts passed the gate together.")),
                    new DialogueTurn(
                        new DialogueText("那看空白处。", "空欄を見よう。", "Look for the gaps."),
                        new DialogueText("好。你留意到这半刻钟一笔都没有。货还在卸，他却得放下笔去扶门。", "いい着眼点ね。しばらく記入がないでしょう。荷下ろしの途中で、彼が門を押さえに出たのよ。", "Good eye. Nothing entered for that stretch. They were still unloading, but he'd put down his brush to hold the gate.")),
                    new DialogueTurn(
                        new DialogueText("门才是线索。", "門を見に行こう。", "Let's see the gate."),
                        new DialogueText("走吧。把那两张单子带上。到了那里，我想请他亲口把留白的这一段补给我们。", "行きましょう。その二枚も持って。現場で、空白の間に何があったか直接聞きたいわ。", "Let's go. Bring both slips. At the gate I'd like him to fill in the blank in his own words."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("跟搬货的走。", "荷運びの人と歩く。", "Walk with the porter."),
                        new DialogueText("我也愿意这么查。先站到他身后半步，别让我们的影子挡住他看台阶。", "私もそうしたいわ。半歩後ろを歩きましょう。足元を見るのに、こちらの影が邪魔にならないように。", "That's my inclination too. Half a pace behind him, so our shadows don't hide the steps.")),
                    new DialogueTurn(
                        new DialogueText("他总往左让。", "左によけてる。", "He veers left."),
                        new DialogueText("因为右肩扛着货，右边经过的人他看不见。我们空手走这条路，偏偏最容易漏掉这一点。", "右肩の荷で、右から来る人が見えないの。手ぶらで下見すると、こういうところを見落とすわ。", "The load on his right shoulder blocks his view that way. Precisely the sort of thing an empty-handed inspection misses.")),
                    new DialogueTurn(
                        new DialogueText("也画进图里？", "図に入れる？", "Mark that down?"),
                        new DialogueText("画下来，再拿给他看。等他点头，我才敢说这张图画的是他每天走的路。", "ええ、描いてから本人に見せましょう。うなずいてもらえて初めて、彼の日々の道を描けたと言えるわ。", "Yes, then show him. Once he nods, I'll be willing to say the drawing shows the route he actually walks."))
                }),

            new DialogueTopic("festival-shift",
                new DialogueText("海灯节的轮值单排好了。还缺一样：在值的人也该有一小段自己的节日。你想替他们留什么？", "海灯祭の当番表はできたわ。あと一つ、当番の人にも祭りを楽しむ時間がほしい。何を用意したらいいと思う？", "The festival duty roster is done. One thing missing. The people on shift deserve a little festival of their own. What should we leave them?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("留盏小灯。", "小さな灯りを。", "A little lantern."),
                        new DialogueText("灯挂在交班的桌边。每换一次班，就请回来的人在灯纸下沿添一笔。", "引き継ぎの机に掛けましょう。交代するたび、戻った人に灯りの紙の下の方へ一筆足してもらうの。", "Hang it by the handover desk. Each person coming off duty can add a stroke along the lower edge.")),
                    new DialogueTurn(
                        new DialogueText("最后画成什么？", "どんな絵にする？", "What are we drawing?"),
                        new DialogueText("我原想画整齐的山脊。你若觉得太规矩，最后一笔就由最后回来的人决定。", "揃った山並みを考えたけど、少し堅いかしら。仕上げは最後に戻った人に任せましょう。", "I'd thought of a neat mountain ridge. Perhaps too neat. Let the last person back decide how it ends.")),
                    new DialogueTurn(
                        new DialogueText("你也添一笔。", "刻晴も一筆。", "Your stroke too."),
                        new DialogueText("那我画山脚下一扇亮着的窗。等最后一个人回来，桌边总还有光。", "それなら、麓に明かりのついた窓を一つ。最後の一人が戻っても、机のそばは明るいわ。", "I'll add a lit window at the foot of the mountain. There'll still be light at the table when the last person is back."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("留碗热汤。", "温かい汁物を。", "Hot soup."),
                        new DialogueText("好。一大锅从头煮到尾，最后那班恐怕只喝得到咸汤底。咱们分成两锅。", "いいわ。一鍋をずっと煮ていると、最後の班には塩辛い底の汁だけ。二回に分けましょう。", "Good. Keep one pot going all night and the last shift gets salty dregs. Let's make two smaller batches.")),
                    new DialogueTurn(
                        new DialogueText("晚班想喝什么？", "遅番は何が好き？", "What do they like?"),
                        new DialogueText("问得对。我差点替他们全决定了。把纸贴在轮值单旁边，留出写口味的位置。", "そうね。危うく私だけで決めるところだったわ。当番表の横に紙を貼って、好みを書いてもらいましょう。", "A fair question. I nearly decided the whole menu for them. Pin a sheet beside the roster with space for requests.")),
                    new DialogueTurn(
                        new DialogueText("你填哪一栏？", "あなたはどの欄？", "Which box for you?"),
                        new DialogueText("最后一栏，少葱。那时大家都交完班，正好能坐下来陪我喝完一碗。", "最後の欄に、ねぎ少なめ。その頃にはみんな引き継ぎを終えて、一緒に一杯飲めるでしょう。", "The last one, easy on the scallions. By then everyone can sit long enough to finish a bowl with me."))
                }),

            new DialogueTopic("human-hands",
                new DialogueText("若要在璃月港的模型上留下今天的一处改动，你想加一座显眼的楼，还是修一个不起眼的地方？", "璃月港の模型に今日の変化を一つ残せるなら、目立つ楼閣を足す？ それとも小さな箇所を直す？", "One change to a model of Liyue Harbor today. Would you add a striking tower or mend one small spot?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("先搭一座楼。", "楼閣を建てたい。", "Build the tower."),
                        new DialogueText("那就选你喜欢的轮廓。我负责把底座扶稳。怎么，你特意让一边屋檐低了一些？", "好きな形にしていいわ。私は土台を支える。片側の軒を少し低くしたのは、わざと？", "Pick a silhouette you like. I'll steady the base. Did you mean to set one eave a little lower?")),
                    new DialogueTurn(
                        new DialogueText("给燕子挡雨。", "ツバメの雨宿り。", "Shelter for swallows."),
                        new DialogueText("原来这座楼还有我没列在册上的住户。那根梁先别封，让它们有路进去。", "なるほど、私の名簿にない住人がいたのね。そこの梁は塞がず、出入りできるようにしておきましょう。", "So the tower has residents missing from my register. Leave that beam open. They'll need a way in.")),
                    new DialogueTurn(
                        new DialogueText("现在像璃月了吗？", "璃月らしくなった？", "Does it look like home?"),
                        new DialogueText("像。尤其是你刚才伸手改屋檐的时候。城里许多让人住得舒服的地方，就是这么来的。", "ええ。特に、あなたが手を伸ばして軒を直した瞬間がね。住みよい街は、ああいう手からできるのよ。", "Yes. Especially when you reached over to adjust the eave. That's how so many comfortable corners of a city come to be."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("修桥边的坐凳。", "橋の腰掛けを直す。", "Mend the bench."),
                        new DialogueText("我来扶。你把凳面放低些试试。提重物的人坐下时，脚能踏实才省力。", "支えるわ。座面を少し低くしてみて。重い荷を持つ人は、腰掛けたとき足がしっかりつくと楽なの。", "I'll hold it. Try setting the seat a bit lower. Someone carrying a load will want both feet firmly on the ground.")),
                    new DialogueTurn(
                        new DialogueText("旁边空一块。", "隣を空けておく。", "Leave a gap beside it."),
                        new DialogueText("给扁担？恰好。我方才只量了人的宽度，把他带来的东西忘了。", "天秤棒を置くのね。ちょうどいいわ。私は人の幅ばかり測って、荷物を忘れていた。", "For the carrying pole? Just right. I measured the width of the person and forgot what they'd brought.")),
                    new DialogueTurn(
                        new DialogueText("谁先试坐？", "誰が試す？", "Who tries it first?"),
                        new DialogueText("模型上的小人当然归你摆。至于真凳子，等木匠做好，我们带一担东西去试。", "模型の人形はあなたが座らせて。実物は大工が仕上げたら、二人で荷を担いで試しに行きましょう。", "You place the little figure. As for the real bench, when the carpenter's done, we'll take a load along and try it ourselves."))
                }),

            new DialogueTopic("trail-fish",
                new DialogueText("刚烤好的鱼有两条。这一条留着路上吃，另一条现在就能分。你管哪一条？", "焼きたての魚が二尾あるわ。一尾は道中用、もう一尾は今分けられる。どちらを任せようかしら？", "Two fish just off the fire. One travels with us, one we can share now. Which will you take charge of?"),
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("我来包路上的。", "道中の分を包む。", "I'll pack one."),
                        new DialogueText("等外层的热气散一点再包。我第一次带烤鱼走远路，到了山腰，酥皮全粘在纸上。", "表面の湯気が少し引いてからね。初めて山に持っていったとき、着く頃には皮が全部紙に貼りついていたわ。", "Let the steam off the surface first. The first fish I took on a long hike left all its crisp skin on the wrapper.")),
                    new DialogueTurn(
                        new DialogueText("后来怎么吃的？", "そのときはどうした？", "What did you do?"),
                        new DialogueText("拿小勺一点点刮。味道倒还在，就是很难保持玉衡星该有的仪态。", "小さじで少しずつこそげたわ。味はよかったけど、玉衡らしく上品に、とはいかなかったわね。", "Scraped it off with a little spoon. Tasted fine. Rather difficult to retain the dignity of the Yuheng, though.")),
                    new DialogueTurn(
                        new DialogueText("勺子也带上。", "さじも入れよう。", "Pack a spoon too."),
                        new DialogueText("周到。真用上了，我们就找块背风的石头坐下。到时候谁也不用讲究仪态。", "用意がいいわね。必要になったら、風の当たらない岩に座りましょう。そのときはどちらも作法は気にしなくていいわ。", "Thoughtful. If we need it, we'll find a rock out of the wind. Neither of us need stand on ceremony there."))
                },
                new[]
                {
                    new DialogueTurn(
                        new DialogueText("趁热分这条。", "熱いうちに分ける。", "Share this one now."),
                        new DialogueText("从中间分。你喜欢焦脆的边，还是靠鱼骨那口嫩肉？我都可以。", "真ん中から分けましょう。香ばしい端と、骨に沿った柔らかい身、どちらが好き？ 私はどちらでも。", "Split it down the middle. Do you like the crisp edge or the tender bit next to the bone? Either suits me.")),
                    new DialogueTurn(
                        new DialogueText("脆边留给你。", "香ばしい端をどうぞ。", "Crisp edge for you."),
                        new DialogueText("你记得。那我替你把这根细刺挑出来。慢点，这块是整条鱼最嫩的地方。", "覚えていたのね。なら、あなたの方の小骨は私が外すわ。ゆっくりね、そこがいちばん柔らかいところよ。", "You remembered. Let me take this little bone out of yours. Take your time. That's the most tender piece.")),
                    new DialogueTurn(
                        new DialogueText("下次还在这分？", "またここで分ける？", "Same spot next time?"),
                        new DialogueText("可以。我会记得带两双筷子。今天拿树枝临时凑数，到底委屈了这条好鱼。", "ええ。今度は箸を二膳持ってくるわ。今日は枝で間に合わせたけど、せっかくの魚に悪かったもの。", "Yes. I'll bring two pairs of chopsticks. Making do with twigs today hardly did this fine fish justice."))
                }),

            new DialogueTopic("survey",
                new DialogueText("这里的视野很好，连远处的小路都看得清。", "ここは見晴らしがいいわ。小道まで見える。", "A good vantage point. I can see even the little paths."),
                new DialogueText("我绕了一圈。这里视野开阔，你眼光不错。", "ひと回りしてきたわ。ここは見晴らしがいい。いい場所を選んだわね。", "I walked the perimeter. You chose well. There's a clear view from here."),
                new DialogueTurn(
                    new DialogueText("你总会留意这些？", "いつも下見するの？", "Scouting again?"),
                    new DialogueText("在璃月勘察道路时养成的习惯。亲自走一趟，图上看不出的坡度就有数了。", "璃月で道を調べるうちについた癖よ。地図にない傾斜も、歩けば足で覚えられるわ。", "A habit from surveying roads in Liyue. My feet catch slopes that maps miss.")),
                new DialogueTurn(
                    new DialogueText("今天歇歇脚？", "今日は足を休める？", "Take a break?"),
                    new DialogueText("也好。难得有这么好的风景，我再坐一会儿。", "そうね。せっかくの眺めだもの。もう少し座っていくわ。", "Gladly. With a view like this, I'd like to stay a little longer.")),
                new DialogueTurn(
                    new DialogueText("你在看什么？", "何を見てるの？", "What caught your eye?"),
                    new DialogueText("那条小路的尽头。刚才有人推车上坡，现在有人过去帮忙了。嗯，这段我记得住。", "小道の先よ。坂で荷車を押していた人に、今、助っ人が来たわ。あの坂は忘れないわね。", "The end of the path. Someone was pushing a cart uphill. Another person just joined them. I'll remember that slope."))),

            new DialogueTopic("evening",
                new DialogueText("手头的事多吗？我陪你理一理。", "忙しい？ 一緒に整理しましょうか。", "A lot on your mind? We can sort it out together."),
                new DialogueText("总算找到了能并肩坐的位置。你今天有什么想收尾的小事吗？", "やっと並んで座れる場所が見つかったわ。今日、ひとつだけ片づけたいことはある？", "Room for two at last. Anything you'd like to finish today?"),
                new DialogueTurn(
                    new DialogueText("手头的事有点多。", "いろいろあって。", "Quite a few."),
                    new DialogueText("把最挂心的那件留在眼前，其他的先放一旁。要是累了，收工也算个决定。", "一番気になるものだけ手元に残しましょう。疲れたなら、今日は切り上げるのも立派な判断よ。", "Keep the one that matters most in front of you. If you're tired, calling it a day is a decision too.")),
                new DialogueTurn(
                    new DialogueText("你也会这样吗？", "刻晴もそうする？", "Do you do that too?"),
                    new DialogueText("嗯。总务司的卷宗明早还在，这会儿的晚风可不会等我。", "ええ。総務司の書類は明日もあるけれど、今の風は待ってくれないもの。", "Yes. The Ministry's paperwork will be there tomorrow. This breeze won't wait.")),
                new DialogueTurn(
                    new DialogueText("那就吹会儿风。", "少し涼もう。", "Stay for the breeze."),
                    new DialogueText("好。等案头那张纸自己翻个页，我们再说下一件事。", "そうしましょう。机の紙が風で一枚めくれたら、次のことを考えればいいわ。", "All right. The next thing can wait until the breeze turns a page for us."))),

            new DialogueTopic("shrimp",
                new DialogueText("金丝虾球刚端上来时，你习惯从哪一颗吃起？", "揚げたてのエビのポテト包み、あなたならどれから食べる？", "When a plate of Golden Shrimp Balls arrives, which one do you reach for?"),
                null,
                new DialogueTurn(
                    new DialogueText("最大的那颗。", "いちばん大きいの。", "The biggest one."),
                    new DialogueText("我选边上这颗。金丝的末梢颜色深一点，咬下去最脆。", "私は端のこれね。細い衣の先に少し焼き色がついていて、いちばん香ばしいの。", "I'd take this one at the edge. See the darker tips on the golden strands? They're the crispest.")),
                new DialogueTurn(
                    new DialogueText("观察得真仔细。", "よく見てるね。", "You've studied this."),
                    new DialogueText("这道菜我吃过许多回，多少有点心得。你那颗也不错，趁热。", "何度も食べていれば、少しは詳しくなるわ。あなたのもよさそう。熱いうちにどうぞ。", "I've ordered this dish often enough to know. Yours looks good too. Try it while it's hot.")),
                new DialogueTurn(
                    new DialogueText("最后一颗归谁？", "最後の一個は？", "And the last one?"),
                    new DialogueText("筷子给我。切开来，你拿虾肉厚的这半，我要外面这一圈。正合适。", "お箸を貸して。半分にして、身の厚いほうはあなた。私は衣の多いほう。ちょうどいいわ。", "Pass the chopsticks. You take the meatier half. I'll take the side with more crust. Suits us both."))),

            new DialogueTopic("clay-figurine",
                new DialogueText("摊上摆着两尊帝君的小像，一尊衣纹精细，另一尊稍稍歪着头。你会挑哪尊？", "屋台に帝君の置物が二つあったの。衣の彫りが細かいものと、少し首をかしげたもの。どっちを選ぶ？", "A stall had two little Rex Lapis figures. One had finely carved robes, the other a slight tilt to its head. Which would you pick?"),
                null,
                new DialogueTurn(
                    new DialogueText("歪头的那尊。", "首をかしげたほう。", "The tilted head."),
                    new DialogueText("我也多看了它两眼。摆摊的小姑娘说，是烧制时歪的，她舍不得扔。", "私もそちらが気になったわ。店番の子によれば、焼くときに傾いたけれど、捨てられなかったそうよ。", "That one caught my eye too. The girl said it tilted in the kiln. She couldn't bear to throw it away.")),
                new DialogueTurn(
                    new DialogueText("你买了吗？", "買ったの？", "Did you buy it?"),
                    new DialogueText("买了。放在书架边上，倒像是帝君对我那摞没看完的书有些好奇。", "ええ。本棚の端に置くと、帝君が私の積んだ本をのぞき込んでいるみたいなの。", "I did. At the edge of my shelf, he looks rather curious about the books I haven't finished.")),
                new DialogueTurn(
                    new DialogueText("让他读哪本？", "どれを読んでもらう？", "Which book for him?"),
                    new DialogueText("游记吧。我把书翻到港口那页，照他那个角度，正好看得见插画。", "紀行文かしら。港のページを開いておくわ。あの角度なら挿絵がちょうど見えるもの。", "A travel journal. I'll leave it open to the harbor. From that angle he has a fine view of the illustration."))),

            new DialogueTopic("tea",
                new DialogueText("这壶茶我泡得有些浓。刚才看图纸，忘了把茶叶取出来。", "このお茶、少し濃く出たわ。図面を見ていて茶葉を上げるのを忘れたの。", "I let this tea steep too long. I was looking at a drawing and quite forgot the leaves."),
                null,
                new DialogueTurn(
                    new DialogueText("加点热水？", "お湯を足す？", "A little hot water?"),
                    new DialogueText("正有此意。先匀到两个杯里，再各添半杯，你尝尝这一杯。", "そうしましょう。二つの湯飲みに分けて、お湯を半分ずつ。こちらを味見して。", "My thought exactly. Split it between two cups, then top them up. Try this one.")),
                new DialogueTurn(
                    new DialogueText("现在刚好。", "ちょうどいいよ。", "Just right now."),
                    new DialogueText("那就好。以前我会在纸上记下用量，今天倒有个更省事的办法。", "よかった。以前なら分量を紙に控えたでしょうけど、今日はもっと手軽な方法があるわ。", "Good. I'd usually write the proportions down. Today I have a simpler way.")),
                new DialogueTurn(
                    new DialogueText("什么办法？", "どんな方法？", "Which is?"),
                    new DialogueText("明天也请你来尝。对了，茶点你挑，我负责盯着茶壶。", "明日もあなたに味見を頼むの。お茶請けは選んでおいて。私は茶葉を見ているから。", "Invite you back to taste it tomorrow. You choose the snacks. I'll keep an eye on the pot."))),

            new DialogueTopic("wet-steps",
                new DialogueText("雨停后我去港口走了走，有级石阶总比旁边晚一刻才干。", "雨上がりに港を歩いたら、一段だけ乾くのが遅い石段があったの。", "I took a walk after the rain. One harbor step stayed wet long after its neighbors dried."),
                null,
                new DialogueTurn(
                    new DialogueText("屋檐在滴水？", "軒からしずくが？", "A dripping eave?"),
                    new DialogueText("我也先抬头看了。后来蹲下去，才看见两块石头之间卡着一枚小贝壳。", "私も最初に上を見たわ。しゃがんでみたら、石の隙間に小さな貝殻が挟まっていたの。", "I looked up first too. Then I crouched down. A tiny shell was wedged between two stones.")),
                new DialogueTurn(
                    new DialogueText("水被挡住了？", "水がせき止められた？", "It blocked the drain?"),
                    new DialogueText("嗯。把贝壳挑开，细细一道水就顺着缝跑走了。船工们少一处打滑的地方。", "ええ。殻を外すと、細い水の筋がすっと流れたわ。船乗りたちも、あそこなら足を滑らせずに済む。", "Yes. I lifted it out and a thin line of water slipped away. One less slick step for the boat crews.")),
                new DialogueTurn(
                    new DialogueText("贝壳放哪儿了？", "貝殻はどこへ？", "Where's the shell?"),
                    new DialogueText("放在高处的石沿上了。里面是淡粉色的，兴许明天会有孩子捡走。", "高い石の縁に置いてきたわ。内側が薄桃色でね。明日には子どもが見つけるかもしれない。", "On a high ledge. It's pale pink inside. Perhaps a child will find it tomorrow."))),

            new DialogueTopic("theatre",
                new DialogueText("散场以后，我才发现整晚都把戏单拿倒了。", "芝居が終わってから気づいたの。私、演目表をずっと逆さに持っていたわ。", "Only after the play ended did I realize I'd held the program upside down all evening."),
                null,
                new DialogueTurn(
                    new DialogueText("戏好看吗？", "面白かった？", "That good?"),
                    new DialogueText("尤其是等船的那一场。台上只有一把椅子，那人听见桨声，手就从椅背上松开了。", "特に船を待つ場面ね。舞台には椅子が一脚。櫂の音がした途端、役者の手が背もたれを離れたの。", "Especially the scene waiting for the boat. Just a chair onstage. At the sound of an oar, the actor let go of its back.")),
                new DialogueTurn(
                    new DialogueText("船出现了吗？", "船は出てきた？", "Did we see the boat?"),
                    new DialogueText("没有。可满场的人都朝同一边望过去，连我也跟着看了。", "いいえ。なのに客席の全員が同じ方を向いたわ。私もつられてね。", "No. Yet the entire audience looked in the same direction. I did too.")),
                new DialogueTurn(
                    new DialogueText("还想再看一次？", "もう一度観たい？", "Go again?"),
                    new DialogueText("想。这次你坐我旁边。如果我又拿倒了戏单，散场再告诉我。", "ええ。今度は隣に座って。演目表を逆に持っていても、教えるのは終わってからでいいわ。", "Yes. Sit beside me next time. If my program is upside down again, you can tell me after the curtain falls."))),

            new DialogueTopic("ribbon",
                new DialogueText("你替我看看，这两根发带，一根素紫，一根绣着银线。", "この髪紐、見てくれる？ 紫の無地と、銀の糸で刺繍したもの。", "Help me choose a hair ribbon. Plain violet, or this one stitched with silver?"),
                null,
                new DialogueTurn(
                    new DialogueText("银线的好看。", "銀の刺繍が好き。", "The silver one."),
                    new DialogueText("我也喜欢那道光。不过我要先把它绕在手腕上，试试边缘会不会磨。", "私もあの光り方が好きよ。まず手首に巻いて、縁が肌に当たらないか確かめるわ。", "I like that glint too. Let me wrap it around my wrist first and feel whether the edge rubs.")),
                new DialogueTurn(
                    new DialogueText("合适吗？", "つけ心地は？", "How does it feel?"),
                    new DialogueText("很软。店家把线头都收在内层，这点小工夫，戴一整天就知道好了。", "柔らかいわ。糸の端が全部内側に始末してある。一日つけると、こういう手間がありがたいの。", "Soft. The maker tucked every thread end into the lining. That's workmanship you appreciate after a whole day.")),
                new DialogueTurn(
                    new DialogueText("就选这根？", "それに決める？", "Settled, then?"),
                    new DialogueText("嗯。下回逛街我戴给你看，得赶在天黑前，日光下的银线才漂亮。", "ええ。次に買い物へ行くとき、つけていくわ。銀糸は日差しの中がきれいだから、日暮れ前にね。", "Yes. I'll wear it on our next shopping trip. Let's go before dusk. Silver thread looks lovely in daylight."))),

            new DialogueTopic("lantern",
                new DialogueText("一盏灯挂得很正，地上的影子却歪了。刚才我在街上为这件事停了半天。", "灯りはまっすぐなのに、地面の影は斜め。さっき通りでそれに見入ってしまったわ。", "A lantern hung perfectly straight, yet its shadow slanted. I stopped in the street to work out why."),
                null,
                new DialogueTurn(
                    new DialogueText("地面有坡度？", "地面が坂だから？", "Sloping ground?"),
                    new DialogueText("坡度很小，不至于这样。直到对面的船开走，我才发现影子也跟着动了。", "そこはほとんど平らよ。向かいの船が出たとき、影まで動いて気がついたの。", "Hardly any slope there. Then a boat across the way set off, and the shadow moved with it.")),
                new DialogueTurn(
                    new DialogueText("还有一盏灯！", "船にも灯りが！", "A second light!"),
                    new DialogueText("对，船尾的灯比街上的还亮。我差点去提醒人家把灯笼挂正呢。", "そう。船尾の灯りのほうが明るかったの。もう少しで、灯籠を直すよう声をかけるところだったわ。", "Exactly. The stern light was brighter. I very nearly asked someone to straighten a perfectly good lantern.")),
                new DialogueTurn(
                    new DialogueText("幸好你多看一眼。", "待ってよかったね。", "Good thing you waited."),
                    new DialogueText("所以明晚我还想走这条街。这回带你去，咱们猜猜影子会先往哪边跑。", "だから明晩もあの道を歩きたいの。今度は一緒に、影が先にどちらへ走るか当てましょう。", "Which is why I'd like to walk there again tomorrow. Come along. We can guess which way the shadow will run."))),

            new DialogueTopic("desk",
                new DialogueText("我的案头有一格抽屉，收拾过三次，还是一拉就响。", "机の引き出しを三度整えたのに、開けるたびにまだ音がするわ。", "I've tidied one desk drawer three times. It still rattles whenever I open it."),
                null,
                new DialogueTurn(
                    new DialogueText("里面装着什么？", "何が入ってるの？", "What's inside?"),
                    new DialogueText("两支笔，一把尺，还有一枚从旧算盘上掉下来的珠子。就是它在作响。", "筆が二本、定規が一本、それに古いそろばんの珠が一つ。鳴っているのはその珠よ。", "Two brushes, a ruler, and a bead from an old abacus. The bead's the culprit.")),
                new DialogueTurn(
                    new DialogueText("为什么留着？", "どうして残すの？", "Why keep it?"),
                    new DialogueText("小时候我拿那把算盘学算账，算错一次就重拨一次。拇指还记得它的分量。", "子どもの頃、あれで勘定を習ったの。間違えるたびに弾き直してね。親指がまだ重さを覚えているわ。", "I learned my sums on that abacus. Every mistake meant sliding the beads back again. My thumb still remembers the weight.")),
                new DialogueTurn(
                    new DialogueText("给它做个小窝？", "居場所を作る？", "A little nest for it?"),
                    new DialogueText("这块折起来的软布正合适。你听，现在拉开抽屉，只听得见木头的声音了。", "この柔らかい布を畳めばぴったりね。ほら、今度は引き出しを開けても木の音だけよ。", "This folded cloth will do nicely. Listen. Now when the drawer opens, all you hear is wood."))),

            new DialogueTopic("hike",
                new DialogueText("我给明天的山行装好了行囊，还有一个梨没决定放哪。", "明日の山歩きの荷造りはできたわ。梨を一つ、どこに入れるかだけ迷っているの。", "Tomorrow's hiking bag is packed, except for one pear. I haven't settled on a spot for it."),
                null,
                new DialogueTurn(
                    new DialogueText("放在最上面？", "いちばん上は？", "Right on top?"),
                    new DialogueText("拿起来方便，可一开包它容易滚。侧袋有绳，底下再垫块手巾就稳了。", "取りやすいけど、開けた拍子に転がりそうね。横の袋なら紐があるし、手ぬぐいを敷けば安定するわ。", "Easy to reach, but it might roll out. The side pocket has a drawstring. A folded cloth beneath it should keep it snug.")),
                new DialogueTurn(
                    new DialogueText("在哪里吃？", "どこで食べる？", "Where's lunch?"),
                    new DialogueText("天衡山半腰有块平石。坐在那里朝港口看，能分清哪些船正要出海。", "天衡山の中腹に平たい岩があるの。腰を下ろして港を見ると、沖へ出る船がよくわかるわ。", "There's a flat rock halfway up Mt. Tianheng. From there you can pick out the boats heading to sea.")),
                new DialogueTurn(
                    new DialogueText("一个梨够吗？", "一つで足りる？", "Enough for two?"),
                    new DialogueText("有你这句话，我就知道该再带一个了。你的放左边，正好把分量配平。", "そう言うなら、もう一つ要るわね。あなたの分は左に。これで重さも釣り合うわ。", "That sounds like an offer to join me. I'll take a second pear. Yours goes on the left to balance the bag."))),

            new DialogueTopic("rainy-afternoon",
                new DialogueText("难得空出半日，我列了三家想去的铺子。偏偏出门就落雨了。", "久しぶりに半日空いて、行きたい店を三軒書き出したの。そうしたら、玄関で雨よ。", "I had half a day free and three shops picked out. The rain started the moment I reached the door."),
                null,
                new DialogueTurn(
                    new DialogueText("改天再逛？", "また今度にする？", "Another day?"),
                    new DialogueText("起先也是这么想的。可屋檐下有人在给一把旧伞换伞面，我看着看着就坐下了。", "最初はそう思ったわ。でも軒下で古い傘の布を張り替えている人がいて、見ているうちに座り込んでいたの。", "My first thought too. Then I saw someone recovering an old umbrella under the eaves. I sat down to watch.")),
                new DialogueTurn(
                    new DialogueText("好学吗？", "難しかった？", "Tricky work?"),
                    new DialogueText("我绷紧了这边，那边就起皱。师傅把伞转半圈，让我两边轮流拉。果然平了。", "こちらを張ると向こうがよれるの。職人さんに言われて半回転ずつ交互に引いたら、きれいに伸びたわ。", "I'd pull one side taut and wrinkle the other. The maker had me turn the frame and alternate sides. It came out smooth.")),
                new DialogueTurn(
                    new DialogueText("那三家店呢？", "三軒のお店は？", "And the shops?"),
                    new DialogueText("一家都没去成。可下次我的伞破了，我知道从哪儿下手。这个下午我挺喜欢的。", "一軒も回れなかったわ。でも次に傘が破れたら自分で直せる。ああいう午後、私は好きよ。", "I didn't reach a single one. But next time my umbrella tears, I'll know where to start. I rather liked that afternoon.")))
        };
    }
}
