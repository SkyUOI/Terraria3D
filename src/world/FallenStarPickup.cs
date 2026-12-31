using Godot;
using Terraria3D.audio;

namespace Terraria3D.world;

/// <summary>
/// Collectible Fallen Star (vanilla Item 75): renders the authentic 8-frame Item_75
/// vertical sheet (22x208 = 8 frames of 22x26) as an animated 3D billboard with a
/// soft gold glow and warm light, pulls toward and enters the player's inventory,
/// plays the vanilla Grab sound, despawns after 300 seconds, and vanishes at
/// daybreak with vanilla DustID 15 x10 + GoreID 16/17 x3 (WorldItem 545-555;
/// skipped in Remix worlds and while the item is being pulled to the player).
/// </summary>
public partial class FallenStarPickup : Node3D
{
    public Player? Target { get; set; }
    public int Amount { get; set; } = 1;
    public float PickupRadius { get; set; } = 1.4f;
    public float PickupDelay { get; set; } = 0.5f;
    public float DespawnTime { get; set; } = 300f;
    public int FrameIndex { get; private set; }
    public bool CanBePickedUp => _age >= PickupDelay;

    private static Texture2D[]? _frames;
    private static StandardMaterial3D? _glowMaterial;
    private static Mesh? _glowMesh;

    private float _age;
    private MeshInstance3D _sprite = null!;
    private StandardMaterial3D _spriteMaterial = null!;
    private Node3D _visualRoot = null!;
    private OmniLight3D _light = null!;
    private Main? _main;
    private bool _beingPulled;

    public bool IsBeingPulled => _beingPulled;

    public override void _Ready()
    {
        AddToGroup("fallen_star_pickup");
        _main = GetTree()?.CurrentScene as Main;
        _visualRoot = new Node3D { Name = "Visual" };
        AddChild(_visualRoot);
        var frames = GetFrames();
        var material = new StandardMaterial3D
        {
            AlbedoTexture = frames.Length > 0 ? frames[0] : LocalAssets.Image("Item_75"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            BillboardKeepScale = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _spriteMaterial = material;
        _sprite = new MeshInstance3D
        {
            Name = "Sprite",
            Mesh = new QuadMesh { Size = new Vector2(0.50f, 0.59f) },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _visualRoot.AddChild(_sprite);
        var glowMat = GetGlowMaterial();
        var glowMesh = GetGlowMesh();
        if (glowMat != null && glowMesh != null)
        {
            _visualRoot.AddChild(new MeshInstance3D
            {
                Name = "Glow",
                Mesh = glowMesh,
                MaterialOverride = glowMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        _light = new OmniLight3D
        {
            Name = "StarLight",
            LightColor = new Color(1f, 0.86f, 0.42f),
            LightEnergy = 1.15f,
            OmniRange = 5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private static Texture2D[] GetFrames()
    {
        if (_frames != null) return _frames;
        var sheet = LocalAssets.Image("Item_75")?.GetImage();
        if (sheet == null || sheet.IsEmpty())
            return _frames = [];
        int frameHeight = sheet.GetHeight() / 8;
        if (frameHeight <= 0) return _frames = [];
        var frames = new Texture2D[8];
        for (int i = 0; i < 8; i++)
        {
            var crop = sheet.GetRegion(new Rect2I(0, i * frameHeight, sheet.GetWidth(), frameHeight));
            frames[i] = ImageTexture.CreateFromImage(crop);
        }
        return _frames = frames;
    }

    private static StandardMaterial3D? GetGlowMaterial()
    {
        if (_glowMaterial != null) return _glowMaterial;
        const int size = 32;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Clamp(1f - Mathf.Sqrt(dx * dx + dy * dy), 0f, 1f);
                image.SetPixel(x, y, new Color(1f, 0.86f, 0.4f, d * d * 0.5f));
            }
        }
        return _glowMaterial = new StandardMaterial3D
        {
            AlbedoTexture = ImageTexture.CreateFromImage(image),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            BillboardKeepScale = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    private static Mesh? GetGlowMesh() => _glowMesh ??= new QuadMesh { Size = new Vector2(1.35f, 1.5f) };

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        var frames = GetFrames();
        if (frames.Length > 0)
        {
            int frame = (int)(_age * 8f) % frames.Length;
            if (frame != FrameIndex)
            {
                FrameIndex = frame;
                _spriteMaterial.AlbedoTexture = frames[frame];
            }
        }
        float spawnT = Mathf.Clamp(_age / 0.25f, 0f, 1f);
        float bounce = 1f + Mathf.Sin(Mathf.Min(_age, 0.45f) / 0.45f * Mathf.Pi) * 0.18f;
        if (GodotObject.IsInstanceValid(_visualRoot))
        {
            _visualRoot.Position = new Vector3(0f, 0.16f + Mathf.Sin(_age * 3.1f) * 0.045f, 0f);
            float pulse = 0.94f + Mathf.Sin(_age * 4.2f) * 0.06f;
            _visualRoot.Scale = Vector3.One * Mathf.Lerp(0.35f, 1f, spawnT) * bounce * pulse;
        }
        if (GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = 1.05f + Mathf.Sin(_age * 5f) * 0.18f;

        _beingPulled = false;
        if (Target != null && GodotObject.IsInstanceValid(Target))
        {
            float dist = GlobalPosition.DistanceTo(Target.GlobalPosition);
            if (_age >= PickupDelay)
            {
                if (dist < PickupRadius)
                {
                    TryPickup();
                    if (IsQueuedForDeletion()) return;
                }
                else if (dist < PickupRadius * 2.5f)
                {
                    Vector3 toPlayer = (Target.GlobalPosition - GlobalPosition).Normalized();
                    GlobalPosition += toPlayer * dt * 8.5f;
                    _beingPulled = true;
                }
            }
        }
        if (ShouldDespawnInDaylight())
        {
            DespawnInDaylight();
            return;
        }
        if (_age >= DespawnTime)
            QueueFree();
    }

    private bool ShouldDespawnInDaylight()
    {
        _main ??= GetTree()?.CurrentScene as Main;
        var cycle = _main?.DayCycleNode;
        if (cycle == null) return false;
        // Vanilla WorldItem.DespawnIfMeetingConditions item 75 check. Our pickup has no
        // Shimmer state; magnet pull maps to !beingGrabbed so a star at dawn can still
        // be collected when it is being drawn into the player.
        return FallenStarDayDespawnRules.ShouldDespawn(
            dayTime: !cycle.IsNight,
            remixWorld: WorldPlan.RemixTerrainActive,
            shimmered: false,
            beingGrabbed: _beingPulled);
    }

    private void DespawnInDaylight()
    {
        if (GetParent() is { } parent)
        {
            FallenStarDespawnEffect.Spawn(parent, GlobalPosition + Vector3.Up * 0.16f, Vector3.Zero);
        }
        QueueFree();
    }

    private void TryPickup()
    {
        if (Target == null || !GodotObject.IsInstanceValid(Target)) return;
        int leftover = Target.Inventory.AddItem("FallenStar", Amount);
        if (leftover <= 0)
        {
            SoundManager.PlayGrab();
            if (GetTree()?.CurrentScene is Main main)
                main.WorldEvents?.RecordFallenStarCollected(Amount);
            QueueFree();
        }
        else
        {
            Amount = leftover;
            _age = 0f;
        }
    }
}
