using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 领主提案：某个家族在圆桌会议上提出的战略主张，即该家族的"个人最优解"（蓝图 §4.1 第二步）。
    /// 提案由家族性格权重与草案画像的契合度决定——勇武者好战、算计者图利、仁慈者主守，
    /// 同一国情下不同贵族会提出截然不同的方案，这正是"本我-自我-超我博弈"落进圆桌会议的地方。
    /// </summary>
    public class RoundtableProposal
    {
        public string ClanId { get; set; }

        /// <summary>该家族主张的动员等级。</summary>
        public MobilizationLevel Level { get; set; }

        /// <summary>进攻性提案的目标王国；非进攻性提案为 null。</summary>
        public Kingdom TargetKingdom { get; set; }
    }
}
