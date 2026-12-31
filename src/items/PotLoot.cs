using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 <c>WorldGen.SpawnThingsFromPot</c> loot rolls for breakable
/// pots (TileID.Pots = 28; WorldGen.cs:48143-48721) plus <c>CheckPot</c>'s dungeon-wall
/// Golden Key roll (WorldGen.cs:48225). Item IDs, branch order and boundary values are
/// ported directly from the decompiled 1.4.6.2 source with one injectable RNG stream —
/// vanilla mixes genRand and Main.rand, so only the call sequence is preserved.
/// Normal-world assumptions match this project: Main.remixWorld evaluates false and the
/// world is never in isGeneratingOrLoadingWorld at roll time. The tenth-anniversary and
/// get-good-world pot bomb projectiles have no compressed-world equivalent yet and are
/// skipped (see tracker deviations).
/// </summary>
public static class PotLoot
{
    /// <summary>Vanilla Main.rand.Next(min, max): exclusive upper bound.</summary>
    public delegate int RollNext(int minValue, int maxValue);

    /// <summary>Vanilla Player.GetClosestRollLuck(i, j, range): 0 wins the lucky portal.</summary>
    public delegate int RollLuck(int range);

    /// <summary>
    /// Vanilla band mapping (WorldGen.cs:48145-48149): j &lt; worldSurface, j &lt;
    /// rockLayer, j &lt; UnderworldLayer, else. The compressed world splits the
    /// Underground band between Surface and UpperCavern at half depth.
    /// </summary>
    public enum PotDepthBand
    {
        Surface,
        UpperCavern,
        LowerCavern,
        Underworld,
    }

    public sealed class Context
    {
        public required RollNext Next;
        /// <summary>Vanilla Player.GetClosestRollLuck(range) against the closest player's luck.</summary>
        public RollLuck? LuckRoll;
        public required PotDepthBand Depth;
        public int PotStyle;
        public bool HardMode;
        public bool ExpertMode;
        public bool DedicatedServer;
        public bool DontStarveWorld;
        public bool VampireWorld;
        /// <summary>Main.wallDungeon at the broken pot cell (dungeon or temple brick walls).</summary>
        public bool HasDungeonWall;
        /// <summary>Main.tile[i, j].liquid &gt; 0 — water pots drop Glowsticks instead of torches.</summary>
        public bool InLiquid;
        public bool ZoneHallow;
        public bool ZoneCorrupt;
        public bool ZoneCrimson;
        public bool ZoneGlowshroom;
        public bool PlayerHurt;
        /// <summary>Sum of torch item stacks in the closest player's inventory (vanilla num11).</summary>
        public int TorchCount;
        public bool DownedBoss1;
        public bool DownedBoss2;
        public bool DownedBoss3;
        public bool DownedMechBoss1;
        public bool DownedMechBoss2;
        public bool DownedMechBoss3;
        public bool DownedPlantBoss;
        public bool DownedQueenBee;
        public bool DownedGolemBoss;
        public bool DownedPirates;
        public bool DownedGoblins;
        public bool DownedFrost;
    }

    public sealed class Result
    {
        public List<(string ItemId, int Amount)> Drops { get; } = new();
        /// <summary>Vanilla lucky pot projectile 518 (Coin Portal); pots roll it instead of loot.</summary>
        public bool CoinPortal { get; internal set; }
    }

    private const int CopperCoin = 71, SilverCoin = 72, GoldCoin = 73, PlatinumCoin = 74;

