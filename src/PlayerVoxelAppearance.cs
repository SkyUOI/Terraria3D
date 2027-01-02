using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Manages the 3D voxel player rig exported from <c>resources/model/character.blend</c>:
/// per-instance cloned materials (no cross-player color bleeding), 7-channel multi-tone
/// ramp dyeing, vanilla armor dye effects, modular <c>HairMount</c> slot for future 3D
/// hairstyles, procedural walk/sit animations, and Vortex stealth modulation.
/// </summary>
public static partial class PlayerVoxelAppearance
{
    public const string RootNodeName = "Character_Root";
    public const string HairMountNodeName = "HairMount";
    public const string DefaultHairNodeName = "Head_Hair";
    public const string CustomHairNodeName = "CustomHairMesh";
    public const string DefaultHairModelPattern = "res://resources/model/hair/hair_{0}.glb";
    public const int MinHairStyleId = 1;
    public const int MaxHairStyleId = 228;
    public const int BaldHairStyleId = 16;

    private static readonly Color FixedEyeWhite = new("#ecece8");
    private static readonly Color FixedBuckleGold = new("#a87850");

    private static readonly Dictionary<int, string> RegisteredHairModels = new();
    private static readonly ConditionalWeakTable<Node3D, VoxelRigState> RigStates = new();

    private enum ColorChannel
    {
        Fixed,
        Hair,
        Eye,
        Skin,
        Shirt,
        Undershirt,
        Pants,
        Shoes,
    }

    private readonly record struct ToneSpec(
        ColorChannel Channel,
        float ValueScale,
        float SatScale,
        float HighlightLift,
        int DyeX,
        int DyeY,
        bool ArmorDyeable,
        Color? FixedColor = null);

    // Maps every authored Principled BSDF material from character.blend to its
    // CharacterStyle channel and multi-tone shading stop.
    private static readonly Dictionary<string, ToneSpec> MaterialSpecs = new(StringComparer.Ordinal)
    {
        // Hair (includes TeamHairDye override via EffectiveCharacterStyle)
        ["Mat_HAIR_HIGHLIGHT"] = new(ColorChannel.Hair, 1.32f, 0.88f, 0.14f, 10, 4, false),
        ["Mat_HAIR_LIGHT"] = new(ColorChannel.Hair, 1.18f, 0.94f, 0.06f, 16, 8, false),
        ["Mat_HAIR_MID"] = new(ColorChannel.Hair, 1.00f, 1.00f, 0.00f, 20, 12, false),
        ["Mat_HAIR_DARK"] = new(ColorChannel.Hair, 0.68f, 1.12f, 0.00f, 24, 16, false),

        // Eyes
        ["Mat_EYE_PUPIL"] = new(ColorChannel.Eye, 1.00f, 1.00f, 0.00f, 20, 20, false),
        ["Mat_EYE_WHITE"] = new(ColorChannel.Fixed, 1.00f, 1.00f, 0.00f, 20, 20, false, FixedEyeWhite),

        // Skin
        ["Mat_SKIN_BASE"] = new(ColorChannel.Skin, 1.00f, 1.00f, 0.00f, 20, 22, false),
        ["Mat_SKIN_SHADE"] = new(ColorChannel.Skin, 0.83f, 1.10f, 0.00f, 20, 24, false),
        ["Mat_SKIN_DEEP"] = new(ColorChannel.Skin, 0.66f, 1.18f, 0.00f, 20, 26, false),

        // Shirt (dyeable by armor dye)
        ["Mat_SHIRT_LIGHT"] = new(ColorChannel.Shirt, 1.12f, 0.94f, 0.07f, 12, 26, true),
        ["Mat_SHIRT_MID"] = new(ColorChannel.Shirt, 1.00f, 1.00f, 0.00f, 20, 31, true),
        ["Mat_SHIRT_SHADE"] = new(ColorChannel.Shirt, 0.76f, 1.10f, 0.00f, 28, 36, true),

        // Undershirt / cuffs / suspenders / belt (dyeable by armor dye; buckle stays gold)
        ["Mat_CUFF_LIGHT"] = new(ColorChannel.Undershirt, 1.15f, 0.94f, 0.05f, 10, 32, true),
        ["Mat_CUFF_DARK"] = new(ColorChannel.Undershirt, 0.88f, 1.06f, 0.00f, 14, 36, true),
        ["Mat_SUSPENDER_LIGHT"] = new(ColorChannel.Undershirt, 1.00f, 1.00f, 0.00f, 16, 28, true),
        ["Mat_SUSPENDER_DARK"] = new(ColorChannel.Undershirt, 0.72f, 1.10f, 0.00f, 24, 34, true),
        ["Mat_BELT_MID"] = new(ColorChannel.Undershirt, 0.85f, 1.05f, 0.00f, 20, 39, true),
        ["Mat_BELT_DARK"] = new(ColorChannel.Undershirt, 0.58f, 1.12f, 0.00f, 26, 40, true),
        ["Mat_BUCKLE_GOLD"] = new(ColorChannel.Fixed, 1.00f, 1.00f, 0.00f, 20, 40, false, FixedBuckleGold),

        // Pants (dyeable by armor dye)
        ["Mat_PANT_LIGHT"] = new(ColorChannel.Pants, 1.18f, 0.94f, 0.06f, 14, 42, true),
        ["Mat_PANT_MID"] = new(ColorChannel.Pants, 1.00f, 1.00f, 0.00f, 20, 45, true),
        ["Mat_PANT_DARK"] = new(ColorChannel.Pants, 0.68f, 1.12f, 0.00f, 26, 48, true),

        // Boots / shoes (dyeable by armor dye)
        ["Mat_BOOT_LIGHT"] = new(ColorChannel.Shoes, 1.22f, 0.92f, 0.08f, 14, 50, true),
        ["Mat_BOOT_MID"] = new(ColorChannel.Shoes, 1.00f, 1.00f, 0.00f, 20, 52, true),
        ["Mat_BOOT_DARK"] = new(ColorChannel.Shoes, 0.72f, 1.10f, 0.00f, 26, 54, true),
        ["Mat_BOOT_SOLE"] = new(ColorChannel.Shoes, 0.52f, 1.05f, 0.00f, 20, 55, true),
    };

