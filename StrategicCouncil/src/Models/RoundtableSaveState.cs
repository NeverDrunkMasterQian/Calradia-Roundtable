using System.Collections.Generic;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 选择性持久化的王国快照（变更案 §7.1，P4）。
    ///
    /// 刻意做成**只含值类型/字符串的扁平 DTO**，而不是把 KingdomState 整个丢给存档系统：
    /// KingdomState 混装了 List&lt;Kingdom&gt;、Dictionary&lt;string, FiefAuctionState&gt; 这类复杂成员，
    /// 一旦走对象图序列化，就会命中"容器缺容器定义 → 反序列化原地死循环"的老雷
    /// （v1.1.2「模组不匹配」弹窗后点"是"即卡死的元凶；非异常，try-catch 拦不住）。
    /// 扁平快照只带若干 float/int/string 与两个简单 List，所需容器定义可枚举、可注册，
    /// 于是把这一类风险从根上排除——这正是「选择性」三字的落点：
    /// 只持久化真正跨会话有意义的状态，且只用最不容易炸的方式持久化。
    ///
    /// 对象图引用（Kingdom / Settlement）一律降级为 StringId，读档时再解析：
    /// 存档里只放 ID，热拔插与跨版本都不会留下悬引用。
    /// </summary>
    public class RoundtableSaveState
    {
        public string KingdomId { get; set; }

        // —— 国民度（变更案 §四）——
        public float WarFatigue { get; set; }
        public float DiplomaticEnmity { get; set; }
        public float FiscalOverdraft { get; set; }
        public float PublicWeariness { get; set; }

        // —— 当前决议（变更案 §7.1）——
        public bool HasResolution { get; set; }
        public int ResolutionLevel { get; set; }       // (int)MobilizationLevel
        public string TargetKingdomId { get; set; }
        public string TargetSettlementId { get; set; }
        public int ResolutionStartDay { get; set; }    // 大远征三年上限的计时起点
        public float ResolutionPassedScore { get; set; }

        // —— 开会计时（变更案 §7.1 未列，但同理需要连续，否则计时基准丢失）——
        // 重开冷却与和平兜底间隔都以 CouncilDay 为计时起点；不持久化会让读档后
        // 「today - 0 >= 冷却」恒成立，导致一读档就立刻重开会（或立刻触发和平兜底会议）。
        public int CouncilDay { get; set; }

        // —— 军功贷款（变更案 §2、§7.1）——
        public List<RoundtableLoanSnapshot> Loans { get; set; } = new List<RoundtableLoanSnapshot>();

        // —— 家族不忠记录（原设计即随存档，SaveDefiner 早已为其注册容器）——
        public List<ClanObedienceRecord> ObedienceRecords { get; set; } = new List<ClanObedienceRecord>();
    }

    /// <summary>
    /// 军功贷款的持久化快照（变更案 §2、§7.1）：字段与 <see cref="FiefLoanRecord"/> 一一对应，
    /// 但不附带 <c>Remaining</c> 计算属性——它是派生的，读档时由 LoanAmount-RepaidAmount 自然还原。
    /// </summary>
    public class RoundtableLoanSnapshot
    {
        public string ClanId { get; set; }
        public string SettlementId { get; set; }
        public int LoanAmount { get; set; }
        public int RepaidAmount { get; set; }
        public int StartDay { get; set; }
        public int TermDays { get; set; }
        public float InterestRate { get; set; }
    }
}