    public static Result Roll(Context ctx)
    {
        var result = new Result();
        var drops = result.Drops;
        RollNext next = ctx.Next;
        int style = ctx.PotStyle;

        // Vanilla flag/flag2 at WorldGen.cs:48145-48149 (normal worlds).
        bool aboveRockLayer = ctx.Depth is PotDepthBand.Surface or PotDepthBand.UpperCavern;
        bool aboveUnderworld = ctx.Depth is not PotDepthBand.Underworld;
        bool surfaceDepths = ctx.Depth == PotDepthBand.Surface;

        // Style coin multiplier (WorldGen.cs:48155-48199), then num = (num * 2 + 1) / 3.
        float num = StyleCoinMultiplier(style, ctx.HardMode);
        num = (num * 2f + 1f) / 3f;

        // Lucky pot Coin Portal (WorldGen.cs:48214-48223). Main.tenthAnniversaryWorld
        // only widens the get-good bomb roll below, which the compressed world skips.
        int range = (int)(500f / ((num + 1f) / 2f));
        if (ctx.LuckRoll != null && ctx.LuckRoll(range) == 0)
        {
            result.CoinPortal = true;
            return result;
        }

        // Dungeon/temple wall pots: 1/35 Golden Key (WorldGen.cs:48225-48228).
        if (next(0, 35) == 0 && ctx.HasDungeonWall && !surfaceDepths)
        {
            drops.Add(("GoldenKey", 1));
            return result;
        }

        // Dont Starve fruit pots (WorldGen.cs:48230-48234 + GetFruitForPot 48075-48141).
        if (ctx.DontStarveWorld && !surfaceDepths && next(0, 20) == 0)
        {
            drops.Add((GetFruitForPot(next, style), next(1, 3)));
            return result;
        }

        // Main.remixWorld and Main.getGoodWorld branches skipped (compressed world
        // spawns no pot mobs and no pot bomb projectile; get-good worlds still get
        // the vanilla GetGoodWorld underworld lava pockets through FluidSystem).

        // 1/45 potion stash, doubled in Expert (WorldGen.cs:48283-48441).
        if (next(0, 45) == 0 || (ctx.ExpertMode && next(0, 45) == 0))
        {
            RollPotionStash(ctx, drops, surfaceDepths, aboveRockLayer, aboveUnderworld);
            return result;
        }

        // Vanilla Main.netMode == 2: dedicated servers add Wormhole Potions (48443-48446).
        if (ctx.DedicatedServer && next(0, 30) == 0)
        {
            drops.Add(("WormholePotion", 1));
            return result;
        }

        // Main roll (WorldGen.cs:48448-48544): num10 = Next(7), expert shifts down once.
        int num10 = next(0, 7);
        if (ctx.ExpertMode)
            num10--;

        // Vanilla torch scarcity gate (48453-48467): players holding fewer than 20
        // torches (30 on the Vampire seed) reroll heart pots into torch pots.
        int torchGate = ctx.VampireWorld ? 30 : 20;
        bool torchScarcity = ctx.TorchCount < torchGate;

        if (num10 == 0 && ctx.PlayerHurt)
        {
            // Heart pickups (vanilla item 58; project "Heart" heals 20 on pickup).
            int hearts = 1;
            if (next(0, 2) == 0)
                hearts++;
            if (ctx.ExpertMode)
            {
                if (next(0, 2) == 0)
                    hearts++;
                if (next(0, 2) == 0)
                    hearts++;
            }

            drops.Add(("Heart", hearts));
            return result;
        }

        if (ctx.VampireWorld && aboveUnderworld && next(0, 6) == 0)
        {
            // Vampire seed pots store wood instead of torches (48487-48496).
            string wood = "Torch";
            if (style is >= 4 and <= 6)
                wood = "BorealWood"; // vanilla 2503
            else if (style is >= 7 and <= 9)
                wood = "RichMahogany"; // vanilla 620
            drops.Add((wood, next(10, 31)));
            return result;
        }

        if (num10 == 1 || (num10 == 0 && torchScarcity))
        {
            RollTorches(ctx, drops, style, aboveUnderworld);
            return result;
        }

        if (num10 == 2)
        {
            // Ammo stash (48547-48560).
            int amount = next(10, 21);
            string type = "WoodenArrow";
            if (aboveRockLayer && next(0, 2) == 0)
                type = ctx.HardMode ? "Grenade" : "Shuriken";
            if (ctx.Depth == PotDepthBand.Underworld)
                type = "HellfireArrow";
            else if (ctx.HardMode)
                type = next(0, 2) != 0 ? "UnholyArrow"
                    : WorldPlan.HasTungsten ? "TungstenBullet" : "SilverBullet";

            drops.Add((type, amount));
            return result;
        }

        if (num10 == 3)
        {
            // Healing potions (48561-48572).
            string type = ctx.Depth == PotDepthBand.Underworld || ctx.HardMode
                ? "HealingPotion" : "LesserHealingPotion";
            int amount = 1;
            if (ctx.ExpertMode && next(0, 3) != 0)
                amount++;
            drops.Add((type, amount));
            return result;
        }

        if (num10 == 4 && (style is >= 34 and <= 36 || aboveUnderworld))
        {
            // Bombs (48573-48586): desert pots hide Scarab Bombs.
            string type = style is >= 34 and <= 36 ? "ScarabBomb" : "Bomb";
            int amount = next(0, 4) + 1;
            if (ctx.ExpertMode)
                amount += next(0, 4);
            drops.Add((type, amount));
            return result;
        }

        if ((num10 == 4 || num10 == 5) && aboveUnderworld && !ctx.HardMode)
        {
            // Rope coils (48589-48593).
            drops.Add(("Rope", next(20, 41)));
            return result;
        }

        RollCoins(ctx, drops, num, surfaceDepths, aboveRockLayer);
        return result;
    }

