extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"Hellstone": 174,
	"HellstoneBar": 175,
	"FieryGreatsword": 121,
	"MoltenHamaxe": 217,
	"BladeofGrass": 190,
	"Muramasa": 155,
	"IceBlade": 724,
	"EnchantedSword": 989,
	"TrueNightsEdge": 675,
	"TrueExcalibur": 674,
	"Gungnir": 550,
	"BloodLustCluster": 799,
	"CandyCaneSword": 1909,
	"Katana": 2273,
	"FalconBlade": 2608,
	"FetidBaghnakhs": 3013,
	"WoodenBoomerang": 284,
	"EnchantedBoomerang": 55,
	"IceBow": 725,
	"HellwingBow": 3019,
	"ShadowFlameBow": 3052,
	"ReaverShark": 2341,
	"SawtoothShark": 2342,
}

const RECIPES := [
	{"result": "HellstoneBar", "ingredients": [["Hellstone", 3], ["Obsidian", 1]]},
	{"result": "FieryGreatsword", "ingredients": [["HellstoneBar", 20]]},
	{"result": "MoltenHamaxe", "ingredients": [["HellstoneBar", 15]]},
	{"result": "BladeofGrass", "ingredients": [["Stinger", 12], ["JungleSpores", 15], ["Vine", 3]]},
	{"result": "TrueNightsEdge", "ingredients": [["NightsEdge", 1], ["SoulofFright", 20], ["SoulofMight", 20], ["SoulofSight", 20]]},
	{"result": "TrueExcalibur", "ingredients": [["Excalibur", 1], ["ChlorophyteBar", 24]]},
	{"result": "Gungnir", "ingredients": [["HallowedBar", 12]]},
	{"result": "BloodLustCluster", "ingredients": [["CrimtaneBar", 10]]},
	{"result": "EnchantedBoomerang", "ingredients": [["WoodenBoomerang", 1], ["FallenStar", 1]]},
]

const BOWS := ["IceBow", "HellwingBow", "ShadowFlameBow"]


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


func test_prehardmode_melee_tools_icons_recipes_powers_bows_and_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Vanilla localized names, imported original icons and inventory registration.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact recipes: craft with precise ingredients, consume all, and fail when short.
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
	# Reaver Shark pick power 59: Obsidian requires 55 and takes 59 per hit -> 2 hits;
	# cannot mine Cobalt Ore (requires 100).
	var obsidian_cell := _air_cell(world, player, Vector3i(-5, 0, -5))
	tool.value = int(world.GetBlockModel("Obsidian")); tool.do_box(obsidian_cell, obsidian_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(obsidian_cell, "ReaverShark")).override_failure_message(
		"Reaver Shark (59) first hit should crack Obsidian").is_false()
	assert_bool(player.HitVoxelWithTool(obsidian_cell, "ReaverShark")).override_failure_message(
		"Reaver Shark (59) second hit should break Obsidian (118 >= 100)").is_true()
	assert_int(int(world.GetVoxelModel(obsidian_cell))).is_equal(0)

	var cobalt_cell := _air_cell(world, player, Vector3i(-7, 0, -5))
	tool.value = int(world.GetBlockModel("CobaltOre")); tool.do_box(cobalt_cell, cobalt_cell)
	await get_tree().process_frame
	for _i in range(4):
		assert_bool(player.HitVoxelWithTool(cobalt_cell, "ReaverShark")).override_failure_message(
			"Reaver Shark (59) must not mine Cobalt Ore (requires 100)").is_false()
	assert_str(str(world.GetVoxelBlockId(cobalt_cell))).is_equal("CobaltOre")

	# Sawtooth Shark (axe 14 -> int(16.8)=16, 7 hits) and Blood Lust Cluster
	# (axe 15 -> int(18)=18, 6 hits) chop tree trunks after vanilla accumulation.
	for axe_entry in [["SawtoothShark", 7], ["BloodLustCluster", 6]]:
		var axe_id := str(axe_entry[0])
		var expected_hits := int(axe_entry[1])
		var trunk_cell := _air_cell(world, player, Vector3i(-9 - int(ICONS[axe_id]) % 5, 0, -5))
		tool.value = int(world.GetBlockModel("Trunk")); tool.do_box(trunk_cell, trunk_cell)
		await get_tree().process_frame
		for _i in range(expected_hits - 1):
			assert_bool(player.HitVoxelWithTool(trunk_cell, axe_id)).override_failure_message(
				axe_id + " should crack a trunk before the final hit").is_false()
		assert_bool(player.HitVoxelWithTool(trunk_cell, axe_id)).override_failure_message(
			axe_id + " should chop a trunk on hit %d" % expected_hits).is_true()
		assert_int(int(world.GetVoxelModel(trunk_cell))).is_equal(0)

	# Molten Hamaxe hammer power 70 pounds full Stone into half blocks.
	var hammer_cell := _air_cell(world, player, Vector3i(-15, 0, -5))
	tool.value = int(world.GetBlockModel("Stone")); tool.do_box(hammer_cell, hammer_cell)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("MoltenHamaxe", 1)
	assert_bool(player.SelectItemById("MoltenHamaxe")).is_true()
	assert_bool(player.HitVoxelWithTool(hammer_cell, "MoltenHamaxe")).override_failure_message(
		"Molten Hamaxe should pound Stone").is_true()
	assert_int(int(world.GetVoxelShape(hammer_cell))).is_equal(1)
	tool = null
	await get_tree().process_frame

	# Pre-Hardmode bows consume one Wooden Arrow and spawn an ArrowProjectile.
	for bow_id in BOWS:
		for old in get_tree().get_nodes_in_group("arrow_projectile"):
			if is_instance_valid(old): old.queue_free()
		await get_tree().process_frame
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

	# Bestiary drop rows: Crimson Mimic -> Fetid Baghnakhs (vanilla 1/5 one-from-options).
	var ui = world.get_node("MainGameUI")
	for _i in range(50):
		world.WorldEvents.RecordBestiaryKill("BigMimicCrimson")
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
	var mimic_entry = ui.find_child("Entry_BigMimicCrimson", true, false)
	assert_object(mimic_entry).is_not_null()
	if mimic_entry != null:
		mimic_entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children():
				found[str(row.get_meta("item_id", ""))] = true
		assert_bool(found.has("FetidBaghnakhs")).override_failure_message(
			"Crimson Mimic Bestiary drops should include FetidBaghnakhs (has %s)" % str(found.keys())).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
