using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.Core.Settings;   // 决策模块开关（变更案 v1.3.0）

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **分封角逐 · 申领与谋地组**（2026-10-02 纯搬移 · §五「顶千行类」续拆）
    ///
    /// 搬移原则同上：逻辑与注释一字不改、公共 API 与调用点零改动。
    /// 归组依据：**申领**这条线 —— 可申领时点、关系门槛（与 AI 封臣同一口径）、申领流程，以及「谋地倾向」画像与价估 / 贡献榜 / 支付能力判定。
    /// </summary>
    public static partial class FiefAuctionEngine
    {
        /// <summary>该城是否已进入"可接受封臣申领"的时点（君主留下满 VassalRequestDelayDays 天）。</summary>
        public static bool IsRequestOpen(FiefAuctionState auction)
            => auction != null && !auction.Finalized
               && auction.GrantMode == FiefGrantMode.KeepByRuler
               && RoundtableEngine.CurrentDay - auction.GrantDecidedDay >= VassalRequestDelayDays;

        /// <summary>玩家申领所需的关系门槛，供 UI 显示"还差多少"（与 AI 封臣同一口径）。</summary>
        public static int PlayerRequestRelationNeeded(Kingdom kingdom)
        {
            var ruler = kingdom?.RulingClan;
            if (ruler?.Leader == null) return 0;
            return RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
        }

        /// <summary>
        /// 玩家（作为封臣）主动申领一座被君主留下的城。
        /// 审批口径与 AI 封臣**完全一致**（关系门槛 + 影响力），差别只在结果要显式告知玩家——
        /// 城"莫名其妙到手/没到手"最让人困惑，理由必须讲清楚。
        /// </summary>
        public static void ProcessPlayerRequest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan?.Leader == null || state == null || auction == null) return;
            if (auction.Finalized || auction.GrantMode != FiefGrantMode.KeepByRuler) return;

            var playerClan = Clan.PlayerClan;
            if (playerClan?.Leader == null) return;

            auction.RequestHandled = true;
            auction.PlayerRequestAsked = true;

            // 不忠越线：君主不再受理申领。先置 RequestHandled 再拒绝——
            // 否则每日 tick 会把同一条提示反复糊到玩家脸上。
            // 此处**不再加不忠**：资格都不给了，再记一笔只是把人往死里推。
            if (StateManager.IsDisloyalToClaim(state, playerClan))
            {
                float disloyalty = StateManager.GetDisloyalty(state, playerClan);
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家申领「{auction.SettlementName}」被拒：不忠 {disloyalty:0.0}"
                    + $" ≥ {StateManager.DisloyaltyFiefThreshold:0.0}，已失申领资格");
                RoundtableDiagnostics.Notify(Localizer.Get("fief_notify_claim_blocked_disloyal",
                    disloyalty.ToString("0.0")));
                return;
            }

            // **政体大修 · 批二（寡头 · 步②）**：寡头下**地只在望族三席之间分配** —— 非三席（含不占席的皇室）
            // 不再受理申领（"分封由三席掌握，皇室只盖章"）。其余政体一字不动（零回归）。
            if (ClanRankEngine.IsOligarchy(kingdom) && !ClanRankEngine.TopClans(kingdom).Contains(playerClan))
            {
                string seats = string.Join("／", ClanRankEngine.TopClans(kingdom).Select(c => c.Name.ToString()));
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家申领「{auction.SettlementName}」被拒：寡头下只有望族三席可领（{seats}）");
                RoundtableDiagnostics.Notify(Localizer.Pick(
                    $"[分封] 你家不在望族三席（{seats}）⇒ 寡头下不受理申领",
                    $"[Fief] Not among the top three ({seats}) - no claims under oligarchy"));
                return;
            }

            var ruler = kingdom.RulingClan;
            int rel = playerClan.Leader.GetRelation(ruler.Leader);
            int needed = RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
            bool approved = rel >= needed
                            || playerClan.Influence >= ruler.Influence * GrantInfluenceRatio;

            if (approved)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家申领「{auction.SettlementName}」获批（与君主关系 {rel}，门槛 {needed}）");
                GrantFree(kingdom, state, auction, playerClan, Localizer.Get("grant_reason_approved_claim"));
            }
            else
            {
                AddDisloyalty(state, playerClan.StringId, 1f, "fief_reason_claim_rejected");
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家申领「{auction.SettlementName}」被驳回（与君主关系 {rel}，门槛 {needed}）");
                RoundtableDiagnostics.Notify(
                    Localizer.Get("fief_notify_claim_rejected", ruler.Name, auction.SettlementName, rel, needed));
            }
        }

        /// <summary>
        /// 申领获批所需的关系门槛，按君主的慷慨度分档：慷慨者好说话（20）、中性 40、吝啬者难说话（60）。
        /// 此前固定为 10，而 Bannerlord 里封臣与君主的关系普遍为正——
        /// 实测 33/37/100 全部通过、驳回一次都没发生，"以国王意见为准"形同虚设。
        /// </summary>
        private static int RequiredRelation(int preference)
            => preference > 0 ? 20 : (preference < 0 ? 60 : 40);

        /// <summary>
        /// "重实利"的立场画像 · **五特质版**（变更案 v1.5.0）：算计高于其余四支。
        /// 对应 3 维轨里那条裸比较 `Ego &gt;= Super`（"自我主导"）的语义，但改由决策模块统一打分，
        /// 不再各处各写一条裸比较（代码规范 §五"决策走单一出口"）。
        /// </summary>
        private static readonly TraitProfile LandHungerStance =
            TraitProfile.Normalize(0.15f, 0.40f, 0.15f, 0.15f, 0.15f);

        /// <summary>
        /// 该家族是否想要更多领地：自我主导（重实利）且封地尚不算多。
        ///
        /// 3 维轨是一条**裸比较** `Ego &gt;= Super`——它既没有走决策模块，也没有施加决策侧的离差放大，
        /// 与族性诊断、家族提案的口径不统一（正是"同一条判定两处各写一遍"的漂移源，变更案 §二·2.3 L5）。
        /// 五维轨统一收拢到决策模块：与"重实利"立场的契合度高于中性线（1/5）即为想要。
        /// </summary>
        private static bool WantsMoreLand(Clan clan)
        {
            // **2026-10-18 用户实测（"雇佣军家族莫名其妙有了一座城，他们一点功劳都没有"）**：
            // **雇佣兵没有领地资格** —— 本方法是分封链条的**统一入口**（申领候选 `Auction:371`、
            // 竞标者 `Auction:444` 都经由它），故在此一刀切：
            // 雇佣兵**不参拍、不申领、不进受封名单**（`FiefCouncilUI.GrantCandidates` 另加同判据）。
            // 根因：`kingdom.Clans` 天然含雇佣兵家族，而此前所有候选池都只判 `Leader != null`。
            if (RoundtableEngine.IsMercenaryClan(clan)) return false;

            int fiefs = clan.Fiefs != null ? clan.Fiefs.Count : 0;
            if (fiefs >= MaxFiefsForBid) return false;    // 已有大片领地：不再贪求

            // **2026-09-28 转正（统一）**：原五维/三维两轨与开关判据**一并删除** ⇒ 一律按五特质判：
            // 与"重实利"立场的契合度高于中性线（1/5）即为想要更多领地。
            // （原裸比较旧轨 `Ego >= Super` 已删 ⇒ 日志里也**不再有"三维轨=…"对照项**。）
            var profile = RoundtableEngine.GetClanTraitProfile(clan);
            float affinity = DecisionModule.Score(
                profile.Spread(DraftGenerator.DecisionSpreadFactor), LandHungerStance);
            bool wants = affinity > DecisionModule.TraitNeutralBase;

            RoundtableDiagnostics.Log(
                $"[决策·参拍] {clan.Name}性格{profile} 契合={affinity:F4}"
                + $" → {(wants ? "参拍" : "不参拍")}");

            return wants;
        }

        /// <summary>
        /// 城池评估价 = 年收入 × 3。
        /// 年收入按据点类型粗估（城市 > 城堡 > 村镇）——未采用繁荣度等细粒度数值，
        /// 是因为它们挂在 Town 上且随版本变动；评估价只用于竞标锚点，精度不影响博弈。
        /// </summary>
        public static int EstimatePrice(Settlement settlement)
        {
            float yearlyIncome = settlement.IsTown ? 1000f : (settlement.IsCastle ? 600f : 250f);
            return (int)(yearlyIncome * BasePriceYears);
        }

        /// <summary>
        /// 战功排名（2026-09-16 改为**真实战功**）。
        ///
        /// 旧口径是「家族影响力排序」，注释里自认"真实战功需挂原生战斗事件统计（P2 后续可换）"。
        /// 后果是**"参战"这个行为在系统里根本不存在**：榜单只看 `Clan.Influence`，
        /// 影响力最高的君主永远是"战功第一"——实测日志里各国皆是
        /// （`战功第一：珀特洛斯`/`戴·梅罗克`/`科穆诺斯`，全是君主）。
        /// 玩家"带军团攻城"打生打死，论功行赏却永远轮不到他。
        ///
        /// 现优先取 <see cref="WarMeritTracker"/> 记下的**该城上一场据点战的真实贡献**；
        /// 只有查无战功时才回落到影响力——"外交移交 / 叛变 / 读档丢失"这些非战斗易主本就没有战功，
        /// 此时用影响力兜底，避免分封因榜单为空而卡死。
        /// </summary>
        public static List<string> RankContributors(Kingdom kingdom, Settlement settlement)
        {
            if (kingdom == null) return new List<string>();

            var byMerit = WarMeritTracker.RankByMerit(kingdom, settlement);
            if (byMerit.Count > 0) return byMerit;

            // 兜底：非战斗易主（无战功可查）→ 沿用影响力口径
            // **P2-3（2026-10-01 交叉审核）**：改走 `WarMeritTracker.RankByInfluence`（**单一数据源**）——
            // 本口径原先在**两处各写一份**（此处 ＋ `WarMeritTracker`），改一处即静默漂移（§六 明令禁止）。
            return WarMeritTracker.RankByInfluence(kingdom);

        }

        /// <summary>是否负担得起（Clan.Gold 只读，扣款走 Hero.ChangeHeroGold）。</summary>
        public static bool CanAfford(Clan clan, int amount)
            => clan != null && clan.Gold >= amount;

    }
}
