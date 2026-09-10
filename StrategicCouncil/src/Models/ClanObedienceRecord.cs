using System.Collections.Generic;

namespace CalradiaRoundtable.Models
{
    /// <summary>私人行为类型：状态管理器触发后通过事件广播，下游 MOD 负责演绎（蓝图 §4.4、§7）。</summary>
    public enum PrivateActionType
    {
        BurnVillage,   // 烧村
        Ambush,        // 伏击
        PrivatePact    // 私盟
    }

    /// <summary>
    /// 家族不忠记录：不忠值 >=5 触发叛国预警（蓝图 §3.3、§4.4）。
    /// </summary>
    public class ClanObedienceRecord
    {
        public string ClanId { get; set; }
        public float DisloyaltyScore { get; set; } // 0-10，>=5 触发预警
        public List<ViolationEntry> Violations { get; set; } = new List<ViolationEntry>();
        public float PersonalImpulseValue { get; set; } // 私人战争冲动值
        public int PrivateActionCooldown { get; set; } // 私人行为触发后的冷却天数（避免每日刷屏）
    }

    /// <summary>违约明细条目。</summary>
    public class ViolationEntry
    {
        public string Description { get; set; }
        public float Severity { get; set; }
    }
}
