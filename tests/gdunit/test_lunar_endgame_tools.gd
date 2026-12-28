extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"VortexAxe": 2772,
	"VortexHammer": 2775,
	"VortexPickaxe": 2776,
	"NebulaAxe": 2777,
	"NebulaHammer": 2780,
	"NebulaPickaxe": 2781,
	"SolarFlareAxe": 2782,
	"SolarFlareHammer": 2785,
	"SolarFlarePickaxe": 2786,
	"StardustAxe": 3462,
	"StardustHammer": 3465,
	"StardustPickaxe": 3466,
	"SpectrePickaxe": 1506,
	"FossilPickaxe": 4059,
	"PickaxeAxe": 990,
}

const RECIPES := [
	{"result": "VortexPickaxe", "ingredients": [["FragmentVortex", 12], ["LunarBar", 10]]},
	{"result": "NebulaPickaxe", "ingredients": [["FragmentNebula", 12], ["LunarBar", 10]]},
	{"result": "SolarFlarePickaxe", "ingredients": [["FragmentSolar", 12], ["LunarBar", 10]]},
	{"result": "StardustPickaxe", "ingredients": [["FragmentStardust", 12], ["LunarBar", 10]]},
	{"result": "SpectrePickaxe", "ingredients": [["SpectreBar", 18]]},
	{"result": "FossilPickaxe", "ingredients": [["FossilOre", 12], ["Wood", 4]]},
	{"result": "PickaxeAxe", "ingredients": [["HallowedBar", 18], ["SoulofFright", 1], ["SoulofMight", 1], ["SoulofSight", 1]]},
]


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path): DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).is_true()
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
		if int(world.GetVoxelModel(cell)) == 0: return cell
	return base + offset + Vector3i(0, 12, 0)

func test_lunar_endgame_tools_icons_recipes_and_powers() -> void:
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
	var tool = world.Terrain.get_voxel_tool()
	var fcell := _air_cell(world, player, Vector3i(-5, 0, -5))
	tool.value = int(world.GetBlockModel("AdamantiteOre")); tool.do_box(fcell, fcell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(fcell, "FossilPickaxe")).override_failure_message("FossilPickaxe 55 must not mine AdamantiteOre 150").is_false()
	assert_str(str(world.GetVoxelBlockId(fcell))).is_equal("AdamantiteOre")
	# Adamantite Ore (tile 111) takes pickPower / 4: 225 -> 56 and 200 -> 50 per hit,
	# so every post-Plantera pickaxe needs two hits (vanilla 100-point accumulation).
	for pid in ["VortexPickaxe", "NebulaPickaxe", "SolarFlarePickaxe", "StardustPickaxe", "SpectrePickaxe", "PickaxeAxe"]:
		var cell := _air_cell(world, player, Vector3i(-7 - (ICONS[pid] % 9), 0, -5))
		tool.value = int(world.GetBlockModel("AdamantiteOre")); tool.do_box(cell, cell)
		await get_tree().process_frame
		assert_bool(player.HitVoxelWithTool(cell, pid)).override_failure_message(pid + " first hit should crack AdamantiteOre").is_false()
		assert_bool(player.HitVoxelWithTool(cell, pid)).override_failure_message(pid + " second hit should break AdamantiteOre").is_true()
		assert_int(int(world.GetVoxelModel(cell))).is_equal(0)
	for hid in ["VortexHammer", "NebulaHammer", "SolarFlareHammer", "StardustHammer"]:
		var cell := _air_cell(world, player, Vector3i(-11 - (ICONS[hid] % 9), 0, -5))
		tool.value = int(world.GetBlockModel("Stone")); tool.do_box(cell, cell)
		await get_tree().process_frame
		player.ClearMainInventory(); player.GiveItem(hid, 1)
		assert_bool(player.SelectItemById(hid)).is_true()
		assert_bool(player.HitVoxelWithTool(cell, hid)).override_failure_message(hid + " should pound block").is_true()
		assert_int(int(world.GetVoxelShape(cell))).is_equal(1)
	tool = null
	await Helper.dispose_world(self, world)
