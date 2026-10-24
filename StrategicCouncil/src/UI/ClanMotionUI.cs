using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;   // Settlement（授封地时按 StringId 回解析地名）
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using CalradiaRoundtable.Core.Settings;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 御前会议 · **待批立族动议**的审批（2026-09-21 · P3a · 变更案《两级会议体系》§3.5 **第二级**）。
    ///
    /// 定位：家族会议（家事）产出动议 → **本界面＝国事那一级**，由**君主**批准（并**定下封地与代价轨**）或否决。
    ///   · **批准**：动议转"已批准待执行"，**封地与"谁出地/谁出钱"就在此刻由审批方定**（§4.9：封地不是提议方定的）；
    ///   · **否决**：动议作废，**家族会议可再次提出**（§3.5，不设冷却——防刷屏由既有防滥封门槛兜）。
    ///
    /// ⚠️ **P3a 到此为止**：本类**不建族、不划地**（红线 8「只加权不代行」）。
    /// 真正建族是 P3b 的 `ClanFoundationEngine.Found()`（含整段回滚）。此处只把动议推到"已批准"并留痕。
    ///
    /// **双轨制 · 2026-09-21 订正**——君主对立族动议要做**两级选择**（用户口径）：
    ///   ① **是否同意**（批准 / 否决）；
    ///   ② 批了以后 **是否同意"家主提议的封地拆分"**——只在动议**带了地**时才有这一问：
    ///      · **准其拆** ⇒ **地轨**：拆家主点名的那块自家地，主家出地、**不出钱**；
    ///      · **不准拆** ⇒ **钱轨**：改由君主从**自己名下**划地，主家出 `SourceSupportGold` 立族钱；
    ///   ③ 动议**没带地**（家主拿不出地 ⇒ 已下退钱轨）⇒ 直接进"钱轨选地"：君主从自己名下挑一块。
    ///
    /// ⚠️ 这个第二问正是**旧版丢失的那条信息**：旧版君主只看得见"从朕的封地里选"，
    /// 家主"想拿自家哪块地出来"**根本没传到御前**（见 <see cref="ClanMotionRecord.OfferedSettlementId"/> 头注释）。
    ///
    /// 递进层级（照 <see cref="FiefCouncilUI"/> 的现成范式）：**选动议 → 选动作 → [准不准拆] → 选封地**。
    /// 每级只置位、**不在一帧内连弹**——下一帧由 `ProcessPending` 推进（一帧一屏）。
    /// </summary>
    public static class ClanMotionUI
    {
        private static Kingdom _pending;
        private static ClanMotionRecord _motion;
        private static string _action;

        /// <summary>
        /// 递进层级：0 = 选动议；1 = 选动作（批 / 否）；2 = **是否准其拆分**（仅动议带地）；
        /// 3 = **钱轨选地**（君主从自己名下划）。
        /// </summary>
        private static int _stage;
        private static bool _showing;

        /// <summary>由御前会议议事单（`PrivyCouncilUI.Route("motion")`）调用：下一帧开始审批。</summary>
        public static void Request(Kingdom kingdom)
        {
            _pending = kingdom;
            _motion = null;
            _action = null;
            _stage = 0;
        }

        /// <summary>由 `RoundtableSubModule.OnApplicationTick` 每帧驱动（不受游戏暂停影响）。</summary>
        public static void ProcessPending()
        {
            if (_showing || _pending == null) return;

            try
            {
                // **P0-1（2026-10-01 交叉审核）**：被拒（屏已开/已有挂起/无选项）时不置 `_showing`，
                // 否则本入口在**本次存档内永久打不开**（无回调可复位）。
                int accepted = M2ChoiceScreen.AcceptedCount;
                switch (_stage)
                {
                    case 1: ShowActionPicker(_pending); break;
                    case 2: ShowSplitPicker(_pending); break;
                    case 3: ShowRulerFiefPicker(_pending); break;
                    default: ShowMotionPicker(_pending); break;
                }
                if (M2ChoiceScreen.AcceptedCount == accepted)
                {
                    RoundtableDiagnostics.LogError("[御前会议] 待批动议界面未受理 ⇒ 本次请求丢弃，入口保持可用");
                    Reset();
                    return;
                }
                _showing = true;
            }
            catch (Exception ex)
            {
                // 与其余自绘屏同规：构造抛异常必须复位，否则该入口会被永久卡住
                RoundtableDiagnostics.LogError(
                    $"[御前会议] 待批动议异常：{ex.GetType().Name}: {ex.Message}");
                Reset();
            }
        }

        private static void Reset()
        {
            _showing = false;
            _pending = null;
            _motion = null;
            _action = null;
            _stage = 0;
        }

        // ══════════════════════════════════════════════════════════════════
        //  第一级：列出待批动议
        // ══════════════════════════════════════════════════════════════════


        /// <summary>
        /// **玩家君主侧的"代价预告"**（案二 §八 红线 8 · **2026-10-03 补齐**）：
        /// 裁决屏底部直接告诉你——**派系怎么表态、照推会让谁记恨、代价多大**（AI 侧是"谨慎搁置／强硬照推"，玩家侧一律**可强推**，但要先把账摆出来）。
        /// 开关关闭 ⇒ 返回空串（裁决屏文案**逐字同旧**）。
        /// </summary>
        private static string FactionStancePreview()
        {
            try
            {
                if (CalradiaRoundtable.Core.Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled != true) return string.Empty;
                var kingdom = Clan.PlayerClan?.Kingdom;
                if (kingdom == null) return string.Empty;
                var state = RoundtableEngine.GetOrCreateState(kingdom);
                if (state == null) return string.Empty;

                var vote = RoundtableEngine.TallyFactionVote(state, FactionVote.ProDisintegration, out var lines, out var opposing);
                if (vote.Total <= 0) return string.Empty;

                var sb = new System.Text.StringBuilder();
                sb.Append(Localizer.Pick("\n\n【派系表态】", "\n\n[Faction stances]"));
                foreach (var l in lines) sb.Append("\n· ").Append(l);
                if (vote.Blocked)
                {
                    var ruler = kingdom.RulingClan?.Leader;
                    float cost = ruler == null ? 0f : FactionVote.PushThroughDisloyalty(
                        ruler.GetTraitLevel(DefaultTraits.Valor), ruler.GetTraitLevel(DefaultTraits.Calculating),
                        ruler.GetTraitLevel(DefaultTraits.Honor), ruler.GetTraitLevel(DefaultTraits.Mercy));
                    sb.Append("\n").Append(Localizer.Pick(
                        $"⚠️ 反对派影响力占优（{vote.Against:F0} > {vote.With:F0}）：**你可以强推**，但反对派系的 {opposing.Count} 家成员家族会各记不忠 +{cost:F1}（画像档）",
                        $"⚠️ Opposing factions out-weigh you ({vote.Against:F0} > {vote.With:F0}): you may push through, but each member clan of the opposing factions takes +{cost:F1} disloyalty"));
                }
                else
                {
                    sb.Append("\n").Append(Localizer.Pick("派系不构成阻力（反对派未占优）。", "Factions do not block this motion."));
                }
                return sb.ToString();
            }
            catch { return string.Empty; }
        }
        private static void ShowMotionPicker(Kingdom kingdom)
        {
            var list = ClanMotionRegistry.PendingFor(kingdom);
            if (list.Count == 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("motion_none"));
                Reset();
                return;
            }

            var items = list.Select(m =>
            {
                var src = ClanMotionRegistry.ResolveClan(m.SourceClanId);
                return new M2ChoiceItem(
                    m.Id,
                    src?.Name?.ToString() ?? Localizer.Get("motion_unknown_clan"),
                    Localizer.Get("motion_row_hint", m.MemberIds?.Count ?? 0, m.ProposedDay),
                    true, null,
                    DescribeMotion(m));
            }).ToList();

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("motion_pick_title"),
                HeadLine = Localizer.Get("motion_pick_head"),
                SubLine = Localizer.Get("motion_pick_sub"),
                FootNote = Localizer.Get("motion_pick_footnote"),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("motion_pick_confirm"),
                CancelLabel = Localizer.Get("motion_pick_cancel"),
                LogTag = "[御前会议]",
                OnConfirm = ids =>
                {
                    // 只置位、不弹窗：下一级由下一帧的 ProcessPending 推进（一帧只弹一屏）
                    _showing = false;
                    var m = ClanMotionRegistry.Find(ids != null && ids.Count > 0 ? ids[0] : null);
                    if (m != null && m.IsPending)
                    {
                        _motion = m;
                        _stage = 1;
                    }
                    else Reset();
                },
                OnCancel = Reset,
            });
            return;
        }

        // ══════════════════════════════════════════════════════════════════
        //  第二级：批准 / 否决（第一问：是否同意）
        // ══════════════════════════════════════════════════════════════════

        private static void ShowActionPicker(Kingdom kingdom)
        {
            if (_motion == null) { Reset(); return; }

            var src = ClanMotionRegistry.ResolveClan(_motion.SourceClanId);
            string srcName = src?.Name?.ToString() ?? Localizer.Get("motion_unknown_clan");

            // **双轨制（2026-09-21）**：批准的门槛**不只看钱**——
            //   · 动议**带了地**（`OfferedSettlementId` 非空）⇒ 地轨可走 ⇒ **即便主家付不起钱也能批**
            //     （下一问可选"准其拆分"，主家出地、不出钱）；
            //   · 动议**没带地** ⇒ 只剩钱轨 ⇒ 主家**必须付得起**立族钱，否则批不了。
            // ⚠️ 代价必须是约束（与 `SourceCanAffordSupport` 同条理由）：付不起就不给批。
            bool hasOffer = !string.IsNullOrEmpty(_motion.OfferedSettlementId);
            bool canPay = ClanFoundationEngine.SourceCanAffordSupport(src, kingdom);
            bool canApprove = hasOffer || canPay;

            var offered = hasOffer
                ? Settlement.All.FirstOrDefault(s => s != null && s.StringId == _motion.OfferedSettlementId)
                : null;
            string offeredName = offered?.Name?.ToString() ?? (_motion.OfferedSettlementId ?? "");

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("approve", Localizer.Get("motion_approve"),
                    Localizer.Get("motion_approve_hint"), canApprove,
                    canApprove ? null : Localizer.Get("motion_approve_poor", srcName, ClanFoundationEngine.SourceSupportGoldFor(kingdom)),
                    hasOffer
                        ? Localizer.Get("motion_approve_detail_fief",
                            srcName, offeredName, ClanFoundationEngine.SourceSupportGoldFor(kingdom))
                        : canPay
                            ? Localizer.Get("motion_approve_detail_gold", srcName, ClanFoundationEngine.SourceSupportGoldFor(kingdom))
                            : Localizer.Get("motion_approve_poor", srcName, ClanFoundationEngine.SourceSupportGoldFor(kingdom))),

                new M2ChoiceItem("reject", Localizer.Get("motion_reject"),
                    Localizer.Get("motion_reject_hint"), true, null,
                    Localizer.Get("motion_reject_detail")),
            };

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("motion_action_title"),
                HeadLine = DescribeMotion(_motion),
                SubLine = Localizer.Get("motion_action_sub"),
                FootNote = Localizer.Get("motion_action_footnote", ClanFoundationEngine.SourceSupportGoldFor(kingdom)) + FactionStancePreview(),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("motion_action_confirm"),
                CancelLabel = Localizer.Get("motion_action_cancel"),
                LogTag = "[御前会议]",
                OnConfirm = ids =>
                {
                    _showing = false;
                    string id = ids != null && ids.Count > 0 ? ids[0] : null;
                    // 带了地 ⇒ 先问「准不准拆」（第 2 级）；没带地 ⇒ 直接进钱轨选地（第 3 级）
                    if (id == "approve") { _action = "approve"; _stage = hasOffer ? 2 : 3; }
                    else if (id == "reject") DecideReject(kingdom);
                    else Reset();
                },
                OnCancel = Reset,
            });
            return;
        }

        // ══════════════════════════════════════════════════════════════════
        //  第三级（地轨）：是否准其拆分家主提议的那块地（第二问）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **是否同意封地拆分**（**双轨制 · 2026-09-21**）——只有动议**带了地**
        /// （`OfferedSettlementId` 非空）才走到这一屏。
        ///
        /// 用户口径：君主对立族动议的**第二级选择＝是否同意封地拆分**：
        ///   · **准其拆** ⇒ **地轨**：拆家主点名的那块自家地，主家出地、**不出钱**；
        ///   · **不准拆** ⇒ 转**钱轨**：改由君主从**自己名下**划地，主家出 `SourceSupportGold` 立族钱
        ///     （⇒ 下一屏由君主选地，见 <see cref="ShowRulerFiefPicker"/>）。
        ///
        /// ⚠️ **不准拆时主家必须付得起立族钱**，否则该选项**置灰**——绝不能让"不准拆"把玩家
        /// 引到一条根本走不通的轨上（那样批到一半必被 `Found()` ⓪ 拦下）。
        /// </summary>
        private static void ShowSplitPicker(Kingdom kingdom)
        {
            // 只能由"批准"路径进入：`_action` 是状态校验，不是冗余字段——误推进来宁可复位重来。
            if (_motion == null || _action != "approve") { Reset(); return; }

            // 没带地 ⇒ 不存在"拆分"这一问，直接进钱轨选地（防御性分支；正常路径在第二级就分流了）
            if (string.IsNullOrEmpty(_motion.OfferedSettlementId)) { _stage = 3; return; }

            var src = ClanMotionRegistry.ResolveClan(_motion.SourceClanId);
            string srcName = src?.Name?.ToString() ?? Localizer.Get("motion_unknown_clan");
            var offered = Settlement.All.FirstOrDefault(s => s != null && s.StringId == _motion.OfferedSettlementId);
            string offeredName = offered?.Name?.ToString() ?? _motion.OfferedSettlementId;

            // 主家能否承担钱轨（不准拆 ⇒ 主家出立族钱）——代价必须是约束，付不起就把该选项置灰。
            bool canPay = ClanFoundationEngine.SourceCanAffordSupport(src, kingdom);

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("split_yes", Localizer.Get("motion_split_yes"),
                    Localizer.Get("motion_split_yes_hint"), true, null,
                    Localizer.Get("motion_split_yes_detail", srcName, offeredName)),

                new M2ChoiceItem("split_no", Localizer.Get("motion_split_no"),
                    Localizer.Get("motion_split_no_hint"), canPay,
                    canPay ? null : Localizer.Get("motion_approve_poor", srcName, ClanFoundationEngine.SourceSupportGoldFor(kingdom)),
                    canPay
                        ? Localizer.Get("motion_split_no_detail", srcName, ClanFoundationEngine.SourceSupportGoldFor(kingdom))
                        : Localizer.Get("motion_approve_poor", srcName, ClanFoundationEngine.SourceSupportGoldFor(kingdom))),
            };

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("motion_split_title"),
                HeadLine = Localizer.Get("motion_split_head", offeredName, ClanFoundationEngine.SourceSupportGoldFor(kingdom)),
                SubLine = Localizer.Get("motion_split_sub"),
                FootNote = Localizer.Get("motion_split_footnote"),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("motion_split_confirm"),
                CancelLabel = Localizer.Get("motion_action_cancel"),
                LogTag = "[御前会议]",
                OnConfirm = ids =>
                {
                    _showing = false;
                    string id = ids != null && ids.Count > 0 ? ids[0] : null;
                    if (id == "split_yes")
                    {
                        // 地轨：封地就是家主提议的那块，主家出地、不出钱
                        DecideApprove(kingdom, _motion.OfferedSettlementId, false);
                    }
                    else if (id == "split_no") { _stage = 3; }   // 转钱轨：下一屏由君主选地
                    else Reset();
                },
                OnCancel = Reset,
            });
            return;
        }

        // ══════════════════════════════════════════════════════════════════
        //  第四级（钱轨）：君主从自己名下划一块地
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **钱轨选地**（**双轨制 · 2026-09-21 订正**）——指定划给新家族的封地
        /// （§4.9 B：审批方是君主 ⇒ 可划拨的就是**他名下**的城镇与城堡）。
        ///
        /// 走到这一屏的**两条来路**（都属钱轨 ⇒ 主家出 `SourceSupportGold`）：
        ///   ① 动议**没带地**（家主拿不出地 ⇒ 已下退钱轨）——从第二级直接进；
        ///   ② 动议带了地、但君主**不准其拆**——从 <see cref="ShowSplitPicker"/> 转来。
        ///
        /// ⚠️ **无地可划则不予批准**：口径三要求"立族**肯定要给**封地"——没有封地的家族会变成
        /// 无地家族、引出新的政治问题（§4.9 C-1 同一条理由）。此时明确告知原因，**不静默失败**。
        /// </summary>
        private static void ShowRulerFiefPicker(Kingdom kingdom)
        {
            // 只能由"批准"路径进入：`_action` 在此是状态校验，不是冗余字段——
            // 万一别处把它误推进来，宁可复位重来，也绝不把"否决"误走成"授封地"。
            if (_motion == null || _action != "approve") { Reset(); return; }

            // 复用分封那套现成的取数口（《立族稿》§5.2：只增公开可见性，实现未改）
            var fiefs = FiefCouncilUI.CandidateSettlements(kingdom);
            if (fiefs.Count == 0)
            {
                RoundtableDiagnostics.LogError(
                    $"[御前会议] 立族动议 {_motion.Id} 无法批准：君主名下没有可划拨的城镇 / 城堡");
                RoundtableDiagnostics.Notify(Localizer.Get("motion_no_fief"));
                Reset();
                return;
            }

            var items = fiefs.Select(s => new M2ChoiceItem(
                s.StringId, s.Name?.ToString() ?? "?",
                Localizer.Get("motion_fief_row_hint"),
                true, null,
                Localizer.Get("motion_fief_row_detail", s.Name?.ToString() ?? "?"))).ToList();

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("motion_fief_title"),
                HeadLine = Localizer.Get("motion_fief_head"),
                SubLine = Localizer.Get("motion_fief_sub"),
                FootNote = Localizer.Get("motion_fief_footnote", ClanFoundationEngine.SourceSupportGoldFor(kingdom)),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("motion_fief_confirm"),
                CancelLabel = Localizer.Get("motion_action_cancel"),
                LogTag = "[御前会议]",
                OnConfirm = ids =>
                {
                    _showing = false;
                    DecideApprove(kingdom, ids != null && ids.Count > 0 ? ids[0] : null, true);
                },
                OnCancel = Reset,
            });
            return;
        }

        // ══════════════════════════════════════════════════════════════════
        //  落定
        // ══════════════════════════════════════════════════════════════════

        /// <summary>否决落定：动议作废；**不设冷却**，家族会议可再提（§3.5）。</summary>
        private static void DecideReject(Kingdom kingdom)
        {
            var m = _motion;
            if (m == null) { Reset(); return; }

            int day = (int)CampaignTime.Now.ToDays;
            ClanMotionRegistry.Decide(m, false, null, day);

            var src = ClanMotionRegistry.ResolveClan(m.SourceClanId);
            RoundtableDiagnostics.LogError(
                $"[御前会议] 立族·审批 否决：动议 {m.Id}｜来源 {src?.Name}｜裁决日 {day}"
                + "｜动议作废（家族会议可再次提出）");
            RoundtableDiagnostics.Notify(Localizer.Get("motion_done_rejected", src?.Name?.ToString() ?? "?"));

            Reset();
        }

        /// <summary>
        /// 批准落定：动议转"已批准待执行"，**并记下审批方指定的封地与代价轨**。
        ///
        /// ⚠️ **本批到此为止**：不建族、不划地（P3b 的 `Found()` 才执行装配）。
        /// 日志必须把"待执行"写清楚，免得被当成"批了却没反应"的 bug。
        /// </summary>
        /// <param name="costPaidInGold">
        /// **双轨制 · 2026-09-21**：代价由谁以何种方式付出——
        ///   · `true` ＝ **钱轨**：封地由**君主**从自己名下划出，主家出 <see cref="ClanFoundationEngine.SourceSupportGold"/> 立族钱；
        ///   · `false` ＝ **地轨**：封地**就是家主提议的那块自家地**，主家出地、**不出钱**。
        /// </param>
        private static void DecideApprove(Kingdom kingdom, string settlementId, bool costPaidInGold)
        {
            var m = _motion;
            if (m == null) { Reset(); return; }

            if (string.IsNullOrEmpty(settlementId))
            {
                RoundtableDiagnostics.LogError($"[御前会议] 立族动议 {m.Id} 未落定：没有指定封地");
                Reset();
                return;
            }

            int day = (int)CampaignTime.Now.ToDays;
            var src = ClanMotionRegistry.ResolveClan(m.SourceClanId);

            // ⓪ **每族终身一次**（**2026-10-25 用户口径**）——批准口是玩家君主这条路的**唯一**裁决点
            //   （`ResolvePendingMotions` 对玩家君主直接 return），故必须在这里当场作废，
            //   不能放它进 `Found()` 撞闸再 Revert（那条路会让同一条动议反复回到待批、反复弹窗）。
            if (ClanFoundationEngine.HasReachedFoundLimit(src))
            {
                ClanMotionRegistry.Decide(m, false, null, day);
                RoundtableDiagnostics.LogError(
                    $"[御前会议] 立族动议 {m.Id} **作废**：主家 {src?.Name} 已立过一次族"
                    + $"（每族终身上限 {ClanFoundationEngine.MaxFoundingsPerSourceClan} 次）"
                    + "｜批准口拦下，不进 `Found()`");
                RoundtableDiagnostics.Notify(Localizer.Get("motion_clan_limit_void",
                    src?.Name?.ToString() ?? "?"));
                Reset();
                return;
            }

            ClanMotionRegistry.Decide(m, true, settlementId, day, costPaidInGold);

            var fief = Settlement.All.FirstOrDefault(s => s != null && s.StringId == settlementId);
            string fiefName = fief?.Name?.ToString() ?? settlementId;

            // 日志必须打印**真正算出的数**（红线 4）：轨别 + 代价数额都照实写，不写"大概"。
            RoundtableDiagnostics.LogError(
                $"[御前会议] 立族·审批 批准：动议 {m.Id}｜来源 {src?.Name}"
                + $"｜随迁 {m.MemberIds.Count} 人｜授封地 {fiefName}"
                + (costPaidInGold
                    ? $"｜**钱轨**：主家出 {ClanFoundationEngine.SourceSupportGoldFor(Clan.PlayerClan?.Kingdom)} 立族钱（封地取自君主下表）"
                    : "｜**地轨**：主家出地（拆自家封地）、不出钱")
                + $"｜裁决日 {day}｜**执行建族**");

            // ★ P3b（2026-09-21）：批准即执行——装配序列在 ClanFoundationEngine.Found，
            //   内含**整段回滚**（任一步失败都会把已建出的空壳家族销毁，不留野家族）。
            //   ⚠️ ~~执行失败不撤回审批结果~~ ⇒ **P1-12（2026-10-01 交叉审核）改：执行失败即 `Revert`**
            //      —— 否则动议永远停在"已决"（`PendingFor` 只取 `IsPending`、`Expire` 对非 Pending 直接 return）
            //      ⇒ **永久死批文**；AI 路径本就是失败即 Revert，玩家路径此前漏了（两条路不同口径）。
            //      仍**明确告知玩家**（不许静默失败），故下面分成功/失败两条播报。

            bool ok = false;
            try
            {
                ok = ClanFoundationEngine.Found(kingdom, m, fief, costPaidInGold);
            }
            catch (Exception ex)
            {
                // Found 内部已回滚；这里兜住"连回滚都抛"的极端情况，绝不冒泡进 OnApplicationTick
                RoundtableDiagnostics.LogError(
                    $"[御前会议] 立族执行异常（Found 内部应已回滚）：{ex.GetType().Name}: {ex.Message}");
            }

            // **P1-12（2026-10-01 交叉审核）**：执行失败必须把「已批准」**撤回**（与 AI 路径同规），
            // 否则这条动议永远停在"已决"⇒ **永久死批文**（既不会被 `PendingFor` 再取、也不会被 `Expire` 清）。
            // 撤回后动议回到待决，下个受理窗口会重新尝试。
            if (!ok)
            {
                try
                {
                    ClanMotionRegistry.Revert(m);
                    RoundtableDiagnostics.LogError(
                        $"[御前会议] 立族执行失败 ⇒ 已撤回「已批准」，动议 {m.Id} 回到待决（下个窗口重试）");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[御前会议] 撤回「已批准」失败（动议 {m.Id}）：{ex.GetType().Name}: {ex.Message}");
                }
            }


            RoundtableDiagnostics.Notify(ok
                ? (costPaidInGold
                    ? Localizer.Get("motion_done_approved_gold",
                        src?.Name?.ToString() ?? "?", fiefName, ClanFoundationEngine.SourceSupportGoldFor(kingdom))
                    : Localizer.Get("motion_done_approved_fief", src?.Name?.ToString() ?? "?", fiefName))
                : Localizer.Get("motion_exec_failed"));

            Reset();
        }

        // ══════════════════════════════════════════════════════════════════
        //  展示文本（动议 → 多行说明；界面与日志共用）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 一条动议的完整说明：来源家族 / 提议者 / 随迁名单 / 提案日 / **家主提议的代价**。
        /// ⚠️ 名单里**解析不到名字的人照实标为"已不在"**，不隐藏整条动议
        /// （动议本身仍有效，不该因为有人阵亡就从君主眼前消失）。
        ///
        /// **双轨制 · 2026-09-21**：末行必写"家主提议"——
        ///   · 带了地 ⇒ 「拆出自家封地「X」」——**这正是旧版丢失、君主收不到的那条信息**
        ///     （旧版君主只看得到"从朕的封地选"，家主的意向根本没上御前）；
        ///   · 没带地 ⇒ 「无地可拆，愿出 N 第纳尔」——君主据此知道自己得划地。
        /// </summary>
        private static string DescribeMotion(ClanMotionRecord m)
        {
            if (m == null) return "";

            var src = ClanMotionRegistry.ResolveClan(m.SourceClanId);
            var proposer = ClanMotionRegistry.ResolveHero(m.ProposerHeroId);

            var names = new List<string>();
            foreach (var id in m.MemberIds ?? new List<string>())
            {
                var h = ClanMotionRegistry.ResolveHero(id);
                names.Add(h?.Name?.ToString() ?? Localizer.Get("motion_member_gone"));
            }

            string offerText;
            if (string.IsNullOrEmpty(m.OfferedSettlementId))
            {
                offerText = Localizer.Get("motion_offer_gold",
                    ClanFoundationEngine.SourceSupportGoldFor(Clan.PlayerClan?.Kingdom));
            }
            else
            {
                var offered = Settlement.All.FirstOrDefault(
                    s => s != null && s.StringId == m.OfferedSettlementId);
                offerText = Localizer.Get("motion_offer_fief",
                    offered?.Name?.ToString() ?? m.OfferedSettlementId);
            }

            return Localizer.Get("motion_detail",
                src?.Name?.ToString() ?? Localizer.Get("motion_unknown_clan"),
                proposer?.Name?.ToString() ?? Localizer.Get("motion_unknown_clan"),
                m.ProposedDay,
                string.Join("、", names),
                offerText);
        }
    }
}