    private sealed class MaterialEntry
    {
        public required string BaseName { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required ToneSpec Spec { get; init; }
        public required Color AuthoredColor { get; init; }
        public Color BaseColor { get; set; }
        public bool IsCustomHair { get; init; }
    }

    private sealed class VoxelRigState
    {
        public required Node3D Root { get; init; }
        public Node3D? HeadFace { get; init; }
        public Node3D? HairMount { get; init; }
        public Node3D? DefaultHair { get; init; }
        public Node3D? Torso { get; init; }
        public Node3D? ArmL { get; init; }
        public Node3D? ArmR { get; init; }
        public Node3D? LegL { get; init; }
        public Node3D? LegR { get; init; }
        public Node3D? BootL { get; init; }
        public Node3D? BootR { get; init; }

        public Vector3 RestRootPos { get; init; }
        public Vector3 RestArmLRot { get; init; }
        public Vector3 RestArmRRot { get; init; }
        public Vector3 RestLegLRot { get; init; }
        public Vector3 RestLegRRot { get; init; }

        public List<MaterialEntry> Materials { get; } = [];
        public Node3D? CustomHairInstance { get; set; }
        public int LoadedHairStyleId { get; set; } = -1;
        public string? LoadedHairPath { get; set; }
        public int RequestedHairStyleId { get; set; } = 1;
        public bool StealthActive { get; set; }
        public float StealthLevel { get; set; } = 1f;
        public bool Sitting { get; set; }
        public bool HasAnimatedDye { get; set; }
    }

    [GeneratedRegex(@"[._]\d{3}$")]
    private static partial Regex DuplicateSuffixRegex();

    public static bool HasVoxelModel(Node3D? modelRoot) =>
        modelRoot != null && GodotObject.IsInstanceValid(modelRoot) &&
        modelRoot.GetNodeOrNull<Node3D>(RootNodeName) != null;

