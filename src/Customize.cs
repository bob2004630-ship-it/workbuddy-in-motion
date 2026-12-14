// ============================================================================
//  ★ 想改内容？只改这一个文件就够了 ★
//
//  本文件里有三段：
//      Texts    —— 名字与全部中英文文案
//      Palette  —— 品牌配色
//      Rhythm   —— 关键节奏（秒）
//
//  改完运行： powershell -ExecutionPolicy Bypass -File build.ps1
//  会重新生成 dist\WorkBuddyLauncher.exe
//
//  写作约定（画面调性的关键）：
//   1. 文字里不要出现逗号 句号 感叹号，靠空格与留白制造呼吸感
//   2. 中文词组之间用两个半角空格，例如 "今天的工作  我们一起完成"
//   3. 英文副句用全大写短句，字母间距由程序自动加
// ============================================================================

namespace WorkBuddy.InMotion
{
    // ========================================================================
    //  1. 名字与文案
    // ========================================================================
    internal static class Texts
    {
        // ---- 你的名字 ------------------------------------------------------
        public const string OwnerName      = "康";     // 中文名（出现在问候语里）
        public const string OwnerNameLatin = "Kang";   // 英文名（首屏 "Hey ___"）

        // ---- 第一幕 · 初见 -------------------------------------------------
        public const string HeyFormat    = "Hey {0}";        // {0} = OwnerNameLatin
        public const string Act1Subtitle = "你的工作搭子来啦";

        // ---- 第二幕 · 并肩 -------------------------------------------------
        // 按系统时间自动选一句，后面自动接两个空格 + OwnerName
        public const string GreetingNight     = "夜深了";   // 00:00 - 05:00
        public const string GreetingMorning   = "早上好";   // 05:00 - 11:00
        public const string GreetingNoon      = "中午好";   // 11:00 - 14:00
        public const string GreetingAfternoon = "下午好";   // 14:00 - 18:00
        public const string GreetingEvening   = "晚上好";   // 18:00 - 24:00

        // 白天随机陪伴句
        public static readonly string[] DayLines = new string[]
        {
            "今天的工作  我们一起完成",
            "新的一天  我们并肩",
            "你有想法  我有办法",
            "把繁琐交给我  把时间留给你",
            "今天也值得期待"
        };

        // 深夜优先文案（22:00 之后 或 05:00 之前）
        public static readonly string[] NightLines = new string[]
        {
            "夜深了  有我陪你",
            "世界渐静  我们一起收尾",
            "安静的夜里  我还在"
        };

        // ---- 第三幕 · 行动（文档 → 图表 → 对勾）----------------------------
        public const string Act3Caption   = "从想法  到成果";
        public const string Act3CaptionEn = "THINK  PLAN  DELIVER";

        // ---- 第四幕 · 就绪（Logo 下方结语）---------------------------------
        public const string Act4Brand   = "你负责热爱  我帮你实现";
        public const string Act4BrandEn = "BETTER TOGETHER";
    }

    // ========================================================================
    //  2. 品牌配色（十六进制）
    // ========================================================================
    internal static class Palette
    {
        // 纸白画布：中心 → 中间 → 边缘
        public const string PaperCenter = "#FFFFFF";
        public const string PaperMid    = "#FCFEFD";
        public const string PaperEdge   = "#F3F8F6";

        // 正文与辅助文字（深墨绿系，别用纯黑）
        public const string Ink   = "#202825";
        public const string Muted = "#5E6F69";
        public const string Faint = "#8B9C95";

        // 品牌青绿：主标题渐变 + 笔迹 + 图标
        public const string Teal    = "#0BC4AA";
        public const string Emerald = "#00C58E";
        public const string Leaf    = "#80D76D";
        public const string Mint    = "#DEF6EF";

        // Logo 圆角方块底色（官方自上而下渐变）
        public const string LogoTop    = "#0EC7A8";
        public const string LogoMid    = "#00C894";
        public const string LogoBottom = "#00C885";
    }

    // ========================================================================
    //  3. 关键节奏（单位：秒）
    //     更细的四幕分镜在 WorkBuddyLauncher.cs 的 Scene.Update() 里，
    //     每一幕都有 "==== ACT x ====" 注释分隔，按需微调那里的数字
    // ========================================================================
    internal static class Rhythm
    {
        public const double LaunchAt         = 5.40;  // 动画播到这里时错峰拉起 WorkBuddy
        public const double MinHold          = 8.05;  // 客户端还没就绪时，最后一幕至少停留到这里
        public const double AlreadyReadyHold = 6.60;  // 客户端本来就在跑，提早收尾（不用干等）
        public const double PreviewHold      = 8.70;  // --preview 模式的收尾时间
        public const double MaxWait          = 25.00; // 最长等待，超时也正常退出（绝不白屏困住）
    }
}
