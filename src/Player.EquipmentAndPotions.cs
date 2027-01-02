using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terraria3D.audio;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding.hooks;
using Terraria3D.world;

namespace Terraria3D;

public partial class Player
{
    private void SetupHeldItemViewModel()
    {
        if (_camera3D == null) return;
        _heldItemMat = new StandardMaterial3D
        {
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _heldVoxelMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _heldItemQuad = new QuadMesh { Size = new Vector2(0.36f, 0.36f) };
        _heldItemMesh = new MeshInstance3D
        {
            Name = "HeldItemViewModel",
            Mesh = _heldItemQuad,
            MaterialOverride = _heldItemMat,
            Position = new Vector3(0.34f, -0.24f, -0.58f),
            RotationDegrees = new Vector3(0f, -18f, -12f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _camera3D.AddChild(_heldItemMesh);

        _handTorchLight = new OmniLight3D
        {
            Name = "HandTorchLight",
            Position = new Vector3(0f, 0.4f, 0f),
            LightColor = new Color(1f, 0.72f, 0.36f),
            LightEnergy = 2.2f,
            OmniRange = 8.5f,
            Visible = false,
        };
        AddChild(_handTorchLight);
        SetupHeldGlowstickLight();
    }

    private void ClearHeldItemSurfaceOverrides()
    {
        if (_heldItemMesh == null) return;
        _heldItemMesh.MaterialOverride = null;
        int slots = _heldItemMesh.GetSurfaceOverrideMaterialCount();
        for (int i = 0; i < slots; i++)
            _heldItemMesh.SetSurfaceOverrideMaterial(i, null);
    }

    private void ApplyHeldTorchMaterials(ArrayMesh activeMesh, int style, bool isLit)
    {
        if (_heldItemMesh == null) return;
        ClearHeldItemSurfaceOverrides();
        var shader = PlacedTorch.LoadTorchShader();
        if (shader == null)
        {
            _heldItemMesh.MaterialOverride = _heldVoxelMat;
            return;
        }

        _heldTorchShaftMat ??= new ShaderMaterial { Shader = shader };
        _heldTorchFlameMat ??= new ShaderMaterial { Shader = shader };

        int shaftIdx = 0;
        int flameIdx = -1;
        int surfaceCount = activeMesh.GetSurfaceCount();
        for (int i = 0; i < surfaceCount; i++)
        {
            var mat = activeMesh.SurfaceGetMaterial(i) as StandardMaterial3D;
            bool isFlame = mat != null && (mat.ResourceName == "Flame" || mat.EmissionEnabled);
            if (isFlame && flameIdx < 0) flameIdx = i;
            else if (!isFlame) shaftIdx = i;
        }

        Color baseLight = TorchGodCatalog.StyleLightColor(style);
        if (isLit)
        {
            Vector3 warmShaftTint = new(
                Mathf.Lerp(0.92f, Mathf.Clamp(baseLight.R, 0.72f, 1.15f), 0.30f),
                Mathf.Lerp(0.92f, Mathf.Clamp(baseLight.G, 0.72f, 1.15f), 0.30f),
                Mathf.Lerp(0.92f, Mathf.Clamp(baseLight.B, 0.72f, 1.15f), 0.30f));
            _heldTorchShaftMat.SetShaderParameter("light_tint", warmShaftTint);
            _heldTorchShaftMat.SetShaderParameter("shade_strength", 0.28f);
            _heldTorchShaftMat.SetShaderParameter("emissive_boost", 0.0f);
            _heldTorchShaftMat.SetShaderParameter("is_flame", 0.0f);
            if (shaftIdx >= 0 && shaftIdx < surfaceCount)
                _heldItemMesh.SetSurfaceOverrideMaterial(shaftIdx, _heldTorchShaftMat);

            if (flameIdx >= 0 && flameIdx < surfaceCount)
            {
                float flameBaseY = activeMesh.HasMeta("flame_base_y")
                    ? (float)activeMesh.GetMeta("flame_base_y").AsDouble()
                    : 10f;
                _heldTorchFlameMat.SetShaderParameter("shade_strength", 0.14f);
                _heldTorchFlameMat.SetShaderParameter("emissive_boost", 0.14f);
                _heldTorchFlameMat.SetShaderParameter("is_flame", 1.0f);
                _heldTorchFlameMat.SetShaderParameter("flame_base_y", flameBaseY);
                _heldTorchFlameMat.SetShaderParameter("phase_seed", 0.5f);
                _heldItemMesh.SetSurfaceOverrideMaterial(flameIdx, _heldTorchFlameMat);
            }
        }
        else
        {
            _heldTorchShaftMat.SetShaderParameter("light_tint", new Vector3(0.56f, 0.58f, 0.64f));
            _heldTorchShaftMat.SetShaderParameter("shade_strength", 0.32f);
            _heldTorchShaftMat.SetShaderParameter("emissive_boost", 0.0f);
            _heldTorchShaftMat.SetShaderParameter("is_flame", 0.0f);
            if (surfaceCount > 0)
                _heldItemMesh.SetSurfaceOverrideMaterial(0, _heldTorchShaftMat);
        }
    }

    private void UpdateHeldTorchDynamicAnimation(int style, bool isLit)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (_handTorchLight != null)
        {
            _handTorchLight.Visible = isLit;
            if (isLit)
            {
                Color c = TorchGodCatalog.StyleDynamicLightColor(style, now);
                _handTorchLight.LightColor = new Color(
                    Mathf.Clamp(c.R, 0.08f, 1.0f),
                    Mathf.Clamp(c.G, 0.08f, 1.0f),
                    Mathf.Clamp(c.B, 0.08f, 1.0f));
            }
        }
        if (!isLit || _heldTorchFlameMat == null) return;

        float t = (float)now + 0.5f;
        float flicker = 1.04f + 0.07f * Mathf.Sin(t * 14.5f) + 0.04f * Mathf.Sin(t * 23.2f);
        if (style == TorchGodCatalog.StyleRainbow)
        {
            Color dyn = TorchGodCatalog.StyleDynamicLightColor(style, now);
            Vector3 tint = new(
                Mathf.Lerp(0.28f, 1.15f, Mathf.Clamp(dyn.R, 0f, 1f)) * flicker,
                Mathf.Lerp(0.28f, 1.15f, Mathf.Clamp(dyn.G, 0f, 1f)) * flicker,
                Mathf.Lerp(0.28f, 1.15f, Mathf.Clamp(dyn.B, 0f, 1f)) * flicker);
            _heldTorchFlameMat.SetShaderParameter("light_tint", tint);
            _heldTorchShaftMat?.SetShaderParameter("light_tint", new Vector3(
                Mathf.Lerp(0.84f, tint.X, 0.25f),
                Mathf.Lerp(0.84f, tint.Y, 0.25f),
                Mathf.Lerp(0.84f, tint.Z, 0.25f)));
        }
        else if (style is TorchGodCatalog.StyleDemon or TorchGodCatalog.StyleShimmer)
        {
            Color dyn = TorchGodCatalog.StyleDynamicLightColor(style, now);
            Vector3 tint = new(
                Mathf.Lerp(0.78f, 1.18f, Mathf.Clamp(dyn.R, 0f, 1f)) * flicker,
                Mathf.Lerp(0.78f, 1.18f, Mathf.Clamp(dyn.G, 0f, 1f)) * flicker,
                Mathf.Lerp(0.78f, 1.18f, Mathf.Clamp(dyn.B, 0f, 1f)) * flicker);
            _heldTorchFlameMat.SetShaderParameter("light_tint", tint);
        }
        else
        {
            _heldTorchFlameMat.SetShaderParameter("light_tint", Vector3.One * flicker);
        }
    }

    private void UpdateHeldItemVisual(float delta)
    {
        if (_heldItemMesh == null || _heldItemMat == null) return;

        var selected = Inventory.SelectedItem;
        string itemId = (selected != null && !selected.IsEmpty && !string.IsNullOrEmpty(selected.ItemId))
            ? selected.ItemId
            : string.Empty;

        // Vanilla BiomeTorchHoldStyle + underwater / Torch God held torch states (Player.cs:41593).
        bool isTorch = TorchGodCatalog.TryGetStyleFromItemId(itemId, out int heldTorchStyle);
        string iconItemId = itemId;
        bool heldTorchLit = false;
        if (isTorch)
        {
            if (heldTorchStyle == TorchGodCatalog.StyleTorch && UnlockedBiomeTorches && UsingBiomeTorches)
            {
                _torchBiomeStyleTimer -= delta;
                if (_cachedBiomeTorchStyle < 0 || _torchBiomeStyleTimer <= 0f)
                {
                    _cachedBiomeTorchStyle = TorchGodCatalog.ResolveBiomeStyle(_main, GlobalPosition);
                    _torchBiomeStyleTimer = 0.5f;
                }
                heldTorchStyle = _cachedBiomeTorchStyle;
            }
            else
            {
                _cachedBiomeTorchStyle = -1;
                _torchBiomeStyleTimer = 0f;
            }
            iconItemId = TorchGodCatalog.StyleItemId(heldTorchStyle);

            FluidType heldFluid = _main?.FluidSystem?.GetFluidAt(GlobalPosition + Vector3.Up * Constants.BlockSize) ?? FluidType.None;
            if (heldFluid == FluidType.None)
                heldFluid = _main?.FluidSystem?.GetFluidAt(GlobalPosition) ?? FluidType.None;
            bool submerged = heldFluid != FluidType.None;
            bool happyFunTorchTime = _main?.TorchGod?.IsEventActive == true;
            heldTorchLit = (!submerged || TorchGodCatalog.IsWaterTorch(heldTorchStyle)) && !happyFunTorchTime;
        }
        else
        {
            _cachedBiomeTorchStyle = -1;
            _torchBiomeStyleTimer = 0f;
        }

        bool heldChanged = itemId != _lastHeldItemId || iconItemId != _lastHeldIconItemId ||
            (isTorch && heldTorchLit != _lastHeldTorchLit);
        if (heldChanged)
        {
            _lastHeldItemId = itemId;
            _lastHeldIconItemId = iconItemId;
            _lastHeldTorchLit = isTorch && heldTorchLit;
            ClearHeldItemSurfaceOverrides();
            _heldTorchActive = false;
            _heldTorchStyle = -1;
            _heldTorchLit = false;

            ArrayMesh? voxelMesh = null;
            if (isTorch)
            {
                ArrayMesh? litMesh = DropVisual.ModelFor(iconItemId) ?? DropVisual.ModelFor("Torch");
                ArrayMesh? offMesh = litMesh != null && litMesh.HasMeta("off_mesh")
                    ? litMesh.GetMeta("off_mesh").As<ArrayMesh>()
                    : null;
                voxelMesh = heldTorchLit ? litMesh : (offMesh ?? litMesh);
                if (voxelMesh != null)
                {
                    _heldTorchActive = true;
                    _heldTorchStyle = heldTorchStyle;
                    _heldTorchLit = heldTorchLit;
                }
            }
            else if (!string.IsNullOrEmpty(itemId) && ItemRegistry.Exists(itemId) &&
                ItemRegistry.Get(itemId).Category is ItemCategory.Weapon or ItemCategory.Tool)
            {
                voxelMesh = DropVisual.ModelFor(itemId);
            }

            _heldItemVoxelActive = voxelMesh != null;
            if (_heldTorchActive && voxelMesh != null)
            {
                _heldItemMesh.Mesh = voxelMesh;
                ApplyHeldTorchMaterials(voxelMesh, heldTorchStyle, heldTorchLit);
                var size = voxelMesh.GetAabb().Size;
                float longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
                _heldItemMesh.Scale = Vector3.One * (longest > 0.001f ? 0.21f / longest : 0.012f);
            }
            else if (voxelMesh != null && _heldVoxelMat != null)
            {
                _heldItemMesh.Mesh = voxelMesh;
                _heldItemMesh.MaterialOverride = _heldVoxelMat;
                var size = voxelMesh.GetAabb().Size;
                float longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
                _heldItemMesh.Scale = Vector3.One * (longest > 0.001f ? 0.38f / longest : 0.02f);
            }
            else if (_heldItemQuad != null)
            {
                _heldItemMesh.Mesh = _heldItemQuad;
                _heldItemMesh.MaterialOverride = _heldItemMat;
                _heldItemMesh.Scale = Vector3.One;
            }
            var tex = !string.IsNullOrEmpty(iconItemId) ? ItemArt.Icon(iconItemId) ?? ItemArt.Icon(itemId) : null;
            _heldItemMat.AlbedoTexture = tex;
            _heldItemMesh.Visible = !ThirdPersonView && (_heldItemVoxelActive || tex != null);
            if (_handTorchLight != null && !isTorch)
                _handTorchLight.Visible = false;
        }
        else if (ThirdPersonView && _heldItemMesh.Visible)
        {
            _heldItemMesh.Visible = false;
        }
        else if (!ThirdPersonView && (_heldItemVoxelActive || _heldItemMat.AlbedoTexture != null) && !_heldItemMesh.Visible)
        {
            _heldItemMesh.Visible = true;
        }

        if (_heldTorchActive)
            UpdateHeldTorchDynamicAnimation(_heldTorchStyle, _heldTorchLit);

        if (_heldTorchActive)
        {
            // Keep the held 3D torch inside the 0.45m player capsule radius so real depth-testing
            // renders crisp sconces & flames without ever clipping into adjacent walls.
            if (_swingTimer > 0f)
            {
                _swingTimer = MathF.Max(0f, _swingTimer - delta);
                float t = 1f - (_swingTimer / Math.Max(0.01f, _swingDuration));
                float arc = Mathf.Sin(t * Mathf.Pi);
                _heldItemMesh.Position = new Vector3(0.24f - arc * 0.08f, -0.24f - arc * 0.05f, -0.36f - arc * 0.08f);
                _heldItemMesh.RotationDegrees = new Vector3(-8f - arc * 36f, -20f + arc * 16f, 6f + arc * 28f);
            }
            else
            {
                _heldItemMesh.Position = new Vector3(0.24f, -0.24f, -0.36f);
                _heldItemMesh.RotationDegrees = new Vector3(-8f, -20f, 6f);
            }
        }
        else if (_swingTimer > 0f)
        {
            _swingTimer = MathF.Max(0f, _swingTimer - delta);
            float t = 1f - (_swingTimer / Math.Max(0.01f, _swingDuration));
            float arc = Mathf.Sin(t * Mathf.Pi);
            _heldItemMesh.Position = new Vector3(0.34f - arc * 0.14f, -0.24f - arc * 0.08f, -0.58f - arc * 0.16f);
            _heldItemMesh.RotationDegrees = new Vector3(-arc * 55f, -18f + arc * 22f, -12f + arc * 65f);
        }
        else
        {
            _heldItemMesh.Position = new Vector3(0.34f, -0.24f, -0.58f);
            _heldItemMesh.RotationDegrees = new Vector3(0f, -18f, -12f);
        }

        UpdateHeldGlowstickVisual(itemId, delta);
    }

    public bool HeldItemUsesVoxelModel => _heldItemVoxelActive;
    public bool HeldItemViewModelVisible => _heldItemMesh?.Visible == true;
    public string HeldItemViewModelMeshPath => _heldItemMesh?.Mesh?.ResourcePath ?? string.Empty;
    public string HeldItemViewModelMeshName => _heldItemMesh?.Mesh?.ResourceName ?? string.Empty;
    public bool HeldTorchIsLit => _heldTorchActive && _heldTorchLit;
    public bool HandTorchLightVisible => _handTorchLight?.Visible == true;
    public Color HandTorchLightColor => _handTorchLight?.LightColor ?? Colors.Black;

    public bool ThirdPersonView { get; private set; }

    public void ToggleCameraView() => SetThirdPersonView(!ThirdPersonView);

    public void ApplyZoom()
    {
        if (_camera3D == null) return;
        _camera3D.Fov = Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(37.5f)) / GameSettings.CameraZoom));
        ApplyScopePanCameraPose();
    }

    private void EnsureThirdPersonModelUpright()
    {
        if (PlayerModel == null) return;
        PlayerModel.Rotation = Vector3.Zero;
        PlayerModel.Scale = Vector3.One;
        if (PlayerModel.GetNodeOrNull<Node3D>("PlayerHd2dQuad") is { } quad)
            quad.Rotation = Vector3.Zero;
    }

    public void SetThirdPersonView(bool thirdPerson)
    {
        ThirdPersonView = thirdPerson;
        var model = PlayerModel;
        if (model != null)
        {
            model.Visible = thirdPerson;
            if (thirdPerson)
                EnsureThirdPersonModelUpright();
        }
        if (_camera3D != null)
        {
            ApplySittingView();
            SetCameraBasePitchDegrees(thirdPerson ? -14f : -12f);
        }
        if (thirdPerson)
            RefreshAppearance();
    }

    private int FindInventorySlotForItem(string itemId, int preferredSlot = -1)
    {
        if (preferredSlot >= 0 && preferredSlot < Inventory.MainSlots &&
            !Inventory.Main[preferredSlot].IsEmpty && Inventory.Main[preferredSlot].ItemId == itemId)
            return preferredSlot;
        if (Inventory.SelectedItem is { IsEmpty: false } selected && selected.ItemId == itemId)
            return Inventory.SelectedIndex;
        for (int i = 0; i < Inventory.MainSlots; i++)
            if (!Inventory.Main[i].IsEmpty && Inventory.Main[i].ItemId == itemId)
                return i;
        return -1;
    }

    public bool EquipSelectedArmor(string armorId)
    {
        int slot = FindInventorySlotForItem(armorId);
        return slot >= 0 && EquipArmorFromInventorySlot(slot);
    }

    /// <summary>Equip one armor piece from an exact main-inventory slot, preserving PrefixId.</summary>
    public bool EquipArmorFromInventorySlot(int slot)
    {
        if (slot < 0 || slot >= Inventory.MainSlots) return false;
        var source = Inventory.Main[slot];
        if (source.IsEmpty || string.IsNullOrEmpty(source.ItemId) ||
            source.Type?.Category != ItemCategory.Armor) return false;
        string armorId = source.ItemId!;
        int row = Equipment.ArmorRow(armorId);
        int prefixId = source.PrefixId;
        ItemStack previous;
        var equipped = new ItemStack(armorId, 1, prefixId);
        if (row == 0)
        {
            previous = Equipment.HeadArmor;
            Equipment.HeadArmor = equipped;
        }
        else if (row == 1)
        {
            previous = Equipment.BodyArmor;
            Equipment.BodyArmor = equipped;
        }
        else if (row == 2)
        {
            previous = Equipment.LegsArmor;
            Equipment.LegsArmor = equipped;
        }
        else
        {
            return false;
        }

        Inventory.RemoveItem(slot, 1);
        if (!previous.IsEmpty && !string.IsNullOrEmpty(previous.ItemId))
            Inventory.AddItem(previous.ItemId, previous.Amount, previous.PrefixId);
        RefreshAppearance();
        UpdateLunarArmorState(0f);
        return true;
    }

    public bool EquipAccessory(string accessoryId)
    {
        if (string.IsNullOrEmpty(accessoryId) || !ItemRegistry.Exists(accessoryId)) return false;
        if (ItemRegistry.Get(accessoryId).Category != ItemCategory.Accessory && accessoryId != "EchoMonolith") return false;
        if (!Inventory.HasItem(accessoryId) || Equipment.HasAccessory(accessoryId)) return false;
        int slot = FindInventorySlotForItem(accessoryId);
        return slot >= 0 && EquipAccessoryFromInventorySlot(slot);
    }

    /// <summary>Equip one accessory from an exact main-inventory slot, preserving PrefixId.</summary>
    public bool EquipAccessoryFromInventorySlot(int slot)
    {
        if (slot < 0 || slot >= Inventory.MainSlots) return false;
        var source = Inventory.Main[slot];
        if (source.IsEmpty || string.IsNullOrEmpty(source.ItemId) || source.Type == null) return false;
        string accessoryId = source.ItemId!;
        if (source.Type.Category != ItemCategory.Accessory && accessoryId != "EchoMonolith") return false;
        if (Equipment.HasAccessoryEquippedAnywhere(accessoryId)) return false;

        int targetSlot = -1;
        for (int i = 0; i < Equipment.Accessories.Length; i++)
        {
            if (!Equipment.IsAccessorySlotUsable(i)) continue;
            if (Equipment.Accessories[i].IsEmpty)
            {
                targetSlot = i;
                break;
            }
        }
        if (targetSlot < 0) targetSlot = 0;

        var previous = Equipment.Accessories[targetSlot];
        Equipment.Accessories[targetSlot] = new ItemStack(accessoryId, 1, source.PrefixId);
        Inventory.RemoveItem(slot, 1);
        if (!previous.IsEmpty && !string.IsNullOrEmpty(previous.ItemId))
            Inventory.AddItem(previous.ItemId, previous.Amount, previous.PrefixId);
        RefreshAppearance();
        return true;
    }

    /// <summary>Equip an armor/vanity piece into the social (vanity) armor column.</summary>
    public bool EquipVanityArmor(string armorId)
    {
        if (string.IsNullOrEmpty(armorId) || !Inventory.HasItem(armorId)) return false;
        int slot = FindInventorySlotForItem(armorId);
        return slot >= 0 && EquipVanityArmorFromInventorySlot(slot);
    }

    public bool EquipVanityArmorFromInventorySlot(int slot)
    {
        if (slot < 0 || slot >= Inventory.MainSlots) return false;
        var source = Inventory.Main[slot];
        if (source.IsEmpty || string.IsNullOrEmpty(source.ItemId) || source.Type == null) return false;
        if (source.Type.Category is not (ItemCategory.Armor or ItemCategory.Vanity)) return false;
        string armorId = source.ItemId!;
        int row = Equipment.ArmorRow(armorId);
        if (row < 0 || row > 2) return false;
        ItemStack previous = Equipment.VanityArmor[row];
        Equipment.VanityArmor[row] = new ItemStack(armorId, 1, source.PrefixId);
        Inventory.RemoveItem(slot, 1);
        if (!previous.IsEmpty && !string.IsNullOrEmpty(previous.ItemId))
            Inventory.AddItem(previous.ItemId, previous.Amount, previous.PrefixId);
        RefreshAppearance();
        return true;
    }

    /// <summary>Equip an accessory into a social (vanity) accessory slot (visual-only override).</summary>
    public bool EquipVanityAccessory(string accessoryId) => EquipVanityAccessory(accessoryId, -1);

    public bool EquipVanityAccessory(string accessoryId, int targetSlot)
    {
        if (string.IsNullOrEmpty(accessoryId) || !Inventory.HasItem(accessoryId)) return false;
        if (!ItemRegistry.Exists(accessoryId) ||
            (ItemRegistry.Get(accessoryId).Category != ItemCategory.Accessory && accessoryId != "EchoMonolith"))
            return false;
        int slot = FindInventorySlotForItem(accessoryId);
        return slot >= 0 && EquipVanityAccessoryFromInventorySlot(slot, targetSlot);
    }

    public bool EquipVanityAccessoryFromInventorySlot(int slot, int targetSlot = -1)
    {
        if (slot < 0 || slot >= Inventory.MainSlots) return false;
        var source = Inventory.Main[slot];
        if (source.IsEmpty || string.IsNullOrEmpty(source.ItemId) || source.Type == null) return false;
        string accessoryId = source.ItemId!;
        if (source.Type.Category != ItemCategory.Accessory && accessoryId != "EchoMonolith") return false;
        if (targetSlot < 0)
        {
            targetSlot = 0;
            for (int i = 0; i < Equipment.VanityAccessories.Length; i++)
            {
                if (!Equipment.IsAccessorySlotUsable(i)) continue;
                if (Equipment.VanityAccessories[i].IsEmpty)
                {
                    targetSlot = i;
                    break;
                }
            }
        }
        targetSlot = Math.Clamp(targetSlot, 0, Equipment.VanityAccessories.Length - 1);
        if (!Equipment.IsAccessorySlotUsable(targetSlot)) return false;
        ItemStack previous = Equipment.VanityAccessories[targetSlot];
        Equipment.VanityAccessories[targetSlot] = new ItemStack(accessoryId, 1, source.PrefixId);
        Inventory.RemoveItem(slot, 1);
        if (!previous.IsEmpty && !string.IsNullOrEmpty(previous.ItemId))
            Inventory.AddItem(previous.ItemId, previous.Amount, previous.PrefixId);
        RefreshAppearance();
        return true;
    }

    public bool SetAccessoryHidden(int slot, bool hidden)
    {
        if (slot < 0 || slot >= Equipment.HiddenAccessories.Length) return false;
        Equipment.HiddenAccessories[slot] = hidden;
        RefreshAppearance();
        return true;
    }

    public void ClearAppliedDye()
    {
        AppliedDyeId = string.Empty;
        RefreshAppearance();
    }

    /// <summary>Unequip all gear and applied dye (character reset / display harness helper).</summary>
    public void ClearEquippedGear()
    {
        foreach (var eq in Loadouts)
        {
            eq.HeadArmor = ItemStack.Empty;
            eq.BodyArmor = ItemStack.Empty;
            eq.LegsArmor = ItemStack.Empty;
            for (int i = 0; i < eq.Accessories.Length; i++) eq.Accessories[i] = ItemStack.Empty;
            for (int i = 0; i < eq.VanityArmor.Length; i++) eq.VanityArmor[i] = ItemStack.Empty;
            for (int i = 0; i < eq.VanityAccessories.Length; i++) eq.VanityAccessories[i] = ItemStack.Empty;
            for (int i = 0; i < eq.HiddenAccessories.Length; i++) eq.HiddenAccessories[i] = false;
        }
        AppliedDyeId = string.Empty;
        RefreshAppearance();
    }

    public bool EchoSightActiveForTest => EchoVisibility.ShouldShowInvisibleBlocksAndWalls(_main);
    public bool EchoBlocksShaderVisibleForTest => BlockPalette.EchoBlocksVisible;

    public bool PaintOverlayBlockVisibleForTest(Vector3I cell) =>
        _main?.PaintOverlay?.IsBlockOverlayVisibleForTest(cell) ?? false;

    public bool PaintOverlayWallVisibleForTest(Vector3I solid, Vector3I normal) =>
        _main?.PaintOverlay?.IsWallOverlayVisibleForTest(solid, normal) ?? false;

    public void RefreshAppearance()
    {
        PlayerAppearance.ApplyEquipment(PlayerModel, Equipment, 0, EffectiveCharacterStyle(), DyeTint, AppliedDyeId, sitting: IsSitting);
        UpdateStealthVisual();
        EchoVisibility.Refresh(_main);
    }

    /// <summary>Test/showcase helper: grant a full developer set by index (0..20).</summary>
    public int GrantDeveloperArmorSet(int setIndex) => BossCatalog.GrantDeveloperArmorSet(this, setIndex);

    public string GetEquippedArmorId(int row) => row switch
    {
        0 => Equipment.HeadArmor?.ItemId ?? string.Empty,
        1 => Equipment.BodyArmor?.ItemId ?? string.Empty,
        2 => Equipment.LegsArmor?.ItemId ?? string.Empty,
        _ => string.Empty,
    };

    public bool HasArmorSet(string setKey) => setKey switch
    {
        "Vortex" => Equipment.HasVortexSet,
        "Nebula" => Equipment.HasNebulaSet,
        "Stardust" => Equipment.HasStardustSet,
        "Apprentice" => Equipment.HasApprenticeSet,
        "Squire" => Equipment.HasSquireSet,
        "Huntress" => Equipment.HasHuntressSet,
        "Monk" => Equipment.HasMonkSet,
        "ApprenticeAlt" => Equipment.HasApprenticeAltSet,
        "SquireAlt" => Equipment.HasSquireAltSet,
        "HuntressAlt" => Equipment.HasHuntressAltSet,
        "MonkAlt" => Equipment.HasMonkAltSet,
        _ => false,
    };

    /// <summary>
    /// Full-screen map teammate click: requires a Wormhole Potion and the same non-zero team,
    /// consumes one potion and teleports beside the selected remote teammate.
    /// </summary>
    public bool TryWormholeTeleportToPeer(long peerId)
    {
        var network = _main?.Network;
        if (network == null || !network.SessionActive) return false;
        if (peerId == network.Multiplayer.GetUniqueId()) return false;
        if (Team <= 0) return false;
        var (remoteTeam, _) = network.GetPeerTeamAndPvp(peerId);
        if (remoteTeam != Team) return false;
        if (Inventory.CountItem("WormholePotion") < 1) return false;
        if (!network.HasRemotePlayer(peerId) && peerId != 1) return false;
        Vector3 target = network.GetRemotePosition(peerId);
        if (target == Vector3.Zero) return false;
        if (!Inventory.ConsumeItem("WormholePotion", 1)) return false;
        TeleportToPosition(target, waitForTerrain: true);
        WormholePotionUses++;
        LastWormholeDestination = GlobalPosition;
        PlayItemUseOrSound("WormholePotion", "Item_6");
        return true;
    }

    private bool TryUseWormholePotion()
    {
        Vector3 target;
        if (_wormholeTargetOverrideForTest is { } forced)
            target = forced;
        else
        {
            var network = _main?.Network;
            if (network == null || !network.SessionActive) return false;
            long peerId = network.GetFirstRemotePeerId();
            if (peerId == 0 || !network.HasRemotePlayer(peerId)) return false;
            target = network.GetRemotePosition(peerId);
            if (target == Vector3.Zero) return false;
        }
        TeleportToPosition(target, waitForTerrain: true);
        WormholePotionUses++;
        LastWormholeDestination = GlobalPosition;
        PlayItemUseOrSound("WormholePotion", "Item_6");
        return true;
    }

    private void UseRedPotion()
    {
        foreach (string buffId in new[]
        {
            "Poisoned", "Darkness", "Cursed", "OnFire", "Bleeding", "Confused",
            "Slow", "Weak", "Silenced", "BrokenArmor", "Suffocation",
        })
            Buffs.ApplyBuff(buffId, 3600f);
        RedPotionUses++;
        PlayItemUseOrSound("RedPotion", "Item_3");
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main != null)
            entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 1.1f, 14,
                new Color(0.85f, 0.12f, 0.14f), 1.6f, 0.55f, 0.5f, 0.06f, "red_potion_effect");
    }

    private void UseGenderChangePotion()
    {
        if (Profile != null)
            Profile.Male = !Profile.Male;
        GenderChangeUses++;
        RefreshAppearance();
        PlayItemUseOrSound("GenderChangePotion", "Item_6");
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main != null)
            entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 1.1f, 14,
                new Color(1f, 0.55f, 0.78f), 1.9f, 0.65f, 0.55f, 0.065f, "gender_change_sparkle");
    }

    /// <summary>Test/showcase helper: toggle gender via the same path as GenderChangePotion.</summary>
    public void ToggleGenderForTest() => UseGenderChangePotion();

    private void TeleportToPosition(Vector3 target, bool waitForTerrain)
    {
        Velocity = Vector3.Zero;
        GlobalPosition = target;
        _wasAirborne = false;
        _fallStartY = target.Y;
        RefreshDoubleJumpOptions();
        OnLiquidSurface = false;
        SurfaceLiquidType = FluidType.None;
        if (waitForTerrain)
        {
            Enable = false;
            StartRunning();
        }
    }

    private void UseTeleportationPotion()
    {
        if (_main?.Terrain == null) return;
        Vector3 destination = GlobalPosition;
        if (_teleportationTargetOverrideForTest is { } forced)
            destination = forced;
        else if (TryChooseRandomTeleportDestination(out var chosen))
            destination = chosen;
        TeleportToPosition(destination, waitForTerrain: true);
        TeleportationPotionUses++;
        LastTeleportDestination = GlobalPosition;
        _main?.Network?.NotifyLocalTeleportationPotion(GlobalPosition);
        PlayItemUseOrSound("TeleportationPotion", "Item_6");
    }

    private bool TryChooseRandomTeleportDestination(out Vector3 target)
    {
        target = GlobalPosition;
        if (_main?.Terrain == null) return false;
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        int cx = Mathf.RoundToInt(local.X);
        int cz = Mathf.RoundToInt(local.Z);
        for (int attempt = 0; attempt < 32; attempt++)
        {
            int x = cx + GD.RandRange(-140, 140);
            int z = cz + GD.RandRange(-140, 140);
            if (Math.Abs(x - cx) < 16 && Math.Abs(z - cz) < 16) continue;
            int surface = WorldFeatures.GetPlayableSurfaceY(x, z);
            Vector3 candidate = _main.Terrain.ToGlobal(new Vector3(x + 0.5f, surface + 1, z + 0.5f)) + Vector3.Up * 1.5f;
            if (_main.FluidSystem != null && _main.FluidSystem.GetFluidAt(candidate) != FluidType.None)
                continue;
            target = candidate;
            return true;
        }
        return false;
    }

    private void BeginRecallPotionUse(string itemId, int slot)
    {
        if (_pendingPotionUseItemId.Length > 0) return;
        _pendingPotionUseItemId = itemId;
        _pendingPotionUseSlot = slot;
        _pendingPotionUseRemaining = PotionTeleportDelaySeconds;
        _useCooldown = Mathf.Max(_useCooldown, PotionUseTimeSeconds);
        // Vanilla Player.ItemCheck item 2350/4870 ItemTimeIsZero branch:
        // ApplyItemTime(item) then SoundEngine.PlaySound(SoundID.Item3).
        if (SoundManager.Instance != null)
            SoundManager.Instance.PlayLegacy(2, 3, GlobalPosition);
        else
            SoundManager.PlayLegacyNamedCue("Item_3");
    }

    private void CancelPendingPotionUse()
    {
        _pendingPotionUseItemId = string.Empty;
        _pendingPotionUseSlot = -1;
        _pendingPotionUseRemaining = 0f;
    }

    /// <summary>Deterministic test hook: advance pending Recall/Potion of Return item time.</summary>
    public void AdvancePotionUseForTest(float seconds) => AdvancePendingPotionUse(seconds);

    private void AdvancePendingPotionUse(float delta)
    {
        if (_pendingPotionUseItemId.Length == 0) return;
        _pendingPotionUseRemaining -= Math.Max(0f, delta);
        if (_pendingPotionUseRemaining > 0f) return;
        string itemId = _pendingPotionUseItemId;
        int slot = _pendingPotionUseSlot;
        CancelPendingPotionUse();
        if (slot < 0 || slot >= Inventory.MainSlots) return;
        var stack = Inventory.Main[slot];
        if (stack.IsEmpty || stack.ItemId != itemId) return;

        // Vanilla itemTime == 20 branch: play HeldItem.UseSound (Item_6), teleport,
        // then consume one item.
        PlayItemUseOrSound(itemId, "Item_6");
        if (itemId == "RecallPotion")
        {
            PrepareSpawn();
            Enable = true;
            Inventory.RemoveItem(slot, 1);
            RecallPotionUses++;
        }
        else if (itemId == "PotionOfReturn")
        {
            UsePotionOfReturn();
            Inventory.RemoveItem(slot, 1);
        }
    }

    private void UsePotionOfReturn()
    {
        if (_main?.Terrain == null) return;
        Vector3 original = GlobalPosition;
        ClearPotionOfReturnPortals();
        PrepareSpawn();
        Enable = true;
        _potionOfReturnOriginalPosition = original;
        _potionOfReturnHomePosition = GlobalPosition;
        SpawnPotionOfReturnPortals(original, GlobalPosition);
        PotionOfReturnUses++;
    }

    private void SpawnPotionOfReturnPortals(Vector3 original, Vector3 home)
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return;
        Vector3 forward = -Transform.Basis.Z;
        forward.Y = 0f;
        forward = forward.LengthSquared() > 0.001f ? forward.Normalized() : Vector3.Forward;
        Vector3 offset = forward * 2.0f + Vector3.Up * 0.45f;
        _portalOfReturnExit = new PotionOfReturnPortal { Name = "PotionOfReturnExitPortal", IsHomePortal = false };
        main.AddChild(_portalOfReturnExit);
        _portalOfReturnExit.GlobalPosition = original + offset;
        _portalOfReturnHome = new PotionOfReturnPortal { Name = "PotionOfReturnHomePortal", IsHomePortal = true };
        main.AddChild(_portalOfReturnHome);
        _portalOfReturnHome.GlobalPosition = home + offset;
    }

    private void ClearPotionOfReturnPortals()
    {
        if (_portalOfReturnHome != null && GodotObject.IsInstanceValid(_portalOfReturnHome))
            _portalOfReturnHome.QueueFree();
        if (_portalOfReturnExit != null && GodotObject.IsInstanceValid(_portalOfReturnExit))
            _portalOfReturnExit.QueueFree();
        _portalOfReturnHome = null;
        _portalOfReturnExit = null;
        _potionOfReturnOriginalPosition = null;
        _potionOfReturnHomePosition = null;
    }

    /// <summary>Return through the home Potion of Return portal (vanilla gate interaction; right-click nearby in 3D).</summary>
    public bool TryUsePotionOfReturnPortal()
    {
        if (_potionOfReturnHomePosition is not { } home || _potionOfReturnOriginalPosition is not { } original)
            return false;
        if (_portalOfReturnHome == null || !GodotObject.IsInstanceValid(_portalOfReturnHome))
            return false;
        if (GlobalPosition.DistanceTo(home) > 4.5f)
            return false;
        Vector3 fromPosition = GlobalPosition;
        ClearPotionOfReturnPortals();
        TeleportToPosition(original, waitForTerrain: true);
        Vector3 toPosition = GlobalPosition;
        PotionOfReturnReturns++;
        // Vanilla Player.Teleport Style=8 plays SoundID.Item6 at both the old
        // position (vector) and the destination (newPos).
        PlayItemUseOrSoundAt("PotionOfReturn", fromPosition, "Item_6");
        PlayItemUseOrSoundAt("PotionOfReturn", toPosition, "Item_6");
        return true;
    }

    private SightHighlighter EnsureSightHighlighter()
    {
        if (_sightHighlighter != null && GodotObject.IsInstanceValid(_sightHighlighter))
            return _sightHighlighter;
        _sightHighlighter = new SightHighlighter { Name = "SightHighlights", PlayerOwner = this };
        var parent = _main ?? GetTree()?.CurrentScene as Main;
        if (parent != null)
            parent.AddChild(_sightHighlighter);
        else
            AddChild(_sightHighlighter);
        return _sightHighlighter;
    }

    private void UpdateSightHighlights(float dt)
    {
        if (!SpelunkerActive && !HunterActive && !DangersenseActive && !BiomeSightActive)
        {
            if (_sightHighlighter != null && GodotObject.IsInstanceValid(_sightHighlighter))
                _sightHighlighter.UpdateHighlights(this, dt);
            return;
        }
        EnsureSightHighlighter().UpdateHighlights(this, dt);
    }

    /// <summary>Test/showcase helper: force an immediate sight highlight scan/clear.</summary>
    public void RefreshSightHighlightsForTest() =>
        EnsureSightHighlighter().UpdateHighlights(this, 0f, force: true);
}
