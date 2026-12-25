using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities;

/// <summary>
/// 3D dust burst using the authentic vanilla Dust.png 8x8 frames (10 px atlas cells,
/// 3 random subframes per DustID, bands of 100 IDs). Vanilla NPC.HitEffect / Projectile
/// code feeds exact DustIDs and counts into this helper instead of invented colored cubes.
/// </summary>
public partial class VanillaDustBurst : Node3D
{
    private sealed class Puff
    {
        public MeshInstance3D Node = null!;
        public Vector3 Velocity;
        public float BaseScale = 1f;
    }

    public int DustId { get; private set; }
    public int PuffCount { get; private set; }
    public float DurationSeconds { get; private set; } = 0.55f;
    public float AgeSeconds { get; private set; }
    public string GroupName { get; private set; } = string.Empty;
    public bool NoGravity { get; private set; }
    public bool UsesVanillaAtlas { get; private set; }

    private readonly List<Puff> _puffs = [];

    public static VanillaDustBurst? Spawn(Node parent, Vector3 worldPosition, int dustId, int count,
        float speed = 1.5f, float spread = 0.6f, float duration = 0.55f, float scale = 1f,
        string group = "vanilla_dust", bool noGravity = false)
    {
        if (count <= 0 || dustId < 0 || dustId > 399) return null;
        var burst = new VanillaDustBurst
        {
            Name = $"VanillaDustBurst_{dustId}",
            DustId = dustId,
            PuffCount = count,
            DurationSeconds = Mathf.Max(0.12f, duration),
            GroupName = group,
            NoGravity = noGravity,
        };
        var atlas = LocalAssets.RawImage("Dust");
        if (atlas == null || atlas.IsEmpty())
        {
            parent.AddChild(burst);
            burst.GlobalPosition = worldPosition;
            burst.AddToGroup(group);
            burst.UsesVanillaAtlas = false;
            return burst;
        }
        burst.UsesVanillaAtlas = true;
        var mesh = new QuadMesh { Size = Vector2.One };
        var materials = new StandardMaterial3D[3];
        for (int sub = 0; sub < 3; sub++)
        {
            int band = dustId / 100;
            int column = dustId % 100;
            var region = new Rect2I(column * 10, (band * 3 + sub) * 10, 8, 8);
            // StandardMaterial3D ignores AtlasTexture remapping in 3D and would
            // otherwise display the whole Dust atlas as a noisy mosaic; bake each
            // authentic 8x8 dust subframe into its own ImageTexture instead.
            var frameImage = atlas.GetRegion(region);
            materials[sub] = new StandardMaterial3D
            {
                AlbedoTexture = ImageTexture.CreateFromImage(frameImage),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                BillboardKeepScale = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            };
        }
        for (int i = 0; i < count; i++)
        {
            float angle = (float)GD.RandRange(0.0, Mathf.Tau);
            float radial = (float)GD.RandRange(0.15, 1.0) * spread;
            float baseScale = (float)GD.RandRange(0.82, 1.2) * scale;
            var puff = new MeshInstance3D
            {
                Name = $"Puff_{i}",
                Mesh = mesh,
                MaterialOverride = materials[i % 3],
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Scale = Vector3.One * (baseScale * 0.25f),
                Position = new Vector3(Mathf.Cos(angle) * radial, (float)GD.RandRange(-0.1, 0.35) * spread,
                    Mathf.Sin(angle) * radial),
            };
            burst._puffs.Add(new Puff
            {
                Node = puff,
                BaseScale = baseScale,
                Velocity = new Vector3(Mathf.Cos(angle), (float)GD.RandRange(-0.2, 0.8),
                    Mathf.Sin(angle)) * speed * radial / Mathf.Max(spread, 0.01f),
            });
            burst.AddChild(puff);
        }
        parent.AddChild(burst);
        burst.GlobalPosition = worldPosition;
        burst.AddToGroup(group);
        burst.AddToGroup("vanilla_dust");
        return burst;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        AgeSeconds += dt;
        float t = Mathf.Clamp(AgeSeconds / Mathf.Max(0.01f, DurationSeconds), 0f, 1f);
        foreach (var puff in _puffs)
        {
            if (!NoGravity)
                puff.Velocity += Vector3.Down * 2.4f * dt;
            puff.Velocity *= 1f - Mathf.Min(0.9f, 1.6f * dt);
            puff.Node.Position += puff.Velocity * dt;
            puff.Node.Scale = Vector3.One * (puff.BaseScale * 0.25f * (1f + t * 0.15f));
            puff.Node.Transparency = t * 0.85f;
        }
        if (t >= 1f)
        {
            QueueFree();
            return;
        }
    }
}
