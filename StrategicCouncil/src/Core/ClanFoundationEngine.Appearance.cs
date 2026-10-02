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
    /// **立族核心 · 外貌绑文化组**（2026-10-02 纯搬移 · P3 §6.5 后续）
    ///
    /// 搬移原则同上：逻辑与注释一字不改、公共 API 与调用点零改动。
    /// 归组依据：外貌绑文化（2026-09-21 新增，修换了文化不换脸）—— 脸型插值抖动、按文化重设脸与毛发、按种族/性别挑可用脸模板。
    /// </summary>
    public static partial class ClanFoundationEngine
    {
        // ══════════════════════════════════════════════════════════════════
        //  外貌绑文化（2026-09-21 新增）——修"换了文化不换脸"
        // ══════════════════════════════════════════════════════════════════

        /// <summary>脸型插值的额外抖动幅度，取原版 `DefaultHeroCreationModel.GetStaticBodyProperties` 的同一数值。</summary>
        private const float CultureFaceVariation = 0.2f;

        /// <summary>
        /// **把新造 NPC 的外貌绑到母家文化**（2026-09-21 新增）。
        ///
        /// **根因**（本机反编译实证）：`HeroCreator.InitializeHeroFromSettings` 里那一行
        ///   `hero.StaticBodyProperties = … HeroCreationModel.GetStaticBodyProperties(hero, isOffspring)`
        /// 对"无父母"英雄走的是 `DefaultHeroCreationModel` 的无父母分支：
        ///   `FaceGen.GetRandomBodyProperties(race, isFemale, template.GetBodyPropertiesMin(true),
        ///                                    template.GetBodyPropertiesMax(true), 0, seed,
        ///                                    template.BodyPropertyRange.HairTags, …)`
        /// ⇒ **脸是在 min↔max 之间插值出来的**，而本 MOD 的模板 `<face>` **只写了一个 key**
        /// （min == max）⇒ 插值区间退化成一个点 ⇒ **七个文化的人脸完全一样**；
        /// 再叠加后备模板 B/C 把毛发标签写死成 `khuzait` / `empire` ⇒ 观感就是"换了文化不换脸"。
        ///
        /// **修法**（照抄原版 `HeroCreator.CreateRelativeNotableHero` 的口径——它也是"两个不同的人各出一端"）：
        ///   ① **上界 / 下界各取一名同文化、同性别的原版模板**，让插值区间天然落在"这个文化的人"的长相里；
        ///   ② **毛发标签直接用 `culture.StringId`**：这正是原版
        ///      `DefaultBodyPropertiesModel.GetHairIndicesForCulture` 内部做的事
        ///      （`FaceGen.GetHairIndicesByTag(race, gender, age, culture.StringId)`，两者等价）——
        ///      所以诺德拿到的是 DLC `skins.xml` 里 `nord` 标签的维京发型与络腮胡，帝国拿帝国的；
        ///   ③ 结果写回 **`hero.StaticBodyProperties`**（`SaveableProperty`，public setter，与原生同一处写），
        ///      并把 `Weight` / `Build` 一并取用，使 `hero.BodyProperties` 自洽。
        ///
        /// ⚠️ **绝不去改 `hero.CharacterObject.BodyPropertyRange`**：它是**模板级共享对象**
        /// （`CharacterObject.FillFrom` 只复制引用），一改会污染该模板造出的**所有**人并跨存档残留；
        /// 只写 hero 自己的 `StaticBodyProperties` 才是"每人一份"的正确粒度。
        /// （反编译还可见原生 `BasicCharacterObject.Deserialize` 在改标签前会先 `MBBodyProperty.CreateFrom`
        ///   造一份副本——同一个道理。）
        ///
        /// ⚠️ **失败不阻断**：外貌只是观感，比"少一个人"轻得多 ⇒ 记全堆栈后放行，沿用模板占位观感。
        /// </summary>
        private static void ApplyCultureAppearance(Hero hero, CultureObject culture)
        {
            if (hero == null || culture == null) return;

            try
            {
                var character = hero.CharacterObject;
                if (character == null) return;

                var refs = PickCultureFaceTemplates(culture, character.Race, character.IsFemale);
                if (refs.Count == 0)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 文化 `{culture.StringId}` 取不到同性别脸型参照模板，外貌沿用模板占位值");
                    return;
                }

                // 上/下界各随机一名（各自独立随机 ⇒ 同名文化不同人也能拿到不同区间）
                var lower = refs[MBRandom.RandomInt(refs.Count)];
                var upper = refs[MBRandom.RandomInt(refs.Count)];

                var body = FaceGen.GetRandomBodyProperties(
                    character.Race, character.IsFemale,
                    lower.GetBodyPropertiesMin(returnBaseValue: true),
                    upper.GetBodyPropertiesMax(returnBaseValue: true),
                    0, MBRandom.RandomInt(),
                    culture.StringId, culture.StringId,
                    lower.BodyPropertyRange?.TattooTags ?? string.Empty,
                    CultureFaceVariation);

                hero.StaticBodyProperties = body.StaticProperties;
                hero.Weight = body.Weight;
                hero.Build = body.Build;

                // 验收读数：文化 / 参照模板 / 毛发标签池 一起打 —— 下次只看这一行即可判定"换文化是否换了脸"。
                // ⚠️ 不打印"实际选中的毛发索引"：`BodyProperties` 把它们打包进 KeyPart1~8，
                //    公开面上**没有 getter**（反射实证），能拿到的是"该标签下允许的候选池"；
                //    打印池子规模同样能验收"诺德拿的是 nord 标签"，且不编数字（红线 4）。
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 外貌已绑文化 `{culture.StringId}`"
                    + $"｜脸型区间参照 {lower.StringId} ↔ {upper.StringId}"
                    + $"｜毛发标签 `{culture.StringId}`（{DescribeHairPool(character, culture.StringId)}）");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 按文化重设外貌失败（不阻断成立）：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 只给日志用：数一下某标签下**发型 / 胡须 / 纹身**各有几个候选（失败返回 <c>?</c>，不影响外貌结果）。
        ///
        /// 为什么用 `FaceGen.GetHairIndicesByTag` 而不是去解析 `BodyProperties`：
        /// 选中的索引存在 `KeyPart1~8` 里，公开面没有 getter；而"标签 → 候选池"是公开 API，
        /// 池子非空即可证明"确实按该文化的标签在挑毛"，正是要验收的那件事。
        /// </summary>
        private static string DescribeHairPool(CharacterObject character, string tag)
        {
            try
            {
                int race = character.Race;
                float age = character.Age;
                int hair = (character.IsFemale
                    ? FaceGen.GetHairIndicesByTag(race, 1, age, tag)
                    : FaceGen.GetHairIndicesByTag(race, 0, age, tag))?.Length ?? 0;
                int beard = character.IsFemale
                    ? 0
                    : (FaceGen.GetFacialIndicesByTag(race, 0, age, tag)?.Length ?? 0);
                return $"发型候选 {hair} / 胡须候选 {beard}";
            }
            catch
            {
                return "候选池读取失败";
            }
        }

        /// <summary>
        /// 取"**同文化同性别**的脸型参照模板"清单。
        ///
        /// 数据源是 `CultureObject` 上由 `spcultures.xml` **显式列出**的三张表
        /// （`lord_templates` / `rebellion_hero_templates` / `notable_templates`），
        /// 而**不是**"扫全表再按 culture 过滤"——后者会把本 MOD 自己的模板也算进去，
        /// 而它们写死了同一个 key，等于**拿自己的脸当参照**，正是要修的病。
        /// </summary>
        private static List<CharacterObject> PickCultureFaceTemplates(CultureObject culture, int race, bool isFemale)
        {
            var result = new List<CharacterObject>();
            var seen = new HashSet<string>();
            var pools = new[]
            {
                culture.LordTemplates, culture.RebelliousHeroTemplates, culture.NotableTemplates,
            };

            foreach (var pool in pools)
            {
                if (pool == null) continue;
                foreach (var template in pool)
                {
                    if (template == null || string.IsNullOrEmpty(template.StringId)) continue;
                    if (seen.Contains(template.StringId)) continue;
                    if (!IsUsableFaceTemplate(template, race, isFemale)) continue;
                    seen.Add(template.StringId);
                    result.Add(template);
                }
            }
            return result;
        }

        /// <summary>
        /// 一个模板能否当脸型参照：**同类同性别**，且**脸 key 不是全零**。
        ///
        /// 后者防的是 `MBObjectManager` 的**占位对象**：`spcultures.xml` 里引用的对象若没加载成功
        /// （典型情形是 DLC 文化被引用、而对象本身缺失），读引用时会建一个空壳，它的脸是全零——
        /// 拿空壳当插值端会造出畸形脸。空壳通常连 `BodyPropertyRange` 都没有，故一并 try 住。
        /// </summary>
        private static bool IsUsableFaceTemplate(CharacterObject template, int race, bool isFemale)
        {
            if (template.Race != race || template.IsFemale != isFemale) return false;
            try
            {
                return template.GetBodyPropertiesMin(returnBaseValue: true).StaticProperties
                       != default(StaticBodyProperties);
            }
            catch
            {
                return false;   // 空壳 / 残值对象：无 BodyPropertyRange 会在此被挡掉（**刻意静默**）
            }
        }

    }
}
