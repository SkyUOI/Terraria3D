extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-LIFECRYSTAL-BOULDER-PROJECTILE:
# Vanilla WorldGen.KillTile case 665 spawns Projectile 1014: damage 70, knockback 10,
# AI_025 rolling boulder (gravity 0.3 px/tick², max fall 16, horizontal accel 0.05
# up to 7 px/tick, floor bounce 0.2 above 5 px/tick, side wall hit kills), 60 s life,
# 30 Dust ID 12 on kill and one Life Crystal (29) drop.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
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
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _place(tool, world: Node, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _furniture_at(world: Node, cell: Vector3i, item_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and str(node.FurnitureId) == item_id and node.VoxelPos == cell:
			return node
	return null

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _stage_corridor(world: Node, tool, origin: Vector3i, length: int) -> void:
	# Clear a long corridor and build a flat floor under the 2x2 boulder footprint
	# plus a solid wall on the left so vanilla wall sensing forces a +X roll.
	_clear_box(tool, origin, 12, -3, 8, 4)
	for x in range(origin.x - 2, origin.x + length):
		for z in range(origin.z - 2, origin.z + 3):
			_place(tool, world, Vector3i(x, origin.y - 1, z), "Stone")
	for y in range(origin.y, origin.y + 2):
		_place(tool, world, Vector3i(origin.x - 1, y, origin.z), "Stone")
		_place(tool, world, Vector3i(origin.x + length - 2, y, origin.z), "Stone")
	await get_tree().process_frame

func _place_boulder(player: CharacterBody3D, origin: Vector3i) -> Node:
	player.ClearMainInventory()
	player.GiveItem("LifeCrystalBoulder", 1)
	assert_bool(player.SelectItemById("LifeCrystalBoulder")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(origin)).override_failure_message(
		"LifeCrystalBoulder should place on its 2x2 support floor").is_true()
	await get_tree().process_frame
	return _furniture_at(player.get_parent(), origin, "LifeCrystalBoulder")

func _break_boulder(player: CharacterBody3D, origin: Vector3i) -> void:
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(origin, "Picksaw")).override_failure_message(
		"LifeCrystalBoulder should break").is_true()

func test_life_crystal_boulder_projectile_rolls_kills_on_wall_and_drops_life_crystal() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-6, 14, -4)
	await _stage_corridor(world, tool, origin, 12)
	var boulder := await _place_boulder(player, origin)
	assert_object(boulder).is_not_null()
	if boulder == null:
		await Helper.dispose_world(self, world)
		return
	var boulder_drops_before := _drop_total("LifeCrystalBoulder")
	var life_drops_before := _drop_total("LifeCrystal")
	_break_boulder(player, origin)
	assert_bool(not is_instance_valid(boulder) or boulder.is_queued_for_deletion()).is_true()
	# Vanilla KillTile_GetItemDrops case 665 returns dropItem 0: the placed boulder never
	# drops its item back, it only spawns Projectile 1014 (Check2x2).
	assert_int(_drop_total("LifeCrystalBoulder")).override_failure_message(
		"Broken LifeCrystalBoulder must not drop a LifeCrystalBoulder item").is_equal(boulder_drops_before)

	var projectiles := get_tree().get_nodes_in_group("life_crystal_boulder")
	assert_int(projectiles.size()).override_failure_message(
		"Breaking LifeCrystalBoulder should spawn one Projectile 1014").is_equal(1)
	if projectiles.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var projectile = projectiles[0]
	assert_int(int(projectile.Damage)).is_equal(70)
	assert_float(float(projectile.Knockback)).is_equal_approx(10.0, 0.001)
	assert_float(float(projectile.LifeSeconds)).is_equal_approx(60.0, 0.001)
	assert_str(str(projectile.SpriteName)).is_equal("Projectile_1014")
	assert_int(int(projectile.SpriteFrames)).is_equal(10)
	assert_int(int(projectile.SpriteRows)).is_equal(11)
	assert_float(float(projectile.SpriteFps)).is_equal_approx(10.0, 0.001)
	assert_float(float(projectile.GravityScale)).is_equal_approx(0.3 * 3600.0 * 0.03125 / 9.8, 0.001)
	assert_float(float(projectile.MaxFallSpeed)).is_equal_approx(30.0, 0.001)
	assert_float(float(projectile.TerrainBounceDamping)).is_equal_approx(0.2, 0.001)
	assert_float(float(projectile.TerrainBounceMinSpeedPx)).is_equal_approx(5.0, 0.001)
	assert_bool(bool(projectile.TerrainBounceStrictThreshold)).is_true()
	assert_bool(bool(projectile.KillOnSideTerrainHit)).is_true()
	assert_float(float(projectile.HorizontalRollAccelerationPx)).is_equal_approx(0.05, 0.001)
	assert_float(float(projectile.HorizontalRollMaxSpeedPx)).is_equal_approx(7.0, 0.001)
	assert_int(int(projectile.PierceRemaining)).is_greater(1000000)
	# Left wall forces +X; initial speed is 0.5 px/tick (0.9375 world/s).
	var start_vx := float(projectile.Velocity.x)
	assert_float(start_vx).is_equal_approx(0.5 * 0.03125 * 60.0, 0.001)
	assert_float(float(projectile.Velocity.z)).is_equal_approx(0.0, 0.001)

	# AI_025 accelerates horizontally while rolling, capped at 7 px/tick (13.125 world/s).
	var max_vx := 0.0
	for _i in range(45):
		await get_tree().physics_frame
		if not is_instance_valid(projectile) or projectile.is_queued_for_deletion():
			break
		max_vx = maxf(max_vx, float(projectile.Velocity.x))
	assert_bool(max_vx > start_vx + 1.0).override_failure_message(
		"Rolling boulder should accelerate horizontally (start=%.3f max=%.3f)" % [start_vx, max_vx]).is_true()
	assert_bool(max_vx <= 7.0 * 0.03125 * 60.0 + 0.01).is_true()

	# Side wall collision kills Projectile 1014 and drops one Life Crystal.
	var wall_hit := false
	for _i in range(240):
		await get_tree().physics_frame
		if not is_instance_valid(projectile) or projectile.is_queued_for_deletion():
			wall_hit = true
			break
	assert_bool(wall_hit).override_failure_message(
		"Rolling LifeCrystalBoulder should die when it hits the corridor wall").is_true()
	await get_tree().process_frame
	assert_int(_drop_total("LifeCrystal")).override_failure_message(
		"Projectile 1014 Kill should drop one Life Crystal").is_equal(life_drops_before + 1)
	assert_int(get_tree().get_nodes_in_group("magic_projectile_finish").size()).override_failure_message(
		"Projectile 1014 Kill should spawn vanilla Dust ID 12 burst").is_greater_equal(1)
	await Helper.dispose_world(self, world)

