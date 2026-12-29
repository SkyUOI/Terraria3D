extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-WILD-FLORA-HARVEST:
# - SkyBlueFlower cutout plant cutting yields SkyBlueFlower(1109) item (tile 227 drop).
# - JungleRose cutout plant (tile 61 frameX 108..126) yields JungleRose(208) at 1/20,
#   keeps Sickle Hay behavior, and JungleRose registers as a face accessory (fa=8).

var world: Node
var player: CharacterBody3D

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.PlantSeedRollOverrideForTest = 1
	player.SickleHayRollOverrideForTest = -1
	player.JungleRoseRollOverrideForTest = -1
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

func _stage_cell(offset: Vector3i) -> Vector3i:
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var cell := base + offset
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(cell.x, cell.y, cell.z), Vector3.ONE * 3.0)):
			break
		await get_tree().physics_frame
	tool.set_voxel(cell, 0)
	tool = null
	return cell

func _model(cell: Vector3i) -> int:
	var tool = world.Terrain.get_voxel_tool()
	var value = int(tool.get_voxel(cell))
	tool = null
	return value

func test_wild_flora_cut_drops_and_jungle_rose_accessory() -> void:
	await _spawn_world()

	# Item metadata/icon/locale registration for the newly sourced items.
	assert_bool(ResourceLoader.exists("res://resources/images/Item_208.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Item_1109.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Tiles_61.png")).is_true()
	var rose_name := str(TranslationServer.translate("Items.ItemName.JungleRose"))
	assert_bool(not rose_name.is_empty() and rose_name != "Items.ItemName.JungleRose" and not rose_name.contains("{$")).is_true()
	var flower_name := str(TranslationServer.translate("Items.ItemName.SkyBlueFlower"))
	assert_bool(not flower_name.is_empty() and flower_name != "Items.ItemName.SkyBlueFlower" and not flower_name.contains("{$")).is_true()

	# 1. Cutting SkyBlueFlower yields the dye flower item via MineVoxelAt.
	var sky_model := int(world.GetBlockModel("SkyBlueFlower"))
	var rose_model := int(world.GetBlockModel("JungleRose"))
	assert_bool(sky_model > 0).override_failure_message("SkyBlueFlower block model missing").is_true()
	assert_bool(rose_model > 0).override_failure_message("JungleRose block model missing").is_true()
	var sky_cell := await _stage_cell(Vector3i(0, 5, 0))
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(sky_cell, sky_model)
	tool = null
	player.ClearMainInventory()
	assert_bool(player.MineVoxelAt(sky_cell, false)).override_failure_message("SkyBlueFlower cut should succeed").is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(_model(sky_cell)).is_equal(0)
	assert_int(player.CountInventoryItem("SkyBlueFlower")).override_failure_message(
		"Cutting SkyBlueFlower should drop SkyBlueFlower item").is_equal(1)
	assert_int(player.CountInventoryItem("Seed")).is_equal(0)
	assert_int(player.CountInventoryItem("Hay")).is_equal(0)

	# Sickle keeps its existing Hay branch while also granting the dye flower item.
	player.ClearMainInventory()
	player.GiveItem("Sickle", 1)
	assert_bool(player.SelectItemById("Sickle")).is_true()
	player.SickleHayRollOverrideForTest = 0
	var sky_sickle := await _stage_cell(Vector3i(0, 5, 0))
	tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(sky_sickle, sky_model)
	tool = null
	assert_bool(player.MineVoxelAt(sky_sickle, false)).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("SkyBlueFlower")).is_equal(1)
	assert_int(player.CountInventoryItem("Hay")).is_equal(1)

	# 2. JungleRose 1/20 roll: miss on roll 1..19, success on roll 0.
	player.ClearMainInventory()
	player.PlantSeedRollOverrideForTest = 1
	player.SickleHayRollOverrideForTest = -1
	player.JungleRoseRollOverrideForTest = 17
	var rose_cell := await _stage_cell(Vector3i(2, 5, 0))
	tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(rose_cell, rose_model)
	tool = null
	assert_bool(player.MineVoxelAt(rose_cell, false)).override_failure_message("JungleRose cut should succeed").is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(_model(rose_cell)).is_equal(0)
	assert_int(player.CountInventoryItem("JungleRose")).override_failure_message(
		"JungleRose roll 17 must not drop the item").is_equal(0)
	assert_int(player.CountInventoryItem("Hay")).is_equal(0)
	assert_int(player.CountInventoryItem("Seed")).is_equal(0)

	player.JungleRoseRollOverrideForTest = 0
	var rose_success := await _stage_cell(Vector3i(2, 5, 0))
	tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(rose_success, rose_model)
	tool = null
	assert_bool(player.MineVoxelAt(rose_success, false)).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("JungleRose")).override_failure_message(
		"JungleRose roll 0 must drop exactly one item").is_equal(1)

	# Sickle tile 61 jungle plants drop Hay and keep the 1/20 JungleRose roll.
	player.ClearMainInventory()
	player.GiveItem("Sickle", 1)
	assert_bool(player.SelectItemById("Sickle")).is_true()
	player.SickleHayRollOverrideForTest = 0
	player.JungleRoseRollOverrideForTest = 0
	var rose_sickle := await _stage_cell(Vector3i(2, 5, 0))
	tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(rose_sickle, rose_model)
	tool = null
	assert_bool(player.MineVoxelAt(rose_sickle, false)).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("JungleRose")).is_equal(1)
	assert_int(player.CountInventoryItem("Hay")).is_equal(1)

	# 3. JungleRose equips as a face accessory and renders via fa=8 catalog slot.
	assert_bool(player.EquipAccessory("JungleRose")).override_failure_message(
		"JungleRose must equip into accessory slot").is_true()
	assert_int(player.CountInventoryItem("JungleRose")).is_equal(0)
	player.GiveItem("JungleRose", 1)
	assert_bool(player.EquipAccessory("JungleRose")).override_failure_message(
		"JungleRose cannot be equipped twice").is_false()
	await Helper.dispose_world(self, world)
