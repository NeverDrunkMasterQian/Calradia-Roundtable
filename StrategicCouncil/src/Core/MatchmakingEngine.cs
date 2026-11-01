using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Models;
using System;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **皇室赐婚**（**2026-10-03 第 4 批** ·《王恩与皇室赐婚》§六"两入口，一套引擎"）。
    ///
    /// 两档（草稿口径，数值全部取自 §六 表）：
    /// · **皇室嫁女**：皇室适龄女性成员 → 国内某封臣家族的未婚成员｜目标家族关系 **+20**、君恩 **+2**；门槛：与君主关系 **≥ 0**。
    /// · **撮合两家族**：A 家未婚成员 × B 家未婚成员｜两家关系 **+15**；君主与两家各 **+5**、各记君恩 **+1**；门槛：两家关系 **≥ −10**。
    ///
    /// **执行原子性（草稿 §六 硬要求）**：**执行前一刻复核双方仍存活/未婚/独身** ——
    /// 原生自动婚姻行为独立运行、随时可能把目标"抢配走"，这是本机制最大的冲突面。
    ///
    /// **婚姻唯一出口**：`MarriageAction.Apply(a, b, showNotification)`（**已离线反射核实签名**，
    /// 与草稿 §六 末表"婚姻执行＝MarriageAction（P0 求证后定为唯一出口）"一致）。
    ///
    /// **不做**（草稿 §六 明列）：跨国婚姻、玩家自家成员婚姻、子嗣长期效果。
    /// 开关关闭 ⇒ 入口不出现、动作直接 false（**关态逐字同旧**）。
    /// </summary>
    public static partial class MatchmakingEngine
    {
        /// <summary>适龄下限（草稿说"年龄口径先 P0 求证再定"——本版取 18 并登记；`MarriageAction` 自身还会再校验，越界会被原生拒绝）。</summary>
        public const float AdultAge = 18f;

        public const int DowryRelationGain = 20;      // 嫁女：目标家族关系 +20
        public const float DowryRoyalFavor = 2f;      // 嫁女：君恩 +2（婚姻为重恩）
        public const int DowryMinRelation = 0;        // 嫁女门槛：目标家族与君主关系 ≥ 0

        public const int BrokerRelationGain = 15;     // 撮合：两家关系 +15
        public const int BrokerRulerRelationGain = 5; // 撮合：君主与两家各 +5
        public const float BrokerRoyalFavor = 1f;     // 撮合：各记君恩 +1（做媒之情）
        // 撮合门槛：两家关系 ≥ −10（仇家不硬凑，仇越深越不撮）。
        // ⚠️ **2026-10-06 全量审核 P2-3 订正**：本值原为 **-30**，与变更案 §六 的 **≥ −10** 及本行注释都不符
        //   （实测核对时"注释说 −10、代码是 −30"）。按案文（用户批准的规格）**改回 −10**，注释与实现同源。
        public const int BrokerMinRelation = -10;

        public static bool Enabled => Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled == true
            || Settings.RoundtableSettings.Instance?.RoyalFavorEnabled == true;   // 案一独立开关（2026-10-03）

        /// <summary>
        /// **他是不是自己家族的族长**。
        ///
        /// **2026-10-24 用户拍板（取代 2026-10-04 的"族长一律不得联姻"）**：
        ///   · **男族长 ⇒ 可外娶**：新娘迁入他家，他自己不动 ⇒ 不存在"族长被迁走"的半桩；
        ///   · **女族长 ⇒ 不外嫁，改入赘**：新郎迁入她家，她自己不动；
        ///   · **双方都是族长 ⇒ 不办**：无论谁当接收方，另一方都得被迁出 ⇒ 必然半桩。
        /// ⇒ 判据由"任一方是族长就拒"收窄为"**被迁出的那一方是族长才拒**"（见 `ResolveDestClan`／`CanPairByLeaderRule`／`Marry`）。
        /// ⚠️ **吸纳那条线仍一律拒绝族长**：它要的正是"把此人迁进皇室"（`IsSafeToLeave` 里独立挡着，不走本判据）。
        /// </summary>
        public static bool IsLeaderOfHisClan(Hero h)
            => h != null && h.Clan != null && h.Clan.Leader == h;

        /// <summary>**可婚**（通用判据：存活 ＋ 未婚 ＋ 适龄）。**不按族长身份排除** —— 族长能否参与由"谁被迁出"决定。</summary>
        public static bool IsMarriageable(Hero h)
            => h != null && h.IsAlive && h.Spouse == null && h.Age >= AdultAge;

        /// <summary>
        /// 某家的"可婚成员"：存活 ＋ 未婚 ＋ 适龄 ＋ 指定性别（null ⇒ 不限）。
        /// <paramref name="mustMigrate"/>＝true 表示**这个人注定要被迁出本家**（吸纳／求配的"出去的那位"）⇒ 族长直接排除。
        /// </summary>
        public static Hero FindEligible(Clan clan, bool? female, bool mustMigrate = false)
        {
            if (clan?.Heroes == null) return null;
            return clan.Heroes.FirstOrDefault(h =>
                IsMarriageable(h)
                && (!mustMigrate || !IsLeaderOfHisClan(h))
                && (!female.HasValue || h.IsFemale == female.Value));
        }

        /// <summary>执行前一刻的**原子复核**（草稿 §六）：人还在、还没配偶、还够岁。族长能否参与交给 `Marry` 按"谁被迁出"判。</summary>
        public static bool StillEligible(Hero h) => IsMarriageable(h);

        // ══ **"此刻能不能被原版婚姻通道受理"**（**2026-10-25** · IL 实证）════════════════
        // 取证：`DefaultMarriageModel.IsSuitableForMarriage`（游戏 1.5.4，Mono.Cecil 只读反汇编）的硬条件是
        //   ① `Hero.IsActive`（HeroState == Active）
        //   ② `Spouse == null`
        //   ③ **`IsLord`（Occupation == Lord，枚举值 3）**
        //   ④ `!IsMinorFactionHero`／`!IsNotable`／`!IsTemplate`
        //   ⑤ `PartyBelongedTo?.MapEvent == null`（不在战斗中）
        //   ⑥ **`PartyBelongedTo?.Army == null`（不在军团中）**
        //   ⑦ `IMarriageOfferCampaignBehavior.IsHeroEngaged` 为假（未订婚）
        //   ⑧ 年龄 ≥ `MinimumMarriageAgeMale/Female`（本版都是 18）
        // 而 `Hero.CanMarry()` = `IsSuitableForMarriage(this)` ＋ `CanHeroMarry` 事件；
        // `MarriageAction.ApplyInternal` 第一步就是 `IsCoupleSuitableForMarriage`，不认可只 `Debug.Print` 一句就 return（不抛）。
        //
        // ⚠️ **为什么不能只调 `IsSuitableForMarriage` 当预筛**：③ 要求 `IsLord`，而"嫁女"的对象可能
        //   是**流浪者**（本 MOD 的正规路径：先转 Lord 再婚）。所以这里复刻除 ③ 以外的硬条件，
        //   把 ③ 交给 `Marry` 在"转 Lord 之后"再让原生兜住。
        //
        // ⚠️ **2026-10-25 用户实测**：`亦克楞 × 可逻特` 被原生拒绝，但旧代码已先把亦克楞
        //   "卸伴侣 ＋ 转 Lord" 做了才判 ⇒ 人从流浪者变成了家族成员（看起来"出去了"），
        //   却没成婚、还留在玩家队伍里（进战斗照跟）。判定必须排在**任何状态改写之前**。

        /// <summary>不可婚原因键（`null` ⇒ 此刻可送进婚姻通道）。键给 UI 做双语映射，日志直接用键。</summary>
        public static string MarriageBlockReasonKey(Hero h)
        {
            if (h == null) return "missing";
            if (!h.IsAlive) return "dead";
            if (!h.IsActive) return "inactive";
            if (h.Spouse != null) return "married";
            if (h.IsMinorFactionHero) return "minor_faction";
            if (h.IsNotable) return "notable";
            if (h.IsTemplate) return "template";
            if (h.PartyBelongedToAsPrisoner != null) return "prisoner";
            if (h.PartyBelongedTo?.MapEvent != null) return "battle";
            if (h.PartyBelongedTo?.Army != null) return "army";     // ← 本轮实测最可能的拦路者
            if (IsHeroEngaged(h)) return "engaged";
            if (h.Age < AdultAge) return "too_young";

            var clan = h.Clan;
            if (clan == null) return "no_clan";
            if (clan.IsBanditFaction || clan.IsRebelClan || clan.IsEliminated) return "clan_banned";

            // ③ 的例外：流浪者会在 `Marry` 里先转 Lord；其余职业（工匠/商人/名流…）原版一律不认。
            if (!h.IsLord && !h.IsWanderer) return "occupation";
            return null;
        }

        /// <summary>原版"是否订婚"（1.5.4 才有 `IMarriageOfferCampaignBehavior.IsHeroEngaged`；取不到就按未订婚）。</summary>
        private static bool IsHeroEngaged(Hero h)
        {
            try
            {
                var behavior = Campaign.Current?.GetCampaignBehavior<TaleWorlds.CampaignSystem.CampaignBehaviors.IMarriageOfferCampaignBehavior>();
                return behavior != null && behavior.IsHeroEngaged(h);
            }
            catch { return false; }
        }

        /// <summary>
        /// **成婚后的接收家族**（**2026-10-24** · 用户口径"男族长外娶／女族长招赘"）：
        ///   ① 调用方指定优先（吸纳／求配的 receiver）；
        ///   ② **女方是族长而男方不是** ⇒ **入赘**，接收方＝女方家；
        ///   ③ 其余 ⇒ 传统，接收方＝男方家（**男族长外娶**走的正是这条）。
        /// </summary>
        public static Clan ResolveDestClan(Hero bride, Hero groom, Clan receiver = null)
        {
            if (receiver != null) return receiver;
            if (bride == null || groom == null) return null;
            if (IsLeaderOfHisClan(bride) && !IsLeaderOfHisClan(groom)) return bride.Clan;
            return groom.Clan;
        }

        /// <summary>
        /// **这一对能不能办**（纯判据，UI 预筛与执行层同源）：
        /// 异性 ＋ 接收方明确 ＋ **被迁出的那一方不是族长**。
        /// 双方都是族长 ⇒ 必有一方要被迁出 ⇒ false（这就是"两族不能互相吞并族长"的原因）。
        /// </summary>
        public static bool CanPairByLeaderRule(Hero a, Hero b)
        {
            if (a == null || b == null) return false;
            if (a.IsFemale == b.IsFemale) return false;
            Hero bride = a.IsFemale ? a : b;
            Hero groom = a.IsFemale ? b : a;
            Clan dest = ResolveDestClan(bride, groom);
            if (dest == null) return false;
            Hero leaving = (bride.Clan == dest) ? groom : bride;
            return !IsLeaderOfHisClan(leaving);
        }

        /// <summary>两组人里是否存在一对**能成立**的异性配对（配对规则与 `Marry` 同源；用于家族级"可办"预判）。</summary>
        public static bool AnyPair(System.Collections.Generic.IEnumerable<Hero> left,
                                   System.Collections.Generic.IEnumerable<Hero> right)
        {
            if (left == null || right == null) return false;
            foreach (var a in left)
            {
                if (!IsMarriageable(a)) continue;
                foreach (var b in right)
                {
                    if (!IsMarriageable(b)) continue;
                    if (CanPairByLeaderRule(a, b)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// **在两家里挑出第一对能成立的配对**（**2026-10-24**：取代原来"各取第一个异性"的取人法）。
        /// 旧取人法在"第一家第一个是女族长、第二家第一个是男族长"时会挑出一对**双方都是族长**的组合，
        /// 即便两家各自都还有别的可配成员也会落空 ⇒ 现在按配对规则枚举，天然覆盖双向。
        /// </summary>
        public static bool TryPickPair(Clan a, Clan b, out Hero pa, out Hero pb)
        {
            pa = null; pb = null;
            if (a?.Heroes == null || b?.Heroes == null) return false;
            foreach (var x in a.Heroes)
            {
                if (!IsMarriageable(x)) continue;
                foreach (var y in b.Heroes)
                {
                    if (!IsMarriageable(y)) continue;
                    if (!CanPairByLeaderRule(x, y)) continue;
                    pa = x; pb = y;
                    return true;
                }
            }
            return false;
        }

        /// <summary>**嫁女取人**：皇室女（按年龄降序、≥40 不参与）× 目标家男丁里挑第一对能成立的。</summary>
        public static bool TryPickDowryPair(Kingdom kingdom, Clan target, out Hero bride, out Hero groom)
        {
            bride = null; groom = null;
            var brides = RoyalBridesByAge(kingdom?.RulingClan);
            var grooms = target?.Heroes?.Where(h => h != null && !h.IsFemale && IsMarriageable(h)).ToList();
            if (brides.Count == 0 || grooms == null || grooms.Count == 0) return false;
            foreach (var br in brides)
            {
                foreach (var g in grooms)
                {
                    if (!CanPairByLeaderRule(br, g)) continue;
                    bride = br; groom = g;
                    return true;
                }
            }
            return false;
        }

        public static bool CanDowry(Kingdom kingdom, Clan target, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan == null || target == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (target == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }
            var brides = RoyalBridesByAge(kingdom.RulingClan);
            if (brides.Count == 0) { reason = Localizer.Get("match_reason_no_bride"); return false; }
            // **2026-10-24**：不再只判"他家有没有可婚男丁"，而判"**是否存在一对能成立的配对**"——
            // 男族长可外娶、女族长要招赘、**双方都是族长则一对也配不成**（与 `Marry` 同源，见 `CanPairByLeaderRule`）。
            var grooms = target.Heroes?.Where(h => h != null && !h.IsFemale);
            if (!AnyPair(brides, grooms)) { reason = Localizer.Get("match_reason_no_groom"); return false; }
            int rel = kingdom.RulingClan.GetRelationWithClan(target);
            if (rel < DowryMinRelation) { reason = Localizer.Get("match_reason_relation", rel, DowryMinRelation); return false; }
            return true;
        }

        public static bool CanBroker(Kingdom kingdom, Clan a, Clan b, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan == null || a == null || b == null || a == b) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            // **2026-10-24**：同上 —— 判"存在能成立的配对"，不是判"两家各自有人"。
            if (!AnyPair(a.Heroes, b.Heroes)) { reason = Localizer.Get("match_reason_no_groom"); return false; }
            int rel = a.GetRelationWithClan(b);
            if (rel < BrokerMinRelation) { reason = Localizer.Get("match_reason_relation", rel, BrokerMinRelation); return false; }
            return true;
        }

        /// <summary>**皇室嫁女**（**2026-10-03**：改为"替调用方挑人后委派" —— 指定人物的实现在 `DowryWithHeroes`，两处共用同一份口径）。</summary>
        public static bool Dowry(Kingdom kingdom, KingdomState state, Clan target)
        {
            if (!CanDowry(kingdom, target, out _)) return false;

            // **2026-10-24**：按配对规则取人（男族长外娶／女族长招赘／双方都是族长跳过）。
            // 旧写法"皇室取最年长、对方取第一个男丁"会在族长组合上取到一对不可办的，白跑一次。
            if (!TryPickDowryPair(kingdom, target, out var bride, out var groom)) return false;
            return DowryWithHeroes(kingdom, state, target, bride, groom);
        }

        /// <summary>
        /// **指定人物的皇室嫁女**（用户 2026-10-03："嫁女的逻辑也复用撮合的逻辑，先选 A，后选 B"——
        /// A ＝ 皇室女、B ＝ 对方家与其男丁 ⇒ **选定人物即嫁**）。
        /// 意愿门与旧实现逐字同源；**方向由 `Marry` 按性别归位**（**皇室女加入对方家**，不会反向）。
        /// </summary>
        public static bool DowryWithHeroes(Kingdom kingdom, KingdomState state, Clan target, Hero bride, Hero groom)
        {
            if (!CanDowry(kingdom, target, out _)) return false;
            if (!StillEligible(bride) || !StillEligible(groom))
            {
                RoundtableDiagnostics.Log($"[赐婚] 嫁女复核未过（所选人物生死/婚配状态已变）⇒ 不执行：{kingdom.RulingClan?.Name} → {target?.Name}");
                return false;
            }

            // **案一 §六**：**意愿评估** ⇒ 不过就**被拒**（关系 −2 面子、留痕、婚事不办、不占账）。
            int will = MatchWillingness.Score(
                kingdom.RulingClan.Leader.GetRelation(target.Leader), bride.Age, groom.Age,
                kingdom.RulingClan.Tier, target.Tier, 0);
            if (!MatchWillingness.IsWilling(will))
            {
                ChangeRelationSafe(kingdom.RulingClan.Leader, target.Leader, -MatchWillingness.RefusalRelationPenalty);
                RoundtableDiagnostics.LogError(
                    $"[赐婚] {target.Name} 婉拒了皇室嫁女（意愿 {will} < 0）｜关系 -{MatchWillingness.RefusalRelationPenalty}");
                RoundtableDiagnostics.Notify(Localizer.Get("veto_marriage_refused", target.Name, MatchWillingness.RefusalRelationPenalty));   // **2026-10-04 否决权**：被婉拒要说一声（玩家是发起方时尤其）
                return false;
            }

            if (!Marry(bride, groom)) return false;   // 方向在 Marry 内按性别归位；**配偶未互指 ⇒ 视为未成婚，不记关系/君恩**
            ChangeRelationSafe(kingdom.RulingClan.Leader, target.Leader, DowryRelationGain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, target.StringId, (int)DowryRoyalFavor, RoundtableEngine.CurrentDay);

            RoundtableDiagnostics.LogError(
                $"[赐婚] 皇室嫁女：{kingdom.RulingClan.Name} 的 {bride.Name} 嫁入 {target.Name}（{groom.Name}）"
                + $"｜关系 +{DowryRelationGain}｜君恩 +{DowryRoyalFavor:F0}");
            return true;
        }

        /// <summary>**撮合两家族**：两家各出一名未婚成员成婚。</summary>
        public static bool Broker(Kingdom kingdom, KingdomState state, Clan a, Clan b)
        {
            if (!CanBroker(kingdom, a, b, out _)) return false;

            // **2026-10-24**：取人改为"按配对规则枚举两家"（`TryPickPair`）——
            // 既覆盖原先的双向重试（A 女 × B 男 / A 男 × B 女），也能跳过"双方都是族长"这类凑不成对的组合。
            if (!TryPickPair(a, b, out var pa, out var pb))
            {
                RoundtableDiagnostics.Log($"[赐婚] 撮合复核未过（两家凑不出能成立的异性对子）⇒ 不执行：{a.Name} × {b.Name}");
                return false;
            }

            // **2026-10-03**：指定人物之后的共用实现搬进 `BrokerWithHeroes` ——
            // 起因：UI 改成"选 A 家 → 选 A 人 → 选 B 家 → 选 B 人 ⇒ 选定人物即撮合"的四步向导。
            // 口径：本方法只负责"替调用方挑人"；意愿／成婚／关系／君恩／和解／日志**只有一份实现**，全在下面那个方法里。
            return BrokerWithHeroes(kingdom, state, a, pa, b, pb);
        }

        /// <summary>
        /// **指定两位人物的撮合**（**2026-10-03 用户口径**：先选 A 家族 → 选 A 家人物 → 选 B 家族 → 选 B 家人物，
        /// **选定人物确定就直接撮合**）。意愿仍按**两家各自**判（不过 ⇒ 婉拒：关系 −2、留痕）；
        /// 成婚走 `Marry`（登记"本府作媒" ＋ 原生 `MarriageAction`）。
        /// </summary>
        public static bool BrokerWithHeroes(Kingdom kingdom, KingdomState state, Clan a, Hero pa, Clan b, Hero pb)
        {
            if (!CanBroker(kingdom, a, b, out _)) return false;
            if (!StillEligible(pa) || !StillEligible(pb))
            {
                RoundtableDiagnostics.Log($"[赐婚] 撮合复核未过（所选人物生死/婚配状态已变）⇒ 不执行：{a.Name} × {b.Name}");
                return false;
            }

            int willA = MatchWillingness.Score(a.GetRelationWithClan(b), pa.Age, pb.Age, a.Tier, b.Tier,
                kingdom.RulingClan.Leader.GetRelation(a.Leader));
            int willB = MatchWillingness.Score(a.GetRelationWithClan(b), pa.Age, pb.Age, a.Tier, b.Tier,
                kingdom.RulingClan.Leader.GetRelation(b.Leader));
            if (!MatchWillingness.IsWilling(willA) || !MatchWillingness.IsWilling(willB))
            {
                var refuser = willA <= willB ? a : b;
                ChangeRelationSafe(kingdom.RulingClan.Leader, refuser.Leader, -MatchWillingness.RefusalRelationPenalty);
                RoundtableDiagnostics.LogError(
                    $"[赐婚] {refuser.Name} 婉拒了君主的撮合（意愿 {Math.Min(willA, willB)} < 0）｜关系 -{MatchWillingness.RefusalRelationPenalty}");
                RoundtableDiagnostics.Notify(Localizer.Get("veto_marriage_refused", refuser.Name, MatchWillingness.RefusalRelationPenalty));   // 同上
                return false;
            }

            if (!Marry(pa, pb)) return false;   // 同上：以"配偶互指"为成功判据
            ChangeRelationSafe(a.Leader, b.Leader, BrokerRelationGain);
            ChangeRelationSafe(kingdom.RulingClan.Leader, a.Leader, BrokerRulerRelationGain);
            ChangeRelationSafe(kingdom.RulingClan.Leader, b.Leader, BrokerRulerRelationGain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, a.StringId, (int)BrokerRoyalFavor, RoundtableEngine.CurrentDay);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, b.StringId, (int)BrokerRoyalFavor, RoundtableEngine.CurrentDay);

            // **案一 §六 ＋ 案二 §十**：两家若分属**敌对派系** ⇒ 做媒促成**派系敌对缓解**（距离 −2）。
            RoundtableEngine.EaseHostileFactions(state, a, b);

            RoundtableDiagnostics.LogError(
                $"[赐婚] 君主撮合：{a.Name} 的 {pa.Name} × {b.Name} 的 {pb.Name}"
                + $"｜两家关系 +{BrokerRelationGain}｜君主与两家各 +{BrokerRulerRelationGain}、各记君恩 +{BrokerRoyalFavor:F0}");
            return true;
        }


        // ══ **AI 皇室嫁女**（案一 §六）══════════════════════════════════════════════════════
        // 用户 2026-10-03 拍板（**开**）四条：
        //   ① 频率：每国**约 2 年** ≤1 次；② 顺序：**先出嫁老的，再出嫁小的**（按年龄降序）；
        //   ③ **30 岁前必须出嫁**（28 岁起不等窗口 ＝ 软线；过 30 属已破硬线，照办）；④ **40 岁及以上不参与**。
        // 红线 8：**玩家当君主** ⇒ 不代决（他走赐婚 UI）；**玩家是臣属** ⇒ 走 `TryAskPlayerClan` 的求配弹框（同源 `Dowry`）。

        /// <summary>AI 嫁女频率：每国约 **2 年** ≤1 次（用户 2026-10-03）。</summary>
        public const int AiDowryIntervalDays = 720;

        /// <summary>软线：王室女性到 **28 岁**就**不再等窗口**（"差不多最迟 30 岁前出嫁" ⇒ 提前两年动手）。</summary>
        public const float AiDowryUrgentAge = 28f;

        /// <summary>硬线：**30 岁**（用户口径 —— 到点必须出嫁，除非确实没有可婚人选）。</summary>
        public const float AiDowryHardAge = 30f;

        /// <summary>**40 岁及以上不参与**（用户 2026-10-03；"四十岁以上"按 **≥40** 取，宁严不宽）。</summary>
        public const float AiDowryMaxAge = 40f;

        /// <summary>可婚年龄段（**纯函数**，可单测）：成年 ∧ **未满 40**。</summary>
        public static bool InDowryBand(float age) => age >= AdultAge && age < AiDowryMaxAge;

        /// <summary>是否已到"不等窗口"的年纪（**纯函数**）：≥28（含已过 30 硬线者）。</summary>
        public static bool IsDowryUrgent(float age) => age >= AiDowryUrgentAge;


        /// <summary>王室可婚女性，**按年龄降序**（先出嫁老的，再出嫁小的；≥<see cref="AiDowryMaxAge"/> 不参与）。</summary>
        public static System.Collections.Generic.List<Hero> RoyalBridesByAge(Clan royal)
            => royal?.Heroes == null
                ? new System.Collections.Generic.List<Hero>()
                : royal.Heroes.Where(h => h != null && h.IsFemale && StillEligible(h) && InDowryBand(h.Age))
                       .OrderByDescending(h => h.Age).ToList();

        /// <summary>
        /// **AI 君主嫁女**（案一 §六"按政治需要自动做媒——高影响力家族拉拢（嫁女）"；用户 2026-10-03 拍板开）。
        /// 选女婿家口径（我拍、已登记）：**高影响力 ＋ 关系冷 ＋ 君恩少 ＋ 门当户对** 四者加权 ——
        /// 要的就是"**拉拢最该拉的那一家**"（关系冷、还不感恩的强者，才是嫁女能换来的东西）。
        /// 被拒（意愿不过）走 `Dowry` 的婉拒分支（关系 −2、留痕）；**非急件**记窗口免得天天试，**急件**不记 ⇒ 次日继续试（可能换一家）。
        /// </summary>
        public static void TryAutoDowry(Kingdom kingdom, KingdomState state)
        {
            if (!Enabled || kingdom?.RulingClan?.Leader == null || state == null) return;
            var playerClan = Clan.PlayerClan;
            if (kingdom.RulingClan == playerClan) return;          // 红线 8：玩家当君主 ⇒ 他自己在赐婚 UI 里定

            var brides = RoyalBridesByAge(kingdom.RulingClan);
            if (brides.Count == 0) return;

            var bride = brides[0];                                  // **先出嫁老的**
            bool urgent = IsDowryUrgent(bride.Age);                  // 28 岁起不等窗口；≥30 属"已破硬线"更要赶
            int today = RoundtableEngine.CurrentDay;
            string key = kingdom.StringId ?? "";
            if (!urgent && !AiActionLedger.IsDue(state?.AiActions, key, AiActionLedger.Dowry, today, AiDowryIntervalDays)) return;

            Clan best = null;
            Hero groom = null;
            int bestScore = int.MinValue;
            foreach (var t in kingdom.Clans)
            {
                if (t == null || t == kingdom.RulingClan || t.Leader == null) continue;
                if (t == playerClan) continue;                      // 玩家家走"求配弹框"那条线（红线 8）
                if (!CanDowry(kingdom, t, out _)) continue;
                if (!TryPickDowryPair(kingdom, t, out _, out var g)) continue;   // 取人规则与 Dowry 同源

                int score = (int)(t.Influence / 100f)                                        // ① 高影响力
                          + Math.Max(0, 40 - kingdom.RulingClan.Leader.GetRelation(t.Leader)) // ② 关系冷
                          + Math.Max(0, 10 - GraceEngine.RoyalFavorOf(state, t)) * 2          // ③ 君恩少
                          + (PowerPairKind(kingdom.RulingClan.Tier, t.Tier) == 1 ? 5 : 0);    // ④ 门当户对
                if (score > bestScore) { bestScore = score; best = t; groom = g; }
            }
            if (best == null) return;

            bool done = Dowry(kingdom, state, best);
            if (done || !urgent) AiActionLedger.Note(state?.AiActions, key, AiActionLedger.Dowry, today);         // 非急件：试过就等下一窗口（免得天天骚扰同一家）

            if (done)
            {
                string why = bride.Age >= AiDowryHardAge
                    ? $"⚠️ **已破 {AiDowryHardAge:F0} 岁硬线**（{bride.Age:F0} 岁）⇒ 不等窗口，当天赶办"
                    : urgent
                        ? $"**软线**（{bride.Age:F0} 岁）⇒ 不等窗口，赶在 {AiDowryHardAge:F0} 岁前"
                        : $"常规窗口（约 {AiDowryIntervalDays / 365} 年一次）";
                RoundtableDiagnostics.LogError(
                    $"[赐婚] **AI 嫁女**：{kingdom.RulingClan.Name} 的 {bride.Name}（{bride.Age:F0} 岁）嫁入 {best.Name}（{groom.Name}）"
                    + $"｜{why}｜下次至早第 {today + AiDowryIntervalDays} 天");
                GraceEngine.Announce(Localizer.Pick(
                    $"[赐婚] {kingdom.Name}：{bride.Name}（{bride.Age:F0} 岁）嫁入 {best.Name}",
                    $"[Marriage] {kingdom.Name}: {bride.Name} married into {best.Name}"));
            }
        }
        // ── **作媒成婚的登记**（供原生 `MarriageAction` 钩子区分"作媒成婚 / 被抢先"）──────────
        // ⚠️ **2026-10-06 字段闭合批（清理点补齐）**：原为 `HashSet<string>` 且**从不清理** ——
        // 登记后既不结婚、也不触发"被抢亲"的条目会**永久留存**（结构上无界：一天最多几十条，长局累积；
        // 这是本批清点里唯一被判"可能无界"的运行期集合）。现改为 `key → 登记日` 字典 ＋
        // **惰性裁剪**（登记时顺手丢掉超过 `PlannedPairTtlDays` 的旧条目）＋ **换局清空**。
        private const int PlannedPairTtlDays = 180;   // 作媒到成婚的正常跨度远小于此；超期即视为"这桩没成"
        private static readonly System.Collections.Generic.Dictionary<string, int> PlannedPairs =
            new System.Collections.Generic.Dictionary<string, int>();

        private static string PairKey(Hero a, Hero b)
        {
            if (a == null || b == null) return null;
            string x = a.StringId ?? a.Name?.ToString() ?? "";
            string y = b.StringId ?? b.Name?.ToString() ?? "";
            return string.CompareOrdinal(x, y) <= 0 ? x + "|" + y : y + "|" + x;
        }

        /// <summary>惰性裁剪：丢掉登记超过 <see cref="PlannedPairTtlDays"/> 的条目（每次登记时跑一遍，成本 O(表长)）。</summary>
        private static void PrunePlannedPairs(int today)
        {
            if (PlannedPairs.Count == 0 || today <= 0) return;
            var doomed = new System.Collections.Generic.List<string>();
            foreach (var kv in PlannedPairs)
                if (kv.Value > 0 && today - kv.Value > PlannedPairTtlDays) doomed.Add(kv.Key);
            foreach (var k in doomed) PlannedPairs.Remove(k);
        }

        /// <summary>换局/读档复位（由 <see cref="RoundtableSessionReset"/> 调用；防上一局的英雄对带进新局）。</summary>
        public static void ResetSessionStatics() => PlannedPairs.Clear();

        /// <summary>登记"这一对是本府作媒"（成婚钩子据此销账；被抢先时也要认得出人）。</summary>
        public static void NotePlanned(Hero a, Hero b)
        {
            string k = PairKey(a, b);
            if (string.IsNullOrEmpty(k)) return;
            int today = 0;
            try { today = RoundtableEngine.CurrentDay; } catch { /* 无战役环境（单测）⇒ 记 0，不参与 TTL 裁剪 */ }
            PrunePlannedPairs(today);
            PlannedPairs[k] = today;
        }

        /// <summary>成婚钩子用：这一对**是**本府作媒 ⇒ 销账并返回 true。</summary>
        public static bool ConsumePlanned(Hero a, Hero b)
        {
            string k = PairKey(a, b);
            return !string.IsNullOrEmpty(k) && PlannedPairs.Remove(k);
        }

        /// <summary>成婚钩子用：此人是否在任一"本府作媒"的婚约里（识别**被抢亲**）。</summary>
        public static bool IsPendingHero(Hero h)
        {
            if (h == null) return false;
            string id = h.StringId ?? h.Name?.ToString() ?? "";
            if (string.IsNullOrEmpty(id)) return false;
            foreach (var k in PlannedPairs.Keys)
                if (k != null && (k.StartsWith(id + "|") || k.EndsWith("|" + id))) return true;
            return false;
        }

        /// <summary>被抢先之后清账（免得同一个人反复触发"抢先"日志）。</summary>
        public static void ForgetPending(Hero h)
        {
            if (h == null) return;
            string id = h.StringId ?? h.Name?.ToString() ?? "";
            if (string.IsNullOrEmpty(id)) return;
            var doomed = new System.Collections.Generic.List<string>();
            foreach (var k in PlannedPairs.Keys)
                if (k != null && (k.StartsWith(id + "|") || k.EndsWith("|" + id))) doomed.Add(k);
            foreach (var k in doomed) PlannedPairs.Remove(k);
        }

        // ── **AI 向玩家家族求配**（2026-10-03 补齐 · 案一 §六 · 红线 8：不代玩家决策）──────────

        /// <summary>玩家婉拒求配：关系 −2（面子）＋ 留痕（不记君恩、不占任何账）。</summary>
        public static void NotePlayerRefusal(Kingdom kingdom, Clan playerClan)
        {
            if (kingdom?.RulingClan?.Leader == null || playerClan?.Leader == null) return;
            ChangeRelationSafe(kingdom.RulingClan.Leader, playerClan.Leader, -MatchWillingness.RefusalRelationPenalty);
            RoundtableDiagnostics.LogError(
                $"[赐婚] 你婉拒了 {kingdom.RulingClan.Name} 的求配｜关系 -{MatchWillingness.RefusalRelationPenalty}");
        }

        /// <summary>
        /// AI 君主可向"**臣属于本国的玩家家族**"献女求配（**弹确认框**，见 `UI.RoyalMarriageAsk`）。
        /// 频控与 AI 做媒同源（每国每 `AutoMatchIntervalDays` 天 ≤1 次：问过就等下一轮，免得骚扰）。
        /// 口径：这一档**不套意愿公式** —— 公式是给 NPC 家的；对玩家，**红线 8 高于公式**（只问人不问数）。
        /// </summary>
        public static void TryAskPlayerClan(Kingdom kingdom, KingdomState state)

        {

            if (!Enabled || kingdom?.RulingClan == null || state == null) return;



            var playerClan = Clan.PlayerClan;

            if (playerClan == null || playerClan.Kingdom != kingdom || playerClan == kingdom.RulingClan) return;

            if (playerClan.Leader == null) return;



            int today = RoundtableEngine.CurrentDay;

            string key = kingdom.StringId ?? "";

            if (!AiActionLedger.IsDue(state?.AiActions, key, AiActionLedger.Matchmake, today, AutoMatchIntervalDays)) return;



            // **2026-10-03 封臣实测**：求配不限定"皇室女" —— **以异性为准**（皇室男 ⇒ 配封臣家女性，反之亦然）。

            // **2026-10-24**：求配的语义是"**把皇室这位送到你家**" ⇒ 皇室这侧是**迁出方**，
            // 必须传 `mustMigrate: true` 排除族长（否则君主本人会被当成"待嫁女/待娶男"往外送）。
            var royal = FindEligible(kingdom.RulingClan, null, mustMigrate: true);

            if (royal == null) return;

            // 对方家那位是**接收方**，可以是族长：男族长外娶（皇室女入他家）／女族长招赘（皇室男入她家）。
            var spouse = FindEligible(playerClan, !royal.IsFemale);

            if (spouse == null) return;

            if (kingdom.RulingClan.GetRelationWithClan(playerClan) < DowryMinRelation) return;



            AiActionLedger.Note(state?.AiActions, key, AiActionLedger.Matchmake, today);

            RoundtableDiagnostics.LogError($"[赐婚] {kingdom.Name} 君主向你提出**求配**：皇室 {royal.Name}（{(royal.IsFemale ? "女" : "男")}）配你家的 {spouse.Name} —— 求配 ≠ 抢亲，须你应允");

            UI.RoyalMarriageAsk.Ask(kingdom, state, playerClan, royal, spouse);

        }

        private static bool Marry(Hero a, Hero b, Clan receiver = null)

        {

            // 方向与接收方（2026-10-03 封臣实测定案）：

            // · 原生 `MarriageAction.Apply(first, second, …)` 的第一参是"接收方"，且原生规则是"统治家族不丢人、外人并入"；

            // · 这里按性别归位只为让原生配偶逻辑成立，**谁入谁家一律由 `receiver` 决定**（嫁女/求配＝封臣家，撮合＝传统）。

            Hero groom = (a != null && a.IsFemale) ? b : a;

            Hero bride = (a != null && a.IsFemale) ? a : b;

            if (groom == null || bride == null) return false;



            // 只做异性配对（2026-10-03 封臣实测：出过"皇室男赐婚给男性玩家角色"）

            if (groom.IsFemale == bride.IsFemale)

            {

                RoundtableDiagnostics.LogError($"[赐婚] 拒绝同性配对：{bride.Name} × {groom.Name}（皇室赐婚与撮合一律异性）");

                return false;

            }



            // **族长参与规则**（**2026-10-24 用户拍板**，取代 2026-10-04 的"族长一律不得联姻"）：
            //   · **男族长 ⇒ 可外娶**：接收方＝他家，新娘迁入，他自己不动；
            //   · **女族长 ⇒ 不外嫁，改入赘**：接收方＝她家，新郎迁入，她自己不动；
            //   · **双方都是族长 ⇒ 不办**：无论谁当接收方，另一方都要被迁出 ⇒ 必然半桩。
            // ⇒ 只拦"**被迁出的那一方是族长**"，不再按身份一刀切。
            var destClan = ResolveDestClan(bride, groom, receiver);

            if (destClan == null) { RoundtableDiagnostics.LogError("[赐婚] 无接收家族 ⇒ 不办"); return false; }

            foreach (var h in new[] { bride, groom })
            {
                if (h == null || h.Clan == destClan) continue;
                if (!IsLeaderOfHisClan(h)) continue;
                RoundtableDiagnostics.LogError(
                    $"[赐婚] **拒绝**：{h.Name} 是 {h.Clan?.Name} 的族长，而本桩要他/她迁入 {destClan.Name}"
                    + " ⇒ 族长不能被迁出（男族长应外娶、女族长应招赘；双方都是族长则本桩不办）");
                return false;
            }



            // ★ **2026-10-25 铁律：判定排在一切状态改写之前**（用户实测：`亦克楞` 从流浪者变成
            //   "家族成员"、人却没嫁出去，且仍在玩家队伍里进战斗）。
            //   旧写法先"卸伴侣 ＋ 转 Lord"、再判原生；原生不认可就 return ⇒ 副作用留在人身上，成了半桩。
            //   现在先用 `MarriageBlockReasonKey` 复刻原版硬条件（不含 IsLord，流浪者留给下一步转），
            //   不通过 ⇒ **零改动**返回。
            foreach (var h in new[] { bride, groom })
            {
                string block = MarriageBlockReasonKey(h);
                if (block == null) continue;

                RoundtableDiagnostics.Log(
                    $"[赐婚] 跳过（此刻不可婚·{block}）：{bride.Name} × {groom.Name}"
                    + $"｜{h.Name}：IsLord={h.IsLord} IsWanderer={h.IsWanderer} 职业={h.Occupation}"
                    + $" 军团={(h.PartyBelongedTo?.Army == null ? "无" : "有")}"
                    + $" 战斗={(h.PartyBelongedTo?.MapEvent == null ? "无" : "有")}"
                    + $" 婚约={(h.Spouse == null ? "无" : "有")}｜未改动任何状态");
                return false;
            }

            // 记原态：原生复核若仍不认可（近亲／Romance 预约／其它 MOD 的 CanHeroMarry 事件），
            // 回滚下面几步，绝不把半桩留在人身上。
            // **2026-10-25 第二次实机补记**：`_clan` 也必须存原值 —— 下面的"预写家族"会改它，
            // 只回滚 Occupation / CompanionOf 会把人留在"已入族却没成婚"的半桩态。
            var oldCompanion = new[] { bride.CompanionOf, groom.CompanionOf };
            var oldOccupation = new[] { bride.Occupation, groom.Occupation };
            var oldRawClan = new[] { GetRawClan(bride), GetRawClan(groom) };

            // ══ **0) 先预写 `_clan` ＝ 接收方**（**2026-10-25 第二次实机被拒的根因**）════════════════
            // `Hero.get_Clan` 的 IL ＝ `CompanionOf ?? _clan`；`set_Clan` 只写 `_clan`，二者互不影响。
            // 旧写法"先卸伴侣、后迁家族"会让**流浪者同伴**在卸掉 `CompanionOf` 之后 `Clan` 读成 **null**，
            // 而原生 `DefaultMarriageModel.IsCoupleSuitableForMarriage` **第一句**就是
            //     `IsClanSuitableForMarriage(firstHero.Clan) && IsClanSuitableForMarriage(secondHero.Clan)`
            // 且 `IsClanSuitableForMarriage(null)` 直接返回 false（1.5.4 IL 实证）⇒ 这一对必然被拒。
            // 日志铁证：`豁鲁真`（CompanionOf=布卢托斯、Wanderer）卸伴侣后原生判定=False。
            // 同一个坑 TavernRecruiter 的同伴成婚也踩过：它的做法正是"先 `Clan = 目标家`、再摘同伴身份"。
            // 先写有名有姓的家族 ⇒ 中途任何一步抛异常，`Clan` 也不会掉成 null（婚礼过场取 ClanBanner 同理）。
            foreach (var h in new[] { bride, groom })
            {
                if (h == null) continue;
                try
                {
                    h.Clan = destClan;   // setter 自带"相同则早退"，重复写无副作用
                    RoundtableDiagnostics.LogError(
                        $"[赐婚] 预写家族：{h.Name} ⇒ {destClan.Name}（_clan；CompanionOf 仍为 {h.CompanionOf?.Name?.ToString() ?? "无"}）");
                }
                catch (System.Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[赐婚] 预写家族失败：{h.Name}：{ex.GetType().Name}: {ex.Message}");
                }
            }

            // 1) 卸伴侣槽：`Hero.Clan` 的 getter 是 `CompanionOf?.Clan ?? _clan`，挂着伴侣时永远读不到新家族。
            //    **必须排在"预写家族"之后**（顺序反了就是上面那个 Clan=null 的坑）。

            foreach (var h in new[] { bride, groom })

            {

                if (h == null || h.CompanionOf == null) continue;

                var boss = h.CompanionOf;

                try
                {
                    // 走原版"同伴转领主"通道：内部 `CompanionOf = null` ＋ 派发 `OnCompanionRemoved`，
                    // 且 detail=3 ⇒ 不动部队名册（脱队交给成婚后的 `DetachIfGuest` 统一处理）。
                    RemoveCompanionAction.ApplyByByTurningToLord(destClan, h);
                    RoundtableDiagnostics.LogError(
                        $"[赐婚] 卸下伴侣身份：{h.Name}（原雇主 {boss?.Name}，现读 Clan={h.Clan?.Name?.ToString() ?? "null"}）");
                }

                catch (System.Exception ex)
                {
                    // 终态对就不算失败：原版动作先清字段、再派发事件，订阅方可能抛
                    RoundtableDiagnostics.LogError($"[赐婚] 卸伴侣异常（按终态判定）：{h.Name}：{ex.GetType().Name}");
                    if (h.CompanionOf != null)
                    {
                        try { h.CompanionOf = null; } catch { }
                    }
                }

            }



            // 2) 流浪者 ⇒ 转职业（家族界面只认贵族职业，流浪者不算成员）

            foreach (var h in new[] { bride, groom })

            {

                if (h == null || !h.IsWanderer) continue;

                try { h.SetNewOccupation(Occupation.Lord); RoundtableDiagnostics.LogError($"[赐婚] {h.Name} 由流浪者转为家族成员（Occupation=Lord）"); }

                catch (System.Exception ex) { RoundtableDiagnostics.LogError($"[赐婚] 转职业失败：{h.Name}：{ex.GetType().Name}"); }

            }



            // 3) 原生判定**取在 Apply 之前**（婚后 CanMarry 必假，会把排查带偏）

            bool suitable = false;

            try { suitable = Campaign.Current?.Models?.MarriageModel?.IsCoupleSuitableForMarriage(groom, bride) ?? false; }

            catch { }

            // ★ **原生不认可的对 ⇒ 当场跳过**（**2026-10-03 读日志揪出**）
            //   实证：`[赐婚·复核] 原生判定=False｜配偶互指=False` **1131 次 / 仅 183 个不同对**（最多一对试 31 次）
            //   —— 这些对在原生眼里根本不该婚配（血缘／一方已婚／CanMarry 为假…），而我们**每次都照样调一次原生 Apply**
            //   （它会静默早退），连带把成婚钩子点着、报出一句**假"完婚"**。
            //   ⇒ 判定即**预筛**：不认可就不调用、不留假日志（`Apply` 只在 suitable 时才会被调用）。
            if (!suitable)
            {
                RestoreMarriagePrep(bride, oldOccupation[0], oldCompanion[0], oldRawClan[0]);
                RestoreMarriagePrep(groom, oldOccupation[1], oldCompanion[1], oldRawClan[1]);
                RoundtableDiagnostics.Log($"[赐婚] 跳过（原生不认可此对）：{bride.Name} × {groom.Name}｜已回滚身份改动");
                return false;
            }



            NotePlanned(a, b);

            try { MarriageAction.Apply(groom, bride, true); }

            catch (System.Exception ex) { RoundtableDiagnostics.LogError($"[赐婚] MarriageAction.Apply 失败：{ex.GetType().Name}: {ex.Message}"); }



            // 4) 成功判据只有一条：**配偶互指**（原生在"不适合婚配"时会静默 return、不抛异常）

            bool married = bride.Spouse == groom && groom.Spouse == bride;

            RoundtableDiagnostics.LogError($"[赐婚·复核] 原生判定={suitable}｜配偶互指={married}｜{bride.Name}（{bride.Clan?.Name}） × {groom.Name}（{groom.Clan?.Name}）");

            if (!married)
            {
                RestoreMarriagePrep(bride, oldOccupation[0], oldCompanion[0], oldRawClan[0]);
                RestoreMarriagePrep(groom, oldOccupation[1], oldCompanion[1], oldRawClan[1]);
                RoundtableDiagnostics.LogError($"[赐婚] Apply 后配偶未互指 ⇒ 已回滚身份改动：{bride.Name} × {groom.Name}");
                return false;
            }



            // 5) 两位都落在接收方（谁入谁家不再按性别猜）

            foreach (var h in new[] { bride, groom })

            {

                if (h == null || h.Clan == destClan || h.Clan?.Leader == h) continue;

                var from = h.Clan;

                try { h.Clan = destClan; RoundtableDiagnostics.LogError($"[赐婚] 迁家族：{h.Name} {from?.Name} ⇒ {destClan.Name}（读回：{h.Clan?.Name}）"); }

                catch (System.Exception ex) { RoundtableDiagnostics.LogError($"[赐婚] 迁家族失败：{h.Name}：{ex.GetType().Name}: {ex.Message}"); }

            }



            // 6) **迁出方脱队**（**2026-10-25**）：原生 `MarriageAction` 只做 `HandleClanChangeAfterMarriageForHero`
            //    （改家族），**完全不动 `MemberRoster`**。原版 AI 结婚的两人本就在各自队伍/聚落里，
            //    但我们是从**玩家队伍**里嫁人 ⇒ 只改家族不摘名册，人进战斗仍跟在玩家身边（立族 ⑮ 同一课）。
            foreach (var h in new[] { bride, groom })
                DetachIfGuest(h);



            RoundtableDiagnostics.LogError($"[赐婚·终态] 新娘 {bride.Name}（{bride.Clan?.Name} / {bride.Occupation} / 队伍 {bride.PartyBelongedTo?.Name?.ToString() ?? "无"}）｜新郎 {groom.Name}（{groom.Clan?.Name} / {groom.Occupation} / 队伍 {groom.PartyBelongedTo?.Name?.ToString() ?? "无"}）");

            return true;

        }

        /// <summary>
        /// 撤销 `Marry` 在原生判定前做的三步身份改动（失败兜底，防"人出去了却没成婚"的半桩）：
        /// 职业 → 伴侣 → **`_clan`**（顺序有讲究：先把 CompanionOf 挂回去，`Clan` getter 就有兜底，
        /// 清 `_clan` 的过程中不会出现 null）。
        /// </summary>
        private static void RestoreMarriagePrep(Hero h, Occupation occupation, Clan companionOf, Clan rawClan)
        {
            if (h == null) return;

            try
            {
                if (h.Occupation != occupation) h.SetNewOccupation(occupation);
            }
            catch (Exception ex) { RoundtableDiagnostics.LogError($"[赐婚] 回滚职业失败：{h.Name}：{ex.GetType().Name}"); }

            try
            {
                if (h.CompanionOf != companionOf) h.CompanionOf = companionOf;
            }
            catch (Exception ex) { RoundtableDiagnostics.LogError($"[赐婚] 回滚伴侣身份失败：{h.Name}：{ex.GetType().Name}"); }

            try
            {
                // `_clan` 用原值直接写回（setter 自带"相同则早退"）；**不能用 `h.Clan` 的读值代替**：
                // 挂着 CompanionOf 时 getter 返回的是雇主家族，不是 `_clan` 的真值。
                if (GetRawClan(h) != rawClan) h.Clan = rawClan;
            }
            catch (Exception ex) { RoundtableDiagnostics.LogError($"[赐婚] 回滚家族归属失败：{h.Name}：{ex.GetType().Name}"); }

            RoundtableDiagnostics.LogError(
                $"[赐婚] 回滚身份：{h.Name} ⇒ 职业 {h.Occupation}、伴侣 {h.CompanionOf?.Name?.ToString() ?? "无"}"
                + $"、_clan {GetRawClan(h)?.Name?.ToString() ?? "null"}");
        }

        /// <summary>
        /// 读 `Hero._clan` 的**原始字段**（**2026-10-25**）。
        ///
        /// **为什么不能直接读 `Hero.Clan`**：那个 getter 是 `CompanionOf ?? _clan`（1.5.4 IL 实证），
        /// 挂着同伴身份时读到的永远是**雇主家族**；而回滚要还原的是 `_clan` 本身。
        /// 只读、不写 —— 写的一律走 `Hero.Clan` setter（它才维护 `OnLordRemoved/OnLordAdded` 与广播）。
        /// 取不到（字段改名等）就返回 null，回滚退化为"清空归属"，不会把异常抛进婚姻流程。
        /// </summary>
        private static Clan GetRawClan(Hero h)
        {
            if (h == null) return null;
            try
            {
                if (_rawClanField == null)
                {
                    _rawClanField = typeof(Hero).GetField(
                        "_clan",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                }
                return _rawClanField?.GetValue(h) as Clan;
            }
            catch { return null; }
        }

        private static System.Reflection.FieldInfo _rawClanField;

        /// <summary>
        /// **把寄居在别人队伍里的当事人摘出花名册**（**2026-10-25**）。
        ///
        /// **为什么必须有**：原生婚姻（`MarriageAction.ApplyInternal`）只调 `HandleClanChangeAfterMarriageForHero`
        /// 改家族，**完全不碰 `MemberRoster`**。原版 AI 结婚的两人本就在各自队伍/聚落里，所以原生不需要；
        /// 而本 MOD 的"嫁女/吸纳"会从**玩家队伍**里拉人 ⇒ 只改家族、不摘名册，人进战斗仍跟在玩家身边
        /// （与立族 `IndependentizeClanLeader` 的 ⑮ 同一课，2026-09-21 实机已证）。
        ///
        /// **姿势**：`MemberRoster.AddToCounts(-1)` —— 名册变动会走
        /// `PartyBase.OnHeroRemoved → MobileParty.OnHeroRemoved → Hero.OnRemovedFromParty`，
        /// 由原版把 `PartyBelongedTo` 置 null。**绝不反射写 `_partyBelongedTo`**。
        /// 只对"寄居在别人队里"的人生效；自己当队长的队伍不动，玩家本人绝不动。
        /// </summary>
        private static void DetachIfGuest(Hero h)
        {
            if (h == null || h.IsHumanPlayerCharacter) return;

            try
            {
                var party = h.PartyBelongedTo;
                if (party == null || party.LeaderHero == h) return;

                string from = party.IsMainParty ? "玩家队伍" : ("队伍「" + party.Name + "」");
                int before = party.MemberRoster.GetElementNumber(h.CharacterObject);
                party.MemberRoster.AddToCounts(h.CharacterObject, -1);
                RoundtableDiagnostics.LogError(
                    $"[赐婚·脱队] {h.Name} 已脱离{from}（该兵员 {before} → {party.MemberRoster.GetElementNumber(h.CharacterObject)}）"
                    + $"｜PartyBelongedTo 现为 {(h.PartyBelongedTo == null ? "null" : "已变更")}");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[赐婚·脱队] {h.Name} 脱队失败：{ex.GetType().Name}: {ex.Message}");
            }
        }
        /// <summary>

        /// **皇室赐婚 · 指定人物**（**2026-10-03 封臣实测**）：**皇室那位（男/女）加入目标家**（封臣家），与其成员成婚。

        /// 与 `DowryWithHeroes` 的唯一区别：不要求"皇室必须是女性"—— 性别只要求**异性配对**，方向一律"皇室入对方家"。

        /// </summary>

        public static bool RoyalJoinClan(Kingdom kingdom, KingdomState state, Clan target, Hero royal, Hero spouse)

        {

            if (!Enabled || kingdom?.RulingClan == null || target == null || royal == null || spouse == null) return false;

            if (target == kingdom.RulingClan) return false;

            if (royal.IsFemale == spouse.IsFemale) { RoundtableDiagnostics.LogError("[赐婚] 求配配对不合法（需异性）⇒ 不办"); return false; }

            if (!StillEligible(royal) || !StillEligible(spouse)) return false;

            // **2026-10-24**：本路径的接收方固定为对方家 ⇒ **皇室那位是迁出方**，族长不能走
            // （否则会出现"君主本人被求配送出皇室"；求配只送非族长的皇室成员）。
            if (IsLeaderOfHisClan(royal))
            {
                RoundtableDiagnostics.LogError(
                    $"[赐婚] 拒绝：{royal.Name} 是皇室族长，而求配要他/她迁入 {target.Name} ⇒ 本桩不办");
                return false;
            }



            if (!Marry(royal, spouse, target)) return false;   // **接收方＝对方家**（皇室那位入族）



            ChangeRelationSafe(kingdom.RulingClan.Leader, target.Leader, DowryRelationGain);

            FavorLedger.RecordRoyalFavor(state.RoyalFavors, target.StringId, (int)DowryRoyalFavor, RoundtableEngine.CurrentDay);

            RoundtableDiagnostics.LogError(

                $"[赐婚] 皇室赐婚：{royal.Name} 入 {target.Name}，与 {spouse.Name} 成婚｜关系 +{DowryRelationGain}｜君恩 +{DowryRoyalFavor:F0}");

            return true;

        }

        // ══ **婚配节奏与选人**（2026-10-03 立；**2026-11-01 重构**）════════════════════════
        // 旧口径：AI 君主对称做媒，实力(Tier) → 关系 → 性格，每国 90 天 ≤1 桩；
        //        玩家当君主整条 return（红线 8）。
        // 现口径（用户 2026-11-01）：
        //   · **封臣自动做媒**：玩家君主也开（只替封臣，不动玩家家族），30 天 ≤1 桩；
        //   · **选人**：`MatchPriority` 门第 50 ＞ 民族 20 ＞ 关系 20 ＞ 年龄差 15 ＞ 催婚 10；
        //   · **硬门槛**：女方 <40、年龄差 ≤15、意愿 ≥0、无军团/战斗/订婚等硬阻断；
        //   · 同一家族 180 天内不重复；AI 向玩家求配仍独立 90 天窗口并弹确认。
        // 红线 8 未被推翻：自动媒官**永不**替玩家家族成员结婚；玩家家族仍走嫁女/求配确认。

        /// <summary>AI **向玩家家族求配**的窗口（90 天；封臣自动做媒另用 <see cref="VassalMatchIntervalDays"/>）。</summary>
        public const int AutoMatchIntervalDays = 90;

        /// <summary>"近似搭配"的 Tier 差上限（门当户对）。</summary>
        public const int TierNearGap = 1;

        /// <summary>"大配小"的 Tier 差下限（昭然强弱）。</summary>
        public const int TierWideGap = 3;


        /// <summary>实力档判据（纯函数）：1＝近似搭配、2＝大配小、0＝中间态（pass）。</summary>
        public static int PowerPairKind(int tierA, int tierB)
        {
            int d = System.Math.Abs(tierA - tierB);
            if (d <= TierNearGap) return 1;
            if (d >= TierWideGap) return 2;
            return 0;
        }

        /// <summary>性格是否相容（纯函数）：荣誉主导 × 算计主导 ⇒ 不相容；其余 ⇒ 相容。</summary>
        public static bool PersonalitiesFit(
            float vA, float cA, float hA, float mA, float gA,
            float vB, float cB, float hB, float mB, float gB)
        {
            bool honorA = hA > vA && hA > cA && hA > mA && hA > gA;
            bool calcA = cA > vA && cA > hA && cA > mA && cA > gA;
            bool honorB = hB > vB && hB > cB && hB > mB && hB > gB;
            bool calcB = cB > vB && cB > hB && cB > mB && cB > gB;
            return !((honorA && calcB) || (calcA && honorB));
        }

        /// <summary>封臣自动做媒的节奏（**2026-11-01**）：同国 30 天 ≤1 桩。</summary>
        public const int VassalMatchIntervalDays = 30;

        /// <summary>同一家族两次出嫁/娶亲的最短间隔（天）：防“一家一个月嫁光”。</summary>
        public const int ClanMatchCooldownDays = 180;

        private const string ClanMatchKeyPrefix = "matchmake_clan_";

        /// <summary>
        /// 每日检视（**2026-11-01 重构**）：
        ///   ① `TryAskPlayerClan`：AI 向玩家家族求配（独立 90 天窗口，仍须玩家确认）；
        ///   ② **封臣自动做媒**：玩家君主也开（**只替封臣，不动玩家家族**），30 天 ≤1 桩；
        ///   ③ 选人走 `BuildRecommendedPairs`：门第 ＞ 民族 ＞ 关系 ＞ 年龄差 ＞ 催婚，具体到男女；
        ///   ④ 同一家族 180 天内不重复；玩家家族/统治家族/雇佣兵不进候选。
        ///
        /// 旧实现的三道闸（2026-11-01 前）：玩家君主整条 return、同国 90 天 ≤1 桩、
        /// Tier 差 2 硬 pass ⇒ 玩家当君主时封臣几乎不结婚。
        /// </summary>
        public static void TryAutoMatchmake(Kingdom kingdom, KingdomState state)
        {
            if (!Enabled || kingdom?.RulingClan == null || state == null) return;

            int today = RoundtableEngine.CurrentDay;
            string key = kingdom.StringId ?? "";

            // ① 向玩家家族求配：与封臣自动做媒**分开计频**（90 天），仍走确认框。
            TryAskPlayerClan(kingdom, state);

            // ② 封臣自动做媒：玩家君主不再整条停手，但候选里没有玩家家族。
            if (!AiActionLedger.IsDue(state.AiActions, key, AiActionLedger.MatchmakeVassal,
                                      today, VassalMatchIntervalDays)) return;

            var pairs = BuildRecommendedPairs(kingdom, 6);
            if (pairs.Count == 0) return;

            foreach (var pair in pairs)
            {
                if (!ClanMatchDue(state, key, pair.A, today)) continue;
                if (!ClanMatchDue(state, key, pair.B, today)) continue;
                if (!BrokerWithHeroes(kingdom, state, pair.A, pair.HA, pair.B, pair.HB)) continue;

                AiActionLedger.Note(state.AiActions, key, AiActionLedger.MatchmakeVassal, today);
                NoteClanMatch(state, key, pair.A, today);
                NoteClanMatch(state, key, pair.B, today);

                RoundtableDiagnostics.LogError(
                    $"[赐婚] **王室媒官**：{pair.A.Name} 的 {pair.HA.Name} × {pair.B.Name} 的 {pair.HB.Name}"
                    + $"（门第 {pair.DoorScore}｜民族 {pair.CultureScore}｜关系 {pair.RelationScore}（{pair.Relation}）"
                    + $"｜年龄 {pair.AgeScore}｜催婚 {pair.UrgeScore}｜总分 {pair.TotalScore}）"
                    + $" ⇒ 该国下次至早第 {today + VassalMatchIntervalDays} 天");

                // 玩家是君主：每月一桩的汇总式提醒（不逐桩弹，避免刷屏）。
                if (kingdom == Clan.PlayerClan?.Kingdom)
                    RoundtableDiagnostics.Notify(Localizer.Pick(
                        $"[媒官] {kingdom.Name}：{pair.A.Name} 的 {pair.HA.Name} × {pair.B.Name} 的 {pair.HB.Name} 成婚（媒官促成）",
                        $"[Matchmaker] {kingdom.Name}: {pair.HA.Name} of {pair.A.Name} married {pair.HB.Name} of {pair.B.Name}."));
                return;
            }
        }

        private static bool ClanMatchDue(KingdomState state, string kingdomId, Clan clan, int today)
            => clan != null
               && AiActionLedger.IsDue(state?.AiActions, kingdomId,
                    ClanMatchKeyPrefix + clan.StringId, today, ClanMatchCooldownDays);

        private static void NoteClanMatch(KingdomState state, string kingdomId, Clan clan, int today)
        {
            if (clan == null) return;
            AiActionLedger.Note(state?.AiActions, kingdomId, ClanMatchKeyPrefix + clan.StringId, today);
        }

        private static void ChangeRelationSafe(Hero a, Hero b, int delta)
        {
            if (a == null || b == null || a == b) return;
            try { ChangeRelationAction.ApplyRelationChangeBetweenHeroes(a, b, delta); } catch { }
        }
    }
}
