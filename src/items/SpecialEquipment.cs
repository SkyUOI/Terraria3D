using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Implements vanilla Terraria special equipment mechanics in 3D:
/// - Grappling Hook (raycast latch + 3D chain beam + smooth reel pull)
/// - Slime Mount (bouncy blue mount model beneath player + high jump)
/// - Shadow Orb Light Pet (glowing floating light orb following player)
/// - Radio Thing (DontStarveShaderItem): vanilla monolith screen filter approximated as a
///   sepia-multiply viewport overlay while the item is equipped in an accessory slot
/// </summary>
public partial class SpecialEquipmentController : Node3D
{
    public Player Player { get; set; } = null!;

    // Grappling Hook state
    public bool IsGrappling { get; private set; }
    public Vector3 GrappleAnchor { get; private set; }
    public string ActiveHookKind { get; private set; } = "Standard";
    public bool AntiGravityHookActive => IsGrappling && ActiveHookKind == "AntiGravity";
    public bool AntiGravityHookTipVisible => _antiGravityHookTipSprite != null && _antiGravityHookTipSprite.Visible;
    public string AntiGravityHookTipSpriteName => _antiGravityHookTipSprite?.SpriteName ?? string.Empty;
    private MeshInstance3D _hookChainMesh = null!;
    private MeshInstance3D _hookTipMesh = null!;
    private Hd2dSprite? _antiGravityHookTipSprite;

    // Mount state
    public const float PirateShipFlightMaxTicks = 320f;
    public const float UfoSpeedMultiplier = 1.25f;
    public const float ScutlixSpeedMultiplier = 1.55f;
    public bool IsMounted { get; private set; }
    public string ActiveMountKind { get; private set; } = "Slime";
    public bool IsFlyingMount => IsMounted && ActiveMountKind is "PirateShip" or "UFO" or "WitchBroom" or "Reindeer";
    public bool IsUfoMount => IsMounted && ActiveMountKind == "UFO";
    public bool IsScutlixMount => IsMounted && ActiveMountKind == "Scutlix";
    public float PirateShipFlightTicks { get; private set; } = PirateShipFlightMaxTicks;
    public bool PirateShipThrusting { get; private set; }
    public bool PirateShipMountVisible => _pirateShipMountSprite != null && _pirateShipMountSprite.Visible;
    public string PirateShipMountSpriteName => _pirateShipMountSprite?.SpriteName ?? string.Empty;
    public int PirateShipMountFrameCount => _pirateShipMountSprite?.TotalFrames ?? 0;
    public const float PirateMinecartSpeedMultiplier = 1.55f;
    public bool IsMinecartMount => IsMounted && ActiveMountKind == "PirateMinecart";
    public bool PirateMinecartMountVisible => _pirateMinecartSprite != null && _pirateMinecartSprite.Visible;
    public string PirateMinecartMountSpriteName => _pirateMinecartSprite?.SpriteName ?? string.Empty;
    public int PirateMinecartMountFrameCount => _pirateMinecartSprite?.TotalFrames ?? 0;
    public bool UfoMountVisible => _ufoMountSprite != null && _ufoMountSprite.Visible;
    public string UfoMountSpriteName => _ufoMountSprite?.SpriteName ?? string.Empty;
    public int UfoMountFrameCount => _ufoMountSprite?.TotalFrames ?? 0;
    public bool ScutlixMountVisible => _scutlixMountSprite != null && _scutlixMountSprite.Visible;
    public string ScutlixMountSpriteName => _scutlixMountSprite?.SpriteName ?? string.Empty;
    public int ScutlixMountFrameCount => _scutlixMountSprite?.TotalFrames ?? 0;
    private MeshInstance3D _slimeMountMesh = null!;
    private Hd2dSprite? _pirateShipMountSprite;
    private Hd2dSprite? _pirateMinecartSprite;
    private Hd2dSprite? _ufoMountSprite;
    private Hd2dSprite? _scutlixMountSprite;

    // Light Pet state
    private Node3D _lightPetNode = null!;
    private float _petClock;

    // Radio Thing (vanilla monolith 733 shader) viewport overlay.
    private CanvasLayer? _radioOverlay;
    public bool RadioThingEffectActive => _radioOverlay?.Visible == true;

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
        // Anti-Gravity Hook (item 2800) authentic Projectile_446 claw at the latch point.
        _antiGravityHookTipSprite = new Hd2dSprite
        {
            Name = "AntiGravityHookTipSprite",
            SpriteName = "Projectile_446",
            TotalFrames = 1,
            SheetColumns = 1,
            SheetRows = 1,
            IdleFrame = 0,
            WalkFrameCount = 0,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -26f * 0.032f * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_antiGravityHookTipSprite);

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

