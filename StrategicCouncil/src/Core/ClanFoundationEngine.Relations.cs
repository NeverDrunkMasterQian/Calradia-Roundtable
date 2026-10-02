using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;                                    // 取名要走反射（Campaign.NameGenerator 是 internal）
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;                     // ChangeOwnerOfSettlementAction / DestroyClanAction
using TaleWorlds.CampaignSystem.CharacterDevelopment;        // DefaultTraits（显式补五特质）
using TaleWorlds.CampaignSystem.ComponentInterfaces;         // ClanTierModel（Tier=2 用原生常数）
using TaleWorlds.CampaignSystem.Extensions;                  // MBEquipmentRosterExtensions（GetBattleEquipments/GetCivilianEquipments）
using TaleWorlds.CampaignSystem.Party;                        // MobileParty.NavigationType（建队落点按陆上选点）
using TaleWorlds.CampaignSystem.Party.PartyComponents;        // LordPartyComponent（⑮ 族长独立化：建领主队伍）
using TaleWorlds.CampaignSystem.Settlements;                 // Settlement
using TaleWorlds.Core;                                       // Banner / Occupation
using TaleWorlds.Library;                                    // MBReadOnlyList<T>（文化旗帜图标池）
using TaleWorlds.Localization;                               // TextObject（族名）
using TaleWorlds.ObjectSystem;                               // MBObjectManager（取定制模板）
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **立族核心 · 初始关系组**（2026-10-02 纯搬移 · P3 §6.5 后续）
    ///
    /// 搬移原则同上：逻辑与注释一字不改、公共 API 与调用点零改动。
    /// 归组依据：§4.12 立族 · 初始关系生成（2026-09-27 用户拍板六条）—— 三遍奖惩（条约/战争/特质）、亲缘与家族间关系散布、GenerateInitialRelations 主流程。
    /// </summary>
    public static partial class ClanFoundationEngine
    {
        // ══════════════════════════════════════════════════════════════════
        //  §4.12 **立族 · 初始关系生成**（**2026-09-27 用户拍板六条**）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **每一遍奖惩的幅度**（三遍各最多 ±10）⇒ 合计**天然落在 [−30, +30]**。
        ///
        /// 用户 2026-09-27 拍板原话：「数值太低，我建议是从 **+30 到 −30** 这个区间，一般玩家在不玩砍头流
        /// 的基础上就是这个好感度范围，**超过 −50 会触发血仇**，处理麻烦而且有损耗」。
        /// ⇒ 用"三遍各 ±10"让 **±30 成为结构性结果**（而不是靠事后夹取）；要整体缩放只改这一个数。
        /// </summary>
        private const int RelationPassMax = 10;

        /// <summary>对外关系的**总封顶**（＝用户给的 ±30）。**保险丝**：三遍之和本身不会越界。</summary>
        private const int RelationTotalCap = 30;

        /// <summary>
        /// **源家族 ↔ 每名迁走者**（含新族长）固定为 **50**（**覆写**）。
        ///
        /// 用户 2026-09-27 拍板原话：「**不动，固定 50**，分家关系再差也不可能立马反目成仇」
        /// ⇒ 不做"分家伤感情 −X"，而是把这一支的亲情**明确定成 +50**（热情档）。
        /// ⚠️ 这是本方案**唯一覆写**（其余一律增量）——它表达的是"**关系给定**"而非"关系变化"。
        /// ⚠️ 副作用（须知）：+50 &gt; 自动结盟门槛 `ProactivePactRelation = 30` ⇒ 新家族与**母家**
        ///    会在下一个每日 tick **自动结成私盟**（双方都还有名额时）。这符合"分家不分心"，
        ///    但会**占掉母家 2 个私盟名额之一**（若不要这个副产物，把它降到 29 即可）。
        /// </summary>
        private const int MotherClanRelation = 50;

        /// <summary>
        /// **亲属扩散**（用户 2026-09-27 答复"扩散"）：对**目标族长的配偶与子女**施加**同向、减半**
        /// （Δ ÷ 2，向零取整）的变化 —— 原版给玩家加关系时即带亲属扩散（`affectRelatives`），这里对齐同一口径。
        /// ⚠️ 只扩**一层**（配偶 ＋ 子女）：不扩"子女的子女"、不扩同族旁支——否则一次立族会改写上百对关系，
        ///    而那些关系与"这一支的恩怨"并无因果。
        /// </summary>
        private const int RelationSpreadDivisor = 2;

        /// <summary>
        /// **关系值 → 态度五档**的本地化键（用户 2026-09-27 口径：**仇恨 / 敌视 / 中立 / 友善 / 热情**）。
        ///
        /// 分界取 ±15 / ±50：−50 以下即用户所说的"**血仇**"区、+50 以上是挚友区。
        /// 我们的新家族最多 ±30 ⇒ 正常只会见到 敌视 / 中立 / 友善 三档；**母家 ＋50 落在"热情"**。
        /// </summary>
        public static string AttitudeKeyOf(int relation)
        {
            if (relation <= -50) return "attitude_hate";
            if (relation <= -15) return "attitude_hostile";
            if (relation < 15) return "attitude_neutral";
            if (relation < 50) return "attitude_friendly";
            return "attitude_warm";
        }

        /// <summary>玩家家族族长 ↔ 指定家族族长之间的关系值（公告里"对你家的态度"用它取数）。</summary>
        public static int RelationWithPlayerClan(Clan other)
        {
            var mine = Clan.PlayerClan?.Leader;
            var him = other?.Leader;
            if (mine == null || him == null || mine == him) return 0;
            return him.GetRelation(mine);
        }

        /// <summary>**第一遍 · 私盟/仇敌**（源家族侧的人情账）。⚠️ 私盟表按**王国**存 ⇒ 只有同王国才读得到。</summary>
        private static int RelationPassPact(Kingdom kingdom, Clan source, Clan other)
        {
            if (kingdom == null || source == null || other == null) return 0;
            var st = RoundtableEngine.GetOrCreateState(kingdom);
            if (RoundtableEngine.HasPact(st, source, other)) return RelationPassMax;    // 母家的盟友 ⇒ 友善
            if (RoundtableEngine.AreRivals(source, other)) return -RelationPassMax;     // 母家的死对头 ⇒ 敌视
            return 0;
        }

        /// <summary>
        /// **第二遍 · 战争状态**（用户拍板：**同国和平 −10 / 同国战时 +10**）。
        /// 理由就是用户给的那条：新家族在王国里是**权力稀释**、是**新的搅局者** ⇒ 和平期各家天然警惕；
        /// 而外敌当前时，本国多一个家族＝多一份力 ⇒ 转正。
        /// </summary>
        private static int RelationPassWar(Kingdom kingdom, Clan other)
        {
            var otherKingdom = other?.Kingdom;
            if (kingdom == null || otherKingdom == null) return 0;                    // 无国者：不关心
            if (otherKingdom == kingdom)
                return StrategicCulture.IsKingdomAtWar(kingdom) ? RelationPassMax : -RelationPassMax;
            return otherKingdom.IsAtWarWith(kingdom) ? -RelationPassMax : 0;           // 敌国 ⇒ 新敌人；中立国 ⇒ 0
        }

        /// <summary>
        /// **第三遍 · 性格耦合**：两家族长五维画像的**相近度** → ±10。
        ///
        /// 相近度取 `TraitProfile.Dot`（现成、单一数据源；放大系数也用现成的 `DecisionSpreadFactor`），
        /// 中性值 `TraitProfile.Neutral = 1/5`。
        /// ⚠️ 点积在 [0,1] 上**两侧不对称**（中性 0.2 以下只剩 0.2 的空间）⇒ **分段线性**：
        ///    高于中性按 (1 − 0.2) 缩放、低于中性按 (0.2 − 0) 缩放，两侧各自拉满到 ±10。
        ///    若一律按同一比例，则"性格相悖"最多只能扣到 −2 —— 这一遍就等于**只会加分**。
        /// </summary>
        private static int RelationPassTrait(Clan a, Clan b)
        {
            if (a?.Leader == null || b?.Leader == null) return 0;

            var pa = RoundtableEngine.GetClanTraitProfile(a).Spread(DraftGenerator.DecisionSpreadFactor);
            var pb = RoundtableEngine.GetClanTraitProfile(b).Spread(DraftGenerator.DecisionSpreadFactor);
            float dot = pa.Dot(pb);
            float neutral = TraitProfile.Neutral;

            float ratio = dot >= neutral
                ? (dot - neutral) / (1f - neutral)
                : (dot - neutral) / neutral;

            return (int)Math.Round(ratio * RelationPassMax, MidpointRounding.AwayFromZero);
        }

        /// <summary>**亲属扩散**：把 Δ 的**一半**同向施加到目标族长的**配偶与子女**（见 <see cref="RelationSpreadDivisor"/>）。</summary>
        private static void SpreadRelationToRelatives(Hero newLeader, Hero target, int delta, Clan newClan)
        {
            int half = delta / RelationSpreadDivisor;
            if (newLeader == null || target == null || half == 0) return;

            void One(Hero r)
            {
                if (r == null || r == newLeader || r == target) return;
                if (r.Clan == newClan) return;   // 不碰新家族内部：那是"自己人"，与外部观感无关
                ChangeRelationAction.ApplyRelationChangeBetweenHeroes(newLeader, r, half, false);
            }

            One(target.Spouse);
            if (target.Children != null)
                foreach (var c in target.Children) One(c);
        }

        /// <summary>
        /// **立族后的初始关系生成**（§4.12 · **2026-09-27 用户拍板**）——把"新家族对外一片空白"填成"自然生成的关系"。
        ///
        /// 用户原话要点：① 新家族立族后**关系一片空白**；② **不选**"继承源家族的关系"（与其他 mod 耦合麻烦、
        /// 也不合道理）；③ 新家族在王国里是**权力稀释 / 新的搅局者** ⇒ 本国与他国家族对它天然有好恶；
        /// ④ 生成顺序：**先看源家族的私盟、再看当前战争状态、最后看性格耦合**。
        ///
        /// 六条拍板 → 口径：三遍**各 ±10（合计 ∈ [−30, +30]）**｜亲属**扩散**（配偶与子女同向减半）｜
        /// 同国**和平 −10 / 战时 +10**｜源家族侧**固定 +50（覆写）**｜**不回填老档**（本方法只在成立时调一次）｜
        /// 公告只提"**新家族对玩家家族的态度**"（仇恨 / 敌视 / 中立 / 友善 / 热情）。
        ///
        /// ⚠️ **一律增量写入**（`ApplyRelationChangeBetweenHeroes`，不覆写其他 mod 已改的值）——
        ///    用户否掉"继承关系网"的理由之一就是耦合；本方法唯一的覆写是源家族那一支的固定 +50。
        /// ⚠️ 关系是**领袖对领袖**的一个数（`Clan.GetRelationWithClan` 即两家族长之间的关系）⇒
        ///    按"**新族长 × 各家族长**"逐对写入；新家族**成员**的私人关系网不动
        ///    （他们与母家的旧关系迁移时本就没被清 —— 这就是"血缘那条线"不需要继承的原因）。
        /// ⚠️ 跳过**小派系 / 无领袖**的家族：小派系不参与国政与私盟，给它们生成态度没有机制意义。
        /// </summary>
        private static void GenerateInitialRelations(Kingdom kingdom, Clan source, Clan newClan, List<Hero> migrated)
        {
            try
            {
                var newLeader = newClan?.Leader;
                if (kingdom == null || newClan == null || newLeader == null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·关系] 未生成：{(newClan == null ? "新家族缺失" : "新族长缺失")}");
                    return;
                }

                // ── ① 源家族侧：**固定 +50**（覆写；本方案唯一一处覆写，理由见 MotherClanRelation）──
                var sourceLeader = source?.Leader;
                if (sourceLeader != null)
                {
                    int kin = 0;
                    foreach (var h in migrated)
                    {
                        if (h == null || h == sourceLeader) continue;
                        sourceLeader.SetPersonalRelation(h, MotherClanRelation);
                        kin++;
                    }
                    RoundtableDiagnostics.LogError(
                        $"[立族·关系] **源家族侧**：{source.Name}（族长 {sourceLeader.Name}）↔ 随迁 {kin} 人"
                        + $" 一律设为 **{MotherClanRelation}**（固定：分家不反目）"
                        + $"｜⚠️ 副作用：{MotherClanRelation} ≥ 自动结盟门槛，母家与新家族下次每日 tick 会结私盟");
                }

                // ── ② 对外：四遍合成（第一遍只同国可读，见 RelationPassPact）──
                //   第 ④ 遍（政治轴立场）要读**各家族自己所在国**的派系 ⇒ 在循环内按 `other.Kingdom` 现取；
                //   不能在循环外取一次"**新家族所在国**"的状态——那样**他国家族**永远查不到自己的派系（见下）。
                //   ⚠️ 用**只读的 `GetState`**（不是 `GetOrCreateState`）：不给"只是被扫到的国家"凭空建出空 state。
                int pairs = 0, sumDelta = 0, hostile = 0, neutral = 0, friendly = 0;
                foreach (var other in Clan.All)
                {
                    if (other == null || other == newClan || other == source) continue;
                    if (other.IsMinorFaction) continue;                    // 小派系不入国政
                    var otherLeader = other.Leader;
                    if (otherLeader == null || otherLeader == newLeader) continue;

                    bool sameKingdom = other.Kingdom == kingdom;
                    int p1 = sameKingdom ? RelationPassPact(kingdom, source, other) : 0;
                    int p2 = RelationPassWar(kingdom, other);
                    int p3 = RelationPassTrait(newClan, other);

                    // **第 ④ 遍 · 政治轴立场**（**2026-09-27 派系立场体系 · ④-4** · 开关默认关）：
                    //   立族对王国内其他家族是"**权力稀释**"（多一个家族抢话语权/封地）——
                    //   **集权派**（政治轴 −1）反对 ⇒ 对新家族 **−5**；**分权派**（+1）欢迎 ⇒ **+5**；中庸 0。
                    //   ⚠️ 与前三遍**无交集**（那三遍读的是私盟/战争/性格），故直接相加；总封顶仍是 ±30。
                    //   ⚠️⚠️ **2026-09-27 实机复核修正**：旧写法读的是 `stanceState`（= **新家族所在国**）——
                    //     而**他国家族**的派系存在**他们自己王国**的 state 里 ⇒ `FactionOf` 查不到 ⇒
                    //     **p4 对跨国恒为 0**，政治轴实际只在同国生效（设计要的是"王国内的其他家族
                    //     **及其他国家家族**"都要吃这一项）。现改为按 `other.Kingdom` 现取（只读，见上）。
                    int p4 = 0;
                    if (other.Kingdom != null)
                    {
                        var fOther = RoundtableEngine.FactionOf(
                            RoundtableEngine.GetState(other.Kingdom), other);
                        if (fOther != null && fOther.StancePol != 0)
                            p4 = fOther.StancePol > 0 ? RelationPassMax / 2 : -(RelationPassMax / 2);
                    }

                    int delta = p1 + p2 + p3 + p4;
                    if (delta > RelationTotalCap) delta = RelationTotalCap;
                    else if (delta < -RelationTotalCap) delta = -RelationTotalCap;
                    if (delta == 0) { neutral++; continue; }

                    ChangeRelationAction.ApplyRelationChangeBetweenHeroes(newLeader, otherLeader, delta, false);
                    SpreadRelationToRelatives(newLeader, otherLeader, delta, newClan);

                    int now = newLeader.GetRelation(otherLeader);
                    pairs++;
                    sumDelta += delta;
                    if (delta < 0) hostile++; else friendly++;

                    // 红线 4：每对一行，**四遍分项必须能核对**（**2026-09-27 补"立场"项**——
                    // 此前 p4 已参与总账（`delta = p1+p2+p3+p4`）却不出现在分项里 ⇒ 三项之和与 Δ 对不上，
                    // 事后无法核对（实机日志里 Δ=-3 配 0+0-3 只是**碰巧** p4=0 才相等）⇒ 正是红线 4 要防的那类）。
                    RoundtableDiagnostics.LogError(
                        $"[立族·关系] {newClan.Name} ↔ {other.Name}"
                        + $"（{(sameKingdom ? "同国" : other.Kingdom?.Name?.ToString() ?? "无国")}）"
                        + $"：Δ={(delta > 0 ? "+" : "")}{delta}"
                        + $"（盟/敌 {(p1 > 0 ? "+" : "")}{p1} ＋ 战 {(p2 > 0 ? "+" : "")}{p2}"
                        + $" ＋ 性格 {(p3 > 0 ? "+" : "")}{p3}"
                        + $" ＋ 立场 {(p4 > 0 ? "+" : "")}{p4}）"
                        + $" ⇒ 现关系 {now}（{Localizer.Get(AttitudeKeyOf(now))}）");
                }

                int withPlayer = RelationWithPlayerClan(newClan);
                RoundtableDiagnostics.LogError(
                    $"[立族·关系] 汇总：{newClan.Name} 共改动 {pairs} 家"
                    + $"（友善向 {friendly} / 敌视向 {hostile} / 未动 {neutral}）"
                    + $"｜Δ 合计 {(sumDelta > 0 ? "+" : "")}{sumDelta}"
                    + $"｜均值 {(pairs > 0 ? (float)sumDelta / pairs : 0f):F1}"
                    + $"｜**对玩家家族（{Clan.PlayerClan?.Name}）关系 {withPlayer}"
                    + $"（{Localizer.Get(AttitudeKeyOf(withPlayer))}）**");
            }
            catch (Exception ex)
            {
                // 关系生成失败**不得影响立族本身**（家族已经建出来了，关系只是修饰）
                RoundtableDiagnostics.LogError(
                    $"[立族·关系] 生成异常（已忽略，不影响立族）：{ex.GetType().Name}: {ex.Message}");
            }
        }

    }
}
