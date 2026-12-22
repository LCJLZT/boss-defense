using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 隐藏彩蛋：卡牌对决。
/// 奶龙魔王（玩家）对决刀盾狗勇士（AI）：抽牌、出牌、回合制。
/// 无论胜负，结束后回到游戏开始画面。
/// </summary>
public class BossDuel : MonoBehaviour
{
    public static BossDuel I;
    public static bool InDuel => I != null && I.running;

    static bool triggered;
    public static bool CanStart => !triggered;

    HeroEnemy bossHero;
    bool running;
    bool ended;
    bool finished;
    bool victory;

    enum Phase { PlayerTurn, EnemyTurn, Ended }
    Phase phase;

    class CardDef
    {
        public string name;
        public string desc;
        public int cost;
        public int dmg;
        public int hits = 1;
        public int heal;
        public int shield;
        public int burn;
        public int vuln;
        public int stun;
        public int strength;
        public int draw;
        public int energy;
        public int weak;
        public int art;
        public bool selfCast;
        public int id;
    }

    class Side
    {
        public string name;
        public int hp, maxHp;
        public int shield;
        public int energy, maxEnergy = 3;
        public int burn, vuln, stun, weak;
        public int strength, strengthTurns;
        public float hitFlash;
        public List<CardDef> deck = new List<CardDef>();
        public List<CardDef> hand = new List<CardDef>();
        public List<CardDef> discard = new List<CardDef>();
    }

    Side me, foe;
    int turn = 1;

    static List<CardDef> playerCards;
    static List<CardDef> enemyCards;

    // ---------- 表现 ----------
    float shake;
    float bannerTime;
    string bannerText = "";
    float popTime;
    CardDef popCard;
    float enemyPopTime;
    CardDef enemyPopCard;
    float endTimer;
    bool introDone;

    class FxItem
    {
        public Texture2D tex;
        public float x, y;
        public float x0, y0, x1, y1;
        public float t, dur;
        public float size;
        public float spin, angle;
        public bool projectile;
    }
    readonly List<FxItem> effects = new List<FxItem>();

    struct FloatMsg
    {
        public string text;
        public float x, y, life, size;
        public Color color;
    }
    readonly List<FloatMsg> floats = new List<FloatMsg>();

    // ---------- 资源 ----------
    Texture2D bgTex, naiTex, dogTex, costTex, cardFrameTex;
    Texture2D[] icons;
    Texture2D[] fxTex;
    Texture2D nameMeTex, nameFoeTex, btnEndTex;
    Texture2D[] cardTxt;
    GUIStyle panelStyle, cardStyle, buttonStyle, barBgStyle, barFillStyle;
    GUIStyle nameStyle, smallStyle, bigBannerStyle, floatStyle;
    GUIStyle cardNameStyle, cardDescStyle, costNumStyle, barTextStyle, btnTextStyle, statusStyle, energyStyle;
    GUIStyle turnStyle, hintStyle;
    Font uiFont;
    Font animeFont;
    Font titleFont;
    Font bodyFont;
    float lastK = -1f;
    float gk = 1f, gox, goy;

    // ---------- 入口 ----------

    public static bool Begin(HeroEnemy boss)
    {
        if (triggered) return false;
        triggered = true;

        var go = new GameObject("BossDuel");
        I = go.AddComponent<BossDuel>();
        I.bossHero = boss;
        I.running = true;
        I.SetupBattle();
        return true;
    }

    void OnDestroy()
    {
        if (I == this)
        {
            I = null;
            triggered = false;
        }
    }

    void SetupBattle()
    {
        EnsureCards();

        me = new Side { name = "奶龙魔王", maxHp = 260, hp = 260, maxEnergy = 3 };
        foe = new Side { name = "刀盾狗勇士", maxHp = 260, hp = 260, maxEnergy = 3 };

        for (int i = 0; i < 4; i++) me.deck.Add(playerCards[0]);   // 龙爪斩
        for (int i = 0; i < 2; i++) me.deck.Add(playerCards[1]);   // 龙息
        for (int i = 0; i < 2; i++) me.deck.Add(playerCards[2]);   // 龙卷风
        for (int i = 0; i < 2; i++) me.deck.Add(playerCards[3]);   // 咆哮
        for (int i = 0; i < 2; i++) me.deck.Add(playerCards[4]);   // 龙鳞护体
        for (int i = 0; i < 2; i++) me.deck.Add(playerCards[5]);   // 奶龙冲撞
        for (int i = 0; i < 2; i++) me.deck.Add(playerCards[6]);   // 龙尾扫击
        for (int i = 0; i < 2; i++) me.deck.Add(playerCards[7]);   // 龙鳞反击
        me.deck.Add(playerCards[8]);                              // 龙威震荡
        me.deck.Add(playerCards[9]);                              // 龙之吐纳

        for (int i = 0; i < 2; i++) foe.deck.Add(enemyCards[0]);   // 盾击
        for (int i = 0; i < 3; i++) foe.deck.Add(enemyCards[1]);   // 飞盾
        for (int i = 0; i < 2; i++) foe.deck.Add(enemyCards[2]);   // 连斩
        for (int i = 0; i < 2; i++) foe.deck.Add(enemyCards[3]);   // 战吼
        for (int i = 0; i < 2; i++) foe.deck.Add(enemyCards[4]);   // 举盾
        for (int i = 0; i < 3; i++) foe.deck.Add(enemyCards[5]);   // 恶犬扑咬
        for (int i = 0; i < 2; i++) foe.deck.Add(enemyCards[6]);   // 盾墙
        for (int i = 0; i < 2; i++) foe.deck.Add(enemyCards[7]);   // 威吓

        Shuffle(me.deck);
        Shuffle(foe.deck);
        Draw(me, 5);
        Draw(foe, 5);

        turn = 1;
        phase = Phase.PlayerTurn;
        me.energy = me.maxEnergy;
        bannerText = "准备中…";
        bannerTime = 1.6f;

        if (GameManager.I != null) GameManager.I.EnterDuel();

        Fx.Play(SfxId.WaveStart);
        introDone = false;
        StartCoroutine(IntroRoutine());
    }

