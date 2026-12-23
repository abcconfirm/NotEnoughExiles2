using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Items;

namespace NotEnoughExiles2.Overlay.Config;

public sealed record WaystoneRatings
{
    public Dictionary<string, string> Mods { get; init; } = new();
    public Dictionary<string, string> Colors { get; init; } = new();

    private static readonly Dictionary<string, string> Defaults = new()
    {
        ["Dangerous"] = "#FF7777", ["Annoying"] = "#FFB555", ["Good"] = "#78DF97", ["Great"] = "#71DEFF"
    };

    // The embedded table includes historical variants. An ID is a search candidate, not proof it still drops.
    private static bool Candidate(string id) =>
        id.StartsWith("Map", StringComparison.Ordinal) || id.StartsWith("Tower", StringComparison.Ordinal) ||
        id.StartsWith("InstilledMap", StringComparison.Ordinal) || id.StartsWith("EndgamePlayerHideout", StringComparison.Ordinal) ||
        id.StartsWith("Unique", StringComparison.Ordinal) &&
            ItemModTranslator.Shared.StatIdsFor(id)?.Any(s => s.StartsWith("map_", StringComparison.Ordinal) ||
                s.StartsWith("local_tablet_", StringComparison.Ordinal)) == true;

    public bool Valid() => Mods is { Count: <= 4096 } && Colors is { Count: <= 4 } &&
        Colors.All(c => Defaults.ContainsKey(c.Key) && c.Value is { Length: 7 } hex && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit)) &&
        Mods.All(m => m.Key.Length <= 128 && (m.Value == "Neutral" || m.Value != null && Defaults.ContainsKey(m.Value)) &&
            Candidate(m.Key) && ItemModTranslator.Shared.StatIdsFor(m.Key) != null);

    internal static readonly Lazy<object> Catalog = new(() => new
    {
        colors = Defaults,
        mods = ItemModTranslator.Shared.ModIds.Where(Candidate).Select(id =>
        {
            var stats = ItemModTranslator.Shared.StatIdsFor(id)!;
            // Hidden secondary stats must not advertise a rating that cannot appear on the card.
            var visible = stats.All(s => WaystoneAnalyzer.StatLabel(s) != null)
                ? stats : stats.Where(ItemModTranslator.Shared.HasDescription).ToArray();
            var rules = visible.Select(s => Default(s, 1) ?? Default(s, -1)).OfType<string>().Distinct();
            return new { id, stats = visible, ratings = rules.ToArray() };
        }).Where(m => m.stats.Length > 0).ToArray()
    });

    public (string Text, uint Color) Line(string id, string stat, int roll, string text)
    {
        var rating = Mods.GetValueOrDefault(id) ?? Default(stat, roll);
        if (rating == null || !Defaults.TryGetValue(rating, out var color)) return (text, 0);
        return ($"{rating} · {text}", RadarApp.PackColor(Colors.GetValueOrDefault(rating, color)));
    }

    // Only classify a stat in the direction described by the rule. Zero and unknown rolls stay neutral.
    public static string? Default(string stat, int roll)
    {
        if (roll == 0) return null;
        if (roll < 0) return stat switch
        {
            "map_additional_player_maximum_resistances_%" or "map_player_life_and_es_recovery_speed_+%_final" => "Dangerous",
            "map_player_charges_gained_+%" or "map_player_cooldown_speed_+%_final" or
            "map_player_speed_+%_final_per_recent_skill_use" or "map_ground_tar_movement_speed_+%" or
            "map_monsters_curse_effect_on_self_+%_final" => "Annoying",
            "map_ritual_rewards_reroll_cost_+%_final" or "map_ritual_defer_reward_tribute_cost_+%" => "Good",
            "map_abyss_no_reward_chance_+%" => "Great",
            _ => null
        };
        return stat switch
        {
            "map_monsters_damage_+%" or "map_boss_damage_+%" or "map_monsters_penetrate_elemental_resistances_%" or
            "map_monsters_%_all_damage_to_gain_as_fire" or "map_monsters_%_all_damage_to_gain_as_cold" or
            "map_monsters_%_all_damage_to_gain_as_lightning" or "map_monsters_%_all_damage_to_gain_as_chaos" or
            "map_monsters_critical_strike_chance_+%" or "map_monsters_critical_strike_multiplier_+" or
            "map_monsters_reflect_%_physical_damage" or "map_monsters_reflect_%_elemental_damage" or
            "map_monsters_chance_to_poison_on_hit_%" or "map_monsters_chance_to_inflict_bleeding_%" or
            "map_monsters_armour_break_physical_damage_%_dealt_as_armour_break" or "map_elemental_weakness_curse_zones" or
            "map_monster_attack_cast_and_movement_speed_+%" or "map_monsters_additional_number_of_projecitles" or
            "map_player_no_regeneration" or "map_players_no_regeneration_including_es" => "Dangerous",

            "map_monsters_life_+%" or "map_monsters_additional_elemental_resistance" or "map_monsters_steal_charges" or
            "map_monsters_additional_strength_ratio_%_for_armour" or "map_monsters_additional_dexterity_ratio_%_for_evasion" or
            "map_monsters_maximum_life_%_to_add_to_maximum_energy_shield" or "map_monsters_stun_threshold_+%" or
            "map_monsters_ailment_threshold_+%" or "map_monsters_base_self_critical_strike_multiplier_-%" or
            "map_temporal_chains_curse_zones" or "map_enfeeble_curse_zones" or "map_monster_add_x_grasping_vines_on_hit" or
            "map_monsters_spells_chance_to_hinder_on_hit_%_chance" or "map_ground_ice_base_magnitude" or
            "map_ground_lightning" or "map_ground_mana_siphoning" or "map_base_ground_fire_damage_to_deal_per_10_seconds" or
            "map_base_ground_desecration_damage_to_deal_per_minute" => "Annoying",

            "map_item_drop_quantity_+%" or "map_item_drop_rarity_+%" or "map_pack_size_+%" or "map_magic_pack_size_+%" or
            "map_number_of_magic_packs_+%" or "map_number_of_rare_packs_+%" or "map_monster_tre_+%" or
            "map_extra_gold_piles_chance_%" or "map_experience_gain_+%" or "map_boss_experience_+%_final" or
            "map_boss_item_rarity_+%" or "map_boss_dropped_item_quantity_+%" or "map_num_extra_strongboxes" or
            "map_num_extra_shrines" or "map_extra_monoliths" or "map_magic_chest_amount_+%" or "map_rare_chest_amount_+%" or
            "map_addtional_magic_chest_amount" or "map_addtional_rare_chest_amount" or "map_breach_monster_quantity_+%" or
            "map_breach_number_of_magic_packs_+%" or "map_breach_X_additional_rare_monsters" or
            "map_abyss_monster_experience_+%" or "map_abyss_monster_spawn_amount_+%" or "map_abyss_num_additional_rare_monsters" or
            "map_affliction_pack_size_+%" or "map_expedition_artifact_quantity_+%" or "map_expedition_rare_monsters_+%" or
            "map_ritual_tribute_+%" or "map_ritual_additional_reward_rerolls" or
            "map_ritual_deferred_rewards_are_offered_again_+%_sooner" => "Good",

            "map_ritual_offered_rewards_from_rerolls_have_permyriad_chance_to_cost_no_tribute" or
            "map_ritual_unlimited_reward_rerolls" or "map_ritual_omen_chance_+%" or "expedition_monsters_logbook_chance_+%" or
            "map_breach_monster_splinter_quantity_+%" or "map_delirium_splinter_stack_size_+%" => "Great",
            _ => null
        };
    }
}
