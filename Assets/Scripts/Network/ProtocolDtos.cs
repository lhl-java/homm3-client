using System;

namespace Homm3.Network
{
    // All DTOs strictly use flat arrays so Unity JsonUtility serializes/deserializes with zero reflection failure.

    [Serializable]
    public sealed class LoginRequestDto
    {
        public string channel;
        public string platform;
        public string code;
        public string display_name;
    }

    [Serializable]
    public sealed class PlatformPolicyDto
    {
        public string platform;
        public bool hide_real_money_iap;
        public bool hide_friend_gifting;
        public bool rewarded_video_allowed;
        public int weekly_rewarded_video_cap;
        public bool allow_buyout_dlc;
    }

    [Serializable]
    public sealed class LoginResponseDto
    {
        public bool ok;
        public string session_token;
        public string player_id;
        public string display_name;
        public string platform;
        public PlatformPolicyDto policy;
        public string[] owned_skus;
    }

    [Serializable]
    public sealed class SkuDto
    {
        public string id;
        public string name;
        public string tier;
        public string category;
        public long price_fen;
        public int combat_bonus;
        public bool is_gacha;
        public bool supports_trial;
        public bool giftable;
        public bool host_share_dlc;
        public string art_asset;
    }

    [Serializable]
    public sealed class CatalogResponseDto
    {
        public bool ok;
        public string platform;
        public PlatformPolicyDto policy;
        public int combat_bonus_guard;
        public SkuDto[] items;
    }

    [Serializable]
    public sealed class BundleQuoteDto
    {
        public string bundle_id;
        public string player_id;
        public string[] owned_items;
        public string[] missing_items;
        public long original_fen;
        public long discounted_fen;
        public int discount_rate_pct;
        public long expires_at_unix;
        public string quote_token;
    }

    [Serializable]
    public sealed class BundleQuoteResponseDto
    {
        public bool ok;
        public BundleQuoteDto quote;
    }

    [Serializable]
    public sealed class PveTemplateCreateDto
    {
        public string name;
        public string personality;
        public float hp_mult;
        public float speed_mult;
        public float spawn_rate_mult;
        public float feint_freq;
        public bool enable_llm;
        public bool enable_easter;
    }

    [Serializable]
    public sealed class PveTemplateDto
    {
        public string code;
        public string name;
        public string personality;
        public float hp_mult;
        public float speed_mult;
        public float spawn_rate_mult;
        public float feint_freq;
        public bool enable_llm;
        public bool enable_easter;
        public float reward_cap_mult;
    }

    [Serializable]
    public sealed class PveTemplateResponseDto
    {
        public bool ok;
        public PveTemplateDto template;
    }

    [Serializable]
    public sealed class RoomRecordDto
    {
        public string room_id;
        public string host_player_id;
        public string mode;
        public string template_code;
        public string[] host_dlc_ids;
        public string[] member_ids;
    }

    [Serializable]
    public sealed class CreateRoomResponseDto
    {
        public bool ok;
        public RoomRecordDto room;
        public string battle_ws_url;
        public string battle_ticket;
    }

    [Serializable]
    public sealed class HexUnitDto
    {
        public string unit_id;
        public string owner_id;
        public int team;
        public string name;
        public string faction;
        public int tier;
        public string element;
        public bool is_ranged;
        public int q;
        public int r;
        public int hp;
        public int max_hp;
        public int attack;
        public int defense;
        public bool alive;
        public string cosmetic_skin;
    }

    [Serializable]
    public sealed class MacroDirectiveDto
    {
        public string directive;
        public string focus_target_id;
        public string boss_bark;
        public string source;
        public string model;
    }

    [Serializable]
    public sealed class BattleEventDto
    {
        public string type;
        public string actor_id;
        public string target;
        public int value;
        public string detail;
    }

    [Serializable]
    public sealed class RoomSnapshotDto
    {
        public string room_id;
        public string match_id;
        public string mode;
        public string template_code;
        public int round;
        public string phase;
        public int fever_streak;
        public int fever_rounds_left;
        public int match_gold;
        public HexUnitDto[] units;
        public MacroDirectiveDto macro_directive;
        public BattleEventDto[] recent_events;
    }

    [Serializable]
    public sealed class BattleMessageEnvelopeDto
    {
        public string type;
        public bool reconnected;
        public string player_id;
        public string message;
        public RoomSnapshotDto snapshot;
        public MacroDirectiveDto directive;
    }

    [Serializable]
    public sealed class BattleActionDto
    {
        public string type;
        public string unit_id;
        public string target_id;
        public int q;
        public int r;
        public string skill_id;
        public string item_id;
    }
}
