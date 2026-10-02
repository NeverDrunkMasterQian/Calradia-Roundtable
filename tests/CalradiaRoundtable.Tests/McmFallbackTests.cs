using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **MCM 未就绪时的兜底口径**（2026-10-02 立）。
    ///
    /// `audit-tables.ps1` 的 [I] 在**源码层**断言"`Instance?.X ?? N` 的 N == 设置类里声明的默认值"；
    /// 这里断言**运行期真的走那条兜底分支**、且算出来的量是对的 —— 两层合起来才证明
    /// "面板没加载 / 被关掉时，玩家的口径不变"（兜底值静默漂移是本 MOD 的真实事故类型）。
    ///
    /// 测试进程里 MCM 没有初始化 ⇒ `RoundtableSettings.Instance` 为 null 或为默认实例，
    /// 两种情况算出的值相同（默认 10 → 10/100），故断言是稳的。
    /// </summary>
    public class McmFallbackTests
    {
        [Fact]
        public void Bid_wealth_ratio_falls_back_to_one_tenth_of_wealth()
        {
            Assert.Equal(0.1f, FiefAuctionEngine.BidWealthRatio, 4);
        }

        [Fact]
        public void Bid_min_gold_falls_back_to_zero()
        {
            Assert.Equal(0, FiefAuctionEngine.BidMinGold);
        }

        [Fact]
        public void Bid_wealth_ratio_is_a_sane_fraction()
        {
            Assert.InRange(FiefAuctionEngine.BidWealthRatio, 0.0001f, 1f);
        }
    }
}
