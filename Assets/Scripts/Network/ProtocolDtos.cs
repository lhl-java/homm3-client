using System;

namespace Homm3.Network
{
    // All DTOs strictly use flat arrays so Unity JsonUtility serializes/deserializes cleanly under High stripping.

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
    public sealed class OrderRecordDto
    {
        public string order_id;
        public string sku_id;
        public long amount_fen;
        public string status;
        public string gift_recipient_id;
    }

    [Serializable]
    public sealed class CreateOrderResponseDto
    {
        public bool ok;
        public OrderRecordDto order;
    }

    [Serializable]
    public sealed class CreateOrderRequestDto
    {
        public string sku_id;
        public string idempotency_key;
        public BundleQuoteDto bundle_quote;
    }

    [Serializable]
    public sealed class GiftSendRequestDto
    {
        public string sku_id;
        public string recipient_id;
        public string idempotency_key;
    }

    [Serializable]
    public sealed class PaymentWebhookDto
    {
        public string order_id;
        public string external_tx_id;
        public long amount_fen;
        public string nonce;
    }

    [Serializable]
    public sealed class TravelogueVolumeDto
    {
        public string volume_id;
        public bool unlocked_paid;
        public long xp;
        public int level;
        public int[] claimed_levels;
        public bool never_expires;
    }

    [Serializable]
    public sealed class TravelogueStateResponseDto
    {
        public bool ok;
        public TravelogueVolumeDto[] volumes;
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
    public sealed class BattleRoomSummaryDto
    {
        public string room_id;
        public string mode;
        public string template_code;
        public int round;
        public string phase;
        public int player_count;
    }

    [Serializable]
    public sealed class BattleRoomListResponseDto
    {
        public bool ok;
        public BattleRoomSummaryDto[] rooms;
    }

    [Serializable]
    public sealed class OverworldNodeDto
    {
        public string node_id;
        public string name;
        public string kind;
        public int x;
        public int y;
        public int owner_team;
        public bool cleared;
        public int gold_income;
    }

    [Serializable]
    public sealed class OverworldHeroDto
    {
        public string player_id;
        public string display_name;
        public int team;
        public string faction;
        public string node_id;
        public int x;
        public int y;
        public int mana;
        public int max_mana;
        public int hero_level;
        public int hero_xp;
        public bool pending_level_up;
        public string cosmetic_skin;
    }

    [Serializable]
    public sealed class Vec2Dto
    {
        public float x;
        public float y;
    }

    [Serializable]
    public sealed class HazardZoneDto
    {
        public string id;
        public Vec2Dto center;
        public float radius;
    }

    [Serializable]
    public sealed class LevelChoiceDto
    {
        public string skill_id;
        public string name;
        public string branch;
        public string desc;
    }

    [Serializable]
    public sealed class CurioItemDto
    {
        public string item_id;
        public string name;
        public int cost;
        public string effect;
    }

    [Serializable]
    public sealed class TownBuildingDto
    {
        public string building_id;
        public string name;
        public int cost;
        public string effect;
        public bool built;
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
        public string sprite_key;
        public bool is_ranged;
        public int move_range;
        public int attack_range;
        public int stack_count;
        public int hp_per_unit;
        public int q;
        public int r;
        public int hp;
        public int max_hp;
        public int attack;
        public int defense;
        public float crit_rate;
        public bool alive;
        public bool has_moved;
        public bool has_acted;
        public bool defending;
        public bool waiting;
        public long exposed_until_ms;
        public string last_element_hit;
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
        public bool crit;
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
        public int encounter_stage;
        public int winner_team;
        public int player_count;
        public string[] ready_players;
        public long turn_deadline_ms;
        public string last_emote;
        public int fever_streak;
        public int fever_rounds_left;
        public int fever_triggers;
        public int match_gold;
        public int gold_per_round;
        public string[] host_dlc_ids;
        public TownBuildingDto[] town_buildings;
        public string[] artifacts;
        public OverworldNodeDto[] overworld_nodes;
        public OverworldHeroDto[] overworld_heroes;
        public HexUnitDto[] units;
        public HazardZoneDto[] hazards;
        public LevelChoiceDto[] level_choices;
        public string[] banished_skills;
        public int rerolls_left;
        public CurioItemDto[] curio_shop;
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
        public string faction;
        public string node_id;
        public string building_id;
        public string emote_id;
        public int q;
        public int r;
        public string skill_id;
        public string item_id;
    }
}
