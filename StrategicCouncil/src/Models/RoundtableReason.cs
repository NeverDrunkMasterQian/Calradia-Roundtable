namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 圆桌会议的召开原因。
    ///
    /// 圆桌会议不再按"定期会期"召开，而由战况变化驱动，故必须区分本次是为何而开：
    /// 不同原因决定界面文案、是否弹窗、是否播报，以及决议的目标候选范围。
    /// </summary>
    public enum RoundtableReason
    {
        /// <summary>新开战线：我国宣战他国，或被他国宣战。最主要的触发场景。</summary>
        WarOpened = 0,

        /// <summary>原决议所指的目标已停战（战线结束），决议落空，需重定方针。</summary>
        TargetLost = 1,

        /// <summary>和平期兜底：长期无战事也要定期议事，否则 MOD 在和平期彻底静默。
        /// 此类会议绝不自动宣战——宣战与否始终是玩家与原生外交的权责。</summary>
        Peacetime = 2,

        /// <summary>读档 / 开局首帧的静默补齐：只重算战略状态，不弹窗、不播报。</summary>
        Reload = 3,

        /// <summary>大远征已达三年上限的强制复核：原设计大远征"永不停止宣战"，
        /// 但当目标唯一、可选国极少且目标迟迟打不死时，既不会触发 TargetLost（仍在交战）、
        /// 也无新战线触发重议，王国会被永久钉死在战争状态。三年一到即强制重开圆桌会议重新定夺，
        /// 让玩家/AI 重新决定"这一仗打到什么程度"——是定期复核，而非强制停战。</summary>
        GreatExpeditionExpired = 4,

        /// <summary>御前会议：玩家主动召集（与本国领主交谈时触发），重新议事、随时改换战略。
        /// 复用圆桌会议全套 UI，仅会议名与召集文案不同。</summary>
        Manual = 5,
    }
}
