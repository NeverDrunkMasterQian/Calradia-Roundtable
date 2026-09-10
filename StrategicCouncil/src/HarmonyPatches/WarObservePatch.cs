using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// 即时宣战/议和事件观测已改为在 RoundtableObserver 每日快照里做战事状态 diff（见 RoundtableObserver.cs），
    /// 因为 Kingdom.DeclareWar / Kingdom.MakePeace 是 IFaction 的显式接口实现，Harmony 在 Kingdom 上按名字
    /// 找不到对应方法（会报 "Patching exception in method null"）。此处不再挂载任何 Harmony Patch，留空避免噪音。
    /// </summary>
    internal static class WarObservePatch
    {
    }
}
