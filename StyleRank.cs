namespace Rabbitism.TokenMayCry;

/// <summary>
/// Stylish-action style letter grades, from "Dismal" all the way up to "Smokin' Sexy Style".
/// </summary>
public enum StyleRank
{
    D = 0,
    C = 1,
    B = 2,
    A = 3,
    S = 4,
    SS = 5,
    SSS = 6
}

public static class StyleRanks
{
    /// <summary>Minimum score required to enter C, B, A, S, SS and SSS respectively.</summary>
    public static readonly int[] Thresholds = [65, 130, 200, 275, 350, 425];

    /// <summary>Score that corresponds to a completely full style meter.</summary>
    public const double MeterMax = 450.0;

    public static StyleRank FromScore(int score)
    {
        if (score < Thresholds[0]) return StyleRank.D;
        if (score < Thresholds[1]) return StyleRank.C;
        if (score < Thresholds[2]) return StyleRank.B;
        if (score < Thresholds[3]) return StyleRank.A;
        if (score < Thresholds[4]) return StyleRank.S;
        if (score < Thresholds[5]) return StyleRank.SS;
        return StyleRank.SSS;
    }

    public static string Key(StyleRank rank) => rank switch
    {
        StyleRank.SS => "SS",
        StyleRank.SSS => "SSS",
        _ => rank.ToString()
    };

    public static string TitleZh(StyleRank rank) => rank switch
    {
        StyleRank.D => "惨淡收场",
        StyleRank.C => "敷衍了事",
        StyleRank.B => "有点东西",
        StyleRank.A => "天启连击",
        StyleRank.S => "狂野终结",
        StyleRank.SS => "病态操作",
        _ => "燃尽全场"
    };

    public static string TitleEn(StyleRank rank) => rank switch
    {
        StyleRank.D => "DISMAL",
        StyleRank.C => "CRUEL",
        StyleRank.B => "BADASS",
        StyleRank.A => "APOCALYPTIC",
        StyleRank.S => "SAVAGE!",
        StyleRank.SS => "SICK SKILLS!!",
        _ => "SMOKIN' SEXY STYLE!!!"
    };

    public static string PickTaunt(StyleRank rank)
    {
        string[] pool = rank switch
        {
            StyleRank.D =>
            [
                "这轮输出，连苍蝇都没打动。",
                "token 是烧了，但燃点有点低。",
                "下次记得先拔剑，再按发送。"
            ],
            StyleRank.C =>
            [
                "勉强算出手了，可惜毫无观赏性。",
                "伤害有，但不多；风格有，但没看见。",
                "这一轮像是热身运动。"
            ],
            StyleRank.B =>
            [
                "有点东西，但还藏着掖着。",
                "稳扎稳打，至少没被空气绊倒。",
                "不错的一刀，观众开始抬头了。"
            ],
            StyleRank.A =>
            [
                "漂亮的连段，屏幕都跟着震了一下。",
                "节奏在线，这一轮打得有模有样。",
                "恶魔皱了皱眉：这家伙有点难缠。"
            ],
            StyleRank.S =>
            [
                "狂野！这一轮直接杀疯了！",
                "键盘在冒烟，恶魔在后退。",
                "S 级演出，观众席已经站起来了！"
            ],
            StyleRank.SS =>
            [
                "病态操作！这也能打出来？！",
                "token 在燃烧，敌人也在燃烧。",
                "已经不是战斗了，这是个人表演。"
            ],
            _ =>
            [
                "燃尽全场！这就是传说级的烧钱姿势！",
                "Smokin' Sexy Style！！！账单？下轮再说！",
                "SSS！恶魔已提交投降申请。"
            ]
        };

        return pool[Random.Shared.Next(pool.Length)];
    }
}