func test_life_crystal_boulder_projectile_deals_vanilla_70_damage_to_enemy() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-6, 14, 6)
	await _stage_corridor(world, tool, origin, 12)
	# Place a GreenSlime target centered at boulder rolling height, 4.5 tiles down +X.
	var target_local := Vector3(origin.x + 5.5, origin.y + 1.0, origin.z + 0.5)
	var target_pos: Vector3 = world.Terrain.to_global(target_local)
	world.SpawnManager.SpawnMinion("GreenSlime", target_pos)
	await get_tree().process_frame
	var enemy: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			enemy = node
			break
	assert_object(enemy).override_failure_message("GreenSlime target did not spawn").is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	enemy.set_physics_process(false)
	if enemy.has_node("Ai"):
		enemy.get_node("Ai").set_physics_process(false)
	enemy.Health.Defense = 0
	enemy.Health.MaxHealth = 100
	enemy.Health.CurrentHealth = 100
	var collider = enemy.HitCollider
	if collider != null and is_instance_valid(collider):
		enemy.global_position += target_pos - collider.global_position
	else:
		enemy.global_position = target_pos
	await get_tree().physics_frame

	var boulder := await _place_boulder(player, origin)
	assert_object(boulder).is_not_null()
	if boulder == null:
		await Helper.dispose_world(self, world)
		return
	_break_boulder(player, origin)
	var projectiles := get_tree().get_nodes_in_group("life_crystal_boulder")
	assert_int(projectiles.size()).is_equal(1)
	if projectiles.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var projectile = projectiles[0]
	var hit := false
	for _i in range(240):
		await get_tree().physics_frame
		if int(enemy.Health.CurrentHealth) < 100:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"LifeCrystalBoulder Projectile 1014 should roll into and damage GreenSlime").is_true()
	assert_int(100 - int(enemy.Health.CurrentHealth)).override_failure_message(
		"Projectile 1014 should deal vanilla 70 damage").is_equal(70)
	# Penetrate -1: boulder survives the NPC hit and keeps rolling until the wall.
	var survived_enemy := is_instance_valid(projectile) and not projectile.is_queued_for_deletion()
	assert_bool(survived_enemy).override_failure_message(
		"Pierce -1 LifeCrystalBoulder should continue after hitting an enemy").is_true()
	if is_instance_valid(projectile) and not projectile.is_queued_for_deletion():
		projectile.FinishProjectile()
	await Helper.dispose_world(self, world)
