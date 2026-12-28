extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"Chain": 85,
	"SwordWhip": 4678,
	"MaceWhip": 4679,
	"CoolWhip": 4911,
	"ThornWhip": 4913,
	"BoneWhip": 5074,
	"CobWhip": 5473,
	"CorruptWhip": 5474,
	"CrimsonWhip": 5475,
	"MeteorWhip": 5476,
	"ConstellationWhip": 5479,
	"SlimeWhip": 5688,
	"WoodYoyo": 3278,
	"CorruptYoyo": 3279,
	"CrimsonYoyo": 3280,
	"JungleYoyo": 3281,
	"VortexDrill": 2774,
	"NebulaDrill": 2779,
	"SolarFlareDrill": 2784,
	"StardustDrill": 3464,
	"VortexChainsaw": 2773,
	"NebulaChainsaw": 2778,
	"SolarFlareChainsaw": 2783,
	"StardustChainsaw": 3463,
}

const RECIPES := [
	{"result": "Chain", "amount": 15, "ingredients": [["IronBar", 1]]},
	{"result": "SwordWhip", "ingredients": [["HallowedBar", 12]]},
	{"result": "CoolWhip", "ingredients": [["SoulofLight", 8], ["SoulofNight", 8], ["FrostCore", 1]]},
	{"result": "ThornWhip", "ingredients": [["Stinger", 15], ["Vine", 3], ["JungleSpores", 12]]},
	{"result": "BoneWhip", "ingredients": [["Bone", 90], ["Cobweb", 55]]},
	{"result": "CobWhip", "ingredients": [["Cobweb", 30], ["Wood", 10]]},
	{"result": "CorruptWhip", "ingredients": [["DemoniteBar", 12]]},
	{"result": "CrimsonWhip", "ingredients": [["CrimtaneBar", 12]]},
	{"result": "MeteorWhip", "ingredients": [["MeteoriteBar", 20], ["Chain", 10], ["FallenStar", 10]]},
	{"result": "ConstellationWhip", "ingredients": [["FragmentStardust", 18]]},
	{"result": "SlimeWhip", "ingredients": [["Gel", 50]]},
	{"result": "WoodYoyo", "ingredients": [["Wood", 10], ["Cobweb", 20]]},
	{"result": "CorruptYoyo", "ingredients": [["DemoniteBar", 10]]},
	{"result": "CrimsonYoyo", "ingredients": [["CrimtaneBar", 10]]},
	{"result": "JungleYoyo", "ingredients": [["RichMahogany", 8], ["Stinger", 12], ["Vine", 1], ["JungleSpores", 9]]},
	{"result": "VortexDrill", "ingredients": [["FragmentVortex", 12], ["LunarBar", 10]]},
	{"result": "NebulaDrill", "ingredients": [["FragmentNebula", 12], ["LunarBar", 10]]},
	{"result": "SolarFlareDrill", "ingredients": [["FragmentSolar", 12], ["LunarBar", 10]]},
	{"result": "StardustDrill", "ingredients": [["FragmentStardust", 12], ["LunarBar", 10]]},
]

const DRILLS := ["VortexDrill", "NebulaDrill", "SolarFlareDrill", "StardustDrill"]
const CHAINSAWS := ["VortexChainsaw", "NebulaChainsaw", "SolarFlareChainsaw", "StardustChainsaw"]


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
	for dy in range(4, 30):
		var cell := base + offset + Vector3i(0, dy, 0)
		if int(world.GetVoxelModel(cell)) == 0:
			return cell
	return base + offset + Vector3i(0, 14, 0)


func test_whips_yoyos_lunar_drills_chainsaws_icons_recipes_and_powers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Vanilla names, imported original icons and inventory registration for all 24 items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact 19 recipes: craft with precise ingredients, consume all, fail when short.
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var expected_amount := int(recipe.get("amount", 1))
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result count").is_equal(expected_amount)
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
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()

	# Lunar pillar drills (pick 225) deal pickPower / 4 = 56 to Adamantite Ore (requires 150),
	# so two hits are needed under vanilla 100-point accumulation.
	var tool = world.Terrain.get_voxel_tool()
	for drill_id in DRILLS:
		var cell := _air_cell(world, player, Vector3i(-5 - (int(ICONS[drill_id]) % 9), 0, -5))
		tool.value = int(world.GetBlockModel("AdamantiteOre")); tool.do_box(cell, cell)
		await get_tree().process_frame
		assert_bool(player.HitVoxelWithTool(cell, str(drill_id))).override_failure_message(
			str(drill_id) + " (pick 225) first hit should crack Adamantite Ore").is_false()
		assert_bool(player.HitVoxelWithTool(cell, str(drill_id))).override_failure_message(
			str(drill_id) + " (pick 225) second hit should break Adamantite Ore").is_true()
		assert_int(int(world.GetVoxelModel(cell))).is_equal(0)

	# Lunar pillar chainsaws (axe 27 -> int(32.4)=32) chop tree trunks in 4 hits.
	for saw_id in CHAINSAWS:
		var cell := _air_cell(world, player, Vector3i(-15 - (int(ICONS[saw_id]) % 9), 0, -5))
		tool.value = int(world.GetBlockModel("Trunk")); tool.do_box(cell, cell)
		await get_tree().process_frame
		for _i in range(3):
			assert_bool(player.HitVoxelWithTool(cell, str(saw_id))).override_failure_message(
				str(saw_id) + " should crack a trunk before final hit").is_false()
		assert_bool(player.HitVoxelWithTool(cell, str(saw_id))).override_failure_message(
			str(saw_id) + " should chop a trunk on hit 4").is_true()
		assert_int(int(world.GetVoxelModel(cell))).is_equal(0)
	tool = null
	await Helper.dispose_world(self, world)
