using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CalradiaRoundtable.Core.Settings;
using MCM.Common;

namespace CalradiaRoundtable.Core.Settings
{
    /// <summary>
    /// 设置持久化接管：MCM 对本 MOD 的 GlobalSettings **根本不会落盘**（详见下），
    /// 故本类手动把用户在 MCM 菜单调好的选项写入磁盘，并在进游戏/读档时恢复。
    ///
    /// **为什么必须接管（2026-09-13 反编译实证）**：本 MOD 的 `FormatType` 是 `"none"`
    /// （`RoundtableSettings` 未覆盖，沿用 `BaseSettings` 默认值），MCM 按此选中
    /// `NoneSettingsFormat` —— 它的 `Save` 是**空实现**；且 MCM 全部落盘格式只产出
    /// `.json`（json/json2）与 `.xml`（xml），**没有任何代码路径会写 `.txt`**。
    /// 即：**MCM 对本 MOD 根本不落盘**，设置必须自己存，否则重启全丢。
    ///
    /// **为什么下拉项必须特判**：凡"取 `值.ToString()` 存盘"的写法都会踩坑——
    /// `Dropdown&lt;string&gt;` 没有重写 `ToString()`，落盘的是**对象类型名**
    /// （实测 `ModLanguage=MCM.Common.Dropdown`1[System.String]`）。于是下拉选中值
    /// **从来没被存住过**：重启回默认项——语言的"重启后又变回中文"即由此而来。
    /// 本类现在对下拉项改取 `SelectedValue`，读写都走它。
    ///
    /// **为什么自建文件（`crt_settings.txt`）而不是继续用 `settings.txt`**：
    /// 现存 `settings.txt` 是本 MOD **早期版本**遗留的残档（那时还没改取 `SelectedValue`，
    /// 里面就残留着上面那条类型名行，读进来会把下拉项打回默认），且文件名与 MCM 的落盘命名习惯撞车。
    /// 故：**它只当只读的旧值来源**（首次接管时继承一次），
    /// 本 MOD 的权威存档一律写在 `crt_settings.txt`（单一数据源，不与任何外部写者争抢）。
    /// </summary>
    public static class SettingsPersistence
    {
        private static Dictionary<string, object> _snapshot;
        private static readonly string FilePath = BuildPath("crt_settings.txt");
        private static readonly string LegacyMcMFilePath = BuildPath("settings.txt");

        private static string BuildPath(string fileName)
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(docs, "Mount and Blade II Bannerlord", "Configs", "ModSettings",
                "CalradiaRoundtable", fileName);
        }

        /// <summary>
        /// 进游戏/读档时调用：从磁盘恢复已保存的设置，覆盖 Instance 的默认值。
        /// **本 MOD 存档优先，MCM 存档仅补缺**（MCM 那份是历史遗留 + 每次启动被重写，不可信）。
        /// </summary>
        public static void Load()
        {
            var inst = RoundtableSettings.Instance;
            if (inst == null) return;

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            ReadInto(LegacyMcMFilePath, values);   // 先读 MCM 的（可能残缺）
            ReadInto(FilePath, values);            // 再读本 MOD 的（同键覆盖，故本 MOD 说了算）

            // **§6.4（2026-10-01 交叉审核）**：**旧键名迁移** —— 本项目历史上把设置项从 `UiLanguage`（int）
            // 改名为 `ModLanguage`（`Dropdown<string>`），而 `Save` 是**按属性名写盘** ⇒ 老玩家的语言选择在升级后
            // **静默回到默认**（§九 红线：改属性名 = 重置玩家已保存的值）。这里做一次**单向迁移**：
            // 旧键在、新键不在时才迁移；**按 0=中文 / 1=英文 的假设**（若不符，玩家再选一次即可，且下面会留痕）。
            if (!values.ContainsKey("ModLanguage") && values.TryGetValue("UiLanguage", out var legacyLang))
            {
                string migrated = legacyLang == "0" ? RoundtableSettings.LanguageZh
                    : legacyLang == "1" ? RoundtableSettings.LanguageEn : null;
                if (migrated != null)
                {
                    values["ModLanguage"] = migrated;
                    RoundtableDiagnostics.LogError(
                        $"[设置] 已迁移旧键 `UiLanguage={legacyLang}` → `ModLanguage={migrated}`"
                        + "（§九：改属性名会重置玩家已保存的值；本次为一次性兼容迁移，按 0=中文/1=英文 假设。"
                        + "若显示语言不对，重新选一次即可，之后按新键持久化）");
                }
            }

            foreach (var kv in values)
            {
                var prop = typeof(RoundtableSettings).GetProperty(kv.Key,
                    BindingFlags.Public | BindingFlags.Instance);
                if (prop == null || !prop.CanWrite) continue;

                // 下拉项必须特判：见类注释（Convert.ChangeType / ToString 都不适用于 Dropdown）。
                if (TrySetDropdown(prop, inst, kv.Value)) continue;

                try { prop.SetValue(inst, Convert.ChangeType(kv.Value, prop.PropertyType)); }
                catch { /* 单项类型不符则跳过，沿用默认 */ }
            }

            _snapshot = Snapshot(inst);
        }