    IEnumerator IntroRoutine()
    {
        // 开局：先奶龙（整段录音），再刀盾狗“我的刀盾”
        Fx.Play(SfxId.NailongSay);
        yield return new WaitForSeconds(14.1f);

        Fx.Play(SfxId.DogSay);
        yield return new WaitForSeconds(2.9f);

        introDone = true;
        bannerText = "你的回合";
        bannerTime = 1.0f;
    }

    static void EnsureCards()
    {
        if (playerCards != null) return;

        playerCards = new List<CardDef>();
        const string H = "<color=#B33A0A>";
        const string E = "</color>";

        playerCards.Add(new CardDef { name = "龙爪斩", desc = "造成 " + H + "30" + E + " 点伤害。\n敌人破防时 " + H + "×1.5" + E + "。", cost = 1, dmg = 30, art = 0 });
        playerCards.Add(new CardDef { name = "龙息", desc = "造成 " + H + "45" + E + " 点伤害，\n施加 " + H + "2" + E + " 层燃烧。", cost = 2, dmg = 45, burn = 2, art = 1 });
        playerCards.Add(new CardDef { name = "龙卷风", desc = "造成 " + H + "35" + E + " 点伤害，\n敌人破防 " + H + "2" + E + " 回合。", cost = 2, dmg = 35, vuln = 2, art = 2 });
        playerCards.Add(new CardDef { name = "咆哮", desc = "回复 " + H + "45" + E + " 生命，\n眩晕敌人 " + H + "1" + E + " 回合。", cost = 2, heal = 45, stun = 1, selfCast = true, art = 3 });
        playerCards.Add(new CardDef { name = "龙鳞护体", desc = "获得 " + H + "35" + E + " 点护盾。", cost = 1, shield = 35, selfCast = true, art = 4 });
        playerCards.Add(new CardDef { name = "奶龙冲撞", desc = "造成 " + H + "18" + E + " 点伤害。", cost = 1, dmg = 18, art = 0 });
        playerCards.Add(new CardDef { name = "龙尾扫击", desc = "造成 " + H + "14" + E + " 点伤害，\n抽 " + H + "1" + E + " 张牌。", cost = 1, dmg = 14, draw = 1, art = 2 });
        playerCards.Add(new CardDef { name = "龙鳞反击", desc = "获得 " + H + "18" + E + " 点护盾，\n抽 " + H + "1" + E + " 张牌。", cost = 1, shield = 18, draw = 1, selfCast = true, art = 4 });
        playerCards.Add(new CardDef { name = "龙威震荡", desc = "造成 " + H + "22" + E + " 点伤害，\n敌人虚弱 " + H + "2" + E + " 回合。", cost = 2, dmg = 22, weak = 2, art = 3 });
        playerCards.Add(new CardDef { name = "龙之吐纳", desc = "获得 " + H + "1" + E + " 点能量，\n抽 " + H + "1" + E + " 张牌。", cost = 0, energy = 1, draw = 1, selfCast = true, art = 3 });

        enemyCards = new List<CardDef>();
        enemyCards.Add(new CardDef { name = "盾击", desc = "造成 " + H + "26" + E + " 点伤害，\n眩晕敌人 " + H + "1" + E + " 回合。", cost = 2, dmg = 26, stun = 1, art = 4 });
        enemyCards.Add(new CardDef { name = "飞盾", desc = "造成 " + H + "28" + E + " 点伤害。", cost = 1, dmg = 28, art = 4 });
        enemyCards.Add(new CardDef { name = "连斩", desc = "造成 " + H + "2" + E + " 次 " + H + "18" + E + " 点伤害。", cost = 2, dmg = 18, hits = 2, art = 0 });
        enemyCards.Add(new CardDef { name = "战吼", desc = "回复 " + H + "40" + E + " 生命，\n" + H + "2" + E + " 回合内伤害 " + H + "+8" + E + "。", cost = 1, heal = 40, strength = 8, selfCast = true, art = 3 });
        enemyCards.Add(new CardDef { name = "举盾", desc = "获得 " + H + "30" + E + " 点护盾。", cost = 1, shield = 30, selfCast = true, art = 4 });
        enemyCards.Add(new CardDef { name = "恶犬扑咬", desc = "造成 " + H + "22" + E + " 点伤害。", cost = 1, dmg = 22, art = 0 });
        enemyCards.Add(new CardDef { name = "盾墙", desc = "获得 " + H + "22" + E + " 点护盾，\n抽 " + H + "1" + E + " 张牌。", cost = 1, shield = 22, draw = 1, selfCast = true, art = 4 });
        enemyCards.Add(new CardDef { name = "威吓", desc = "使敌人虚弱 " + H + "2" + E + " 回合。", cost = 1, weak = 2, art = 3 });

        for (int i = 0; i < playerCards.Count; i++) playerCards[i].id = i;
        for (int i = 0; i < enemyCards.Count; i++) enemyCards[i].id = playerCards.Count + i;
    }

    // ---------- 规则 ----------

