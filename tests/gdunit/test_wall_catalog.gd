extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# WALL-PLACE-ALL: all 214 wall items place with their own Wall_<id> texture, work through
# Smart Cursor/Player placement, hammer removal, and world save/reload.

const WALLS := [
	["StoneWall", 1],
	["DirtWall", 16],
	["WoodWall", 4],
	["GrayBrickWall", 5],
	["RedBrickWall", 6],
	["BlueBrickWall", 17],
	["GreenBrickWall", 18],
	["PinkBrickWall", 19],
	["GoldBrickWall", 10],
	["SilverBrickWall", 11],
	["CopperBrickWall", 12],
	["ObsidianBrickWall", 20],
	["GlassWall", 21],
	["PearlstoneBrickWall", 22],
	["IridescentBrickWall", 23],
	["MudstoneBrickWall", 24],
	["CobaltBrickWall", 25],
	["MythrilBrickWall", 26],
	["PlankedWall", 27],
	["CandyCaneWall", 29],
	["GreenCandyCaneWall", 30],
	["SnowBrickWall", 31],
	["AdamantiteBeamWall", 32],
	["DemoniteBrickWall", 33],
	["SandstoneBrickWall", 34],
	["EbonstoneBrickWall", 35],
	["RedStuccoWall", 36],
	["YellowStuccoWall", 37],
	["GreenStuccoWall", 38],
	["GrayStuccoWall", 39],
	["EbonwoodWall", 41],
	["RichMahoganyWall", 42],
	["PearlwoodWall", 43],
	["RainbowBrickWall", 44],
	["TinBrickWall", 45],
	["TungstenBrickWall", 46],
	["PlatinumBrickWall", 47],
	["GrassWall", 66],
	["JungleWall", 67],
	["FlowerWall", 68],
	["CactusWall", 72],
	["CloudWall", 73],
	["MushroomWall", 74],
	["BoneBlockWall", 75],
	["SlimeBlockWall", 76],
	["FleshBlockWall", 77],
	["DiscWall", 82],
	["IceBrickWall", 84],
	["ShadewoodWall", 85],
	["LihzahrdBrickWall", 112],
	["HiveWall", 108],
	["PurpleStainedGlass", 88],
	["YellowStainedGlass", 89],
	["BlueStainedGlass", 90],
	["GreenStainedGlass", 91],
	["RedStainedGlass", 92],
	["MulticoloredStainedGlass", 93],
	["BlueSlabWall", 100],
	["BlueTiledWall", 101],
	["PinkSlabWall", 102],
	["PinkTiledWall", 103],
	["GreenSlabWall", 104],
	["GreenTiledWall", 105],
	["WoodenFence", 106],
	["LeadFence", 107],
	["PalladiumColumnWall", 109],
	["BubblegumBlockWall", 110],
	["TitanstoneBlockWall", 111],
	["LivingWoodWall", 78],
	["PumpkinWall", 113],
	["HayWall", 114],
	["SpookyWoodWall", 115],
	["WaterfallWall", 136],
	["LavafallWall", 137],
	["WhiteDynastyWall", 142],
	["BlueDynastyWall", 143],
	["ArcaneRuneWall", 144],
	["IronFence", 145],
	["CopperPlatingWall", 146],
	["StoneSlabWall", 147],
	["Sail", 148],
	["BorealWoodWall", 149],
	["PalmWoodWall", 151],
	["BorealWoodFence", 150],
	["PalmWoodFence", 152],
	["AmberGemsparkWall", 153],
	["AmberGemsparkWallOff", 157],
	["AmethystGemsparkWall", 154],
	["AmethystGemsparkWallOff", 158],
	["DiamondGemsparkWall", 155],
	["DiamondGemsparkWallOff", 159],
	["EmeraldGemsparkWall", 156],
	["EmeraldGemsparkWallOff", 160],
	["RubyGemsparkWall", 164],
	["RubyGemsparkWallOff", 161],
	["SapphireGemsparkWall", 165],
	["SapphireGemsparkWallOff", 162],
	["TopazGemsparkWall", 166],
	["TopazGemsparkWallOff", 163],
	["TinPlatingWall", 167],
	["ConfettiWall", 168],
	["ConfettiWallBlack", 169],
	["HoneyfallWall", 172],
	["ChlorophyteBrickWall", 173],
	["CrimtaneBrickWall", 174],
	["ShroomitePlatingWall", 175],
	["MartianConduitWall", 176],
	["HellstoneBrickWall", 177],
	["MarbleWall", 183],
	["MarbleBlockWall", 179],
	["GraniteWall", 184],
	["GraniteBlockWall", 181],
	["MeteoriteBrickWall", 182],
	["CrystalBlockWall", 186],
	["SandstoneWall", 275],
	["HardenedSandWall", 304],
	["CorruptHardenedSandWall", 305],
	["CrimsonHardenedSandWall", 306],
	["HallowHardenedSandWall", 307],
	["CorruptSandstoneWall", 308],
	["CrimsonSandstoneWall", 309],
	["HallowSandstoneWall", 310],
	["DesertFossilWall", 311],
	["LunarBrickWall", 224],
	["LivingLeafWall", 60],
	["CogWall", 225],
	["SandFallWall", 226],
	["SnowFallWall", 227],
	["SillyBalloonPinkWall", 228],
	["SillyBalloonPurpleWall", 229],
	["SillyBalloonGreenWall", 230],
	["IronBrickWall", 231],
	["LeadBrickWall", 232],
	["LesionBlockWall", 233],
	["CrimstoneBrickWall", 234],
	["SmoothSandstoneWall", 235],
	["SpiderWall", 236],
	["SolarBrickWall", 237],
	["VortexBrickWall", 238],
	["NebulaBrickWall", 239],
	["StardustBrickWall", 240],
	["OrangeStainedGlass", 241],
	["GoldStarryGlassWall", 242],
	["BlueStarryGlassWall", 243],
	["WroughtIronFence", 245],
	["Cave8Echo", 274],
	["LargeBambooBlockWall", 313],
	["BambooBlockWall", 312],
	["AmberStoneWallEcho", 314],
	["BambooFence", 315],
	["AshWoodWall", 316],
	["AshWoodFence", 317],
	["EchoWall", 318],
	["ReefWall", 319],
	["SpiderWallUnsafe", 62],
	["BlueBrickWallUnsafe", 7],
	["BlueSlabWallUnsafe", 94],
	["BlueTiledWallUnsafe", 95],
	["PinkBrickWallUnsafe", 9],
	["PinkSlabWallUnsafe", 96],
	["PinkTiledWallUnsafe", 97],
	["GreenBrickWallUnsafe", 8],
	["GreenSlabWallUnsafe", 98],
	["GreenTiledWallUnsafe", 99],
	["SandstoneWallUnsafe", 187],
	["HardenedSandWallUnsafe", 216],
	["LihzahrdWallUnsafe", 87],
	["PoopWall", 320],
	["ShimmerWall", 321],
	["ShimmerBrickWall", 322],
	["LunarRustBrickWall", 323],
	["DarkCelestialBrickWall", 324],
	["AstraBrickWall", 325],
	["CosmicEmberBrickWall", 326],
	["CryocoreBrickWall", 327],
	["MercuryBrickWall", 328],
	["StarRoyaleBrickWall", 329],
	["HeavenforgeBrickWall", 330],
	["AncientBlueDungeonBrickWall", 331],
	["AncientGreenDungeonBrickWall", 332],
	["AncientPinkDungeonBrickWall", 333],
	["AncientGoldBrickWall", 334],
	["AncientSilverBrickWall", 335],
	["AncientCopperBrickWall", 336],
	["AncientCobaltBrickWall", 339],
	["AncientMythrilBrickWall", 340],
	["AncientObsidianBrickWall", 337],
	["AncientHellstoneBrickWall", 338],
	["LavaMossBlockWall", 341],
	["ArgonMossBlockWall", 342],
	["KryptonMossBlockWall", 343],
	["XenonMossBlockWall", 344],
	["VioletMossBlockWall", 345],
	["RainbowMossBlockWall", 346],
	["ShimmerFallWall", 347],
	["LivingWoodWallUnsafe", 244],
	["DirtWallUnsafe", 2],
	["FallenStarWall", 348],
	["FeywoodWall", 351],
	["HallowedBrickWall", 352],
	["PineTreeBlockWall", 353],
	["EasterBlockWall", 354],
	["GothicBrickWall", 355],
	["FlinxFurBlockWall", 356],
	["JellyfishBlockWall", 357],
	["PineWoodBlockWall", 358],
	["HarpyBlockWall", 359],
	["MoonplateBlockWall", 360],
	["LibrarianBlockWall", 361],
	["SpikeBlockWall", 362],
	["OfficeBlockWall", 363],
	["ForbiddenBlockWall", 364],
	["WaterBlockWall", 365],
	["BoulderBlockWall", 366]
]