    /// <summary>Register a 3D hairstyle GLB/scene resource path for the HairMount slot.</summary>
    public static void RegisterHairModel(int hairStyleId, string resourcePath)
    {
        if (string.IsNullOrWhiteSpace(resourcePath))
            RegisteredHairModels.Remove(hairStyleId);
        else
            RegisteredHairModels[hairStyleId] = resourcePath;
    }

    public static void ClearRegisteredHairModels() => RegisteredHairModels.Clear();

    public static bool IsAnimatedDyeActive(Node3D? modelRoot) =>
        modelRoot != null && RigStates.TryGetValue(modelRoot, out var rig) && rig.HasAnimatedDye;

    public static int GetLoadedHairStyleId(Node3D? modelRoot) =>
        modelRoot != null && GodotObject.IsInstanceValid(modelRoot) &&
        RigStates.TryGetValue(modelRoot, out var rig) && GodotObject.IsInstanceValid(rig.Root)
            ? rig.LoadedHairStyleId
            : -1;

    public static bool HasCustomHair(Node3D? modelRoot) =>
        modelRoot != null && GodotObject.IsInstanceValid(modelRoot) &&
        RigStates.TryGetValue(modelRoot, out var rig) && GodotObject.IsInstanceValid(rig.Root) &&
        rig.CustomHairInstance != null && GodotObject.IsInstanceValid(rig.CustomHairInstance) &&
        rig.CustomHairInstance.Visible && rig.CustomHairInstance.GetParent() == rig.HairMount;

    public static bool IsDefaultHairVisible(Node3D? modelRoot)
    {
        if (modelRoot == null || !GodotObject.IsInstanceValid(modelRoot)) return false;
        if (RigStates.TryGetValue(modelRoot, out var rig) && GodotObject.IsInstanceValid(rig.Root))
            return rig.DefaultHair != null && GodotObject.IsInstanceValid(rig.DefaultHair) && rig.DefaultHair.Visible;
        var root = modelRoot.GetNodeOrNull<Node3D>(RootNodeName);
        var hairMount = root?.GetNodeOrNull<Node3D>(HairMountNodeName);
        var defaultHair = hairMount?.GetNodeOrNull<Node3D>(DefaultHairNodeName)
                          ?? root?.GetNodeOrNull<Node3D>(DefaultHairNodeName);
        return defaultHair != null && defaultHair.Visible;
    }