        /// <summary>每帧调用：设置被改动后即时落盘（覆盖 MCM 自动持久化未生效的情况）。</summary>
        public static void Tick()
        {
            // **P2-17a（2026-10-01 交叉审核）**：**降频**——本方法原为"每帧"比对，而 `Snapshot(...)`
            // 是**反射遍历全部属性并新建一个字典**（每帧一次分配）。设置项是玩家在菜单里手改的，
            // 一秒内必然察觉不到差别 ⇒ 每 60 帧（≈1 秒）比对一次即可，把它从"每帧 GC 来源"里摘出去。
            if (++_tickCounter % TickIntervalFrames != 0) return;

            var inst = RoundtableSettings.Instance;
            if (inst == null) return;
            var snap = Snapshot(inst);
            if (!DictEquals(snap, _snapshot)) { Save(inst); _snapshot = snap; }
        }

        /// <summary>设置比对的降频间隔（帧）。60 帧 ≈ 1 秒（60fps）——见 `Tick()` 注释。</summary>
        private const int TickIntervalFrames = 60;
        private static int _tickCounter;

        /// <summary>当前 MOD 语言（读盘值，供启动日志与"存档是否真的存住"的排查用）。</summary>
        public static string PeekModLanguage()
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            ReadInto(FilePath, values);
            string v;
            return values.TryGetValue("ModLanguage", out v) ? v : "(未记录)";
        }

        private static void ReadInto(string path, Dictionary<string, string> values)
        {
            if (!File.Exists(path)) return;
            try
            {
                foreach (var line in File.ReadAllLines(path))
                {
                    if (string.IsNullOrWhiteSpace(line) || !line.Contains("=")) continue;
                    int eq = line.IndexOf('=');
                    values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch { /* 读失败则沿用已有值 */ }
        }

        /// <summary>
        /// 下拉项赋值。**必须特判**：`Dropdown&lt;T&gt;` 既不能 `Convert.ChangeType`（字符串转不过去），
        /// 也不能靠 `ToString()` 序列化（那是对象类型名），读写一律走 `SelectedValue`。
        /// 值不认识时（旧存档、玩家手改文件）保留默认，不抛异常。
        ///
        /// 为什么写死语言常量做校验：`Dropdown&lt;T&gt;` **不暴露选项列表**（已反射确认，
        /// 只有 `SelectedIndex` / `SelectedValue`），故只能按本 MOD 已知的选项名白名单校验；
        /// 本 MOD 目前也只有这一个下拉项。
        /// </summary>
        private static bool TrySetDropdown(PropertyInfo prop, object inst, string val)
        {
            if (prop.Name != "ModLanguage") return false;
            var dropdown = prop.GetValue(inst) as Dropdown<string>;
            if (dropdown == null) return true;   // 是语言项但不是下拉（改动过类型）→ 交给上层，勿再转换

            if (val == RoundtableSettings.LanguageZh || val == RoundtableSettings.LanguageEn)
                dropdown.SelectedValue = val;
            return true;
        }

        private static void Save(RoundtableSettings inst)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var lines = new List<string>();
                foreach (var prop in typeof(RoundtableSettings).GetProperties(
                    BindingFlags.Public | BindingFlags.Instance))
                {
                    if (!prop.CanRead) continue;
                    lines.Add($"{prop.Name}={Normalize(prop.GetValue(inst))}");
                }
                // **P2-17b（2026-10-01 交叉审核）**：**原子替换** —— 原先直接 `WriteAllLines(FilePath)`，
                // 写一半被强杀（崩溃／杀进程／断电）就留下**截断的设置文件**：`ReadInto` 只读到前几项，
                // 其余**静默回默认值**（玩家看到的是"我的设置自己变回去了"，且无从解释）。
                // 先写 `.tmp` 再整体替换：`File.Replace` 要求目标已存在，首次落盘没有目标 ⇒ 退化为 `Move`
                // （`Move`/`Replace` 都是同卷原子操作）。
                string tmp = FilePath + ".tmp";
                File.WriteAllLines(tmp, lines);
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
            }
            catch { /* 写失败静默，下帧重试 */ }
        }

        /// <summary>
        /// 把属性值规整成"可比、可写"的标量。
        ///
        /// 下拉项**必须**取 `SelectedValue`，否则：
        /// ① 存盘写成类型名（值丢失）；② 快照比较恒等于同一个对象、永远判为"未变化"
        /// → 玩家改语言不会触发落盘。两者都是同一个原因，一处修正即可。
        /// </summary>
        private static object Normalize(object value)
        {
            var dropdown = value as Dropdown<string>;
            return dropdown != null ? (object)dropdown.SelectedValue : value;
        }

        private static Dictionary<string, object> Snapshot(RoundtableSettings inst)
        {
            var d = new Dictionary<string, object>();
            foreach (var p in typeof(RoundtableSettings).GetProperties(
                BindingFlags.Public | BindingFlags.Instance))
                if (p.CanRead) d[p.Name] = Normalize(p.GetValue(inst));
            return d;
        }

        private static bool DictEquals(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            if (a == null || b == null) return a == b;
            if (a.Count != b.Count) return false;
            foreach (var kv in a)
                if (!b.TryGetValue(kv.Key, out var vb) || !Equals(kv.Value, vb)) return false;
            return true;
        }
    }
}
