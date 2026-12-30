extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"WarAxeoftheNight": 45,
	"TheBreaker": 104,
	"Flamarang": 119,
	"ThornChakram": 191,
	"BluePhaseblade": 198,
	"RedPhaseblade": 199,
	"GreenPhaseblade": 200,
	"PurplePhaseblade": 201,
	"WhitePhaseblade": 202,
	"YellowPhaseblade": 203,
	"OrangePhaseblade": 4258,
	"HallowJoustingLance": 4790,
	"Zenith": 4956,
	"Drax": 579,
	"ShroomiteDiggingClaw": 2176,
	"SpectreHamaxe": 1507,
	"LunarHamaxeSolar": 3522,
	"LunarHamaxeVortex": 3523,
	"LunarHamaxeNebula": 3524,
	"LunarHamaxeStardust": 3525,
}

const RECIPES := [
	{"result": "WarAxeoftheNight", "ingredients": [["DemoniteBar", 10]]},
	{"result": "TheBreaker", "ingredients": [["DemoniteBar", 10], ["ShadowScale", 5]]},
	{"result": "Flamarang", "ingredients": [["HellstoneBar", 10], ["EnchantedBoomerang", 1]]},
	{"result": "ThornChakram", "ingredients": [["JungleSpores", 6], ["Stinger", 9]]},
	{"result": "BluePhaseblade", "ingredients": [["MeteoriteBar", 15], ["Sapphire", 15]]},
	{"result": "RedPhaseblade", "ingredients": [["MeteoriteBar", 15], ["Ruby", 15]]},
	{"result": "GreenPhaseblade", "ingredients": [["MeteoriteBar", 15], ["Emerald", 15]]},
	{"result": "PurplePhaseblade", "ingredients": [["MeteoriteBar", 15], ["Amethyst", 15]]},
	{"result": "WhitePhaseblade", "ingredients": [["MeteoriteBar", 15], ["Diamond", 15]]},
	{"result": "YellowPhaseblade", "ingredients": [["MeteoriteBar", 15], ["Topaz", 15]]},
	{"result": "OrangePhaseblade", "ingredients": [["MeteoriteBar", 15], ["Amber", 15]]},
	{"result": "HallowJoustingLance", "ingredients": [["HallowedBar", 12]]},
	{"result": "Zenith", "ingredients": [["TerraBlade", 1], ["Meowmere", 1], ["StarWrath", 1], ["InfluxWaver", 1], ["TheHorsemansBlade", 1], ["Seedler", 1], ["Starfury", 1], ["BeeKeeper", 1], ["EnchantedSword", 1], ["CopperShortsword", 1]]},
	{"result": "Drax", "ingredients": [["HallowedBar", 18], ["SoulofFright", 1], ["SoulofMight", 1], ["SoulofSight", 1]]},
	{"result": "ShroomiteDiggingClaw", "ingredients": [["ShroomiteBar", 18]]},
	{"result": "SpectreHamaxe", "ingredients": [["SpectreBar", 18]]},
	{"result": "LunarHamaxeSolar", "ingredients": [["FragmentSolar", 14], ["LunarBar", 12]]},
	{"result": "LunarHamaxeVortex", "ingredients": [["FragmentVortex", 14], ["LunarBar", 12]]},
	{"result": "LunarHamaxeNebula", "ingredients": [["FragmentNebula", 14], ["LunarBar", 12]]},
	{"result": "LunarHamaxeStardust", "ingredients": [["FragmentStardust", 14], ["LunarBar", 12]]},
]

const HAMMER_TOOLS := ["SpectreHamaxe", "LunarHamaxeSolar", "LunarHamaxeVortex", "LunarHamaxeNebula", "LunarHamaxeStardust"]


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


