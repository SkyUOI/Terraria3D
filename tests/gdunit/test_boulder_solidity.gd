extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-BOULDER-SOLIDITY:
# Vanilla Main.tileSolid[138/484/664/711/712/713/714/715/716] = true makes placed
# boulders solid 2x2 blocks, so the placed floor model must carry a full 2x2x1 collision
# body. Vanilla WorldGen.KillTile/Check2x2 breaks a disturbed 2x2 boulder into its rolling
# projectile (138 -> Projectile 99, 664 -> 1013, ...) and KillTile_GetItemDrops returns
# dropItem 0 for every TileID.Sets.Boulders tile, so the Boulder item is never dropped.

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

func _stage_floor(world: Node, tool, origin: Vector3i) -> void:
	for x in range(origin.x - 8, origin.x + 9):
		for z in range(origin.z - 4, origin.z + 5):
			for y in range(origin.y - 2, origin.y + 8):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, origin.y - 1, z), int(world.GetBlockModel("Stone")))
	await get_tree().process_frame

func _place_boulder(world: Node, player: CharacterBody3D, origin: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).is_true()
	assert_bool(player.PlaceSelectedBlockAt(origin)).override_failure_message(
		"%s should place on its 2x2 support floor" % item_id).is_true()
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and node.get_parent() == world and \
				str(node.FurnitureId) == item_id and node.VoxelPos == origin:
			return node
	return null

func _assert_solid_boulder_body(boulder: Node, label: String) -> void:
	var body: Node = boulder.get_node_or_null("BoulderBody")
	assert_object(body).override_failure_message("%s missing BoulderBody collision" % label).is_not_null()
	if body == null:
		return
	assert_bool(body is StaticBody3D).override_failure_message("%s BoulderBody must be StaticBody3D" % label).is_true()
	assert_int(body.get_child_count()).is_equal(1)
	var shape_node: Node = body.get_child(0)
	assert_bool(shape_node is CollisionShape3D).is_true()
	var shape = shape_node.shape
	assert_bool(shape is BoxShape3D).is_true()
	var size: Vector3 = shape.size
	# 2x2 tiles wide/tall, one tile deep, centered on the floor-model origin.
	assert_float(size.x).is_equal_approx(size.y, 0.001)
	assert_float(size.x).is_equal_approx(size.z * 2.0, 0.001)
	assert_float(size.x).is_greater(0.2)
	assert_bool(not shape_node.disabled).is_true()
	assert_float(body.position.y).is_equal_approx(size.y * 0.5, 0.001)

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func test_boulder_has_solid_2x2_collision_body() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-6, 12, 6)
	await _stage_floor(world, tool, origin)
	var boulder := await _place_boulder(world, player, origin, "Boulder")
	assert_object(boulder).override_failure_message("Placed Boulder node missing").is_not_null()
	if boulder != null:
		_assert_solid_boulder_body(boulder, "Boulder")
		# The collision body must actually exist in the physics space at the 2x2 volume.
		var from: Vector3 = world.Terrain.to_global(Vector3(origin.x + 1.0, origin.y + 1.0, origin.z + 3.0))
		var to: Vector3 = world.Terrain.to_global(Vector3(origin.x + 1.0, origin.y + 1.0, origin.z + 0.1))
		var query := PhysicsRayQueryParameters3D.create(from, to)
		query.collide_with_areas = false
		var hit: Dictionary = world.get_world_3d().direct_space_state.intersect_ray(query)
		assert_bool(hit.has("collider")).override_failure_message(
			"Boulder collision body was not hit by physics ray").is_true()
		if hit.has("collider"):
			assert_object(hit["collider"]).is_same(boulder.get_node("BoulderBody"))
		# Every TileID.Sets.Boulders placed model shares the same solid tile rule.
		var variants := ["BouncyBoulder", "LifeCrystalBoulder", "RainbowBoulder", "Poulder", "LavaBoulder", "SpiderBoulder", "Ghoulder", "RollingCactus"]
		for i in range(variants.size()):
			var variant: String = variants[i]
			var variant_origin := origin + Vector3i(4, 0, -3 + i)
			var variant_node := await _place_boulder(world, player, variant_origin, variant)
			assert_object(variant_node).override_failure_message("%s placement missing" % variant).is_not_null()
			if variant_node != null:
				_assert_solid_boulder_body(variant_node, variant)
	tool = null
	await Helper.dispose_world(self, world)

