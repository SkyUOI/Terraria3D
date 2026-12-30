extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"TheMeatball": 801,
	"FleshGrinder": 797,
	"LightDisc": 561,
	"PoisonStaff": 1308,
	"VenomStaff": 2188,
	"ClingerStaff": 3014,
	"KOCannon": 1314,
	"ChainGuillotines": 3012,
	"FlyingKnife": 3030,
	"ShadowFlameKnife": 3054,
	"PsychoKnife": 3106,
	"IceSickle": 1306,
	"DeathSickle": 1327,
	"MushroomSpear": 756,
	"ButchersChainsaw": 3098,
	"CnadyCanePickaxe": 1917,
}

const RECIPES := [
	{"result": "TheMeatball", "ingredients": [["CrimtaneBar", 10], ["TissueSample", 5]]},
	{"result": "FleshGrinder", "ingredients": [["CrimtaneBar", 10], ["TissueSample", 5]]},
	{"result": "LightDisc", "ingredients": [["HallowedBar", 12], ["SoulofLight", 15], ["SoulofMight", 15]]},
	{"result": "VenomStaff", "ingredients": [["PoisonStaff", 1], ["ChlorophyteBar", 14]]},
]

const DROP_EXPECTATIONS := {
	"IceTortoise": ["IceSickle"],
	"BlackRecluse": ["PoisonStaff"],
	"BigMimicHallow": ["FlyingKnife"],
	"BigMimicCorruption": ["ClingerStaff", "ChainGuillotines"],
	"Clown": ["KOCannon"],
	"Psycho": ["PsychoKnife"],
	"Reaper": ["DeathSickle"],
	"Butcher": ["ButchersChainsaw"],
}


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
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _air_cell(world: Node, player: CharacterBody3D, offset: Vector3i) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for dy in range(4, 30):
		var cell := base + offset + Vector3i(0, dy, 0)
		if int(world.GetVoxelModel(cell)) == 0:
			return cell
	return base + offset + Vector3i(0, 14, 0)


func test_hardmode_melee_drops_icons_recipes_powers_and_loot() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Vanilla names, imported original icons and inventory registration for all 16 items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact 4 recipes: craft with precise ingredients, consume all, fail when short.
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

	var tool = world.Terrain.get_voxel_tool()

	# Flesh Grinder (hammer 55) pounds Stone.
	var hammer_cell := _air_cell(world, player, Vector3i(-5, 0, -5))
	tool.value = int(world.GetBlockModel("Stone")); tool.do_box(hammer_cell, hammer_cell)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("FleshGrinder", 1)
	assert_bool(player.SelectItemById("FleshGrinder")).is_true()
	assert_bool(player.HitVoxelWithTool(hammer_cell, "FleshGrinder")).override_failure_message(
		"Flesh Grinder should pound Stone").is_true()
	assert_int(int(world.GetVoxelShape(hammer_cell))).is_equal(1)

	# Butcher's Chainsaw (axe 30) deals int(30*1.2)=36 per hit, so 3 hits chop a trunk.
	var trunk_cell := _air_cell(world, player, Vector3i(-7, 0, -5))
	tool.value = int(world.GetBlockModel("Trunk")); tool.do_box(trunk_cell, trunk_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(trunk_cell, "ButchersChainsaw")).override_failure_message(
		"First Butcher's Chainsaw hit should crack a trunk").is_false()
	assert_bool(player.HitVoxelWithTool(trunk_cell, "ButchersChainsaw")).override_failure_message(
		"Second Butcher's Chainsaw hit should crack a trunk").is_false()
	assert_bool(player.HitVoxelWithTool(trunk_cell, "ButchersChainsaw")).override_failure_message(
		"Third Butcher's Chainsaw hit should chop a trunk").is_true()
	assert_int(int(world.GetVoxelModel(trunk_cell))).is_equal(0)

	# Candy Cane Pickaxe (pick 55): Obsidian requires 55 and takes 55 per hit -> 2 hits;
	# Cobalt Ore requires 100.
	var obsidian_cell := _air_cell(world, player, Vector3i(-9, 0, -5))
	tool.value = int(world.GetBlockModel("Obsidian")); tool.do_box(obsidian_cell, obsidian_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(obsidian_cell, "CnadyCanePickaxe")).override_failure_message(
		"Candy Cane Pickaxe (55) first hit should crack Obsidian").is_false()
	assert_bool(player.HitVoxelWithTool(obsidian_cell, "CnadyCanePickaxe")).override_failure_message(
		"Candy Cane Pickaxe (55) second hit should break Obsidian (110 >= 100)").is_true()
	assert_int(int(world.GetVoxelModel(obsidian_cell))).is_equal(0)
	var cobalt_cell := _air_cell(world, player, Vector3i(-11, 0, -5))
	tool.value = int(world.GetBlockModel("CobaltOre")); tool.do_box(cobalt_cell, cobalt_cell)
	await get_tree().process_frame
	for _i in range(4):
		assert_bool(player.HitVoxelWithTool(cobalt_cell, "CnadyCanePickaxe")).override_failure_message(
			"Candy Cane Pickaxe (55) must not mine Cobalt Ore (requires 100)").is_false()
	assert_str(str(world.GetVoxelBlockId(cobalt_cell))).is_equal("CobaltOre")
	tool = null
	await get_tree().process_frame

	# Bestiary drop rows verify loot tables wired for all drop-sourced weapons.
	var ui = world.get_node("MainGameUI")
	for type_id in DROP_EXPECTATIONS:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(str(type_id))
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
	for type_id in DROP_EXPECTATIONS:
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
		for item_id in DROP_EXPECTATIONS[type_id]:
			assert_bool(found.has(str(item_id))).override_failure_message(
				"Bestiary drop row missing %s for %s (has %s)" % [str(item_id), str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
