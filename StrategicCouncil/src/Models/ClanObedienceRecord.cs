using System.Collections.Generic;
using CalradiaRoundtable.Core;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>私人行为类型：状态管理器触发后通过事件广播，下游 MOD 负责演绎（蓝图 §4.4、§7）。</summary>
    public enum PrivateActionType
    {
        BurnVillage,   // 烧村
        Ambush,        // 伏击
        PrivatePact    // 私盟
    }

    /// <summary>
    /// 家族不忠记录：不忠值 >=5 触发叛国预警（蓝图 §3.3、§4.4）。
    /// </summary>
    public class ClanObedienceRecord
    {
        [SaveableProperty(1)] public string ClanId { get; set; }
        [SaveableProperty(2)] public float DisloyaltyScore { get; set; } // 0-10，>=5 触发预警
        [SaveableProperty(3)] public List<ViolationEntry> Violations { get; set; } = new List<ViolationEntry>();
        [SaveableProperty(4)] public float PersonalImpulseValue { get; set; } // 私人战争冲动值
        [SaveableProperty(5)] public int PrivateActionCooldown { get; set; } // 私人行为触发后的冷却天数（避免每日刷屏）

        // **2026-11-01 战功待偿**：5 年到期后的"每族每季 ≤2.0"闸。
        // 号段 6/7 只追加；旧档缺字段默认 0（首次转换时按 `today - 0 >= 21` 自动重置）。
        [SaveableProperty(6)] public int LastFiefClaimConvertDay { get; set; } = -9999;
        [SaveableProperty(7)] public float FiefClaimConvertedInSeason { get; set; }
    }

    /// <summary>
    /// 违约明细条目。
    ///
    /// **存储格式（2026-09-13 批次 2c 改造）**：不再存"已渲染好的中文文案"，改存 `ReasonKey`
    /// （Localizer 键）+ `ReasonArgs`（语言无关参数），渲染时才按当前界面语言拼装。
    /// 原因：旧字段 `Description` 是**写入时**用当时语言固化的——玩家事后切换语言，历史条目
    /// 会与新条目语言不一致（这是"存文本"方案的必然缺陷，故改为"存键 + 参数"）。
    ///
    /// **旧存档兼容**：`Description`/`Severity` 字段号（1/2）**保持不变**，新增字段用 3/4，
    /// 属于纯增量，故旧档读取不报错；旧档没有 `ReasonKey`，`ResolveDescription()` 自动回落到
    /// `Description`（内容为当时固化的中文，可接受）。
    ///
    /// **`Description` 仍照写**，固定取中文（`Localizer.GetIn(false, ...)`）：一是玩家若降级到
    /// 旧版本仍有内容可显示，二是人工排查存档时一眼能读。
    /// </summary>
    public class ViolationEntry
    {
        /// <summary>参数分隔符：ASCII 单元分隔符 0x1F，正常文本（地名/人名/数字）不可能包含。</summary>
        private const char ArgSeparator = '\u001f';

        [SaveableProperty(1)] public string Description { get; set; }
        [SaveableProperty(2)] public float Severity { get; set; }

        /// <summary>语言无关的文案键（Localizer 键）。为 null 表示这是旧档条目。</summary>
        [SaveableProperty(3)] public string ReasonKey { get; set; }

        /// <summary>语言无关的参数，按 <see cref="ArgSeparator"/> 拼接；无参数时为 null。</summary>
        [SaveableProperty(4)] public string ReasonArgs { get; set; }

        /// <summary>字面参数：数字（调用方须先格式化为不变文化串）或已是语言无关的实体名。</summary>
        public static string Text(string value) => "t:" + (value ?? "");

        /// <summary>键参数：本身是 Localizer 键（如分封理由），渲染时递归取值。</summary>
        public static string Key(string key) => "k:" + key;

        /// <summary>
        /// 政体参数：存枚举整数，渲染时经 `GovernmentTypes.ByType` 取双语名。
        /// 刻意不另建 `gov_*` 文案键——政体名在 `GovernmentTypes` 表里已中英成对，
        /// 再抄一份会违反"单一数据源"。
        /// </summary>
        public static string Government(GovernmentType type) => "g:" + ((int)type).ToString();

        /// <summary>
        /// "政体未启用"参数（`KingdomState.Government == null` 时的改革前状态）。
        /// 用 -1 而不另建文案键：`Neutral` 档案的名字就在 `GovernmentTypes` 表里，
        /// 另抄一份会违反"单一数据源"。
        /// </summary>
        public static string GovernmentNone() => "g:-1";

        /// <summary>
        /// 建条目并按中文固化一份 `Description`（见类注释）。参数用
        /// <see cref="Text"/>/<see cref="Key"/>/<see cref="Government"/> 包装。
        /// </summary>
        public static ViolationEntry Create(string reasonKey, float severity, params string[] args)
        {
            var entry = new ViolationEntry
            {
                ReasonKey = reasonKey,
                ReasonArgs = args == null || args.Length == 0 ? null : string.Join(ArgSeparator.ToString(), args),
                Severity = severity,
            };
            entry.Description = entry.ResolveDescription(false);
            return entry;
        }

        /// <summary>
        /// 按当前界面语言渲染本条明细。旧档条目（无 `ReasonKey`）回落到写入时固化的 `Description`。
        /// 目前无 UI 读取（违约记录只写不显示），此方法是留给"违约历史"界面的唯一取文本入口。
        /// </summary>
        public string ResolveDescription() => ResolveDescription(Localizer.IsEnglish);

        private string ResolveDescription(bool english)
        {
            if (string.IsNullOrEmpty(ReasonKey)) return Description ?? "";
            if (string.IsNullOrEmpty(ReasonArgs)) return Localizer.GetIn(english, ReasonKey);

            var parts = ReasonArgs.Split(ArgSeparator);
            var resolved = new object[parts.Length];
            for (int i = 0; i < parts.Length; i++) resolved[i] = ResolveArg(parts[i], english);
            return Localizer.GetIn(english, ReasonKey, resolved);
        }

        /// <summary>
        /// 解析单个参数。前缀约定见 <see cref="Text"/>/<see cref="Key"/>/<see cref="Government"/>。
        /// 无前缀（理论上不该出现）按字面返回，保证不会把内部编码串吐给玩家。
        /// </summary>
        private static string ResolveArg(string arg, bool english)
        {
            if (string.IsNullOrEmpty(arg)) return "";
            if (arg.Length > 2 && arg[1] == ':')
            {
                switch (arg[0])
                {
                    case 'k':
                        return Localizer.GetIn(english, arg.Substring(2));
                    case 'g':
                        if (int.TryParse(arg.Substring(2), out var rawType))
                        {
                            var profile = rawType < 0
                                ? GovernmentTypes.Neutral
                                : GovernmentTypes.ByType((GovernmentType)rawType);
                            return english && !string.IsNullOrEmpty(profile.NameEn)
                                ? profile.NameEn
                                : profile.Name;
                        }
                        break;
                    case 't':
                        return arg.Substring(2);
                }
            }
            return arg;
        }
    }
}
