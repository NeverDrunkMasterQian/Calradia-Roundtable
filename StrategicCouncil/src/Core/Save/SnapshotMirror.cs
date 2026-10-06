using System;
using System.Collections.Generic;
using System.Reflection;

namespace CalradiaRoundtable.Core.Save
{
    /// <summary>
    /// **镜像直拷助手**（**2026-10-06 · 批 2 第 1b 步**）：把"**同名 ＋ 同型**"的字段在**运行期状态**
    /// （`KingdomState` 等）与**存档 DTO**（`RoundtableSaveState` 等）之间自动往返 ——
    /// 让"新增一个字段"不再需要记得改两处（漏一处**不报错**，只会"读档后静默失效"，正是 P0-1/2/4 的成因）。
    ///
    /// ⚠️ **三条边界（改动前必读）**：
    /// ① **只认同名同型**：名字或类型对不上的**一律不碰**。`StrategicResolution` 的 8 个扁平字段、
    ///    `state.ActiveLoans` → DTO `Loans` 这类**改名/展平**映射**必须继续手写**（理由见
    ///    `docs/core/镜像字段清单.md` §三、§四：成员指向游戏对象 ⇒ 只能存 StringId）。
    /// ② **列表永不为 null**：源为 null 且目标是 `List<>` ⇒ 落**空表**（既有口径 `?? new List<…>()` 的等价物）。
    /// ③ **不新增注册、不碰编号**：本类只搬值，不改变"进存档的类型集合"（那是 `RoundtableSaveDefiner` 的事；
    ///    缺容器 ⇒ 读档**死循环**或创建存档失败，v1.1.2 与 2026-09-28 各栽过一次）。
    ///
    /// 🔗 **与门禁同判据**：适用面以 `tools/audit/audit-mirror.ps1` 的 **[J] 段**为准
    /// （基元 / `string` / `List<基元|string>` / `List<本 MOD 已注册模型>`，且属性**可读写**；
    ///  `=>` 派生只读属性不算 —— 写了也没处存）。门禁按同一判据豁免文本检查，**两边不会各说各话**。
    ///
    /// 为什么用反射而不是泛型/接口：两侧是**不同**类型、没有共同基类（DTO 是刻意扁平的存档投影，
    /// 运行期模型带游戏对象；见 `RoundtableSaveDefiner` 头部注释），且将来会有多个 DTO。
    /// </summary>
    public static class SnapshotMirror
    {
        /// <summary>
        /// **刻意不自动搬运**的字段名（**两处都要登记**：这里一份，`audit-mirror` 的 `$exceptions` 一份）——
        /// 只写一处就会出现"以为它是自动的"这类误解。
        /// </summary>
        private static readonly HashSet<string> NoMirror = new HashSet<string>(StringComparer.Ordinal)
        {
            // ── **2026-10-06 批 4「硬切」后：清空** ──────────────────────────────────────────────
            // 原先这里排除两个"零值二义"字段（`AbdicationDay` 的 **-9999 = 从未** 哨兵 ＋ `AbdicationSucceeded`），
            // 因为它们需要"只在非 0 时覆盖"的判断，不能交给自动搬运。
            // 硬切（换存 key）之后**旧档数据不再读入** ⇒ **哨兵语义退役**：
            //   · `AbdicationDay` 变成普通 `int`（"哪天"），**同名同型可直拷** ⇒ 移出名单；
            //   · `AbdicationSucceeded` 这个 DTO 字段**已删除**（结果由 `AbdicationOutcome` 直说）⇒ 无从排除。
            // ⇒ 本名单**当前为空**是"设计上不再需要例外"，不是"忘了登记"。真有例外时**照下面格式加，
            //    并在 `audit-mirror` 的 `$exceptions` 里同步登记理由**（门禁会自动读本名单，两边不会各说各话）。
            // 例：  "SomeRuntimeOnlyFlag",   // 理由：……
        };

        /// <summary>
        /// **状态 → DTO**（存档方向）。返回**实际搬运的字段数**（供日志/自检与测试断言）。
        /// </summary>
        public static int CopyToDto(object state, object dto) => Copy(target: dto, source: state);

        /// <summary>
        /// **DTO → 状态**（读档方向）。与 <see cref="CopyToDto"/> **同一套判据**（同名同型）——
        /// 两个方向必须成对，否则就是"存了不还"（P0-4 的形状）。
        /// </summary>
        public static int CopyToState(object dto, object state) => Copy(target: state, source: dto);

        /// <summary>
        /// 骨架：以 **target 的属性表**为驱动（谁被写就以谁为准），把 source 上**同名同型**的可读值搬过来。
        /// 单个字段取/写失败**只跳过该字段**（绝不因为一个字段把整次镜像带崩 —— 存档路径上"全崩"比"少一个"严重得多）。
        /// </summary>
        private static int Copy(object target, object source)
        {
            if (target == null || source == null) return 0;

            var sourceType = source.GetType();
            int moved = 0;

            foreach (var tp in target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!tp.CanRead || !tp.CanWrite) continue;              // 只写/只读属性不参与
                if (NoMirror.Contains(tp.Name)) continue;

                var sp = sourceType.GetProperty(tp.Name, BindingFlags.Public | BindingFlags.Instance);
                if (sp == null || !sp.CanRead) continue;                // 名字对不上 ⇒ 不碰
                if (sp.PropertyType != tp.PropertyType) continue;       // 类型对不上 ⇒ 不碰（改名/展平映射靠手写）

                object value;
                try { value = sp.GetValue(source); }
                catch { continue; }

                if (value == null)
                {
                    if (!tp.PropertyType.IsGenericType) { try { tp.SetValue(target, null); moved++; } catch { } continue; }
                    try { tp.SetValue(target, Activator.CreateInstance(tp.PropertyType)); moved++; } catch { }   // 列表永不为 null
                    continue;
                }

                if (!tp.PropertyType.IsInstanceOfType(value)) continue;  // 运行时类型不符 ⇒ 不碰
                try { tp.SetValue(target, value); moved++; } catch { }
            }
            return moved;
        }
    }
}
