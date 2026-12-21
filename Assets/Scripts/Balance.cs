using UnityEngine;

/// <summary>怪物兵种。</summary>
public enum MonsterKind { Shield = 0, Archer = 1, Mage = 2, Swordsman = 3, Healer = 4 }

/// <summary>勇者兵种，第 10 波另有 Boss。</summary>
public enum HeroKind { Shield = 0, Archer = 1, Mage = 2, Swordsman = 3, Boss = 4 }

/// <summary>
/// 兵种数值表。等级成长、名字、颜色都集中在这里，调平衡只改这一处。
/// </summary>
public static class Balance
{
    public const int MaxMonsterLevel = 5;

    public static readonly string[] MonsterNames =
    {
        "盾兵奶龙", "弓兵奶龙", "法师奶龙", "剑士奶龙", "治疗奶"
    };

    public static readonly Color[] MonsterColors =
    {
        new Color(0.45f, 0.62f, 0.95f),   // 盾兵：蓝
        new Color(0.55f, 0.85f, 0.45f),   // 弓兵：绿
        new Color(0.72f, 0.45f, 0.95f),   // 法师：紫
        new Color(0.95f, 0.55f, 0.35f),   // 剑士：橙
        new Color(0.45f, 0.95f, 0.85f),   // 治疗：青
    };

    public static string MonsterName(MonsterKind k) => MonsterNames[(int)k];

    public static float MonsterBaseHp(MonsterKind k)
    {
        switch (k)
        {
            case MonsterKind.Shield: return 70f;
            case MonsterKind.Archer: return 22f;
            case MonsterKind.Mage: return 20f;
            case MonsterKind.Swordsman: return 34f;
            case MonsterKind.Healer: return 24f;
        }
        return 25f;
    }

    public static float MonsterBaseDamage(MonsterKind k)
    {
        switch (k)
        {
            case MonsterKind.Shield: return 5f;
            case MonsterKind.Archer: return 6f;
            case MonsterKind.Mage: return 8f;
            case MonsterKind.Swordsman: return 10f;
            case MonsterKind.Healer: return 0f;
        }
        return 7.5f;
    }

    public static float MonsterRange(MonsterKind k)
    {
        switch (k)
        {
            case MonsterKind.Shield: return 2.6f;
            case MonsterKind.Archer: return 6.5f;
            case MonsterKind.Mage: return 4.2f;
            case MonsterKind.Swordsman: return 2.4f;
            case MonsterKind.Healer: return 4f;
        }
        return 4f;
    }

    public static float MonsterInterval(MonsterKind k)
    {
        switch (k)
        {
            case MonsterKind.Shield: return 1.2f;
            case MonsterKind.Archer: return 0.9f;
            case MonsterKind.Mage: return 1.2f;
            case MonsterKind.Swordsman: return 0.7f;
            case MonsterKind.Healer: return 3f;
        }
        return 0.8f;
    }

    public static float MonsterHpAtLevel(MonsterKind k, int level)
        => MonsterBaseHp(k) * (1f + 0.6f * Mathf.Max(0, level - 1));

    public static float MonsterDamageAtLevel(MonsterKind k, int level)
        => MonsterBaseDamage(k) * (1f + 0.35f * Mathf.Max(0, level - 1));

    public static float HealAmount(int level)
        => 12f * (1f + 0.35f * Mathf.Max(0, level - 1));

    // ---------------------------------------------------------- 勇者

    public static string HeroName(HeroKind k)
    {
        switch (k)
        {
            case HeroKind.Shield: return "盾兵·咕咕嘎嘎";
            case HeroKind.Archer: return "弓兵·牛来";
            case HeroKind.Mage: return "法师·牛来";
            case HeroKind.Swordsman: return "剑士·咕咕嘎嘎";
            case HeroKind.Boss: return "刀盾狗";
        }
        return "勇者";
    }

    public static float HeroHpMul(HeroKind k)
    {
        switch (k)
        {
            case HeroKind.Shield: return 1.6f;
            case HeroKind.Archer: return 0.75f;
            case HeroKind.Mage: return 0.9f;
            case HeroKind.Swordsman: return 1f;
            case HeroKind.Boss: return 9f;
        }
        return 1f;
    }

    public static float HeroDamage(HeroKind k)
    {
        switch (k)
        {
            case HeroKind.Shield: return 5f;
            case HeroKind.Archer: return 6f;
            case HeroKind.Mage: return 8f;
            case HeroKind.Swordsman: return 8f;
            case HeroKind.Boss: return 18f;
        }
        return 6f;
    }

    public static float HeroRange(HeroKind k)
    {
        switch (k)
        {
            case HeroKind.Shield: return 1.9f;
            case HeroKind.Archer: return 6f;
            case HeroKind.Mage: return 3.7f;      // 比怪物法师 4.2 小一点
            case HeroKind.Swordsman: return 1.8f; // 比怪物剑士 2.4 小一点
            case HeroKind.Boss: return 2.4f;
        }
        return 1.9f;
    }

    public static float HeroInterval(HeroKind k)
    {
        switch (k)
        {
            case HeroKind.Shield: return 1.2f;
            case HeroKind.Archer: return 1f;
            case HeroKind.Mage: return 1.2f;
            case HeroKind.Swordsman: return 0.8f;
            case HeroKind.Boss: return 1f;
        }
        return 0.85f;
    }

    public static float HeroSpeedMul(HeroKind k)
    {
        switch (k)
        {
            case HeroKind.Shield: return 0.85f;
            case HeroKind.Archer: return 1f;
            case HeroKind.Mage: return 0.95f;
            case HeroKind.Swordsman: return 1.15f;
            case HeroKind.Boss: return 0.7f;
        }
        return 1f;
    }

    public static readonly Color[] HeroColors =
    {
        new Color(0.95f, 0.45f, 0.35f),   // 盾兵
        new Color(0.98f, 0.72f, 0.35f),   // 弓兵
        new Color(0.92f, 0.45f, 0.85f),   // 法师
        new Color(0.95f, 0.35f, 0.30f),   // 剑士
        new Color(0.55f, 0.15f, 0.15f),   // Boss
    };

    public static Color HeroColor(HeroKind k) => HeroColors[(int)k];

    /// <summary>模型/图片文件名用的英文 key。</summary>
    public static string MonsterKey(MonsterKind k)
    {
        switch (k)
        {
            case MonsterKind.Shield: return "shield";
            case MonsterKind.Archer: return "archer";
            case MonsterKind.Mage: return "mage";
            case MonsterKind.Swordsman: return "swordsman";
            case MonsterKind.Healer: return "healer";
        }
        return "swordsman";
    }

    public static string HeroKey(HeroKind k)
    {
        switch (k)
        {
            case HeroKind.Shield: return "shield";
            case HeroKind.Archer: return "archer";
            case HeroKind.Mage: return "mage";
            case HeroKind.Swordsman: return "swordsman";
            case HeroKind.Boss: return "boss";
        }
        return "swordsman";
    }
}
