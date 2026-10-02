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
    /// **立族核心 · 装备挑选组**（2026-10-02 纯搬移 · P3 §6.5 后续）
    ///
    /// 搬移原则同上：逻辑与注释一字不改、公共 API 与调用点零改动。
    /// 归组依据：只做给定制 NPC 配装这件事 —— 三层回落（兵种复刻 → 同伴名册 → 模板自带装备）、按职业档挑兵种与装备、装备读数与描述（护甲槽位统计等）。
    /// </summary>
    public static partial class ClanFoundationEngine
    {
        /// <summary>
        /// 给新造的定制 NPC 配战斗/平民装备（§4.8）——**首选：从本文化顶级兵种身上复刻**（2026-09-21 改）。
        ///
        /// **为什么换掉 ㉘ 的"伙伴装备集"方案**：那套取自
        /// `npc_companion_equipment_template_&lt;文化&gt;`，顾名思义是给**随从/伙伴**用的，
        /// 内容是**轻装 ＋ 单件武器**。实机（诺德档）结果是三名 NPC 战装 **6 / 9 / 3 槽**参差、
        /// 「战将只挂一把小剑」「总管近乎裸奔」的观感，用户判定"装备不对"，
        /// 并明确要求：**直接从当前文化的顶级兵种身上复刻一套**。
        ///
        /// **新口径**：按 <see cref="NpcRole"/> 从本文化兵种里挑**对应兵种类别中等级最高的兵**
        /// （见 <see cref="RoleTroopClassPreference"/>），把它的**战斗装备（槽位最满的一套）**
        /// 与**平民装备**整份克隆给 NPC。好处有三个：
        ///   ① 装备天然是"该文化正规军"的成套装备（甲/盔/靴/手套/披风 ＋ 主副手/弓/盾/马），
        ///      不会再出现"一档只挂一把剑"；
        ///   ② 与**档位语义**直接对齐（战将=步/骑、统帅=骑/弓骑、总管=弓骑/弓手）；
        ///   ③ 兵种装备引用的物品**必然存在于该文化的运行环境**（文化本身就是那个模块提供的），
        ///      不会再碰上"引用了没装的 DLC 物品"这类悬空引用。
        ///
        /// **赋值通道**仍只有一条：`Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment`
        /// —— `Hero.BattleEquipment` / `CivilianEquipment` 都是**只读**属性，不能整体赋值；
        /// 该方法**按传入套装的 `Equipment.IsCivilian` 自动分流**（反编译实证：
        /// `IsStealth ? StealthEquipment : (!IsCivilian ? BattleEquipment : CivilianEquipment)`，
        /// 随后逐槽 `Clone()` 写入），是原生唯一入口。写入**晚于** `Hero` 构造期的模板装配，
        /// 因此这里是"最终生效值"，验收看日志里的槽位数即可。
        /// ⚠️ **正因为"按类型分流"**：战斗套与平民套**必须分属不同 `EquipmentType`**本才安全
        /// —— 两次调用若都落到 `BattleEquipment`，第二次会把第一次的成果**整个覆盖**
        /// （历史上"战将只挂一把剑 / 总管近乎裸奔"的成因之一）⇒ 赋值处按下述类型守卫放行。
        ///
        /// **三层回落**（绝不让人裸奔）：兵种复刻 → <see cref="AssignNpcEquipmentFromCompanionRoster"/>
        /// → 模板自带装备。
        /// </summary>
        /// <param name="presetTroop">
        /// **调用方已经选定的兵种**（2026-09-25 订正新增）——传进来即复用，不再重挑。
        /// 由 <see cref="InjectCustomNpcs"/> 在造人**之前**先挑（因为**技能模板要按它的类别选**，
        /// 见 <see cref="PickTemplateForRole"/>），从而保证"技能模板"与"实装装备"**同源**。
        /// </param>
        private static void AssignNpcEquipment(Hero hero, CultureObject culture, NpcRole role,
                                              HashSet<string> usedTroopIds,
                                              CharacterObject presetTroop = null)
        {
            if (hero == null) return;
            try
            {
                var troop = presetTroop ?? PickTopTroopForRole(culture, role, usedTroopIds);
                if (troop == null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.Name} 在本文化（{culture?.StringId ?? "null"}）找不到可用兵种，改走伙伴装备集回落");
                }
                else
                {
                    usedTroopIds?.Add(troop.StringId);   // 占位：后续档位尽量不与已用的撞款
                    var battle = PickBattleEquipmentFromTroop(troop);
                    var civilian = PickCivilianEquipmentFromTroop(troop);

                    // 类型守卫：战斗套必须非平民、平民套必须为平民 —— 否则第二次赋值会再写战斗槽、覆盖前一套
                    // （写入通道按 `Equipment.IsCivilian` 分流，见本方法头说明）
                    if (battle != null && !battle.IsCivilian)
                        Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, battle);
                    if (civilian != null && civilian.IsCivilian)
                        Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, civilian);

                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.Name} 配装｜档位 {role}｜**复刻本文化顶级兵** `{troop.StringId}`"
                        + $"（兵种类别 {troop.GetFormationClass()}，等级 {troop.Level}，文化 {troop.Culture?.StringId ?? "null"}）"
                        + $"｜战斗套 {DescribeEquipment(battle)}"
                        + $"｜平民套 {DescribeEquipment(civilian)}");

                    if (battle != null && !battle.IsCivilian) return;   // 战斗装备到手 = 复刻成功，不再走回落
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.Name} 兵种 `{troop.StringId}` 无可用的非空战斗装备，改走伙伴装备集回落");
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 兵种复刻配装失败（改走伙伴装备集回落）：{ex.GetType().Name}: {ex.Message}");
            }

            AssignNpcEquipmentFromCompanionRoster(hero, culture, role);
        }

        /// <summary>
        /// 取**本文化**中符合该档位兵种类别、且**等级最高**的可用兵种；取不到返回 null。
        ///
        /// 回落链（三级）：① 按 <see cref="RoleTroopClassPreference"/> 的次序逐类试
        /// （**先跨类找未用**，全被用过才在类内重复）；② 都没命中 → 取"本文化等级最高的可用兵"
        /// （**会打告警**，见下）；③ 同名兵种已被别的档位用过 → 换下一个。
        ///
        /// ⚠️ **①之后的兜底是必需的**：诺德这类文化天生没有骑兵/弓骑
        /// （见 <see cref="RoleTroopClassPreference"/> 说明），少了它会直接留空。
        /// ⚠️ **"避免三档撞款"也是必需的**：诺德"战将"与"统帅"的候选类别会落到同几类，
        /// 不加这一步两人的装备会**一模一样**（同为一个 `nord_huscarl`），肉眼一看就像"没修好"。
        /// ⚠️（㉞）**去重必须在"跨类别"层面做**：诺德只有 1 个 `Ranged` 兵种，
        /// 若只在类内退让，"统帅"与"总管"就都得穿 `nord_skathi`。见方法体内两遍查找的注释。
        /// `usedTroopIds` 由调用方按"一次立族"的生命周期持有；传 null 即关闭去重。
        /// </summary>
        private static CharacterObject PickTopTroopForRole(CultureObject culture, NpcRole role,
                                                          HashSet<string> usedTroopIds)
        {
            var troops = CollectCultureSoldiers(culture);
            if (troops.Count == 0) return null;

            // 2026-09-25：先按**文化白名单**剔除（诺德无骑兵 / 弓骑，见 <see cref="CultureCombatWhitelist"/>）——
            // "选兵"与"战斗面壳"必须**同源**，否则会出现"诺德骑兵兵种 ＋ 步兵技能表"这种半截错配。
            // ⚠️ 过滤后为空则**保持原样**（宁可不符取向，也不留空——"保底成年 ≥ 3"是硬指标）。
            var allowedTroops = troops.Where(t => IsCombatClassAllowed(culture, t.GetFormationClass())).ToList();
            if (allowedTroops.Count > 0) troops = allowedTroops;

            if (RoleTroopClassPreference.TryGetValue(role, out var wanted) && wanted != null)
            {
                // 第一遍：**跨候选类别**找"没被别的档位用过"的 —— 宁换类别，不撞款。
                // ⚠️（㉞ 修正）：原实现在**单类内部**就地退让（同类全用过就重复同一兵），
                //   可诺德只有 1 个 `Ranged` 兵种（`nord_skathi`）⇒ "统帅"与"总管"必穿同一套。
                //   改成跨类优先后：诺德三人 = 步兵 / 弓手 / 另一名步兵，各不相同。
                foreach (var fc in wanted)
                {
                    var pick = troops
                        .Where(t => t.GetFormationClass() == fc)
                        .OrderByDescending(t => t.Level)
                        .FirstOrDefault(t => IsFree(t, usedTroopIds));
                    if (pick != null) return pick;
                }

                // 第二遍：候选类别**确实全被用过** ⇒ 才允许重复（宁重复，不留空）
                foreach (var fc in wanted)
                {
                    var pick = troops
                        .Where(t => t.GetFormationClass() == fc)
                        .OrderByDescending(t => t.Level)
                        .FirstOrDefault();
                    if (pick != null) return pick;
                }
            }

            // 兜底：本文化等级最高的可用兵（诺德这类"缺类"文化全靠这一步）
            // ⚠️ 走到这里 = 该档的候选类别在本文化**一个都没取到** ⇒ 装备风味与技能取向**可能不符**
            //    （㉞ 那次就是 Ranger 弓 210 落到步兵身上）。这一条是"关联破裂"的唯一残余出口，
            //    **必须留痕**，否则下次还得靠肉眼在游戏里发现。
            var fallback = troops.OrderByDescending(t => t.Level).ToList();
            var pick2 = fallback.FirstOrDefault(t => IsFree(t, usedTroopIds)) ?? fallback.FirstOrDefault();
            if (pick2 != null)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 档位 {role} 在文化 `{culture?.StringId ?? "null"}` 取不到候选兵种类别"
                    + $"（候选 {DescribeRoleClasses(role)}），已退化为本文化最高级可用兵 `{pick2.StringId}`"
                    + $"（兵种类别 {pick2.GetFormationClass()}，等级 {pick2.Level}）"
                    + "——⚠️ 该档技能取向可能与装备不符，请对照《设计-立族NPC加点表》核对");
            }
            return pick2;
        }

        /// <summary>把该档的候选兵种类别拼成日志串（供兜底告警说明"本来该按什么找"）。</summary>
        private static string DescribeRoleClasses(NpcRole role)
        {
            if (!RoleTroopClassPreference.TryGetValue(role, out var wanted)
                || wanted == null || wanted.Length == 0)
                return "未定义";
            return string.Join("/", wanted.Select(fc => fc.ToString()));
        }

        /// <summary>该兵种是否还没被前面的档位挑走（`usedTroopIds` 为 null 时一律算"空闲"＝关闭去重）。</summary>
        private static bool IsFree(CharacterObject troop, HashSet<string> usedTroopIds)
        {
            return usedTroopIds == null || troop == null || !usedTroopIds.Contains(troop.StringId);
        }

        /// <summary>
        /// 枚举**本文化的可用兵种**：`Occupation.Soldier` ＋ 非英雄 ＋ 非模板载体 ＋ **确有非空战斗装备**。
        ///
        /// ⚠️ 四条判据每一条都在挡一类真实的"假兵种"（都按诺德数据核过）：
        ///   · `IsHero` —— 领主/同伴同样是 `CharacterObject`，但他们没有兵种的 `&lt;EquipmentRoster&gt;`；
        ///   · `Occupation != Soldier` —— 排掉同文化的村民/工匠/贵族（XML 里 `occupation="Villager"` 等）；
        ///   · `IsTemplate` —— 排掉 `is_template="true"` 的**脸型/技能载体**（如诺德的 `fighter_nord`：
        ///     它只为 `face_key_template` 服务、装备是村民装，混进来会把"战将"配成农民）；
        ///   · 无战斗装备 —— 排掉没写 `&lt;EquipmentRoster&gt;` 的空壳，免得复刻出裸奔。
        /// ⚠️ **文化按引用比对**：`CharacterObject.Culture` 与传入 `culture` 都指向 `MBObjectManager`
        /// 里同一份文化定义实例，引用相等是可靠判据。
        /// ⚠️ 用 `Level`（而非 `Tier`）排序：`Level` 直接来自 XML 的 `level`（如 `nord_huscarl`=31），
        /// 不依赖 `CharacterStatsModel` 的换算，读起来也更直白。
        /// </summary>
        private static List<CharacterObject> CollectCultureSoldiers(CultureObject culture)
        {
            var list = new List<CharacterObject>();
            if (culture == null) return list;

            try
            {
                var all = MBObjectManager.Instance?.GetObjectTypeList<CharacterObject>();
                if (all == null) return list;

                foreach (var c in all)
                {
                    if (c == null || c.IsHero) continue;
                    if (c.Culture != culture) continue;
                    if (c.Occupation != Occupation.Soldier) continue;
                    if (c.IsTemplate) continue;
                    if (!HasUsableBattleEquipment(c)) continue;
                    list.Add(c);
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 枚举文化 {culture.StringId} 的兵种失败：{ex.GetType().Name}: {ex.Message}");
            }
            return list;
        }

        /// <summary>该兵种是否有非空战斗装备（`&lt;EquipmentRoster&gt;` 里至少有一套）。</summary>
        private static bool HasUsableBattleEquipment(CharacterObject troop)
        {
            try
            {
                return troop?.BattleEquipments != null
                       && troop.BattleEquipments.Any(e => e != null && !e.IsEmpty());
            }
            catch { return false; }
        }

        /// <summary>
        /// 取该兵种**战斗装备里槽位最满的一套**——用户要的是"复刻一套**完整**的"，
        /// 所以不直接随机取（随机可能抽到缺甲/缺头盔的变体）：先最大化非空槽数，并列时再随机（保留多套变体的风味）。
        /// </summary>
        private static Equipment PickBattleEquipmentFromTroop(CharacterObject troop)
        {
            var sets = troop?.BattleEquipments?.Where(e => e != null && !e.IsEmpty()).ToList();
            if (sets == null || sets.Count == 0) return null;

            int best = sets.Max(CountNonEmptySlots);
            var top = sets.Where(e => CountNonEmptySlots(e) == best).ToList();
            return top[MBRandom.RandomInt(top.Count)];
        }

        /// <summary>
        /// 取该兵种的**平民装备**；兵种没写平民套时退其默认套 `Equipment`，仍为空则返回 null（保持模板自带，不算异常）。
        ///
        /// ⚠️ **只允许返回 `IsCivilian == true` 的套装**——这是本路径最容易踩、也最致命的坑：
        /// `Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment` 是**按 `equipment.IsCivilian` 分流写入**的
        /// （反编译实证：`IsStealth ? StealthEquipment : (!IsCivilian ? BattleEquipment : CivilianEquipment)`）。
        /// 而兵种的默认套 `troop.Equipment` 是**战斗套**（`IsCivilian == false`）⇒ 若在此把它当"平民套"退回，
        /// 第二次赋值会**再写一遍战斗槽、把刚配好的那套战斗装备整个覆盖掉**，
        /// 表现就是用户看到的"战将只挂一把剑 / 总管近乎裸奔"。
        /// 故默认套回落**只在其确为平民套时**才采纳，否则宁可返回 null（留用模板自带的平民装）。
        /// </summary>
        private static Equipment PickCivilianEquipmentFromTroop(CharacterObject troop)
        {
            var sets = troop?.CivilianEquipments?.Where(e => e != null && !e.IsEmpty()).ToList();
            if (sets != null && sets.Count > 0) return sets[MBRandom.RandomInt(sets.Count)];

            var fallback = troop?.Equipment;
            return (fallback != null && !fallback.IsEmpty() && fallback.IsCivilian) ? fallback : null;
        }

        /// <summary>
        /// **回落路径②**：按文化取"伙伴装备集"（㉘ 的原方案，保留作保底）。
        ///
        /// ⚠️ **为什么不能只靠模板里的 `&lt;Equipments&gt;`**：模板中
        /// `&lt;EquipmentSet id="…" /&gt;` 是**按 id 硬引用** `MBEquipmentRoster`，解析走
        /// `MBObjectManager.GetObject` ⇒ 被引用的装备集**必须先于本 XML 注册**；否则取到 null 并让
        /// `MBObjectManager.LoadXML` 的裸 `catch { }` 把整段文档**静默吞掉**（详见
        /// ModuleData/clanfound_npc_templates.xml 头部说明）。这条路径改成**运行时按 id 直取**，
        /// 与加载顺序解耦。
        /// </summary>
        private static void AssignNpcEquipmentFromCompanionRoster(Hero hero, CultureObject culture, NpcRole role)
        {
            if (hero == null) return;
            try
            {
                var roster = FindEquipmentRoster(culture);
                if (roster == null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.Name} 取不到装备集（culture={culture?.StringId ?? "null"}），保留模板自带装备");
                    return;
                }

                var battleSets = roster.GetBattleEquipments().Where(e => e != null && !e.IsEmpty()).ToList();
                var civilianSets = roster.GetCivilianEquipments().Where(e => e != null && !e.IsEmpty()).ToList();

                // 游侠档的**兜底补池**：伙伴装备集未必收有"带弓弩"的套装（它面向随从，多为近战），
                // 一旦没有，`PickBattleEquipmentFor` 会退回随机近战套 ⇒ "弓手统领拿刀"的观感。
                // 因此这里从**全量装备集**里再捞一遍：**同文化 ＋ 战斗 ＋ 带远程武器**，有就并进候选池。
                if (role == NpcRole.Ranger && !battleSets.Any(HasRangedWeapon))
                {
                    var crossCulture = MBEquipmentRosterExtensions.All
                        .Where(r => r != null && (culture == null || r.EquipmentCulture == null || r.EquipmentCulture == culture))
                        .SelectMany(r => r.GetBattleEquipments())
                        .Where(e => e != null && !e.IsEmpty() && HasRangedWeapon(e))
                        .ToList();
                    if (crossCulture.Count > 0) battleSets.AddRange(crossCulture);
                    else
                        // **P2-24（2026-10-01 交叉审核）**：补池**空**也必须留痕 —— 这正是"弓手统领拿刀"的
                        // 完整因果（游侠档 ⇒ 池里没有弓套 ⇒ 同文化补池也为空 ⇒ 静默退回近战套）。
                        RoundtableDiagnostics.LogError(
                            $"[立族·成立] {hero.Name}（游侠档）：本文化装备集 `{roster.StringId}` **没有任何带远程的套**，"
                            + "同文化的全量补池也是空的 ⇒ 只能退回近战套。"
                            + "修法：给该文化的装备集补 1~2 套带弓/弩的（诺德已于 2026-10-01 补，见 ModuleData/clanfound_equipment_sets.xml）。");
                }

                var battlePick = PickBattleEquipmentFor(battleSets, role);

                // **P2-24（2026-10-01 交叉审核）**：**游侠档退化必须留痕** —— 选中的战斗套若仍不含远程武器，
                // 说明候选池里真的没有弓套 ⇒ "编队/技能是弓手取向、装备却近战"的取向脱钩，不许静默发生。
                if (role == NpcRole.Ranger && battlePick != null && !HasRangedWeapon(battlePick))
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] ⚠️ {hero.Name}（游侠档）最终选中的战斗套{DescribeEquipment(battlePick)}"
                        + "**不含远程武器**（候选池里没有弓套）⇒ 取向脱钩，见上一条。");
                var civilianPick = civilianSets.Count > 0
                    ? civilianSets[MBRandom.RandomInt(civilianSets.Count)]
                    : null;

                if (battlePick != null && !battlePick.IsCivilian)
                    Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, battlePick);
                if (civilianPick != null && civilianPick.IsCivilian)
                    Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, civilianPick);

                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 配装｜档位 {role}｜装备集 `{roster.StringId}`"
                    + $"（文化 {roster.EquipmentCulture?.StringId ?? "未标"}，战斗 {battleSets.Count} 套 / 平民 {civilianSets.Count} 套）"
                    + $"｜选中战斗套 {DescribeEquipment(battlePick)}"
                    + $"｜选中平民套 {DescribeEquipment(civilianPick)}");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 配装备失败：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 按文化取装备集：诺德用**自带**的 `clanfound_nord_equipment`（不引 DLC 独有对象），
        /// 六国用原版 `npc_companion_equipment_template_&lt;cultureId&gt;`（SandBoxCore 提供，
        /// 每国含战斗 10 套 ＋ 平民 2 套）。都取不到再退 `npc_companion_equipment_template_empire`
        /// —— 保底别让人裸奔。
        /// </summary>
        private static MBEquipmentRoster FindEquipmentRoster(CultureObject culture)
        {
            var ids = new List<string>();
            var cid = culture?.StringId;
            if (!string.IsNullOrEmpty(cid))
            {
                ids.Add(cid == "nord" ? NordEquipmentRosterId : "npc_companion_equipment_template_" + cid);
            }
            ids.Add("npc_companion_equipment_template_empire");

            foreach (var id in ids)
            {
                var roster = MBObjectManager.Instance?.GetObject<MBEquipmentRoster>(id);
                if (roster != null && roster.AllEquipments.Any(e => e != null && !e.IsEmpty())) return roster;
            }
            return null;
        }

        /// <summary>
        /// 按档位挑战斗套装（口径与《设计-立族NPC加点表》的技能取向严格对齐 —— 技能往哪偏，
        /// 身上就该穿成什么样，否则"弓手统领披重甲、内政总管拿长枪"会立刻露馅）：
        ///   · **战将**：挑"护甲槽位最齐"的那套 —— 顶在前排的人要先活得下来；
        ///   · **游侠**：挑"带远程武器（弓/弩/投掷/火器）"的那套；
        ///   · **总管**：挑"非空槽位最少"的轻装 —— 文官不披重甲（重甲另有独立重甲槽位不宜）。
        /// 偏好无命中就退回整套随机；候选为空返回 null（由调用方保留模板自带装备）。
        /// </summary>
        private static Equipment PickBattleEquipmentFor(List<Equipment> battleSets, NpcRole role)
        {
            if (battleSets == null || battleSets.Count == 0) return null;

            List<Equipment> preferred;
            switch (role)
            {
                case NpcRole.Ranger:
                    preferred = battleSets.Where(HasRangedWeapon).ToList();
                    break;

                case NpcRole.Steward:
                    int minSlots = battleSets.Min(CountNonEmptySlots);
                    preferred = battleSets.Where(e => CountNonEmptySlots(e) == minSlots).ToList();
                    break;

                default:   // Vanguard
                    int maxArmor = battleSets.Max(CountArmorSlots);
                    preferred = battleSets.Where(e => CountArmorSlots(e) == maxArmor).ToList();
                    break;
            }

            if (preferred.Count == 0) preferred = battleSets;
            return preferred[MBRandom.RandomInt(preferred.Count)];
        }

        /// <summary>是否带远程武器（弓/弩/投掷/投石/火器）—— 供"游侠档"选装。</summary>
        private static bool HasRangedWeapon(Equipment equipment)
        {
            if (equipment == null) return false;
            for (int i = (int)EquipmentIndex.Weapon0; i <= (int)EquipmentIndex.Weapon3; i++)
            {
                var item = equipment[i].Item;
                if (item == null) continue;
                switch (item.ItemType)
                {
                    case ItemObject.ItemTypeEnum.Bow:
                    case ItemObject.ItemTypeEnum.Crossbow:
                    case ItemObject.ItemTypeEnum.Thrown:
                    case ItemObject.ItemTypeEnum.Sling:
                    case ItemObject.ItemTypeEnum.Pistol:
                    case ItemObject.ItemTypeEnum.Musket:
                        return true;
                }
            }
            return false;
        }

        /// <summary>护甲槽位数（头/身/腿/手/披风）—— "战将档"按此挑最齐全的一套。</summary>
        private static int CountArmorSlots(Equipment equipment)
        {
            if (equipment == null) return 0;
            var armorSlots = new[]
            {
                EquipmentIndex.Head, EquipmentIndex.Body, EquipmentIndex.Leg,
                EquipmentIndex.Gloves, EquipmentIndex.Cape,
            };
            int count = 0;
            foreach (var slot in armorSlots)
            {
                if (equipment[(int)slot].Item != null) count++;
            }
            return count;
        }

        /// <summary>统计非空装备槽位数（只数 0..`NumEquipmentSetSlots`-1；`None=-1` 与 `ExtraWeaponSlot` 不碰）。</summary>
        private static int CountNonEmptySlots(Equipment equipment)
        {
            if (equipment == null) return 0;
            int count = 0;
            for (int i = 0; i < (int)EquipmentIndex.NumEquipmentSetSlots; i++)
            {
                if (equipment[i].Item != null) count++;
            }
            return count;
        }

        /// <summary>装备集短描述（给日志用）：槽位数 ＋ 首个武器名，便于回看"到底配了什么"。</summary>
        private static string DescribeEquipment(Equipment equipment)
        {
            if (equipment == null) return "无";
            var weapon = equipment[(int)EquipmentIndex.Weapon0].Item;
            return $"{CountNonEmptySlots(equipment)} 槽{(weapon != null ? $"（主手 {weapon.Name}）" : string.Empty)}";
        }

    }
}
