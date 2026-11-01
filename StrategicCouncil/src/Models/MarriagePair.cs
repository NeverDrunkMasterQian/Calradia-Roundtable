using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// **一条可办的婚配推荐**（**2026-11-01**，运行期对象，不落盘）：
    /// 具体到"哪家的谁 × 哪家的谁"，带总分与拆分明细，供媒人台批量撮合与自动媒官取第一名。
    ///
    /// ⚠️ 只由 `MatchmakingEngine.BuildRecommendedPairs` 构造；不存档（人物/家族一变就应重算）。
    /// </summary>
    public class MarriagePair
    {
        public Clan A { get; set; }
        public Clan B { get; set; }
        public Hero HA { get; set; }
        public Hero HB { get; set; }

        /// <summary>两家意愿（`MatchWillingness`；均 ≥0 才会进推荐）。</summary>
        public int WillA { get; set; }
        public int WillB { get; set; }

        /// <summary>两家当前关系（原值，供 UI 显示）。</summary>
        public int Relation { get; set; }

        public int DoorScore { get; set; }
        public int CultureScore { get; set; }
        public int RelationScore { get; set; }
        public int AgeScore { get; set; }
        public int UrgeScore { get; set; }
        public int TotalScore { get; set; }

        /// <summary>媒人台的选择标识：`pair:&lt;A HeroId&gt;|&lt;B HeroId&gt;`。</summary>
        public string PairId => "pair:" + (HA?.StringId ?? "") + "|" + (HB?.StringId ?? "");
    }
}
