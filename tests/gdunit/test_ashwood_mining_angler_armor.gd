extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"AshWood": 5215,
	"AshWoodHelmet": 5279,
	"AshWoodBreastplate": 5280,
	"AshWoodGreaves": 5281,
	"AshWoodBow": 5282,
	"AshWoodHammer": 5283,
	"AshWoodSword": 5284,
	"MiningHelmet": 88,
	"MiningShirt": 410,
	"MiningPants": 411,
	"AnglerHat": 2367,
	"AnglerVest": 2368,
	"AnglerPants": 2369,
	"NightVisionHelmet": 3109,
	"UltrabrightHelmet": 4008,
}

const RECIPES := [
	{"result": "AshWoodHelmet", "ingredients": [["AshWood", 20]]},
	{"result": "AshWoodBreastplate", "ingredients": [["AshWood", 30]]},
	{"result": "AshWoodGreaves", "ingredients": [["AshWood", 25]]},
	{"result": "AshWoodSword", "ingredients": [["AshWood", 7]]},
	{"result": "AshWoodHammer", "ingredients": [["AshWood", 8]]},
	{"result": "AshWoodBow", "ingredients": [["AshWood", 10]]},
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
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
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

func _equip_set(player: CharacterBody3D, pieces: Array) -> void:
	for p in pieces:
		player.ClearMainInventory()
		player.GiveItem(str(p), 1)
		assert_bool(player.EquipSelectedArmor(str(p))).override_failure_message("Equip failed: " + str(p)).is_true()

func test_ashwood_mining_angler_armor_icons_recipes_stats_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message("Missing icon " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message("Missing name " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).is_equal(1)
	for recipe in RECIPES:
		var res := str(recipe["result"])
		var ings: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for e in ings: player.GiveItem(str(e[0]), int(e[1]))
		assert_bool(player.CraftItem(res)).override_failure_message(res + " should craft").is_true()
		assert_int(int(player.CountInventoryItem(res))).is_equal(1)
		for e in ings: assert_int(int(player.CountInventoryItem(str(e[0])))).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ings.size()):
			var qty := int(ings[idx][1]) - (1 if idx == ings.size() - 1 else 0)
			if qty > 0: player.GiveItem(str(ings[idx][0]), qty)
		assert_bool(player.CraftItem(res)).override_failure_message(res + " should fail short").is_false()
	var base_def := int(player.EffectiveDefense)
	_equip_set(player, ["AshWoodHelmet", "AshWoodBreastplate", "AshWoodGreaves"])
	assert_int(int(player.EffectiveDefense)).override_failure_message("AshWood defense").is_equal(base_def + 2 + 3 + 2)
	_equip_set(player, ["MiningHelmet", "MiningShirt", "MiningPants"])
	assert_int(int(player.EffectiveDefense)).override_failure_message("Mining defense").is_equal(base_def + 2 + 1 + 1)
	_equip_set(player, ["AnglerHat", "AnglerVest", "AnglerPants"])
	assert_int(int(player.EffectiveDefense)).override_failure_message("Angler defense").is_equal(base_def + 1 + 2 + 1)
	_equip_set(player, ["NightVisionHelmet"])
	assert_int(int(player.EffectiveDefense)).override_failure_message("NightVision defense").is_equal(base_def + 4 + 2 + 1)
	_equip(player, "UltrabrightHelmet")
	assert_int(int(player.EffectiveDefense)).override_failure_message("Ultrabright defense").is_equal(base_def + 4 + 2 + 1)

	# AshWoodHammer pounds a full Stone block into half shape.
	var tool = world.Terrain.get_voxel_tool()
	var cell := _air_cell(world, player, Vector3i(-5, 0, -5))
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(cell, cell)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("AshWoodHammer", 1)
	assert_bool(player.SelectItemById("AshWoodHammer")).is_true()
	assert_bool(player.HitVoxelWithTool(cell, "AshWoodHammer")).override_failure_message("AshWoodHammer should pound block").is_true()
	assert_int(int(world.GetVoxelShape(cell))).is_equal(1)
	tool = null

	# AshWoodBow consumes arrow and spawns projectile.
	player.ClearMainInventory()
	player.GiveItem("AshWoodBow", 1)
	player.GiveItem("WoodenArrow", 5)
	assert_bool(player.SelectItemById("AshWoodBow")).is_true()
	await get_tree().create_timer(0.2).timeout
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).is_equal(4)
	assert_bool(get_tree().get_nodes_in_group("arrow_projectile").size() >= 1).is_true()

	# Bestiary UndeadMiner drops include MiningHelmet.
	var ui = world.get_node("MainGameUI")
	for _i in range(50): world.WorldEvents.RecordBestiaryKill("UndeadMiner")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null: book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var entry = ui.find_child("Entry_UndeadMiner", true, false)
	assert_object(entry).is_not_null()
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if entry != null:
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children(): found[str(row.get_meta("item_id", ""))] = true
		assert_bool(found.has("MiningHelmet")).override_failure_message("UndeadMiner should drop MiningHelmet (has %s)" % str(found.keys())).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)

func _equip(player: CharacterBody3D, id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(id, 1)
	assert_bool(player.EquipSelectedArmor(id)).is_true()
