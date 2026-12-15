using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Terraria Fishing System: casts a 3D bobber into a Water/Honey/Lava pool,
/// detects bites, and reels in fish &amp; crates into the player's inventory.
/// </summary>
public partial class FishingSystem : Node3D
{
    public bool IsLineCast { get; private set; }
    public bool HasBite { get; private set; }
    public FluidType ActiveFluid { get; private set; } = FluidType.None;
    public int TotalCatches { get; private set; }

    private MeshInstance3D _bobber = null!;
    private float _biteTimer;
    private Vector3 _bobberBasePos;

    public override void _Ready()
    {
        base._Ready();
        _bobber = new MeshInstance3D
        {
            Name = "FishingBobber",
            Visible = false,
            Mesh = new SphereMesh { Radius = 0.14f, Height = 0.28f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.22f, 0.22f), Roughness = 0.25f },
        };
        AddChild(_bobber);
    }

    public bool CastOrReel(Player player, Camera3D camera, FluidSystem? fluids)
    {
        if (IsLineCast)
            return ReelIn(player);

        Vector3 forward = -camera.GlobalBasis.Z.Normalized();
        Vector3 castPos = player.GlobalPosition + forward * 5.0f;
        FluidType fluid = fluids?.GetFluidAt(castPos) ?? FluidType.None;

        // Also check slightly below forward aim for surface ponds
        if (fluid == FluidType.None && fluids != null)
        {
            for (float d = 2f; d <= 10f; d += 1.5f)
            {
                Vector3 probe = player.GlobalPosition + forward * d + Vector3.Down * 0.8f;
                var f = fluids.GetFluidAt(probe);
                if (f != FluidType.None)
                {
                    castPos = probe;
                    fluid = f;
                    break;
                }
            }
        }

        if (fluid == FluidType.None)
            return false;

        IsLineCast = true;
        HasBite = false;
        ActiveFluid = fluid;
        _bobberBasePos = castPos;
        _bobber.GlobalPosition = castPos;
        _bobber.Visible = true;
        _biteTimer = 1.8f;
        SoundManager.PlaySplash();
        return true;
    }

    public void ForceBite()
    {
        if (!IsLineCast) return;
        HasBite = true;
        _biteTimer = 0f;
        SoundManager.PlaySplash();
    }

    public bool ReelIn(Player player)
    {
        if (!IsLineCast) return false;
        IsLineCast = false;
        _bobber.Visible = false;

        if (!HasBite) return false;
        HasBite = false;
        TotalCatches++;

        string reward = (GD.Randf()) switch
        {
            < 0.25f => "GoldenCrate",
            < 0.60f => "WoodenCrate",
            _ => "Bass",
        };
        player.Inventory.AddItem(reward, 1);
        SoundManager.PlayGrab();
        GD.Print($"[Fishing] Caught {reward}!");
        return true;
    }

    public override void _Process(double delta)
    {
        if (!IsLineCast) return;
        float dt = (float)delta;
        if (!HasBite)
        {
            _biteTimer -= dt;
            if (_biteTimer <= 0f)
            {
                HasBite = true;
                SoundManager.PlaySplash();
            }
        }
        float bob = HasBite ? -0.22f : Mathf.Sin((float)Time.GetTicksMsec() * 0.006f) * 0.06f;
        _bobber.GlobalPosition = _bobberBasePos + new Vector3(0f, bob, 0f);
    }
}
