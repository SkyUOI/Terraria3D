using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 Projectile 155 (Beach Ball, aiStyle 32):
/// gravity 0.1 px/tick^2, terminal fall 10 px/tick, horizontal drag 0.995/tick
/// (0.98 while resting on the ground), terrain bounce -0.6x on walls and only
/// when falling faster than 2 px/tick vertically. Hitting players/NPCs/projectiles
/// while off the hit cooldown kicks the ball upward and increments ai[1]; touching
/// terrain with ai[1] &gt; 10 broadcasts Game.BallBounceResult in ServerMessage
/// and resets the counter. When it stops rolling it drops the BeachBall item.
/// </summary>
public partial class BeachBallProjectile : Node3D
{
    private const float PixelsPerTile = 16f;
    private const float TicksPerSecond = 60f;
    private const float VelocityScale = Constants.BlockSize / PixelsPerTile * TicksPerSecond;
    private const float Gravity = 0.1f * VelocityScale * TicksPerSecond;
    private const float MaxFallSpeed = 10f * VelocityScale;
    private const float BounceThreshold = 2f * VelocityScale;
    private const float RestHorizontalThreshold = 0.03f * VelocityScale;
    private const float HitCooldownSeconds = 20f / TicksPerSecond;

    public Player? OwnerPlayer { get; set; }
    public Vector3 Velocity { get; set; }
    public float CollisionRadius { get; set; } = 0.72f;
    public int HitCounter { get; private set; }
    public int TerrainContacts { get; private set; }
    public int BounceResultBroadcasts { get; private set; }
    public bool Finished => _finished;

    private readonly SphereShape3D _sphereShape = new();
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private float _hitCooldown;
    private float _age;
    private bool _finished;
    private bool _onGround;

