extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"IronHammer": 7,
	"IronAxe": 10,
	"CopperHammer": 3505,
	"SilverHammer": 3511,
	"SilverAxe": 3512,
	"GoldHammer": 3517,
	"GoldAxe": 3518,
	"CactusSword": 881,
	"CactusPickaxe": 882,
	"LightsBane": 46,
	"BloodButcherer": 795,
	"NightmarePickaxe": 103,
	"DeathbringerPickaxe": 798,
	"DemonBow": 44,
	"TendonBow": 796,
	"BoneSword": 1166,
	"BonePickaxe": 1320,
}

const RECIPES := [
	{"result": "IronHammer", "ingredients": [["IronBar", 8], ["Wood", 3]]},
	{"result": "IronAxe", "ingredients": [["IronBar", 8], ["Wood", 3]]},
	{"result": "CopperHammer", "ingredients": [["CopperBar", 8], ["Wood", 3]]},
	{"result": "SilverHammer", "ingredients": [["SilverBar", 8], ["Wood", 3]]},
	{"result": "SilverAxe", "ingredients": [["SilverBar", 8], ["Wood", 3]]},
	{"result": "GoldHammer", "ingredients": [["GoldBar", 8], ["Wood", 3]]},
	{"result": "GoldAxe", "ingredients": [["GoldBar", 8], ["Wood", 3]]},
	{"result": "CactusSword", "ingredients": [["Cactus", 10]]},
	{"result": "CactusPickaxe", "ingredients": [["Cactus", 15]]},
	{"result": "LightsBane", "ingredients": [["DemoniteBar", 10]]},
	{"result": "BloodButcherer", "ingredients": [["CrimtaneBar", 10]]},
	{"result": "NightmarePickaxe", "ingredients": [["DemoniteBar", 12], ["ShadowScale", 6]]},
	{"result": "DeathbringerPickaxe", "ingredients": [["CrimtaneBar", 12], ["TissueSample", 6]]},
	{"result": "DemonBow", "ingredients": [["DemoniteBar", 8]]},
	{"result": "TendonBow", "ingredients": [["CrimtaneBar", 8]]},
]


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _air_cell(world: Node, player: CharacterBody3D, offset: Vector3i) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for dy in range(4, 26):
		var cell := base + offset + Vector3i(0, dy, 0)
		if int(world.GetVoxelModel(cell)) == 0:
			return cell
	return base + offset + Vector3i(0, 12, 0)


