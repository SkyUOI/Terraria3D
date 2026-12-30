extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const CRATE_IDS := [
	"WoodenCrate", "IronCrate", "GoldenCrate", "CorruptFishingCrate", "CrimsonFishingCrate",
	"DungeonFishingCrate", "FloatingIslandFishingCrate", "HallowedFishingCrate", "JungleFishingCrate",
	"WoodenCrateHard", "IronCrateHard", "GoldenCrateHard", "CorruptFishingCrateHard",
	"CrimsonFishingCrateHard", "DungeonFishingCrateHard", "FloatingIslandFishingCrateHard",
	"HallowedFishingCrateHard", "JungleFishingCrateHard", "FrozenCrate", "FrozenCrateHard",
	"OasisCrate", "OasisCrateHard", "LavaCrate", "LavaCrateHard", "OceanCrate", "OceanCrateHard",
]

const FIRST_MIN_DROP := {
	"WoodenCrate": "SailfishBoots", "IronCrate": "GingerBeard", "GoldenCrate": "LifeCrystal",
	"CorruptFishingCrate": "BallOHurt", "CrimsonFishingCrate": "TheUndertaker",
	"DungeonFishingCrate": "LockBox", "FloatingIslandFishingCrate": "LuckyHorseshoe",
	"HallowedFishingCrate": "GoldCoin", "JungleFishingCrate": "FlowerBoots",
	"WoodenCrateHard": "Sundial", "IronCrateHard": "Sundial", "GoldenCrateHard": "Sundial",
	"CorruptFishingCrateHard": "BallOHurt", "CrimsonFishingCrateHard": "TheUndertaker",
	"DungeonFishingCrateHard": "LockBox", "FloatingIslandFishingCrateHard": "LuckyHorseshoe",
	"HallowedFishingCrateHard": "GoldCoin", "JungleFishingCrateHard": "FlowerBoots",
	"FrozenCrate": "IceBoomerang", "FrozenCrateHard": "IceBoomerang",
	"OasisCrate": "AncientChisel", "OasisCrateHard": "AncientChisel",
	"LavaCrate": "LavaCharm", "LavaCrateHard": "LavaCharm",
	"OceanCrate": "WaterWalkingBoots", "OceanCrateHard": "WaterWalkingBoots",
}

const FILLER_ITEMS := [
	"DirtBlock", "StoneBlock", "Wood", "Torch", "IronOre", "CopperOre", "GoldOre", "LeadOre",
	"Gel", "WoodenSword", "IronBar", "CopperBar", "SilverBar", "GoldBar", "IronPickaxe",
	"CopperPickaxe", "WoodenHammer", "CopperAxe", "WoodenBow", "WoodenArrow", "Leather", "Rope",
	"Cobweb", "Mushroom", "Daybloom", "Blinkroot", "IronAnvil", "WoodenTable", "WoodenDoor",
	"WoodenChair", "WorkBench", "Furnace", "Chest", "StoneWall", "WoodWall", "WoodPlatform",
	"ManaCrystal", "Chain", "LesserHealingPotion", "LesserManaPotion", "Bottle", "Bowl",
	"Acorn", "SandBlock", "ClayBlock", "MudBlock", "SnowBlock", "IceBlock", "Glass",
]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player = world.Player
	var ui = world.MainGameUi
	await Helper.wait_for_player_floor(self, player)
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _right_click(ui: Control, slot_name: String) -> void:
	var event := InputEventMouseButton.new()
	event.pressed = true
	event.button_index = MOUSE_BUTTON_RIGHT
	var slot = ui.find_child(slot_name, true, false)
	assert_object(slot).override_failure_message("Missing slot " + slot_name).is_not_null()
	if slot != null:
		slot.gui_input.emit(event)