    /// <summary>Apply character style, optional armor dye, hair model lookup, and pose.</summary>
    public static void Apply(
        Node3D modelRoot,
        Equipment? equipment,
        CharacterStyle? style,
        DyeVisual? dye,
        int frameIndex = 0,
        bool sitting = false)
    {
        _ = equipment; // Reserved for future 3D armor/accessory meshes.
        var rig = GetOrCreateRig(modelRoot);
        if (rig == null) return;

        var resolvedStyle = style ?? new CharacterStyle();
        ApplyHairStyle(rig, resolvedStyle.HairStyle);

        Color hairCol = resolvedStyle.HairColor ?? PlayerAppearance.DefaultHair;
        Color eyeCol = resolvedStyle.EyeColor ?? PlayerAppearance.DefaultEyePupil;
        Color skinCol = resolvedStyle.SkinColor ?? PlayerAppearance.DefaultSkin;
        Color shirtCol = resolvedStyle.ShirtColor ?? PlayerAppearance.DefaultShirt;
        Color undershirtCol = resolvedStyle.UndershirtColor ?? PlayerAppearance.DefaultUndershirt;
        Color pantsCol = resolvedStyle.PantsColor ?? PlayerAppearance.DefaultPants;
        Color shoesCol = resolvedStyle.ShoesColor ?? PlayerAppearance.DefaultShoes;

        rig.HasAnimatedDye = dye?.Glow == true ||
                             dye?.Kind is DyeShaderKind.Rainbow or DyeShaderKind.MidnightRainbow or
                                 DyeShaderKind.LivingRainbow or DyeShaderKind.LivingFlame or
                                 DyeShaderKind.LivingOcean or DyeShaderKind.Prismatic or
                                 DyeShaderKind.Flow or DyeShaderKind.Twilight or
                                 DyeShaderKind.Hades or DyeShaderKind.Gel or
                                 DyeShaderKind.Nebula or DyeShaderKind.ShiftingSands;

        foreach (var entry in rig.Materials)
        {
            Color target = entry.Spec.Channel switch
            {
                ColorChannel.Fixed => entry.Spec.FixedColor ?? entry.AuthoredColor,
                ColorChannel.Hair => DeriveTone(hairCol, entry.Spec.ValueScale, entry.Spec.SatScale, entry.Spec.HighlightLift),
                ColorChannel.Eye => DeriveTone(eyeCol, entry.Spec.ValueScale, entry.Spec.SatScale, entry.Spec.HighlightLift),
                ColorChannel.Skin => DeriveTone(skinCol, entry.Spec.ValueScale, entry.Spec.SatScale, entry.Spec.HighlightLift),
                ColorChannel.Shirt => DeriveTone(shirtCol, entry.Spec.ValueScale, entry.Spec.SatScale, entry.Spec.HighlightLift),
                ColorChannel.Undershirt => DeriveTone(undershirtCol, entry.Spec.ValueScale, entry.Spec.SatScale, entry.Spec.HighlightLift),
                ColorChannel.Pants => DeriveTone(pantsCol, entry.Spec.ValueScale, entry.Spec.SatScale, entry.Spec.HighlightLift),
                ColorChannel.Shoes => DeriveTone(shoesCol, entry.Spec.ValueScale, entry.Spec.SatScale, entry.Spec.HighlightLift),
                _ => entry.AuthoredColor,
            };

            if (dye != null && entry.Spec.ArmorDyeable)
            {
                target = PlayerAppearance.ApplyDye(
                    target, dye, entry.Spec.DyeX, entry.Spec.DyeY, frameIndex,
                    PlayerAppearance.BodyPixelWidth, PlayerAppearance.BodyPixelHeight);
            }

            entry.BaseColor = target;
            if (!rig.StealthActive)
            {
                entry.Material.AlbedoColor = target;
                entry.Material.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
                entry.Material.EmissionEnabled = false;
                entry.Material.EmissionEnergyMultiplier = 0f;
            }
        }

        if (rig.StealthActive)
            ApplyStealthToRig(rig, true, rig.StealthLevel);

        rig.Root.Visible = true;
        rig.Sitting = sitting;
        if (sitting)
            ApplyPose(modelRoot, 0f, false, true);
        else if (frameIndex == 0)
            ApplyPose(modelRoot, 0f, false, false);
    }

    /// <summary>Drive smooth procedural walk/sit/idle pose on the 3D voxel limbs.</summary>
    public static void ApplyPose(Node3D? modelRoot, float walkPhase, bool moving, bool sitting)
    {
        if (modelRoot == null || !GodotObject.IsInstanceValid(modelRoot)) return;
        var rig = GetOrCreateRig(modelRoot);
        if (rig == null) return;

        rig.Sitting = sitting;
        if (sitting)
        {
            // Character_Root children live in local space facing +Z (after root's 180 deg Y rotation).
            // Negative X rotation lifts a downward limb (-Y) forward toward +Z.
            float legSit = -Mathf.DegToRad(75f);
            float armSit = -Mathf.DegToRad(18f);
            rig.Root.Position = rig.RestRootPos + new Vector3(0f, -0.14f, 0f);
            if (rig.LegL != null) rig.LegL.Rotation = rig.RestLegLRot + new Vector3(legSit, 0f, 0f);
            if (rig.LegR != null) rig.LegR.Rotation = rig.RestLegRRot + new Vector3(legSit, 0f, 0f);
            if (rig.ArmL != null) rig.ArmL.Rotation = rig.RestArmLRot + new Vector3(armSit, 0f, 0f);
            if (rig.ArmR != null) rig.ArmR.Rotation = rig.RestArmRRot + new Vector3(armSit, 0f, 0f);
            return;
        }

        if (moving)
        {
            float swing = Mathf.Sin(walkPhase) * Mathf.DegToRad(32f);
            float bob = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.045f;
            rig.Root.Position = rig.RestRootPos + new Vector3(0f, bob, 0f);
            if (rig.LegL != null) rig.LegL.Rotation = rig.RestLegLRot + new Vector3(swing, 0f, 0f);
            if (rig.LegR != null) rig.LegR.Rotation = rig.RestLegRRot + new Vector3(-swing, 0f, 0f);
            if (rig.ArmL != null) rig.ArmL.Rotation = rig.RestArmLRot + new Vector3(-swing * 0.85f, 0f, 0f);
            if (rig.ArmR != null) rig.ArmR.Rotation = rig.RestArmRRot + new Vector3(swing * 0.85f, 0f, 0f);
            return;
        }

        rig.Root.Position = rig.RestRootPos;
        if (rig.LegL != null) rig.LegL.Rotation = rig.RestLegLRot;
        if (rig.LegR != null) rig.LegR.Rotation = rig.RestLegRRot;
        if (rig.ArmL != null) rig.ArmL.Rotation = rig.RestArmLRot;
        if (rig.ArmR != null) rig.ArmR.Rotation = rig.RestArmRRot;
    }

