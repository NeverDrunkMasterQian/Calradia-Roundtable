using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 御前会议 · 议事单（2026-09-10）。
    ///
    /// 定位：御前会议是**玩家过问国是的统一入口**——玩家召集会议后先出这张单子，
    /// 由玩家挑"本次要议什么事"，再进入对应功能。
    ///
    /// 为什么不在对话菜单里分列多个对话项：
    ///   1. 御前会议是"开会"，议题是"议什么"，二者不该混为一谈；
    ///   2. MOD 能影响的事项都该可议，若每加一项功能就多一条对话项，
    ///      对话菜单会越长越乱，且玩家要猜该用哪一条。
    /// 故对话只负责"开会"（见 RoundtableSubModule.RegisterConversationLines），
    /// 议题集中在此处，日后新增可议事项只需在 BuildAgenda 加一项、在 Route 给出去处。
    /// </summary>
    public static class PrivyCouncilUI
    {
        private static Kingdom _pending;
        private static bool _showing;

        /// <summary>由引擎（ProcessPendingManualCouncil）调用：登记一次御前会议，下一帧出示议事单。</summary>
        public static void Request(Kingdom kingdom)
        {
            _pending = kingdom;
        }

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动。</summary>
        public static void ProcessPending()
        {
            if (_showing || _pending == null) return;

            var kingdom = _pending;
            _showing = true;
            try
            {
                ShowAgenda(kingdom);
            }
            catch (Exception ex)
            {
                // 弹窗构造/展示抛异常时必须复位，否则御前会议入口会被永久卡住
                RoundtableDiagnostics.LogError($"[御前会议] 议事单异常：{ex.GetType().Name}: {ex.Message}");
                Reset();
            }
        }

        private static void Reset()
        {
            _showing = false;
            _pending = null;
        }

        private static void ShowAgenda(Kingdom kingdom)
        {
            var data = new MultiSelectionInquiryData(
                Localizer.Get("privy_agenda_title"),
                Localizer.Get("privy_agenda_desc"),
                BuildAgenda(kingdom),
                true, 1, 1,
                Localizer.Get("privy_agenda_confirm"), Localizer.Get("privy_agenda_cancel"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        if (sel != null && sel.Count > 0)
                            Route(kingdom, sel[0].Identifier as string);
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError(
                            $"[御前会议] 议题跳转异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    finally
                    {
                        Reset();   // 议题已交接到对应功能，本层到此为止
                    }
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>
        /// 议事单：MOD 能影响、且适合由玩家在御前会议上提出的事项都列在这里。
        /// 现有五项——战略决议、城池分配（按身份分档）、协防、催办分封、议政体（后三项仅君主）；
        /// 日后新增可议事项在本方法追加一项、并在 <see cref="Route"/> 给出去处即可。
        /// </summary>
        private static List<InquiryElement> BuildAgenda(Kingdom kingdom)
        {
            bool playerRuler = RoundtableEngine.IsPlayerRuler(kingdom);
            var options = new List<InquiryElement>
            {
                new InquiryElement("strategy", Localizer.Get("privy_agenda_strategy"), null, true,
                    "重开圆桌会议，重新裁定本国的战略决议"
                    + "（建设 / 防御 / 骚扰 / 袭击 / 远征 / 大远征）。"),

                // —— M2 原型（临时项：自绘决议选择界面的迭代入口，M2 接入正式流程后移除）——
                new InquiryElement("m2ui", "【M2 原型】决议选择（自绘）", null, true,
                    "打开 M2 自绘 Gauntlet 决议选择原型：六档同屏横向对比，不滚动。"
                    + "临时调试项，仅用于迭代观察，M2 接入正式流程后移除。"),

                // —— M2 原生贴图候选墙（临时项）——
                // 自建贴图已证不通（模块 GUI/SpriteParts 不被注册）。本页挑**原生自带贴图**来给装饰件去锯齿：
                // ① 渐变类替换 3 条硬色带；② 实心圆角类替换阶梯倒角。选完回迁正式界面，本项移除。
                new InquiryElement("m2mat", "【M2 测试】原生贴图候选墙（去锯齿）", null, true,
                    "挑原生自带贴图给装饰件去锯齿：① 渐变候选 6 种（替换硬色带）；"
                    + "② 圆角/填充候选 6 种（替换阶梯倒角）；③ 现方案 3 带 vs 6 带对照。"),
            };

            // 城池分配：君主是"处置"，封臣是"申领"——同一个议题，两种身份两种说法
            options.Add(new InquiryElement("fief",
                playerRuler ? Localizer.Get("privy_agenda_fief_ruler")
                            : Localizer.Get("privy_agenda_fief_vassal"),
                null, true,
                playerRuler
                    ? "处置王室名下的城池：维持持有、挂出去拍卖，或论功行赏分给某位封臣。"
                    : $"向统治者家族申领一座尚未分配的城，须付 {FiefCouncilUI.ClaimInfluenceCost} 影响力。"));

            // 以下两项只有统治者家族（君主）可议——都要动用国力，封臣无权发起
            if (playerRuler)
            {
                options.Add(new InquiryElement("defense", Localizer.Get("privy_agenda_defense"), null, true,
                    "主动为一座城调拨守备，不等敌军压境；代价由被协防地区的繁荣度承担，"
                    + "城若属封臣领有则同时向其索取影响力。"));

                options.Add(new InquiryElement("expedite", Localizer.Get("privy_agenda_expedite"), null, true,
                    "把某座城的归属立刻推进：尚未定夺的现在定夺、竞标中的提前落槌、"
                    + "王室持有的立刻受理申领。"));

                // 政体改革（2026-09-11 政体更新）：只有君主能改制度——
                // 封臣的提案权本就是制度给的，谈不上改制度。
                var gov = RoundtableEngine.GetGovernment(kingdom);
                options.Add(new InquiryElement("government", Localizer.Get("privy_agenda_government"), null, true,
                    $"本国现行政体：{gov.Name}。{gov.Summary}"
                    + $"改为其他政体需 {GovernmentUI.ReformInfluenceCost} 影响力与 "
                    + $"{GovernmentUI.ReformGoldCost} 第纳尔，并会引发一轮不忠震荡。"));
            }

            return options;
        }

        /// <summary>按所选议题跳到对应功能。</summary>
        private static void Route(Kingdom kingdom, string agenda)
        {
            switch (agenda)
            {
                case "strategy":
                    // 复用圆桌会议全套 UI，仅会议名显示为「御前会议」
                    RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.Manual, true, true);
                    return;

                case "m2ui":
                    // M2 原型：以当前国家状态直接打开自绘界面（不重播会议流程、不重算决议）。
                    // 本入口绕过了 TriggerCouncil，必须补刷三角指数——否则 Id/Ego/SuperEgo 停在 0：
                    // 支持度与通过分全为 0、代价吃满逆势乘子（2026-09-11 实测：骚扰 133 影响力、
                    // 大远征 76.5 万第纳尔、支持 0/12）。
                    var m2State = RoundtableEngine.GetState(kingdom);
                    if (m2State != null) RoundtableEngine.RefreshNationalIndices(kingdom, m2State);
                    Gauntlet.M2CouncilSelectScreen.Request(kingdom, m2State);
                    return;

                case "m2mat":
                    // M2 视觉可行性测试页：不读游戏状态，只渲染样片（挂到地图屏的层）。
                    Gauntlet.M2MaterialTestScreen.Request();
                    return;

                case "fief":
                    FiefCouncilUI.Request(kingdom);   // 两级问询：先选城，再选处置/申领
                    return;

                case "defense":
                    DefenseCouncilUI.Request(kingdom);   // 君主主动调拨守备
                    return;

                case "expedite":
                    FiefExpediteUI.Request(kingdom);    // 立刻推进某城的归属
                    return;

                case "government":
                    GovernmentUI.Request(kingdom);      // 议政体：改制度（仅君主）
                    return;

                default:
                    return;
            }
        }
    }
}
