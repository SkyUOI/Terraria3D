extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"CobaltSword": 483,
	"PalladiumSword": 1185,
	"MythrilSword": 484,
	"OrichalcumSword": 1192,
	"AdamantiteSword": 482,
	"TitaniumSword": 1199,
	"PalladiumPike": 1186,
	"MythrilHalberd": 390,
	"OrichalcumHalberd": 1193,
	"AdamantiteGlaive": 406,
	"TitaniumTrident": 1200,
	"CobaltWaraxe": 991,
	"PalladiumWaraxe": 1222,
	"MythrilWaraxe": 992,
	"OrichalcumWaraxe": 1223,
	"AdamantiteWaraxe": 993,
	"TitaniumWaraxe": 1224,
	"CobaltDrill": 385,
	"PalladiumDrill": 1189,
	"MythrilDrill": 386,
	"OrichalcumDrill": 1196,
	"AdamantiteDrill": 388,
	"TitaniumDrill": 1203,
	"CobaltChainsaw": 383,
	"PalladiumChainsaw": 1190,
	"MythrilChainsaw": 384,
	"OrichalcumChainsaw": 1197,
	"AdamantiteChainsaw": 387,
	"TitaniumChainsaw": 1204,
	"ChlorophyteClaymore": 1226,
	"ChlorophyteSaber": 1227,
	"ChlorophytePartisan": 1228,
	"ChlorophyteShotbow": 1229,
	"ChlorophytePickaxe": 1230,
	"ChlorophyteDrill": 1231,
	"ChlorophyteChainsaw": 1232,
	"ChlorophyteGreataxe": 1233,
	"ChlorophyteWarhammer": 1234,
	"ChlorophyteJackhammer": 1262,
}