    /// <summary>Apply or clear Vortex stealth translucency/glow on all cloned 3D materials.</summary>
    public static void ApplyStealth(Node3D? modelRoot, bool active, float stealth)
    {
        if (modelRoot == null || !GodotObject.IsInstanceValid(modelRoot)) return;
        var rig = GetOrCreateRig(modelRoot);
        if (rig == null) return;
        rig.StealthActive = active;
        rig.StealthLevel = stealth;
        ApplyStealthToRig(rig, active, stealth);
    }

    /// <summary>Inspection helper for regression tests.</summary>
    public static bool TryGetMaterialColor(Node3D? modelRoot, string materialName, out Color color)
    {
        color = Colors.Transparent;
        if (modelRoot == null || !GodotObject.IsInstanceValid(modelRoot)) return false;
        var rig = GetOrCreateRig(modelRoot);
        if (rig == null) return false;
        if (rig.CustomHairInstance != null && GodotObject.IsInstanceValid(rig.CustomHairInstance))
        {
            foreach (var entry in rig.Materials)
            {
                if (entry.IsCustomHair && string.Equals(entry.BaseName, materialName, StringComparison.Ordinal))
                {
                    color = entry.Material.AlbedoColor;
                    return true;
                }
            }
        }
        foreach (var entry in rig.Materials)
        {
            if (string.Equals(entry.BaseName, materialName, StringComparison.Ordinal))
            {
                color = entry.Material.AlbedoColor;
                return true;
            }
        }
        return false;
    }

    /// <summary>Generate a shaded tone preserving voxel light/mid/dark hierarchy.</summary>
    public static Color DeriveTone(Color target, float valueScale, float satScale, float highlightLift)
    {
        target.ToHsv(out float h, out float s, out float v);
        float nv = Mathf.Clamp(v * valueScale + (highlightLift > 0f ? highlightLift * (1f - v) : 0f), 0.02f, 1f);
        float ns = Mathf.Clamp(s * satScale, 0f, 1f);
        if (highlightLift > 0f && v > 0.85f)
            ns *= 1f - highlightLift * 0.5f;
        return Color.FromHsv(h, ns, nv, 1f);
    }

    private static void ApplyStealthToRig(VoxelRigState rig, bool active, float stealth)
    {
        var tint = new Color(0.74f, 0.95f, 1f);
        float alpha = Mathf.Lerp(1f, 0.42f, 1f - stealth);
        foreach (var entry in rig.Materials)
        {
            var mat = entry.Material;
            if (active)
            {
                Color blended = entry.BaseColor.Lerp(tint, 0.55f);
                blended.A = alpha;
                mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                mat.AlbedoColor = blended;
                mat.EmissionEnabled = true;
                mat.Emission = new Color(0.25f, 0.68f, 1.0f);
                mat.EmissionEnergyMultiplier = 0.45f * (1f - stealth);
            }
            else
            {
                mat.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
                mat.AlbedoColor = entry.BaseColor;
                mat.EmissionEnabled = false;
                mat.EmissionEnergyMultiplier = 0f;
            }
        }
    }