    private static float StyleCoinMultiplier(int style, bool hardMode) => style switch
    {
        >= 4 and <= 6 => 1.25f,
        >= 7 and <= 9 => 1.75f,
        >= 10 and <= 12 => 1.9f,
        >= 13 and <= 15 => 2.1f,
        >= 16 and <= 18 => 1.6f,
        >= 19 and <= 21 => 3.5f,
        >= 22 and <= 24 => 1.6f,
        >= 25 and <= 27 => 10f,
        // WorldGen.cs:48183-48186: styles 28-30 only pay 4x in hardmode.
        >= 28 and <= 30 => hardMode ? 4f : 1f,
        >= 31 and <= 33 => 2f,
        >= 34 and <= 36 => 1.25f,
        _ => 1f,
    };

    /// <summary>WorldGen.cs:48230-48234 Dont Starve pot fruit (GetFruitForPot).</summary>
    private static string GetFruitForPot(RollNext next, int style)
    {
        bool snow = style is >= 4 and <= 6;
        bool jungle = style is >= 7 and <= 9 or >= 28 and <= 30;
        bool desertOrTemple = style is >= 25 and <= 27 or >= 34 and <= 36;
        bool corrupt = style is >= 16 and <= 18;
        bool crimson = style is >= 22 and <= 24;
        bool spicy = style is >= 13 and <= 15;

        if (snow)
            return next(0, 2) == 0 ? "Cherry" : "Plum";
        if (jungle)
            return next(0, 2) == 0 ? "Pineapple" : "Mango";
        if (desertOrTemple)
            return next(0, 2) == 0 ? "Banana" : "Coconut";
        if (corrupt)
            return next(0, 2) == 0 ? "BlackCurrant" : "Grapefruit";
        if (crimson)
            return next(0, 2) == 0 ? "Rambutan" : "BloodOrange";
        if (spicy)
            return next(0, 2) == 0 ? "SpicyPepper" : "Pomegranate";

        return next(0, 5) switch
        {
            0 => "Apple",
            1 => "Peach",
            2 => "Apricot",
            3 => "Grapefruit",
            _ => "Lemon",
        };
    }

