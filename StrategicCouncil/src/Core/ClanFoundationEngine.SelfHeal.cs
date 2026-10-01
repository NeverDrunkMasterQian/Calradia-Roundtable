using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;                                    // 取名要走反射（Campaign.NameGenerator 是 internal）
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;                     // ChangeOwnerOfSettlementAction / DestroyClanAction
using TaleWorlds.CampaignSystem.CharacterDevelopment;        // DefaultTraits（显式补五特质）
using TaleWorlds.CampaignSystem.ComponentInterfaces;         // ClanTierModel（Tier=2 用原生常数）
using TaleWorlds.CampaignSystem.Extensions;                  // MBEquipmentRosterExtensions（GetBattleEquipments/GetCivilianEquipments）
using TaleWorlds.CampaignSystem.Party;                        // MobileParty.NavigationType（建队落点按陆上选点）
using TaleWorlds.CampaignSystem.Party.PartyComponents;        // LordPartyComponent（⑮ 族长独立化：建领主队伍）
using TaleWorlds.CampaignSystem.Settlements;                 // Settlement
using TaleWorlds.Core;                                       // Banner / Occupation
using TaleWorlds.Library;                                    // MBReadOnlyList<T>（文化旗帜图标池）
using TaleWorlds.Localization;                               // TextObject（族名）
using TaleWorlds.ObjectSystem;                               // MBObjectManager（取定制模板）
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **立族核心 · 自愈与认领组**（**2026-10-01 纯搬移** · 交叉审核 P3 §6.5「千行类拆 partial」）。
    ///
    /// 搬移原则（照 `RoundtableEngine` 先例）：**逻辑与注释一字不改、公共 API 与调用点零改动** ——
    /// 本文件的成员原本就在 `ClanFoundationEngine` 里，只是换了一个文件承载（本类早就是 `partial`，同目录另有 `.Rescue.cs`）。
    /// 归组依据：它们只做两件事 —— **给历史坏档补名字/状态/性格**、**认领我们自己造的英雄**；
    /// 与"立族装配""动议裁决"等主流程无耦合（只读扫描 ＋ 定点修补）。
    /// </summary>
    public static partial class ClanFoundationEngine
    {
        /// <summary>
        /// **自愈：给"我们建的、却因历史 bug 没拿到名字"的家族补名**（2026-09-21 新增）。
        ///
        /// **为什么必须有**：修复前的版本会在 `CreateClan` 之后、取名之前**短暂处于空名状态**，
        /// 而取名本身又会因这个空名 NRE ⇒ **那个家族就永久停在 `Name == null`**。
        /// 于是百科家族页 `clan.Name.ToString()` **每次打开都崩**（玩家观感就是"一开家族相关页面就卡死"）。
        /// 这类**已经产生的坏档不会因为新版本上线而自愈**——必须主动扫一遍补名。
        ///
        /// ⚠️ **只认我们自己记录过的家族**（<see cref="ClanFoundationRegistry"/>），**不碰别人的**：
        /// 空名家族固然异常，但那可能是别处的中间态，越权补名等于替别人做决定。
        ///
        /// 由 `RoundtableBehavior` 在**读档后首帧**调用一次。
        /// </summary>
        public static void HealBlankClanNames()
        {
            foreach (var record in ClanFoundationRegistry.All)
            {
                if (record == null || string.IsNullOrEmpty(record.NewClanId)) continue;
                try
                {
                    Clan clan = null;
                    foreach (var c in Clan.All)
                        if (c != null && c.StringId == record.NewClanId) { clan = c; break; }

                    if (clan == null || clan.Name != null) continue;   // 不在本档 / 已有名字 ⇒ 不用管

                    var culture = clan.Culture ?? Clan.PlayerClan?.Culture;
                    var origin = clan.HomeSettlement
                                 ?? Settlement.All.FirstOrDefault(s => s != null && s.IsTown);

                    var name = GenerateClanName(culture, origin);
                    if (name == null)
                    {
                        // 取名仍失败：**至少给个非空占位**，别让百科页面继续崩（哪怕名字不好看）
                        name = new TextObject(clan.StringId);
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] {clan.StringId} 取名仍失败，暂以 StringId 为名（百科不再崩）");
                    }

                    clan.ChangeClanName(name, name);
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 已为历史空名家族 {clan.StringId} 补名「{clan.Name}」");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 补名 {record.NewClanId} 失败：{ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// **自愈：给"我们造的、却因历史 bug 没拿到名字"的英雄补名**（2026-09-21 新增）。
        ///
        /// **为什么必须有**：`HeroCreator.CreateSpecialHero` 的装配顺序是
        /// **先 `hero.Clan = clan`（→ 立刻进 `clan.AliveLords`）、后取名**（见 ⑨ 处订正说明）。
        /// 取名时 `NameGenerator.CalculateNameScore` 会拿候选名跟同族成员比对 `Name`／`FirstName`，
        /// 而此刻这个新英雄自己两个都还是 `null` ⇒ `TextObject.HasSameValue(null)` 在
        /// `Value == to.Value` 上 NRE；**崩在取名里 ⇒ `SetName` 永不执行 ⇒ 永久停在空名上**。
        ///
        /// 空名英雄有两个后果，**两个都已实机发生**：
        ///   1. **百科英雄页一开就崩**——`HeroVM.RefreshValues` 直接写 `NameText = Hero.Name.ToString()`，
        ///      不看 null（玩家观感："一开和新家族相关的页面就卡死"）；
        ///   2. **它留在 `AliveLords` 里变成地雷**——下一次给同族英雄取名时又把它当参照系 ⇒ 后续英雄一个也造不出来。
        ///
        /// **与补丁的分工**：根治是 `HarmonyPatches.TextObjectNullGuardPatch.cs`（空名不再打断取名链路）；
        /// 本函数只负责**已经产生的坏档**——它们不会因为新版本上线而自愈，必须主动扫一遍补名。
        ///
        /// ⚠️ **只认我们自己造的英雄**（不碰别人的）：空名固然异常，但那是别人路径上的中间态，
        /// 越权补名等于替别人做决定。判据见 <see cref="IsOurInjectedNpc"/>。
        ///
        /// 由 `RoundtableBehavior` 在**读档后首帧**调用一次（与 <see cref="HealBlankClanNames"/> 同处）。
        /// </summary>
        public static void HealBlankHeroNames()
        {
            int healed = 0;
            foreach (var hero in Hero.AllAliveHeroes)
            {
                try
                {
                    if (hero == null) continue;
                    // `HeroVM.RefreshValues` 只用 `Name`；`CalculateNameScore` 两个都用 ⇒ 任一为空都要补
                    if (hero.Name != null && hero.FirstName != null) continue;
                    if (!IsOurInjectedNpc(hero)) continue;

                    var generator = NameGeneratorProp?.GetValue(Campaign.Current) as NameGenerator;
                    TextObject firstName = null, fullName = null;
                    // `GenerateHeroNameAndHeroFullName` 内部要读 `hero.HomeSettlement`（取随机种子），
                    // 为 null 会另起一条 NRE ⇒ 先挡住，走占位名
                    if (generator != null && hero.HomeSettlement != null)
                        generator.GenerateHeroNameAndHeroFullName(hero, out firstName, out fullName, true);

                    if (fullName == null || firstName == null)
                    {
                        // 取名仍失败：**至少给个非空占位**，别让百科页面继续崩（哪怕名字不好看）
                        fullName = new TextObject(hero.StringId);
                        firstName = fullName;
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] 空名英雄 {hero.StringId} 取名仍失败，暂以 StringId 为名（百科不再崩）");
                    }

                    hero.SetName(fullName, firstName);
                    healed++;
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 已为空名英雄 {hero.StringId}（{hero.Clan?.Name}）补名「{hero.Name}」");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 空名英雄 {hero?.StringId} 补名失败：{ex.GetType().Name}: {ex.Message}");
                }
            }

            if (healed > 0)
                RoundtableDiagnostics.LogError($"[立族·自愈] 本轮共为空名英雄补名 {healed} 名（百科英雄页不再崩）");
        }

        /// <summary>
        /// **让玩家"知悉"我们造的定制 NPC**（2026-09-21 新增，见 ㉜②）。
        ///
        /// **不做的后果（已实机发生）**：新家族的**家族详情页里三名 NPC 只有名字、没有头像**。
        ///
        /// **根因链路**（全部反编译实证，缺一环都解释不通）：
        ///   1. 家族页每名成员的头像走 `CampaignUIHelper.GetCharacterCode(hero.CharacterObject, useCivilian)`
        ///      —— 它**第一件事**就是问 `IsHeroInformationHidden(hero)`，为真则**直接返回
        ///      `CharacterCode.CreateEmpty()`** ⇒ **空白头像**（该分支的提示语原样是
        ///      "You haven't met this hero yet."）；
        ///   2. `IsHeroInformationHidden` = `!InformationRestrictionModel.DoesPlayerKnowDetailsOf(hero)`，
        ///      原版实现（`DefaultInformationRestrictionModel`）的判据是
        ///      `hero.Clan != Clan.PlayerClan && !hero.IsDead
        ///        && (hero.MapFaction == null || !hero.MapFaction.IsKingdomFaction || hero.MapFaction.Leader != hero)
        ///        && !hero.IsKnownToPlayer`；
        ///   3. `HeroCreator.CreateSpecialHero` **不会**把新英雄标成"已知悉"
        ///      （`_isKnownToPlayer` 默认 `false`，且它只负责建人、不负责"玩家认识他"）
        ///      ⇒ 我们造的三人（**他族 ＋ 活着 ＋ 不是国王 ＋ 未知悉**）刚好命中全部四项。
        ///
        /// **为什么"百科里又正常"**：百科列表的闸门是 `IsValidEncyclopediaItem`
        /// （只看 `IsTemplate` / `IsReady` / 是否被隐藏），**根本不看信息限制** ⇒ 词条在、点得开。
        /// ⇒ 用户看到的"百科有、家族页没头像"这对矛盾，**全由这一个字段解释**。
        ///
        /// **为何是 `IsKnownToPlayer` 而不是 `SetHasMet()`**：
        ///   · 头像只读前者（上面的判据里**没有** `HasMet`）；
        ///   · `HasMet` 的 setter 是 **private**，只留 `SetHasMet()` 一条路，而它会连带写
        ///     `LastMeetingTimeWithPlayer` —— 那是"真的照过面"的语义，我们并没有。
        /// ⇒ **只动必需的那一个字段**（动得越少，越不会牵动别处 UI）。
        ///
        /// ⚠️ **副作用（已知、接受）**：setter 会触发 `OnPlayerLearnsAboutHero` ⇒
        /// `HeroKnownInformationCampaignBehavior` 推一条「You've learned about …」快讯（每名英雄一次）。
        /// 这**正是想要的语义**（玩家刚亲手立了这一家），故不屏蔽。
        /// ⚠️ **顺序要求**：必须排在 <see cref="RenameHeroByCulture"/> **之后**——快讯要读 `hero.Name`。
        /// </summary>
        private static void MarkKnownToPlayer(Hero hero)
        {
            if (hero == null || hero.IsKnownToPlayer) return;
            hero.IsKnownToPlayer = true;
        }

        /// <summary>
        /// 该英雄是否**由本 MOD 生成**（**最严判据**：模板 id 带本 MOD 前缀）。
        ///
        /// 凡"**改数据**"的地方只能用这一条，**不得**用 <see cref="IsOurInjectedNpc"/>——后者含
        /// "所属家族在立族账本里"这条宽判据，会把**原版真人**一起卷进来（实证与理由见
        /// <see cref="HealInjectedNpcKnowledge"/> 的判据说明）。
        /// </summary>
        private static bool IsOurGeneratedNpc(Hero hero)
        {
            var templateId = hero?.Template?.StringId;
            return !string.IsNullOrEmpty(templateId)
                && templateId.StartsWith(CustomNpcTemplatePrefix, StringComparison.Ordinal);
        }

        /// <summary>
        /// **自愈：把"我们造的、却还没进入世界 / 仍处于信息受限"的 NPC 补正**（2026-09-21 新增，见 ㉜② / ㉝）。
        ///
        /// 修三件事（同一趟循环做完，都是**幂等**的）：
        ///   ⓵ **激活**：老档里的定制 NPC 停在 `CharacterStates.NotSpawned`
        ///      （`CreateSpecialHero` 的默认态）⇒ 家族页成员列表过滤 `!IsNotSpawned`
        ///      （`KingdomClanItemVM.Refresh`）⇒ 王国页该家族永远只显示族长 1 人。
        ///   ⓶ **已知悉**：`IsKnownToPlayer == false` ⇒ 家族详情页**只有名字没有头像**。
        ///   ⓷ **性格差异**（㉞ 新增）：㉞ 之前的 `ApplyFounderTraits` 是**硬编码五个固定值**，
        ///      同一次立族的三名 NPC 性格**完全相同**。新口径是"三正两负随机"，其可判特征为
        ///      **五维里恰好 2 个负值** ⇒ 凡不满足者视为旧数据，整条重刷（对新人永不触发 ⇒ 幂等）。
        ///
        /// 与 <see cref="HealBlankHeroNames"/> 同一个道理：新增的标记只对**以后新造的**生效，
        /// **已经立在档里的老家族不会自愈** —— 而这两种症状恰恰是老档里**已经存在**的状态。
        /// 由 `RoundtableBehavior` 在**读档后首帧**调用（与另两个自愈同处）。
        ///
        /// ⚠️⚠️ **判据在 2026-09-26 收紧为"只认我们**生成**的"**（`hero.Template` 带本 MOD 前缀）。
        ///
        /// 旧实现用 <see cref="IsOurInjectedNpc"/>——它的**第二条判据**是"所属家族出现在立族账本里"
        /// ⇒ 把**我们建的族里的原版真人**也一并纳入，于是：
        ///   · ⓷ 那一步会**改写真人的五维特质**（触发条件只是"负特质数 != 2"）——实证：09-26 15:04 的日志里，
        ///     `拉西律斯` 的**真人族长 阿林匹娅**、以及从源家族迁来的**真人 约戎** 都被"性格重刷"过，
        ///     且**每次读档都可能再刷一次**（读回旧档 ⇒ 特质回到旧值 ⇒ 又判定"需重刷"）；
        ///   · ⓶ 还会替真人标 `IsKnownToPlayer`——按本方法自己的口径，那等于**篡改玩家的探索进度**。
        /// ⇒ 现改为**只对我们生成的那几名生效**（真人一个都不碰）。
        /// `IsOurInjectedNpc` **保留原样**，供 `HealBlankHeroNames` 这类"宁松勿紧"的**认领**场景用
        /// （那里认不出来才是硬故障）；凡**改数据**的地方一律用 <see cref="IsOurGeneratedNpc"/>。
        /// </summary>
        public static void HealInjectedNpcKnowledge()
        {
            int healed = 0;
            int activated = 0;
            int retraited = 0;
            // 性格组合去重**按家族分组**：保证"同一个家族内的三人"必定不同套（跨家族允许撞）
            var traitCombosByClan = new Dictionary<string, HashSet<string>>();
            foreach (var hero in Hero.AllAliveHeroes)
            {
                try
                {
                    if (hero == null) continue;
                    if (!IsOurGeneratedNpc(hero)) continue;   // 2026-09-26：改数据只认"我们生成的"，真人一律不碰

                    // ⓵ 先补状态（⓶ 的快讯/头像都希望他已经是"活人"）
                    if (hero.IsNotSpawned)
                    {
                        hero.ChangeState(Hero.CharacterStates.Active);
                        activated++;
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] 定制 NPC「{hero.Name}」（{hero.Clan?.Name}）原为 NotSpawned，已激活"
                            + "（王国页家族成员数不再只算族长一人）");
                    }

                    // ⓶ 再补"玩家已知悉"
                    if (!hero.IsKnownToPlayer)
                    {
                        hero.IsKnownToPlayer = true;
                        healed++;
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] 已把定制 NPC「{hero.Name}」（{hero.Clan?.Name}）标为玩家已知悉"
                            + "（家族详情页头像不再空白）");
                    }

                    // ⓷ 再补性格差异（㉞）：旧口径是硬编码 ⇒ 三人同质。
                    //
                    // **P3 §6.5（2026-10-01 交叉审核）· 幂等改造**：原判据是"负值个数 ≠ 2"，
                    // 而**特质值会被玩法改动**（事件 / 剧情 / 其它 MOD 给 ±1）⇒ 任何单点变化都让判据成立，
                    // 于是**每次读档都重刷整套"三正两负"**——覆盖玩家的世界演化，且每次都写日志
                    // （看起来"一直在自愈"）。
                    // 现口径：**见过一次就登记**（造人时即已登记，见记录装配处 `TraitHealedNpcIds`）
                    // ⇒ 只有"**从未登记**"且"**形态还是旧硬编码**（一个负值都没有）"时才补刷一次，
                    // 之后无论玩法怎么改都**不再碰它**。
                    ClanFoundationRecord rec = null;
                    string recClanId = hero.Clan?.StringId;
                    if (!string.IsNullOrEmpty(recClanId))
                        foreach (var r in ClanFoundationRegistry.All)
                            if (r != null && r.NewClanId == recClanId) { rec = r; break; }

                    bool traitHandled = rec != null && hero.StringId != null
                        && rec.TraitHealedNpcIds.Contains(hero.StringId);
                    bool looksLikeOldHardcoded = CountNegativeTraits(hero) == 0;   // 旧硬编码指纹：一个负值都没有
                    if (!traitHandled && looksLikeOldHardcoded)
                    {
                        string clanKey = hero.Clan?.StringId ?? "-";
                        if (!traitCombosByClan.TryGetValue(clanKey, out var usedCombos))
                        {
                            usedCombos = new HashSet<string>();
                            traitCombosByClan[clanKey] = usedCombos;
                        }
                        ApplyFounderTraits(hero, usedCombos);
                        retraited++;
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] 已把定制 NPC「{hero.Name}」（{hero.Clan?.Name}）性格重刷为三正两负"
                            + $"：{DescribeTraits(hero)}（旧硬编码指纹命中，仅此一次）");
                    }
                    // 登记（**无论本轮有没有补刷**）⇒ 此后只看登记，**不再用数值反推**
                    if (!traitHandled && rec != null && hero.StringId != null)
                        rec.TraitHealedNpcIds.Add(hero.StringId);
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 定制 NPC {hero?.StringId} 自愈失败：{ex.GetType().Name}: {ex.Message}");
                }
            }

            if (healed > 0 || activated > 0 || retraited > 0)
                RoundtableDiagnostics.LogError(
                    $"[立族·自愈] 本轮共激活 {activated} 名、让玩家知悉 {healed} 名、"
                    + $"性格重刷 {retraited} 名定制 NPC（家族页成员数 / 头像恢复 / 三人性格不再同质）");
        }

        /// <summary>
        /// 该英雄是否**由本 MOD 的定制 NPC 模板造出**——<see cref="HealBlankHeroNames"/> 的越权防线。
        ///
        /// 判据两条，**满足其一**即认领（宁松勿紧：空名英雄本身已是硬故障，漏掉一个就继续崩百科）：
        ///   · **模板前缀**：`hero.Template.StringId` 以 `clanfound_lord` 开头。
        ///     `CharacterObject.CreateFrom` 会把源模板留在 `_originCharacter` 上，而
        ///     `Hero.Template` 读的正是它 ⇒ **即便名字为空也拿得到**，是这里最可靠的判据。
        ///   · **建族记录**：所属家族出现在 <see cref="ClanFoundationRegistry"/> 里。
        ///     `hero.Clan` 在取名之前就已设好，故毒英雄一定落在我们新建的那个家族上。
        /// </summary>
        private static bool IsOurInjectedNpc(Hero hero)
        {
            try
            {
                var templateId = hero.Template?.StringId;
                if (!string.IsNullOrEmpty(templateId)
                    && templateId.StartsWith(CustomNpcTemplatePrefix, StringComparison.Ordinal))
                    return true;

                var clanId = hero.Clan?.StringId;
                if (string.IsNullOrEmpty(clanId)) return false;
                foreach (var record in ClanFoundationRegistry.All)
                    if (record != null && record.NewClanId == clanId) return true;
            }
            // **静默 catch 的说明（2026-09-29 全量审核补）**：这是**认领/识别类**的只读查询
            //（"这个家族 id 是不是我们建的"），用途是**宁松勿紧**——遍历期间若有家族被原版
            // 销毁/替换，取到 null 或异常时**返回 false（＝不认领）**才是安全侧；抛出会把异常
            // 带进调用方（读档首帧的修复链），代价远大于"少认一个"。
            catch { }
            return false;
        }
    }
}