    private static void ClearCustomHair(VoxelRigState rig)
    {
        if (rig.CustomHairInstance != null && GodotObject.IsInstanceValid(rig.CustomHairInstance))
        {
            if (rig.CustomHairInstance.GetParent() == rig.HairMount)
                rig.HairMount?.RemoveChild(rig.CustomHairInstance);
            rig.CustomHairInstance.QueueFree();
        }
        rig.CustomHairInstance = null;
        rig.Materials.RemoveAll(m => m.IsCustomHair);
    }

    private static void ApplyHairStyle(VoxelRigState rig, int hairStyleId)
    {
        int resolvedId = Math.Clamp(hairStyleId, MinHairStyleId, MaxHairStyleId);
        rig.RequestedHairStyleId = resolvedId;
        if (rig.HairMount == null) return;

        bool hasOverride = RegisteredHairModels.TryGetValue(resolvedId, out var registered) &&
                           ResourceLoader.Exists(registered);

        // Bald hairstyle (#16): hide embedded Head_Hair and avoid scene instantiation unless overridden.
        if (resolvedId == BaldHairStyleId && !hasOverride)
        {
            if (rig.LoadedHairStyleId == resolvedId &&
                rig.LoadedHairPath == null &&
                rig.CustomHairInstance == null &&
                (rig.DefaultHair == null || !rig.DefaultHair.Visible))
            {
                return;
            }

            ClearCustomHair(rig);
            if (rig.DefaultHair != null) rig.DefaultHair.Visible = false;
            rig.LoadedHairStyleId = resolvedId;
            rig.LoadedHairPath = null;
            return;
        }

        // Default hairstyle (#1): zero-overhead fast path using embedded Head_Hair unless overridden.
        if (resolvedId == MinHairStyleId && !hasOverride)
        {
            if (rig.LoadedHairStyleId == resolvedId &&
                rig.LoadedHairPath == null &&
                rig.CustomHairInstance == null &&
                (rig.DefaultHair == null || rig.DefaultHair.Visible))
            {
                return;
            }

            ClearCustomHair(rig);
            if (rig.DefaultHair != null) rig.DefaultHair.Visible = true;
            rig.LoadedHairStyleId = resolvedId;
            rig.LoadedHairPath = null;
            return;
        }

        string? hairPath = hasOverride ? registered : null;
        if (hairPath == null)
        {
            string conventionPath = string.Format(DefaultHairModelPattern, resolvedId);
            if (ResourceLoader.Exists(conventionPath))
                hairPath = conventionPath;
        }

        if (rig.LoadedHairStyleId == resolvedId &&
            string.Equals(rig.LoadedHairPath, hairPath, StringComparison.Ordinal) &&
            (hairPath == null || (rig.CustomHairInstance != null && GodotObject.IsInstanceValid(rig.CustomHairInstance))))
        {
            return;
        }

        ClearCustomHair(rig);

        if (hairPath != null && ResourceLoader.Load<PackedScene>(hairPath) is { } packed)
        {
            var custom = packed.Instantiate<Node3D>();
            custom.Name = CustomHairNodeName;
            rig.HairMount.AddChild(custom);
            CloneMaterialsRecursive(custom, rig.Materials, isCustomHair: true);
            rig.CustomHairInstance = custom;
            if (rig.DefaultHair != null) rig.DefaultHair.Visible = false;
            rig.LoadedHairStyleId = resolvedId;
            rig.LoadedHairPath = hairPath;
            return;
        }

        if (rig.DefaultHair != null) rig.DefaultHair.Visible = true;
        rig.LoadedHairStyleId = resolvedId;
        rig.LoadedHairPath = null;
    }

