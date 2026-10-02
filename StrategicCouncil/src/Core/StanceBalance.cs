using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 档位跷跷板（**变更案-2026-09-23-档位跷跷板.md**）——**唯一数据源**。
    ///
    /// 设计：六个动员档位不再是"单纯递增的代价表"，而是一根平衡木——
    ///   内政（繁荣 / 忠诚 / 治安 / 民兵 / 属村户数）与军事（军团规模 / 进攻性）互为两端的跷跷板，
    ///   **骚扰为中轴（刻度 0，全零）**：往建设端走内政越高、战力越低；往远征端走反过来。
    ///   **大远征在跷跷板之外**：它是非常态的总动员，各项代价仍极高，但民兵反向暴涨。
    ///
    /// ⚠️ 本表是**唯一**来源（代码规范 §六）：`StateManager`（每日结算）、`MobilizationPatches`
    ///   （军团规模）、界面预览与文案一律读这里，**禁止**在任何下游再写第二份 switch。
    ///
    /// 数值依据（2026-09-23 反编译实证，1.5.2 `TaleWorlds.CampaignSystem.dll`）：
    ///   · 城镇原生繁荣日增上限 = **+6**，且只在繁荣 &lt;1500 时拿得到；1500~6000 区间几乎只剩粮食项；
    ///   · **城堡**拿不到住房分档（被 `if (fortification.IsTown)` 挡掉）⇒ 城堡原生日增仅 0~2；
    ///   · 村庄户数原生：≥600 户时仅 **+0.2/天**，被劫掠还 −1；
    ///   · 民兵原生退役项 `−民兵 × 2.5%/天` ⇒ **平衡点 = (2 + 繁荣/1000 + 加成) / 0.025**，
    ///     即「每 +1/天 ≈ 稳态 +40 民兵」；
    ///   · 忠诚阈值 75（&gt;75 且有余粮 → 繁荣 +0.5）/ 25（≤25 → 繁荣 −1）⇒ 下限不得低于 30。
    /// </summary>
    public static class StanceBalance
    {
        // ── 刻度（中轴 = 骚扰 = 0；大远征另算，不在跷跷板上）────────────────────

        /// <summary>跷跷板刻度：−2 建设 … 0 骚扰（中轴）… +2 远征；大远征 +3（跷跷板外）。</summary>
        public static int Tick(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => -2,
            MobilizationLevel.Defend => -1,
            MobilizationLevel.Harass => 0,
            MobilizationLevel.Raid => 1,
            MobilizationLevel.Expedition => 2,
            MobilizationLevel.GreatExpedition => 3,
            _ => 0,
        };

        /// <summary>是否为"内政档"（有正的内政增益）——界面标注与 AI 判分用。</summary>
        public static bool IsCivicStance(MobilizationLevel level) => ProsperityPerDay(level) > 0f;

        /// <summary>是否为"军事档"（军团规模高于中轴）——同上。</summary>
        public static bool IsMilitaryStance(MobilizationLevel level) => ArmySizeFactor(level) > 1f;

        // ── 内政侧：每日增量（正 = 增益，负 = 损耗；整体再乘 MCM「动员代价强度」）──

        /// <summary>每日繁荣增量（每块封地）。建设 +6 = 原生城镇日增上限，不会凭空超车。</summary>
        public static float ProsperityPerDay(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => 6f,
            MobilizationLevel.Defend => 3f,
            MobilizationLevel.Harass => 0f,          // 中轴：全零
            MobilizationLevel.Raid => -5f,
            MobilizationLevel.Expedition => -15f,    // 用户 2026-09-23 定：−20 降得太快
            MobilizationLevel.GreatExpedition => -60f,
            _ => 0f,
        };

        /// <summary>每日忠诚增量。中轴归零；下限见 <see cref="LoyaltyFloor"/>。</summary>
        public static float LoyaltyPerDay(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => 0.50f,
            MobilizationLevel.Defend => 0.25f,
            MobilizationLevel.Harass => 0f,
            MobilizationLevel.Raid => -0.25f,
            MobilizationLevel.Expedition => -0.60f,
            MobilizationLevel.GreatExpedition => -0.60f,
            _ => 0f,
        };

        /// <summary>每日治安增量。</summary>
        public static float SecurityPerDay(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => 0.50f,
            MobilizationLevel.Defend => 0.25f,
            MobilizationLevel.Harass => 0f,
            MobilizationLevel.Raid => -0.30f,
            MobilizationLevel.Expedition => -0.70f,
            MobilizationLevel.GreatExpedition => -0.70f,
            _ => 0f,
        };

        /// <summary>
        /// 每日民兵增量（每块封地）。
        /// 用户 2026-09-23 定策：**大远征为 +10**（其余代价已极高，民兵不能再削，反而要倾国动员）。
        /// 稳态换算：+1/天 ≈ +40 民兵（退役项 2.5%/天）。民兵**不设人工上限**，由退役项自平衡。
        /// </summary>
        public static float MilitiaPerDay(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => 2f,
            MobilizationLevel.Defend => 1f,
            MobilizationLevel.Harass => 0f,
            MobilizationLevel.Raid => -1f,
            MobilizationLevel.Expedition => -2f,
            MobilizationLevel.GreatExpedition => 10f,
            _ => 0f,
        };

        /// <summary>
        /// 每日属村户数增量（每座属村）。
        /// 用户 2026-09-23 定策：**+3 / +2 / 0 / −1 / −2**（原拟 ±0.3~1.0 太保守）——
        /// 原生村庄 ≥600 户时只有 +0.2/天、被烧过的村子更是负增长，不给够量"建设"就没有意义。
        /// </summary>
        public static float HearthPerDay(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => 3f,
            MobilizationLevel.Defend => 2f,
            MobilizationLevel.Harass => 0f,
            MobilizationLevel.Raid => -1f,
            MobilizationLevel.Expedition => -2f,
            MobilizationLevel.GreatExpedition => -3f,
            _ => 0f,
        };

        // ── 软顶与下限（变更案 §2）────────────────────────────────────────────
        //
        // 正增益**必须封顶**：原生模型挡不住我们——城镇繁荣 >6000 只有 −1 的反向项，
        // +6/天 会把全图城镇推到无限繁荣。故内政侧只做"单侧限位"：
        //   增益不越过软顶；损耗不击穿下限；**已在上限之上的既有值不因增益被拉回**
        //   （否则"建设"反而会削掉原生已长成的繁荣，属反向 bug）。

        public const float TownProsperityCap = 6000f;    // 原生住房项 >6000 转负 ⇒ 原生自然上限带
        public const float CastleProsperityCap = 3000f;  // 城堡原生无住房项、体量更小
        public const float TownProsperityFloor = 500f;
        public const float CastleProsperityFloor = 300f;
        public const float LoyaltySecurityCap = 100f;    // 原生满值
        public const float HearthCap = 1200f;            // 给"被烧过的村子"留足恢复空间，但不无限长
        public const float HearthFloor = 10f;            // 原生下限（Village.DailyTick: Hearth < 10 ⇒ 10）

        /// <summary>
        /// 忠诚下限 30（**原为 15，本次一并订正**）：原生在忠诚 ≤25 时给繁荣 −1、≤50 起贪腐，
        /// 15 等于把城市永久钉在原生惩罚带里。
        /// </summary>
        public const float LoyaltyFloor = 30f;
        public const float SecurityFloor = 30f;

        // ── 军事侧（与内政严格反比；军团规模沿用 2026-09-12 现值，行为不变）──────

        /// <summary>
        /// 动员等级 → 领主野战部队"队伍规模上限"系数。
        /// 原实现位于 <c>HarmonyPatches/MobilizationPatches.PartySizeLimitPatch.MobilizationFactor</c>，
        /// 2026-09-23 收拢到本表（**取值一字未改**，纯搬移）。
        /// </summary>
        public static float ArmySizeFactor(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => 0.8f,
            MobilizationLevel.Defend => 0.9f,
            MobilizationLevel.Harass => 1.0f,
            MobilizationLevel.Raid => 1.30f,
            MobilizationLevel.Expedition => 1.60f,
            MobilizationLevel.GreatExpedition => 2.00f,
            _ => 1.0f,
        };

        /// <summary>
        /// 军事权重 ∈[0,1]：**线性映射 —— 建设端 0 ／ 中轴 0.5 ／ 远征端 1**（大远征按远征端取满）。
        /// `(clamp(Tick, −2, 2) + 2) / 4` ⇒ Build 0 / Defend 0.25 / Harass 0.5 / Raid 0.75 / Expedition 1 / GreatExpedition 1。
        ///
        /// **2026-10-02 用户拍板（方案 A：线性）**：原实现 `clamp(Tick, 0, 2) / 2` 把
        /// Build / Defend / Harass **三档全塌成 0**（只对 ≥0 的刻度敏感），与"中轴 0.5、逐档等距"的文档口径不符
        /// —— 由测试网里那条被 `Skip` 的"已知差距"用例发现，用户裁定改实现。
        /// ⚠️ **现状**：`MilitaryWeight` / `CivicWeight` 目前**没有生产调用点**（AI 判分尚未接线）⇒
        /// 本次改实现**不改变任何既有行为**；接线前的口径由 `StanceBalanceTests` 固定（该用例已转正）。
        /// </summary>
        public static float MilitaryWeight(MobilizationLevel level)
        {
            int t = Tick(level);
            if (t < -2) t = -2;
            if (t > 2) t = 2;                 // 大远征（+3）按远征端取满
            return (t + 2) / 4f;
        }

        /// <summary>内政权重 ∈[0,1]：与 <see cref="MilitaryWeight"/> 互为镜像（跷跷板的两端）。</summary>
        public static float CivicWeight(MobilizationLevel level) => 1f - MilitaryWeight(level);
    }
}