        // The Black Spot (MountID.PirateShip = 44): vanilla Extra_166 sheet, 10 frames
        // (92x78 per frame, running frame delay 8 ticks -> 7.5 fps).
        _pirateShipMountSprite = new Hd2dSprite
        {
            Name = "PirateShipMount",
            SpriteName = "Extra_166",
            TotalFrames = 10,
            SheetColumns = 1,
            SheetRows = 10,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 10,
            AnimationFps = 7.5f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -78f * 0.032f * 0.5f,
            AlwaysAnimate = true,
            Visible = false,
        };
        AddChild(_pirateShipMountSprite);

        // Pirate Minecart (MountID.PirateMinecart = 35): vanilla Extra_127 sheet, 3 frames
        // (50x34 per frame, runningFrameDelay 12 ticks).
        _pirateMinecartSprite = new Hd2dSprite
        {
            Name = "PirateMinecartMount",
            SpriteName = "Extra_127",
            TotalFrames = 3,
            SheetColumns = 1,
            SheetRows = 3,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 3,
            AnimationFps = 8f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -34f * 0.032f * 0.5f,
            AlwaysAnimate = true,
            Visible = false,
        };
        AddChild(_pirateMinecartSprite);

        // Cosmic Car Key (MountID.UFO = 7): vanilla Mount_UFO 78x368 sheet, 8 frames
        // (78x46 per frame, 4-tick frame delay -> 15 fps), infinite hover flight.
        _ufoMountSprite = new Hd2dSprite
        {
            Name = "UfoMount",
            SpriteName = "Mount_UFO",
            TotalFrames = 8,
            SheetColumns = 1,
            SheetRows = 8,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 8,
            AnimationFps = 15f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -46f * 0.032f * 0.5f,
            AlwaysAnimate = true,
            Visible = false,
        };
        _ufoMountSprite.AddChild(new OmniLight3D
        {
            Name = "UfoMountLight",
            LightColor = new Color(0.58f, 0.86f, 1f),
            LightEnergy = 1.4f,
            OmniRange = 6.5f,
            ShadowEnabled = false,
        });
        AddChild(_ufoMountSprite);

        // Brain Scrambler (MountID.Scutlix = 9): vanilla Mount_Scutlix 90x648 sheet, 12
        // frames (90x54 per frame); frames 0-5 form the running cycle.
        _scutlixMountSprite = new Hd2dSprite
        {
            Name = "ScutlixMount",
            SpriteName = "Mount_Scutlix",
            TotalFrames = 12,
            SheetColumns = 1,
            SheetRows = 12,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 6,
            AnimationFps = 8f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -54f * 0.032f * 0.5f,
            AlwaysAnimate = true,
            Visible = false,
        };
        AddChild(_scutlixMountSprite);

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

        // 4. Radio Thing (TileID 733 monolith) vanilla Sepia screen filter.
        _radioOverlay = new CanvasLayer
        {
            Name = "RadioThingOverlay",
            Layer = 2,
            Visible = false,
        };
        _radioFilterRect = new ColorRect
        {
            Name = "RadioThingFilter",
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _radioFilterRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _radioFilterMaterial = CreateRadioThingShaderMaterial(LocalAssets.Image("DSTNoise"));
        _radioFilterRect.Material = _radioFilterMaterial;
        _radioOverlay.AddChild(_radioFilterRect);
        AddChild(_radioOverlay);
        SetupDeerclopsParity();
        SetupMoonEventCompanions();
        SetupBetsyPet();
        SetupJunimoPet();
    }