func _place_item(player, item_id: String, anchor: Vector3i) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message("Select " + item_id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(
		"Place " + item_id + " at " + str(anchor)).is_true()

func _zero_rolls(count: int = 200) -> Array:
	var rolls: Array = []
	for _i in range(count):
		rolls.append(0)
	return rolls

func test_placed_crates():
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor())+Vector3i(4,12,0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1,4):
				tool.set_voxel(anchor+Vector3i(x,y,z),0)
	player.ClearMainInventory()
	player.GiveItem("WoodenCrate",1)
	player.SelectItemById("WoodenCrate")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
	assert_int(player.CountInventoryItem("WoodenCrate")).is_equal(1)
	for x in 2:
		for z in 2:
			tool.set_voxel(anchor+Vector3i(x,-1,z),world.GetBlockModel("Stone"))
	var count := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with(".res"): continue
		var mesh = load("res://src/furniture/placed/"+file)
		if not mesh.has_meta("fishing_crate"): continue
		var id = file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id,2)
		assert_bool(player.SelectItemById(id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		var box = get_tree().get_nodes_in_group("fishing_crates").back()
		assert_str(box.FurnitureId).is_equal(id)
		var model = box.get_child(0)
		assert_object(model.mesh).is_same(mesh)
		assert_bool(mesh.get_meta("inventory_icon") is Texture2D).is_true()
		assert_bool(model.to_global(Vector3.UP*17).is_equal_approx(world.Terrain.to_global(Vector3(anchor)+Vector3(1,2,1)))).is_true()
		var top = box.get_child(1)
		assert_bool(top is StaticBody3D).is_true()
		var top_shape = top.get_child(0)
		assert_bool(top_shape is CollisionShape3D).is_true()
		assert_bool(box.CrateTopPassThroughActive).is_false()
		player.GiveItem("StoneBlock",1)
		player.SelectItemById("StoneBlock")
		var corner := anchor+Vector3i(count%2,(count>>1)%2,(count>>2)%2)
		assert_bool(player.PlaceSelectedBlockAt(corner)).is_false()
		# Vanilla crate tile 376 needs 100 pickaxe damage: CopperPickaxe 35 x 3 hits.
		for _i in range(2):
			assert_bool(player.HitVoxelWithTool(corner, "CopperPickaxe")).override_failure_message(id).is_false()
			assert_bool(box.is_queued_for_deletion()).is_false()
		assert_bool(player.HitVoxelWithTool(corner, "CopperPickaxe")).override_failure_message(
			"third CopperPickaxe hit should break " + id).is_true()
		assert_bool(player.MineVoxelAt(corner,false)).is_false()
		assert_bool(box.is_queued_for_deletion()).is_true()
		assert_str(get_tree().get_nodes_in_group("dropped_item").back().ItemId).is_equal(id)
		count+=1
	assert_int(count).is_equal(26)
	player.ClearMainInventory()
	player.GiveItem("IronCrate",2)
	player.SelectItemById("IronCrate")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor+Vector3i.UP*2)).is_true()
	var start := get_tree().get_nodes_in_group("dropped_item").size()
	player.MineVoxelAt(anchor+Vector3i(1,-1,1),false)
	var drops := get_tree().get_nodes_in_group("dropped_item").slice(start)
	assert_int(drops.filter(func(d): return d.ItemId=="IronCrate").size()).is_equal(2)
	await Helper.dispose_world(self, world)

