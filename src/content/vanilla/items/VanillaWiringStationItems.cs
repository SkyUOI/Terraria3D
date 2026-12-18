using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining wiring/mechanical devices, traps, minecart tracks, storage and crafting stations.
/// Wrench/WireCutter are Tool placeholders; all devices/stations are Block placeholders because Player.cs/WiringSystem WIP
/// currently supports only a subset of legacy devices. Exact Recipe.cs recipes are wired for timer/pump/trap/track/station set.
/// </summary>
internal static class VanillaWiringStationItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Wrench", new ItemType(DisplayName: "Red Wrench", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("WireCutter", new ItemType(DisplayName: "Wire Cutter", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("Bell", new ItemType(DisplayName: "Bell", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Lever", new ItemType(DisplayName: "Lever", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RedPressurePlate", new ItemType(DisplayName: "Red Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenPressurePlate", new ItemType(DisplayName: "Green Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GrayPressurePlate", new ItemType(DisplayName: "Gray Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BrownPressurePlate", new ItemType(DisplayName: "Brown Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BluePressurePlate", new ItemType(DisplayName: "Blue Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("YellowPressurePlate", new ItemType(DisplayName: "Yellow Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LihzahrdPressurePlate", new ItemType(DisplayName: "Lihzahrd Pressure Plate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Timer1Second", new ItemType(DisplayName: "1 Second Timer", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Timer3Second", new ItemType(DisplayName: "3 Second Timer", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Timer5Second", new ItemType(DisplayName: "5 Second Timer", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("InletPump", new ItemType(DisplayName: "Inlet Pump", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("OutletPump", new ItemType(DisplayName: "Outlet Pump", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Detonator", new ItemType(DisplayName: "Detonator", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Actuator", new ItemType(DisplayName: "Actuator", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WirePipe", new ItemType(DisplayName: "Junction Box", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("WireBulb", new ItemType(DisplayName: "Wire Bulb", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ConveyorBeltLeft", new ItemType(DisplayName: "Conveyor Belt (Clockwise)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ConveyorBeltRight", new ItemType(DisplayName: "Conveyor Belt (Counter Clockwise)", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ProjectilePressurePad", new ItemType(DisplayName: "Teal Pressure Pad", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LandMine", new ItemType(DisplayName: "Land Mine", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Explosives", new ItemType(DisplayName: "Explosives", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SuperDartTrap", new ItemType(DisplayName: "Super Dart Trap", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FlameTrap", new ItemType(DisplayName: "Flame Trap", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpikyBallTrap", new ItemType(DisplayName: "Spiky Ball Trap", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpearTrap", new ItemType(DisplayName: "Spear Trap", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VenomDartTrap", new ItemType(DisplayName: "Venom Dart Trap", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowballLauncher", new ItemType(DisplayName: "Snowball Launcher", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BunnyCannon", new ItemType(DisplayName: "Bunny Cannon", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ConfettiCannon", new ItemType(DisplayName: "Confetti Cannon", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MinecartTrack", new ItemType(DisplayName: "Minecart Track", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PressureTrack", new ItemType(DisplayName: "Pressure Plate Track", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoosterTrack", new ItemType(DisplayName: "Booster Track", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TinkerersWorkshop", new ItemType(DisplayName: "Tinkerer's Workshop", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Autohammer", new ItemType(DisplayName: "Autohammer", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Sawmill", new ItemType(DisplayName: "Sawmill", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Loom", new ItemType(DisplayName: "Loom", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Hellforge", new ItemType(DisplayName: "Hellforge", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ClayPot", new ItemType(DisplayName: "Clay Pot", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CookingPot", new ItemType(DisplayName: "Cooking Pot", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Sign", new ItemType(DisplayName: "Sign", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Tombstone", new ItemType(DisplayName: "Tombstone", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PiggyBank", new ItemType(DisplayName: "Piggy Bank", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Safe", new ItemType(DisplayName: "Safe", Category: ItemCategory.Block, MaxStack: 999));
    }
}
