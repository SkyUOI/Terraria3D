using System;

namespace Terraria3D.audio;

/// <summary>Resolved one-shot playback request for a vanilla legacy SoundID effect.</summary>
public readonly record struct LegacySoundResolution(
    string Sound,
    float VolumeScale = 1f,
    float PitchOffset = 0f,
    float PitchJitter = 0f,
    bool SingleInstance = false,
    string? SingleInstanceGroup = null,
    bool RestartPrevious = false,
    string? RestartGroup = null,
    string? BlockedBySingleInstanceGroup = null,
    int LiquidChannel = -1);

/// <summary>
/// Pure port of vanilla <c>Terraria.Audio.LegacySoundPlayer.PlaySound</c> and
/// <c>SoundID</c>'s trackable sound table. Maps a legacy <c>(type, style)</c>
/// pair to the flat WAV name in <c>resources/sounds</c> plus the source
/// volume/pitch rules (for example Item style 1 rolls between Item_1/18/19 and
/// Item 53/55 play quiet and at a fixed low/high pitch).
/// </summary>
public static class VanillaLegacySoundCatalog
{
    public const int ItemSoundCount = 211;
    /// <summary>Vanilla 16 px tile = 0.5 Terraria3D world units (Constants.BlockSize).</summary>
    public const float VanillaPixelsPerWorldUnit = 32f;