func test_crate_tables_one_way_lava_and_save():
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor())+Vector3i(6,10,0)
	var floor_y := anchor.y - 3
	for x in range(anchor.x - 4, anchor.x + 18):
		for z in range(anchor.z - 6, anchor.z + 12):
			for y in range(0, 12):
				tool.set_voxel(Vector3i(x, floor_y + 1 + y, z), 0)
			tool.set_voxel(Vector3i(x, floor_y, z), stone)
	await get_tree().process_frame

	# Two Ash Wood Tables in adjacent Z rows support the 2x2 bottom footprint.
	# World structure/decor generation already registers floor models, so check the delta.
	var floor_models_before := get_tree().get_nodes_in_group("floor_models").size()
	for z in 2:
		await _place_item(player, "AshWoodTable", Vector3i(anchor.x + 1, anchor.y - 2, anchor.z + z))
	assert_int(get_tree().get_nodes_in_group("floor_models").size()).is_equal(floor_models_before + 2)
	await _place_item(player, "WoodenCrate", anchor)
	assert_int(get_tree().get_nodes_in_group("fishing_crates").size()).is_equal(1)
	var table_removed: bool = player.HitVoxelWithTool(Vector3i(anchor.x, anchor.y - 2, anchor.z), "Picksaw")
	assert_bool(table_removed).override_failure_message("Removing supporting table should work").is_true()
	var crate_after_table = get_tree().get_nodes_in_group("fishing_crates").back()
	assert_bool(crate_after_table.is_queued_for_deletion()).override_failure_message(
		"Crate must drop when a supporting table is removed").is_true()
	assert_bool(get_tree().get_nodes_in_group("dropped_item").any(
		func(d): return d.ItemId == "WoodenCrate")).is_true()

	# One-way crate top: a rising player below passes through; landing from above collides.
	var one_way := anchor + Vector3i(0, 0, 5)
	for x in 2:
		for z in 2:
			tool.set_voxel(one_way + Vector3i(x, -1, z), stone)
			for y in range(0, 5):
				tool.set_voxel(one_way + Vector3i(x, y, z), 0)
	await _place_item(player, "IronCrate", one_way)
	var crate = get_tree().get_nodes_in_group("fishing_crates").back()
	var feet_offset := 1.0
	if player.BodyShape != null and player.BodyShape.shape is CapsuleShape3D:
		feet_offset = float(player.BodyShape.shape.height) * 0.5
	var top_y: float = crate.global_position.y + 1.0
	player.velocity = Vector3.UP * 5.0
	player.global_position = Vector3(crate.global_position.x, top_y - feet_offset - 0.1, crate.global_position.z)
	crate._physics_process(0.016)
	assert_bool(bool(crate.CrateTopPassThroughActive)).override_failure_message(
		"Rising player below crate should disable the top collision").is_true()
	await get_tree().process_frame
	var crate_shape: CollisionShape3D = crate.get_child(1).get_child(0)
	assert_bool(crate_shape.disabled).is_true()
	player.velocity = Vector3.DOWN * 2.0
	player.global_position = Vector3(crate.global_position.x, top_y + feet_offset + 0.25, crate.global_position.z)
	crate._physics_process(0.016)
	assert_bool(bool(crate.CrateTopPassThroughActive)).override_failure_message(
		"Player above top should restore crate top collision").is_false()
	await get_tree().process_frame
	assert_bool(crate_shape.disabled).is_false()
	player.velocity = Vector3.ZERO

	# Main.tileTable[376]: floor models (Bowl) can be placed on crate top and drop with it.
	await _place_item(player, "Bowl", one_way + Vector3i(0, 2, 0))
	assert_int(player.CountInventoryItem("Bowl")).is_equal(0)
	for _i in range(2):
		assert_bool(player.HitVoxelWithTool(one_way, "CopperPickaxe")).is_false()
		assert_bool(crate.is_queued_for_deletion()).is_false()
	assert_bool(player.HitVoxelWithTool(one_way, "CopperPickaxe")).is_true()
	await get_tree().process_frame
	assert_bool(get_tree().get_nodes_in_group("dropped_item").any(
		func(d): return d.ItemId == "Bowl")).override_failure_message(
		"Floor model standing on a crate must drop when the crate is removed").is_true()

	# Style2x2 LavaDeath: lava touching the crate destroys it and drops exactly one crate.
	var lava_origin := anchor + Vector3i(8, 0, 0)
	for x in 2:
		for z in 2:
			tool.set_voxel(lava_origin + Vector3i(x, -1, z), stone)
			for y in range(0, 5):
				tool.set_voxel(lava_origin + Vector3i(x, y, z), 0)
	await _place_item(player, "LavaCrate", lava_origin)
	var lava_crate = get_tree().get_nodes_in_group("fishing_crates").back()
	var before_count := get_tree().get_nodes_in_group("dropped_item").filter(
		func(d): return d.ItemId == "LavaCrate").size()
	var lava_center: Vector3 = lava_crate.global_position + Vector3(0, 0.5, 0)
	world.FluidSystem.AddFluidBox("CrateLavaTest", 2, lava_center, Vector3(0.5, 0.5, 0.5))
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(not is_instance_valid(lava_crate) or lava_crate.is_queued_for_deletion()).override_failure_message(
		"Lava must destroy a placed crate").is_true()
	var after_count := get_tree().get_nodes_in_group("dropped_item").filter(
		func(d): return d.ItemId == "LavaCrate").size()
	assert_int(after_count - before_count).override_failure_message(
		"Lava destruction should drop exactly one crate item").is_equal(1)

	# Furniture persistence serializes the placed crate with its id/transform.
	var save_origin := anchor + Vector3i(8, 0, 5)
	for x in 2:
		for z in 2:
			tool.set_voxel(save_origin + Vector3i(x, -1, z), stone)
			for y in range(0, 5):
				tool.set_voxel(save_origin + Vector3i(x, y, z), 0)
	await _place_item(player, "OceanCrate", save_origin)
	await get_tree().process_frame
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("OceanCrate")).override_failure_message(
		"Saved world state should include the placed OceanCrate").is_true()
	await Helper.dispose_world(self, world)

