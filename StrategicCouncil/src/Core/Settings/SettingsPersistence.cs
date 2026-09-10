using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CalradiaRoundtable.Core.Settings;

namespace CalradiaRoundtable.Core.Settings
{
    /// <summary>
    /// 设置持久化接管：MCM 对本 MOD 的 GlobalSettings 自动写盘未生效
    /// （见 Documents\Mount and Blade II Bannerlord\Configs\ModSettings 下只有 ButterLib，没有 CalradiaRoundtable），
    /// 故本类手动把用户在 MCM 菜单调好的选项写入磁盘，并在进游戏/读档时恢复。
    /// 文件位置与 MCM 配置同级：Configs\ModSettings\CalradiaRoundtable\settings.txt。
    /// 注：RoundtableSettings 仍由 MCM 托管（UI 不变），本类只负责读写盘，不替代 MCM。
    /// </summary>
    public static class SettingsPersistence
    {
        private static Dictionary<string, object> _snapshot;
        private static readonly string FilePath = BuildPath();

        private static string BuildPath()
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(docs, "Mount and Blade II Bannerlord", "Configs", "ModSettings",
                "CalradiaRoundtable", "settings.txt");
        }

        /// <summary>进游戏/读档时调用：从磁盘恢复已保存的设置，覆盖 Instance 的默认值。</summary>
        public static void Load()
        {
            var inst = RoundtableSettings.Instance;
            if (inst == null) return;
            if (File.Exists(FilePath))
            {
                try
                {
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        if (string.IsNullOrWhiteSpace(line) || !line.Contains("=")) continue;
                        int eq = line.IndexOf('=');
                        string key = line.Substring(0, eq).Trim();
                        string val = line.Substring(eq + 1).Trim();
                        var prop = typeof(RoundtableSettings).GetProperty(key,
                            BindingFlags.Public | BindingFlags.Instance);
                        if (prop != null && prop.CanWrite)
                        {
                            try { prop.SetValue(inst, Convert.ChangeType(val, prop.PropertyType)); }
                            catch { /* 单项类型不符则跳过，沿用默认 */ }
                        }
                    }
                }
                catch { /* 读失败则沿用默认值 */ }
            }
            _snapshot = Snapshot(inst);
        }

        /// <summary>每帧调用：设置被改动后即时落盘（覆盖 MCM 自动持久化未生效的情况）。</summary>
        public static void Tick()
        {
            var inst = RoundtableSettings.Instance;
            if (inst == null) return;
            var snap = Snapshot(inst);
            if (!DictEquals(snap, _snapshot)) { Save(inst); _snapshot = snap; }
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
                    lines.Add($"{prop.Name}={prop.GetValue(inst) ?? ""}");
                }
                File.WriteAllLines(FilePath, lines);
            }
            catch { /* 写失败静默，下帧重试 */ }
        }

        private static Dictionary<string, object> Snapshot(RoundtableSettings inst)
        {
            var d = new Dictionary<string, object>();
            foreach (var p in typeof(RoundtableSettings).GetProperties(
                BindingFlags.Public | BindingFlags.Instance))
                if (p.CanRead) d[p.Name] = p.GetValue(inst);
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
