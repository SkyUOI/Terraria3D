using System;
using Godot;
using Terraria3D.audio;

namespace Terraria3D.items;

/// <summary>
/// Implements vanilla Terraria special equipment mechanics in 3D:
/// - Grappling Hook (raycast latch + 3D chain beam + smooth reel pull)
/// - Slime Mount (bouncy blue mount model beneath player + high jump)
/// - Shadow Orb Light Pet (glowing floating light orb following player)
/// </summary>
public partial class SpecialEquipmentController : Node3D
{
    public Player Player { get; set; } = null!;

    // Grappling Hook state
    public bool IsGrappling { get; private set; }
    public Vector3 GrappleAnchor { get; private set; }
    private MeshInstance3D _hookChainMesh = null!;
    private MeshInstance3D _hookTipMesh = null!;

    // Mount state
    public bool IsMounted { get; private set; }
    private MeshInstance3D _slimeMountMesh = null!;

    // Light Pet state
    private Node3D _lightPetNode = null!;
    private float _petClock;

    public override void _Ready()
    {
        base._Ready();

        // 1. Grappling Hook 3D chain & claw
        _hookChainMesh = new MeshInstance3D
        {
            Name = "GrappleChain",
            Visible = false,
            Mesh = new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 1.0f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.58f, 0.64f), Metallic = 0.7f, Roughness = 0.35f },
        };
        _hookTipMesh = new MeshInstance3D
        {
            Name = "GrappleTip",
            Visible = false,
            Mesh = new SphereMesh { Radius = 0.14f, Height = 0.28f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.85f, 0.90f), Metallic = 0.8f, Roughness = 0.25f },
        };
        AddChild(_hookChainMesh);
        AddChild(_hookTipMesh);

        // 2. Slime Mount visual
        _slimeMountMesh = new MeshInstance3D
        {
            Name = "SlimeMount",
            Visible = false,
            Mesh = new SphereMesh { Radius = 0.65f, Height = 0.95f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.18f, 0.58f, 0.98f, 0.76f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.14f,
            },
        };
        AddChild(_slimeMountMesh);

        // 3. Shadow Orb Light Pet
        _lightPetNode = new Node3D { Name = "ShadowOrbPet", Visible = false };
        _lightPetNode.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.66f, 0.36f, 0.96f, 0.85f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                EmissionEnabled = true,
                Emission = new Color(0.62f, 0.30f, 0.98f),
                EmissionEnergyMultiplier = 2.2f,
            },
        });
        _lightPetNode.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.75f, 0.52f, 1.0f),
            LightEnergy = 2.4f,
            OmniRange = 11.0f,
            ShadowEnabled = false,
        });
        AddChild(_lightPetNode);
    }

    public bool TryFireHook(Camera3D camera, VoxelTerrain? terrain)
    {
        if (Player == null || camera == null) return false;
        if (!HasItemOrEquip(Player.Equipment.Hook, "GrapplingHook")) return false;

        Vector3 origin = camera.GlobalPosition;
        Vector3 dir = -camera.GlobalBasis.Z.Normalized();
        Vector3? hitPoint = null;

        if (terrain != null)
        {
            var tool = terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3 localOrigin = terrain.ToLocal(origin);
                Vector3 localDir = (terrain.ToLocal(origin + dir) - localOrigin).Normalized();
                var hit = tool.Raycast(localOrigin, localDir, 36f); // 18m = 36 blocks
                if (hit != null)
                    hitPoint = terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f);
            }
        }

        if (hitPoint == null) return false;

        IsGrappling = true;
        GrappleAnchor = hitPoint.Value;
        _hookChainMesh.Visible = true;
        _hookTipMesh.Visible = true;
        _hookTipMesh.GlobalPosition = GrappleAnchor;
        SoundManager.Play("Tink_0", -4f);
        return true;
    }

    public void ReleaseHook()
    {
        IsGrappling = false;
        _hookChainMesh.Visible = false;
        _hookTipMesh.Visible = false;
    }

    public bool ToggleMount()
    {
        if (Player == null) return false;
        if (!IsMounted && !HasItemOrEquip(Player.Equipment.Mount, "SlimySaddle")) return false;
        IsMounted = !IsMounted;
        _slimeMountMesh.Visible = IsMounted;
        SoundManager.Play(IsMounted ? "Double_Jump" : "Menu_Close", -4f);
        return IsMounted;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float dt = (float)delta;

        // 1. Update Grapple Pull & Chain visual
        if (IsGrappling)
        {
            Vector3 toAnchor = GrappleAnchor - Player.GlobalPosition;
            float dist = toAnchor.Length();
            if (dist < 1.35f)
            {
                Player.Velocity = Vector3.Zero;
                ReleaseHook();
            }
            else
            {
                Player.Velocity = toAnchor.Normalized() * 14.5f;
                Vector3 mid = (Player.GlobalPosition + GrappleAnchor) * 0.5f;
                _hookChainMesh.GlobalPosition = mid;
                _hookChainMesh.Scale = new Vector3(1f, dist, 1f);
                Vector3 up = toAnchor.Normalized();
                Vector3 side = Math.Abs(up.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up;
                _hookChainMesh.GlobalBasis = Basis.LookingAt(side, up);
                _hookTipMesh.GlobalPosition = GrappleAnchor;
            }
        }

        // 2. Update Slime Mount visual
        if (IsMounted)
            _slimeMountMesh.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.72f;

        // 3. Update Shadow Orb Light Pet
        bool hasLightPet = HasItemOrEquip(Player.Equipment.LightPet, "ShadowOrb");
        _lightPetNode.Visible = hasLightPet;
        if (hasLightPet)
        {
            _petClock += dt;
            Vector3 target = Player.GlobalPosition + new Vector3(Mathf.Cos(_petClock * 1.4f) * 1.3f, 1.25f + Mathf.Sin(_petClock * 2.5f) * 0.18f, Mathf.Sin(_petClock * 1.4f) * 1.3f);
            if (_lightPetNode.GlobalPosition.DistanceSquaredTo(target) > 400f)
                _lightPetNode.GlobalPosition = target;
            else
                _lightPetNode.GlobalPosition = _lightPetNode.GlobalPosition.Lerp(target, dt * 5f);
        }
    }

    private bool HasItemOrEquip(ItemStack equipSlot, string itemId) =>
        (!equipSlot.IsEmpty && equipSlot.ItemId == itemId) || Player.Inventory.HasItem(itemId, 1);
}