    static void Shuffle(List<CardDef> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            CardDef tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    static void Draw(Side s, int n)
    {
        for (int i = 0; i < n; i++)
        {
            if (s.deck.Count == 0)
            {
                if (s.discard.Count == 0) break;
                s.deck.AddRange(s.discard);
                s.discard.Clear();
                Shuffle(s.deck);
            }
            if (s.hand.Count >= 8) break;
            s.hand.Add(s.deck[0]);
            s.deck.RemoveAt(0);
        }
    }

    void Hit(Side target, int dmg)
    {
        if (dmg <= 0) return;
        int absorbed = Mathf.Min(target.shield, dmg);
        target.shield -= absorbed;
        int real = dmg - absorbed;
        target.hp = Mathf.Max(0, target.hp - real);
        target.hitFlash = 0.3f;
        if (absorbed > 0 && real == 0)
            AddFloat("格挡", target == me ? 230f : 1320f, 250f, new Color(0.7f, 0.85f, 1f), 28f);
    }

    void AddFloat(string text, float x, float y, Color color, float size)
    {
        FloatMsg f = new FloatMsg();
        f.text = text;
        f.x = x;
        f.y = y;
        f.life = 0.95f;
        f.size = size;
        f.color = color;
        floats.Add(f);
    }

    void SpawnProjectile(int art, float fromX, float fromY, float toX, float toY)
    {
        if (fxTex == null) return;
        Texture2D tex = (art >= 0 && art < 5) ? fxTex[art] : fxTex[0];
        if (tex == null) return;

        FxItem f = new FxItem();
        f.tex = tex;
        f.projectile = true;
        f.x0 = fromX; f.y0 = fromY;
        f.x1 = toX; f.y1 = toY;
        f.x = fromX; f.y = fromY;
        f.dur = art == 1 ? 0.34f : (art == 2 ? 0.42f : 0.24f);
        f.size = art == 0 ? 270f : 220f;
        f.spin = art == 2 ? 420f : (art == 1 ? 90f : 0f);
        effects.Add(f);
    }

    void SpawnBurst(int fxIndex, float x, float y, float size)
    {
        if (fxTex == null || fxIndex < 0 || fxIndex >= fxTex.Length) return;
        Texture2D tex = fxTex[fxIndex];
        if (tex == null) return;

        FxItem f = new FxItem();
        f.tex = tex;
        f.x = x; f.y = y;
        f.dur = 0.45f;
        f.size = size;
        f.spin = fxIndex == 3 ? 120f : 0f;
        effects.Add(f);
    }

    void DrawEffects()
    {
        for (int i = 0; i < effects.Count; i++)
        {
            FxItem f = effects[i];
            if (f.tex == null) continue;

            float k01 = Mathf.Clamp01(f.t / f.dur);
            float alpha = f.projectile ? 1f : 1f - k01;
            float size = f.size * (f.projectile ? 1f : 0.65f + 0.85f * k01);

            Rect r = V(f.x - size * 0.5f, f.y - size * 0.5f, size, size);

            Matrix4x4 oldM = GUI.matrix;
            if (Mathf.Abs(f.angle) > 0.01f)
                GUIUtility.RotateAroundPivot(f.angle, new Vector2(r.center.x, r.center.y));

            Color oldC = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(r, f.tex, ScaleMode.ScaleToFit, true);
            GUI.color = oldC;
            GUI.matrix = oldM;
        }
    }

    void Resolve(CardDef c, Side src, Side dst, bool fromPlayer)
    {
        float tx = fromPlayer ? 1320f : 230f;
        float ty = 300f;

        if (fromPlayer)
        {
            if (c.selfCast)
            {
                int fi = c.heal > 0 ? 6 : (c.shield > 0 ? 4 : 3);
                SpawnBurst(fi, 236f, 330f, 260f);
            }
            else
            {
                SpawnProjectile(c.art, 292f, 340f, 1316f, 330f);
            }
        }
        else
        {
            if (c.selfCast)
            {
                int fi = c.heal > 0 ? 6 : (c.shield > 0 ? 4 : 3);
                SpawnBurst(fi, 1364f, 330f, 260f);
            }
            else
            {
                SpawnProjectile(c.art, 1308f, 340f, 284f, 330f);
            }
        }

        if (c.dmg > 0 && !c.selfCast)
        {
            int hits = Mathf.Max(1, c.hits);
            for (int i = 0; i < hits; i++)
            {
                int dmg = c.dmg;
                if (src.strengthTurns > 0) dmg += src.strength;
                if (src.weak > 0) dmg = Mathf.RoundToInt(dmg * 0.75f);
                if (dst.vuln > 0) dmg = Mathf.RoundToInt(dmg * 1.5f);
                Hit(dst, dmg);
                AddFloat("-" + dmg, tx + (i - (hits - 1) * 0.5f) * 52f, ty, new Color(1f, 0.86f, 0.3f), 42f);
            }
            shake = Mathf.Max(shake, 0.24f);
        }

        if (c.heal > 0)
        {
            src.hp = Mathf.Min(src.maxHp, src.hp + c.heal);
            AddFloat("+" + c.heal, fromPlayer ? 230f : 1320f, ty, new Color(0.5f, 1f, 0.6f), 34f);
        }

        if (c.shield > 0)
        {
            src.shield += c.shield;
            AddFloat("护盾 +" + c.shield, fromPlayer ? 230f : 1320f, ty, new Color(0.6f, 0.86f, 1f), 30f);
        }

        if (c.burn > 0)
        {
            dst.burn += c.burn;
            AddFloat("燃烧 +" + c.burn, tx, ty - 54f, new Color(1f, 0.55f, 0.2f), 28f);
        }

        if (c.vuln > 0)
        {
            dst.vuln = Mathf.Max(dst.vuln, c.vuln);
            AddFloat("破防 " + dst.vuln, tx, ty - 54f, new Color(1f, 0.45f, 0.45f), 28f);
        }

        if (c.stun > 0)
        {
            dst.stun = Mathf.Max(dst.stun, c.stun);
            AddFloat("眩晕!", tx, ty - 54f, new Color(1f, 0.95f, 0.6f), 30f);
        }

        if (c.strength > 0)
        {
            src.strength = c.strength;
            src.strengthTurns = 2;
            AddFloat("攻击 +" + c.strength, fromPlayer ? 230f : 1320f, ty, new Color(1f, 0.72f, 0.42f), 28f);
        }

        if (c.weak > 0)
        {
            dst.weak = Mathf.Max(dst.weak, c.weak);
            AddFloat("虚弱 " + dst.weak, tx, ty - 54f, new Color(0.72f, 0.62f, 1f), 28f);
        }

        if (c.draw > 0)
        {
            Draw(src, c.draw);
            AddFloat("抽 " + c.draw + " 张", fromPlayer ? 230f : 1320f, ty + 56f, new Color(0.75f, 0.9f, 1f), 26f);
        }

        if (c.energy > 0)
        {
            src.energy += c.energy;
            AddFloat("能量 +" + c.energy, fromPlayer ? 230f : 1320f, ty + 56f, new Color(1f, 0.9f, 0.4f), 28f);
        }
    }

    void TryPlayCard(int idx)
    {
        if (!introDone || phase != Phase.PlayerTurn || ended) return;
        if (idx < 0 || idx >= me.hand.Count) return;

        CardDef c = me.hand[idx];
        if (c.cost > me.energy)
        {
            AddFloat("能量不足", 800f, 560f, new Color(1f, 0.85f, 0.4f), 28f);
            return;
        }

        me.energy -= c.cost;
        me.hand.RemoveAt(idx);
        me.discard.Add(c);

        popCard = c;
        popTime = 0.8f;

        Fx.Play(PlayerSfx(c));

        Resolve(c, me, foe, true);

        if (foe.hp <= 0) EndBattle(true);
    }

    static SfxId PlayerSfx(CardDef c)
    {
        if (c.art == 1) return SfxId.DuelFire;
        if (c.art == 2) return SfxId.DuelWind;
        if (c.art == 3) return SfxId.DuelRoar;
        if (c.art == 4) return SfxId.DuelShield;
        return SfxId.DuelSlash;
    }

    static SfxId EnemySfx(CardDef c)
    {
        if (c.art == 4) return SfxId.DuelShield;
        if (c.art == 3) return SfxId.DuelTaunt;
        if (c.hits > 1) return SfxId.DuelCombo;
        return SfxId.DuelSlash;
    }

    void EndPlayerTurn()
    {
        if (!introDone || phase != Phase.PlayerTurn || ended) return;

        me.discard.AddRange(me.hand);
        me.hand.Clear();

        if (me.vuln > 0) me.vuln--;
        if (me.weak > 0) me.weak--;
        if (me.strengthTurns > 0)
        {
            me.strengthTurns--;
            if (me.strengthTurns == 0) me.strength = 0;
        }

        StartCoroutine(EnemyTurnRoutine());
    }

    IEnumerator EnemyTurnRoutine()
    {
        phase = Phase.EnemyTurn;
        bannerText = "刀盾狗的回合";
        bannerTime = 1.0f;
        yield return new WaitForSeconds(0.8f);

        if (foe.burn > 0 && !ended)
        {
            int bd = foe.burn * 7;
            AddFloat("燃烧 -" + bd, 1320f, 300f, new Color(1f, 0.55f, 0.2f), 30f);
            Hit(foe, bd);
            foe.burn--;
            Fx.Play(SfxId.DuelFire);
            yield return new WaitForSeconds(0.5f);
            if (foe.hp <= 0) { EndBattle(true); yield break; }
        }

        if (foe.stun > 0)
        {
            foe.stun--;
            AddFloat("眩晕!", 1320f, 250f, new Color(1f, 0.95f, 0.6f), 32f);
            yield return new WaitForSeconds(0.9f);
        }
        else
        {
            foe.energy = foe.maxEnergy;
            Draw(foe, Mathf.Max(0, 5 - foe.hand.Count));

            int guard = 8;
            while (foe.energy > 0 && !ended && guard-- > 0)
            {
                List<CardDef> playable = new List<CardDef>();
                for (int i = 0; i < foe.hand.Count; i++)
                    if (foe.hand[i].cost <= foe.energy) playable.Add(foe.hand[i]);
                if (playable.Count == 0) break;

                CardDef pick = PickEnemyCard(playable);
                foe.energy -= pick.cost;
                foe.hand.Remove(pick);
                foe.discard.Add(pick);

                enemyPopCard = pick;
                enemyPopTime = 0.75f;

                Fx.Play(EnemySfx(pick));

                Resolve(pick, foe, me, false);

                yield return new WaitForSeconds(0.85f);
                if (me.hp <= 0) { EndBattle(false); yield break; }
            }
        }

        yield return new WaitForSeconds(0.35f);
        if (ended) yield break;

        foe.discard.AddRange(foe.hand);
        foe.hand.Clear();

        if (foe.vuln > 0) foe.vuln--;
        if (foe.weak > 0) foe.weak--;
        if (foe.strengthTurns > 0)
        {
            foe.strengthTurns--;
            if (foe.strengthTurns == 0) foe.strength = 0;
        }

        turn++;
        StartPlayerTurn();
    }

    CardDef PickEnemyCard(List<CardDef> playable)
    {
        List<CardDef> heal = new List<CardDef>();
        List<CardDef> guard = new List<CardDef>();
        for (int i = 0; i < playable.Count; i++)
        {
            if (playable[i].heal > 0) heal.Add(playable[i]);
            if (playable[i].shield > 0) guard.Add(playable[i]);
        }

        if (foe.hp < foe.maxHp * 0.4f && heal.Count > 0) return heal[0];
        if (foe.shield == 0 && guard.Count > 0 && Random.value < 0.35f) return guard[0];
        return playable[Random.Range(0, playable.Count)];
    }

    void StartPlayerTurn()
    {
        phase = Phase.PlayerTurn;
        me.energy = me.maxEnergy;
        bannerText = "你的回合";
        bannerTime = 1.0f;

        if (me.burn > 0)
        {
            int bd = me.burn * 7;
            AddFloat("燃烧 -" + bd, 230f, 300f, new Color(1f, 0.55f, 0.2f), 30f);
            Hit(me, bd);
            me.burn--;
            Fx.Play(SfxId.DuelFire);
            if (me.hp <= 0) { EndBattle(false); return; }
        }

        if (me.stun > 0)
        {
            me.stun--;
            bannerText = "奶龙被眩晕，跳过回合！";
            bannerTime = 1.4f;
            me.discard.AddRange(me.hand);
            me.hand.Clear();
            if (me.vuln > 0) me.vuln--;
            if (me.weak > 0) me.weak--;
            if (me.strengthTurns > 0)
            {
                me.strengthTurns--;
                if (me.strengthTurns == 0) me.strength = 0;
            }
            StartCoroutine(StunnedSkipRoutine());
            return;
        }

        Draw(me, Mathf.Max(0, 5 - me.hand.Count));
    }

    IEnumerator StunnedSkipRoutine()
    {
        phase = Phase.EnemyTurn;
        yield return new WaitForSeconds(1.1f);
        if (ended) yield break;
        StartCoroutine(EnemyTurnRoutine());
    }

    void EndBattle(bool win)
    {
        if (ended) return;
        ended = true;
        victory = win;
        phase = Phase.Ended;
        endTimer = 1.7f;
        bannerText = win ? "胜利！" : "战败…";
        bannerTime = 1.7f;

        // 胜利：奶龙只说“我是奶龙”；失败：刀盾狗说“我的刀盾”
        Fx.Play(win ? SfxId.NailongWin : SfxId.DogSay);
        Fx.Play(win ? SfxId.Win : SfxId.Lose);
    }

    // ---------- 更新 ----------

    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (shake > 0f) shake -= dt;
        if (bannerTime > 0f) bannerTime -= dt;
        if (popTime > 0f) popTime -= dt;
        if (enemyPopTime > 0f) enemyPopTime -= dt;

        if (me != null) me.hitFlash = Mathf.Max(0f, me.hitFlash - dt);
        if (foe != null) foe.hitFlash = Mathf.Max(0f, foe.hitFlash - dt);

        for (int i = floats.Count - 1; i >= 0; i--)
        {
            FloatMsg f = floats[i];
            f.life -= dt;
            f.y -= 40f * dt;
            if (f.life <= 0f) floats.RemoveAt(i);
            else floats[i] = f;
        }

        for (int i = effects.Count - 1; i >= 0; i--)
        {
            FxItem f = effects[i];
            f.t += dt;
            f.angle += f.spin * dt;

            if (f.projectile)
            {
                float kk = Mathf.Clamp01(f.t / f.dur);
                f.x = Mathf.Lerp(f.x0, f.x1, kk);
                f.y = Mathf.Lerp(f.y0, f.y1, kk) - Mathf.Sin(kk * Mathf.PI) * 36f;

                if (f.t >= f.dur)
                {
                    SpawnBurst(5, f.x1, f.y1, 240f);
                    effects.RemoveAt(i);
                    continue;
                }
            }
            else if (f.t >= f.dur)
            {
                effects.RemoveAt(i);
                continue;
            }

            effects[i] = f;
        }

        if (ended)
        {
            if (!finished)
            {
                endTimer -= dt;
                if (endTimer <= 0f)
                {
                    finished = true;
                    if (GameManager.I != null) GameManager.I.GoToTitle();
                }
            }
            return;
        }

        if (introDone && phase == Phase.PlayerTurn && me != null)
        {
            for (int i = 0; i < 5 && i < me.hand.Count; i++)
            {
                if (InputCompat.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)))
                    TryPlayCard(i);
            }