    private static readonly string[] TrackableSounds =
    [
        "achievement_complete", "blizzard_inside_building_loop", "blizzard_strong_loop", "liquids_honey_water_0", "liquids_honey_water_1", "liquids_honey_water_2",
        "liquids_honey_lava_0", "liquids_honey_lava_1", "liquids_honey_lava_2", "liquids_water_lava_0", "liquids_water_lava_1", "liquids_water_lava_2",
        "dd2_ballista_tower_shot_0", "dd2_ballista_tower_shot_1", "dd2_ballista_tower_shot_2", "dd2_explosive_trap_explode_0", "dd2_explosive_trap_explode_1", "dd2_explosive_trap_explode_2",
        "dd2_flameburst_tower_shot_0", "dd2_flameburst_tower_shot_1", "dd2_flameburst_tower_shot_2", "dd2_lightning_aura_zap_0", "dd2_lightning_aura_zap_1", "dd2_lightning_aura_zap_2",
        "dd2_lightning_aura_zap_3", "dd2_defense_tower_spawn", "dd2_betsy_death_0", "dd2_betsy_death_1", "dd2_betsy_death_2", "dd2_betsy_fireball_shot_0",
        "dd2_betsy_fireball_shot_1", "dd2_betsy_fireball_shot_2", "dd2_betsy_fireball_impact_0", "dd2_betsy_fireball_impact_1", "dd2_betsy_fireball_impact_2", "dd2_betsy_flame_breath",
        "dd2_betsy_flying_circle_attack", "dd2_betsy_hurt_0", "dd2_betsy_hurt_1", "dd2_betsy_hurt_2", "dd2_betsy_scream", "dd2_betsy_summon_0",
        "dd2_betsy_summon_1", "dd2_betsy_summon_2", "dd2_betsy_wind_attack_0", "dd2_betsy_wind_attack_1", "dd2_betsy_wind_attack_2", "dd2_dark_mage_attack_0",
        "dd2_dark_mage_attack_1", "dd2_dark_mage_attack_2", "dd2_dark_mage_cast_heal_0", "dd2_dark_mage_cast_heal_1", "dd2_dark_mage_cast_heal_2", "dd2_dark_mage_death_0",
        "dd2_dark_mage_death_1", "dd2_dark_mage_death_2", "dd2_dark_mage_heal_impact_0", "dd2_dark_mage_heal_impact_1", "dd2_dark_mage_heal_impact_2", "dd2_dark_mage_hurt_0",
        "dd2_dark_mage_hurt_1", "dd2_dark_mage_hurt_2", "dd2_dark_mage_summon_skeleton_0", "dd2_dark_mage_summon_skeleton_1", "dd2_dark_mage_summon_skeleton_2", "dd2_drakin_breath_in_0",
        "dd2_drakin_breath_in_1", "dd2_drakin_breath_in_2", "dd2_drakin_death_0", "dd2_drakin_death_1", "dd2_drakin_death_2", "dd2_drakin_hurt_0",
        "dd2_drakin_hurt_1", "dd2_drakin_hurt_2", "dd2_drakin_shot_0", "dd2_drakin_shot_1", "dd2_drakin_shot_2", "dd2_goblin_death_0",
        "dd2_goblin_death_1", "dd2_goblin_death_2", "dd2_goblin_hurt_0", "dd2_goblin_hurt_1", "dd2_goblin_hurt_2", "dd2_goblin_hurt_3",
        "dd2_goblin_hurt_4", "dd2_goblin_hurt_5", "dd2_goblin_scream_0", "dd2_goblin_scream_1", "dd2_goblin_scream_2", "dd2_goblin_bomber_death_0",
        "dd2_goblin_bomber_death_1", "dd2_goblin_bomber_death_2", "dd2_goblin_bomber_hurt_0", "dd2_goblin_bomber_hurt_1", "dd2_goblin_bomber_hurt_2", "dd2_goblin_bomber_scream_0",
        "dd2_goblin_bomber_scream_1", "dd2_goblin_bomber_scream_2", "dd2_goblin_bomber_throw_0", "dd2_goblin_bomber_throw_1", "dd2_goblin_bomber_throw_2", "dd2_javelin_throwers_attack_0",
        "dd2_javelin_throwers_attack_1", "dd2_javelin_throwers_attack_2", "dd2_javelin_throwers_death_0", "dd2_javelin_throwers_death_1", "dd2_javelin_throwers_death_2", "dd2_javelin_throwers_hurt_0",
        "dd2_javelin_throwers_hurt_1", "dd2_javelin_throwers_hurt_2", "dd2_javelin_throwers_taunt_0", "dd2_javelin_throwers_taunt_1", "dd2_javelin_throwers_taunt_2", "dd2_kobold_death_0",
        "dd2_kobold_death_1", "dd2_kobold_death_2", "dd2_kobold_explosion_0", "dd2_kobold_explosion_1", "dd2_kobold_explosion_2", "dd2_kobold_hurt_0",
        "dd2_kobold_hurt_1", "dd2_kobold_hurt_2", "dd2_kobold_ignite", "dd2_kobold_ignite_loop", "dd2_kobold_scream_charge_loop", "dd2_kobold_flyer_charge_scream_0",
        "dd2_kobold_flyer_charge_scream_1", "dd2_kobold_flyer_charge_scream_2", "dd2_kobold_flyer_death_0", "dd2_kobold_flyer_death_1", "dd2_kobold_flyer_death_2", "dd2_kobold_flyer_hurt_0",
        "dd2_kobold_flyer_hurt_1", "dd2_kobold_flyer_hurt_2", "dd2_lightning_bug_death_0", "dd2_lightning_bug_death_1", "dd2_lightning_bug_death_2", "dd2_lightning_bug_hurt_0",
        "dd2_lightning_bug_hurt_1", "dd2_lightning_bug_hurt_2", "dd2_lightning_bug_zap_0", "dd2_lightning_bug_zap_1", "dd2_lightning_bug_zap_2", "dd2_ogre_attack_0",
        "dd2_ogre_attack_1", "dd2_ogre_attack_2", "dd2_ogre_death_0", "dd2_ogre_death_1", "dd2_ogre_death_2", "dd2_ogre_ground_pound",
        "dd2_ogre_hurt_0", "dd2_ogre_hurt_1", "dd2_ogre_hurt_2", "dd2_ogre_roar_0", "dd2_ogre_roar_1", "dd2_ogre_roar_2",
        "dd2_ogre_spit", "dd2_skeleton_death_0", "dd2_skeleton_death_1", "dd2_skeleton_death_2", "dd2_skeleton_hurt_0", "dd2_skeleton_hurt_1",
        "dd2_skeleton_hurt_2", "dd2_skeleton_summoned", "dd2_wither_beast_aura_pulse_0", "dd2_wither_beast_aura_pulse_1", "dd2_wither_beast_crystal_impact_0", "dd2_wither_beast_crystal_impact_1",
        "dd2_wither_beast_crystal_impact_2", "dd2_wither_beast_death_0", "dd2_wither_beast_death_1", "dd2_wither_beast_death_2", "dd2_wither_beast_hurt_0", "dd2_wither_beast_hurt_1",
        "dd2_wither_beast_hurt_2", "dd2_wyvern_death_0", "dd2_wyvern_death_1", "dd2_wyvern_death_2", "dd2_wyvern_hurt_0", "dd2_wyvern_hurt_1",
        "dd2_wyvern_hurt_2", "dd2_wyvern_scream_0", "dd2_wyvern_scream_1", "dd2_wyvern_scream_2", "dd2_wyvern_dive_down_0", "dd2_wyvern_dive_down_1",
        "dd2_wyvern_dive_down_2", "dd2_etherian_portal_dryad_touch", "dd2_etherian_portal_idle_loop", "dd2_etherian_portal_open", "dd2_etherian_portal_spawn_enemy_0", "dd2_etherian_portal_spawn_enemy_1",
        "dd2_etherian_portal_spawn_enemy_2", "dd2_crystal_cart_impact_0", "dd2_crystal_cart_impact_1", "dd2_crystal_cart_impact_2", "dd2_defeat_scene", "dd2_win_scene",
        "dd2_book_staff_cast_0", "dd2_book_staff_cast_1", "dd2_book_staff_cast_2", "dd2_book_staff_twister_loop", "dd2_ghastly_glaive_impact_ghost_0", "dd2_ghastly_glaive_impact_ghost_1",
        "dd2_ghastly_glaive_impact_ghost_2", "dd2_ghastly_glaive_pierce_0", "dd2_ghastly_glaive_pierce_1", "dd2_ghastly_glaive_pierce_2", "dd2_monk_staff_ground_impact_0", "dd2_monk_staff_ground_impact_1",
        "dd2_monk_staff_ground_impact_2", "dd2_monk_staff_ground_miss_0", "dd2_monk_staff_ground_miss_1", "dd2_monk_staff_ground_miss_2", "dd2_monk_staff_swing_0", "dd2_monk_staff_swing_1",
        "dd2_monk_staff_swing_2", "dd2_monk_staff_swing_3", "dd2_phantom_phoenix_shot_0", "dd2_phantom_phoenix_shot_1", "dd2_phantom_phoenix_shot_2", "dd2_sonic_boom_blade_slash_0",
        "dd2_sonic_boom_blade_slash_1", "dd2_sonic_boom_blade_slash_2", "dd2_sky_dragons_fury_circle_0", "dd2_sky_dragons_fury_circle_1", "dd2_sky_dragons_fury_circle_2", "dd2_sky_dragons_fury_shot_0",
        "dd2_sky_dragons_fury_shot_1", "dd2_sky_dragons_fury_shot_2", "dd2_sky_dragons_fury_swing_0", "dd2_sky_dragons_fury_swing_1", "dd2_sky_dragons_fury_swing_2", "dd2_sky_dragons_fury_swing_3",
        "lucyaxe_talk_0", "lucyaxe_talk_1", "lucyaxe_talk_2", "lucyaxe_talk_3", "lucyaxe_talk_4", "deerclops_hit_0",
        "deerclops_hit_1", "deerclops_hit_2", "deerclops_death", "deerclops_scream_0", "deerclops_scream_1", "deerclops_scream_2",
        "deerclops_ice_attack_0", "deerclops_ice_attack_1", "deerclops_ice_attack_2", "deerclops_rubble_attack", "deerclops_step", "chester_open_0",
        "chester_open_1", "chester_close_0", "chester_close_1", "abigail_summon", "abigail_cry_0", "abigail_cry_1",
        "abigail_cry_2", "abigail_attack", "abigail_upgrade_0", "abigail_upgrade_1", "abigail_upgrade_2", "glommer_bounce_0",
        "glommer_bounce_1", "dst_male_hit_0", "dst_male_hit_1", "dst_male_hit_2", "dst_female_hit_0", "dst_female_hit_1",
        "dst_female_hit_2", "Drone", "rccar", "sizzle", "rainbow_boulder", "menu_accept",
        "hungry", "pal_summon", "pal_cattiva", "pal_cattiva_pain", "pal_cattiva_joy", "pal_chillet",
        "pal_chillet_joy", "pal_chillet_attack", "pal_foxparks", "pal_foxparks_pain", "pal_foxparks_joy", "pal_foxparks_attack",
        "pal_digtoise", "pal_digtoise_joy", "deadcells_barrel_launcher_fire", "deadcells_barrel_launcher_explode", "deadcells_mushroom_summon", "deadcells_mushroom_land",
        "deadcells_mushroom_jump", "deadcells_mushroom_explode", "deadcells_flint_charge", "deadcells_flint_release", "deadcells_flint_wave", "meteor_shower_0",
        "meteor_shower_1", "meteor_shower_2", "meteor_shower_3", "meteor_shower_4", "meteor_shower_5", "best_reforge",
        "trash_item_0", "trash_item_1", "instant_thunder_0", "instant_thunder_1", "instant_thunder_2", "sonar_potion",
        "statuemimic_scare", "statuemimic_jump", "statuemimic_laugh_0", "statuemimic_laugh_1", "statuemimic_laugh_2", "player_hit_default",
        "player_hit_chicken", "player_hit_chicken_rare", "player_hit_frog", "player_hit_goat", "player_hit_retro", "player_death_retro",
        "player_hit_cat", "player_hit_dog", "player_hit_turkey", "player_hit_goblin", "player_hit_crow", "player_hit_balloon",
        "player_hit_balloon", "player_hit_undead", "player_hit_vampire", "player_hit_fairy", "fish_splash", "eow_dig",
        "fuse",
    ];