func _spawn_world(clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	var cycle = world.DayCycleNode
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_box(tool: VoxelTool, origin: Vector3i, radius_xz: int, min_y: int, max_y: int) -> void:
	for x in range(origin.x - radius_xz, origin.x + radius_xz + 1):
		for y in range(origin.y + min_y, origin.y + max_y + 1):
			for z in range(origin.z - radius_xz, origin.z + radius_xz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func test_all_wall_catalog_place_smartcursor_hammer_persist():
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	assert_int(WALLS.size()).is_equal(214)
	for i in range(WALLS.size()):
		var entry: Array = WALLS[i]
		var wall_id: String = str(entry[0])
		var texture_id: int = int(entry[1])
		var cell := Vector3i(700 + i, 180, 700)
		assert_bool(world.Walls.PlaceWall(cell, Vector3i.BACK, wall_id)).override_failure_message(
			"PlaceWall failed for " + wall_id).is_true()
		assert_str(str(world.Walls.GetWallId(cell, Vector3i.BACK))).is_equal(wall_id)
		var tex_path: String = str(world.Walls.GetWallTexturePathForTest(cell, Vector3i.BACK))
		assert_bool(tex_path.ends_with("Wall_%d.png" % texture_id)).override_failure_message(
			"%s expected Wall_%d.png, got %s" % [wall_id, texture_id, tex_path]).is_true()
		assert_bool(world.Walls.RemoveWall(cell, Vector3i.BACK)).is_true()

	# Real Smart Cursor + Player placement with a non-legacy wall item (DirtWall -> Wall_16).
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	_clear_box(tool, base, 6, 0, 5)
	var wall_solid := base + Vector3i(2, 1, 0)
	var stone: int = int(world.GetBlockModel("Stone"))
	tool.set_voxel(wall_solid, stone)
	var aim_origin: Vector3 = terrain.to_global(Vector3(base) + Vector3(0.5, 1.5, 0.5))
	player.ClearMainInventory()
	player.GiveItem("DirtWall", 2)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Step_Walls should support DirtWall").is_true()
	assert_str(str(player.SmartCursorStepName)).is_equal("Step_Walls")
	var placed_cell: Vector3i = player.SmartCursorTargetVoxel
	var placed_norm: Vector3i = player.SmartCursorTargetWallNormal
	player.UseSelectedItem()
	assert_str(str(world.Walls.GetWallId(placed_cell, placed_norm))).is_equal("DirtWall")
	assert_bool(str(world.Walls.GetWallTexturePathForTest(placed_cell, placed_norm)).ends_with("Wall_16.png")).is_true()
	assert_int(player.CountInventoryItem("DirtWall")).is_equal(1)

	# Hammer removal works for this newly supported wall.
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	assert_bool(player.SelectItemById("WoodenHammer")).is_true()
	# DirtWall 16 is a house wall: WoodenHammer deals 37 per hit -> 3 hits to 100.
	assert_bool(player.RemoveWallWithHammer(placed_cell, placed_norm)).is_false()
	assert_bool(player.RemoveWallWithHammer(placed_cell, placed_norm)).is_false()
	assert_bool(player.RemoveWallWithHammer(placed_cell, placed_norm)).is_true()
	assert_str(str(world.Walls.GetWallId(placed_cell, placed_norm))).is_empty()

	# Persist a ShimmerWall (Wall_321) and restore it after world reload.
	var persist_cell := base + Vector3i(4, 1, 0)
	tool.set_voxel(persist_cell, stone)
	assert_bool(world.Walls.PlaceWall(persist_cell, Vector3i.BACK, "ShimmerWall")).is_true()
	assert_bool(str(world.Walls.GetWallTexturePathForTest(persist_cell, Vector3i.BACK)).ends_with("Wall_321.png")).is_true()
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"))
	assert_bool(state_text.contains("ShimmerWall")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2 = reloaded[0]
	var player2 = reloaded[1]
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(world2.Walls.GetWallId(persist_cell, Vector3i.BACK))).is_equal("ShimmerWall")
	assert_bool(str(world2.Walls.GetWallTexturePathForTest(persist_cell, Vector3i.BACK)).ends_with("Wall_321.png")).is_true()
	assert_bool(player2.RemoveWallWithHammer(persist_cell, Vector3i.BACK)).is_false()

	await Helper.dispose_world(self, world2)
