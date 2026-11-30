namespace Prototype.SandIce
{
    /// <summary>All of the prototype's text in one place.</summary>
    public static class Story
    {
        public const string SandName = "小沙";
        public const string IceName = "小冰";
        public const string FriendName = "老沙";

        public const string ChapterSand = "Chapter 1  ·  小沙";
        public const string ChapterIce = "Chapter 2  ·  小冰";

        // ------------------------------------------------------------ level 1
        public const string HintMove = "A / D  Move    ·    E  Interact";
        public const string PromptRead = "E  -  Read the letter";
        /// <summary>Shown at 50% on the blank sheet until the player starts typing.</summary>
        public const string TypePlaceholder = "Type your letter here...";
        public const string PromptWrite = "E  -  Write a reply";
        public const string HintGiveBird = "Give the letter to the bird.";
        public const string PromptGiveBird = "E  -  Give the letter to the bird";
        public const string HintNotYet = "You haven't written back yet.";
        public const string HintDepart = "Head right  →";
        /// <summary>What the bird says before it flies off with the letter.</summary>
        public const string FriendGoodbye = "要出远门啊？路上小心，别走太久。";
        public const string HintSnow = "The snow is cold... every few steps, some of your sand falls away.";
        public const string HintHole = "The hole is full of freezing water. You can't get across.";
        public const string PromptHole = "Hold E  -  Pour sand into the hole";
        public const string HintGate = "The gate is too heavy to push. That pan beside it...";
        public const string PromptPan = "Hold E  -  Pour sand into the pan";
        public const string SandLast = "就快到了……";

        public const string IceLetter =
            "小沙：\n\n" +
            "今天冰原上又下雪了，雪花落在窗台上，一片都没有化。\n" +
            "我常常想，你的海是什么颜色的？\n" +
            "听说海边的沙子被太阳晒过，是暖的。真想摸一摸。\n\n" +
            "　　　　　　　　　　　　　　　　　　—— 小冰";

        public const string SandLetter =
            "小冰：\n\n" +
            "你的信我又读了好几遍。\n" +
            "这一次，我不想只在信里说了。\n" +
            "我决定去看你。\n" +
            "等小鸟落到你窗前的时候，我大概已经在路上了。\n\n" +
            "　　　　　　　　　　　　　　　　　　—— 小沙";

        // ------------------------------------------------------------ level 2
        public const string PromptReadIce = "E  -  Read the letter";
        public const string HintBirdCame = "The bird brought a letter.";
        public const string DaysPassed = "很多天过去了。\n\n小沙一直没有来。";
        public const string HintSearch = "←  Head left";
        public const string PromptPickUp = "E  -  Pick it up";
        public static string FoundCount(int found, int total) => $"Found  {found} / {total}";
        public const string IceSeesSand = "雪地里……怎么会有沙子？";
        public const string IceAtGate = "门被吊起来了。盘子里……也是沙子。";
        public const string IceAtHole = "这里原本是个冰窟窿……被沙子填平了。";
        public const string IceOnSlope = "沙子一路往下，一直延伸到海边。";
        public const string IceAtBeach = "这里就是小沙住的海边吗？";
        public const string PromptTalk = "E  -  Talk";

        public static readonly (string who, string line)[] Truth =
        {
            (FriendName, "你是……小冰吧？我在他的信里见过你画的自己。"),
            (IceName, "小沙呢？他说要来找我。"),
            (FriendName, "他几天前就出发了，带着给你的信。"),
            (FriendName, "我们沙子做的身体，离开了沙滩就会一点点散掉。每走一段路，就少一点。"),
            (FriendName, "我劝过他。他说，只要走得够快就好了。"),
            (IceName, "……"),
            (FriendName, "你一路上看到的那些沙子……"),
            (FriendName, "就是他。"),
        };

        public const string End = "完";
        public const string Restart = "Press R to restart";
    }
}
