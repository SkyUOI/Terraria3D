using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

public partial class MiningSystem
{
    private readonly record struct FurnitureKey(Vector3I Pos, string Id);

    private readonly Dictionary<FurnitureKey, BlockDamageState> _furnitureDamaged = new();
    private readonly Dictionary<FurnitureKey, List<MeshInstance3D>> _furnitureCrackMeshes = new();
    private readonly StandardMaterial3D?[,] _furnitureCrackMaterials = new StandardMaterial3D?[4, 4];

    public int FurnitureCrackOverlayCount => _furnitureCrackMeshes.Count;

    /// <summary>
    /// Vanilla Item.createTile values for placed furniture models whose tile ID has
    /// non-default GetPickaxeDamage rules (power gates, multipliers or tileNoFail).
    /// All other furniture tiles use the generic pickPower damage branch. Tile 695
    /// altar replicas are Main.tileHammer and use the hammer-only path; tile 26
    /// CrimsonAltar floor models remain on the generic branch until the real-altar
    /// station route is unified.
    /// </summary>
    /// <summary>
    /// Canonical vanilla TileID lookup for placed crafting/altar stations (0 for unknown).
    /// Shared by PlacedStation and WiringSystem so tile ID tables never drift.
    /// </summary>
    public static int GetPlacedStationTileType(string? stationId) => stationId switch
    {
        "WorkBench" => 18,
        "Furnace" => 17,
        "IronAnvil" => 16,
        "MythrilAnvil" or "OrichalcumAnvil" => 134,
        "AdamantiteForge" or "TitaniumForge" => 133,
        "Hellforge" => 77,
        "LunarCraftingStation" => 412,
        "WarTable" => 464,
        "WarTableBanner" => 465,
        "LihzahrdAltar" => 237,
        "DemonAltar" or "CrimsonAltar" => 26,
        _ => 0,
    };

    public static int FurnitureMiningTileId(string? furnitureId) => furnitureId switch
    {
        "Hellforge" => 77,
        "Coral" => 81,
        "CrossGraveMarker" or "GraveMarker" or "Gravestone" or "Headstone" or "Obelisk" or
            "RichGravestone1" or "RichGravestone2" or "RichGravestone3" or "RichGravestone4" or
            "RichGravestone5" or "Tombstone" => 85,
        "CrystalShard" => 129,
        "FlameTrap" or "SpearTrap" or "SpikyBallTrap" or "SuperDartTrap" or "VenomDartTrap" => 137,
        "LihzahrdAltar" => 237,
        "JunoniaShell" or "LightningWhelkShell" or "Seashell" or "Starfish" or "TulipShell" => 324,
        "RollingCactus" => 484,
        "AntlionEggs" => 485,
        "Boulder" => 138,
        "BouncyBoulder" => 664,
        "LifeCrystalBoulder" => 665,
        "RainbowBoulder" => 711,
        "Poulder" => 712,
        "LavaBoulder" => 713,
        "SpiderBoulder" => 714,
        "Ghoulder" => 715,
        "BoulderThatSpawnsPet" => 716,
        "TNTBarrel" => 654,
        "Book" or "WaterBoltBook" => 50,
        "SwordShrinePedestal" => 187,
        "DemonAltarReplica" or "CrimsonAltarReplica" => 695,
        _ => 0,
    };

    public static bool IsHammerOnlyFurniture(string? furnitureId) =>
        IsHammerTile(FurnitureMiningTileId(furnitureId));

    /// <summary>
    /// Vanilla Player.PickTile_DetermineDamage + GetPickaxeDamage for placed furniture.
    /// Special tiles reuse the generated vanilla formula (Hellforge 65-power Underworld
    /// gate, LihzahrdAltar 210-power gate, tile 85, tileNoFail, tile 137 trap style gates),
    /// and ordinary furniture uses pickPower with the For the Worthy 2x multiplier.
    /// </summary>
    public static int GetPickaxeDamageForFurniture(string? furnitureId, int pickPower,
        in MiningHitContext context)
    {
        if (string.IsNullOrEmpty(furnitureId) || pickPower <= 0) return 0;
        int tileId = FurnitureMiningTileId(furnitureId);
        if (IsHammerTile(tileId)) return 0;
        if (tileId > 0)
        {
            int trapStyle = furnitureId switch
            {
                "SuperDartTrap" => 1,
                "FlameTrap" => 2,
                "SpikyBallTrap" => 3,
                "SpearTrap" => 4,
                "VenomDartTrap" => 5,
                _ => 0,
            };
            return GetPickaxeDamage(tileId, pickPower, context, trapStyle);
        }
        int damage = pickPower;
        if (context.GetGoodWorld) damage *= 2;
        return damage;
    }