    public static int TrackableCount => TrackableSounds.Length;

    public static string TrackableSoundName(int style) =>
        style >= 0 && style < TrackableSounds.Length ? TrackableSounds[style] : string.Empty;

    /// <summary>
    /// Vanilla LegacySoundPlayer.DoesSoundScaleWithAmbientVolume: these legacy
    /// types scale with Main.ambientVolume instead of Main.soundVolume.
    /// </summary>
    public static bool DoesSoundScaleWithAmbientVolume(int type) =>
        type is 30 or 31 or 32 or 33 or 34 or 35 or 39 or 43 or 44 or 45 or 46 or 67 or 68 or 69;

    /// <summary>
    /// Vanilla LegacySoundPlayer case 41 (<c>NPC_Killed_10</c>): volume is overwritten
    /// with <c>1 / (1 + distanceInPixels)</c> before volumeScale is applied.
    /// </summary>
    public static float MoonLordCryVolumeScale(float distancePixels) =>
        1f / (1f + Math.Max(0f, distancePixels));

    private static LegacySoundResolution Make(
        string sound,
        float volumeScale = 1f,
        float pitchOffset = 0f,
        float pitchJitter = 0f,
        bool singleInstance = false,
        string? singleInstanceGroup = null,
        bool restartPrevious = false,
        string? restartGroup = null,
        string? blockedBySingleInstanceGroup = null,
        int liquidChannel = -1) =>
        new(sound, volumeScale, pitchOffset, pitchJitter, singleInstance, singleInstanceGroup,
            restartPrevious, restartGroup, blockedBySingleInstanceGroup, liquidChannel);

