extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-VINEROPE-CORDAGE-HARVEST:
# Vanilla WorldGen.KillTile_GetItemDrops case 52/62/382: cutting Vines has a 1/2
# chance to drop VineRope(2996) only when CordageGuide(3068) is equipped.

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
	player.VineCordageRollOverrideForTest = -1
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

func _place_vines(offset: Vector3i) -> Vector3i:
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var cell := base + offset
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(cell.x, cell.y, cell.z), Vector3.ONE * 3.0)):
			break
		await get_tree().physics_frame
	tool.set_voxel(cell, int(world.GetBlockModel("Vines")))
	tool = null
	return cell

func _model(cell: Vector3i) -> int:
	var tool = world.Terrain.get_voxel_tool()
	var value = int(tool.get_voxel(cell))
	tool = null
	return value

func test_vine_rope_needs_cordage_guide_and_half_roll() -> void:
	await _spawn_world()
	assert_bool(ResourceLoader.exists("res://resources/images/Tiles_52.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Item_2996.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Item_3068.png")).is_true()
	var rope_name := str(TranslationServer.translate("Items.ItemName.VineRope"))
	assert_bool(not rope_name.is_empty() and rope_name != "Items.ItemName.VineRope" and not rope_name.contains("{$")).is_true()
	var guide_name := str(TranslationServer.translate("Items.ItemName.CordageGuide"))
	assert_bool(not guide_name.is_empty() and guide_name != "Items.ItemName.CordageGuide" and not guide_name.contains("{$")).is_true()
	assert_bool(int(world.GetBlockModel("Vines")) > 0).override_failure_message("Vines block model missing").is_true()

	# 1. Without CordageGuide even roll 0 yields no VineRope.
	player.ClearMainInventory()
	player.VineCordageRollOverrideForTest = 0
	var cell0 := await _place_vines(Vector3i(0, 5, 0))
	assert_bool(player.MineVoxelAt(cell0, false)).override_failure_message("Cutting Vines should succeed").is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(_model(cell0)).is_equal(0)
	assert_int(player.CountInventoryItem("VineRope")).override_failure_message(
		"Vines must not drop VineRope without CordageGuide").is_equal(0)
	assert_int(player.CountInventoryItem("Seed")).is_equal(0)
	assert_int(player.CountInventoryItem("Hay")).is_equal(0)

	# 2. Equipping CordageGuide enables the vanilla 1/2 roll.
	player.GiveItem("CordageGuide", 1)
	assert_bool(player.SelectItemById("CordageGuide")).is_true()
	assert_bool(player.EquipAccessory("CordageGuide")).override_failure_message(
		"CordageGuide must equip as Accessory").is_true()
	assert_int(player.CountInventoryItem("CordageGuide")).is_equal(0)
	player.ClearMainInventory()
	player.VineCordageRollOverrideForTest = 1
	var cell_miss := await _place_vines(Vector3i(2, 5, 0))
	assert_bool(player.MineVoxelAt(cell_miss, false)).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(_model(cell_miss)).is_equal(0)
	assert_int(player.CountInventoryItem("VineRope")).override_failure_message(
		"CordageGuide roll 1 must fail the 1/2 VineRope drop").is_equal(0)
	player.VineCordageRollOverrideForTest = 0
	var cell_hit := await _place_vines(Vector3i(2, 5, 0))
	assert_bool(player.MineVoxelAt(cell_hit, false)).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("VineRope")).override_failure_message(
		"CordageGuide roll 0 must drop exactly one VineRope").is_equal(1)

	# 3. Sickle does not add Hay for tile 52 Vines, and still grants VineRope with guide.
	player.ClearMainInventory()
	player.VineCordageRollOverrideForTest = 0
	player.SickleHayRollOverrideForTest = 0
	var cell_sickle := await _place_vines(Vector3i(4, 5, 0))
	assert_bool(player.MineVoxelAt(cell_sickle, false)).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("VineRope")).is_equal(1)
	assert_int(player.CountInventoryItem("Hay")).is_equal(0)
	await Helper.dispose_world(self, world)