    /// <summary>
    /// Apply one pickaxe strike to a placed floor furniture model using vanilla
    /// GetPickaxeDamage and HitTile 100-point accumulation (TTL 60 + per-strike decay).
    /// Returns true when the strike dealt damage; <paramref name="broke"/> is true once
    /// accumulated damage reaches 100 and the cached hit state has been cleared.
    /// </summary>
    public bool StrikePlacedFurniture(VoxelTerrain? terrain, Vector3I pos, string furnitureId,
        int pickPower, out bool broke, out bool insufficientPower, Aabb? bounds = null,
        Node3D? source = null)
    {
        broke = false;
        insufficientPower = false;
        if (string.IsNullOrEmpty(furnitureId) || pickPower <= 0) return false;
        int damage = GetPickaxeDamageForFurniture(furnitureId, pickPower,
            MiningHitContext.ForVoxel(pos));
        if (damage <= 0)
        {
            insufficientPower = true;
            return false;
        }
        return ApplyFurnitureStrike(terrain, pos, furnitureId, damage, out broke,
            out insufficientPower, bounds, source);
    }

    /// <summary>
    /// Apply one hammer strike to a Main.tileHammer placed furniture model (tile 695
    /// altar replicas) using vanilla hammerPower damage with 100-point HitTile state.
    /// </summary>
    public bool StrikePlacedHammerFurniture(VoxelTerrain? terrain, Vector3I pos, string furnitureId,
        int hammerPower, out bool broke, out bool insufficientPower, Aabb? bounds = null,
        Node3D? source = null)
    {
        broke = false;
        insufficientPower = false;
        if (string.IsNullOrEmpty(furnitureId) || hammerPower <= 0) return false;
        if (FurnitureMiningTileId(furnitureId) != 695) return false;
        return ApplyFurnitureStrike(terrain, pos, furnitureId, hammerPower, out broke,
            out insufficientPower, bounds, source);
    }

    private bool ApplyFurnitureStrike(VoxelTerrain? terrain, Vector3I pos, string furnitureId,
        int damage, out bool broke, out bool insufficientPower, Aabb? bounds, Node3D? source)
    {
        broke = false;
        insufficientPower = false;
        if (string.IsNullOrEmpty(furnitureId) || damage <= 0) return false;
        var key = new FurnitureKey(pos, furnitureId);
        if (!_furnitureDamaged.TryGetValue(key, out BlockDamageState? state))
        {
            state = new BlockDamageState
            {
                CrackStyle = NextCrackStyle(),
                Crackable = true,
            };
            _furnitureDamaged[key] = state;
        }
        state.Damage += damage;
        state.TimeToLive = 60;
        broke = state.Damage >= 100;
        if (broke)
        {
            _furnitureDamaged.Remove(key);
            RemoveFurnitureCrackOverlay(key);
        }
        else
        {
            SyncFurnitureCrackOverlay(terrain, key, state, bounds, source);
        }
        if (terrain != null) PruneAfterStrike(terrain);
        else PruneFurnitureAfterStrike(null);
        if (!broke && _furnitureDamaged.TryGetValue(key, out state))
            SyncFurnitureCrackOverlay(terrain, key, state, null, source);
        return true;
    }

    private StandardMaterial3D? FurnitureCrackMaterial(int style, int stage)
    {
        style = Mathf.Clamp(style, 0, 3);
        stage = Mathf.Clamp(stage, 0, 3);
        if (_furnitureCrackMaterials[style, stage] is { } existing) return existing;
        var texture = _crackTextures[style, stage];
        if (texture == null) return null;
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = new Color(0f, 0f, 0f, 1f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Back,
            NoDepthTest = false,
            RenderPriority = 1,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = Vector3.One * (1f / Constants.BlockSize),
        };
        _furnitureCrackMaterials[style, stage] = material;
        return material;
    }