    private static VoxelRigState? GetOrCreateRig(Node3D modelRoot)
    {
        if (RigStates.TryGetValue(modelRoot, out var existing))
            return GodotObject.IsInstanceValid(existing.Root) ? existing : null;

        var root = modelRoot.GetNodeOrNull<Node3D>(RootNodeName);
        if (root == null) return null;

        var hairMount = root.GetNodeOrNull<Node3D>(HairMountNodeName);
        var defaultHair = hairMount?.GetNodeOrNull<Node3D>(DefaultHairNodeName)
                          ?? root.GetNodeOrNull<Node3D>(DefaultHairNodeName);
        var legL = root.GetNodeOrNull<Node3D>("Leg_L");
        var legR = root.GetNodeOrNull<Node3D>("Leg_R");
        var state = new VoxelRigState
        {
            Root = root,
            HeadFace = root.GetNodeOrNull<Node3D>("Head_Face"),
            HairMount = hairMount,
            DefaultHair = defaultHair,
            Torso = root.GetNodeOrNull<Node3D>("Torso_Shirt"),
            ArmL = root.GetNodeOrNull<Node3D>("Arm_L"),
            ArmR = root.GetNodeOrNull<Node3D>("Arm_R"),
            LegL = legL,
            LegR = legR,
            BootL = legL?.GetNodeOrNull<Node3D>("Boot_L") ?? root.GetNodeOrNull<Node3D>("Boot_L"),
            BootR = legR?.GetNodeOrNull<Node3D>("Boot_R") ?? root.GetNodeOrNull<Node3D>("Boot_R"),
            RestRootPos = root.Position,
            RestArmLRot = root.GetNodeOrNull<Node3D>("Arm_L")?.Rotation ?? Vector3.Zero,
            RestArmRRot = root.GetNodeOrNull<Node3D>("Arm_R")?.Rotation ?? Vector3.Zero,
            RestLegLRot = legL?.Rotation ?? Vector3.Zero,
            RestLegRRot = legR?.Rotation ?? Vector3.Zero,
        };

        CloneMaterialsRecursive(root, state.Materials, isCustomHair: false);
        RigStates.AddOrUpdate(modelRoot, state);
        return state;
    }

    private static void CloneMaterialsRecursive(Node node, List<MaterialEntry> targetList, bool isCustomHair)
    {
        if (node is MeshInstance3D meshInst && meshInst.Mesh != null)
        {
            meshInst.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            int surfaceCount = meshInst.Mesh.GetSurfaceCount();
            for (int i = 0; i < surfaceCount; i++)
            {
                var src = meshInst.GetSurfaceOverrideMaterial(i) ?? meshInst.Mesh.SurfaceGetMaterial(i);
                if (src is not StandardMaterial3D std) continue;

                var cloned = (StandardMaterial3D)std.Duplicate();
                cloned.TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest;
                meshInst.SetSurfaceOverrideMaterial(i, cloned);

                string rawName = !string.IsNullOrEmpty(std.ResourceName)
                    ? std.ResourceName
                    : (meshInst.Mesh is ArrayMesh arrayMesh ? arrayMesh.SurfaceGetName(i) : string.Empty);
                string baseName = NormalizeMaterialName(rawName);
                if (string.IsNullOrEmpty(cloned.ResourceName))
                    cloned.ResourceName = baseName;
                if (!MaterialSpecs.TryGetValue(baseName, out var spec))
                {
                    spec = isCustomHair
                        ? new ToneSpec(ColorChannel.Hair, 1.00f, 1.00f, 0.00f, 20, 12, false)
                        : new ToneSpec(ColorChannel.Fixed, 1.00f, 1.00f, 0.00f, 20, 20, false, cloned.AlbedoColor);
                }

                targetList.Add(new MaterialEntry
                {
                    BaseName = baseName,
                    Material = cloned,
                    Spec = spec,
                    AuthoredColor = cloned.AlbedoColor,
                    BaseColor = cloned.AlbedoColor,
                    IsCustomHair = isCustomHair,
                });
            }
        }

        foreach (var child in node.GetChildren())
            CloneMaterialsRecursive(child, targetList, isCustomHair);
    }

    private static string NormalizeMaterialName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        return MaterialSpecs.ContainsKey(raw) ? raw : DuplicateSuffixRegex().Replace(raw, string.Empty);
    }
}
