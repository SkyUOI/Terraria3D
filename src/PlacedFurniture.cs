using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// A placeable 3D Terraria crafting station (WorkBench, Furnace, IronAnvil) rendered
/// with authentic vanilla pixel art and optional furnace light glow.
/// </summary>
public partial class PlacedStation : Node3D
{
    public string StationId { get; set; } = "WorkBench";
    public Vector3I VoxelPos { get; set; }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_station");

        (float w, float h) = StationId switch
        {
            "Furnace" => (0.95f, 0.85f),
            "IronAnvil" => (0.85f, 0.52f),
            _ => (0.92f, 0.58f),
        };

        var quad = new MeshInstance3D
        {
            Name = "StationSprite",
            Position = new Vector3(0f, h * 0.5f, 0f),
            Mesh = new QuadMesh { Size = new Vector2(w, h) },
        };
        var tex = ItemArt.Icon(StationId);
        if (tex != null)
        {
            var mat = new StandardMaterial3D
            {
                AlbedoTexture = tex,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            };
            if (StationId == "Furnace")
            {
                mat.EmissionEnabled = true;
                mat.Emission = new Color(1f, 0.45f, 0.14f);
                mat.EmissionEnergyMultiplier = 0.55f;
            }
            quad.MaterialOverride = mat;
        }
        AddChild(quad);

        if (StationId == "Furnace")
        {
            AddChild(new OmniLight3D
            {
                Name = "FurnaceGlow",
                Position = new Vector3(0f, 0.45f, 0f),
                LightColor = new Color(1f, 0.56f, 0.22f),
                LightEnergy = 1.9f,
                OmniRange = 6.5f,
                ShadowEnabled = false,
            });
        }
    }
}

/// <summary>
/// A placeable 3D Terraria Chest with 40 storage slots (4×10 vanilla layout),
/// supporting Loot All, Deposit All, Quick Stack, and world persistence.
/// </summary>
public partial class PlacedChest : Node3D
{
    public const int SlotCount = 40;

    public Vector3I VoxelPos { get; set; }
    public string ChestName { get; set; } = "宝箱";
    public ItemStack[] Slots { get; } = new ItemStack[SlotCount];

    public PlacedChest()
    {
        for (int i = 0; i < SlotCount; i++)
            Slots[i] = ItemStack.Empty;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_chest");

        var quad = new MeshInstance3D
        {
            Name = "ChestSprite",
            Position = new Vector3(0f, 0.42f, 0f),
            Mesh = new QuadMesh { Size = new Vector2(0.84f, 0.84f) },
        };
        var tex = ItemArt.Icon("Chest");
        if (tex != null)
        {
            quad.MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = tex,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            };
        }
        AddChild(quad);
    }

    public int AddItem(string itemId, int amount)
    {
        if (string.IsNullOrEmpty(itemId) || amount <= 0) return amount;
        int maxStack = ItemRegistry.Get(itemId).MaxStack;
        int remaining = amount;

        // First merge into existing stacks
        for (int i = 0; i < SlotCount && remaining > 0; i++)
        {
            if (!Slots[i].IsEmpty && Slots[i].ItemId == itemId && Slots[i].Amount < maxStack)
            {
                int add = Math.Min(remaining, maxStack - Slots[i].Amount);
                Slots[i].Amount += add;
                remaining -= add;
            }
        }
        // Then fill empty slots
        for (int i = 0; i < SlotCount && remaining > 0; i++)
        {
            if (Slots[i].IsEmpty)
            {
                int add = Math.Min(remaining, maxStack);
                Slots[i] = new ItemStack(itemId, add);
                remaining -= add;
            }
        }
        return remaining;
    }

    /// <summary>Vanilla "Loot All" — move all chest items into player inventory.</summary>
    public void LootAll(Inventory playerInv)
    {
        for (int i = 0; i < SlotCount; i++)
        {
            var s = Slots[i];
            if (s.IsEmpty || string.IsNullOrEmpty(s.ItemId)) continue;
            int leftover = playerInv.AddItem(s.ItemId, s.Amount);
            Slots[i] = leftover > 0 ? new ItemStack(s.ItemId, leftover) : ItemStack.Empty;
        }
    }

    /// <summary>Vanilla "Deposit All" — move non-hotbar (slots 10..49) items into this chest.</summary>
    public void DepositAll(Inventory playerInv)
    {
        for (int i = Inventory.HotbarSize; i < Inventory.MainSlots; i++)
        {
            var s = playerInv.Main[i];
            if (s.IsEmpty || string.IsNullOrEmpty(s.ItemId)) continue;
            int leftover = AddItem(s.ItemId, s.Amount);
            playerInv.Main[i] = leftover > 0 ? new ItemStack(s.ItemId, leftover) : ItemStack.Empty;
        }
    }

    /// <summary>Vanilla "Quick Stack" — deposit matching items from player inventory into chest.</summary>
    public int QuickStack(Inventory playerInv)
    {
        var existingIds = new HashSet<string>();
        foreach (var s in Slots)
            if (!s.IsEmpty && !string.IsNullOrEmpty(s.ItemId))
                existingIds.Add(s.ItemId);

        int movedStacks = 0;
        for (int i = Inventory.HotbarSize; i < Inventory.MainSlots; i++)
        {
            var s = playerInv.Main[i];
            if (s.IsEmpty || string.IsNullOrEmpty(s.ItemId) || !existingIds.Contains(s.ItemId)) continue;
            int before = s.Amount;
            int leftover = AddItem(s.ItemId, s.Amount);
            if (leftover < before)
            {
                movedStacks++;
                playerInv.Main[i] = leftover > 0 ? new ItemStack(s.ItemId, leftover) : ItemStack.Empty;
            }
        }
        return movedStacks;
    }
}

/// <summary>
/// Placeable 3D Terraria housing furniture (WoodenTable, WoodenChair, WoodenDoor, WoodPlatform)
/// used for building homes and validating Town NPC housing suitability.
/// </summary>
public partial class PlacedHouseItem : Node3D
{
    public string FurnitureId { get; set; } = "WoodenTable";
    public Vector3I VoxelPos { get; set; }
    public bool IsOpen { get; private set; }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_furniture");

        (float w, float h) = FurnitureId switch
        {
            "WoodenDoor" => (0.72f, 1.48f),
            "WoodenChair" => (0.58f, 0.85f),
            "WoodPlatform" => (0.85f, 0.28f),
            _ => (0.96f, 0.72f),
        };

        var quad = new MeshInstance3D
        {
            Name = "FurnitureSprite",
            Position = new Vector3(0f, h * 0.5f, 0f),
            Mesh = new QuadMesh { Size = new Vector2(w, h) },
        };
        var tex = ItemArt.Icon(FurnitureId);
        if (tex != null)
        {
            quad.MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = tex,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                BillboardMode = FurnitureId == "WoodenDoor"
                    ? BaseMaterial3D.BillboardModeEnum.Disabled
                    : BaseMaterial3D.BillboardModeEnum.FixedY,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
        }
        AddChild(quad);
    }

    public void ToggleDoor()
    {
        if (FurnitureId != "WoodenDoor") return;
        IsOpen = !IsOpen;
        RotationDegrees = new Vector3(0f, IsOpen ? 90f : 0f, 0f);
    }
}