    public bool TryFireHook(Camera3D camera, VoxelTerrain? terrain, string? selectedItemId = null)
    {
        if (Player == null || camera == null) return false;
        bool hasHook = HasItemOrEquip(Player.Equipment.Hook, "GrapplingHook") ||
            HasItemOrEquip(Player.Equipment.Hook, "QueenSlimeHook") ||
            HasItemOrEquip(Player.Equipment.Hook, "AntiGravityHook") ||
            selectedItemId is "GrapplingHook" or "QueenSlimeHook" or "AntiGravityHook";
        if (!hasHook) return false;
        bool dissonance = selectedItemId == "QueenSlimeHook" ||
            (selectedItemId == null && Player.Equipment.Hook.ItemId == "QueenSlimeHook");
        bool antiGravity = selectedItemId == "AntiGravityHook" ||
            (selectedItemId == null && Player.Equipment.Hook.ItemId == "AntiGravityHook");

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
                // Vanilla shootSpeed 14 (item 2800) reaches farther than the standard hook.
                var hit = tool.Raycast(localOrigin, localDir, antiGravity ? 44f : 36f);
                if (hit != null)
                    hitPoint = terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f);
            }
        }

        if (hitPoint == null) return false;

        if (dissonance)
        {
            // Vanilla Hook of Dissonance teleports the player to the hook's attach point.
            Player.GlobalPosition = hitPoint.Value + Vector3.Up * 1.15f;
            Player.Velocity = Vector3.Zero;
            IsGrappling = false;
            ActiveHookKind = "QueenSlime";
            _hookChainMesh.Visible = false;
            _hookTipMesh.Visible = false;
            if (_antiGravityHookTipSprite != null) _antiGravityHookTipSprite.Visible = false;
            SoundManager.PlayMagic();
            return true;
        }

        IsGrappling = true;
        ActiveHookKind = antiGravity ? "AntiGravity" : "Standard";
        GrappleAnchor = hitPoint.Value;
        _hookChainMesh.Visible = true;
        bool spriteTip = antiGravity;
        _hookTipMesh.Visible = !spriteTip;
        _hookTipMesh.GlobalPosition = GrappleAnchor;
        if (_antiGravityHookTipSprite != null)
        {
            _antiGravityHookTipSprite.Visible = spriteTip;
            if (spriteTip)
                _antiGravityHookTipSprite.GlobalPosition = GrappleAnchor;
        }
        SoundManager.Play(antiGravity ? "Item_1" : "Tink_0", -4f);
        return true;
    }

    public void ReleaseHook()
    {
        IsGrappling = false;
        ActiveHookKind = "Standard";
        _hookChainMesh.Visible = false;
        _hookTipMesh.Visible = false;
        if (_antiGravityHookTipSprite != null) _antiGravityHookTipSprite.Visible = false;
    }

    public bool ToggleMount()
    {
        if (Player == null) return false;
        if (IsMounted)
        {
            IsMounted = false;
            ActiveMountKind = string.Empty;
            PirateShipThrusting = false;
            ApplyMountVisuals();
            SoundManager.Play("Menu_Close", -4f);
            return false;
        }
        string kind = ResolveMountKind();
        if (string.IsNullOrEmpty(kind)) return false;
        ActiveMountKind = kind;
        IsMounted = true;
        if (kind is "PirateShip" or "WitchBroom" or "Reindeer")
            PirateShipFlightTicks = kind == "Reindeer" ? ReindeerFlightMaxTicks : PirateShipFlightMaxTicks;
        ApplyMountVisuals();
        string mountSound = kind switch
        {
            "UFO" or "WitchBroom" or "Reindeer" or "SpookyWood" or "Santank" => "Item_25",
            "Scutlix" => "Item_90",
            _ => "Double_Jump",
        };
        SoundManager.Play(mountSound, -4f, 0.06f);
        return true;
    }

    private string ResolveMountKind()
    {
        if (Player == null) return string.Empty;
        ItemStack selected = Player.Inventory.SelectedItem ?? ItemStack.Empty;
        string selectedId = selected.IsEmpty ? string.Empty : selected.ItemId ?? string.Empty;
        string mountSlotId = Player.Equipment.Mount.IsEmpty ? string.Empty : Player.Equipment.Mount.ItemId ?? string.Empty;
        string minecartSlotId = Player.Equipment.Minecart.IsEmpty ? string.Empty : Player.Equipment.Minecart.ItemId ?? string.Empty;

        string moonMount = ResolveMoonEventMountKindFromEquipment(selectedId, mountSlotId);
        if (!string.IsNullOrEmpty(moonMount)) return moonMount;
        if (mountSlotId == "PirateShipMountItem" || selectedId == "PirateShipMountItem" ||
            Player.Equipment.HasAccessory("PirateShipMountItem"))
            return "PirateShip";
        if (minecartSlotId == "PirateMinecart" || selectedId == "PirateMinecart" ||
            Player.Equipment.HasAccessory("PirateMinecart"))
            return "PirateMinecart";
        if (mountSlotId == "CosmicCarKey" || selectedId == "CosmicCarKey" ||
            Player.Equipment.HasAccessory("CosmicCarKey"))
            return "UFO";
        if (mountSlotId == "BrainScrambler" || selectedId == "BrainScrambler" ||
            Player.Equipment.HasAccessory("BrainScrambler"))
            return "Scutlix";
        if (mountSlotId == "QueenSlimeMountSaddle" || selectedId == "QueenSlimeMountSaddle")
            return "Pillion";
        if (mountSlotId == "SlimySaddle" || selectedId == "SlimySaddle")
            return "Slime";
        if (Player.Inventory.HasItem("PirateShipMountItem", 1))
            return "PirateShip";
        if (Player.Inventory.HasItem("PirateMinecart", 1))
            return "PirateMinecart";
        if (Player.Inventory.HasItem("CosmicCarKey", 1))
            return "UFO";
        if (Player.Inventory.HasItem("BrainScrambler", 1))
            return "Scutlix";
        if (Player.Inventory.HasItem("QueenSlimeMountSaddle", 1))
            return "Pillion";
        if (Player.Inventory.HasItem("SlimySaddle", 1))
            return "Slime";
        return string.Empty;
    }

    private void ApplyMountVisuals()
    {
        bool pirate = IsMounted && ActiveMountKind == "PirateShip";
        bool minecart = IsMounted && ActiveMountKind == "PirateMinecart";
        bool ufo = IsMounted && ActiveMountKind == "UFO";
        bool scutlix = IsMounted && ActiveMountKind == "Scutlix";
        if (_slimeMountMesh.MaterialOverride is StandardMaterial3D material)
        {
            material.AlbedoColor = ActiveMountKind == "Pillion"
                ? new Color(0.88f, 0.58f, 0.97f, 0.78f)
                : new Color(0.18f, 0.58f, 0.98f, 0.76f);
        }
        _slimeMountMesh.Visible = IsMounted && !pirate && !minecart && !ufo && !scutlix;
        if (_pirateShipMountSprite != null)
        {
            _pirateShipMountSprite.Visible = pirate;
            if (pirate && Player != null && GodotObject.IsInstanceValid(Player))
                _pirateShipMountSprite.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.95f;
        }
        if (_pirateMinecartSprite != null)
        {
            _pirateMinecartSprite.Visible = minecart;
            if (minecart && Player != null && GodotObject.IsInstanceValid(Player))
                _pirateMinecartSprite.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.42f;
        }
        if (_ufoMountSprite != null)
        {
            _ufoMountSprite.Visible = ufo;
            if (ufo && Player != null && GodotObject.IsInstanceValid(Player))
                _ufoMountSprite.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.55f;
        }
        if (_scutlixMountSprite != null)
        {
            _scutlixMountSprite.Visible = scutlix;
            if (scutlix && Player != null && GodotObject.IsInstanceValid(Player))
                _scutlixMountSprite.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.62f;
        }
        ApplyMoonEventMountVisuals();
    }

    /// <summary>
    /// Mount 44 hover flight: 320-tick budget (refilled while standing on ground); holding
    /// jump thrusts upward and consumes fuel. Returns true while upward thrust is applied.
    /// Moon mounts share the hover path: Witch Broom = 320 ticks, Reindeer = 160 ticks.
    /// </summary>
    public bool UpdatePirateShipFlight(float dt, bool onFloor, bool jumpHeld)
    {
        if (!IsFlyingMount)
        {
            PirateShipThrusting = false;
            return false;
        }
        float maxFlight = ActiveMountKind == "Reindeer" ? ReindeerFlightMaxTicks : PirateShipFlightMaxTicks;
        if (onFloor)
            PirateShipFlightTicks = maxFlight;
        bool thrust = jumpHeld && PirateShipFlightTicks > 0f;
        if (thrust)
            PirateShipFlightTicks = Mathf.Max(0f, PirateShipFlightTicks - dt * 60f);
        PirateShipThrusting = thrust;
        return thrust;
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

        // 2. Update Mount visual
        if (IsMounted)
        {
            if (ActiveMountKind == "PirateShip")
            {
                if (_pirateShipMountSprite != null)
                    _pirateShipMountSprite.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.95f;
            }
            else if (ActiveMountKind == "PirateMinecart")
            {
                if (_pirateMinecartSprite != null)
                    _pirateMinecartSprite.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.42f;
            }
            else if (ActiveMountKind == "UFO")
            {
                if (_ufoMountSprite != null)
                    _ufoMountSprite.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.55f;
            }
            else if (ActiveMountKind == "Scutlix")
            {
                if (_scutlixMountSprite != null)
                    _scutlixMountSprite.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.62f;
            }
            else if (_slimeMountMesh != null)
            {
                _slimeMountMesh.GlobalPosition = Player.GlobalPosition + Vector3.Down * 0.72f;
            }
        }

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

        // 4. Deerclops parity companions, Eyebrella rain, Radio Thing monolith + sepia.
        UpdateDeerclopsParity(dt);
        UpdateSentryBackpack(dt);
        UpdateMoonEventCompanions(dt);
        UpdateBetsyPet(dt);
        UpdateJunimoPet(dt);
    }

    private bool HasItemOrEquip(ItemStack equipSlot, string itemId) =>
        (!equipSlot.IsEmpty && equipSlot.ItemId == itemId) || Player.Inventory.HasItem(itemId, 1);
}
