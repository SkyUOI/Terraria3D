using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Portal Gun portal (vanilla projectile 602): a 4-frame animated oval oriented on a
/// voxel surface, tinted orange (form 0 / left click) or blue (form 1 / right click).
/// Two portals per owner form a pair; local players (all peers) and enemies (host)
/// are teleported from one portal to the other with preserved speed.
/// </summary>
public partial class PortalGate : Node3D
{
    public const string PortalSpriteName = "Projectile_602";
    public const int PortalFrames = 4;
    public const float PortalWidth = 0.80f;
    public const float PortalHeight = 2.20f;
    public const float PlaneTriggerDistance = 0.48f;
    public const float ExitOffset = 1.25f;
    public const float TeleportCooldownSeconds = 0.65f;

    public long OwnerPeerId { get; set; } = 1;
    public int Form { get; set; }
    public Vector3I SupportCell { get; set; }
    public Vector3 SurfaceNormal { get; set; } = Vector3.Up;
    /// <summary>Normalized local position (0..1 in cell space) of the portal plane on its support block.</summary>
    public Vector3 LocalSurfacePoint { get; set; } = new(0.5f, 1.0f, 0.5f);
    /// <summary>Vanilla hammer shape (0 full, 1 half, 2..5 slopes) at placement time.</summary>
    public int SupportShape { get; set; }
    public bool IsNetworkProxy { get; set; }
    public int CurrentFrame { get; private set; }
    public int TeleportsPerformed { get; private set; }
    public Color PortalColor => Form == 0
        ? new Color(1.0f, 0.55f, 0.12f)
        : new Color(0.18f, 0.72f, 1.0f);

    private MeshInstance3D? _quad;
    private MeshInstance3D? _halo;
    private StandardMaterial3D? _material;
    private StandardMaterial3D? _haloMaterial;
    private OmniLight3D? _light;
    private Hd2dSprite.FramePair[] _frames = [];
    private float _frameClock;
    private float _validateTimer = 0.35f;
    private static readonly Dictionary<ulong, double> TeleportCooldownUntil = new();