func test_endgame_melee_tools_icons_recipes_and_powers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Vanilla names, imported original icons and inventory registration for all 20 items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact 20 recipes: craft with precise ingredients, consume all, fail when short.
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

	# War Axe of the Night (axe 15 -> int(18)=18, 6 hits) chops tree trunks.
	var axe_cell := _air_cell(world, player, Vector3i(-5, 0, -5))
	tool.value = int(world.GetBlockModel("Trunk")); tool.do_box(axe_cell, axe_cell)
	await get_tree().process_frame
	for _i in range(5):
		assert_bool(player.HitVoxelWithTool(axe_cell, "WarAxeoftheNight")).override_failure_message(
			"War Axe of the Night should crack a trunk before hit 6").is_false()
	assert_bool(player.HitVoxelWithTool(axe_cell, "WarAxeoftheNight")).override_failure_message(
		"War Axe of the Night should chop a trunk on hit 6").is_true()
	assert_int(int(world.GetVoxelModel(axe_cell))).is_equal(0)

	# The Breaker (hammer 55) pounds Stone; HammerVoxelAt uses the selected inventory item.
	var breaker_cell := _air_cell(world, player, Vector3i(-7, 0, -5))
	tool.value = int(world.GetBlockModel("Stone")); tool.do_box(breaker_cell, breaker_cell)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("TheBreaker", 1)
	assert_bool(player.SelectItemById("TheBreaker")).is_true()
	assert_bool(player.HitVoxelWithTool(breaker_cell, "TheBreaker")).override_failure_message(
		"The Breaker should pound Stone").is_true()
	assert_int(int(world.GetVoxelShape(breaker_cell))).is_equal(1)

	# Drax and Shroomite Digging Claw (pick 200, axe 22/25): Adamantite Ore takes
	# pickPower/4 = 50 per hit (2 hits); axe 22 -> 26/hit and axe 25 -> 30/hit (4 hits).
	for entry in [["Drax", 4], ["ShroomiteDiggingClaw", 4]]:
		var tool_id := str(entry[0])
		var trunk_hits := int(entry[1])
		var ore_cell := _air_cell(world, player, Vector3i(-9 - int(ICONS[tool_id]) % 7, 0, -5))
		tool.value = int(world.GetBlockModel("AdamantiteOre")); tool.do_box(ore_cell, ore_cell)
		await get_tree().process_frame
		assert_bool(player.HitVoxelWithTool(ore_cell, tool_id)).override_failure_message(
			tool_id + " (pick 200) first hit should crack Adamantite Ore (50/100)").is_false()
		assert_bool(player.HitVoxelWithTool(ore_cell, tool_id)).override_failure_message(
			tool_id + " (pick 200) second hit should break Adamantite Ore").is_true()
		assert_int(int(world.GetVoxelModel(ore_cell))).is_equal(0)
		var trunk_cell := _air_cell(world, player, Vector3i(-19 - int(ICONS[tool_id]) % 7, 0, -5))
		tool.value = int(world.GetBlockModel("Trunk")); tool.do_box(trunk_cell, trunk_cell)
		await get_tree().process_frame
		for _i in range(trunk_hits - 1):
			assert_bool(player.HitVoxelWithTool(trunk_cell, tool_id)).override_failure_message(
				tool_id + " axe should crack a trunk before final hit").is_false()
		assert_bool(player.HitVoxelWithTool(trunk_cell, tool_id)).override_failure_message(
			tool_id + " (axe) should chop a trunk on hit %d" % trunk_hits).is_true()
		assert_int(int(world.GetVoxelModel(trunk_cell))).is_equal(0)

	# Spectre Hamaxe and the four Lunar Hamaxes pound full Stone blocks into half blocks.
	for hammer_id in HAMMER_TOOLS:
		var cell := _air_cell(world, player, Vector3i(-25 - (int(ICONS[hammer_id]) % 9), 0, -5))
		tool.value = int(world.GetBlockModel("Stone")); tool.do_box(cell, cell)
		await get_tree().process_frame
		player.ClearMainInventory()
		player.GiveItem(str(hammer_id), 1)
		assert_bool(player.SelectItemById(str(hammer_id))).is_true()
		assert_bool(player.HitVoxelWithTool(cell, str(hammer_id))).override_failure_message(
			str(hammer_id) + " should pound Stone").is_true()
		assert_int(int(world.GetVoxelShape(cell))).is_equal(1)
	tool = null
	await Helper.dispose_world(self, world)