            if (InputCompat.GetKeyDown(KeyCode.E) || InputCompat.GetKeyDown(KeyCode.Space))
                EndPlayerTurn();
        }
    }

    // ---------- 界面 ----------

    Rect V(float x, float y, float w, float h)
    {
        return new Rect(
            Mathf.Round(gox + x * gk), Mathf.Round(goy + y * gk),
            Mathf.Round(w * gk), Mathf.Round(h * gk));
    }

    static void Fill(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static void Outline(Rect r, Color c, float t)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), Texture2D.whiteTexture);
        GUI.color = old;
    }

    GUIStyle MakeText(int size, FontStyle fs, Color color, TextAnchor anchor, float k)
    {
        var s = new GUIStyle(GUI.skin.label);
        if (uiFont != null) s.font = uiFont;
        s.fontSize = Mathf.RoundToInt(size * k);
        s.fontStyle = fs;
        s.alignment = anchor;
        s.normal.textColor = color;
        s.wordWrap = true;
        s.clipping = TextClipping.Overflow;
        return s;
    }

    void EnsureStyles(float k)
    {
        if (Mathf.Abs(k - lastK) < 0.001f && nameStyle != null) return;
        lastK = k;

        uiFont = VisualUtil.UIFont();

        if (titleFont == null)
        {
            try
            {
                titleFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑", "SimHei", "黑体" }, 48);
            }
            catch
            {
                titleFont = null;
            }
        }

        if (bodyFont == null)
        {
            try
            {
                bodyFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑", "SimHei", "黑体" }, 32);
            }
            catch
            {
                bodyFont = null;
            }
        }

        if (titleFont != null) uiFont = titleFont;

        if (bgTex == null)
        {
            bgTex = LoadOr("Art/duel_bg10", "Art/duel_bg9");
            if (bgTex == null) bgTex = LoadOr("Art/duel_bg5", null);
        }
        if (cardFrameTex == null)
        {
            cardFrameTex = LoadOr("Art/card_frame", "Art/card_frame_px2");
        }
        if (fxTex == null)
        {
            fxTex = new Texture2D[7];
            fxTex[0] = LoadOr("Art/fx2_slash", "Art/fx3_slash");
            fxTex[1] = LoadOr("Art/fx2_fire", "Art/fx3_fire");
            fxTex[2] = LoadOr("Art/fx2_wind", "Art/fx3_wind");
            fxTex[3] = LoadOr("Art/fx2_roar", "Art/fx3_roar");
            fxTex[4] = LoadOr("Art/fx2_shield", "Art/fx3_shield");
            fxTex[5] = LoadOr("Art/fx2_hit", "Art/fx3_hit");
            fxTex[6] = LoadOr("Art/fx2_heal", "Art/fx3_heal");
        }
        if (nameMeTex == null) nameMeTex = LoadOr("Art/ui_name_me", null);
        if (nameFoeTex == null) nameFoeTex = LoadOr("Art/ui_name_foe", null);
        if (btnEndTex == null) btnEndTex = LoadOr("Art/ui_btn_end", null);
        if (cardTxt == null)
        {
            cardTxt = new Texture2D[18];
            for (int i = 0; i < 18; i++)
                cardTxt[i] = LoadOr("Art/cardtxt_" + i, null);
        }
        if (naiTex == null) naiTex = LoadOr("Art/mowang3_front", "Art/mowang_px3");
        if (dogTex == null) dogTex = LoadOr("Art/dog3_front", "Art/dog_px3");
        if (costTex == null) costTex = LoadOr("Art/card_cost", "Art/card_cost_px");

        if (icons == null)
        {
            icons = new Texture2D[5];
            icons[0] = LoadOr("Art/skill_1", "Art/px_icon_1");
            icons[1] = LoadOr("Art/skill_2", "Art/px_icon_2");
            icons[2] = LoadOr("Art/skill_3", "Art/px_icon_3");
            icons[3] = LoadOr("Art/skill_4", "Art/px_icon_4");
            icons[4] = LoadOr("Art/card_shield", "Art/px_icon_5");
        }

        Texture2D panelTex = LoadOr("Art/duel_panel4", "Art/duel_panel_px7");
        if (panelTex != null)
        {
            panelStyle = new GUIStyle { border = new RectOffset(30, 30, 30, 30) };
            panelStyle.normal.background = panelTex;
        }

        Texture2D cardTex = LoadOr("Art/duel_slot4", "Art/duel_slot_px7");
        if (cardTex != null)
        {
            cardStyle = new GUIStyle { border = new RectOffset(28, 28, 28, 28) };
            cardStyle.normal.background = cardTex;
            buttonStyle = new GUIStyle { border = new RectOffset(28, 28, 28, 28) };
            buttonStyle.normal.background = cardTex;
        }

        Texture2D barBg = LoadOr("Art/duel_bar4_bg", "Art/duel_bar_px7_bg");
        if (barBg != null)
        {
            barBgStyle = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            barBgStyle.normal.background = barBg;
        }

        Texture2D barFill = LoadOr("Art/duel_bar4_fill", "Art/duel_bar_px7_fill");
        if (barFill != null)
        {
            barFillStyle = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            barFillStyle.normal.background = barFill;
        }

        nameStyle = MakeText(40, FontStyle.Bold, new Color(1f, 1f, 1f), TextAnchor.MiddleLeft, k);
        smallStyle = MakeText(21, FontStyle.Normal, new Color(0.99f, 0.97f, 1f), TextAnchor.MiddleLeft, k);
        bigBannerStyle = MakeText(72, FontStyle.Bold, new Color(1f, 0.95f, 0.66f), TextAnchor.MiddleCenter, k);
        bigBannerStyle.clipping = TextClipping.Overflow;
        floatStyle = MakeText(46, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, k);
        cardNameStyle = MakeText(30, FontStyle.Bold, new Color(0.17f, 0.06f, 0.01f), TextAnchor.MiddleCenter, k);
        cardDescStyle = MakeText(19, FontStyle.Normal, new Color(0.13f, 0.05f, 0.01f), TextAnchor.UpperCenter, k);
        costNumStyle = MakeText(32, FontStyle.Bold, new Color(0.18f, 0.07f, 0.01f), TextAnchor.MiddleCenter, k);
        barTextStyle = MakeText(23, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, k);
        btnTextStyle = MakeText(32, FontStyle.Bold, new Color(0.22f, 0.09f, 0.02f), TextAnchor.MiddleCenter, k);
        statusStyle = MakeText(21, FontStyle.Bold, new Color(1f, 0.92f, 0.72f), TextAnchor.MiddleLeft, k);
        energyStyle = MakeText(27, FontStyle.Bold, new Color(1f, 0.96f, 0.82f), TextAnchor.MiddleLeft, k);
        turnStyle = MakeText(26, FontStyle.Bold, new Color(1f, 1f, 0.96f), TextAnchor.MiddleCenter, k);
        hintStyle = MakeText(18, FontStyle.Normal, new Color(0.98f, 0.95f, 1f, 0.95f), TextAnchor.MiddleCenter, k);

        // 标题类用华文琥珀（圆润卡通），正文用微软雅黑
        Font tf = titleFont != null ? titleFont : uiFont;
        Font bf = bodyFont != null ? bodyFont : uiFont;
        if (tf != null)
        {
            nameStyle.font = tf;
            bigBannerStyle.font = tf;
            btnTextStyle.font = tf;
        }
        if (bf != null)
        {
            smallStyle.font = bf;
            cardDescStyle.font = bf;
            statusStyle.font = bf;
            energyStyle.font = bf;
            turnStyle.font = bf;
            hintStyle.font = bf;
        }
        cardDescStyle.richText = true;
    }

    void OnGUI()
    {
        if (me == null || foe == null) return;

        int sw = Screen.width;
        int sh = Screen.height;
        float k = Mathf.Min(sw / 1600f, sh / 900f);
        if (k <= 0f) return;

        gk = k;
        gox = (sw - 1600f * k) * 0.5f;
        goy = (sh - 900f * k) * 0.5f;

        if (shake > 0f) gox += Mathf.Sin(Time.unscaledTime * 90f) * 9f * shake;

        EnsureStyles(k);

        // 背景
        if (bgTex != null) GUI.DrawTexture(new Rect(0, 0, sw, sh), bgTex, ScaleMode.ScaleAndCrop);
        else Fill(new Rect(0, 0, sw, sh), new Color(0.07f, 0.05f, 0.13f));

        // 立绘
        float bob = Mathf.Sin(Time.unscaledTime * 1.8f) * 5f;
        float naiH = 360f * (naiTex != null ? naiTex.height / (float)naiTex.width : 0.95f);
        float dogH = 360f * (dogTex != null ? dogTex.height / (float)dogTex.width : 0.9f);

        if (naiTex != null)
            GUI.DrawTexture(V(56f, 500f - naiH + bob, 360f, naiH), naiTex, ScaleMode.ScaleToFit, true);
        if (dogTex != null)
            GUI.DrawTexture(V(1184f, 500f - dogH - bob, 360f, dogH), dogTex, ScaleMode.ScaleToFit, true);

        if (me.hitFlash > 0f)
            Fill(V(56f, 500f - naiH + bob, 360f, naiH), new Color(1f, 0.25f, 0.2f, Mathf.Clamp01(me.hitFlash * 1.3f)));
        if (foe.hitFlash > 0f)
            Fill(V(1184f, 500f - dogH - bob, 360f, dogH), new Color(1f, 0.25f, 0.2f, Mathf.Clamp01(foe.hitFlash * 1.3f)));

        DrawEffects();

        // 顶部血条面板
        DrawHpPanel(V(20f, 14f, 520f, 108f), me, new Color(1f, 0.34f, 0.46f));
        DrawHpPanel(V(1060f, 14f, 520f, 108f), foe, new Color(0.48f, 0.56f, 1f));

        // 状态
        DrawStatus(V(26f, 94f, 500f, 30f), me);
        DrawStatus(V(1066f, 94f, 500f, 30f), foe);

        // 回合数
        ShadowLabel(V(640f, 20f, 320f, 36f), "第 " + turn + " 回合", turnStyle);

        // 能量
        if (me != null)
        {
            for (int i = 0; i < me.maxEnergy; i++)
            {
                Color old = GUI.color;
                GUI.color = i < me.energy ? Color.white : new Color(1f, 1f, 1f, 0.22f);
                if (costTex != null) GUI.DrawTexture(V(44f + i * 56f, 496f, 48f, 48f), costTex, ScaleMode.ScaleToFit, true);
                GUI.color = old;
            }
            ShadowLabel(V(226f, 500f, 240f, 42f), "能量 " + me.energy + " / " + me.maxEnergy, energyStyle, 2.5f);
        }

        Color deckOld = smallStyle.normal.textColor;
        smallStyle.normal.textColor = new Color(0.06f, 0.04f, 0.02f, 1f);
        GUI.Label(V(44f, 548f, 256f, 38f), "牌库 " + me.deck.Count + "   弃牌 " + me.discard.Count, smallStyle);
        smallStyle.normal.textColor = deckOld;
        GUI.Label(V(572f, 540f, 384f, 38f), "刀盾狗 · 牌库 " + foe.deck.Count + "   弃牌 " + foe.discard.Count, smallStyle);

        Vector2 vp = new Vector2((Event.current.mousePosition.x - gox) / k, (Event.current.mousePosition.y - goy) / k);

        // 结束回合按钮
        if (introDone && phase == Phase.PlayerTurn && !ended)
        {
            Rect br = V(1298f, 504f, 280f, 80f);
            bool over = br.Contains(Event.current.mousePosition);
            if (buttonStyle != null) GUI.Box(br, GUIContent.none, buttonStyle);
            else if (cardStyle != null) GUI.Box(br, GUIContent.none, cardStyle);
            else Fill(br, new Color(0.9f, 0.84f, 0.7f, 1f));
            if (over) Fill(br, new Color(1f, 0.90f, 0.5f, 0.18f));
            if (btnEndTex != null)
            {
                float th = br.height * 0.62f;
                float tw = th * btnEndTex.width / btnEndTex.height;
                GUI.DrawTexture(new Rect(br.center.x - tw * 0.5f, br.center.y - th * 0.5f, tw, th),
                                btnEndTex, ScaleMode.ScaleToFit, true);
            }
            else
            {
                GUI.Label(br, "结束回合 (E)", btnTextStyle);
            }
        }

        // 手牌
        int hover = -1;
        if (introDone && !ended && phase == Phase.PlayerTurn && me.hand.Count > 0)
        {
            int n = me.hand.Count;
            const float ch = 310f;
            const float cw = 230f;
            float step = cw + 10f;
            float avail = 1210f;
            if (n > 1 && cw + (n - 1) * step > avail)
                step = (avail - cw) / (n - 1);
            float total = cw + (n - 1) * step;
            float x0 = (1600f - total) * 0.5f - 20f;
            float y0 = 900f - ch - 4f;

            for (int i = 0; i < n; i++)
            {
                Rect rc = new Rect(x0 + i * step, y0, cw, ch);
                if (rc.Contains(vp)) hover = i;
            }

            for (int i = 0; i < n; i++)
            {
                if (i == hover) continue;
                Rect rc = new Rect(x0 + i * step, y0, cw, ch);
                DrawCard(V(rc.x, rc.y, rc.width, rc.height), me.hand[i], me.hand[i].cost <= me.energy, false);
            }

            if (hover >= 0)
            {
                Rect rc = new Rect(x0 + hover * step - 8f, y0 - 28f, cw + 16f, ch + 18f);
                DrawCard(V(rc.x, rc.y, rc.width, rc.height), me.hand[hover], me.hand[hover].cost <= me.energy, true);
            }

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                if (hover >= 0) TryPlayCard(hover);
                else if (V(1298f, 504f, 280f, 80f).Contains(Event.current.mousePosition)) EndPlayerTurn();
            }
        }
        else if (introDone && phase == Phase.PlayerTurn && !ended && Event.current.type == EventType.MouseDown && Event.current.button == 0)
        {
            if (V(1298f, 504f, 280f, 80f).Contains(Event.current.mousePosition)) EndPlayerTurn();
        }

        // 打出的牌（中央展示）
        if (popTime > 0f && popCard != null) DrawPopCard(popCard, popTime / 0.8f, 1f);
        if (enemyPopTime > 0f && enemyPopCard != null) DrawPopCard(enemyPopCard, enemyPopTime / 0.75f, 0.8f);

        // 飘字
        for (int i = 0; i < floats.Count; i++)
        {
            FloatMsg m = floats[i];
            float alpha = Mathf.Clamp01(m.life / 0.35f);
            floatStyle.fontSize = Mathf.RoundToInt(m.size * k);
            Rect fr = V(m.x - 140f, m.y - 30f, 280f, 60f);
            float fo = 2.5f * k;
            floatStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f * alpha);
            GUI.Label(new Rect(fr.x + fo, fr.y + fo, fr.width, fr.height), m.text, floatStyle);
            floatStyle.normal.textColor = new Color(m.color.r, m.color.g, m.color.b, alpha);
            GUI.Label(fr, m.text, floatStyle);
        }

        // 回合横幅
        if (bannerTime > 0f)
        {
            float alpha = Mathf.Clamp01(bannerTime / 0.45f);
            Color old = bigBannerStyle.normal.textColor;
            Color shadow = new Color(0f, 0f, 0f, 0.75f * alpha);
            Color main = new Color(1f, 0.90f, 0.55f, alpha);

            bigBannerStyle.normal.textColor = shadow;
            GUI.Label(V(304f, 374f, 1040f, 150f), bannerText, bigBannerStyle);
            GUI.Label(V(397f, 364f, 1040f, 150f), bannerText, bigBannerStyle);
            bigBannerStyle.normal.textColor = main;
            GUI.Label(V(300f, 368f, 1040f, 150f), bannerText, bigBannerStyle);
            bigBannerStyle.normal.textColor = old;
        }

    }

    static Texture2D TryLoadPx(string res)
    {
        Texture2D tex = Resources.Load<Texture2D>(res);
        if (tex != null) tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    static Texture2D LoadOr(string a, string b)
    {
        Texture2D tex = TryLoadPx(a);
        if (tex == null && !string.IsNullOrEmpty(b)) tex = TryLoadPx(b);
        return tex;
    }

    void ShadowLabel(Rect r, string text, GUIStyle style, float off = 2f)
    {
        Color old = style.normal.textColor;
        float o = Mathf.Max(1f, off * gk * 0.8f);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f * old.a);
        GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, style);
        style.normal.textColor = old;
        GUI.Label(r, text, style);
    }

    void DrawHpPanel(Rect r, Side s, Color color)
    {
        float pad = 6f * gk;

        Texture2D nameTex = (s == me) ? nameMeTex : nameFoeTex;
        if (nameTex != null)
        {
            float nh = 50f * gk;
            float nw = nh * nameTex.width / nameTex.height;
            GUI.DrawTexture(new Rect(r.x + pad, r.y - 8f * gk, nw, nh), nameTex, ScaleMode.ScaleToFit, true);
        }
        else
        {
            ShadowLabel(new Rect(r.x + pad, r.y - 2f * gk, r.width * 0.62f, 44f * gk), s.name, nameStyle, 2.2f);
        }
        ShadowLabel(new Rect(r.x + r.width - 152f * gk, r.y + 6f * gk, 146f * gk, 30f * gk),
                    "HP " + s.hp, smallStyle, 2f);

        Rect bar = new Rect(r.x + pad, r.y + 46f * gk, r.width - pad * 2f, 34f * gk);
        Fill(bar, new Color(0.06f, 0.05f, 0.12f, 0.92f));
        Outline(bar, new Color(0.80f, 0.66f, 0.40f, 1f), Mathf.Max(2f, 2f * gk));
        Outline(new Rect(bar.x + 2f * gk, bar.y + 2f * gk, bar.width - 4f * gk, bar.height - 4f * gk),
                new Color(0.17f, 0.12f, 0.26f, 1f), Mathf.Max(1f, 1f * gk));

        float ratio = s.maxHp > 0 ? Mathf.Clamp01(s.hp / (float)s.maxHp) : 0f;
        if (ratio > 0f)
        {
            Rect fillRect = new Rect(bar.x + 3f * gk, bar.y + 3f * gk, (bar.width - 6f * gk) * ratio, bar.height - 6f * gk);
            Color old = GUI.color;
            GUI.color = color;
            if (barFillStyle != null) GUI.Box(fillRect, GUIContent.none, barFillStyle);
            else Fill(fillRect, color);
            GUI.color = old;
        }

        ShadowLabel(bar, s.hp + " / " + s.maxHp, barTextStyle, 2f);
    }

    void DrawStatus(Rect r, Side s)
    {
        string st = "";
        if (s.shield > 0) st += "护盾 " + s.shield + "   ";
        if (s.vuln > 0) st += "破防 " + s.vuln + "   ";
        if (s.weak > 0) st += "虚弱 " + s.weak + "   ";
        if (s.burn > 0) st += "燃烧 " + s.burn + "   ";
        if (s.stun > 0) st += "眩晕 " + s.stun + "   ";
        if (s.strengthTurns > 0) st += "攻击 +" + s.strength + " (" + s.strengthTurns + " 回合)";
        if (st.Length > 0) ShadowLabel(r, st, statusStyle, 2f);
    }

    void DrawCard(Rect r, CardDef c, bool playable, bool hovered)
    {
        if (cardFrameTex != null)
            GUI.DrawTexture(r, cardFrameTex, ScaleMode.ScaleToFit, true);
        else if (cardStyle != null)
            GUI.Box(r, GUIContent.none, cardStyle);
        else
            Fill(r, new Color(0.93f, 0.88f, 0.75f, 1f));

        float artX = r.x + r.width * 0.086f;
        float artY = r.y + r.height * 0.233f;
        float artW = r.width * 0.828f;
        float artH = r.height * 0.333f;

        if (cardFrameTex == null)
        {
            Fill(new Rect(artX, artY, artW, artH), new Color(0.09f, 0.07f, 0.16f, 0.92f));
        }

        Texture2D icon = (icons != null && c.art >= 0 && c.art < icons.Length) ? icons[c.art] : null;
        if (icon != null)
        {
            float isz = Mathf.Min(artW, artH) * 0.88f;
            GUI.DrawTexture(new Rect(artX + (artW - isz) * 0.5f, artY + (artH - isz) * 0.5f, isz, isz),
                            icon, ScaleMode.ScaleToFit, true);
        }

        if (!playable) Fill(r, new Color(0.05f, 0.04f, 0.10f, 0.34f));

        Texture2D txt = (cardTxt != null && c.id >= 0 && c.id < cardTxt.Length) ? cardTxt[c.id] : null;
        if (txt != null)
        {
            GUI.DrawTexture(r, txt, ScaleMode.StretchToFill, true);
        }
        else
        {
            GUI.Label(new Rect(r.x + r.width * 0.07f, r.y + r.height * 0.022f, r.width * 0.86f, r.height * 0.128f),
                      c.name, cardNameStyle);
            GUI.Label(new Rect(r.x + r.width * 0.07f, r.y + r.height * 0.60f, r.width * 0.86f, r.height * 0.365f),
                      c.desc, cardDescStyle);
        }

        float orb = r.width * 0.20f;
        Rect orbRect = new Rect(r.x - orb * 0.34f, r.y - orb * 0.26f, orb, orb);
        if (costTex != null) GUI.DrawTexture(orbRect, costTex, ScaleMode.ScaleToFit, true);
        else Fill(orbRect, new Color(0.95f, 0.8f, 0.4f, 1f));
        GUI.Label(orbRect, c.cost.ToString(), costNumStyle);

        if (hovered) Outline(r, new Color(1f, 0.85f, 0.4f, 0.95f), Mathf.Max(2f, r.width * 0.012f));
    }

    void DrawPopCard(CardDef c, float t01, float scale)
    {
        float alpha = Mathf.Clamp01(t01 * 4f);
        float s = (1.35f + 0.15f * (1f - t01)) * scale;
        float cw = 220f * s;
        float chh = 310f * s;
        Rect r = V(820f - cw * 0.5f, 420f - chh * 0.5f, cw, chh);

        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        DrawCard(r, c, true, false);
        GUI.color = old;
    }
}