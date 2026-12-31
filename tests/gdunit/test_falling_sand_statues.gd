extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-SAND-DESTROYS-PLACED-STATUES:
# Vanilla Projectile AI_010 destroys tiles 105 (Statues) and 665 (LifeCrystalBoulder)
# when a falling block overlaps them, dropping their item while continuing to fall.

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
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

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _furniture_at(world: Node, cell: Vector3i, item_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and str(node.FurnitureId) == item_id and node.VoxelPos == cell:
			return node
	return null

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _place_item(player: CharacterBody3D, cell: Vector3i, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(cell))

func test_falling_sand_destroys_placed_statue_and_lifecrystal_boulder() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-8, 2, 5)
	_clear_box(tool, base, 10, -2, 14, 2)
	var stone := int(world.GetBlockModel("Stone"))

	# Statue (vanilla tile 105, 2x3 footprint): sand destroys it on overlap and lands below.
	var statue_cell := base
	tool.set_voxel(statue_cell + Vector3i.DOWN, stone)
	tool.set_voxel(statue_cell + Vector3i.RIGHT + Vector3i.DOWN, stone)
	assert_bool(_place_item(player, statue_cell, "ArmorStatue")).override_failure_message(
		"ArmorStatue should place on 2-wide floor").is_true()
	var statue := _furniture_at(world, statue_cell, "ArmorStatue")
	assert_object(statue).is_not_null()
	if statue == null:
		await Helper.dispose_world(self, world)
		return
	var statue_drops_before := _drop_total("ArmorStatue")
	var sand_cell := statue_cell + Vector3i(0, 8, 0)
	assert_bool(_place_item(player, sand_cell, "SandBlock")).override_failure_message(
		"Sand should place above statue").is_true()
	var system: Node = world.get_node_or_null("FallingBlockSystem")
	if system == null:
		player.AdvanceFallingBlocksForTest(0)
		system = world.get_node("FallingBlockSystem")
	var destroyed_before := int(system.TotalSandfallDestroyedBlocks)
	player.AdvanceFallingBlocksForTest(600)
	assert_bool(not is_instance_valid(statue) or statue.is_queued_for_deletion()).override_failure_message(
		"Falling Sand should destroy placed Statue").is_true()
	assert_str(str(world.GetVoxelBlockId(statue_cell))).override_failure_message(
		"Sand should continue through destroyed Statue and land on its floor").is_equal("Sand")
	assert_int(_drop_total("ArmorStatue")).override_failure_message(
		"Destroyed Statue should drop one ArmorStatue").is_equal(statue_drops_before + 1)
	assert_int(int(system.TotalSandfallDestroyedBlocks)).is_equal(destroyed_before + 1)

	# LifeCrystalBoulder (vanilla tile 665, 2x2 footprint): same AI_010 destruction.
	var boulder_cell := base + Vector3i(5, 0, 0)
	tool.set_voxel(boulder_cell + Vector3i.DOWN, stone)
	tool.set_voxel(boulder_cell + Vector3i.RIGHT + Vector3i.DOWN, stone)
	assert_bool(_place_item(player, boulder_cell, "LifeCrystalBoulder")).override_failure_message(
		"LifeCrystalBoulder should place on 2-wide floor").is_true()
	var boulder := _furniture_at(world, boulder_cell, "LifeCrystalBoulder")
	assert_object(boulder).is_not_null()
	if boulder == null:
		await Helper.dispose_world(self, world)
		return
	var boulder_drops_before := _drop_total("LifeCrystalBoulder")
	assert_bool(_place_item(player, boulder_cell + Vector3i(0, 8, 0), "SandBlock")).is_true()
	var destroyed_before2 := int(system.TotalSandfallDestroyedBlocks)
	player.AdvanceFallingBlocksForTest(600)
	assert_bool(not is_instance_valid(boulder) or boulder.is_queued_for_deletion()).override_failure_message(
		"Falling Sand should destroy placed LifeCrystalBoulder").is_true()
	assert_str(str(world.GetVoxelBlockId(boulder_cell))).override_failure_message(
		"Sand should land in destroyed LifeCrystalBoulder cell").is_equal("Sand")
	# Vanilla KillTile_GetItemDrops case 665 returns dropItem 0: no LifeCrystalBoulder
	# item drop, only Projectile 1014 (Check2x2).
	assert_int(_drop_total("LifeCrystalBoulder")).override_failure_message(
		"Destroyed LifeCrystalBoulder must not drop its item").is_equal(boulder_drops_before)
	assert_int(int(system.TotalSandfallDestroyedBlocks)).is_equal(destroyed_before2 + 1)
	# Vanilla WorldGen.KillTile case 665: breaking the boulder also spawns Projectile 1014.
	var projectiles := get_tree().get_nodes_in_group("life_crystal_boulder")
	assert_int(projectiles.size()).override_failure_message(
		"Falling Sand breaking LifeCrystalBoulder should spawn Projectile 1014").is_equal(1)
	if projectiles.size() == 1:
		var projectile = projectiles[0]
		assert_int(int(projectile.Damage)).is_equal(70)
		assert_float(float(projectile.Knockback)).is_equal_approx(10.0, 0.001)
		assert_str(str(projectile.SpriteName)).is_equal("Projectile_1014")
		var life_drops_before := _drop_total("LifeCrystal")
		projectile.FinishProjectile()
		assert_int(_drop_total("LifeCrystal")).override_failure_message(
			"Projectile 1014 Kill should drop one LifeCrystal").is_equal(life_drops_before + 1)
	await Helper.dispose_world(self, world)
