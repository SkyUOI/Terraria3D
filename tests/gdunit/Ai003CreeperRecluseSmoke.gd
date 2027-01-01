extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_projectile_472() -> Node:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_472":
			return node
	return null

func _clear_hazards() -> void:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _collider_half_height(enemy: Node) -> float:
	var collider_node = enemy.get_node_or_null("HitCollider")
	if collider_node != null and collider_node.shape != null:
		var shape = collider_node.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.625

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _place(enemy: Node, x: float, z: float, floor_y: float, heading: Vector3) -> void:
	enemy.global_position = Vector3(x, floor_y + _collider_half_height(enemy) + 0.02, z)
	enemy.velocity = Vector3.ZERO
	enemy.ResetAi003FighterForTest(heading)

func _place_walls_around(world: Node, enemy: Node) -> Array:
	# Vanilla NPCCanStickToWalls counts tile.wall > 0 in the 3x3 XY grid around
	# center. In this 3D wall-face model a wall in an air cell is a face opening
	# into that cell, so place one face per cell in the enemy's 3x3 XY plane.
	var center := Vector3i(
		floori(enemy.global_position.x / 0.5),
		floori(enemy.global_position.y / 0.5),
		floori(enemy.global_position.z / 0.5))
	var keys: Array = []
	for dx in range(-1, 2):
		for dy in range(-1, 2):
			var air_cell := center + Vector3i(dx, dy, 0)
			var solid_cell := air_cell - Vector3i.UP
			world.Walls.PlaceWall(solid_cell, Vector3i.UP, "WoodWall")
			keys.append([solid_cell, Vector3i.UP])
	return keys

