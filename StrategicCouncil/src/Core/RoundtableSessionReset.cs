using System;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **跨战局静态残留清理**（P3 §6.4 · 2026-10-01 交叉审核）。
    ///
    /// **为什么需要**：本 MOD 大量用 `static` 保存"每局一份/每帧一次"的临时状态（帧号、待办请求、
    /// 旧对象引用、诊断签名…）。**同一进程内换局**（新开局 / 读入另一份存档）时这些字段**不会自动清零**
    /// ⇒ 残留以三种方式咬人：
    ///   ① **握着上一局的 `Kingdom` / `Hero` 引用**（跨局已失效的对象）——最危险的一类；
    ///   ② **去重键/签名来自旧局** ⇒ 新局该报的被**静默吞掉**（表现为"怎么这次没提示"）；
    ///   ③ 界面静态状态（`_vm` / `_req` / `_pendingHandoff`）跨局存活 ⇒ 可能把**旧局的回调**在新局里执行。
    ///
    /// **调用点**：`RoundtableSubModule.OnGameStart` 的战役分支（**新开局与读档都会走**；
    /// 与既有的 `ClearStates` / `FiefAuctionEngine.Reset` / `WarMeritTracker.Reset` /
    /// `StateManager.ResetCaches` 同一处，语义一致：**内存态随战局重建**）。
    ///
    /// ⚠️ **刻意不动**的东西（它们有各自的设计理由，别顺手加进来）：
    ///   · `RoundtableEngine._playerCouncilShownKey` —— 由 <see cref="RoundtableEngine.ResetPlayerCouncilShown"/>
    ///     在**仅新开战役**时清（见其注释：读档**不清**正是为了"反复读档不被反复弹窗"）；
    ///   · `RoundtableWarTracker` / `WarMeritTracker` / `FiefAuctionEngine` 的内存态 —— 已由调用点各自清理；
    ///   · `GameTextOverride` 的本地化字典缓存 —— 那是**全局**（非战局）状态，清了反而要重装。
    ///
    /// **幂等**：随时可重复调用；任何一项失败都只留痕、不影响其余项与游戏启动。
    /// </summary>
    public static class RoundtableSessionReset
    {
        public static void ForNewSession()
        {
            int done = 0;

            try { RoundtableEngine.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("引擎", ex); }

            try { UI.Gauntlet.M2ChoiceScreen.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("共用选择屏", ex); }

            try { UI.Gauntlet.M2CouncilSelectScreen.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("决议选择屏", ex); }

            try { UI.PoliticalEcologyUI.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("政治生态屏", ex); }

            try { NullLeaderProbe.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("空队长探针", ex); }

            try { HarmonyPatches.FoundedClanObserver.SetLeaderProbe.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("族长变更探针", ex); }

            try { UI.Gauntlet.M2TextScreen.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("纯文本页", ex); }

            try { UI.ConsentAsk.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("待表态队列", ex); }

            // **2026-11-01**：玩家君主的「是否褫夺封地」待裁队列与确认页（队列里握着上一局的
            // `Kingdom`/`Clan`/`Settlement` 引用 ⇒ 换局必须清，否则会把旧局的地抄给新局）。
            try { TreasonDecisionQueue.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("褫夺待裁队列", ex); }

            try { UI.TreasonAsk.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("褫夺确认页", ex); }

            try { ClanRankEngine.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("望族榜", ex); }

            // **2026-10-06 字段闭合批（清理点补齐）**：作媒登记表（`PlannedPairs`，键里带 Hero id）
            // 与派系距离缓存（`_distCache`，按派系对）此前**都不在会话重置里** ⇒ 换局后残留上一局的对象键。
            try { MatchmakingEngine.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("作媒登记", ex); }

            try { FactionRelations.ResetSessionStatics(); done++; }
            catch (Exception ex) { Report("派系距离缓存", ex); }

            try { FiefAuctionEngine.ResetRoyalDistributeCache(); done++; }
            catch (Exception ex) { Report("王室超限分配缓存", ex); }

            // **2026-10-06 批 4a（会前预案）**：预案缓存的**键与值里都是 `Kingdom` 引用** ——
            // 跨局不清会同时踩上面列的两类坑：① 握着上一局的王国对象；② 新局同名 StringId
            // 直接命中旧预案（表现为"新局的家族在提上一局的方向"）。
            try { CouncilPlanEngine.ResetAll(); done++; }
            catch (Exception ex) { Report("会前预案", ex); }

            RoundtableDiagnostics.LogError(
                $"[会话] 换局/读档：已清理跨战局静态残留（{done}/15 项）——旧局的对象引用、界面挂起与诊断签名不再带入本局");
        }

        private static void Report(string what, Exception ex)
            => RoundtableDiagnostics.LogError(
                $"[会话] 清理「{what}」的静态残留失败（已跳过，不影响其余）：{ex.GetType().Name}: {ex.Message}");
    }
}