    /// <summary>Depth-tiered potion stash (WorldGen.cs:48284-48441).</summary>
    private static void RollPotionStash(Context ctx, List<(string ItemId, int Amount)> drops,
        bool surfaceDepths, bool aboveRockLayer, bool aboveUnderworld)
    {
        RollNext next = ctx.Next;
        if (surfaceDepths)
        {
            // j < worldSurface (48284-48309).
            switch (next(0, 10))
            {
                case 0: drops.Add(("IronskinPotion", 1)); break;
                case 1: drops.Add(("ShinePotion", 1)); break;
                case 2: drops.Add(("NightOwlPotion", 1)); break;
                case 3: drops.Add(("SwiftnessPotion", 1)); break;
                case 4: drops.Add(("MiningPotion", 1)); break;
                case 5: drops.Add(("CalmingPotion", 1)); break;
                case 6: drops.Add(("BuilderPotion", 1)); break;
                case >= 7: drops.Add(("RecallPotion", next(1, 3))); break;
            }

            return;
        }

        if (aboveRockLayer)
        {
            // worldSurface..rockLayer (48310-48341). Vanilla uses independent ifs:
            // rolls 7/8 additionally stack the Recall Potion.
            int roll = next(0, 11);
            switch (roll)
            {
                case 0: drops.Add(("RegenerationPotion", 1)); break;
                case 1: drops.Add(("ShinePotion", 1)); break;
                case 2: drops.Add(("NightOwlPotion", 1)); break;
                case 3: drops.Add(("SwiftnessPotion", 1)); break;
                case 4: drops.Add(("ArcheryPotion", 1)); break;
                case 5: drops.Add(("GillsPotion", 1)); break;
                case 6: drops.Add(("HunterPotion", 1)); break;
                case 7: drops.Add(("MiningPotion", 1)); break;
                case 8: drops.Add(("TrapsightPotion", 1)); break;
            }

            if (roll >= 7)
                drops.Add(("RecallPotion", next(1, 3)));
            return;
        }

        if (aboveUnderworld)
        {
            // rockLayer..UnderworldLayer (48342-48391).
            int roll = next(0, 15);
            switch (roll)
            {
                case 0: drops.Add(("SpelunkerPotion", 1)); break;
                case 1: drops.Add(("FeatherfallPotion", 1)); break;
                case 2: drops.Add(("NightOwlPotion", 1)); break;
                case 3: drops.Add(("WaterWalkingPotion", 1)); break;
                case 4: drops.Add(("ArcheryPotion", 1)); break;
                case 5: drops.Add(("GravitationPotion", 1)); break;
                case 6: drops.Add(("ThornsPotion", 1)); break;
                case 7: drops.Add(("WaterWalkingPotion", 1)); break;
                case 8: drops.Add(("InvisibilityPotion", 1)); break;
                case 9: drops.Add(("HunterPotion", 1)); break;
                case 10: drops.Add(("MiningPotion", 1)); break;
                case 11: drops.Add(("HeartreachPotion", 1)); break;
                case 12: drops.Add(("FlipperPotion", 1)); break;
                case 13: drops.Add(("TrapsightPotion", 1)); break;
            }

            if (roll >= 7)
                drops.Add(("RecallPotion", next(1, 3)));
            if (next(0, 15) == 0)
                drops.Add(("PotionOfReturn", 1));
            return;
        }

        // Underworld (48392-48441).
        switch (next(0, 14))
        {
            case 0: drops.Add(("SpelunkerPotion", 1)); break;
            case 1: drops.Add(("FeatherfallPotion", 1)); break;
            case 2: drops.Add(("ManaRegenerationPotion", 1)); break;
            case 3: drops.Add(("ObsidianSkinPotion", 1)); break;
            case 4: drops.Add(("MagicPowerPotion", 1)); break;
            case 5: drops.Add(("InvisibilityPotion", 1)); break;
            case 6: drops.Add(("HunterPotion", 1)); break;
            case 7: drops.Add(("GravitationPotion", 1)); break;
            case 8: drops.Add(("ThornsPotion", 1)); break;
            case 9: drops.Add(("WaterWalkingPotion", 1)); break;
            case 10: drops.Add(("ObsidianSkinPotion", 1)); break;
            case 11: drops.Add(("BattlePotion", 1)); break;
            case 12: drops.Add(("HeartreachPotion", 1)); break;
            case 13: drops.Add(("TitanPotion", 1)); break;
        }

        if (next(0, 5) == 0)
            drops.Add(("PotionOfReturn", 1));
    }

    /// <summary>Torch stash by pot style and player biome (WorldGen.cs:48498-48544).</summary>
    private static void RollTorches(Context ctx, List<(string ItemId, int Amount)> drops,
        int style, bool aboveUnderworld)
    {
        RollNext next = ctx.Next;
        int amount = next(2, 7);
        if (ctx.ExpertMode)
            amount += next(1, 7);

        string torch = "Torch";
        if (ctx.ZoneHallow)
        {
            amount += next(2, 7);
            torch = "HallowedTorch";
        }
        else if (style is >= 22 and <= 24 || ctx.ZoneCrimson)
        {
            amount += next(2, 7);
            torch = "CrimsonTorch";
        }
        else if (style is >= 16 and <= 18 || ctx.ZoneCorrupt)
        {
            amount += next(2, 7);
            torch = "CorruptTorch";
        }
        else if (style is >= 7 and <= 9)
        {
            amount += next(2, 7);
            amount = (int)(amount * 1.5f);
            torch = "JungleTorch";
        }
        else if (style is >= 4 and <= 6)
        {
            torch = "IceTorch";
        }
        else if (style is >= 34 and <= 36)
        {
            amount += next(2, 7);
            torch = "DesertTorch";
        }
        else if (ctx.ZoneGlowshroom)
        {
            amount += next(2, 7);
            torch = "MushroomTorch";
        }

        // Waterlogged pots store Glowsticks instead (vanilla item 282).
        drops.Add((ctx.InLiquid ? "Glowstick" : torch, amount));
    }

