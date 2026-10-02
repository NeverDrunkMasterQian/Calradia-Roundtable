using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **协防关系层**（2026-10-02 第 1 批 · 案二 §四）的运行期测试。
    ///
    /// 该层被刻意写成**纯函数**（布尔 → 倍率/罚则），故能在游戏外全量穷举 ——
    /// 这正是"先把口径抽成纯函数、再由调用点翻译游戏对象"的收益（对比 `ClanFoundationTests` 里
    /// 那批**必须游戏上下文**的用例）。
    ///
    /// 断言只写**优先级与方向**（盟约 &gt; 派系；敌对免账；同派轻罚），具体数值由门禁 `[M]` 守。
    /// </summary>
    public class ReliefRelationLayerTests
    {
        [Fact]
        public void Pact_beats_faction_even_when_factions_are_hostile()
        {
            // **私盟 > 派系**（案二地基）：有盟约 ⇒ 走盟约档，绝不落到"直拒"
            Assert.Equal(ReliefRelationLayer.PactReliefBonus,
                ReliefRelationLayer.FactorFor(hasPact: true, sameFaction: true, hostileFactions: true));
            Assert.False(ReliefRelationLayer.IsDirectRefusal(true, true, true));
        }

        [Fact]
        public void Each_tier_maps_to_its_factor()
        {
            Assert.Equal(ReliefRelationLayer.PactReliefBonus, ReliefRelationLayer.FactorFor(true, false, false));
            Assert.Equal(ReliefRelationLayer.SameFactionReliefBonus, ReliefRelationLayer.FactorFor(false, true, false));
            Assert.Equal(1f, ReliefRelationLayer.FactorFor(false, false, false));
        }

        [Fact]
        public void Hostile_faction_refuses_outright_when_there_is_no_pact()
        {
            Assert.Equal(0f, ReliefRelationLayer.FactorFor(false, false, true));
            Assert.True(ReliefRelationLayer.IsDirectRefusal(false, false, true));
        }

        [Fact]
        public void Pact_bonus_is_clearly_above_the_same_faction_bonus()
        {
            // "加成只差 4%"的教训：两级必须拉开量级（案二 §四）
            Assert.True(ReliefRelationLayer.PactReliefBonus - ReliefRelationLayer.SameFactionReliefBonus >= 0.2f,
                "盟约档与同派档的差距必须肉眼可辨（防两级同质化）");
            Assert.True(ReliefRelationLayer.SameFactionReliefBonus > 1f);
        }

        [Fact]
        public void Refusal_penalty_layers_and_the_unknown_case_defers_to_the_caller()
        {
            Assert.Equal(ReliefRelationLayer.AllyRefusalRelationPenalty,
                ReliefRelationLayer.RefusalRelationPenalty(hasPact: true, sameFaction: false, hostileFactions: false));

            Assert.Equal(ReliefRelationLayer.SameFactionRefusalRelationPenalty,
                ReliefRelationLayer.RefusalRelationPenalty(false, true, false));

            Assert.Equal(0, ReliefRelationLayer.RefusalRelationPenalty(false, false, true));   // 敌对：全免

            Assert.Null(ReliefRelationLayer.RefusalRelationPenalty(false, false, false));      // 无关：沿用既有常量
        }

        [Fact]
        public void Ally_penalty_is_never_lighter_than_the_same_faction_one()
        {
            Assert.True(ReliefRelationLayer.AllyRefusalRelationPenalty
                        >= ReliefRelationLayer.SameFactionRefusalRelationPenalty);
        }
    }
}
