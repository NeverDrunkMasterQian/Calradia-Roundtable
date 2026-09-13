using System;
using System.Collections.Generic;
using System.Linq;   // Settlement.All / Clan.All 的 FirstOrDefault
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;   // Settlement：按 StringId 解析据点
using TaleWorlds.Core;
using TaleWorlds.Library;   // MBInformationManager
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 协防请求界面（玩家君主）：每日由 DefenseRequestEngine 把待裁决请求入队，
    /// 下一帧弹出问询，由玩家批准/驳回。沿用 FiefGrantUI 的"挂起下一帧"范式，
    /// 避免每日 tick 回调里直接弹框被紧接着的关闭动作吞掉。
    /// 一次只弹一个（_showing 守卫），玩家选"稍后再议"则留作未裁决，次日引擎会再次入队追问——
    /// 绝不代玩家决断。
    ///
    /// ⚠ 2026-09-12 全套 UI 重建：两步都换成自绘 <see cref="M2ChoiceScreen"/>
    /// （第一步单选批准/驳回；第二步**多选**抽兵领地）。状态机、抽兵口径、引擎调用一字未改；
    /// 原生路径保留作兜底（MCM「新版自绘界面」关闭即回退）。
    /// </summary>
    public static class DefenseRequestUI
    {
        private static readonly Queue<DefenseRequest> _queue = new Queue<DefenseRequest>();
        private static bool _showing;

        // 第二步：玩家已同意出兵，正待挑选"从哪几块领地抽兵"
        private static Kingdom _pendingKingdom;
        private static KingdomState _pendingState;
        private static DefenseRequest _pendingReq;

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动（不受游戏暂停影响）。</summary>
        public static void ProcessPending()
        {
            if (_showing) return;

            // 第二步优先：上一帧玩家点了"批准"，这一帧让他挑兵源
            if (_pendingReq != null)
            {
                _showing = true;
                try { ShowSourcePicker(_pendingKingdom, _pendingState, _pendingReq); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[协防] 兵源选择异常：{ex.GetType().Name}: {ex.Message}");
                    FinishPending(_pendingReq);
                }
                return;
            }

            if (_queue.Count == 0) return;

            var item = _queue.Peek();
            if (item == null) { _queue.Dequeue(); return; }

            var kingdom = FindKingdomOf(item);
            var state = kingdom != null ? RoundtableEngine.GetOrCreateState(kingdom) : null;
            if (kingdom == null || state == null) { _queue.Dequeue(); return; }

            // 已被引擎裁定（威胁解除或 AI 路径）则丢弃
            if (item.Resolved) { _queue.Dequeue(); return; }

            _showing = true;
            try
            {
                ShowMenu(kingdom, state, item);
            }
            catch (Exception ex)
            {
                // 弹窗构造/展示抛异常时（极少见），必须复位 _showing 并丢弃该请求，否则会永久卡死协防 UI
                RoundtableDiagnostics.LogError($"[协防] 弹窗异常：{ex.GetType().Name}: {ex.Message}");
                _showing = false;
                if (_queue.Count > 0 && _queue.Peek() == item) _queue.Dequeue();
            }
        }

        /// <summary>入队一个待裁决请求（同对象不重复入队，避免一日多弹）。</summary>
        public static void Enqueue(Kingdom kingdom, KingdomState state, DefenseRequest req)
        {
            if (req == null || req.Resolved) return;
            if (!_queue.Contains(req)) _queue.Enqueue(req);
        }

        private static void ShowMenu(Kingdom kingdom, KingdomState state, DefenseRequest req)
        {
            var settlement = FindSettlement(req.SettlementId);
            var clan = FindClan(req.RequestingClanId);
            string sName = settlement?.Name?.ToString() ?? Localizer.Get("defense_request_fallback_settlement");
            string cName = clan?.Name?.ToString() ?? Localizer.Get("defense_request_fallback_clan");

            // 把"谁"说到人：只报家族名，玩家往往对不上号；附上族长姓名才认得出是谁在求援
            string lordName = clan?.Leader?.Name?.ToString();
            if (!string.IsNullOrEmpty(lordName))
                cName = Localizer.Get("defense_request_clan_with_lord", cName, lordName);

            // 协防 = 拆东墙补西墙：先算清"王室有多少兵可调"与"请求方付得起多少"，
            // 让玩家看到实际能派出多少，而不是一个拍脑袋的固定数字。
            // 本界面只会在"AI 请**玩家家族**出兵"时弹出，故出兵方就是玩家家族
            var provider = Clan.PlayerClan;
            int need = DefenseRequestEngine.RequiredMilitia(settlement);      // 城市 300 + 属村 80/座
            int affordable = DefenseRequestEngine.AffordableMilitia(clan);    // 请求方付得起多少
            int myMilitia = DefenseRequestEngine.ClanMilitiaAvailable(provider, settlement);
            int willSend = Math.Min(Math.Min(need, affordable), myMilitia);

            string threat = DefenseRequestEngine.ThreatText(settlement, kingdom);
            string approveDetail = Localizer.Get("defense_request_approve_detail",
                sName, need, willSend, myMilitia, cName, DefenseRequestEngine.DenarsPerMilitia,
                willSend * DefenseRequestEngine.DenarsPerMilitia, BuildCostNote(sName, willSend, cName));

            if (M2Ui.Enabled)
            {
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("defense_request_title"),
                    HeadLine = Localizer.Get("defense_request_desc", cName, sName),
                    SubLine = Localizer.Get("defense_request_subline", need, myMilitia, willSend),
                    FootNote = Localizer.Get("defense_request_footnote", threat),
                    Items = new List<M2ChoiceItem>
                    {
                        new M2ChoiceItem("approve", Localizer.Get("defense_request_approve"),
                            Localizer.Get("defense_request_approve_hint", willSend), true, null, approveDetail),
                        new M2ChoiceItem("deny", Localizer.Get("defense_request_deny"),
                            Localizer.Get("defense_request_deny_hint"), true, null,
                            Localizer.Get("defense_request_deny_detail")),
                    },
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("defense_request_confirm"),
                    CancelLabel = Localizer.Get("defense_request_later"),
                    LogTag = "[协防]",
                    OnConfirm = ids =>
                    {
                        try
                        {
                            string id = (ids != null && ids.Count > 0) ? ids[0] : null;
                            if (id == "approve")
                            {
                                // 同意出兵 → 转入第二步，由玩家挑"从哪几块领地抽兵"（暂不出队）
                                _pendingKingdom = kingdom;
                                _pendingState = state;
                                _pendingReq = req;
                                return;
                            }
                            DefenseRequestEngine.Resolve(kingdom, state, req, false);   // 驳回
                        }
                        catch (Exception ex)
                        {
                            RoundtableDiagnostics.LogError($"[协防] 裁定异常：{ex.GetType().Name}: {ex.Message}");
                        }
                        finally
                        {
                            _showing = false;
                            if (_pendingReq != req) OnResolved(req);   // 进入第二步时不出队
                        }
                    },
                    // 稍后：留作未裁决，次日再问
                    OnCancel = () => OnResolved(req),
                });
                return;
            }

            var options = new List<InquiryElement>
            {
                new InquiryElement("approve",
                    Localizer.Get("defense_request_approve"), null, true, approveDetail),
                new InquiryElement("deny",
                    Localizer.Get("defense_request_deny"), null, true,
                    Localizer.Get("defense_request_deny_detail")),
            };

            var data = new MultiSelectionInquiryData(
                Localizer.Get("defense_request_title"),
                Localizer.Get("defense_request_desc", cName, sName)
                + Localizer.Get("defense_request_threat_line", threat)
                + BuildCostNote(sName, willSend, cName),
                options,
                true,   // 允许"稍后再议"
                1,      // 至少选一项
                1,      // 单选
                Localizer.Get("defense_request_confirm"),
                Localizer.Get("defense_request_later"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        string id = (sel != null && sel.Count > 0) ? sel[0].Identifier as string : null;
                        if (id == "approve")
                        {
                            // 同意出兵 → 转入第二步，由玩家挑"从哪几块领地抽兵"（暂不出队）
                            _pendingKingdom = kingdom;
                            _pendingState = state;
                            _pendingReq = req;
                            return;
                        }
                        DefenseRequestEngine.Resolve(kingdom, state, req, false);   // 驳回
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[协防] 裁定异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    finally
                    {
                        _showing = false;
                        if (_pendingReq != req) OnResolved(req);   // 进入第二步时不出队
                    }
                },
                (List<InquiryElement> sel) => { OnResolved(req); },   // 稍后：留作未裁决，次日再问
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>
        /// 把"双方各付什么代价"摆在明面上——协防不是白给，玩家要能一眼看清代价再拍板，
        /// 否则批准键就成了无脑按钮，也就谈不上有意义的政治决策。
        /// </summary>
        private static string BuildCostNote(string sName, int willSend, string cName)
            => Localizer.Get("defense_cost_note", willSend, sName, cName,
                DefenseRequestEngine.DenarsPerMilitia, DefenseRequestEngine.InfluencePerMilitia);

        /// <summary>
        /// 第二步：由玩家挑"从哪几块领地抽兵"（**可多选**）。
        ///
        /// 存在理由（2026-09-10 用户指出）：自动算法按民兵余量从多到少取，
        /// 很可能把**前线要塞**的守军抽空——那边正对着敌军，抽空等于自拆屏障。
        /// 故这一步必须由玩家点名，界面并标出哪些是前线领地以示警示。
        /// 只在选定范围内抽，凑不满也不动其它领地（宁可少派，不擅自动前线的兵）。
        /// </summary>
        private static void ShowSourcePicker(Kingdom kingdom, KingdomState state, DefenseRequest req)
        {
            var target = FindSettlement(req.SettlementId);
            var mine = Settlement.All
                .Where(s => s != null && (s.IsTown || s.IsCastle)
                            && s.OwnerClan == Clan.PlayerClan && s != target)
                .OrderByDescending(s => s.Militia)
                .ToList();

            if (mine.Count == 0)   // 理论上不会发生（能当出兵方说明有地），兜底直接出兵
            {
                DefenseRequestEngine.Resolve(kingdom, state, req, true);
                FinishPending(req);
                return;
            }

            if (M2Ui.Enabled)
            {
                var items = mine.Select(s =>
                {
                    bool frontline = DefenseRequestEngine.IsSettlementThreatened(s, kingdom);
                    string zone = Localizer.Get(frontline ? "defense_source_frontline" : "defense_source_rear");
                    string note = frontline ? Localizer.Get("defense_source_frontline_note") : "";
                    return new M2ChoiceItem(s.StringId, s.Name.ToString(),
                        Localizer.Get("defense_source_row_hint", s.Militia, zone), true, null,
                        Localizer.Get("defense_source_row_detail", s.Militia, zone, note));
                }).ToList();

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("defense_source_title"),
                    HeadLine = Localizer.Get("defense_source_desc"),
                    SubLine = Localizer.Get("defense_source_subline"),
                    FootNote = Localizer.Get("defense_source_footnote"),
                    Items = items,
                    MultiSelect = true,
                    PrimaryLabel = Localizer.Get("defense_source_confirm"),
                    CancelLabel = Localizer.Get("defense_source_cancel"),
                    LogTag = "[协防]",
                    OnConfirm = ids =>
                    {
                        try
                        {
                            var clanIds = (ids ?? new List<string>())
                                .Where(x => !string.IsNullOrEmpty(x))
                                .ToList();
                            DefenseRequestEngine.Resolve(kingdom, state, req, true, clanIds);
                        }
                        catch (Exception ex)
                        {
                            RoundtableDiagnostics.LogError($"[协防] 出兵异常：{ex.GetType().Name}: {ex.Message}");
                        }
                        finally { FinishPending(req); }
                    },
                    OnCancel = () =>
                    {
                        // 取消＝放弃这次出兵，按驳回处理（会损关系）
                        try { DefenseRequestEngine.Resolve(kingdom, state, req, false); }
                        catch { }
                        finally { FinishPending(req); }
                    },
                });
                return;
            }

            var options = mine.Select(s =>
            {
                bool frontline = DefenseRequestEngine.IsSettlementThreatened(s, kingdom);
                string zone = Localizer.Get(frontline ? "defense_source_frontline" : "defense_source_rear");
                string note = frontline ? Localizer.Get("defense_source_frontline_note") : "";
                return new InquiryElement(s.StringId, s.Name.ToString(), null, true,
                    Localizer.Get("defense_source_row_detail", s.Militia, zone, note));
            }).ToList();

            var data = new MultiSelectionInquiryData(
                Localizer.Get("defense_source_title"),
                Localizer.Get("defense_source_desc"),
                options,
                true, 1, options.Count,      // 可多选，最多全选
                Localizer.Get("defense_source_confirm"), Localizer.Get("defense_source_cancel"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        var ids = (sel ?? new List<InquiryElement>())
                            .Select(e => e.Identifier as string)
                            .Where(x => !string.IsNullOrEmpty(x))
                            .ToList();
                        DefenseRequestEngine.Resolve(kingdom, state, req, true, ids);
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[协防] 出兵异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    finally { FinishPending(req); }
                },
                (List<InquiryElement> sel) =>
                {
                    // 取消＝放弃这次出兵，按驳回处理（会损关系）
                    try { DefenseRequestEngine.Resolve(kingdom, state, req, false); }
                    catch { }
                    finally { FinishPending(req); }
                },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>结束第二步：复位并出队（无论成败都要放行，避免卡住入口）。</summary>
        private static void FinishPending(DefenseRequest req)
        {
            _showing = false;
            _pendingReq = null;
            _pendingKingdom = null;
            _pendingState = null;
            OnResolved(req);
        }

        private static void OnResolved(DefenseRequest req)
        {
            _showing = false;
            if (_queue.Count > 0 && _queue.Peek() == req) _queue.Dequeue();
        }

        private static Kingdom FindKingdomOf(DefenseRequest req)
            => FindClan(req.RequestingClanId)?.Kingdom;

        private static Settlement FindSettlement(string id)
            => string.IsNullOrEmpty(id) ? null : Settlement.All.FirstOrDefault(s => s.StringId == id);
        private static Clan FindClan(string id)
            => string.IsNullOrEmpty(id) ? null : Clan.All.FirstOrDefault(c => c.StringId == id);
    }
}