    /// <summary>Coin roll with depth/style/boss multipliers and denomination split
    /// (WorldGen.cs:48595-48721).</summary>
    private static void RollCoins(Context ctx, List<(string ItemId, int Amount)> drops,
        float styleMultiplier, bool surfaceDepths, bool aboveRockLayer)
    {
        RollNext next = ctx.Next;
        float value = 200 + next(-100, 101);
        if (surfaceDepths)
            value *= 0.5f;
        else if (aboveRockLayer)
            value *= 0.75f;
        else if (ctx.Depth == PotDepthBand.Underworld)
            value *= 1.25f;

        value *= 1f + next(-20, 21) * 0.01f;
        if (next(0, 4) == 0)
            value *= 1f + next(5, 11) * 0.01f;
        if (next(0, 8) == 0)
            value *= 1f + next(10, 21) * 0.01f;
        if (next(0, 12) == 0)
            value *= 1f + next(20, 41) * 0.01f;
        if (next(0, 16) == 0)
            value *= 1f + next(40, 81) * 0.01f;
        if (next(0, 20) == 0)
            value *= 1f + next(50, 101) * 0.01f;

        if (ctx.ExpertMode)
            value *= 2.5f;

        if (ctx.ExpertMode && next(0, 2) == 0)
            value *= 1.25f;
        if (ctx.ExpertMode && next(0, 3) == 0)
            value *= 1.5f;
        if (ctx.ExpertMode && next(0, 4) == 0)
            value *= 1.75f;

        value *= styleMultiplier;
        if (ctx.DownedBoss1)
            value *= 1.1f;
        if (ctx.DownedBoss2)
            value *= 1.1f;
        if (ctx.DownedBoss3)
            value *= 1.1f;
        if (ctx.DownedMechBoss1)
            value *= 1.1f;
        if (ctx.DownedMechBoss2)
            value *= 1.1f;
        if (ctx.DownedMechBoss3)
            value *= 1.1f;
        if (ctx.DownedPlantBoss)
            value *= 1.1f;
        if (ctx.DownedQueenBee)
            value *= 1.1f;
        if (ctx.DownedGolemBoss)
            value *= 1.1f;
        if (ctx.DownedPirates)
            value *= 1.1f;
        if (ctx.DownedGoblins)
            value *= 1.1f;
        if (ctx.DownedFrost)
            value *= 1.1f;

        // Denomination split (48668-48720).
        while ((int)value > 0)
        {
            if (value > 1000000f)
            {
                int platinum = (int)(value / 1000000f);
                if (platinum > 50 && next(0, 2) == 0)
                    platinum /= next(0, 3) + 1;
                if (next(0, 2) == 0)
                    platinum /= next(0, 3) + 1;
                value -= 1000000 * platinum;
                drops.Add(("PlatinumCoin", platinum));
                continue;
            }

            if (value > 10000f)
            {
                int gold = (int)(value / 10000f);
                if (gold > 50 && next(0, 2) == 0)
                    gold /= next(0, 3) + 1;
                if (next(0, 2) == 0)
                    gold /= next(0, 3) + 1;
                value -= 10000 * gold;
                drops.Add(("GoldCoin", gold));
                continue;
            }

            if (value > 100f)
            {
                int silver = (int)(value / 100f);
                if (silver > 50 && next(0, 2) == 0)
                    silver /= next(0, 3) + 1;
                if (next(0, 2) == 0)
                    silver /= next(0, 3) + 1;
                value -= 100 * silver;
                drops.Add(("SilverCoin", silver));
                continue;
            }

            int copper = (int)value;
            if (copper > 50 && next(0, 2) == 0)
                copper /= next(0, 3) + 1;
            if (next(0, 2) == 0)
                copper /= next(0, 4) + 1;
            if (copper < 1)
                copper = 1;
            value -= copper;
            drops.Add(("CopperCoin", copper));
        }
    }
}
