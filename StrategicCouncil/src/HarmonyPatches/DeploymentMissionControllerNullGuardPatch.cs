using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.MountAndBlade;
using CalradiaRoundtable.Core;                                  // RoundtableDiagnostics（留痕）

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **布阵阶段空引用加固**（2026-10-01 · 用户实机崩溃报告驱动）。
    ///
    /// **症状**（ExceptionSentry 报告 `Crash_Report_20261001_234004.html`）：
    ///   `System.NullReferenceException`
    ///     at `TaleWorlds.MountAndBlade.DeploymentMissionController.SetupTeams()`
    ///     at `DeploymentMissionController.OnMissionTick(Single dt)`
    ///   场景：**野战 · 模式=Deployment**（布阵阶段，代理 29/29）。
    ///   （同分钟还有 `SkippedCrashes_2026-10-01.html` —— ExceptionSentry 把这次崩溃**跳过**了，游戏没退。）
    ///
    /// **根因**（反编译 `TaleWorlds.MountAndBlade.dll` 的 `SetupTeams()` IL 实证）：
    ///   布阵完成段是这 10 条指令、**对 `Mission.InitialPlayerAgent` 不做任何空值检查**：
    ///   ```csharp
    ///   Agent a = Mission.InitialPlayerAgent;
    ///   a.Controller = (AgentControllerType)0;   // IL: dup / ldc.i4.0 / callvirt set_Controller
    ///   a.SetIsAIPaused(true);                   // IL: dup / ldc.i4.1 / callvirt SetIsAIPaused
    ///   a.SetDetachableFromFormation(false);     // IL: ldc.i4.0 / callvirt SetDetachableFromFormation
    ///   ```
    ///   ⇒ 只要**布阵完成那一刻玩家还没有 agent**（`InitialPlayerAgent == null`），这里**必崩**。
    ///   而"玩家 agent 何时就绪"正是**第三方布阵/指挥类 MOD**（本机装的 RTS Camera / RTS Command System）
    ///   会改动的状态 ⇒ 这是**原版自身的硬伤**，被 mod 组合放大成本机可复现的崩溃。
    ///
    /// **为什么用 Transpiler 而不是前缀短路**：
    ///   `SetupTeams()` 在崩点**之前**已经做完了**关键工作**（`OnSetupTeamsOfSide(PlayerSide)` ＝ 双方编队/出生点布置），
    ///   崩点只是随后的"玩家控制器/暂停/可脱离"三处**附属设置**。故正确做法是
    ///   **只把这三处包上空值检查**（agent 为 null ⇒ 跳过它们、其余原样），
    ///   而不是"整段跳过 `SetupTeams`"（那会让布阵根本没做完）。
    ///
    /// **作用域与风险**：**只在 agent 为 null 时接管**；agent 非 null 时行为与不加补丁**逐字一致**
    ///   （同序、同参数、同返回值）。而 agent 为 null 在原版下**必崩** ⇒ 不存在任何依赖该崩溃的代码路径。
    ///   另：Transpiler 会**先核对 IL 形状**（8 条指令的 opcode/操作数逐一匹配），
    ///   **对不上就原样返回、只留一条痕** —— 游戏更新改形时**最坏等于没打这个补丁**，绝不把逻辑改歪。
    /// </summary>
    [HarmonyPatch(typeof(DeploymentMissionController), "SetupTeams")]
    public static class DeploymentMissionControllerNullGuardPatch
    {
        /// <summary>只在首次触发时留一条痕——本方法在布阵期的每帧路径上，不能每次都写日志。</summary>
        private static bool _reported;

        /// <summary>IL 形状不符时只报一次。</summary>
        private static bool _shapeMismatchReported;

        /// <summary>
        /// 替换 `get_InitialPlayerAgent` 之后的 8 条指令（dup/ldc.i4.0/set_Controller/dup/ldc.i4.1/SetIsAIPaused/
        /// ldc.i4.0/SetDetachableFromFormation）为一次 `TouchPlayerAgent(Agent)`（带空值检查的等价实现）。
        /// </summary>
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = new List<CodeInstruction>(instructions);

            int start = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var mi = list[i].operand as MethodInfo;
                if (list[i].opcode == System.Reflection.Emit.OpCodes.Callvirt
                    && mi != null && mi.Name == "get_InitialPlayerAgent"
                    && mi.DeclaringType != null && mi.DeclaringType.Name == "Mission")
                {
                    start = i;
                    break;
                }
            }

            // 目标形状：起点后紧跟 8 条（共 9 条含 get_InitialPlayerAgent）
            bool shapeOk = start >= 0 && start + 8 < list.Count;
            if (shapeOk)
            {
                string[] expectNames = { "set_Controller", "SetIsAIPaused", "SetDetachableFromFormation" };
                int[] expectAt = { start + 3, start + 5, start + 7 };
                for (int k = 0; k < expectAt.Length; k++)
                {
                    var mi = list[expectAt[k]].operand as MethodInfo;
                    if (list[expectAt[k]].opcode != System.Reflection.Emit.OpCodes.Callvirt
                        || mi == null || mi.Name != expectNames[k])
                    {
                        shapeOk = false;
                        break;
                    }
                }
            }

            if (!shapeOk)
            {
                if (!_shapeMismatchReported)
                {
                    _shapeMismatchReported = true;
                    RoundtableDiagnostics.LogError(
                        "[部署加固] `SetupTeams` 的 IL 形状与预期不符（游戏版本可能已改形）⇒ **本补丁放弃接管**，"
                        + "行为与不加补丁完全一致。若再出现布阵期 NRE，请按新 IL 重新核对本补丁。");
                }
                return list;                                   // 原样返回：最坏等于没打
            }

            var helper = AccessTools.Method(typeof(DeploymentMissionControllerNullGuardPatch), nameof(TouchPlayerAgent));
            list.RemoveRange(start + 1, 8);                    // 去掉无保护的三处设置
            list.Insert(start + 1, new CodeInstruction(System.Reflection.Emit.OpCodes.Call, helper));
            return list;
        }

        /// <summary>
        /// 空值检查版的"玩家控制器 / 暂停 / 可脱离"三处设置（与原版同序同参）。
        /// `agent == null` ⇒ **跳过**（原版此处必崩），并留一条痕说明发生过。
        /// </summary>
        public static void TouchPlayerAgent(Agent agent)
        {
            try
            {
                if (agent == null)
                {
                    if (!_reported)
                    {
                        _reported = true;
                        RoundtableDiagnostics.LogError(
                            "[部署加固] 布阵完成时 `Mission.InitialPlayerAgent` 为 null ⇒ **跳过**原版那三处"
                            + "（`Controller` / `SetIsAIPaused` / `SetDetachableFromFormation`）设置。"
                            + "原版此处**无空值保护**，不跳过必崩（2026-10-01 实机报告）。"
                            + "成因：布阵/指挥类 MOD（如 RTS Camera）改变了玩家 agent 就绪时机。");
                    }
                    return;
                }

                agent.Controller = (TaleWorlds.Core.AgentControllerType)0;      // 与原版一致：None
                agent.SetIsAIPaused(true);
                agent.SetDetachableFromFormation(false);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[部署加固] 设置玩家 agent 状态异常（已吞，不影响布阵）：{ex.GetType().Name}: {ex.Message}");
            }
        }
    }
}
