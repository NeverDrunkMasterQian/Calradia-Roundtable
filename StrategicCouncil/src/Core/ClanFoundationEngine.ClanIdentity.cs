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
    /// **立族核心 · 族名 / Tier / 家族旗组**（2026-10-02 纯搬移 · P3 §6.5 后续）
    ///
    /// 搬移原则同上：逻辑与注释一字不改、公共 API 与调用点零改动。
    /// 归组依据：家族身份外观的三个附装配件 —— 反射取原生 Campaign.NameGenerator 与 Clan.Tier 私有 setter、按文化生成族名、按文化挑旗图标（避开已占用的图标 id）。
    /// </summary>
    public static partial class ClanFoundationEngine
    {
        /// <summary>`Campaign.NameGenerator` 是 **`internal`**（`Campaign.cs:464`），MOD 在外部程序集够不着
        /// ⇒ 只能反射取。缓存在静态字段上（属性本身不会换实例）。</summary>
        private static readonly PropertyInfo NameGeneratorProp =
            typeof(Campaign).GetProperty("NameGenerator",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        /// <summary>`Clan.Tier` 的**私有 setter**（见 <see cref="Found"/> ⑦ 处说明：该属性外部只读）。</summary>
        private static readonly PropertyInfo TierProp =
            typeof(Clan).GetProperty("Tier",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>
        /// 设家族等级——走 `Tier` 的 **private setter**。
        /// 那里自带 `[MinClanTier, MaxClanTier]` 钳位，故调用方**不必**再自行做范围检查。
        /// </summary>
        private static void SetClanTier(Clan clan, int tier)
        {
            if (clan == null) return;
            try
            {
                var setter = TierProp?.GetSetMethod(nonPublic: true);
                if (setter != null)
                    setter.Invoke(clan, new object[] { tier });
                else
                    RoundtableDiagnostics.LogError(
                        "[立族·成立] 设 Tier 失败：取不到 Clan.Tier 的 setter（家族将保持默认等级）");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 设 Tier 异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// **按文化造一面新家族旗**（2026-09-21 新增，修"每次立族旗帜都是同一个"）。
        ///
        /// 口径（用户 2026-09-21 指定）：**按文化类型选 → 去重 → 随机 → 中立兜底**。
        ///
        /// **为什么只换"图标"、不自己安排配色**：⑥ 紧接着就 `newClan.Kingdom = kingdom`，而原生
        /// `Clan.UpdateBannerColorsAccordingToKingdom()`（`Clan.OnKingdomChanged` 内调、读档时还会再调一次）
        /// 会把旗帜**配色刷成王国配色**（`ChangePrimaryColor` / `ChangeIconColors`）——
        /// 见本文件 ⑤ 的留档。⇒ 配色本来就"随王国"，同国各家族之间**能长期区分的只有图标**（与底纹）。
        /// 故图标取**文化**池，这正是用户要的"按文化类型选"。
        ///
        /// **建旗写法抄原生 `Clan.CreateSettlementRebelClan`**（本机反编译实证）：
        /// `Banner.CreateOneColoredBannerWithOneIcon(banner.GetFirstIconColor(), banner.GetPrimaryColor(), iconMeshId)`
        /// ——原版自己就用"**指定图标 + 单色底**"造家族旗，本方法只把图标换成"按文化去重后随机"。
        ///
        /// **2026-09-21 修玩家报的"标志上下颠倒"**：实证根因**不是定位**——
        /// `CreateOneColoredBannerWithOneIcon` 出来的旗是 `rotationValue 0 / mirror false`，图标 512 居中于
        /// (764,764)，与 6 国（`spcultures.xml faction_banner_key`）及诺德（`NavalDLC/kingdoms.xml`）的家族旗
        /// **完全同构**，不可能"上下颠倒"。颠倒来自**建旗整方法抛异常后退回
        /// `Banner.CreateRandomClanBanner`**：那套走 `CentralPositionedOneIcon`，是**随机镜像 + 随机旋转**
        /// （rotationValue 0.25/0.5/0.75，反编译实证），0.5 即 180°。⇒ 见下方 ① ② 的两处收口。
        /// </summary>
        /// <param name="culture">母家文化，其 `PossibleClanBannerIconsIDs` 即"文化图标池"。</param>
        /// <param name="kingdom">只用来借底色（非 null，见 <see cref="Found"/> 的入参守卫）。</param>
        private static Banner CreateCultureBanner(CultureObject culture, Kingdom kingdom)
        {
            // ① 选图标：**单独兜异常**。
            //    去重要遍历 `Clan.All` 的**每一面**旗，而 `Banner.GetIconMeshId()` 内部是
            //    `_bannerDataList[1].MeshId`——**没有越界保护**（反编译 Banner.cs:218 实证），
            //    碰上"只有底纹、没有图标"的旗就会抛 `ArgumentOutOfRangeException`。
            //    **选图标失败绝不该拖垮整面家族旗**：整方法一旦抛出去，外层 catch 会退回
            //    `CreateRandomClanBanner`，那正是"标志上下颠倒"的来源。iconId 留 -1 ⇒ 见 ② 的哨兵约定。
            int iconId = -1;
            try
            {
                iconId = PickCultureBannerIconId(culture);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 选家族旗图标失败（文化 `{culture?.StringId}`），改用原版随机图标：{ex.GetType().Name}: {ex.Message}");
            }

            // ② 建旗：`iconMeshId == -1` 是**原版自己的哨兵**（`CreateOneColoredBannerWithOneIcon`
            //    内部对它自取随机图标，反编译 Banner.cs:336 实证），所以"取不到文化图标"时
            //    **继续走这条路**，而**不是**退回随机旗——这条路出来的旗 rotation 0 / mirror false，
            //    方向永远端正（图标 512 居中于 764,764，与 6 国 + 诺德家族旗同构）。
            try
            {
                var kingdomBanner = kingdom?.Banner;
                if (kingdomBanner != null)
                {
                    var banner = Banner.CreateOneColoredBannerWithOneIcon(
                        kingdomBanner.GetFirstIconColor(), kingdomBanner.GetPrimaryColor(), iconId);
                    RoundtableDiagnostics.LogError(iconId >= 0
                        ? $"[立族·成立] 家族旗：图标 {iconId}（文化 `{culture?.StringId}` 池内去重后随机）"
                        : $"[立族·成立] 家族旗：文化 `{culture?.StringId}` 池无可用图标，已用原版随机图标（方向仍端正）");
                    return banner;
                }

                // 没有王国旗可借色（`Found` 已守卫 kingdom 非 null，此处只作防御）：
                // 原版随机旗 + 覆盖文化图标（**至少图标是对的**）
                var fallback = Banner.CreateRandomClanBanner(MBRandom.RandomInt());
                if (iconId >= 0) fallback.SetIconMeshId(iconId);
                return fallback;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 造家族旗失败，退回原版随机旗：{ex.GetType().Name}: {ex.Message}");
                return Banner.CreateRandomClanBanner(MBRandom.RandomInt());
            }
        }

        /// <summary>
        /// 按"**文化池 → 去重 → 随机 → 中立兜底**"选一个家族旗图标 id；无任何候选时返回 -1。
        ///
        /// "已占用"口径 = 现有家族旗帜的**图标 mesh id**（`Banner.GetIconMeshId()`）。
        /// ⚠️ 必须读 `Clan.ClanOriginalBanner` 而**不是** `Clan.Banner`：反编译 `Clan.Banner` getter 实证，
        /// 当"本家族 == 王国统治家族"时它**返回王国旗**——那样会把一堆不同家族误判成同一面旗，去重全错。
        /// `ClanOriginalBanner` 取的是本家族自己那一面（可能为 null，已判空）。
        /// </summary>
        private static int PickCultureBannerIconId(CultureObject culture)
        {
            var used = CollectUsedBannerIconIds();
            var neutral = MBObjectManager.Instance?.GetObject<CultureObject>(NeutralCultureId);

            int iconId = PickUnusedIcon(culture?.PossibleClanBannerIconsIDs, used);
            if (iconId >= 0) return iconId;

            if (neutral != null && !ReferenceEquals(neutral, culture))
            {
                iconId = PickUnusedIcon(neutral.PossibleClanBannerIconsIDs, used);
                if (iconId >= 0)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 文化 `{culture?.StringId}` 的旗帜图标池已用尽，改用**中立文化**图标 {iconId}");
                    return iconId;
                }
            }

            // 文化池与中立池都被占满：**放弃去重**，优先保住"图标仍出自本文化"（观感 > 唯一性）
            iconId = PickAnyIcon(culture?.PossibleClanBannerIconsIDs);
            if (iconId < 0) iconId = PickAnyIcon(neutral?.PossibleClanBannerIconsIDs);
            if (iconId >= 0)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 文化与中立的旗帜图标池均已占满，本次**放弃去重**（图标 {iconId}）");
            }
            return iconId;
        }

        /// <summary>现有家族已占用的旗帜图标 id 集合（只读 `ClanOriginalBanner`，理由见上）。</summary>
        private static HashSet<int> CollectUsedBannerIconIds()
        {
            var used = new HashSet<int>();
            foreach (var clan in Clan.All)
            {
                var banner = clan?.ClanOriginalBanner;
                if (banner == null) continue;

                // ⚠️ **必须先量长度再取 id**：`Banner.GetIconMeshId()` 内部是 `_bannerDataList[1].MeshId`，
                //    **没有越界保护**（反编译 Banner.cs:218 实证）。原版确实存在"只有底纹、没有图标"的旗
                //    （小派系/模板派系的 `banner_key` 只写第一段，如 `24.193.116.1536.1536.768.768.1.0.0`），
                //    直接取就抛 `ArgumentOutOfRangeException` ⇒ `CreateCultureBanner` 整个失败 ⇒
                //    退回**随机镜像 + 随机旋转**的原版随机旗 ⇒ 玩家看到的"家族旗标志上下颠倒"。
                //    `GetBannerDataListCount()` 是 `Banner` 的 public 方法，用它判空最省事。
                if (banner.GetBannerDataListCount() > 1) used.Add(banner.GetIconMeshId());
            }
            return used;
        }

        /// <summary>从图标池里随机取一个**未被占用**的；池子为空、或全被占用时返回 -1。</summary>
        private static int PickUnusedIcon(MBReadOnlyList<int> pool, HashSet<int> used)
        {
            if (pool == null || pool.Count == 0) return -1;
            var free = new List<int>();
            foreach (var id in pool)
                if (id >= 0 && !used.Contains(id)) free.Add(id);
            return free.Count == 0 ? -1 : free[MBRandom.RandomInt(free.Count)];
        }

        /// <summary>忽略去重，从图标池里随机取一个（兜底用）；池子为空返回 -1。</summary>
        private static int PickAnyIcon(MBReadOnlyList<int> pool)
        {
            return (pool == null || pool.Count == 0) ? -1 : pool[MBRandom.RandomInt(pool.Count)];
        }

    }
}
