using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Terrarian yoyo (vanilla projectile 603): flies out along the aim direction with the
/// authentic Projectile_603 sprite, repeatedly hits enemies along its path with Melee
/// damage, then returns to the owner and disappears.
/// </summary>
public partial class TerrarianYoyo : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public Vector3 Direction { get; set; } = Vector3.Forward;
    public int Damage { get; set; } = 190;
    public float OutRange { get; set; } = 8.0f;
    public float OutSpeed { get; set; } = 17.0f;
    public float ReturnSpeed { get; set; } = 24.0f;
    public float Lifetime { get; set; } = 1.9f;
    public string SpriteName { get; set; } = "Projectile_603";
    public int SpriteFrames { get; set; } = 1;
    public float PixelWorldSize { get; set; } = 0.045f;
    public Color LightColor { get; set; } = new Color(0.35f, 1.0f, 0.55f);
    public int HitCount { get; private set; }
    public bool IsReturning { get; private set; }

    private Hd2dSprite? _sprite;
    private float _age;
    private float _travelled;
    private readonly Dictionary<ulong, float> _nextHitByTarget = new();

    public override void _Ready()
    {
        AddToGroup("yoyo_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, Mathf.Max(1, SpriteFrames));
        float frameHeight = frames.Length > 0 ? frames[0].Height : 16f;
        _sprite = new Hd2dSprite
        {
            Name = "YoyoSprite",
            SpriteName = SpriteName,
            TotalFrames = Mathf.Max(1, SpriteFrames),
            IdleFrame = 0,
            WalkFrameCount = 0,
            PixelWorldSize = PixelWorldSize,
            BottomOffsetY = -frameHeight * PixelWorldSize * 0.5f,
            AlwaysAnimate = false,
        };
        AddChild(_sprite);
        AddChild(new OmniLight3D
        {
            Name = "YoyoLight",
            LightColor = LightColor,
            LightEnergy = 2.2f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        });
        if (Direction.LengthSquared() > 0.001f)
            Direction = Direction.Normalized();
        else
            Direction = Vector3.Forward;
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            GlobalPosition = OwnerPlayer.GlobalPosition + Vector3.Up * 1.0f + Direction * 0.9f;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead)
        {
            QueueFree();
            return;
        }
        float dt = (float)delta;
        _age += dt;
        if (_age >= Lifetime)
        {
            QueueFree();
            return;
        }

        Vector3 prev = GlobalPosition;
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 1.0f;
        if (!IsReturning)
        {
            Vector3 next = prev + Direction * OutSpeed * dt;
            _travelled += OutSpeed * dt;
            bool blocked = false;
            var space = GetWorld3D()?.DirectSpaceState;
            if (space != null)
            {
                var ray = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
                    prev, next, uint.MaxValue, [OwnerPlayer.GetRid()]));
                if (ray.Count > 0 && ray["collider"].AsGodotObject() is not Entity)
                {
                    next = prev + Direction * Mathf.Max(0f, prev.DistanceTo(ray["position"].AsVector3()) - 0.25f);
                    blocked = true;
                }
            }
            GlobalPosition = next;
            if (_travelled >= OutRange || blocked)
                IsReturning = true;
        }
        else
        {
            Vector3 toOwner = ownerCenter - prev;
            float dist = toOwner.Length();
            if (dist <= 1.0f)
            {
                QueueFree();
                return;
            }
            GlobalPosition = prev + toOwner.Normalized() * Mathf.Min(dist, ReturnSpeed * dt);
        }

        ApplyYoyoHits();
        if (_sprite != null)
            _sprite.Position = new Vector3(0f, Mathf.Sin(_age * 22f) * 0.06f, 0f);
    }

    private void ApplyYoyoHits()
    {
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true)
            return;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            ulong id = entity.GetInstanceId();
            if (_nextHitByTarget.TryGetValue(id, out float nextHit) && _age < nextHit)
                continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > 1.15f + 0.55f)
                continue;
            _nextHitByTarget[id] = _age + 0.25f;
            int before = entity.Health?.CurrentHealth ?? 0;
            Vector3 kb = (center - GlobalPosition);
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Direction;
            entity.TakeDamage(Damage, kb, 4.5f, DamageType.Melee);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                HitCount++;
        }
    }
}
