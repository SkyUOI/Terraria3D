using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;

namespace Terraria3D.world;

/// <summary>
/// Classic Terraria progressive block breaking + Pickaxe/Axe/Hammer power gating.
/// Tracks per-voxel damage with decay and renders a 3D crack stage overlay on the block being mined.
/// </summary>
public partial class MiningSystem : Node3D
{
    private sealed class BlockDamageState
    {
        public int Damage;
        public float LastHitSeconds;
    }

    private readonly Dictionary<Vector3I, BlockDamageState> _damaged = new();
    private MeshInstance3D _crackOverlay = null!;
    private StandardMaterial3D _crackMat = null!;
    private Vector3I? _activeCrackPos;
    private float _clock;

    public static int GetPickaxePower(string? itemId) => itemId switch
    {
        "CopperPickaxe" => 35,
        "CactusPickaxe" => 35,
        "TinPickaxe" => 35,
        "BonePickaxe" => 55,
        "NightmarePickaxe" => 65,
        "DeathbringerPickaxe" => 70,
        "IronPickaxe" => 40,
        "LeadPickaxe" => 43,
        "SilverPickaxe" => 45,
        "TungstenPickaxe" => 50,
        "GoldPickaxe" => 55,
        "PlatinumPickaxe" => 59,
        "MoltenPickaxe" => 100,
        "CobaltPickaxe" => 110,
        "PalladiumPickaxe" => 130,
        "MythrilPickaxe" => 150,
        "OrichalcumPickaxe" => 165,
        "AdamantitePickaxe" => 180,
        "TitaniumPickaxe" => 190,
        "Picksaw" => 210,
        "LaserDrill" => 230,
        "VortexPickaxe" or "NebulaPickaxe" or "SolarFlarePickaxe" or "StardustPickaxe" => 225,
        "SpectrePickaxe" => 200,
        "FossilPickaxe" => 55,
        "PickaxeAxe" => 200,
        "ReaverShark" => 59,
        "VortexDrill" or "NebulaDrill" or "SolarFlareDrill" or "StardustDrill" => 225,
        "Drax" or "ShroomiteDiggingClaw" => 200,
        "CnadyCanePickaxe" => 55,
        // Hardmode ore drills and Chlorophyte mining tools (vanilla Item.pick).
        "CobaltDrill" => 110,
        "PalladiumDrill" => 130,
        "MythrilDrill" => 150,
        "OrichalcumDrill" => 165,
        "AdamantiteDrill" => 180,
        "TitaniumDrill" => 190,
        "ChlorophytePickaxe" or "ChlorophyteDrill" => 200,
        _ => 0,
    };

    public static int GetAxePower(string? itemId) => itemId switch
    {
        "CopperAxe" => 35,
        "IronAxe" => 9,
        "TinAxe" => 8,
        "LeadAxe" => 10,
        "SilverAxe" => 10,
        "GoldAxe" => 11,
        "TungstenAxe" => 11,
        "PlatinumAxe" => 12,
        "Picksaw" => 125,
        "VortexAxe" or "NebulaAxe" or "SolarFlareAxe" or "StardustAxe" => 27,
        "PickaxeAxe" => 22,
        "SawtoothShark" => 14,
        "BloodLustCluster" => 15,
        "MoltenHamaxe" => 30,
        "VortexChainsaw" or "NebulaChainsaw" or "SolarFlareChainsaw" or "StardustChainsaw" => 27,
        "WarAxeoftheNight" => 15,
        "Drax" => 22,
        "ShroomiteDiggingClaw" => 25,
        "SpectreHamaxe" or "LunarHamaxeSolar" or "LunarHamaxeVortex" or "LunarHamaxeNebula" or "LunarHamaxeStardust" => 30,
        "ButchersChainsaw" => 30,
        "LucyTheAxe" => 30,
        "MeteorHamaxe" => 20,
        // Hardmode ore waraxes/chainsaws and Chlorophyte axe tools (vanilla Item.axe).
        "CobaltWaraxe" or "CobaltChainsaw" => 14,
        "PalladiumWaraxe" or "PalladiumChainsaw" => 15,
        "MythrilWaraxe" or "MythrilChainsaw" => 17,
        "OrichalcumWaraxe" or "OrichalcumChainsaw" => 18,
        "AdamantiteWaraxe" or "AdamantiteChainsaw" => 20,
        "TitaniumWaraxe" or "TitaniumChainsaw" => 21,
        "ChlorophyteGreataxe" or "ChlorophyteChainsaw" => 23,
        _ => 0,
    };

