extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"EbonwoodSword": 653,
	"EbonwoodHammer": 654,
	"EbonwoodBow": 655,
	"RichMahoganySword": 656,
	"RichMahoganyHammer": 657,
	"RichMahoganyBow": 658,
	"PearlwoodSword": 659,
	"PearlwoodHammer": 660,
	"PearlwoodBow": 661,
	"ShadewoodSword": 921,
	"ShadewoodHammer": 922,
	"ShadewoodBow": 923,
	"PalmWoodSword": 2517,
	"PalmWoodHammer": 2516,
	"PalmWoodBow": 2515,
	"BorealWoodSword": 2745,
	"BorealWoodHammer": 2746,
	"BorealWoodBow": 2747,
	"PlatinumBow": 3480,
	"PlatinumHammer": 3481,
	"PlatinumAxe": 3482,
	"PlatinumShortsword": 3483,
	"PlatinumBroadsword": 3484,
	"PlatinumPickaxe": 3485,
	"TungstenBow": 3486,
	"TungstenHammer": 3487,
	"TungstenAxe": 3488,
	"TungstenShortsword": 3489,
	"TungstenBroadsword": 3490,
	"TungstenPickaxe": 3491,
	"LeadBow": 3492,
	"LeadHammer": 3493,
	"LeadAxe": 3494,
	"LeadShortsword": 3495,
	"LeadBroadsword": 3496,
	"LeadPickaxe": 3497,
	"TinBow": 3498,
	"TinHammer": 3499,
	"TinAxe": 3500,
	"TinShortsword": 3501,
	"TinBroadsword": 3502,
	"TinPickaxe": 3503,
}

const RECIPES := [
	{"result": "EbonwoodSword", "ingredients": [["Ebonwood", 7]]},
	{"result": "EbonwoodHammer", "ingredients": [["Ebonwood", 8]]},
	{"result": "EbonwoodBow", "ingredients": [["Ebonwood", 10]]},
	{"result": "RichMahoganySword", "ingredients": [["RichMahogany", 7]]},
	{"result": "RichMahoganyHammer", "ingredients": [["RichMahogany", 8]]},
	{"result": "RichMahoganyBow", "ingredients": [["RichMahogany", 10]]},
	{"result": "PearlwoodSword", "ingredients": [["Pearlwood", 7]]},
	{"result": "PearlwoodHammer", "ingredients": [["Pearlwood", 8]]},
	{"result": "PearlwoodBow", "ingredients": [["Pearlwood", 10]]},
	{"result": "ShadewoodSword", "ingredients": [["Shadewood", 7]]},
	{"result": "ShadewoodHammer", "ingredients": [["Shadewood", 8]]},
	{"result": "ShadewoodBow", "ingredients": [["Shadewood", 10]]},
	{"result": "PalmWoodSword", "ingredients": [["PalmWood", 7]]},
	{"result": "PalmWoodHammer", "ingredients": [["PalmWood", 8]]},
	{"result": "PalmWoodBow", "ingredients": [["PalmWood", 10]]},
	{"result": "BorealWoodSword", "ingredients": [["BorealWood", 7]]},
	{"result": "BorealWoodHammer", "ingredients": [["BorealWood", 8]]},
	{"result": "BorealWoodBow", "ingredients": [["BorealWood", 10]]},
	{"result": "PlatinumBow", "ingredients": [["PlatinumBar", 7]]},
	{"result": "PlatinumHammer", "ingredients": [["PlatinumBar", 8], ["Wood", 3]]},
	{"result": "PlatinumAxe", "ingredients": [["PlatinumBar", 8], ["Wood", 3]]},
	{"result": "PlatinumShortsword", "ingredients": [["PlatinumBar", 6]]},
	{"result": "PlatinumBroadsword", "ingredients": [["PlatinumBar", 8]]},
	{"result": "PlatinumPickaxe", "ingredients": [["PlatinumBar", 10], ["Wood", 4]]},
	{"result": "TungstenBow", "ingredients": [["TungstenBar", 7]]},
	{"result": "TungstenHammer", "ingredients": [["TungstenBar", 8], ["Wood", 3]]},
	{"result": "TungstenAxe", "ingredients": [["TungstenBar", 8], ["Wood", 3]]},
	{"result": "TungstenShortsword", "ingredients": [["TungstenBar", 6]]},
	{"result": "TungstenBroadsword", "ingredients": [["TungstenBar", 8]]},
	{"result": "TungstenPickaxe", "ingredients": [["TungstenBar", 10], ["Wood", 4]]},
	{"result": "LeadBow", "ingredients": [["LeadBar", 7]]},
	{"result": "LeadHammer", "ingredients": [["LeadBar", 8], ["Wood", 3]]},
	{"result": "LeadAxe", "ingredients": [["LeadBar", 8], ["Wood", 3]]},
	{"result": "LeadShortsword", "ingredients": [["LeadBar", 6]]},
	{"result": "LeadBroadsword", "ingredients": [["LeadBar", 8]]},
	{"result": "LeadPickaxe", "ingredients": [["LeadBar", 10], ["Wood", 3]]},
	{"result": "TinBow", "ingredients": [["TinBar", 7]]},
	{"result": "TinHammer", "ingredients": [["TinBar", 8], ["Wood", 3]]},
	{"result": "TinAxe", "ingredients": [["TinBar", 6], ["Wood", 3]]},
	{"result": "TinShortsword", "ingredients": [["TinBar", 5]]},
	{"result": "TinBroadsword", "ingredients": [["TinBar", 6]]},
	{"result": "TinPickaxe", "ingredients": [["TinBar", 8], ["Wood", 4]]},
]