    public override void _Ready()
    {
        AddToGroup("portal_gate");
        SurfaceNormal = NormalizeSurfaceNormal(SurfaceNormal);
        _frames = Hd2dSprite.GetOrBuildSheet(PortalSpriteName, PortalFrames);
        Texture2D? first = _frames.Length > 0 ? _frames[0].Albedo : null;
        _material = new StandardMaterial3D
        {
            AlbedoTexture = first,
            AlbedoColor = PortalColor,
            EmissionEnabled = true,
            Emission = PortalColor,
            EmissionEnergyMultiplier = 0.65f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _quad = new MeshInstance3D
        {
            Name = "PortalVisual",
            Mesh = new QuadMesh { Size = new Vector2(PortalWidth, PortalHeight) },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
        var glowTexture = LocalAssets.Image("Extra_59") ?? first;
        _haloMaterial = new StandardMaterial3D
        {
            AlbedoTexture = glowTexture,
            AlbedoColor = new Color(PortalColor.R, PortalColor.G, PortalColor.B, 0.55f),
            EmissionEnabled = true,
            Emission = PortalColor,
            EmissionEnergyMultiplier = 0.9f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _halo = new MeshInstance3D
        {
            Name = "PortalHalo",
            Position = new Vector3(0f, 0f, -0.015f),
            Mesh = new QuadMesh { Size = new Vector2(PortalWidth * 1.75f, PortalHeight * 1.28f) },
            MaterialOverride = _haloMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_halo);
        _light = new OmniLight3D
        {
            Name = "PortalLight",
            LightColor = PortalColor,
            LightEnergy = 2.0f,
            OmniRange = 6.0f,
            ShadowEnabled = false,
        };
        AddChild(_light);

        Vector3 n = SurfaceNormal;
        Basis = Basis.LookingAt(-n, PortalUpAxis());
        ApplyFrame(0);
    }

    public static Vector3 CoerceAxisNormal(Vector3 normal)
    {
        if (normal.LengthSquared() < 0.001f) return Vector3.Up;
        float ax = Mathf.Abs(normal.X), ay = Mathf.Abs(normal.Y), az = Mathf.Abs(normal.Z);
        if (ay >= ax && ay >= az)
            return normal.Y >= 0f ? Vector3.Up : Vector3.Down;
        if (ax >= az)
            return normal.X >= 0f ? Vector3.Right : Vector3.Left;
        return normal.Z >= 0f ? Vector3.Back : Vector3.Forward;
    }

    public static Vector3 NormalizeSurfaceNormal(Vector3 normal) =>
        normal.LengthSquared() < 0.0001f ? Vector3.Up : normal.Normalized();

    public static Vector3 ClampLocalSurfacePoint(Vector3 point) => new(
        Mathf.Clamp(point.X, 0f, 1f),
        Mathf.Clamp(point.Y, 0f, 1f),
        Mathf.Clamp(point.Z, 0f, 1f));

    /// <summary>Legacy axis-aligned full-cube face center local point.</summary>
    public static Vector3 DefaultLocalPoint(Vector3 normal)
    {
        Vector3 n = CoerceAxisNormal(normal);
        return new Vector3(0.5f, 0.5f, 0.5f) + n * 0.5f;
    }

    /// <summary>
    /// Resolve the exact voxel surface hit by <paramref name="rayDirection"/> inside a support
    /// cell. Full cubes use their axis-aligned face center (legacy behavior); hammered half
    /// blocks and slopes (Terraria wedge shapes) use exact local ray-prism intersection so
    /// portals can sit flush on non-full blocks with diagonal surface normals.
    /// </summary>
    public static bool TryResolveSurface(Main main, Vector3I cell, Vector3 rayOrigin,
        Vector3 rayDirection, out Vector3 localPoint, out Vector3 normal, out int shape)
    {
        localPoint = new Vector3(0.5f, 1f, 0.5f);
        normal = Vector3.Up;
        shape = 0;
        if (main?.Terrain == null) return false;
        int model = main.GetVoxelModel(cell);
        if (model <= 0 || !Blocks.IsSolidModel(model) || Blocks.IsCuttableModel(model)) return false;
        shape = Blocks.ShapeOf(model);
        Vector3 localOrigin = main.Terrain.ToLocal(rayOrigin) - (Vector3)cell;
        Vector3 localAhead = main.Terrain.ToLocal(rayOrigin + rayDirection) - (Vector3)cell;
        Vector3 dir = localAhead - localOrigin;
        if (dir.LengthSquared() < 0.000001f) return false;
        dir = dir.Normalized();
        if (shape == 0)
        {
            if (!IntersectHalfSpaces(FullCubePlanes, localOrigin, dir, out _, out Vector3 hitNormal))
                return false;
            normal = NormalizeSurfaceNormal(hitNormal);
            // Keep legacy behavior: portal is centered on the hit voxel face.
            Vector3 axis = CoerceAxisNormal(normal);
            normal = axis;
            localPoint = new Vector3(0.5f, 0.5f, 0.5f) + axis * 0.5f;
            return true;
        }
        (Vector3 Normal, float Offset)[]? planes = shape switch
        {
            1 => HalfPlanes,
            2 => Slope1Planes,
            3 => Slope2Planes,
            4 => Slope3Planes,
            5 => Slope4Planes,
            _ => null,
        };
        if (planes == null) return false;
        if (!IntersectHalfSpaces(planes, localOrigin, dir, out Vector3 hit, out Vector3 shapedNormal))
            return false;
        localPoint = ClampLocalSurfacePoint(hit);
        normal = NormalizeSurfaceNormal(shapedNormal);
        return true;
    }

    private static readonly (Vector3 Normal, float Offset)[] FullCubePlanes =
    [
        (Vector3.Left, 0f), (Vector3.Right, 1f),
        (Vector3.Down, 0f), (Vector3.Up, 1f),
        (Vector3.Forward, 0f), (Vector3.Back, 1f),
    ];

    private static readonly (Vector3 Normal, float Offset)[] HalfPlanes =
    [
        (Vector3.Left, 0f), (Vector3.Right, 1f),
        (Vector3.Down, 0f), (Vector3.Up, 0.5f),
        (Vector3.Forward, 0f), (Vector3.Back, 1f),
    ];

    private static readonly (Vector3 Normal, float Offset)[] Slope1Planes =
    [
        (Vector3.Left, 0f), (Vector3.Down, 0f),
        (new Vector3(1f, 1f, 0f), 1f),
        (Vector3.Forward, 0f), (Vector3.Back, 1f),
    ];

    private static readonly (Vector3 Normal, float Offset)[] Slope2Planes =
    [
        (Vector3.Down, 0f), (Vector3.Right, 1f),
        (new Vector3(-1f, 1f, 0f), 0f),
        (Vector3.Forward, 0f), (Vector3.Back, 1f),
    ];

    private static readonly (Vector3 Normal, float Offset)[] Slope3Planes =
    [
        (Vector3.Up, 1f), (Vector3.Left, 0f),
        (new Vector3(1f, -1f, 0f), 0f),
        (Vector3.Forward, 0f), (Vector3.Back, 1f),
    ];

    private static readonly (Vector3 Normal, float Offset)[] Slope4Planes =
    [
        (Vector3.Up, 1f), (Vector3.Right, 1f),
        (new Vector3(-1f, -1f, 0f), -1f),
        (Vector3.Forward, 0f), (Vector3.Back, 1f),
    ];

    private static bool IntersectHalfSpaces((Vector3 Normal, float Offset)[] planes, Vector3 origin,
        Vector3 dir, out Vector3 hitPoint, out Vector3 hitNormal)
    {
        hitPoint = Vector3.Zero;
        hitNormal = Vector3.Up;
        float enter = float.NegativeInfinity;
        float exit = float.PositiveInfinity;
        Vector3 normal = Vector3.Up;
        foreach (var (planeNormal, offset) in planes)
        {
            float denom = planeNormal.Dot(dir);
            float num = offset - planeNormal.Dot(origin);
            if (Mathf.Abs(denom) < 0.000001f)
            {
                if (num < 0f) return false;
                continue;
            }
            float t = num / denom;
            if (denom < 0f)
            {
                if (t > enter)
                {
                    enter = t;
                    normal = planeNormal;
                }
            }
            else if (t < exit)
            {
                exit = t;
            }
            if (enter > exit + 0.0001f) return false;
        }
        if (exit < 0f || enter < -0.0001f || float.IsInfinity(enter) || float.IsInfinity(exit))
            return false;
        hitPoint = origin + dir * Mathf.Max(0f, enter);
        hitNormal = normal;
        return true;
    }

    /// <summary>
    /// Spawn or replace a portal for (ownerPeerId, form) on a legacy axis-aligned cube face.
    /// Existing portal of the same owner/form is queued for deletion. Caller is responsible
    /// for networking.
    /// </summary>
    public static PortalGate? Spawn(Main? main, long ownerPeerId, int form, Vector3I supportCell,
        Vector3 normal, bool isProxy)
    {
        Vector3 axisNormal = CoerceAxisNormal(normal);
        return Spawn(main, ownerPeerId, form, supportCell, axisNormal,
            DefaultLocalPoint(axisNormal), isProxy, -1);
    }

    /// <summary>
    /// Spawn or replace a portal on an exact local surface point (supports hammered half/slope
    /// blocks and arbitrary surface normals). Existing portal of the same owner/form is queued
    /// for deletion. Caller is responsible for networking.
    /// </summary>
    public static PortalGate? Spawn(Main? main, long ownerPeerId, int form, Vector3I supportCell,
        Vector3 normal, Vector3 localSurfacePoint, bool isProxy, int supportShape = -1)
    {
        if (main?.Terrain == null) return null;
        normal = NormalizeSurfaceNormal(normal);
        localSurfacePoint = ClampLocalSurfacePoint(localSurfacePoint);
        form = Mathf.Clamp(form, 0, 1);
        if (main.GetTree() != null)
        {
            foreach (var node in main.GetTree().GetNodesInGroup("portal_gate"))
            {
                if (node is PortalGate existing && GodotObject.IsInstanceValid(existing) &&
                    existing.OwnerPeerId == ownerPeerId && existing.Form == form)
                    existing.QueueFree();
            }
        }
        int shape = supportShape >= 0 ? supportShape : Blocks.ShapeOf(main.GetVoxelModel(supportCell));
        var gate = new PortalGate
        {
            Name = $"PortalGate_{ownerPeerId}_{form}",
            OwnerPeerId = ownerPeerId,
            Form = form,
            SupportCell = supportCell,
            SurfaceNormal = normal,
            LocalSurfacePoint = localSurfacePoint,
            SupportShape = shape,
            IsNetworkProxy = isProxy,
        };
        main.AddChild(gate);
        Vector3 localCenter = (Vector3)supportCell + localSurfacePoint;
        gate.GlobalPosition = main.Terrain.ToGlobal(localCenter) + normal * 0.06f;
        return gate;
    }

    public static PortalGate? FindPortal(Node? root, long ownerPeerId, int form)
    {
        if (root == null) return null;
        foreach (var node in root.GetTree().GetNodesInGroup("portal_gate"))
        {
            if (node is PortalGate gate && GodotObject.IsInstanceValid(gate) && !gate.IsQueuedForDeletion() &&
                gate.OwnerPeerId == ownerPeerId && gate.Form == form)
                return gate;
        }
        return null;
    }

    public static void RemovePortalsOf(Node? root, long ownerPeerId)
    {
        if (root == null || !GodotObject.IsInstanceValid(root)) return;
        foreach (var node in root.GetTree().GetNodesInGroup("portal_gate"))
        {
            if (node is PortalGate gate && GodotObject.IsInstanceValid(gate) && gate.OwnerPeerId == ownerPeerId)
                gate.QueueFree();
        }
    }

    public static void RemoveAll(Node? root)
    {
        if (root == null || !GodotObject.IsInstanceValid(root)) return;
        foreach (var node in root.GetTree().GetNodesInGroup("portal_gate"))
            if (node is PortalGate gate && GodotObject.IsInstanceValid(gate))
                gate.QueueFree();
    }

    /// <summary>Remove only network proxy portals, preserving locally owned host portals.</summary>
    public static void RemoveAllProxies(Node? root)
    {
        if (root == null || !GodotObject.IsInstanceValid(root)) return;
        foreach (var node in root.GetTree().GetNodesInGroup("portal_gate"))
            if (node is PortalGate gate && GodotObject.IsInstanceValid(gate) && gate.IsNetworkProxy)
                gate.QueueFree();
    }

    private void ApplyFrame(int index)
    {
        CurrentFrame = index;
        if (_frames.Length == 0) return;
        var frame = _frames[Mathf.Clamp(index, 0, _frames.Length - 1)];
        if (_material != null) _material.AlbedoTexture = frame.Albedo;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _frameClock += dt;
        if (_frames.Length > 1 && _frameClock >= 0.1f)
        {
            _frameClock -= 0.1f;
            ApplyFrame((CurrentFrame + 1) % _frames.Length);
        }
        if (!IsNetworkProxy)
        {
            _validateTimer -= dt;
            if (_validateTimer <= 0f)
            {
                _validateTimer = 0.35f;
                if (!ValidateSupport())
                {
                    if (GetTree()?.CurrentScene is Main hostMain)
                        hostMain.Network?.NotifyHostPortalRemoved(this);
                    QueueFree();
                    return;
                }
            }
        }
        CheckLocalPlayerTeleport();
        if (!IsNetworkProxy)
            CheckHostileEntityTeleports();
    }

    private bool ValidateSupport()
    {
        if (GetTree()?.CurrentScene is not Main main) return true;
        // Do not discard restored portals while saved voxel edits/shapes are still streaming in.
        if (main.Persistence?.IsRestoringWorldState == true) return true;
        int model = main.GetVoxelModel(SupportCell);
        return model > 0 && Blocks.IsSolidModel(model) && !Blocks.IsCuttableModel(model) &&
            Blocks.ShapeOf(model) == SupportShape;
    }

    /// <summary>Whether the support voxel and hammer shape still match the placed portal.</summary>
    public bool IsSupportValid() => ValidateSupport();

    private PortalGate? FindPartner()
    {
        var tree = GetTree();
        if (tree == null) return null;
        foreach (var node in tree.GetNodesInGroup("portal_gate"))
        {
            if (node is PortalGate gate && gate != this && GodotObject.IsInstanceValid(gate) &&
                !gate.IsQueuedForDeletion() && gate.OwnerPeerId == OwnerPeerId && gate.Form != Form)
                return gate;
        }
        return null;
    }

    private Vector3 PortalUpAxis()
    {
        Vector3 n = SurfaceNormal;
        Vector3 up = Mathf.Abs(n.Dot(Vector3.Up)) > 0.9f ? Vector3.Forward : Vector3.Up;
        up -= n * up.Dot(n);
        return up.LengthSquared() > 0.001f ? up.Normalized() : Vector3.Forward;
    }

    private bool PointInsidePortal(Vector3 point)
    {
        Vector3 rel = point - GlobalPosition;
        if (Mathf.Abs(rel.Dot(SurfaceNormal)) > PlaneTriggerDistance) return false;
        Vector3 tangent = rel - SurfaceNormal * rel.Dot(SurfaceNormal);
        Vector3 upAxis = PortalUpAxis();
        Vector3 rightAxis = SurfaceNormal.Cross(upAxis).Normalized();
        float alongUp = Mathf.Abs(tangent.Dot(upAxis));
        float alongRight = Mathf.Abs(tangent.Dot(rightAxis));
        return alongRight <= PortalWidth * 0.68f && alongUp <= PortalHeight * 0.52f;
    }

    private bool PlayerIntersects(Player player)
    {
        Vector3 basePos = player.GlobalPosition;
        return PointInsidePortal(basePos + Vector3.Up * 0.15f) ||
               PointInsidePortal(basePos + Vector3.Up * 0.9f) ||
               PointInsidePortal(basePos + Vector3.Up * 1.5f);
    }

    private bool EntityIntersects(Entity entity)
    {
        Vector3 basePos = entity.GlobalPosition;
        return PointInsidePortal(basePos + Vector3.Up * 0.3f) ||
               PointInsidePortal(basePos + Vector3.Up * 0.75f);
    }

    private static bool IsCoolingDown(Node entity)
    {
        ulong id = entity.GetInstanceId();
        if (!TeleportCooldownUntil.TryGetValue(id, out double until)) return false;
        double now = Time.GetTicksMsec() / 1000.0;
        if (now < until) return true;
        TeleportCooldownUntil.Remove(id);
        return false;
    }

    private static void MarkTeleported(Node entity)
    {
        TeleportCooldownUntil[entity.GetInstanceId()] = Time.GetTicksMsec() / 1000.0 + TeleportCooldownSeconds;
    }

    private void CheckLocalPlayerTeleport()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        var player = main.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        if (!PlayerIntersects(player) || IsCoolingDown(player)) return;
        var partner = FindPartner();
        if (partner == null) return;

        Vector3 exitDir = partner.SurfaceNormal;
        Vector3 targetCenter = partner.GlobalPosition + exitDir * ExitOffset;
        player.GlobalPosition = targetCenter - Vector3.Up * 0.9f;
        float speed = Mathf.Max(5.0f, player.Velocity.Length());
        Vector3 launch = (exitDir + Vector3.Up * (Mathf.Abs(exitDir.Y) > 0.8f ? 0f : 0.25f)).Normalized();
        player.Velocity = launch * speed;
        MarkTeleported(player);
        TeleportsPerformed++;
        main.Network?.NotifyLocalPlayerTeleported();
    }

    private void CheckHostileEntityTeleports()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        if (main.Network?.IsClient == true) return;
        foreach (string group in new[] { "enemy", "lunar_enemy" })
        {
            foreach (var node in main.GetTree().GetNodesInGroup(group))
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) || entity.IsDead ||
                    entity.IsQueuedForDeletion() || !EntityIntersects(entity) || IsCoolingDown(entity))
                    continue;
                var partner = FindPartner();
                if (partner == null) continue;
                Vector3 exitDir = partner.SurfaceNormal;
                Vector3 targetCenter = partner.GlobalPosition + exitDir * ExitOffset;
                entity.GlobalPosition = targetCenter - Vector3.Up * 0.7f;
                entity.Velocity = exitDir * Mathf.Max(4.5f, entity.Velocity.Length());
                MarkTeleported(entity);
                TeleportsPerformed++;
            }
        }
    }
}
