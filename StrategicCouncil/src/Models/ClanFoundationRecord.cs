using System.Collections.Generic;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 「立族记录」扁平 DTO（2026-09-21 · P3b · 变更案《立族稿》§六）。
    ///
    /// **为什么只需记这些**：新家族本身是**原生对象**，由原生存档系统保存（`Clan` 有自己的
    /// `[SaveableField]`）；MOD 只需要存**自己那份记录**——谁发起、建出了谁、迁了谁、注入了谁、
    /// 给了哪块地。它的用途只有两个：**事后追溯**（出问题时能查"这个家族是怎么来的"）与
    /// **验收读数**（§8.2 要查 `Tier` / 成员数 / 封地归属）。
    ///
    /// ⚠️ **成员仅 `string` / `int`**：与 <see cref="ClanMotionRecord"/> 同规——
    /// 挂 `Hero` / `Clan` 进存档会在读档时绑定到已失效的引用，且容器定义稍缺就陷入
    /// **反序列化死循环**（`RoundtableSaveDefiner` 头注释里那次的教训）。
    /// </summary>
    public class ClanFoundationRecord
    {
        /// <summary>新家族的 `StringId`（`Clan.GetStringId` 可回查）。</summary>
        [SaveableProperty(1)] public string NewClanId { get; set; } = "";

        /// <summary>**来源**家族 `StringId`（A 路径 = 被分家的原家族；B 路径 = 玩家家族）。</summary>
        [SaveableProperty(2)] public string SourceClanId { get; set; } = "";

        /// <summary>新家族的第一任族长（主候选）`Hero.StringId`。</summary>
        [SaveableProperty(3)] public string LeaderHeroId { get; set; } = "";

        /// <summary>随迁成员 `Hero.StringId` 列表（§4.4.2 ⑧ 的执行结果）。</summary>
        [SaveableProperty(4)] public List<string> MigratedMemberIds { get; set; } = new List<string>();

        /// <summary>注入的 **3 名定制 NPC** 的 `Hero.StringId` 列表（§4.8 ⑨ 的执行结果）。</summary>
        [SaveableProperty(5)] public List<string> InjectedNpcIds { get; set; } = new List<string>();

        /// <summary>划拨给新家族的封地 `Settlement.StringId`（§4.9 ⑭）。</summary>
        [SaveableProperty(6)] public string GrantedSettlementId { get; set; } = "";

        /// <summary>成立日（绝对纪元天 `CampaignTime.Now.ToDays`）。</summary>
        [SaveableProperty(7)] public int FoundedDay { get; set; }

        /// <summary>成立时设定的 `Clan.Tier`（口径 7 要求 **2**；记下来便于事后查回归）。</summary>
        [SaveableProperty(8)] public int Tier { get; set; }

        /// <summary>溯源：由哪条**动议**执行而来（与 `ClanMotionRecord.Id` 对应）。</summary>
        [SaveableProperty(9)] public string MotionId { get; set; } = "";

        /// <summary>成立时新家族的成年成员数（**验收读数**：口径一要求 ≥ 3，§8.2 要查它）。</summary>
        [SaveableProperty(10)] public int AdultCountAtFounding { get; set; }

        /// <summary>
        /// 成立时**所属王国**的 `StringId`（**2026-09-26 新增**，`保存` 序号 11）。
        ///
        /// 用途单一：**立族限速**（`ClanFoundationEngine.FoundRateLimitDays`）——"**同一王国**在 N 天内
        /// 已成立过新家族就不再产出 AI 立族动议"要按**成立当时**的王国计数。
        /// ⚠️ 不能拿 `newClan.Kingdom` 现算：家族**后来可能退盟 / 转投**，那会让限速判据随时间漂移
        /// （同一份存档两次求值结果不同 = 违反"同一存档可复现"）。
        /// ⚠️ 旧档 / 旧记录里本字段为空串 ⇒ 限速判据**跳过**它（等价于"不计入"），不会误限。
        /// </summary>
        [SaveableProperty(11)] public string KingdomIdAtFounding { get; set; } = "";

        /// <summary>
        /// **性格已按新口径处理过**的定制 NPC `Hero.StringId` 列表（**2026-10-01 新增**，保存序号 **12**）。
        ///
        /// 用途：让 `ClanFoundationEngine.HealInjectedNpcKnowledge` 的第 ⓷ 步（补性格差异）**幂等**。
        ///
        /// ⚠️ 为什么不能再用"负值个数 ≠ 2"当判据（**P3 §6.5 交叉审核**）：那个数值**会被玩法改动**
        ///    （随机事件、剧情、其它 MOD 给 ±1 特质）⇒ 任何一次单点变化都会让判据成立 ⇒
        ///    **每次读档都重刷整套"三正两负"**，**覆盖玩家的世界演化**，且每次都写日志（看起来"一直在自愈"）。
        /// 现口径：**见过一次就登记**（造人时即登记，见 `ClanFoundationEngine` 的记录装配处），
        ///    此后只看登记、不再用数值反推；只有**从未登记**的老档 NPC 才用**旧硬编码指纹**
        ///    （"一个负值都没有"）判一次。
        /// ⚠️ 序号 12 是本类型**下一个空位**（1~11 已用，各类的 SaveableProperty 序号**按类型独立编号**）。
        /// </summary>
        [SaveableProperty(12)] public List<string> TraitHealedNpcIds { get; set; } = new List<string>();
    }
}
