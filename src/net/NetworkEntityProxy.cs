using Godot;
using Terraria3D.entities;

namespace Terraria3D.net;

/// <summary>
/// Client-side mirror of a host-authoritative enemy or boss. Interpolates snapshots sent by the
/// host, animates a vanilla sprite, and routes damage requests back to the host.
/// </summary>
public partial class NetworkEntityProxy : CharacterBody3D, IDamageable
{
    public long NetId { get; set; }
    public string TypeId { get; set; } = "Enemy";
    public bool IsBoss { get; set; }
    public MultiplayerManager? Network { get; set; }

    public int Health { get; private set; } = 1;
    public int MaxHealth { get; private set; } = 1;
    public bool IsDead => Health <= 0;

    private Vector3 _targetPosition;
    private float _targetYaw;
    private float _clock;
    private bool _initialized;

    public override void _Ready()
    {
        AddToGroup("network_proxy");
        CollisionLayer = 1;
        CollisionMask = 0;

        float radius = IsBoss ? 1.1f : 0.5f;
        float height = IsBoss ? 3.0f : 1.8f;
        AddChild(new CollisionShape3D
        {
            Name = "ProxyCollider",
            Shape = new CapsuleShape3D { Radius = radius, Height = height },
            Position = new Vector3(0, height * 0.5f, 0),
        });

        var (sprite, frames, pixelSize, bottomOffset) = ResolveSprite(TypeId, IsBoss);
        var hd = new Hd2dSprite
        {
            Name = "ProxySprite",
            SpriteName = sprite,
            TotalFrames = frames,
            IdleFrame = 0,
            WalkStartFrame = frames > 1 ? 1 : 0,
            WalkFrameCount = frames > 1 ? frames - 1 : 1,
            AnimationFps = 10f,
            PixelWorldSize = pixelSize,
            BottomOffsetY = bottomOffset,
            AlwaysAnimate = IsBoss,
        };
        AddChild(hd);
    }

    private static (string Sprite, int Frames, float PixelSize, float BottomOffset) ResolveSprite(string typeId, bool isBoss)
    {
        if (isBoss)
        {
            string head = typeId switch
            {
                "EyeOfCthulhu" => "NPC_Head_Boss_0",
                "EaterOfWorlds" => "NPC_Head_Boss_2",
                "KingSlime" => "NPC_Head_Boss_7",
                "MoonLord" => "NPC_Head_Boss_8",
                "Skeletron" => "NPC_Head_Boss_19",
                "WallOfFlesh" => "NPC_Head_Boss_22",
                _ => "NPC_Head_Boss_2",
            };
            return (head, 1, 0.09f, -1.4f);
        }
        return typeId switch
        {
            "GreenSlime" or "BlueSlime" or "PurpleSlime" or "RedSlime" or "YellowSlime" or "BlackSlime" => ("NPC_1", 2, 0.041f, -0.55f),
            "DemonEye" => ("NPC_2", 2, 0.041f, -0.55f),
            "Zombie" => ("NPC_3", 3, 0.041f, -0.95f),
            "GoblinThief" => ("NPC_27", 16, 0.041f, -0.95f),
            "GoblinWarrior" => ("NPC_28", 16, 0.041f, -0.95f),
            "GoblinArcher" => ("NPC_111", 21, 0.041f, -0.95f),
            "GoblinScout" => ("NPC_73", 16, 0.041f, -0.95f),
            _ when typeId.StartsWith("Goblin") => ("NPC_26", 16, 0.041f, -0.95f),
            _ => ("NPC_3", 3, 0.041f, -0.95f),
        };
    }

    public void ApplyNetworkState(Vector3 position, float yaw, int health, int maxHealth, bool snap = false)
    {
        _targetPosition = position;
        _targetYaw = yaw;
        Health = Mathf.Max(0, health);
        MaxHealth = Mathf.Max(1, maxHealth);
        if (snap || !_initialized)
        {
            _initialized = true;
            GlobalPosition = position;
            Rotation = new Vector3(0, yaw, 0);
        }
    }

    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type)
    {
        if (IsDead) return;
        Network?.RequestEntityDamage(NetId, amount, (int)type);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _clock += dt;
        GlobalPosition = GlobalPosition.Lerp(_targetPosition, Mathf.Clamp(dt * 12f, 0f, 1f));
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, _targetYaw, Mathf.Clamp(dt * 10f, 0f, 1f)), 0);
    }
}