    public static int GetHammerPower(string? itemId) => itemId switch
    {
        "WoodenHammer" => 25,
        "CopperHammer" => 35,
        "IronHammer" => 40,
        "SilverHammer" => 45,
        "GoldHammer" => 55,
        "EbonwoodHammer" or "ShadewoodHammer" => 40,
        "RichMahoganyHammer" or "PalmWoodHammer" or "BorealWoodHammer" => 35,
        "PearlwoodHammer" => 55,
        "AshWoodHammer" => 45,
        "TinHammer" => 38,
        "LeadHammer" => 43,
        "TungstenHammer" => 50,
        "PlatinumHammer" => 59,
        "VortexHammer" or "NebulaHammer" or "SolarFlareHammer" or "StardustHammer" => 100,
        "TheBreaker" or "FleshGrinder" => 55,
        "MoltenHamaxe" => 70,
        "Pwnhammer" => 80,
        "SpectreHamaxe" => 90,
        "LunarHamaxeSolar" or "LunarHamaxeVortex" or "LunarHamaxeNebula" or "LunarHamaxeStardust" => 100,
        "MeteorHamaxe" => 60,
        "ChlorophyteWarhammer" or "ChlorophyteJackhammer" => 90,
        _ => 0,
    };

    public static (int RequiredPickPower, int BlockHp) GetBlockStats(string blockId) => blockId switch
    {
        "Dirt" or "Grass" or "Sand" or "Snow" or "Mud" or "Leaves" or "Wood" => (0, 35),
        "Sandstone" or "Ice" or "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock" or "Stone" => (35, 70),
        "CopperOre" or "IronOre" => (35, 70),
        "SilverOre" or "GoldOre" => (35, 100),
        // Vanilla Player.GetPickaxeDamage: tile 37 (Meteorite) requires pickaxe power 50.
        "Meteorite" => (50, 100),
        // Vanilla tile 370 (Meteorite Brick) has no pick-power threshold; 70 HP like Stone.
        "MeteoriteBrick" => (0, 70),
        // Vanilla Player.HasEnoughPickPowerToHurtTile thresholds: Cobalt/Palladium 100,
        // Mythril/Orichalcum 110, Adamantite/Titanium 150.
        "CobaltOre" or "PalladiumOre" => (100, 140),
        "MythrilOre" or "OrichalcumOre" => (110, 140),
        "AdamantiteOre" or "TitaniumOre" => (150, 160),
        "Obsidian" or "Hellstone" => (55, 140),
        "WoodPlatform" or "GoldenPlatform" or "MinecartTrack" or "PressureTrack" or "BoosterTrack" => (0, 35),
        "TallGrass" or "YellowMarigold" or "SkyBlueFlower" or "JungleRose" or "Vines" or "JungleVines" or "MushroomPlants" or "AshPlants" or "Larva" => (0, 1),
        _ => (0, 50),
    };

    public override void _Ready()
    {
        base._Ready();
        _crackMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.08f, 0.08f, 0.10f, 0.0f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            NoDepthTest = false,
        };
        _crackOverlay = new MeshInstance3D
        {
            Name = "MiningCrackOverlay",
            Visible = false,
            Mesh = new BoxMesh { Size = Vector3.One * (Constants.BlockSize * 1.03f) },
            MaterialOverride = _crackMat,
        };
        AddChild(_crackOverlay);
    }

    public override void _Process(double delta)
    {
        _clock += (float)delta;
        if (_damaged.Count == 0) return;

        List<Vector3I>? expired = null;
        foreach (var (pos, st) in _damaged)
        {
            if (_clock - st.LastHitSeconds > 4.5f)
            {
                expired ??= new();
                expired.Add(pos);
            }
        }
        if (expired != null)
        {
            foreach (var pos in expired)
            {
                _damaged.Remove(pos);
                if (_activeCrackPos == pos)
                {
                    _activeCrackPos = null;
                    _crackOverlay.Visible = false;
                }
            }
        }
    }

    /// <summary>
    /// Apply one pickaxe strike to a voxel. Returns true if the block broke, false if still cracking
    /// or if the tool lacks the required pickaxe power.
    /// </summary>
    public bool StrikeBlock(VoxelTerrain terrain, Vector3I voxelPos, string blockId, string toolId, out bool insufficientPower)
    {
        insufficientPower = false;
        var (reqPower, hp) = GetBlockStats(blockId);
        int power = Math.Max(GetPickaxePower(toolId), GetAxePower(toolId));

        SoundManager.PlayDig(blockId, terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f));

        if (power < reqPower)
        {
            insufficientPower = true;
            return false;
        }

        int hitDamage = Math.Max(35, power);
        if (!_damaged.TryGetValue(voxelPos, out var state))
        {
            state = new BlockDamageState();
            _damaged[voxelPos] = state;
        }
        state.Damage += hitDamage;
        state.LastHitSeconds = _clock;

        if (state.Damage >= hp)
        {
            _damaged.Remove(voxelPos);
            if (_activeCrackPos == voxelPos)
            {
                _activeCrackPos = null;
                _crackOverlay.Visible = false;
            }
            return true;
        }

        // Show progressive 3D crack darkening overlay
        float ratio = Mathf.Clamp((float)state.Damage / hp, 0.15f, 0.85f);
        _activeCrackPos = voxelPos;
        _crackOverlay.GlobalPosition = terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        _crackMat.AlbedoColor = new Color(0.05f, 0.05f, 0.08f, ratio * 0.62f);
        _crackOverlay.Visible = true;
        return false;
    }

    public int GetBlockDamage(Vector3I voxelPos) =>
        _damaged.TryGetValue(voxelPos, out var st) ? st.Damage : 0;
}
