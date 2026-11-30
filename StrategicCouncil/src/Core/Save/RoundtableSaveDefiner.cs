using System.Collections.Generic;
using TaleWorlds.SaveSystem;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core.Save
{
    /// <summary>
    /// 存档类型定义：向 Bannerlord 存档系统注册本 MOD 的自定义类型与容器，
    /// 引擎在创建战局时自动发现 SaveableTypeDefiner 的子类。
    ///
    /// P4 起改为**选择性持久化**（变更案 §7.1）：
    ///   · 真正写入存档的只有扁平的 <see cref="RoundtableSaveState"/>（国民度、当前决议、
    ///     开会计时、军功贷款、家族不忠记录），由 RoundtableBehavior.SyncData 读写；
    ///   · 进行中的竞标 ActiveAuctions、战线偏好、短期游说状态、UI 状态一律不持久化。
    ///
    /// 为什么不让 KingdomState 整体进存档：它挂着 List&lt;Kingdom&gt;、Dictionary&lt;string, FiefAuctionState&gt;
    /// 这类成员，容器定义稍有遗漏，反序列化就陷入死循环（非异常，try-catch 拦不住）——
    /// v1.1.2「模组不匹配」弹窗后点"是"即卡死正是这么来的。
    /// 扁平 DTO 只含 float/int/string 与几个简单 List，所需容器可枚举、可全量注册，风险可控。
    ///
    /// ⚠️⚠️ **2026-10-06 批 4「硬切」**：`KingdomState`（原号 **1**）与 `StrategicResolution`（原号 **2**）的
    /// **类定义**、以及 `Dictionary&lt;string, KingdomState&gt;` 的**容器定义**，已**全部删除**——
    /// 它们当年只是"给 P4 之前的老档留的**消费式读取入口**"，而 v1.3.0 起**不兼容老档**
    /// （换存 key，见 `RoundtableBehavior.SaveKey` 注释与 `CHANGELOG [1.3.0]`）⇒ 留着等于给
    /// "某次不小心把 `KingdomState` 卷进对象图"（＝ v1.1.2 那种**读档死循环**）**留着入口**，纯负债。
    /// 🚫 **编号 1／2 就此作废，绝不复用**（复用会让老档里的数字指向另一个类型 ⇒ **静默错读**）。
    /// </summary>
    public class RoundtableSaveDefiner : SaveableTypeDefiner
    {
        // 唯一类型 ID：避免与其它 MOD 的 SaveableTypeDefiner 冲突（冲突会导致存档损坏）。
        private const int TypeId = 0x53510001;

        public RoundtableSaveDefiner() : base(TypeId) { }

        protected override void DefineClassTypes()
        {
            base.DefineClassTypes();
            // ⚠️ **编号 1／2 已作废**（2026-10-06 硬切删除 `KingdomState`／`StrategicResolution`），
            //    按"只追加、绝不复用"的纪律，**新类型一律用未占用的号**（现从 3 起连续到 17）。
            AddClassDefinition(typeof(ClanObedienceRecord), 3, null);
            AddClassDefinition(typeof(ViolationEntry), 4, null);
            // P4 新增：扁平持久化快照及其内嵌贷款记录
            AddClassDefinition(typeof(RoundtableSaveState), 5, null);
            AddClassDefinition(typeof(RoundtableLoanSnapshot), 6, null);
            // 2026-09-11 政体更新：政治生态快照（政体 / 私盟 / 派系）。
            // **纯新增类型**——旧存档不含它们，故不受影响（这也是不往已注册的
            // RoundtableSaveState 加字段的原因：那会牵连既有存档的字段布局）。
            AddClassDefinition(typeof(KingdomSocialSnapshot), 7, null);
            AddClassDefinition(typeof(ClanPactRecord), 8, null);
            AddClassDefinition(typeof(ClanFaction), 9, null);
            // P3a（2026-09-21）：待批立族动议。
            AddClassDefinition(typeof(ClanMotionRecord), 11, null);
            // P3b（2026-09-21）：立族记录——编号 **10**（《立族稿》§六 早已占位，本批补上）。
            // ⚠️ 编号**只追加、绝不复用**：复用会让旧档里的数字指向另一个类型（静默错读）。
            AddClassDefinition(typeof(ClanFoundationRecord), 10, null);
            // **战争目标账本**（2026-09-28）：只有 string / List<string> / int ⇒ 容器可枚举、可注册
            AddClassDefinition(typeof(Models.WarObjective), 12, null);
            // **人情经济账本**（2026-10-02 第 0 批）：三个纯数据类（string/int ⇒ 容器可枚举、可注册）。
            // 编号 **13/14/15**（12 已被 WarObjective 占用；同上：**只追加、绝不复用**）。
            AddClassDefinition(typeof(PactFavorRecord), 13, null);
            AddClassDefinition(typeof(PactBetrayalRecord), 14, null);
            AddClassDefinition(typeof(RoyalFavorRecord), 15, null);
            AddClassDefinition(typeof(GraceRecord), 16, null);   // 恩典流水（2026-10-03 · 案一 §四.3 频控）
            AddClassDefinition(typeof(AiActionRecord), 17, null);   // AI 动作频控（2026-10-03 持久化）
            // **待分封据点**（2026-10-06 用户口径：新攻下的据点读档后仍要记着"未分配"）。
            // 编号 **18**（延续"只追加、绝不复用"）。只含 string/int/List<string> ⇒ 容器零新增类型。
            AddClassDefinition(typeof(PendingFiefSnapshot), 18, null);
            // **战功待偿账**（2026-11-01）：只含 string/float/int ⇒ 容器可枚举、可注册。
            // 编号 **19**（只追加、绝不复用）。
            AddClassDefinition(typeof(FiefClaimRecord), 19, null);
            // **v2.0 一批**（2026-11-30）：四个纯数据模型；类号 20–23 只追加。
            AddClassDefinition(typeof(OffensiveOrderState), 20, null);
            AddClassDefinition(typeof(ClanFrontAssignment), 21, null);
            AddClassDefinition(typeof(WeeklyForceSnapshot), 22, null);
            AddClassDefinition(typeof(FrontAllocationState), 23, null);
            // **v2.0 二批（2026-12-01）**：24/25 只追加。
            AddClassDefinition(typeof(DefenseRelayRecord), 24, null);
            AddClassDefinition(typeof(KingdomBiasRecord), 25, null);
            AddClassDefinition(typeof(ArmyLeaderSelectionRecord), 26, null);   // 三批
        }

        protected override void DefineContainerDefinitions()
        {
            base.DefineContainerDefinitions();
            ConstructContainerDefinition(typeof(List<ClanObedienceRecord>));
            ConstructContainerDefinition(typeof(List<ViolationEntry>));
            ConstructContainerDefinition(typeof(Dictionary<string, float>));
            // ⚠️ **2026-10-06 硬切**：`Dictionary<string, KingdomState>` 的容器定义**已删**（见类注释）——
            //    它是当年那套"KingdomState 进存档"方案的残余，随两个 legacy 类定义一起退役。
            // P4 新增：快照列表，以及快照内部的贷款列表——二者缺一都会让反序列化找不到容器定义
            ConstructContainerDefinition(typeof(List<RoundtableSaveState>));
            ConstructContainerDefinition(typeof(List<RoundtableLoanSnapshot>));
            // 政治生态快照所需的容器：外层列表 + 派系的成员名单（List<string>）。
            // 缺任一都会让反序列化找不到容器定义而陷入死循环（v1.1.2 卡死的老雷）。
            ConstructContainerDefinition(typeof(List<KingdomSocialSnapshot>));
            ConstructContainerDefinition(typeof(List<ClanPactRecord>));
            ConstructContainerDefinition(typeof(List<ClanFaction>));
            ConstructContainerDefinition(typeof(List<string>));
            // P3a / P3b 新增：待批动议与立族记录（两者的成员名单都是已注册的 List<string>）
            ConstructContainerDefinition(typeof(List<ClanMotionRecord>));
            ConstructContainerDefinition(typeof(List<ClanFoundationRecord>));
            // ⚠️⚠️ **2026-09-28 存档报错「无法创建存档数据」的真因（已修）** ⚠️⚠️
            //   `RoundtableSaveState.WarObjectives` 是 **`List<WarObjective>`**，而本方法**漏了它的容器定义**
            //   ⇒ 存档系统构造该容器时找不到定义 ⇒ **创建存档直接失败**（用户实机报错）✗✗
            // ⚠️ 教训（与本节开头那条注释同源）：**加一个新的 saveable 类时，"注册类"和"注册它的容器"是两件事**——
            //   上面的 `AddClassDefinition(typeof(WarObjective), 12, null)` 只保证"类型认识"，
            //   真正进存档的是**容器的实例**（`List<WarObjective>`），漏了它一样存不了。
            //   ⇒ 本批顺带加了 `audit-save.ps1`：**机械核对"每个 SaveableProperty 属性用到的容器都已注册"**，
            //     把这类漏项从"靠人记"改成"靠脚本查"。
            ConstructContainerDefinition(typeof(List<WarObjective>));            // 人情经济账本的容器（⚠️ 上面那条 2026-09-28 的教训：**注册类 ≠ 注册容器**，缺一都存不了）
            ConstructContainerDefinition(typeof(List<PactFavorRecord>));
            ConstructContainerDefinition(typeof(List<PactBetrayalRecord>));
            ConstructContainerDefinition(typeof(List<RoyalFavorRecord>));
            ConstructContainerDefinition(typeof(List<GraceRecord>));
            ConstructContainerDefinition(typeof(List<AiActionRecord>));
            // **待分封据点**（2026-10-06）：⚠️ 与 2026-09-28 那次教训同源 ——
            // **注册类 ≠ 注册容器**，缺这一行 ⇒ 保存时直接失败（"无法创建存档数据"）。
            ConstructContainerDefinition(typeof(List<PendingFiefSnapshot>));
            // **战功待偿账**（2026-11-01）：同上，注册类 ≠ 注册容器。
            ConstructContainerDefinition(typeof(List<FiefClaimRecord>));
            // **v2.0 一批**（2026-11-30）：四个列表容器，缺一会在创建存档时失败。
            ConstructContainerDefinition(typeof(List<OffensiveOrderState>));
            ConstructContainerDefinition(typeof(List<ClanFrontAssignment>));
            ConstructContainerDefinition(typeof(List<WeeklyForceSnapshot>));
            ConstructContainerDefinition(typeof(List<FrontAllocationState>));
            // **v2.0 二批（2026-12-01）**：两个列表容器，缺一保存会失败。
            ConstructContainerDefinition(typeof(List<DefenseRelayRecord>));
            ConstructContainerDefinition(typeof(List<KingdomBiasRecord>));
            ConstructContainerDefinition(typeof(List<ArmyLeaderSelectionRecord>));
        }
    }
}