    private static int Next(Func<int, int, int>? next, int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) return minInclusive;
        return next != null
            ? next(minInclusive, maxExclusive)
            : Random.Shared.Next(minInclusive, maxExclusive);
    }

    /// <summary>
    /// Resolve vanilla <c>SoundEngine.PlaySound(type, ..., Style, ...)</c>.
    /// <paramref name="nextInt"/> follows .NET <c>Random.Next(min, max)</c>
    /// semantics (max exclusive) and enables deterministic tests.
    /// Returns null for unsupported types or out-of-range styles.
    /// </summary>
    public static LegacySoundResolution? Resolve(
        int type,
        int style = 1,
        Func<int, int, int>? nextInt = null,
        float musicPitch = 0f,
        float kiteSoundPitch = 0f,
        bool starGame = false)
    {
        switch (type)
        {
            case 0:
                return Make($"Dig_{Next(nextInt, 0, 3)}", pitchJitter: 0.10f, restartPrevious: true);
            case 1:
                return Make($"Player_Hit_{Next(nextInt, 0, 3)}", restartPrevious: true);
            case 2:
                return ResolveItem(style, nextInt, musicPitch, kiteSoundPitch);
            case 3:
                return ResolveNpcHit(style);
            case 4:
                return ResolveNpcKilled(style);
            case 5:
                return Make("Player_Killed", restartPrevious: true);
            case 6:
                return Make("Grass", pitchJitter: 0.30f, restartPrevious: true);
            case 7:
                return Make("Grab", pitchJitter: 0.10f, restartPrevious: true);
            case 8:
                return Make("Door_Opened", pitchJitter: 0.20f, restartPrevious: true);
            case 9:
                return Make("Door_Closed", pitchJitter: 0.20f, restartPrevious: true);
            case 10:
                return Make("Menu_Open", restartPrevious: true);
            case 11:
                return Make("Menu_Close", restartPrevious: true);
            case 12:
                return Make("Menu_Tick", restartPrevious: true);
            case 13:
                return Make("Shatter", restartPrevious: true);
            case 14:
                return ResolveZombieCall(style, nextInt);
            case 15:
                return ResolveRoar(style);
            case 16:
                return Make("Double_Jump", pitchJitter: 0.10f, restartPrevious: true);
            case 17:
                return Make("Run", pitchJitter: 0.10f, restartPrevious: true);
            case 18:
                return Make("Coins");
            case 19:
                return ResolveSplash(style);
            case 20:
                return Make($"Female_Hit_{Next(nextInt, 0, 3)}", restartPrevious: true);
            case 21:
                return Make($"Tink_{Next(nextInt, 0, 3)}", restartPrevious: true);
            case 22:
                return Make("Unlock", restartPrevious: true);
            case 23:
                return Make("Drown", restartPrevious: true);
            case 24:
                return Make("Chat");
            case 25:
                return Make("MaxMana");
            case 26:
                return Make($"Zombie_{Next(nextInt, 3, 5)}", 0.9f, pitchJitter: 0.10f);
            case 27:
                return Make("Pixie", pitchJitter: 0.10f, singleInstance: true);
            case 28:
                return Make("Mech_0", pitchJitter: 0.10f, singleInstance: true);
            case 29:
                return ResolveZombieAmbient(style);
            case 30:
                return ResolveDuck(nextInt);
            case 31:
                return Make("Zombie_13", 0.35f, -0.10f, 0.30f);
            case 32:
                if (style < 0 || style > 130) return null;
                return Make($"Zombie_{style}", 0.15f, -0.225f, 0.475f, singleInstance: true);
            case 33:
                return Make("Zombie_15", 0.2f, 0.10f, 0.20f, singleInstance: true);
            case 34:
                return Make("Liquid_0", Math.Clamp(style / 50f, 0f, 1f) * 0.2f, pitchOffset: -0.2f, liquidChannel: 0);
            case 35:
                return Make("Liquid_1", Math.Clamp(style / 50f, 0f, 1f) * 0.65f, liquidChannel: 1);
            case 36:
                if (style == -1) return Make("Roar_0", pitchOffset: 0.6f);
                if (style < 0 || style > 2) return null;
                return Make($"Roar_{style}");
            case 37:
                return Make($"Item_{Next(nextInt, 57, 59)}",
                    starGame ? 0.15f : Math.Max(0, style) * 0.05f, pitchJitter: 0.40f);
            case 38:
                return Make($"Coin_{Next(nextInt, 0, 5)}", starGame ? 0.15f : 1f, pitchJitter: 0.08f);
            case 39:
                if (style < 0 || style > 2) return null;
                return Make($"Drip_{style}", 0.5f, pitchJitter: 0.30f);
            case 40:
                return Make("Camera", restartPrevious: true);
            case 41:
                return Make("NPC_Killed_10", pitchJitter: 0.10f);
            case 42:
                if (style < 0 || style >= TrackableSounds.Length) return null;
                return Make(TrackableSounds[style]);
            case 43:
                return Make($"Thunder_{Next(nextInt, 0, 6)}", pitchJitter: 0.10f, restartPrevious: true);
            case 63:
                return Make($"Research_{Next(nextInt, 1, 4)}", restartPrevious: true);
            case 64:
                return Make("Research_0", restartPrevious: true);
            case 44:
                return Make($"Zombie_{Next(nextInt, 106, 109)}", 0.2f, -0.35f, 0.35f);
            case 45:
                return Make("Zombie_109", 0.3f, pitchJitter: 0.10f, singleInstance: true);
            case 46:
                return ResolveOwl(nextInt);
            case 47:
            case 48:
            case 49:
            case 50:
            case 51:
            case 52:
                return Make($"Item_{type + 86}", 0.45f,
                    restartPrevious: true, restartGroup: "Item_133_138");
            case 65:
                return Make($"Zombie_{Next(nextInt, 115, 118)}", 0.5f,
                    singleInstance: true, singleInstanceGroup: "Zombie_115_117");
            case 66:
                return Make($"Zombie_{Next(nextInt, 121, 124)}", 0.45f, pitchJitter: 0.15f,
                    singleInstance: true, singleInstanceGroup: "Zombie_121_123");
            case 67:
                return Make($"Zombie_{Next(nextInt, 118, 121)}", 0.3f, pitchJitter: 0.05f, singleInstance: true);
            case 68:
                return Make($"Zombie_{Next(nextInt, 126, 129)}", 0.22f, pitchJitter: 0.05f, singleInstance: true);
            case 69:
                return Make($"Zombie_{Next(nextInt, 129, 131)}", 0.2f, pitchJitter: 0.05f, singleInstance: true);
            default:
                if (type >= 53 && type <= 62)
                    return Make($"Item_{139 + type - 53}", 0.7f, restartPrevious: true);
                return null;
        }
    }

    private static LegacySoundResolution? ResolveItem(
        int style, Func<int, int, int>? next, float musicPitch, float kiteSoundPitch)
    {
        if (style <= 0 || style >= ItemSoundCount) return null;
        float volume = 1f;
        float pitch = 0f;
        float jitter = 0.06f;
        bool single = false;

        if (style == 1)
        {
            int pick = Next(next, 0, 3);
            if (pick == 1) style = 18;
            else if (pick == 2) style = 19;
        }

        switch (style)
        {
            case 176: volume *= 0.9f; break;
            case 129: volume *= 0.6f; break;
            case 123: volume *= 0.5f; break;
            case 124:
            case 125: volume *= 0.65f; break;
            case 116: volume *= 0.5f; break;
            case 53:
                volume *= 0.75f;
                pitch = -0.31f;
                jitter = 0.09f;
                single = true;
                break;
            case 55:
                volume *= 0.5625f;
                pitch = 0.31f;
                jitter = 0.09f;
                single = true;
                break;
            case 37: volume *= 0.5f; break;
            case 52: volume *= 0.35f; break;
            case 157: volume *= 0.7f; break;
            case 158: volume *= 0.8f; break;
            case 210: volume *= 0.35f; break;
            case 159:
                volume *= 0.75f;
                single = true;
                break;
        }

        switch (style)
        {
            case 132: jitter = 0.02f; break;
            case 153: jitter = 0.15f; break;
            case 156:
                jitter = 0.10f;
                volume *= 0.6f;
                break;
        }

        if (style is 26 or 35 or 47)
        {
            // Vanilla: Volume = num2 * 0.75; Pitch = Main.musicPitch (instrument pitch).
            volume *= 0.75f;
            pitch = musicPitch;
            jitter = 0f;
        }
        if (style == 192)
        {
            // Vanilla: Pitch = Projectile.kiteSoundPitch (kite tension pitch).
            pitch = kiteSoundPitch;
            jitter = 0f;
        }
        if (style == 169) pitch -= 0.8f;

        // LegacySoundPlayer item switch: default stops the previous instance for
        // this style before starting; 9/10/24/26/34/43/103/156/162/205 intentionally
        // allow overlap, and single-instance styles are handled before this flag.
        bool restartPrevious = !single &&
            style is not (9 or 10 or 24 or 26 or 34 or 43 or 103 or 156 or 162 or 205);
        return Make($"Item_{style}", volume, pitch, jitter, single, restartPrevious: restartPrevious);
    }

    private static LegacySoundResolution? ResolveNpcHit(int style)
    {
        if (style < 1 || style > 58) return null;
        float volume = 1f;
        if (style is >= 20 and <= 56) volume *= 0.5f;
        if (style == 57) volume *= 0.6f;
        return Make($"NPC_Hit_{style}", volume, pitchJitter: 0.10f,
            singleInstance: style == 57, restartPrevious: style != 57);
    }

    private static LegacySoundResolution? ResolveNpcKilled(int style)
    {
        if (style < 1 || style > 68) return null;
        float volume = 1f;
        if (style is >= 23 and <= 57) volume *= 0.5f;
        if (style is 61 or 62) volume *= 0.6f;
        return Make($"NPC_Killed_{style}", volume, pitchJitter: 0.10f, singleInstance: style == 10);
    }

    private static LegacySoundResolution? ResolveZombieCall(int style, Func<int, int, int>? next)
    {
        if (style == 542) return Make("Zombie_7", 0.4f);
        if (style is 489 or 586)
            return Make($"Zombie_{Next(next, 21, 24)}", 0.4f);
        return Make($"Zombie_{Next(next, 0, 3)}", 0.4f);
    }

    private static LegacySoundResolution? ResolveRoar(int style)
    {
        if (style == 4) return Make("Roar_1", 0.25f, singleInstance: true);
        if (style < 0 || style > 2) return null;
        return Make($"Roar_{style}", singleInstance: true);
    }

    private static LegacySoundResolution? ResolveSplash(int style)
    {
        if (style < 0 || style > 5) return null;
        float volume = style is >= 2 and <= 5 ? 0.75f : 1f;
        // LegacySoundPlayer case 19: while SoundInstanceSplash[style] is playing
        // the call is skipped; styles 4 and 5 additionally suppress each other.
        if (style is 4 or 5)
            return Make($"Splash_{style}", volume, -0.10f, 0.10f,
                singleInstance: true, singleInstanceGroup: "Splash_4_5");
        return Make($"Splash_{style}", volume, pitchJitter: 0.10f, singleInstance: true);
    }

    private static LegacySoundResolution? ResolveZombieAmbient(int style)
    {
        if (style < 0 || style > 130) return null;
        float volume = 1f;
        if (style is >= 24 and <= 87) volume *= 0.5f;
        if (style is >= 88 and <= 91) volume *= 0.7f;
        if (style is >= 93 and <= 99) volume *= 0.4f;
        if (style == 92) volume *= 0.5f;
        if (style is 100 or 101) volume *= 0.25f;
        if (style == 102) volume *= 0.4f;
        if (style == 103) volume *= 0.4f;
        if (style == 104) volume *= 0.55f;
        return Make($"Zombie_{style}", volume, pitchJitter: 0.10f, singleInstance: true);
    }

    private static LegacySoundResolution? ResolveDuck(Func<int, int, int>? next)
    {
        if (Next(next, 0, 300) == 0)
            return Make("Zombie_12", 0.75f, -0.10f, 0.30f, singleInstance: true);
        return Make($"Zombie_{Next(next, 10, 12)}", 0.75f, -0.35f, 0.35f);
    }

    private static LegacySoundResolution? ResolveOwl(Func<int, int, int>? next)
    {
        int style = Next(next, 110, 112);
        if (Next(next, 0, 300) == 0)
        {
            int rarePick = Next(next, 0, 3);
            style = rarePick == 0 ? 114 : Next(next, 0, 2) != 0 ? 112 : 113;
        }
        // Vanilla checks SoundInstanceZombie[110] and [111] before rolling. The
        // normal 110/111 outcomes share one suppression group; rare 112/113/114
        // outcomes are blocked while that group is active but do not arm it.
        bool normalOwl = style is 110 or 111;
        return Make($"Zombie_{style}", 0.9f, pitchJitter: 0.10f,
            singleInstance: normalOwl,
            singleInstanceGroup: normalOwl ? "Zombie_110_111" : null,
            blockedBySingleInstanceGroup: normalOwl ? null : "Zombie_110_111");
    }
}
