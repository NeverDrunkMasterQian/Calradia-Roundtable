using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **九国初始政体归属**（**2026-10-05 用户逐国定案**）——
    /// 这个坑已经踩过**两次**：`Kingdom.StringId` 写错 ⇒ 查表落空 ⇒ **静默**回落"无（未启用）"，
    /// 界面只写"无"、日志只写"文化 100.0"，玩家只会以为开关没开（来龙去脉见 `代码规范.md` §十三·D）。
    /// 本测试把**九个键与四档归属钉死**：以后改表若写错键、或改错档，`dotnet test` 直接红。
    ///
    /// ⚠️ 只测"**键 → 档案**"这一层（纯字典查表，**不需要游戏运行**）；真实 id 的真值以**实机日志**为准
    /// （`[政体·分配] …id=empire_s…`）。`StrategicCultureFactory` 需 `Kingdom` 实例 ⇒ 不在此测。
    /// </summary>
    public class GovernmentAssignmentTests
    {
        [Theory]
        [InlineData("empire_s", GovernmentType.Autocracy)]   // 南帝国：拉盖亚＝前任皇帝遗孀 ⇒ 专制
        [InlineData("empire", GovernmentType.Senate)]        // 北帝国：元老院议事 ⇒ 共和
        [InlineData("empire_w", GovernmentType.Oligarchy)]   // 西帝国：加里俄斯军头起家 ⇒ 寡头
        [InlineData("battania", GovernmentType.Autocracy)]   // 巴旦尼亚：名义至高王、仍能指挥封臣 ⇒ 专制（2026-10-05 改）
        [InlineData("sturgia", GovernmentType.Autocracy)]    // 斯特吉亚：朗瓦德对封臣的控制不错 ⇒ 专制（维持）
        [InlineData("khuzait", GovernmentType.Oligarchy)]    // 库赛特：部族容忍蒙楚格只因他够强 ⇒ 寡头（2026-10-05 改）
        [InlineData("vlandia", GovernmentType.Oligarchy)]    // 瓦兰迪亚：德泰尔一辈子在控制寡头 ⇒ 寡头（2026-10-05 改）
        [InlineData("aserai", GovernmentType.Federation)]    // 阿塞莱：松散的散装国家 ⇒ 联邦（2026-10-05 改）
        [InlineData("nord", GovernmentType.Federation)]      // 诺德：雅尔不甘愿成为王国 ⇒ 联邦（维持）
        public void Nine_kingdoms_carry_their_decided_government(string kingdomId, GovernmentType expected)
        {
            var gov = GovernmentTypes.Of(kingdomId);
            Assert.Equal(expected, gov.Type);
            // 不许落进"无（未启用）"——那正是"键写错"的静默症状
            Assert.NotEqual(GovernmentTypes.Neutral.Name, gov.Name);
        }

        [Fact]
        public void Both_empires_and_six_kingdoms_are_covered()
        {
            // 目标总数：9 个王国**全部**在表内（3 帝国 ＋ 6 王国）
            string[] ids = { "empire_s", "empire", "empire_w",
                             "battania", "sturgia", "khuzait", "vlandia", "aserai", "nord" };
            foreach (var id in ids)
                Assert.NotEqual(GovernmentTypes.Neutral.Name, GovernmentTypes.Of(id).Name);
        }

        [Fact]
        public void Unknown_or_old_keys_fall_back_to_neutral()
        {
            // 未收录 ⇒ Neutral（＝一切取中立值，与未引入政体系统逐字一致）
            Assert.Equal(GovernmentTypes.Neutral.Name, GovernmentTypes.Of("no_such_kingdom").Name);
            // **两次写错的旧键**：必须落进 Neutral —— 若哪天这些又"能用"了，说明表被改回错键
            Assert.Equal(GovernmentTypes.Neutral.Name, GovernmentTypes.Of("southern_empire").Name);
            Assert.Equal(GovernmentTypes.Neutral.Name, GovernmentTypes.Of("northern_empire").Name);
            Assert.Equal(GovernmentTypes.Neutral.Name, GovernmentTypes.Of("western_empire").Name);
            Assert.Equal(GovernmentTypes.Neutral.Name, GovernmentTypes.Of("empire_south").Name);
            Assert.Equal(GovernmentTypes.Neutral.Name, GovernmentTypes.Of("empire_north").Name);
            Assert.Equal(GovernmentTypes.Neutral.Name, GovernmentTypes.Of("empire_west").Name);
        }
    }
}
