using System;
using System.Collections.Generic;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **玩家君主的「不忠越线 ⇒ 是否褫夺封地」确认页**（**2026-11-01 用户口径**）。
    ///
    /// 背景：`StateManager.ApplyTreasonConsequence` 旧行为是**自动**把不忠 ≥ 8 的家族的一处封地
    /// 抄归王室。用户要求玩家当君主时不代决：
    /// `弹一个提示，XX家族不忠到XX，是否褫夺封地，然后给个是/否选项，是就褫夺，否就取消`。
    ///
    /// **分工**：Core 的 <see cref="TreasonDecisionQueue"/> 只登记待裁；本类每帧取队首装配
    /// `M2ChoiceRequest`（与 `ConsentAsk` 同构：屏忙／战斗对话时原地等，不消耗请求）。
    /// 玩家点头 ⇒ `StateManager.AcceptTreasonDecision`；摇头／ESC ⇒ `DeclineTreasonDecision`
    /// （保留封地、记 30 天冷却）。
    ///
    /// ⚠️ 不新造 prefab：复用 `M2ChoiceScreen` 的既有两行制与按钮（指北扩散期纪律）。
    /// </summary>
    public static class TreasonAsk
    {
        /// <summary>当前这条是否已交给选择界面（等它闭环）。</summary>
        private static bool _showing;

        /// <summary>下次允许尝试交出的时刻（毫秒）——防每帧重试把日志刷爆。</summary>
        private static int _nextAttemptMs;

        /// <summary>由 `RoundtableSubModule.OnApplicationTick` 每帧驱动。</summary>
        public static void Tick()
        {
            if (_showing)
            {
                // 正常路径由 OnConfirm/OnCancel 复位；这里防"屏被外部摘掉却没走回调"的残留。
                if (!M2ChoiceScreen.IsOpen) _showing = false;
                return;
            }

            var pending = TreasonDecisionQueue.Pending;
            if (pending.Count == 0) return;
            if (M2ChoiceScreen.IsOpen) return;                       // 别的入口正开着屏 ⇒ 等
            if (!M2LayerHost.IsHostAllowedNow()) return;             // 战斗／对话／菜单 ⇒ 原地等
            if (Environment.TickCount < _nextAttemptMs) return;      // 重试节流

            _nextAttemptMs = Environment.TickCount + 1000;

            var decision = pending[0];
            int before = M2ChoiceScreen.AcceptedCount;
            M2ChoiceScreen.Request(BuildRequest(decision));
            if (M2ChoiceScreen.AcceptedCount != before)
            {
                _showing = true;
                RoundtableDiagnostics.LogError(
                    $"[褫夺·裁决] 已弹确认页：{decision.Clan?.Name} 不忠 {decision.Disloyalty:F1}"
                    + $"｜封地「{decision.Settlement?.Name}」");
            }
            else
            {
                RoundtableDiagnostics.LogError("[褫夺·裁决] 确认页暂时交不出去（选择界面忙）⇒ 稍后重试");
            }
        }

        private static M2ChoiceRequest BuildRequest(TreasonDecisionQueue.Decision decision)
        {
            string clanName = decision.Clan?.Name?.ToString() ?? "?";
            string fiefName = decision.Settlement?.Name?.ToString() ?? "?";
            float score = decision.Disloyalty;
            float threshold = StateManager.DisloyaltyFiefThreshold;
            int cooldown = StateManager.TreasonAskCooldownDays;

            return new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 褫夺 · 定夺", "Privy Council - Confiscation"),
                HeadLine = Localizer.Pick(
                    $"{clanName} 不忠已达 {score:F1}（门槛 {threshold:F0}）：是否褫夺其封地「{fiefName}」收归王室？",
                    $"{clanName} has reached disloyalty {score:F1} (threshold {threshold:F0}). "
                    + $"Confiscate the fief \"{fiefName}\" for the crown?"),
                FootNote = Localizer.Pick(
                    "是 ⇒ 立即收地（其不忠回落 3.0，不另扣关系与君恩）；"
                    + $"否 ⇒ 保留封地，{cooldown} 天内不再就同一家族追问。ESC＝暂不裁决（同\"否\"）。",
                    "Yes: the fief is taken at once (disloyalty falls by 3.0; no extra relation or favour penalty). "
                    + $"No: the fief stays and the same house is not asked again for {cooldown} days. ESC counts as No."),
                Items = new List<M2ChoiceItem>
                {
                    new M2ChoiceItem("yes",
                        Localizer.Pick("褫夺封地", "Confiscate"),
                        Localizer.Pick($"「{fiefName}」收归王室", $"\"{fiefName}\" goes to the crown"),
                        true, null,
                        Localizer.Pick(
                            $"立即把「{fiefName}」收归王室；{clanName} 的不忠回落 3.0（不另扣关系与君恩）。",
                            $"The fief is transferred to the crown; disloyalty falls by 3.0.")),
                    new M2ChoiceItem("no",
                        Localizer.Pick("暂不褫夺", "Leave it"),
                        Localizer.Pick("保留封地，不扣不忠", "Keep the fief, no penalty"),
                        true, null,
                        Localizer.Pick(
                            $"本次不没收封地，也不扣其不忠；{cooldown} 天内不再就同一家族追问。",
                            $"No confiscation and no penalty; the same house is not asked again for {cooldown} days.")),
                },
                PrimaryLabel = Localizer.Pick("裁决", "Decide"),
                // 只有「是／否」两行：不额外给第三个"暂不裁决"按钮（ESC 仍等于"否"，见 FootNote）。
                ShowCancel = false,
                LogTag = "[褫夺·裁决]",
                OnConfirm = ids =>
                {
                    _showing = false;
                    if (ids == null || ids.Count == 0) return;
                    if (ids[0] == "yes") StateManager.AcceptTreasonDecision(decision);
                    else StateManager.DeclineTreasonDecision(decision);
                },
                OnCancel = () =>
                {
                    _showing = false;
                    StateManager.DeclineTreasonDecision(decision);
                },
            };
        }

        /// <summary>换局复位（见 `RoundtableSessionReset`）。</summary>
        public static void ResetSessionStatics()
        {
            _showing = false;
            _nextAttemptMs = 0;
        }
    }
}