func test_mined_boulder_rolls_and_never_drops_boulder_item() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-6, 12, 6)
	await _stage_floor(world, tool, origin)
	var boulder := await _place_boulder(world, player, origin, "Boulder")
	assert_object(boulder).override_failure_message("Placed Boulder node missing").is_not_null()
	if boulder == null:
		tool = null
		await Helper.dispose_world(self, world)
		return
	var drops_before := _drop_total("Boulder")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(origin, "Picksaw")).override_failure_message(
		"Boulder should break under a Picksaw hit").is_true()
	assert_bool(not is_instance_valid(boulder) or boulder.is_queued_for_deletion()).is_true()
	# Vanilla KillTile_GetItemDrops case 138: no item drop.
	assert_int(_drop_total("Boulder")).override_failure_message(
		"Broken boulder must not drop the Boulder item").is_equal(drops_before)
	# Vanilla Check2x2 case 138: spawns Projectile 99 at the 2x2 center.
	var projectiles := 0
	var spawned: Node = null
	for node in get_tree().get_nodes_in_group("rock_golem_boulder"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			projectiles += 1
			spawned = node
	assert_int(projectiles).override_failure_message(
		"Breaking Boulder should spawn one Projectile 99").is_equal(1)
	if spawned != null:
		assert_int(int(spawned.Damage)).is_equal(70)
		assert_float(float(spawned.Knockback)).is_equal_approx(10.0, 0.001)
		assert_bool(spawned.is_in_group("boulder_projectile")).is_true()
	tool = null
	await Helper.dispose_world(self, world)

func test_boulder_losing_support_rolls_and_does_not_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-6, 12, 6)
	await _stage_floor(world, tool, origin)
	var boulder := await _place_boulder(world, player, origin, "Boulder")
	assert_object(boulder).override_failure_message("Placed Boulder node missing").is_not_null()
	var drops_before := _drop_total("Boulder")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	# Remove one support column: vanilla Check2x2 framing collapses the 2x2 boulder and
	# spawns Projectile 99 without dropping the item.
	assert_bool(player.HitVoxelWithTool(origin + Vector3i.DOWN, "Picksaw")).override_failure_message(
		"Stone support under Boulder should break").is_true()
	assert_bool(not is_instance_valid(boulder) or boulder.is_queued_for_deletion()).is_true()
	assert_int(_drop_total("Boulder")).override_failure_message(
		"Unsupported boulder must not drop the Boulder item").is_equal(drops_before)
	var projectiles := 0
	for node in get_tree().get_nodes_in_group("boulder_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			projectiles += 1
	assert_int(projectiles).override_failure_message(
		"Unsupported Boulder should spawn a rolling boulder projectile").is_greater_equal(1)
	tool = null
	await Helper.dispose_world(self, world)

func test_boulder_finish_cues_use_canonical_legacy_npc_names() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-6, 12, 6)
	await _stage_floor(world, tool, origin)
	for spec in [
		["SpiderBoulder", "Projectile_1054", "NPC_Hit_29", 0.5],
		["Ghoulder", "Projectile_1055", "NPC_Killed_6", 1.0],
	]:
		var item_id: String = spec[0]
		var sprite: String = spec[1]
		var cue: String = spec[2]
		var expected_volume: float = spec[3]
		var boulder := await _place_boulder(world, player, origin, item_id)
		assert_object(boulder).override_failure_message(
			"Placed %s node missing" % item_id).is_not_null()
		if boulder == null:
			continue
		player.ClearMainInventory()
		player.GiveItem("Picksaw", 1)
		assert_bool(player.SelectItemById("Picksaw")).is_true()
		assert_bool(player.HitVoxelWithTool(origin, "Picksaw")).override_failure_message(
			"%s should break under a Picksaw hit" % item_id).is_true()
		var projectile: Node = null
		for node in get_tree().get_nodes_in_group("boulder_projectile"):
			if is_instance_valid(node) and not node.is_queued_for_deletion() and \
					str(node.SpriteName) == sprite:
				projectile = node
				break
		assert_object(projectile).override_failure_message(
			"%s break should spawn %s" % [item_id, sprite]).is_not_null()
		if projectile != null:
			var projectile_pos: Vector3 = projectile.global_position
			var spatial_before := int(sm.SpatialPlayedCount)
			projectile.FinishProjectile()
			assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before + 1)
			assert_str(str(sm.LastSpatialSound)).override_failure_message(
				"%s finish cue should resolve %s, got %s" % [
					item_id, cue, str(sm.LastSpatialSound)]).is_equal(cue)
			assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(projectile_pos))).is_true()
			assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(expected_volume, 0.0001)
			assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
		for node in get_tree().get_nodes_in_group("boulder_projectile"):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
		await get_tree().process_frame
	tool = null
	await Helper.dispose_world(self, world)

func test_boulder_variants_spawn_vanilla_rolling_projectiles_without_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-6, 12, 6)
	await _stage_floor(world, tool, origin)
	# Bouncy Boulder 664 -> Projectile 1013 (damage 70, knockback 10).
	var bouncy := await _place_boulder(world, player, origin, "BouncyBoulder")
	assert_object(bouncy).override_failure_message("Placed BouncyBoulder node missing").is_not_null()
	if bouncy != null:
		var bouncy_drops := _drop_total("BouncyBoulder")
		player.ClearMainInventory()
		player.GiveItem("Picksaw", 1)
		assert_bool(player.SelectItemById("Picksaw")).is_true()
		assert_bool(player.HitVoxelWithTool(origin, "Picksaw")).is_true()
		assert_int(_drop_total("BouncyBoulder")).override_failure_message(
			"Broken bouncy boulder must not drop its item").is_equal(bouncy_drops)
		var projectile: Node = null
		for node in get_tree().get_nodes_in_group("boulder_projectile"):
			if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_1013":
				projectile = node
				break
		assert_object(projectile).override_failure_message(
			"BouncyBoulder break should spawn Projectile 1013").is_not_null()
		if projectile != null:
			assert_int(int(projectile.Damage)).is_equal(70)
			assert_float(float(projectile.Knockback)).is_equal_approx(10.0, 0.001)
			assert_float(float(projectile.LifeSeconds)).is_equal_approx(60.0, 0.001)
	tool = null
	await Helper.dispose_world(self, world)