    private void SyncFurnitureCrackOverlay(VoxelTerrain? terrain, FurnitureKey key,
        BlockDamageState state, Aabb? bounds, Node3D? source)
    {
        int stage = CrackStageForDamage(state.Damage);
        if (stage < 0)
        {
            RemoveFurnitureCrackOverlay(key);
            state.CrackStage = -1;
            return;
        }
        var material = FurnitureCrackMaterial(state.CrackStyle, stage);
        if (material == null)
        {
            state.CrackStage = stage;
            return;
        }
        if (!_furnitureCrackMeshes.TryGetValue(key, out List<MeshInstance3D>? meshes))
        {
            meshes = new List<MeshInstance3D>();
            _furnitureCrackMeshes[key] = meshes;
        }
        if (source != null && GodotObject.IsInstanceValid(source))
        {
            foreach (MeshInstance3D mesh in CollectVisibleMeshInstances(source))
            {
                if (!meshes.Contains(mesh)) meshes.Add(mesh);
                mesh.MaterialOverlay = material;
            }
        }
        for (int i = meshes.Count - 1; i >= 0; i--)
        {
            MeshInstance3D mesh = meshes[i];
            if (!GodotObject.IsInstanceValid(mesh) ||
                (source != null && GodotObject.IsInstanceValid(source) && !source.IsAncestorOf(mesh)))
            {
                if (GodotObject.IsInstanceValid(mesh) && mesh.MaterialOverlay == material)
                    mesh.MaterialOverlay = null;
                meshes.RemoveAt(i);
                continue;
            }
            if (mesh.MaterialOverlay != material) mesh.MaterialOverlay = material;
        }
        state.CrackStage = stage;
    }

    private static List<MeshInstance3D> CollectVisibleMeshInstances(Node3D source)
    {
        var result = new List<MeshInstance3D>();
        void Walk(Node current)
        {
            if (current is MeshInstance3D { Mesh: not null, Visible: true } mesh)
                result.Add(mesh);
            foreach (Node child in current.GetChildren()) Walk(child);
        }
        Walk(source);
        return result;
    }

    private void RemoveFurnitureCrackOverlay(FurnitureKey key)
    {
        if (!_furnitureCrackMeshes.Remove(key, out List<MeshInstance3D>? meshes)) return;
        foreach (MeshInstance3D mesh in meshes)
        {
            if (GodotObject.IsInstanceValid(mesh)) mesh.MaterialOverlay = null;
        }
    }

    /// <summary>Clear all transient furniture hit/crack state (late join/world reset).</summary>
    public void ClearAllFurnitureHits()
    {
        if (_furnitureCrackMeshes.Count > 0)
        {
            var keys = new List<FurnitureKey>(_furnitureCrackMeshes.Keys);
            foreach (FurnitureKey key in keys) RemoveFurnitureCrackOverlay(key);
        }
        _furnitureDamaged.Clear();
    }

    private void PruneFurnitureAfterStrike(VoxelTerrain? terrain)
    {
        if (_furnitureDamaged.Count == 0) return;
        List<FurnitureKey>? expired = null;
        foreach (var (key, state) in _furnitureDamaged)
        {
            if (state.TimeToLive <= 1)
            {
                (expired ??= new()).Add(key);
                continue;
            }
            state.TimeToLive--;
            ApplyStrikeDecay(state);
            if (state.Damage < 0)
            {
                (expired ??= new()).Add(key);
                continue;
            }
            SyncFurnitureCrackOverlay(terrain, key, state, null, null);
        }
        if (expired == null) return;
        foreach (FurnitureKey key in expired)
        {
            _furnitureDamaged.Remove(key);
            RemoveFurnitureCrackOverlay(key);
        }
    }

    public int GetFurnitureDamage(Vector3I pos, string furnitureId) =>
        _furnitureDamaged.TryGetValue(new FurnitureKey(pos, furnitureId), out var state)
            ? state.Damage
            : 0;

    public int GetFurnitureTimeToLive(Vector3I pos, string furnitureId) =>
        _furnitureDamaged.TryGetValue(new FurnitureKey(pos, furnitureId), out var state)
            ? state.TimeToLive
            : 0;

    public int GetFurnitureCrackStage(Vector3I pos, string furnitureId) =>
        _furnitureDamaged.TryGetValue(new FurnitureKey(pos, furnitureId), out var state)
            ? state.CrackStage
            : -1;

    public bool HasFurnitureCrackOverlay(Vector3I pos, string furnitureId) =>
        _furnitureCrackMeshes.ContainsKey(new FurnitureKey(pos, furnitureId));

    public void ClearFurnitureDamage(Vector3I pos, string furnitureId)
    {
        var key = new FurnitureKey(pos, furnitureId);
        _furnitureDamaged.Remove(key);
        RemoveFurnitureCrackOverlay(key);
    }
}