    public override void _Ready()
    {
        // Vanilla aiStyle 32 only checks entity hits once ai[0] >= 20 ticks.
        _hitCooldown = HitCooldownSeconds;
        AddToGroup("beach_ball_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_155", 1);
        if (frames.Length > 0)
        {
            const float pixelWorld = Constants.BlockSize / PixelsPerTile;
            AddChild(new Hd2dSprite
            {
                Name = "BeachBallSprite",
                SpriteName = "Projectile_155",
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 1f,
                PixelWorldSize = pixelWorld,
                BottomOffsetY = -frames[0].Height * pixelWorld * 0.5f,
                AlwaysAnimate = false,
            });
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Name = "BeachBallFallback",
                Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.92f, 0.56f, 0.25f),
                    Roughness = 0.4f,
                },
            });
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        float dt = (float)delta;
        _age += dt;
        if (_age > 180f)
        {
            Finish();
            return;
        }

        TickGravityAndDrag(dt);
        MoveAndBounce(dt);
        if (_finished) return;
        // Vanilla aiStyle 32: kill (and drop Item 859) once the ball has stopped.
        if (_onGround && Velocity.X == 0f && Velocity.Z == 0f)
        {
            Finish();
            return;
        }
        TickEntityHits(dt);
    }

    private void TickGravityAndDrag(float dt)
    {
        if (_hitCooldown > 0f) _hitCooldown -= dt;
        Velocity = new Vector3(Velocity.X, Velocity.Y - Gravity * dt, Velocity.Z);
        if (Velocity.Y < -MaxFallSpeed) Velocity = new Vector3(Velocity.X, -MaxFallSpeed, Velocity.Z);
        float horizontalDrag = _onGround ? 0.98f : 0.995f;
        float mult = Mathf.Pow(horizontalDrag, dt * TicksPerSecond);
        Velocity = new Vector3(Velocity.X * mult, Velocity.Y, Velocity.Z * mult);
        var horizontal = new Vector2(Velocity.X, Velocity.Z);
        _onGround = false;
        if (horizontal.Length() < RestHorizontalThreshold)
            Velocity = new Vector3(0f, Velocity.Y, 0f);
    }

    private void MoveAndBounce(float dt)
    {
        Vector3 move = Velocity * dt;
        float distance = move.Length();
        if (distance <= 0.0001f) return;
        Vector3 dir = move / distance;
        if (GetTree()?.CurrentScene is Main main && main.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                var hit = tool.Raycast(GlobalPosition, dir, distance + 0.05f);
                if (hit != null)
                {
                    Vector3 normal = hit.Normal.LengthSquared() > 0.01f ? hit.Normal.Normalized() : -dir;
                    float advance = Mathf.Max(0f, hit.Distance - 0.02f);
                    GlobalPosition += dir * advance + normal * 0.01f;
                    OnTerrainContact(main, normal, Velocity);
                    return;
                }
            }
        }
        GlobalPosition += move;
    }

    private void OnTerrainContact(Main? main, Vector3 normal, Vector3 previousVelocity)
    {
        TerrainContacts++;
        if (HitCounter > 10)
        {
            if (main != null)
            {
                VanillaChat.SayServerMessage(main, "Main.Game.BallBounceResult",
                    VanillaChat.Text("Projectiles.ProjectileName.BeachBall"), HitCounter);
                BounceResultBroadcasts++;
            }
        }
        HitCounter = 0;

        if (Mathf.Abs(normal.X) >= Mathf.Abs(normal.Y) && Mathf.Abs(normal.X) >= Mathf.Abs(normal.Z))
        {
            Velocity = new Vector3(-previousVelocity.X * 0.6f, Velocity.Y, Velocity.Z);
        }
        else if (Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z))
        {
            if (normal.Y > 0f)
            {
                // Falling: bounce only when faster than 2 px/tick, otherwise rest on the ground.
                if (-previousVelocity.Y > BounceThreshold)
                    Velocity = new Vector3(Velocity.X, -previousVelocity.Y * 0.6f, Velocity.Z);
                else
                {
                    Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
                    _onGround = true;
                }
            }
            else
            {
                Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
            }
        }
        else
        {
            Velocity = new Vector3(Velocity.X, Velocity.Y, -previousVelocity.Z * 0.6f);
        }
    }

    private void TickEntityHits(float dt)
    {
        if (_hitCooldown > 0f) return;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return;
        _sphereShape.Radius = CollisionRadius;
        _shapeQuery.Shape = _sphereShape;
        _shapeQuery.Transform = new Transform3D(Basis.Identity, GlobalPosition);
        foreach (var result in space.IntersectShape(_shapeQuery, 8))
        {
            var collider = result["collider"].As<Node>();
            if (collider is not Player && collider is not Entity) continue;
            RegisterEntityHit(collider as Node3D);
            break;
        }
    }

    private void RegisterEntityHit(Node3D? entity)
    {
        HitCounter++;
        _hitCooldown = HitCooldownSeconds;
        _onGround = false;
        Vector3 entityVelocity = Vector3.Zero;
        if (entity is CharacterBody3D body) entityVelocity = body.Velocity;
        // aiStyle 32 knock response: 4.5 px/tick upward kick, horizontal speed clamped to
        // 2 px/tick and blended with 3x the hit entity's velocity.
        Vector3 horizontal = new Vector3(Velocity.X, 0f, Velocity.Z);
        if (horizontal.LengthSquared() > 0.01f)
            horizontal = horizontal.Normalized() * Mathf.Min(horizontal.Length(), 2f * VelocityScale);
        Vector3 entityHorizontal = new Vector3(entityVelocity.X, 0f, entityVelocity.Z) * 3f;
        horizontal = (horizontal + entityHorizontal) * 0.5f;
        if (horizontal.Length() > 6f * VelocityScale)
            horizontal = horizontal.Normalized() * (6f * VelocityScale);
        Velocity = horizontal + Vector3.Up * (4.5f * VelocityScale + entityVelocity.Y);
        if (Velocity.Length() > 16f * VelocityScale)
            Velocity = Velocity.Normalized() * (16f * VelocityScale);
    }

    public void RegisterEntityHitForTest() => RegisterEntityHit(OwnerPlayer);

    public void ContactTerrainForTest() =>
        OnTerrainContact(GetTree()?.CurrentScene as Main, Vector3.Up, Velocity);

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (GetTree()?.CurrentScene is Main main)
            main.SpawnManager?.SpawnDroppedItem("BeachBall", 1, GlobalPosition);
        QueueFree();
    }
}
