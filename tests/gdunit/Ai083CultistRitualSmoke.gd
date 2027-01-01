extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_all_enemies(type_id: String) -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			result.append(node)
	return result

func _find_boss(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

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

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _place(enemy: Node, x: float, z: float, floor_y: float) -> void:
	enemy.global_position = Vector3(x, floor_y + _collider_half_height(enemy) + 0.02, z)
	enemy.velocity = Vector3.ZERO

func _freeze(enemy: Node) -> void:
	if enemy == null or not is_instance_valid(enemy):
		return
	enemy.set_physics_process(false)
	var ai_node = enemy.get_node_or_null("Ai")
	if ai_node != null:
		ai_node.set_physics_process(false)
		ai_node.set_process(false)

func test_ai083_tablet_devotee_cultist_ritual_state_machine() -> void:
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
	for boss in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(boss):
			boss.queue_free()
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
	assert_bool(ResourceLoader.exists("res://resources/images/NPC_437.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/NPC_438.png")).is_true()

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 30.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 26, fy - 1, cz - 10), Vector3i(cx + 26, fy, cz + 10), stone)
	_fill_box(tool, Vector3i(cx - 26, fy + 1, cz - 10), Vector3i(cx + 26, fy + 9, cz + 10), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	player.global_position = Vector3(base_x, floor_y + 1.2, base_z + 8.0)
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Spawn Mysterious Tablet 437 on the flat ritual floor.
	world.SpawnManager.SpawnMinion("CultistTablet", Vector3(base_x, floor_y + 1.2, base_z))
	var tablet: Node = _find_enemy("CultistTablet")
	assert_object(tablet).override_failure_message("Failed to spawn CultistTablet").is_not_null()
	if tablet == null:
		await Helper.dispose_world(self, world)
		return
	_freeze(tablet)
	_place(tablet, base_x, base_z, floor_y)
	assert_bool(bool(tablet.IsAi083Active)).is_true()
	assert_int(int(tablet.Ai083Kind)).is_equal(1) # Tablet
	assert_int(int(tablet.Health.MaxHealth)).is_equal(400)
	assert_int(int(tablet.Health.Defense)).is_equal(0)
	assert_int(int(tablet.ContactDamage)).is_equal(0)
	assert_bool(bool(tablet.IsFlying)).is_true()
	assert_bool(bool(tablet.DamageImmune)).override_failure_message(
		"Mysterious Tablet has vanilla dontTakeDamage=true").is_true()
	assert_object(tablet.get_node_or_null("Ai083TabletLight")).is_not_null()
	var tablet_sprite = tablet.get_node_or_null("Hd2dSprite")
	assert_object(tablet_sprite).is_not_null()
	if tablet_sprite != null:
		assert_str(str(tablet_sprite.SpriteName)).is_equal("NPC_437")
		assert_int(int(tablet_sprite.TotalFrames)).is_equal(4)

	# First AI_083 tick: CheckFloor finds 4 floor columns and spawns 2 Blue
	# Cultist Archers 379 at outer offsets and 2 Devotees 438 at inner ones.
	tablet.AdvanceAi083ForTest(1)
	assert_int(int(tablet.Ai083SpawnedCultists)).override_failure_message(
		"Tablet should spawn 4 ritual cultists").is_equal(4)
	assert_float(float(tablet.Ai083LocalAi3)).is_equal(1.0)
	assert_int(int(tablet.Ai083LinkedCultistsAlive)).is_equal(4)
	var archers: Array = _find_all_enemies("CultistArcherBlue")
	var devotees: Array = _find_all_enemies("CultistDevote")
	assert_int(archers.size()).is_equal(2)
	assert_int(devotees.size()).is_equal(2)
	for archer in archers:
		_freeze(archer)
		assert_bool(bool(archer.Ai083HasMaster)).override_failure_message(
			"Spawned archer should be linked to tablet").is_true()
	for devotee in devotees:
		_freeze(devotee)
		assert_bool(bool(devotee.IsAi083Active)).is_true()
		assert_int(int(devotee.Ai083Kind)).is_equal(2) # Devotee
		assert_bool(bool(devotee.Ai083HasMaster)).is_true()
		assert_int(int(devotee.Health.MaxHealth)).is_equal(400)
		assert_int(int(devotee.Health.Defense)).is_equal(0)
		assert_int(int(devotee.ContactDamage)).is_equal(0)
		assert_bool(bool(devotee.IsFlying)).is_false()
		var dev_sprite = devotee.get_node_or_null("Hd2dSprite")
		assert_object(dev_sprite).is_not_null()
		if dev_sprite != null:
			assert_str(str(dev_sprite.SpriteName)).is_equal("NPC_438")
			assert_int(int(dev_sprite.TotalFrames)).is_equal(4)
		devotee.AdvanceAi083ForTest(1)
		if devotee.global_position.x < tablet.global_position.x:
			assert_float(float(devotee.Ai083Direction)).is_equal(1.0)
		else:
			assert_float(float(devotee.Ai083Direction)).is_equal(-1.0)
		assert_float(float(devotee.Ai083Ai0)).is_equal(1.0)

	# Devotee hit notifies tablet LocalAi0 0->1; next tablet tick changes 1->2,
	# wakes devotees ai1=1 and releases archers from the linked-hit master.
	var hit_devotee: Node = devotees[0]
	hit_devotee.TriggerAi083JustHitForTest()
	hit_devotee.AdvanceAi083ForTest(1)
	assert_float(float(tablet.Ai083LocalAi0)).override_failure_message(
		"Devotee justHit should notify tablet LocalAi0=1").is_equal(1.0)
	tablet.AdvanceAi083ForTest(1)
	assert_float(float(tablet.Ai083LocalAi0)).is_equal(2.0)
	for devotee in devotees:
		assert_float(float(devotee.Ai083Ai1)).override_failure_message(
			"Tablet activation should wake devotees ai1=1").is_equal(1.0)
	for archer in archers:
		assert_bool(bool(archer.Ai083HasMaster)).override_failure_message(
			"Tablet activation releases archer ai3 master link").is_false()

	# Devotee ai0 cycles 0..299 back to 0.
	var cycle_devotee: Node = devotees[1]
	cycle_devotee.SetAi083Ai0ForTest(299.0)
	cycle_devotee.AdvanceAi083ForTest(1)
	assert_float(float(cycle_devotee.Ai083Ai0)).is_equal(0.0)

	# All four ritual cultists dead: Tablet ai0=-1, ai1=0 and spawns Lunatic
	# Cultist 439 near a scanned floor column +-11 tiles.
	for archer in archers:
		if is_instance_valid(archer):
			archer.Health.Kill()
	for devotee in devotees:
		if is_instance_valid(devotee):
			devotee.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(tablet.Ai083LinkedCultistsAlive)).is_equal(0)
	tablet.AdvanceAi083ForTest(1)
	assert_float(float(tablet.Ai083Ai0)).override_failure_message(
		"Tablet should enter ai0=-1 after all cultists die").is_equal(-1.0)
	assert_float(float(tablet.Ai083Ai1)).is_equal(0.0)
	assert_bool(bool(tablet.Ai083BossSpawned)).is_true()
	var boss: Node = _find_boss("LunaticCultist")
	assert_object(boss).override_failure_message(
		"Tablet should spawn Lunatic Cultist after all four cultists die").is_not_null()
	if boss != null:
		_freeze(boss)
		boss.Health.Kill()
	await get_tree().process_frame

	# Trail bursts begin after ai3 > 120 every 10 ticks; shatter at 301.
	tablet.SetAi083Ai3ForTest(120.0)
	tablet.AdvanceAi083ForTest(1)
	assert_int(int(tablet.Ai083TrailBursts)).override_failure_message(
		"Tablet trail burst should fire at ai3=121").is_equal(1)
	var dust_nodes = get_tree().get_nodes_in_group("ai083_cultist_dust")
	assert_int(dust_nodes.size()).is_greater_equal(1)
	tablet.SetAi083Ai3ForTest(300.0)
	tablet.AdvanceAi083ForTest(1)
	assert_int(int(tablet.Ai083ShatterBursts)).override_failure_message(
		"Tablet should shatter at ai3>300").is_equal(1)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(is_instance_valid(tablet) and not tablet.is_queued_for_deletion()).override_failure_message(
		"Tablet should despawn after shatter").is_false()

	# A standalone CultistDevote with no bound Tablet dies on its first AI_083
	# tick (vanilla master index -1 -> life=0/HitEffect/active=false).
	world.SpawnManager.SpawnMinion("CultistDevote", Vector3(base_x + 4.0, floor_y + 1.2, base_z))
	var orphan: Node = _find_enemy("CultistDevote")
	assert_object(orphan).override_failure_message("Failed to spawn orphan devotee").is_not_null()
	if orphan != null:
		_freeze(orphan)
		_place(orphan, base_x + 4.0, base_z, floor_y)
		assert_bool(bool(orphan.Ai083HasMaster)).is_false()
		orphan.AdvanceAi083ForTest(1)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(is_instance_valid(orphan) and not orphan.is_queued_for_deletion()).override_failure_message(
			"Devotee without master should die").is_false()

	for group in ["enemy", "boss", "boss_part", "boss_projectile", "ai083_cultist_dust"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
