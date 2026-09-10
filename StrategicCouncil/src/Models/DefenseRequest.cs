using System;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 协防请求（2026-09-09 新增，⑨）：封臣（或 AI 家族）在其据点遭敌威胁时，
    /// 向王国内**其他合格家族**请求协防。
    ///
    /// 2026-09-10 改制为**家族互助 + 民兵调动**：被请求方不限于统治家族；
    /// 批准后由出兵家族从自家城池抽出民兵进驻求援据点（拆东墙补西墙），
    /// 请求方按"1 民兵 = 10 第纳尔 = 1 影响力"混合支付给出兵各方。
    ///
    /// 运行期状态，不进存档（下次威胁出现会重新生成）。
    /// </summary>
    public class DefenseRequest
    {
        /// <summary>请求方家族（通常是被威胁据点的领主家族）的 StringId。</summary>
        public string RequestingClanId { get; set; }

        /// <summary>
        /// 被请求出兵的家族 StringId（2026-09-10 改制）。
        ///
        /// 协防是**家族对家族**的互助，**被请求方不限于统治家族**：
        /// 王国内凡符合要求的家族（有钱 / 有影响力 / 领地安全且兵力充足）都可以被请求。
        /// 早前误按"王室出兵"实现，等于把互助变成了君主的恩赐，与"封臣之间也会互相帮衬"的实情不符。
        /// </summary>
        public string ProviderClanId { get; set; }

        /// <summary>被请求协防的据点 StringId。</summary>
        public string SettlementId { get; set; }

        /// <summary>请求提出的游戏内天数（CampaignTime.Now.ToDays）。</summary>
        public int Day { get; set; }

        /// <summary>是否已裁定（批准/驳回/威胁解除）。裁定后不再重复询问。</summary>
        public bool Resolved { get; set; }
    }
}