func test_all_crates_open_vanilla_loot_and_overflow():
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var ui = holder[2]

	# Exact vanilla Wooden Crate minimum-roll loot and coin routing.
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	player.GiveItem("WoodenCrate", 2)
	player.SetCrateRollQueueForTest(_zero_rolls())
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	_right_click(ui, "InvSlot_0")
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("WoodenCrate")).is_equal(1)
	assert_int(player.CountInventoryItem("SailfishBoots")).is_equal(1)
	assert_int(player.CountInventoryItem("Aglet")).is_equal(1)
	assert_int(player.CountInventoryItem("CopperOre")).is_equal(4)
	assert_int(player.CountInventoryItem("ObsidianSkinPotion")).is_equal(1)
	assert_int(player.CountInventoryItem("LesserHealingPotion")).is_equal(5)
	assert_int(player.CountInventoryItem("JourneymanBait")).is_equal(1)
	assert_int(int(player.TotalCopperCoins)).is_equal(10000)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame

	# All 26 crate items open from the backpack via vanilla right-click.
	for id in CRATE_IDS:
		player.ClearMainInventory()
		player.SetCoinPurseCopper(0)
		player.GiveItem(str(id), 1)
		player.SetCrateRollQueueForTest(_zero_rolls())
		ui.SetPlayerInventoryOpen(true)
		await get_tree().process_frame
		_right_click(ui, "InvSlot_0")
		await get_tree().process_frame
		assert_int(player.CountInventoryItem(str(id))).override_failure_message(
			"Right-click did not consume " + str(id)).is_equal(0)
		var expected_first := str(FIRST_MIN_DROP[id])
		var first_ok: bool = int(player.CountInventoryItem(expected_first)) > 0 or (
			expected_first == "GoldCoin" and int(player.TotalCopperCoins) > 0)
		assert_bool(first_ok).override_failure_message(
			"%s missing minimum-roll drop %s" % [str(id), expected_first]).is_true()
		ui.SetPlayerInventoryOpen(false)
		await get_tree().process_frame

	# Full backpack: overflow escapes to physical drops without loss or duplication.
	assert_int(FILLER_ITEMS.size()).is_equal(49)
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	for i in range(FILLER_ITEMS.size()):
		var filler := str(FILLER_ITEMS[i])
		player.GiveItem(filler, 1)
		assert_int(player.CountInventoryItem(filler)).override_failure_message(
			"Filler item not placed in own slot: " + filler).is_equal(1)
	player.GiveItem("GoldenCrate", 1)
	assert_int(player.CountInventoryItem("GoldenCrate")).is_equal(1)
	player.SetCrateRollQueueForTest(_zero_rolls())
	var dropped_before := get_tree().get_nodes_in_group("dropped_item").size()
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	_right_click(ui, "InvSlot_49")
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("GoldenCrate")).is_equal(0)
	assert_int(player.CountInventoryItem("LifeCrystal")).is_equal(1)
	assert_int(int(player.TotalCopperCoins)).is_equal(80000)
	assert_int(player.CountInventoryItem("SilverOre")).is_equal(0)
	assert_int(player.CountInventoryItem("ObsidianSkinPotion")).is_equal(0)
	assert_int(player.CountInventoryItem("HealingPotion")).is_equal(0)
	assert_int(player.CountInventoryItem("EnchantedSword")).is_equal(0)
	var overflow := get_tree().get_nodes_in_group("dropped_item").slice(dropped_before)
	var amounts := {}
	for drop in overflow:
		amounts[str(drop.ItemId)] = int(amounts.get(str(drop.ItemId), 0)) + int(drop.Amount)
	assert_int(int(amounts.get("SilverOre", 0))).is_equal(25)
	assert_int(int(amounts.get("ObsidianSkinPotion", 0))).is_equal(2)
	assert_int(int(amounts.get("HealingPotion", 0))).is_equal(5)
	assert_int(int(amounts.get("EnchantedSword", 0))).is_equal(1)
	assert_int(overflow.size()).is_equal(4)
	ui.SetPlayerInventoryOpen(false)
	player.SetCrateRollQueueForTest(null)
	await Helper.dispose_world(self, world)
