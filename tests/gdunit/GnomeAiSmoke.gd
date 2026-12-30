extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_placed_garden_gnome() -> Node:
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "GardenGnome":
			return node
	return null

func _free_combat() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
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
	return 0.95

func _spawn_gnome(world: Node, pos: Vector3) -> Node:
	world.SpawnManager.SpawnMinion("Gnome", pos)
	var enemy := _find_enemy("Gnome")
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.velocity = Vector3.ZERO
		var ai_node = enemy.get_node_or_null("Ai")
		if ai_node != null:
			ai_node.set_physics_process(false)
			ai_node.set_process(false)
		enemy.global_position = pos
	return enemy

func _place_gnome(enemy: Node, x: float, z: float, floor_y: float, heading: Vector3) -> void:
	var half := _collider_half_height(enemy)
	enemy.global_position = Vector3(x, floor_y + half + 0.02, z)
	enemy.velocity = Vector3.ZERO
	enemy.ResetAi003FighterForTest(heading)

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _wait_for_ray_hit(world: Node, from: Vector3, to: Vector3, want_hit: bool,
		max_ms: int = 20000) -> bool:
	var deadline := Time.get_ticks_msec() + max_ms
	while Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
		var space: PhysicsDirectSpaceState3D = (world as Node3D).get_world_3d().direct_space_state
		var hit: Dictionary = space.intersect_ray(PhysicsRayQueryParameters3D.create(from, to))
		if (hit.size() > 0) == want_hit:
			return true
		await get_tree().create_timer(0.05).timeout
	return false

func test_gnome_day_petrification_into_garden_gnome_and_night_chase() -> void:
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
	world.SpawnManager.MaxSpawns = 200
	await _free_combat()

	# Build a flat high arena above the natural surface; open wind height and
	# clean 2x2 space for the GardenGnome furniture replacement.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 16, fy - 1, cz - 9), Vector3i(cx + 16, fy, cz + 9), stone)
	_fill_box(tool, Vector3i(cx - 16, fy + 1, cz - 9), Vector3i(cx + 16, fy + 8, cz + 9), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	var floor_ready := await _wait_for_ray_hit(world,
		Vector3(base_x, floor_y + 2.0, base_z),
		Vector3(base_x, floor_y - 1.0, base_z), true)
	assert_bool(floor_ready).override_failure_message(
		"Arena floor collision did not become ready.").is_true()

	# Day + open wind + solid ground + valid 2x2: Gnome petrifies into a
	# placed GardenGnome, credits Bestiary/banner kill and is removed.
	player.global_position = Vector3(base_x - 6.0, floor_y + 2.0, base_z)
	var day_gnome := _spawn_gnome(world, Vector3(base_x + 3.0, floor_y + 1.2, base_z + 1.0))
	assert_object(day_gnome).is_not_null()
	if day_gnome == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(day_gnome.IsAi003Fighter)).is_true()
	assert_bool(bool(day_gnome.Ai003HasGnome)).is_true()
	assert_float(float(day_gnome.Ai003BaseMaxSpeedPx)).is_equal_approx(2.5, 0.001)
	assert_bool(bool(day_gnome.Ai003DoorPushAllowed)).is_false()
	assert_bool(bool(day_gnome.Ai003DayDiscouragedImmune)).is_false()
	assert_int(int(day_gnome.Health.MaxHealth)).is_equal(25)
	assert_int(int(day_gnome.Health.Defense)).is_equal(0)
	assert_int(int(day_gnome.ContactDamage)).is_equal(10)
	assert_float(float(day_gnome.Health.KnockbackResistance)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(day_gnome.IsFlying)).is_false()
	var gnome_sprite = day_gnome.get_node_or_null("Hd2dSprite")
	assert_object(gnome_sprite).is_not_null()
	if gnome_sprite != null:
		assert_str(str(gnome_sprite.SpriteName)).is_equal("NPC_624")
		assert_int(int(gnome_sprite.TotalFrames)).is_equal(11)
	var model_count := 0
	for child in day_gnome.get_children():
		if str(child.name) == "Enemy3dModel":
			model_count += 1
	assert_int(model_count).is_equal(1)

	_place_gnome(day_gnome, base_x + 3.0, base_z + 1.0, floor_y, Vector3.LEFT)
	day_gnome.AdvanceAi003FighterForTest(1)
	assert_bool(bool(day_gnome.Ai003GnomePetrified)).override_failure_message(
		"Gnome should petrify during day in open wind on solid ground").is_true()
	assert_int(int(day_gnome.Health.CurrentHealth)).is_equal(0)
	assert_bool(day_gnome.is_queued_for_deletion()).is_true()
	var furniture := _find_placed_garden_gnome()
	assert_object(furniture).override_failure_message(
		"Gnome petrification must place a GardenGnome furniture").is_not_null()
	if furniture != null:
		assert_str(str(furniture.FurnitureId)).is_equal("GardenGnome")
		var furn_mesh = furniture.get_node_or_null("FurnitureModel")
		assert_object(furn_mesh).is_not_null()
		assert_bool(Vector2(furniture.global_position.x, furniture.global_position.z).distance_to(
			Vector2(base_x + 3.0, base_z + 1.0)) < 1.5).is_true()
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("Gnome"))).is_equal(1)
	assert_int(int(player.BannerKills("GnomeBanner"))).is_equal(1)
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_object(_find_enemy("Gnome")).is_null()

	# Night: no wind petrification; Gnome chases the player to the left at
	# accel .07, caps at 2.5 px/tick and never raises EncourageDespawn.
	world.DayCycleNode.SetMinutes(0.0)
	var night_gnome := _spawn_gnome(world, Vector3(base_x - 2.0, floor_y + 1.2, base_z - 2.0))
	assert_object(night_gnome).is_not_null()
	if night_gnome != null:
		_place_gnome(night_gnome, base_x - 2.0, base_z - 2.0, floor_y, Vector3.LEFT)
		player.global_position = night_gnome.global_position + Vector3(-4.0, 0.0, 0.0)
		var night_start: Vector3 = night_gnome.global_position
		night_gnome.AdvanceAi003FighterForTest(1)
		assert_str(str(night_gnome.TypeId)).is_equal("Gnome")
		assert_bool(bool(night_gnome.Ai003GnomePetrified)).is_false()
		assert_bool(night_gnome.is_queued_for_deletion()).is_false()
		assert_bool(bool(night_gnome.Ai003DespawnEncouraged)).is_false()
		assert_float(float(night_gnome.Ai003VelocityPx.x)).is_equal_approx(-0.07, 0.001)
		night_gnome.AdvanceAi003FighterForTest(45)
		assert_str(str(night_gnome.TypeId)).is_equal("Gnome")
		assert_bool(bool(night_gnome.Ai003GnomePetrified)).is_false()
		assert_float(float(night_gnome.Ai003VelocityPx.x)).is_equal_approx(-2.5, 0.02)
		assert_float(night_gnome.global_position.x).is_less(night_start.x - 0.4)

	await _free_combat()
	await Helper.dispose_world(self, world)
