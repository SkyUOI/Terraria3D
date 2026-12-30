using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Friendly shadow hand spawned by the Bone Helm accessory (vanilla Projectile 964,
/// AI_187): darts toward a nearby hostile, pierces 3 targets, ignores 20 defense,
/// and deals 18 summon damage. Rendered as a black hand with violet rotating
/// afterimages like vanilla's trail draw.
/// </summary>
public partial class BoneHelmShadowHand : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public Vector3 SpawnPosition { get; set; }
    public Vector3 TargetPoint { get; set; }
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 18;
    public int PierceRemaining { get; set; } = 3;
    public int ArmorPenetration { get; set; } = 20;
    public float LifeSeconds { get; set; } = 3.0f;
    public float Radius { get; set; } = 0.85f;
    public int HitsLanded { get; private set; }
    public float AgeSeconds => _age;
    public Vector3 CurrentVelocity => Velocity;

    private readonly HashSet<ulong> _hitIds = new();
    private Node3D? _ghostPivot;
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new();
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private float _age;
    private Color _ghostColor = new(0.50f, 0.27f, 0.90f, 0.34f);

    public override void _Ready()
    {
        AddToGroup("bone_helm_shadow_hand");
        BuildVisual();
        if (Velocity.LengthSquared() < 0.01f)
        {
            Vector3 dir = TargetPoint - SpawnPosition;
            if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
            Velocity = dir.Normalized() * 14f;
        }
    }

    private void BuildVisual()
    {
        var raw = LocalAssets.RawImage("Projectile_964");
        if (raw == null) return;
        var texture = ImageTexture.CreateFromImage(raw);
        const float pixel = 0.03125f * 0.7f;
        Vector2 size = new(raw.GetWidth() * pixel, raw.GetHeight() * pixel);
        // 4 violet afterimages orbiting in the billboard plane around the black center hand.
        _ghostPivot = new Node3D { Name = "ShadowHandGhosts" };
        AddChild(_ghostPivot);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.Pi * 0.5f;
            var ghost = MakeQuad($"Ghost_{i}", texture, size, _ghostColor, ghost: true);
            ghost.Position = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 0.18f;
            _ghostPivot.AddChild(ghost);
        }
        var body = MakeQuad("ShadowHandBody", texture, size, new Color(0.05f, 0.02f, 0.08f, 1f), ghost: false);
        if (body.MaterialOverride is StandardMaterial3D bodyMat)
        {
            bodyMat.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
            bodyMat.AlphaScissorThreshold = 0.5f;
        }
        AddChild(body);
        AddChild(new OmniLight3D
        {
            Name = "ShadowHandLight",
            LightColor = new Color(0.55f, 0.3f, 0.95f),
            LightEnergy = 1.4f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        });
    }

    private static MeshInstance3D MakeQuad(string nodeName, Texture2D texture, Vector2 size, Color tint, bool ghost)
    {
        return new MeshInstance3D
        {
            Name = nodeName,
            Mesh = new QuadMesh { Size = size },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                AlbedoColor = tint,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                EmissionEnabled = ghost,
                Emission = new Color(0.40f, 0.2f, 0.85f),
                EmissionEnergyMultiplier = 0.3f,
                RenderPriority = ghost ? 0 : 0,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= LifeSeconds)
        {
            QueueFree();
            return;
        }
        if (_ghostPivot != null)
            _ghostPivot.RotateZ(dt * 7.5f);

        // Light homing keeps the hallucination tracking its chosen target's drift.
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) && _hitIds.Count == 0)
        {
            Entity? nearest = null;
            float best = 8f;
            foreach (var candidate in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
            {
                float d = candidate.GlobalPosition.DistanceTo(GlobalPosition);
                if (d < best && d > 0.05f)
                {
                    best = d;
                    nearest = candidate;
                }
            }
            if (nearest != null)
            {
                Vector3 to = nearest.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition;
                if (to.LengthSquared() > 0.001f)
                {
                    Vector3 desired = to.Normalized() * 15f;
                    Velocity = Velocity.Lerp(desired, 1f - Mathf.Exp(-3.5f * dt));
                }
            }
        }

        Vector3 next = GlobalPosition + Velocity * dt;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            _sphereShape.Radius = Radius;
            _excludeRids.Clear();
            if (OwnerPlayer != null) _excludeRids.Add(OwnerPlayer.GetRid());
            _shapeQuery.Shape = _sphereShape;
            _shapeQuery.Transform = new Transform3D(Basis.Identity, next);
            _shapeQuery.Exclude = _excludeRids;
            foreach (var hit in space.IntersectShape(_shapeQuery))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == OwnerPlayer || collider is entities.npcs.Npc ||
                    collider is not IDamageable target || target.IsDead)
                    continue;
                ulong id = collider.GetInstanceId();
                if (!_hitIds.Add(id))
                    continue;
                int appliedDamage = Damage;
                if (ArmorPenetration > 0 && collider is Entity entity && entity.Health != null &&
                    entity.Health.Defense > 0)
                {
                    int ignored = System.Math.Min(ArmorPenetration, entity.Health.Defense);
                    appliedDamage += (int)System.Math.Ceiling(ignored * 0.5f);
                }
                Vector3 kb = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                target.TakeDamage(appliedDamage, kb, 4.5f, DamageType.Summon);
                HitsLanded++;
                PierceRemaining--;
                if (PierceRemaining <= 0)
                {
                    QueueFree();
                    return;
                }
            }
        }
        GlobalPosition = next;
    }
}
