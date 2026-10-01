using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 圆桌会议过场通知：复用游戏本体"建国议事"围桌场景（scn_kingdom_made），
    /// 自定义圆桌会议专用文案，并复刻原生旗帜布设以避免模型错位。
    ///
    /// 与继承 KingdomCreatedSceneNotificationItem 的方案（仅改文字）相比，本类保留
    /// "君主居中 + 影响力前 4 家族族长围桌"的聚焦观感（用户偏好），同时修复旗子错位：
    /// 反编译确认原生 GetBanners 固定返回 2 面 NewKingdom.Banner，对应场景 2 个旗座插槽；
    /// 早期版本只返回 1 面导致第 2 旗座空缺、旗帜模型错位，现已对齐为 2 面。
    /// </summary>
    public class RoundtableSceneNotificationItem : SceneNotificationData
    {
        private readonly Kingdom _kingdom;

        /// <summary>构造：传入召开圆桌会议的王国，生成围桌角色与圆桌会议文案。</summary>
        public RoundtableSceneNotificationItem(Kingdom kingdom)
        {
            _kingdom = kingdom;

            // 场景 ID：复用建国围桌场景
            _sceneId = "scn_kingdom_made";

            // 标题："南帝国开启1088年春季5日的战略圆桌会议"
            var now = CampaignTime.Now;
            _titleText = new TextObject(CalradiaRoundtable.Core.Localizer.Get("scene_rt_title"))
                .SetTextVariable("KINGDOM", kingdom.Name)
                .SetTextVariable("YEAR", now.GetYear)
                .SetTextVariable("SEASON", GetSeasonCn(now))
                .SetTextVariable("DAY", now.GetDayOfSeason);

            // 确认按钮文字
            _affirmativeText = new TextObject(CalradiaRoundtable.Core.Localizer.Get("scene_rt_continue"));
        }

        #region SceneNotificationData 属性（覆盖基类只读属性）

        private string _sceneId;
        private TextObject _titleText;
        private TextObject _affirmativeText;

        public override string SceneID => _sceneId;
        public override TextObject TitleText => _titleText;
        public override TextObject AffirmativeText => _affirmativeText;

        #endregion

        #region 场景数据

        /// <summary>
        /// 返回围桌场景两面王国主旗。反编译确认原生 KingdomCreatedSceneNotificationItem
        /// 的 GetBanners 固定返回 2 面 NewKingdom.Banner，而场景 scn_kingdom_made 恰有 2 个
        /// 旗座插槽；之前只返回 1 面导致第 2 旗座空缺、旗帜模型错位，现已对齐为 2 面。
        /// </summary>
        public override Banner[] GetBanners()
        {
            try { return new[] { _kingdom.Banner, _kingdom.Banner }; }
            catch { return Array.Empty<Banner>(); }
        }

        /// <summary>
        /// 君主居中 + 影响力前 4 的家族族长围桌（圆桌会议聚焦观感）。
        /// 保留战斗装备全套帅气外观（甲胄/披风/武器），仅剔除 Banner 类物品以去背旗，
        /// 避免围桌场景无人举旗导致旗帜模型悬空穿模。
        /// </summary>
        public override SceneNotificationCharacter[] GetSceneNotificationCharacters()
        {
            try
            {
                var characters = new List<SceneNotificationCharacter>();

                // 统治者/君主居中
                if (_kingdom.Leader != null)
                    characters.Add(CreateBattleCharacterWithoutBanner(_kingdom.Leader));

                // 取影响力前 4 的家族族长参与围桌
                var topClans = _kingdom.Clans
                    .Where(c => c != _kingdom.RulingClan && c.Leader != null)
                    .OrderByDescending(c => c.Influence)
                    .Take(4);
                foreach (var clan in topClans)
                {
                    characters.Add(CreateBattleCharacterWithoutBanner(clan.Leader));
                }

                try { CalradiaRoundtable.Core.RoundtableDiagnostics.Log($"[圆桌会议] 围桌角色生成完毕，共 {characters.Count} 人（0 人即表示角色生成失败）"); }
                catch { /* 日志失败不影响 */ }

                return characters.ToArray();
            }
            catch (Exception ex)
            {
                // 记录异常而非静默返回空数组——此前静默 catch 掩盖了槽位越界，导致"人物全没了"却无从排查
                try { CalradiaRoundtable.Core.RoundtableDiagnostics.LogError($"[圆桌会议] 生成围桌角色失败: {ex.GetType().Name}: {ex.Message}"); }
                catch { /* 日志失败也不影响 */ }
                return Array.Empty<SceneNotificationCharacter>();
            }
        }

        /// <summary>
        /// 为单个 Hero 创建围桌角色：克隆战斗装备，保留甲胄/披风/武器全套帅气外观，
        /// 仅清除 ItemType == Banner 的旗帜物品（引擎据此在背部挂王国战旗，围桌无人举旗故悬空穿模）。
        ///
        /// 重要教训（曾导致"人物全没了"）：不可用 foreach(Enum.GetValues(typeof(EquipmentIndex))) 遍历，
        /// 该枚举混入哨兵值 NumEquipmentSetSlots=12（数组长度而非槽位）与 None=-1，
        /// 访问索引 12 或 -1 会越界抛异常，被外层 catch 吞掉后返回空角色数组。
        /// 故此处改用整数下标循环 0 .. NumEquipmentSetSlots-1，只触碰真实槽位。
        /// </summary>
        private static SceneNotificationCharacter CreateBattleCharacterWithoutBanner(Hero hero)
        {
            var battleEquipment = hero.BattleEquipment.Clone(false);
            int slotCount = (int)EquipmentIndex.NumEquipmentSetSlots;   // 12：真实槽位数
            for (int i = 0; i < slotCount; i++)
            {
                try
                {
                    var element = battleEquipment[i];                    // Int32 索引器，0..11 均合法
                    if (element.Item != null && element.Item.ItemType == ItemObject.ItemTypeEnum.Banner)
                        battleEquipment[i] = default(EquipmentElement);  // 仅去旗，甲胄/披风/武器保留
                }
                catch { /* 单槽异常不影响其余槽位，避免整个角色生成失败 */ }
            }
            return new SceneNotificationCharacter(
                hero.CharacterObject,
                battleEquipment,
                default(BodyProperties),
                false,  // useCivilianEquipment = false：保留战斗装备
                0,      // customColor1
                0,      // customColor2
                false   // useHorse：围桌不骑马
            );
        }

        #endregion

        #region 辅助方法

        /// <summary>将 CampaignTime 季节转为中文季节名。</summary>
        private static string GetSeasonCn(CampaignTime time)
        {
            // 骑砍2 Seasons 枚举：Spring / Summer / Autumn / Winter
            switch (time.GetSeasonOfYear)
            {
                case CampaignTime.Seasons.Spring: return CalradiaRoundtable.Core.Localizer.Get("season_spring");
                case CampaignTime.Seasons.Summer: return CalradiaRoundtable.Core.Localizer.Get("season_summer");
                case CampaignTime.Seasons.Autumn: return CalradiaRoundtable.Core.Localizer.Get("season_autumn");
                case CampaignTime.Seasons.Winter: return CalradiaRoundtable.Core.Localizer.Get("season_winter");
                default: return CalradiaRoundtable.Core.Localizer.Get("season_spring");
            }
        }

        #endregion
    }
}