const BOWS := ["EbonwoodBow", "RichMahoganyBow", "PearlwoodBow", "ShadewoodBow", "PalmWoodBow", "BorealWoodBow", "PlatinumBow", "TungstenBow", "LeadBow", "TinBow"]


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


func test_wood_altore_gear_icons_recipes_tool_gates_and_bows() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Names, original icons and inventory registration for all 42 items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact 42 recipes: craft with exact ingredients, fail when one ingredient is short.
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
	var tin_cell := _air_cell(world, player, Vector3i(-5, 0, -5))
	tool.value = int(world.GetBlockModel("Meteorite"))
	tool.do_box(tin_cell, tin_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(tin_cell, "TinPickaxe")).override_failure_message(
		"Tin Pickaxe (35) must not mine Meteorite (requires 50)").is_false()
	assert_bool(player.HitVoxelWithTool(tin_cell, "LeadPickaxe")).override_failure_message(
		"Lead Pickaxe (43) must not mine Meteorite (requires 50)").is_false()
	assert_bool(player.HitVoxelWithTool(tin_cell, "TungstenPickaxe")).override_failure_message(
		"Tungsten Pickaxe (50) first hit should crack Meteorite").is_false()
	assert_str(str(world.GetVoxelBlockId(tin_cell))).is_equal("Meteorite")
	assert_bool(player.HitVoxelWithTool(tin_cell, "TungstenPickaxe")).override_failure_message(
		"Tungsten Pickaxe (50) second hit should break Meteorite").is_true()
	assert_int(int(world.GetVoxelModel(tin_cell))).is_equal(0)

	var plat_cell := _air_cell(world, player, Vector3i(-7, 0, -5))
	tool.value = int(world.GetBlockModel("Meteorite"))
	tool.do_box(plat_cell, plat_cell)
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(plat_cell, "PlatinumPickaxe")).override_failure_message(
		"Platinum Pickaxe (59) first hit should crack Meteorite").is_false()
	assert_bool(player.HitVoxelWithTool(plat_cell, "PlatinumPickaxe")).override_failure_message(
		"Platinum Pickaxe (59) second hit should break Meteorite").is_true()
	assert_int(int(world.GetVoxelModel(plat_cell))).is_equal(0)

	# Hammer power converts a full Stone block into a half block.
	var hammer_cell := _air_cell(world, player, Vector3i(-9, 0, -5))
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(hammer_cell, hammer_cell)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("EbonwoodHammer", 1)
	assert_bool(player.SelectItemById("EbonwoodHammer")).is_true()
	assert_bool(player.HitVoxelWithTool(hammer_cell, "EbonwoodHammer")).override_failure_message(
		"Ebonwood Hammer should pound a full Stone block").is_true()
	assert_int(int(world.GetVoxelShape(hammer_cell))).is_equal(1)

	var rich_hammer_cell := _air_cell(world, player, Vector3i(-11, 0, -5))
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(rich_hammer_cell, rich_hammer_cell)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("PlatinumHammer", 1)
	assert_bool(player.SelectItemById("PlatinumHammer")).is_true()
	assert_bool(player.HitVoxelWithTool(rich_hammer_cell, "PlatinumHammer")).override_failure_message(
		"Platinum Hammer should pound a full Stone block").is_true()
	assert_int(int(world.GetVoxelShape(rich_hammer_cell))).is_equal(1)
	tool = null
	await get_tree().process_frame

	# All 10 bows consume one Wooden Arrow and spawn a 3D ArrowProjectile.
	for bow_id in BOWS:
		player.ClearMainInventory()
		player.GiveItem(str(bow_id), 1)
		player.GiveItem("WoodenArrow", 5)
		assert_bool(player.SelectItemById(str(bow_id))).override_failure_message(
			"Could not select " + str(bow_id)).is_true()
		await get_tree().create_timer(0.20).timeout
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(int(player.CountInventoryItem("WoodenArrow"))).override_failure_message(
			str(bow_id) + " should consume one arrow per shot").is_equal(4)
		assert_bool(get_tree().get_nodes_in_group("arrow_projectile").size() >= 1).override_failure_message(
			str(bow_id) + " should spawn an ArrowProjectile").is_true()

	await Helper.dispose_world(self, world)