const RECIPES := [
	{"result": "CobaltSword", "ingredients": [["CobaltBar", 8]]},
	{"result": "PalladiumSword", "ingredients": [["PalladiumBar", 10]]},
	{"result": "MythrilSword", "ingredients": [["MythrilBar", 8]]},
	{"result": "OrichalcumSword", "ingredients": [["OrichalcumBar", 10]]},
	{"result": "AdamantiteSword", "ingredients": [["AdamantiteBar", 12]]},
	{"result": "TitaniumSword", "ingredients": [["TitaniumBar", 13]]},
	{"result": "PalladiumPike", "ingredients": [["PalladiumBar", 12]]},
	{"result": "MythrilHalberd", "ingredients": [["MythrilBar", 10]]},
	{"result": "OrichalcumHalberd", "ingredients": [["OrichalcumBar", 12]]},
	{"result": "AdamantiteGlaive", "ingredients": [["AdamantiteBar", 12]]},
	{"result": "TitaniumTrident", "ingredients": [["TitaniumBar", 13]]},
	{"result": "CobaltWaraxe", "ingredients": [["CobaltBar", 10]]},
	{"result": "PalladiumWaraxe", "ingredients": [["PalladiumBar", 12]]},
	{"result": "MythrilWaraxe", "ingredients": [["MythrilBar", 10]]},
	{"result": "OrichalcumWaraxe", "ingredients": [["OrichalcumBar", 12]]},
	{"result": "AdamantiteWaraxe", "ingredients": [["AdamantiteBar", 12]]},
	{"result": "TitaniumWaraxe", "ingredients": [["TitaniumBar", 13]]},
	{"result": "CobaltDrill", "ingredients": [["CobaltBar", 15]]},
	{"result": "PalladiumDrill", "ingredients": [["PalladiumBar", 18]]},
	{"result": "MythrilDrill", "ingredients": [["MythrilBar", 15]]},
	{"result": "OrichalcumDrill", "ingredients": [["OrichalcumBar", 18]]},
	{"result": "AdamantiteDrill", "ingredients": [["AdamantiteBar", 18]]},
	{"result": "TitaniumDrill", "ingredients": [["TitaniumBar", 20]]},
	{"result": "CobaltChainsaw", "ingredients": [["CobaltBar", 10]]},
	{"result": "PalladiumChainsaw", "ingredients": [["PalladiumBar", 12]]},
	{"result": "MythrilChainsaw", "ingredients": [["MythrilBar", 10]]},
	{"result": "OrichalcumChainsaw", "ingredients": [["OrichalcumBar", 12]]},
	{"result": "AdamantiteChainsaw", "ingredients": [["AdamantiteBar", 12]]},
	{"result": "TitaniumChainsaw", "ingredients": [["TitaniumBar", 13]]},
	{"result": "ChlorophyteClaymore", "ingredients": [["ChlorophyteBar", 12]]},
	{"result": "ChlorophyteSaber", "ingredients": [["ChlorophyteBar", 12]]},
	{"result": "ChlorophytePartisan", "ingredients": [["ChlorophyteBar", 12]]},
	{"result": "ChlorophyteShotbow", "ingredients": [["ChlorophyteBar", 12]]},
	{"result": "ChlorophytePickaxe", "ingredients": [["ChlorophyteBar", 18]]},
	{"result": "ChlorophyteDrill", "ingredients": [["ChlorophyteBar", 18]]},
	{"result": "ChlorophyteChainsaw", "ingredients": [["ChlorophyteBar", 18]]},
	{"result": "ChlorophyteGreataxe", "ingredients": [["ChlorophyteBar", 18]]},
	{"result": "ChlorophyteWarhammer", "ingredients": [["ChlorophyteBar", 18]]},
	{"result": "ChlorophyteJackhammer", "ingredients": [["ChlorophyteBar", 18]]},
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


func test_hardmode_gear_icons_recipes_tool_gates_and_shotbow() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Names and imported original icons for all 39 items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact recipes: craft with exact ingredients, fail when one ingredient is short.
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

	# Tool powers through real MiningSystem block strikes.
	var tool = world.Terrain.get_voxel_tool()
	var mythril_cell := _air_cell(world, player, Vector3i(-5, 0, -5))
	tool.value = int(world.GetBlockModel("MythrilOre"))
	tool.do_box(mythril_cell, mythril_cell)
	await get_tree().process_frame
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(mythril_cell, "GoldPickaxe")).override_failure_message(
		"Gold Pickaxe must not mine Mythril Ore").is_false()
	assert_str(str(world.GetVoxelBlockId(mythril_cell))).is_equal("MythrilOre")
	# Mythril Ore (tile 108) requires pick >= 110 and takes pickPower / 3:
	# Cobalt Drill 110 -> 36 per hit, so 3 hits (36 + 36 + 36 >= 100).
	assert_bool(player.HitVoxelWithTool(mythril_cell, "CobaltDrill")).override_failure_message(
		"First Cobalt Drill (110) hit should crack Mythril Ore").is_false()
	assert_str(str(world.GetVoxelBlockId(mythril_cell))).is_equal("MythrilOre")
	assert_bool(player.HitVoxelWithTool(mythril_cell, "CobaltDrill")).override_failure_message(
		"Second Cobalt Drill hit should still crack Mythril Ore (72/100)").is_false()
	assert_bool(player.HitVoxelWithTool(mythril_cell, "CobaltDrill")).override_failure_message(
		"Third Cobalt Drill hit should break Mythril Ore (108/100)").is_true()
	assert_int(int(world.GetVoxelModel(mythril_cell))).is_equal(0)

	var adamantite_cell := _air_cell(world, player, Vector3i(-7, 0, -5))
	tool.value = int(world.GetBlockModel("AdamantiteOre"))
	tool.do_box(adamantite_cell, adamantite_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(adamantite_cell, "CobaltDrill")).override_failure_message(
		"Cobalt Drill (110) must not mine Adamantite Ore (150)").is_false()
	assert_str(str(world.GetVoxelBlockId(adamantite_cell))).is_equal("AdamantiteOre")
	# Adamantite Ore (tile 111) takes pickPower / 4: Orichalcum Drill 165 -> 41 per hit, 3 hits.
	assert_bool(player.HitVoxelWithTool(adamantite_cell, "OrichalcumDrill")).override_failure_message(
		"First Orichalcum Drill (165) hit should crack Adamantite Ore").is_false()
	assert_bool(player.HitVoxelWithTool(adamantite_cell, "OrichalcumDrill")).override_failure_message(
		"Second Orichalcum Drill hit should still crack Adamantite Ore").is_false()
	assert_bool(player.HitVoxelWithTool(adamantite_cell, "OrichalcumDrill")).override_failure_message(
		"Third Orichalcum Drill hit should break Adamantite Ore").is_true()
	assert_int(int(world.GetVoxelModel(adamantite_cell))).is_equal(0)

	var chloro_cell := _air_cell(world, player, Vector3i(-9, 0, -5))
	tool.value = int(world.GetBlockModel("AdamantiteOre"))
	tool.do_box(chloro_cell, chloro_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(chloro_cell, "GoldPickaxe")).is_false()
	assert_bool(player.HitVoxelWithTool(chloro_cell, "ChlorophytePickaxe")).override_failure_message(
		"First Chlorophyte Pickaxe (200) hit should crack Adamantite Ore (50 damage)").is_false()
	assert_bool(player.HitVoxelWithTool(chloro_cell, "ChlorophytePickaxe")).override_failure_message(
		"Second Chlorophyte Pickaxe hit should break Adamantite Ore (100 damage)").is_true()
	assert_int(int(world.GetVoxelModel(chloro_cell))).is_equal(0)

	# Chlorophyte Warhammer hammer power 90 pounds a full block into a half block.
	var hammer_cell := _air_cell(world, player, Vector3i(-11, 0, -5))
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(hammer_cell, hammer_cell)
	await get_tree().process_frame
	assert_str(str(world.GetVoxelBlockId(hammer_cell))).is_equal("Stone")
	player.ClearMainInventory()
	player.GiveItem("ChlorophyteWarhammer", 1)
	assert_bool(player.SelectItemById("ChlorophyteWarhammer")).is_true()
	assert_bool(player.HitVoxelWithTool(hammer_cell, "ChlorophyteWarhammer")).override_failure_message(
		"Chlorophyte Warhammer should pound a full block").is_true()
	assert_int(int(world.GetVoxelShape(hammer_cell))).is_equal(1)
	tool = null
	await get_tree().process_frame

	# Chlorophyte Shotbow bow path consumes one arrow and spawns a 3D ArrowProjectile.
	player.ClearMainInventory()
	player.GiveItem("ChlorophyteShotbow", 1)
	player.GiveItem("WoodenArrow", 5)
	assert_bool(player.SelectItemById("ChlorophyteShotbow")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).override_failure_message(
		"Chlorophyte Shotbow should consume one arrow per shot").is_equal(4)
	assert_bool(get_tree().get_nodes_in_group("arrow_projectile").size() >= 1).override_failure_message(
		"Chlorophyte Shotbow should spawn an ArrowProjectile").is_true()

	await Helper.dispose_world(self, world)