func test_ai003_creeper_recluse_ground_forms_stats_wall_toggle_and_projectile_472() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	await _clear_hazards()
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_472.png")).override_failure_message(
		"missing vanilla Projectile_472.png").is_true()

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 24.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 22, fy - 1, cz - 12), Vector3i(cx + 22, fy, cz + 12), stone)
	_fill_box(tool, Vector3i(cx - 22, fy + 1, cz - 12), Vector3i(cx + 22, fy + 8, cz + 12), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y

	var roster := [
		{
			"id": "BlackRecluse", "npc": 163, "sprite": "NPC_163", "frames": 8,
			"hp": 350, "def": 40, "dmg": 90, "speed": 2.0,
			"door": false, "day_immune": false, "dont_starve": true, "shot": true,
			"wall_id": "BlackRecluseWall", "wall_sprite": "NPC_238", "wall_frames": 4,
			"wall_hp": 350, "wall_def": 40, "wall_dmg": 100,
		},
		{
			"id": "WallCreeper", "npc": 164, "sprite": "NPC_164", "frames": 5,
			"hp": 80, "def": 10, "dmg": 30, "speed": 1.5,
			"door": false, "day_immune": false, "dont_starve": true, "shot": false,
			"wall_id": "WallCreeperWall", "wall_sprite": "NPC_164", "wall_frames": 5,
			"wall_hp": 80, "wall_def": 10, "wall_dmg": 30,
		},
		{
			"id": "JungleCreeper", "npc": 236, "sprite": "NPC_236", "frames": 5,
			"hp": 400, "def": 28, "dmg": 100, "speed": 2.0,
			"door": true, "day_immune": false, "dont_starve": false, "shot": true,
			"wall_id": "JungleCreeperWall", "wall_sprite": "NPC_237", "wall_frames": 4,
			"wall_hp": 400, "wall_def": 28, "wall_dmg": 100,
		},
		{
			"id": "BloodCrawler", "npc": 239, "sprite": "NPC_239", "frames": 5,
			"hp": 60, "def": 8, "dmg": 30, "speed": 1.5,
			"door": false, "day_immune": true, "dont_starve": false, "shot": false,
			"wall_id": "BloodCrawlerWall", "wall_sprite": "NPC_240", "wall_frames": 4,
			"wall_hp": 60, "wall_def": 8, "wall_dmg": 30,
		},
	]
	var nodes := {}
	var arena_xs := [base_x - 6.0, base_x - 2.0, base_x + 2.0, base_x + 6.0]
	for i in range(roster.size()):
		var row: Dictionary = roster[i]
		var type_id: String = str(row["id"])
		var pos := Vector3(arena_xs[i], floor_y + 1.2, base_z)
		world.SpawnManager.SpawnMinion(type_id, pos)
		var enemy: Node = _find_enemy(type_id)
		assert_object(enemy).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		var ai_node = enemy.get_node_or_null("Ai")
		if ai_node != null:
			ai_node.set_physics_process(false)
			ai_node.set_process(false)
		enemy.global_position = pos
		assert_bool(bool(enemy.IsAi003Fighter)).override_failure_message(
			type_id + " should be AI_003 fighter").is_true()
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
			type_id + " HP").is_equal(int(row["hp"]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row["def"]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row["dmg"]))
		assert_float(float(enemy.Ai003BaseMaxSpeedPx)).is_equal_approx(float(row["speed"]), 0.001)
		assert_float(float(enemy.Ai003BaseAccelPx)).is_equal_approx(0.07, 0.001)
		assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_equal(bool(row["door"]))
		assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).is_equal(bool(row["day_immune"]))
		assert_bool(bool(enemy.Ai003DontStarveDayExempt)).is_equal(bool(row["dont_starve"]))
		assert_bool(bool(enemy.Ai003HasCreeperRecluseShot)).is_equal(bool(row["shot"]))
		assert_bool(bool(enemy.Ai003HasWallTransform)).is_true()
		assert_str(str(enemy.Ai003WallTransformTypeId)).is_equal(str(row["wall_id"]))
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(row["sprite"]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(row["frames"]))
		nodes[type_id] = enemy
	await get_tree().process_frame

	player.global_position = Vector3(base_x, floor_y + 1.2, base_z + 4.0)
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Without background walls the 3x3 wall-count rule (NPCCanStickToWalls >4)
	# blocks transform on open ground.
	for i in range(roster.size()):
		var row: Dictionary = roster[i]
		var type_id: String = str(row["id"])
		var enemy: Node = nodes.get(type_id)
		if enemy == null:
			continue
		_place(enemy, arena_xs[i], base_z, floor_y, Vector3.RIGHT)
		enemy.AdvanceAi003FighterForTest(1)
		assert_str(str(enemy.TypeId)).override_failure_message(
			type_id + " must stay ground form without nearby walls").is_equal(type_id)
		assert_int(int(enemy.Ai003WallTransforms)).is_equal(0)

	# Expert+ Wall Creeper 164 / Blood Crawler 239 never run the 472 branch.
	await _clear_hazards()
	world.SetWorldDifficulty("Expert")
	for entry in [[1, "WallCreeper"], [3, "BloodCrawler"]]:
		var no_shot: Node = nodes.get(entry[1])
		if no_shot == null:
			continue
		_place(no_shot, arena_xs[entry[0]], base_z, floor_y, Vector3.RIGHT)
		no_shot.SetAi003LocalAi1ForTest(12.0)
		no_shot.SetAi003LocalAi0ForTest(1000.0)
		no_shot.AdvanceAi003FighterForTest(1)
		assert_int(int(no_shot.Ai003CreeperRecluseShotsFired)).is_equal(0)
	world.SetWorldDifficulty("Classic")
	await _clear_hazards()

	# Add wall faces around each enemy; every 3x3 centered cell has a wall, so
	# the next grounded AI_003 tick transforms into its wall form.
	var wall_info := {}
	for i in range(roster.size()):
		var row: Dictionary = roster[i]
		var type_id: String = str(row["id"])
		var enemy: Node = nodes.get(type_id)
		if enemy == null:
			continue
		_place(enemy, arena_xs[i], base_z, floor_y, Vector3.RIGHT)
		wall_info[type_id] = _place_walls_around(world, enemy)
		await get_tree().process_frame
		enemy.Health.CurrentHealth = int(int(row["hp"]) / 2)
		enemy.AdvanceAi003FighterForTest(1)
		var wall_id: String = str(row["wall_id"])
		assert_str(str(enemy.TypeId)).override_failure_message(
			type_id + " should transform to " + wall_id).is_equal(wall_id)
		assert_bool(bool(enemy.IsAi003Fighter)).is_false()
		assert_bool(bool(enemy.IsWallCreeperAi040)).is_true()
		assert_bool(bool(enemy.IsFlying)).is_true()
		assert_int(int(enemy.Ai003WallTransforms)).is_equal(1)
		assert_float(float(enemy.WallCreeperLocalAi1)).is_equal(12.0)
		assert_int(int(enemy.Health.MaxHealth)).is_equal(int(row["wall_hp"]))
		assert_int(int(enemy.Health.CurrentHealth)).override_failure_message(
			wall_id + " should preserve life ratio").is_equal(int(int(row["wall_hp"]) / 2))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row["wall_def"]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row["wall_dmg"]))
		var wall_sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(wall_sprite).is_not_null()
		if wall_sprite != null:
			assert_str(str(wall_sprite.SpriteName)).is_equal(str(row["wall_sprite"]))
			assert_int(int(wall_sprite.TotalFrames)).is_equal(int(row["wall_frames"]))

	# Remove walls around BlackRecluseWall and advance with LocalAi1==0 ->
	# reverse Transform back to BlackRecluse form, preserving entity/life ratio.
	var recluse_wall: Node = nodes.get("BlackRecluse")
	if recluse_wall != null:
		var keys: Array = wall_info.get("BlackRecluse", [])
		for entry in keys:
			world.Walls.RemoveWall(entry[0], entry[1])
		await get_tree().process_frame
		recluse_wall.ResetWallCreeperStateForTest()
		recluse_wall.AdvanceWallCreeperForTest(1)
		assert_str(str(recluse_wall.TypeId)).override_failure_message(
			"BlackRecluseWall without walls should revert to BlackRecluse").is_equal("BlackRecluse")
		assert_bool(bool(recluse_wall.IsWallCreeperAi040)).is_false()
		assert_bool(bool(recluse_wall.IsAi003Fighter)).is_true()
		assert_int(int(recluse_wall.WallCreeperGroundTransforms)).is_equal(1)
		assert_float(float(recluse_wall.Ai003LocalAi1)).is_equal(12.0)
		assert_int(int(recluse_wall.Health.MaxHealth)).is_equal(350)
		assert_int(int(recluse_wall.Health.CurrentHealth)).is_equal(175)
		assert_int(int(recluse_wall.ContactDamage)).is_equal(90)

	# Expert Black Recluse ground form fires Projectile 472 at 8 px/tick with
	# GetAttackDamage_ForProjectiles(18,18) then HostileProjectileDamageMultiplier
	# Expert 2 => 36 damage, Venom 30..149 ticks, life 60 ticks.
	await _clear_hazards()
	if recluse_wall != null:
		world.SetWorldDifficulty("Expert")
		_place(recluse_wall, arena_xs[0], base_z, floor_y, Vector3.RIGHT)
		recluse_wall.SetAi003LocalAi1ForTest(12.0)
		recluse_wall.SetAi003LocalAi0ForTest(1000.0)
		player.global_position = Vector3(arena_xs[0] + 3.0, floor_y + 1.2, base_z)
		await get_tree().physics_frame
		await get_tree().physics_frame
		recluse_wall.AdvanceAi003FighterForTest(1)
		assert_int(int(recluse_wall.Ai003CreeperRecluseShotsFired)).override_failure_message(
			"Expert Black Recluse should fire one Projectile 472").is_equal(1)
		var spit: Node = _find_projectile_472()
		assert_object(spit).override_failure_message("Projectile_472 hazard was not spawned").is_not_null()
		if spit != null:
			assert_int(int(spit.Damage)).is_equal(36)
			assert_float(float(spit.LifeSeconds)).is_equal_approx(1.0, 0.01)
			assert_str(str(spit.HitBuffId)).is_equal("Venom")
			assert_float(float(spit.HitBuffDurationSeconds)).override_failure_message(
				"Venom duration should be 30..149 ticks = 0.5..2.48 s").is_between(0.49, 2.5)
			assert_float(float(spit.ArcGravity)).is_equal_approx(0.0, 0.0001)
			assert_float(spit.Velocity.length()).override_failure_message(
				"Projectile 472 speed should be 8 px/tick = 15 m/s").is_equal_approx(15.0, 0.05)
			assert_float(spit.Velocity.x).is_greater(0.0)


	await _clear_hazards()
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
