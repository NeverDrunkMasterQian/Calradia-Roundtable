using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
// 别名单引用：GameState 命名空间下也有 KingdomState，整段 using 会与 Models.KingdomState 撞名
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;   // 判定玩家是否处于大地图
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>AI 目标加权——决议如何影响原生 AI 的选目标打分（Harmony 钩子入口，见 AiTargetingPatch）。</summary>
    public static partial class RoundtableEngine
    {

        /// <summary>决议偏向倍数默认值（MCM 未就绪时回退）。实际值由 RoundtableSettings.ResolutionTargetBoost 提供。</summary>
        public const int DefaultResolutionTargetBoost = 10;

        /// <summary>
        /// 玩家点名的具体目标在"类型加成"之上再乘的专注倍数。
        /// 类型加成让全军偏向打城市，这一层再让它们偏向打"这座城市"，
        /// 否则同类型据点得分相同，兵力依旧平分，点名就失去意义。
        /// </summary>
        private const float FocusedTargetMultiplier = 2f;

        /// <summary>根据攻击方王国的当前进攻性决议，返回对某个敌据点的评分加成倍数。
        /// 钩子：HarmonyPatch(TargetScoreCalculatingModel.GetTargetScoreForFaction) 在 AI 给每个敌据点打分时调用本方法。
        /// 受 MCM 开关控制：关闭"AI 优先攻打决议目标"则完全不偏向；"进攻专注度"决定倍数大小。</summary>
        public static float GetResolutionTargetBoost(IFaction attacker, Settlement settlement, Army.ArmyTypes missionType)
        {
            if (!(attacker is Kingdom kingdom)) return 1f;
            if (RoundtableSettings.Instance != null && !RoundtableSettings.Instance.AiTargetingEnabled) return 1f;
            var res = GetState(kingdom)?.CurrentResolution;
            if (res == null || res.TargetKingdom == null) return 1f;
            if (res.Level < MobilizationLevel.Harass) return 1f;          // 建设/防御档不偏向进攻
            if (res.TargetKingdom != settlement.MapFaction) return 1f;     // 只偏向"目标王国"的据点

            float boost = RoundtableSettings.Instance?.ResolutionTargetBoost ?? DefaultResolutionTargetBoost;

            // 政体（2026-09-11 执行层）：中央越弱、决议越指挥不动军队。
            // 专制 ×1.15（令行禁止）、联邦 ×0.85（成员自治，各打各的）。
            boost *= GetGovernment(kingdom).ArmyBoostScale;
            boost *= MilitaryStanceBoost(GetState(kingdom));    // 案二 §九（2026-10-03）：派系军事权重（主战 ×1.2／主和 ×0.8，影响力加权）

            // 玩家点名了具体据点：命中的那一处再乘一层专注加成，让兵力真正集中过去；
            // 同类型的其余据点仍保留类型加成——若除点名目标外一律不给分，
            // 点名目标一旦被重兵守死，其余部队将无处可打、战线僵死。
            // ⚠️ **P1-3（2026-10-01 交叉审核）**：点名自 2026-09-28 起已是**多选**
            // （`ApplyNamedTargets` 写入全部；界面注明"可多选"）——原先此处用单数 `TargetSettlement`
            // （＝`TargetSettlements.FirstOrDefault()`）⇒ **只有第一座**吃到专注加成，
            // 界面说"点名三座城"、兵力却只向第一座集中，而账本要求**全部达成**才算完成 ⇒ 战线拖长。
            if (res.TargetSettlements != null && res.TargetSettlements.Count > 0)
            {
                return res.TargetSettlements.Contains(settlement)
                    ? boost * FocusedTargetMultiplier
                    : (KindMatches(res.Level, settlement, missionType) ? boost : 1f);
            }

            // 国家行为规则（变更案 §5）：该国偏好的矛头类型再加权一次
            // （库赛特偏爱村镇、南帝国/西帝国偏爱城市、巴旦尼亚偏爱城堡）
            float cultureBoost = StrategicCultureFactory.PreferredTargetBoost(kingdom, settlement);

            // 未点名具体目标：沿用按"矛头类型"加成的既有逻辑（由 AI 在同类据点中自选）
            return (KindMatches(res.Level, settlement, missionType) ? boost : 1f) * cultureBoost;
        }

        /// <summary>
        /// 该据点是否属于该等级所指的矛头类型——决定能否享受类型加成。
        /// 与 DraftGenerator.TargetKindOf 的映射保持一致（骚扰→村镇、袭击→城堡、远征→城市、大远征→全国）。
        /// </summary>
        private static bool KindMatches(MobilizationLevel level, Settlement settlement, Army.ArmyTypes missionType)
        {
            if (settlement == null) return false;
            switch (level)
            {
                case MobilizationLevel.Harass:            // 村镇：仅劫掠村庄
                    return missionType == Army.ArmyTypes.Raider && settlement.IsVillage;
                case MobilizationLevel.Raid:              // 城堡：仅围攻城堡
                    return missionType == Army.ArmyTypes.Besieger && settlement.IsCastle;
                case MobilizationLevel.Expedition:        // 城市：仅围攻城镇
                    return missionType == Army.ArmyTypes.Besieger && settlement.IsTown;
                case MobilizationLevel.GreatExpedition:   // 国家：全面进攻该王国任意据点
                    return true;
                default:
                    return false;
            }
        }
    }
}
