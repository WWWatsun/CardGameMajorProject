namespace Game.Core.Cards
{
    public enum CardType
    {
        Attack,      // Gây sát thương
        Skill,       // Phòng thủ, hồi phục, tiện ích
        Power,       // Buff dài hạn hoặc bùa chú
        Status,      // Thẻ bất lợi/thẻ rác sinh ra trong trận
        Summon       // Triệu hồi vật thể, đệ, hoặc bẫy
    }

    public enum CardRarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary
    }

    public enum ElementType
    {
        Neutral,
        Fire,
        Water,
        Earth,
        Wind,
        Light,
        Dark
    }

    public enum TargetType
    {
        Self,               // Bản thân người dùng
        SingleEnemy,        // 1 kẻ địch chỉ định
        AllEnemies,         // Toàn bộ kẻ địch trong tầm
        SingleAlly,         // 1 đồng đội chỉ định
        AllAllies,          // Toàn bộ đồng đội
        LowestHpAlly,       // Đồng đội có tỉ lệ máu thấp nhất
        GroundArea,         // Vị trí định hướng trên sàn (AoE Circle / Skillshot)
        DirectionalLine,    // Tia định hướng thẳng (Line / Beam)
        RandomEnemy         // Kẻ địch ngẫu nhiên
    }

    public enum AIIntentTag
    {
        DirectDamage,       // Gây sát thương mục tiêu
        EmergencyHeal,      // Cứu máu khẩn cấp
        SustainHeal,        // Hồi phục duy trì
        CrowdControl,       // Khống chế (Stun, Slow, Hypnosis)
        DefensiveBuff,      // Phòng thủ, khiên, phản đòn
        OffensiveBuff,      // Tăng công, tăng tốc độ
        Cleanse,            // Hóa giải hiệu ứng xấu
        SummonUnit,         // Triệu hồi hỗ trợ
        BreakGaugeBuild     // Tích điểm Break/Weakness lên Boss
    }

    public enum StatusEffectType
    {
        None,
        Stun,               // Choáng - không thể hành động
        Slow,               // Làm chậm tốc độ di chuyển / tốc độ cast
        Taunt,              // Khiêu khích kẻ địch tấn công bản thân
        Hypnosis,           // Thôi miên / Mê hoặc
        Reflect,            // Phản hồi sát thương nhận vào
        BreakWeakness,      // Điểm tích lũy phá vỡ thế trận của Boss
        Burn,               // Sát thương duy trì hệ Hỏa (DOT)
        Bleed,              // Chảy máu duy trì (DOT)
        Poison,             // Trúng độc duy trì (DOT) & giảm sát thương
        Weakness,           // Giảm sát thương gây ra
        Silence,            // Câm lặng / Tước vũ khí, không thể cast skill
        Shield,             // Khiên chắn hấp thụ sát thương
        Immunity,           // Miễn nhiễm khống chế (Crowd Control Immunity)
        AttackBuff,         // Tăng sát thương gây ra
        DefenseBuff,        // Giảm sát thương nhận vào
        SpeedBuff,          // Tăng tốc độ di chuyển
        CooldownSpeedBuff   // Tăng tốc độ hồi thời gian chờ (Initial Cooldown) của thẻ bài
    }

    public enum StatusStackType
    {
        OverwriteDuration,  // Làm mới thời gian tồn tại
        AddDuration,        // Cộng dồn thời gian
        StackIntensity,     // Cộng dồn số tầng / độ mạnh (tối đa maxStacks)
        Independent         // Tính thời gian độc lập cho mỗi lần áp dụng
    }

    public enum PassiveTrigger
    {
        OnCombatStart,          // Khi bắt đầu trận chiến
        OnCardPlayed,           // Mỗi khi thi triển một thẻ bất kỳ
        OnDamageDealt,          // Khi gây sát thương
        OnDamageTaken,          // Khi nhận sát thương
        OnHealthBelowThreshold, // Khi máu tụt xuống dưới ngưỡng nhất định (vd: 30%)
        OnKillEntity,           // Khi hạ gục mục tiêu
        OnTimerTick             // Định kỳ mỗi X giây
    }
}
