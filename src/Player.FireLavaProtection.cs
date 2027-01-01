using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 fire/lava protection accessories:
/// - fireWalk (Player.UpdateEquips): hot tiles (Meteorite, Hellstone, HellstoneBrick,
///   AncientHellstoneBrick, CrispyHoneyBlock) do not apply Burning buff 67.
/// - Lava Charm / Lava Waders / Terraspark Boots / Magma Skull / Molten Skull Rose /
///   Molten Charm: lavaMax += 420 ticks (7 s) per source.
/// - Obsidian Rose / Obsidian Skull Rose / Molten Skull Rose / Lava Waders / Terraspark:
///   lavaRose -> lava damage 80 -> 35, On Fire! 420 -> 210 ticks.
/// - Water Walking Boots / Obsidian Water Walking Boots: waterWalk2 (water/honey only).
///   Lava Waders / Terraspark Boots: waterWalk (all liquids including lava).
/// - Vanilla Player.Update lavaTime/lavaMax charge: fills while out of lava (or lavaImmune),
///   drains while in lava, then 40-tick Lava immunity cooldown damage.
/// </summary>
public partial class Player
{
    public const string BurningBuffId = "Burning";
    public const float BurningBuffDurationSeconds = 20f / 60f;
    public const int LavaMaxPerAccessory = 420;
    public const int LavaBaseDamage = 80;
    public const int LavaRoseDamage = 35;
    public const int AshWoodLavaDamage = 40;
    public const float LavaBaseOnFireSeconds = 420f / 60f;
    public const float LavaRoseOnFireSeconds = 210f / 60f;
    public const int HotTileContactBuffTicks = 20;

    private bool _lavaInitialized;
    private float _lavaTickAccumulator;
    private int _lavaHurtCooldownTicks;

    public int LavaTimeTicks { get; private set; }
    public int LavaMaxTicks
    {
        get
        {
            int max = 0;
            if (Equipment.HasAccessory("LavaCharm")) max += LavaMaxPerAccessory;
            if (Equipment.HasAccessory("LavaWaders")) max += LavaMaxPerAccessory;
            if (Equipment.HasAccessory("TerrasparkBoots")) max += LavaMaxPerAccessory;
            if (Equipment.HasAccessory("LavaSkull")) max += LavaMaxPerAccessory;
            if (Equipment.HasAccessory("MoltenSkullRose")) max += LavaMaxPerAccessory;
            if (Equipment.HasAccessory("MoltenCharm")) max += LavaMaxPerAccessory;
            return max;
        }
    }

    public bool FireWalkActive => Buffs.HasBuff("ObsidianSkin") ||
        Equipment.HasAccessory("ObsidianSkull") || Equipment.HasAccessory("ObsidianShield") ||
        Equipment.HasAccessory("AnkhShield") || Equipment.HasAccessory("MoltenCharm") ||
        Equipment.HasAccessory("LavaSkull") || Equipment.HasAccessory("ObsidianSkullRose") ||
        Equipment.HasAccessory("MoltenSkullRose") || Equipment.HasAccessory("LavaWaders") ||
        Equipment.HasAccessory("TerrasparkBoots") || Equipment.HasAccessory("ObsidianWaterWalkingBoots") ||
        Equipment.HasAccessory("ObsidianHorseshoe") || Equipment.HasAccessory("SilverShield") ||
        Equipment.HasMoltenSet;

    public bool LavaRoseActive => Equipment.HasAccessory("ObsidianRose") ||
        Equipment.HasAccessory("ObsidianSkullRose") || Equipment.HasAccessory("MoltenSkullRose") ||
        Equipment.HasAccessory("LavaWaders") || Equipment.HasAccessory("TerrasparkBoots");

    /// <summary>Vanilla waterWalk (buff 15, Lava Waders, Terraspark Boots): supports lava too.</summary>
    public bool SupportsLavaWalkingSurface => !_gravityFlipped &&
        (Buffs.HasBuff("WaterWalking") || Equipment.HasAccessory("LavaWaders") ||
         Equipment.HasAccessory("TerrasparkBoots"));

    /// <summary>Vanilla waterWalk || waterWalk2: Boots support water/honey; Lava Waders/Terraspark all liquids.</summary>
    public bool SupportsWaterWalkingSurface => !_gravityFlipped &&
        (SupportsLavaWalkingSurface || Equipment.HasAccessory("WaterWalkingBoots") ||
         Equipment.HasAccessory("ObsidianWaterWalkingBoots"));

    public int HotBlockBurnRefreshCount { get; private set; }

    public void ResetLavaProtectionState()
    {
        _lavaInitialized = false;
        _lavaTickAccumulator = 0f;
        _lavaHurtCooldownTicks = 0;
        LavaTimeTicks = 0;
    }

    /// <summary>Deterministic test hook: full lava protection charge and no cooldown.</summary>
    public void ResetLavaProtectionForTest()
    {
        _lavaInitialized = true;
        _lavaTickAccumulator = 0f;
        _lavaHurtCooldownTicks = 0;
        LavaTimeTicks = LavaMaxTicks;
    }

    public void SetLavaTimeTicksForTest(int ticks)
    {
        _lavaInitialized = true;
        LavaTimeTicks = Math.Clamp(ticks, 0, LavaMaxTicks);
    }

