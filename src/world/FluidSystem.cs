using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.world;

public enum FluidType
{
    None,
    Water,
    Lava,
    Honey,
}

/// <summary>
/// Manages 3D Water, Lava, and Honey bodies (ponds, underground lakes, Underworld lava sea),
/// fluid-to-fluid mixing (Water + Lava -> Obsidian), buoyancy, drowning oxygen drain,
/// lava burn damage, and honey regeneration.
/// </summary>
public partial class FluidSystem : Node3D
{
    public sealed record FluidVolume(string Name, FluidType Type, Aabb Bounds, MeshInstance3D? Mesh);

    private readonly List<FluidVolume> _volumes = new();
    private float _lavaTickTimer;
    private float _honeyTickTimer;
    private float _drownTickTimer;
    private FluidType _lastPlayerFluid = FluidType.None;

    public IReadOnlyList<FluidVolume> Volumes => _volumes;

    public void AddFluidBox(string name, int fluidType, Vector3 center, Vector3 size) =>
        AddVolume(name, (FluidType)fluidType, center, size);

    public int GetFluidTypeAt(Vector3 worldPos) => (int)GetFluidAt(worldPos);

    public string MixFluids(int a, int b) => CombineFluids((FluidType)a, (FluidType)b) ?? string.Empty;

    public FluidVolume AddVolume(string name, FluidType type, Vector3 center, Vector3 size)
    {
        var bounds = new Aabb(center - size * 0.5f, size);
        Color col = type switch
        {
            FluidType.Lava => new Color(0.98f, 0.34f, 0.08f, 0.88f),
            FluidType.Honey => new Color(0.95f, 0.72f, 0.14f, 0.82f),
            _ => new Color(0.14f, 0.52f, 0.92f, 0.62f),
        };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = col,
            Roughness = type == FluidType.Honey ? 0.32f : 0.12f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        if (type == FluidType.Lava)
        {
            mat.EmissionEnabled = true;
            mat.Emission = new Color(1f, 0.32f, 0.05f);
            mat.EmissionEnergyMultiplier = 1.6f;
        }
        var mesh = new MeshInstance3D
        {
            Name = name,
            Position = center,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(mesh);

        if (type == FluidType.Lava)
        {
            mesh.AddChild(new OmniLight3D
            {
                LightColor = new Color(1f, 0.42f, 0.12f),
                LightEnergy = 2.2f,
                OmniRange = Math.Max(size.X, size.Z) + 4f,
                ShadowEnabled = false,
            });
        }

        var vol = new FluidVolume(name, type, bounds, mesh);
        _volumes.Add(vol);
        return vol;
    }

    public FluidType GetFluidAt(Vector3 worldPos)
    {
        // Underworld global lava sea deep below the caverns
        if (worldPos.Y < -85f)
            return FluidType.Lava;

        foreach (var v in _volumes)
        {
            if (v.Bounds.HasPoint(worldPos))
                return v.Type;
        }
        return FluidType.None;
    }

    /// <summary>Classic Terraria liquid mixing: Water + Lava -> Obsidian, Water + Honey -> HoneyBlock, Lava + Honey -> CrispyHoney.</summary>
    public static string? CombineFluids(FluidType a, FluidType b)
    {
        if (a == b || a == FluidType.None || b == FluidType.None) return null;
        if ((a == FluidType.Water && b == FluidType.Lava) || (a == FluidType.Lava && b == FluidType.Water))
            return "Obsidian";
        if ((a == FluidType.Water && b == FluidType.Honey) || (a == FluidType.Honey && b == FluidType.Water))
            return "HoneyBlock";
        if ((a == FluidType.Lava && b == FluidType.Honey) || (a == FluidType.Honey && b == FluidType.Lava))
            return "CrispyHoneyBlock";
        return null;
    }

    /// <summary>Apply fluid physics &amp; status effects to the player every physics tick.</summary>
    public FluidType ProcessPlayerFluid(Player player, float dt)
    {
        var bodyFluid = GetFluidAt(player.GlobalPosition);
        var headFluid = GetFluidAt(player.GlobalPosition + Vector3.Up * 0.55f);

        if (bodyFluid != FluidType.None && _lastPlayerFluid == FluidType.None)
            SoundManager.PlaySplash();
        _lastPlayerFluid = bodyFluid;

        // Breath / Oxygen meter (0..200)
        if (headFluid == FluidType.Water || headFluid == FluidType.Honey)
        {
            player.Breath = Math.Max(0f, player.Breath - dt * 28f);
            if (player.Breath <= 0f)
            {
                _drownTickTimer += dt;
                if (_drownTickTimer >= 0.8f)
                {
                    _drownTickTimer = 0f;
                    player.TakeDamage(10, Vector3.Zero, 0f, DamageType.Fall);
                }
            }
        }
        else
        {
            player.Breath = Math.Min(Player.MaxBreath, player.Breath + dt * 95f);
            _drownTickTimer = 0f;
        }

        // Lava burn damage
        if (bodyFluid == FluidType.Lava)
        {
            _lavaTickTimer += dt;
            if (_lavaTickTimer >= 0.75f)
            {
                _lavaTickTimer = 0f;
                player.TakeDamage(35, Vector3.Up, 3f, DamageType.Lava);
            }
        }
        else
        {
            _lavaTickTimer = 0f;
        }

        // Honey healing regeneration
        if (bodyFluid == FluidType.Honey && player.Health < player.EffectiveMaxHealth)
        {
            _honeyTickTimer += dt;
            if (_honeyTickTimer >= 0.5f)
            {
                _honeyTickTimer = 0f;
                player.Health = Math.Min(player.EffectiveMaxHealth, player.Health + 1);
            }
        }
        else
        {
            _honeyTickTimer = 0f;
        }

        return bodyFluid;
    }
}