func test_early_metal_evil_gear_icons_recipes_tool_gates_bows_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Names, vanilla icons and inventory registration for all 17 items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact 15 recipes: craft with exact ingredients, fail when one ingredient is short.
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result count").is_equal(1)
		for entry in ingredients:
			assert_int(int(player.CountInventoryItem(str(entry[0])))).override_failure_message(
				result_id + " should consume " + str(entry[0])).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var qty := int(entry[1])
			if idx == ingredients.size() - 1:
				qty -= 1
			if qty > 0:
				player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()

	# Pickaxe gates on Meteorite (requires 50 pick power, 100 HP).
	var tool = world.Terrain.get_voxel_tool()
	var cactus_cell := _air_cell(world, player, Vector3i(-5, 0, -5))
	tool.value = int(world.GetBlockModel("Meteorite"))
	tool.do_box(cactus_cell, cactus_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(cactus_cell, "CactusPickaxe")).override_failure_message(
		"Cactus Pickaxe (35) must not mine Meteorite (requires 50)").is_false()
	assert_str(str(world.GetVoxelBlockId(cactus_cell))).is_equal("Meteorite")

	var bone_cell := _air_cell(world, player, Vector3i(-7, 0, -5))
	tool.value = int(world.GetBlockModel("Meteorite"))
	tool.do_box(bone_cell, bone_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(bone_cell, "BonePickaxe")).override_failure_message(
		"Bone Pickaxe (55) first hit should crack Meteorite").is_false()
	assert_bool(player.HitVoxelWithTool(bone_cell, "BonePickaxe")).override_failure_message(
		"Bone Pickaxe (55) second hit should break Meteorite").is_true()
	assert_int(int(world.GetVoxelModel(bone_cell))).is_equal(0)

	var nightmare_cell := _air_cell(world, player, Vector3i(-9, 0, -5))
	tool.value = int(world.GetBlockModel("Meteorite"))
	tool.do_box(nightmare_cell, nightmare_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(nightmare_cell, "NightmarePickaxe")).override_failure_message(
		"Nightmare Pickaxe (65) first hit should crack Meteorite").is_false()
	assert_bool(player.HitVoxelWithTool(nightmare_cell, "NightmarePickaxe")).override_failure_message(
		"Nightmare Pickaxe (65) second hit should break Meteorite").is_true()
	assert_int(int(world.GetVoxelModel(nightmare_cell))).is_equal(0)

	var death_cell := _air_cell(world, player, Vector3i(-11, 0, -5))
	tool.value = int(world.GetBlockModel("Meteorite"))
	tool.do_box(death_cell, death_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(death_cell, "DeathbringerPickaxe")).override_failure_message(
		"Deathbringer Pickaxe (70) first hit should crack Meteorite").is_false()
	assert_bool(player.HitVoxelWithTool(death_cell, "DeathbringerPickaxe")).override_failure_message(
		"Deathbringer Pickaxe (70) second hit should break Meteorite").is_true()
	assert_int(int(world.GetVoxelModel(death_cell))).is_equal(0)

	# Hammers pound full Stone blocks into half blocks.
	for hammer_id in ["CopperHammer", "IronHammer", "SilverHammer", "GoldHammer"]:
		var offset := Vector3i(-13 - int(ICONS[hammer_id]) % 5 * 0, 0, -5)
		var hammer_cell := _air_cell(world, player, offset + (Vector3i(0, 0, 0) if hammer_id == "CopperHammer" else Vector3i(int(ICONS[hammer_id]) % 7 + 2, 0, 0)))
		tool.value = int(world.GetBlockModel("Stone"))
		tool.do_box(hammer_cell, hammer_cell)
		await get_tree().process_frame
		player.ClearMainInventory()
		player.GiveItem(str(hammer_id), 1)
		assert_bool(player.SelectItemById(str(hammer_id))).is_true()
		assert_bool(player.HitVoxelWithTool(hammer_cell, str(hammer_id))).override_failure_message(
			str(hammer_id) + " should pound a full Stone block").is_true()
		assert_int(int(world.GetVoxelShape(hammer_cell))).override_failure_message(
			str(hammer_id) + " shape").is_equal(1)
	tool = null
	await get_tree().process_frame

	# Demon Bow and Tendon Bow consume one Wooden Arrow and spawn ArrowProjectile.
	for bow_id in ["DemonBow", "TendonBow"]:
		player.ClearMainInventory()
		player.GiveItem(str(bow_id), 1)
		player.GiveItem("WoodenArrow", 5)
		assert_bool(player.SelectItemById(str(bow_id))).is_true()
		await get_tree().create_timer(0.20).timeout
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(int(player.CountInventoryItem("WoodenArrow"))).override_failure_message(
			str(bow_id) + " should consume one arrow per shot").is_equal(4)
		assert_bool(get_tree().get_nodes_in_group("arrow_projectile").size() >= 1).override_failure_message(
			str(bow_id) + " should spawn an ArrowProjectile").is_true()

	# Bestiary drop rows: UndeadMiner -> BonePickaxe; skeleton variants -> BoneSword.
	var ui = world.get_node("MainGameUI")
	for type_id in ["UndeadMiner", "HeadacheSkeleton", "SkeletonTopHat"]:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(type_id)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	var expected_drops := {
		"UndeadMiner": ["BonePickaxe"],
		"HeadacheSkeleton": ["BoneSword"],
		"SkeletonTopHat": ["BoneSword"],
	}
	for type_id in expected_drops:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message("Missing Bestiary entry " + str(type_id)).is_not_null()
		if entry == null:
			continue
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children():
				found[str(row.get_meta("item_id", ""))] = true
		for item_id in expected_drops[type_id]:
			assert_bool(found.has(str(item_id))).override_failure_message(
				"Bestiary drop row missing %s for %s (has %s)" % [
					str(item_id), str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