    /// <summary>
    /// Vanilla Player.Update lavaTime/lavaMax + Lava immunity cooldown. Called each Fluid tick.
    /// Returns number of lava damage applications.
    /// </summary>
    public int ProcessLavaContact(bool inLava, float delta)
    {
        if (delta <= 0f) return 0;
        if (!_lavaInitialized)
        {
            _lavaInitialized = true;
            LavaTimeTicks = LavaMaxTicks;
        }
        if (LavaTimeTicks > LavaMaxTicks) LavaTimeTicks = LavaMaxTicks;

        _lavaTickAccumulator += delta * 60f;
        int ticks = (int)MathF.Floor(_lavaTickAccumulator + 1e-4f);
        _lavaTickAccumulator -= ticks;
        if (ticks <= 0) return 0;
        ticks = Math.Min(ticks, 3600);

        int events = 0;
        bool lavaImmune = IsLavaImmune;
        for (int t = 0; t < ticks; t++)
        {
            if (_lavaHurtCooldownTicks > 0) _lavaHurtCooldownTicks--;
            if (inLava && !lavaImmune)
            {
                if (LavaTimeTicks > 0)
                {
                    LavaTimeTicks--;
                }
                else if (_lavaHurtCooldownTicks <= 0)
                {
                    bool ashWood = Equipment.HasAshWoodSet;
                    int damage = LavaRoseActive ? LavaRoseDamage :
                        (ashWood ? AshWoodLavaDamage : LavaBaseDamage);
                    float onFire = LavaRoseActive || ashWood ? LavaRoseOnFireSeconds : LavaBaseOnFireSeconds;
                    SetPendingDeathCause(VanillaDeathOtherLava);
                    int netDamage = ApplyDamageAmount(damage, Vector3.Up, 3f,
                        applyKnockback: true, setInvincibility: true);
                    ClearPendingDeathCause();
                    if (netDamage > 0)
                    {
                        _lavaHurtCooldownTicks = netDamage == 1 ? 20 : 40;
                        if (!IsDead) ApplyBuff("OnFire", onFire);
                        events++;
                    }
                }
            }
            else
            {
                if (LavaTimeTicks < LavaMaxTicks) LavaTimeTicks++;
            }
        }
        return events;
    }

    /// <summary>Deterministic test hook: simulate lava contact for an exact duration.</summary>
    public int AdvanceLavaContactForTest(bool inLava, float seconds) =>
        ProcessLavaContact(inLava, seconds);

    /// <summary>
    /// Vanilla Collision.HurtTiles / ApplyTouchDamage hot blocks:
    /// TouchDamageHot tile IDs {37 Meteorite, 58 Hellstone, 76 HellstoneBrick,
    /// 684 AncientHellstoneBrick, 230 CrispyHoneyBlock}. Without fireWalk touching one
    /// refreshes Burning buff 67 for 20 ticks.
    /// </summary>
    private void UpdateHotTileContact(VoxelTool? sharedTool = null)
    {
        if (_main?.Terrain == null || IsDead) return;
        bool ownsTool = sharedTool == null;
        var tool = sharedTool ?? _main.Terrain.GetVoxelTool();
        if (tool == null) return;
        try
        {
            if (!TryFindTouchingHotBlock(tool)) return;
            if (FireWalkActive) return;
            Buffs.ApplyBuff(BurningBuffId, BurningBuffDurationSeconds, log: false);
            HotBlockBurnRefreshCount++;
        }
        finally
        {
            if (ownsTool) tool.Dispose();
        }
    }

    public void AdvanceHotTileContactForTest(int ticks)
    {
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            UpdateHotTileContact();
            Buffs.Process(1.0 / 60.0, this);
        }
    }

    private static bool IsHotTileId(int tileId) => tileId is 37 or 58 or 76 or 684 or 230;

    private bool TryFindTouchingHotBlock(VoxelTool tool)
    {
        if (_main?.Terrain == null || IsDead) return false;
        if (_main.FluidSystem?.PlayerShimmering == true) return false;
        var shapeNode = BodyShape;
        if (shapeNode == null || !GodotObject.IsInstanceValid(shapeNode)) return false;

        Vector3 center = _main.Terrain.ToLocal(shapeNode.GlobalPosition);
        float radiusWorld = 0.45f;
        float halfHeightWorld = GetFeetOffsetY();
        if (shapeNode.Shape is CapsuleShape3D capsule)
        {
            radiusWorld = capsule.Radius;
            halfHeightWorld = capsule.Height * 0.5f;
        }
        float radius = Math.Max(0.05f, radiusWorld / Constants.BlockSize);
        float halfHeight = Math.Max(radius, halfHeightWorld / Constants.BlockSize);
        float segmentHalf = Math.Max(0f, halfHeight - radius);
        float segMinY = center.Y - segmentHalf;
        float segMaxY = center.Y + segmentHalf;
        const float epsilon = 0.001f;
        int minX = Mathf.FloorToInt(center.X - radius - epsilon);
        int maxX = Mathf.FloorToInt(center.X + radius + epsilon);
        int minY = Mathf.FloorToInt(center.Y - halfHeight - epsilon);
        int maxY = Mathf.FloorToInt(center.Y + halfHeight + epsilon);
        int minZ = Mathf.FloorToInt(center.Z - radius - epsilon);
        int maxZ = Mathf.FloorToInt(center.Z + radius + epsilon);
        float radiusSq = radius * radius + 1e-4f;

        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    var cell = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    int tileId = Blocks.TileId(Blocks.Id(model));
                    if (!IsHotTileId(tileId)) continue;
                    float dx = Math.Max(0f, Math.Max(x - center.X, center.X - (x + 1f)));
                    float dz = Math.Max(0f, Math.Max(z - center.Z, center.Z - (z + 1f)));
                    float dy = Math.Max(0f, Math.Max(segMinY - (y + 1f), y - segMaxY));
                    if (dx * dx + dy * dy + dz * dz <= radiusSq)
                        return true;
                }
        return false;
    }
}
