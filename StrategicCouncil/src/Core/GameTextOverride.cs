using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using TaleWorlds.Localization;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 让 **MCM 面板文案也听 MOD 自己的语言旋钮**（2026-09-13 定案）：
    /// 把本 MOD 的 `crt_*` 游戏本地化键，在运行时**覆盖成旋钮选中语言**的文案。
    ///
    /// <para>**为什么需要它**：MCM 的设置名 / 提示 / 分组名只能写成编译期常量
    /// `[SettingProperty*("{=键}中文兜底")]`，`{=键}` 由**游戏本地化系统**按**游戏语言**解析
    /// —— 于是出现"MOD 旋钮切英文、自绘界面英文、MCM 面板还是中文"的割裂。</para>
    ///
    /// <para>**为什么不能正常注册文本**：`LocalizedTextManager` 的公开面只有
    /// `GetTranslatedText` / `AddLocalizationXml`(按当前游戏语言加载) / `ChangeLanguage`(整体换游戏语言)，
    /// **没有**任何"运行时补一条指定语言的字符串"的公开 API（已反射确认）。</para>
    ///
    /// <para>**做法**：`LocalizedTextManager` 里有一张静态表
    /// `_gameTextDictionary : Dictionary&lt;string,string&gt;`，`{=键}` 的解析最终就查它。
    /// 本类反射取到该表，把 `crt_*` 键按旋钮语言**写进去**。只覆盖本 MOD 自己的键
    /// （键名一律 `crt_` 前缀），游戏原生文案与其它 MOD **一个都不碰**。</para>
    ///
    /// <para>**生效时机（反编译实证）**：MCM **每次打开设置面板都会重新解析**这些文案，无需重启——
    /// 打开面板即 `new ModOptionsGauntletScreen` → `new ModOptionsVM` → `new SettingsVM`
    /// → `SettingsVM.RefreshValues()` 把标题取一遍（`DisplayName = SettingsInstance.DisplayName`，
    /// 正是本 MOD 触发 <see cref="Sync"/> 的钩子），紧接着逐级刷新分组 / 条目：
    /// `SettingsPropertyVM.RefreshValues` 跑 `new TextObject(DisplayName).ToString()`，
    /// `SettingsPropertyGroupDefinition.GroupName` 走 `LocalizationUtils.Localize(raw)`
    /// （该方法**每次都 new TextObject**，无缓存）。故只要"刷新那一刻"字典里是英文即可。</para>
    ///
    /// <para>**最大陷阱（曾致"切英文仍是中文"）**：游戏调用
    /// `LocalizedTextManager.ChangeLanguage` 时会 `Clear()` 整张 `_gameTextDictionary`，
    /// 我们写进去的值**会被清空**。所以本类**绝不能"写过一次就不再写"**——那会让清空后再无补救，
    /// 面板永久停在游戏语言。正确做法见 <see cref="Sync"/>：每次调用都校验"哨兵值是否还在"，
    /// 被清空就立刻整体重写。</para>
    ///
    /// <para>**兜底**：反射拿不到表（游戏版本变化 / 字段改名）时 **静默降级**为原行为
    /// （面板跟随游戏语言），绝不抛异常影响游戏启动，也不影响 MOD 自绘输出。</para>
    /// </summary>
    internal static class GameTextOverride
    {
        /// <summary>游戏本地化表字段名；改名即视为不支持，走静默降级。</summary>
        private const string GameTextDictionaryField = "_gameTextDictionary";

        /// <summary>本 MOD 的键前缀：只有这个前缀的键会被覆盖，确保不误伤他人文案。</summary>
        private const string KeyPrefix = "crt_";

        /// <summary>模块内文案表相对路径（各语言一份，与 MCM 面板实际引用的键一一对应）。</summary>
        private static readonly string ZhTableFile = Path.Combine("ModuleData", "Languages", "CNs", "crt_strings.xml");
        private static readonly string EnTableFile = Path.Combine("ModuleData", "Languages", "EN", "crt_strings.xml");

        private static Dictionary<string, string> _zhTable;
        private static Dictionary<string, string> _enTable;
        private static FieldInfo _dictField;
        private static bool _unsupported;     // 反射不可用 → 永久降级（不再重试）
        /// <summary>**P2-18**：写入失败计数（**只用于节流日志**，不再作为"永久降级"的判据）。</summary>
        private static int _failCount;
        private static bool _installed;       // 已成功写入过
        private static bool _installedEnglish;
        private static bool _hasSentinel;     // 是否已记录哨兵（用于探测字典有没有被 ChangeLanguage 清空）
        private static string _sentinelKey;
        private static string _sentinelValue;

        /// <summary>
        /// 按当前 MOD 语言同步游戏本地化表。**可在热路径调用**：
        /// 语言未变、且上次写入的值仍在表里时，只多做一次字典取值即返回。
        ///
        /// 调用点：① 模块初始化（保证首次打开面板就对）；② <see cref="Localizer.IsEnglish"/> 每次取值；
        /// ③ MCM 面板标题求值（每次开面板都会走到，见类注释的时序说明）。
        ///
        /// **不设"写过就跳过"**：`LocalizedTextManager.ChangeLanguage` 会清空整张表，
        /// 若按语言直接返回，值被清掉后就再也没人补，面板会永久停在游戏语言。
        /// 故热路径返回前必须先确认哨兵值仍在（<see cref="SentinelStillApplied"/>）。
        /// </summary>
        /// <param name="english">当前 MOD 语言是否为英文（由调用方传入，避免与本类互相递归）。</param>
        public static void Sync(bool english)
        {
            if (_unsupported) return;

            // 热路径：语言没变、且我们写进去的值仍未被清空 → 直接返回。
            if (_installed && _installedEnglish == english && SentinelStillApplied()) return;

            try
            {
                var table = english ? EnsureEnTable() : EnsureZhTable();
                if (table == null || table.Count == 0) return;   // 文件尚未就绪：不置位，留待下次重试

                var target = ResolveGameTextDictionary();
                if (target == null)
                {
                    // **P2-18（2026-10-01 交叉审核）**：**只有"字段/类型不存在"才永久闩锁**（真·不支持），
                    // 但**必须留痕**——否则"MCM 面板为何不跟随 MOD 语言"永远查不出来（原先一条日志都没有）。
                    _unsupported = true;
                    RoundtableDiagnostics.LogError(
                        "[本地化覆盖] 未找到游戏文本字典（本局不再尝试：MCM 面板将跟随游戏语言）。"
                        + "若游戏版本变动导致字段改名，按 §七 的反射线索复核。");
                    return;
                }


                foreach (var pair in table)
                {
                    if (!pair.Key.StartsWith(KeyPrefix, StringComparison.Ordinal)) continue;
                    target[pair.Key] = pair.Value;
                }

                RememberSentinel(table);
                _installed = true;
                _installedEnglish = english;
            }
            catch (System.Exception ex)
            {
                // 本地化表覆盖失败绝不能影响游戏启动 / MOD 其它功能。
                // **P2-18（2026-10-01 交叉审核）**：**一次瞬时失败 ＝ 本局永久降级**是错的 ——
                // 原先 `catch { _unsupported = true; }` 把**任何**异常都变成**终局闩锁**：一旦与游戏
                // `LoadLanguage()` 的 `Clear()` 撞车（或表正在重建），§七 明令的"每次校验哨兵、
                // 被清空就整体重写"就**永久失效**，且**日志无痕**（与"切英文仍是中文"那条老教训同源）。
                // 现改为：**不置 `_unsupported`**（下帧自然重试），失败**节流留痕**（首次 ＋ 之后每 600 次一条，
                // 免得真撞上长期失败时刷屏）。注意：`target == null`（字段不存在）那支**仍然永久闩锁**——见上。
                _failCount++;
                if (_failCount == 1 || _failCount % 600 == 0)
                    RoundtableDiagnostics.LogError(
                        $"[本地化覆盖] 本次写入失败（第 {_failCount} 次，将继续重试）："
                        + $"{ex.GetType().Name}: {ex.Message}");
            }

        }

        /// <summary>
        /// 取表里任意一个 `crt_*` 键值对作"哨兵"，供下次判定我们写入的值是否还在
        /// （被 <c>ChangeLanguage</c> 清空则不在）。只需一个，无需记录全表，保持热路径轻量。
        /// </summary>
        private static void RememberSentinel(Dictionary<string, string> table)
        {
            _hasSentinel = false;
            foreach (var pair in table)
            {
                if (!pair.Key.StartsWith(KeyPrefix, StringComparison.Ordinal)) continue;
                _sentinelKey = pair.Key;
                _sentinelValue = pair.Value;
                _hasSentinel = true;
                return;
            }
        }

        /// <summary>
        /// 哨兵值当前是否仍在游戏本地化表里、且与我们写入的一致。
        /// 表被 <c>ChangeLanguage</c> 清空、或该键被别的写者改掉，都返回 false → 触发整体重写。
        /// </summary>
        private static bool SentinelStillApplied()
        {
            if (!_hasSentinel) return false;
            var target = ResolveGameTextDictionary();
            if (target == null) return false;
            string current;
            return target.TryGetValue(_sentinelKey, out current)
                && string.Equals(current, _sentinelValue, StringComparison.Ordinal);
        }

        /// <summary>取游戏本地化表（静态字段，取一次后缓存）。取不到返回 null。</summary>
        private static Dictionary<string, string> ResolveGameTextDictionary()
        {
            if (_dictField == null)
            {
                var managerType = typeof(TextObject).Assembly
                    .GetType("TaleWorlds.Localization.LocalizedTextManager");
                if (managerType == null) return null;
                _dictField = managerType.GetField(GameTextDictionaryField,
                    BindingFlags.NonPublic | BindingFlags.Static);
                if (_dictField == null) return null;
            }

            return _dictField.GetValue(null) as Dictionary<string, string>;
        }

        private static Dictionary<string, string> EnsureZhTable()
        {
            if (_zhTable == null) _zhTable = LoadTable(ZhTableFile);
            return _zhTable;
        }

        private static Dictionary<string, string> EnsureEnTable()
        {
            if (_enTable == null) _enTable = LoadTable(EnTableFile);
            return _enTable;
        }

        /// <summary>
        /// 读取模块内的语言表。**与游戏加载的是同一批文件**（`ModuleData/Languages/.../crt_strings.xml`），
        /// 故不存在"代码里一份、游戏语言包里一份"的双份文案——单一数据源仍是那两个 XML。
        /// </summary>
        private static Dictionary<string, string> LoadTable(string relativePath)
        {
            try
            {
                var moduleRoot = FindModuleRoot();
                if (moduleRoot == null) return null;

                var file = Path.Combine(moduleRoot, relativePath);
                if (!File.Exists(file)) return null;

                var doc = new XmlDocument();
                doc.Load(file);
                var nodes = doc.DocumentElement?.SelectNodes("strings/string");
                if (nodes == null) return null;

                var table = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (XmlNode node in nodes)
                {
                    var id = node.Attributes?["id"]?.Value;
                    if (string.IsNullOrEmpty(id)) continue;
                    table[id] = node.Attributes?["text"]?.Value ?? "";
                }
                return table;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 自定位模块根目录：从本程序集所在目录（`…/Modules/&lt;模块&gt;/bin/Win64_Shipping_Client`）
        /// 逐级上溯，找到含 `ModuleData` 的那一级。这样**不必硬编码模块名**
        /// （仓库名 / 部署名 / 创意工坊目录各不相同，写死必错）。
        /// </summary>
        private static string FindModuleRoot()
        {
            var dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            for (var i = 0; i < 5 && !string.IsNullOrEmpty(dir); i++)
            {
                if (Directory.Exists(Path.Combine(dir, "ModuleData"))) return dir;
                dir = Path.GetDirectoryName(dir);
            }
            return null;
        }
    }
}
