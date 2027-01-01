extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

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
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	for group in ["boss", "dd2_enemy", "dd2_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	return [world, player]

func _find_air_above_solid(world: Node, player: CharacterBody3D) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for radius in range(1, 8):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(base.y + 4, base.y - 10, -1):
					var solid_cell := Vector3i(base.x + dx, y, base.z + dz)
					if world.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if world.GetVoxelModel(air_cell) == 0 and bool(world.WorldEvents.IsOldOnesArmyArenaValid(air_cell)):
							return air_cell
	return base + Vector3i(3, 4, -3)

func _place_stand_and_start(world: Node, player: CharacterBody3D) -> Node:
	var cell := _find_air_above_solid(world, player)
	player.ClearMainInventory()
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(cell):
		return null
	await get_tree().process_frame
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame
	var crystals := get_tree().get_nodes_in_group("eternia_crystal")
	return crystals[0] if crystals.size() == 1 else null

func _portals() -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("dd2_lane_portal"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.IsNetworkProxy):
			result.append(node)
	return result

func _projectile_ids() -> Array:
	var ids: Array = []
	for node in get_tree().get_nodes_in_group("dd2_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			ids.append(int(node.get("ProjectileId")))
	return ids

func _count_dropped(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func test_ai105_ai106_runtime_portals_lane_spawn_idle_loop_and_loss_cinematic() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var crystal = await _place_stand_and_start(world, player)
	assert_object(crystal).override_failure_message("Eternia Crystal did not spawn").is_not_null()
	if crystal == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(crystal.IsAi105Active)).is_true()
	assert_bool(int(crystal.Ai105Ai0) > 0 and int(crystal.Ai105Ai0) <= 180).override_failure_message(
		"AI_105 combat counter should start at 180 and timer-decrement each tick").is_true()
	assert_int(int(crystal.Ai105LocalAi0)).is_equal(1)
	assert_int(int(crystal.Ai105PortalsSpawned)).is_equal(2)
	assert_int(int(crystal.Ai105ArenaHitboxRefreshes)).is_greater_equal(1)
	var portals := _portals()
	assert_int(portals.size()).override_failure_message(
		"AI_105 should spawn two NPC 549 portals on its first tick").is_equal(2)
	if portals.size() != 2:
		await Helper.dispose_world(self, world)
		return
	var left_count := 0
	var right_count := 0
	for portal in portals:
		assert_float(absf(float(portal.global_position.z) - float(crystal.global_position.z))).is_less(0.001)
		assert_bool(bool(portal.IsAi106Active)).is_true()
		assert_int(int(portal.Ai106Ai1)).is_equal(0)
		assert_int(int(portal.Ai106OpenSoundCount)).is_greater_equal(1)
		if bool(portal.LeftGate):
			left_count += 1
			assert_int(int(portal.Ai106Ai2)).is_equal(0)
		else:
			right_count += 1
			assert_int(int(portal.Ai106Ai2)).is_equal(1)
	assert_int(left_count).is_equal(1)
	assert_int(right_count).is_equal(1)

	# Initial 300-tick hold freezes ai0; after dismiss wave 1 LaneSpawnRate=90
	# lets an NPC 552 spawn from a portal.
	events.SkipOldOnesArmyInitialHoldForTest()
	var spawn_deadline: int = Engine.get_physics_frames() + 160
	while Engine.get_physics_frames() < spawn_deadline and get_tree().get_nodes_in_group("dd2_enemy").size() == 0:
		await get_tree().physics_frame
	assert_int(get_tree().get_nodes_in_group("dd2_enemy").size()).override_failure_message(
		"AI_106 portal should spawn a wave-1 DD2 enemy at LaneSpawnRate 90").is_greater_equal(1)
	var portal_events := 0
	for portal in portals:
		portal_events += int(portal.Ai106MonsterSpawnEvents)
	assert_int(portal_events).is_greater_equal(1)
	var spawned_enemy = get_tree().get_nodes_in_group("dd2_enemy")[0]
	if spawned_enemy != null:
		assert_int(int(spawned_enemy.NpcId)).is_equal(552)

	# localAI0 > 150 starts the tracked idle loop on each open portal.
	var idle_deadline: int = Engine.get_physics_frames() + 180
	while Engine.get_physics_frames() < idle_deadline:
		var all_idle := true
		for portal in portals:
			if int(portal.Ai106LocalAI0) < 180 or not bool(portal.Ai106IdleLoopActive):
				all_idle = false
		if all_idle:
			break
		await get_tree().physics_frame
	for portal in portals:
		assert_int(int(portal.Ai106LocalAI0)).override_failure_message(
			"AI_106 localAI0 should cap at 180").is_equal(180)
		assert_int(int(portal.Ai106IdleLoopStartCount)).is_greater_equal(1)
		assert_bool(bool(portal.Ai106IdleLoopActive)).override_failure_message(
			"DD2_EtherianPortalIdleLoop should be active after localAI0 > 150").is_true()

	# Shattering the crystal triggers vanilla checkDead interception + 600-tick loss scene.
	crystal.TakeDamage(999999, Vector3.ZERO)
	assert_bool(bool(crystal.is_queued_for_deletion())).is_false()
	assert_int(int(crystal.Ai105Ai1)).is_equal(1)
	assert_int(int(crystal.Health.CurrentHealth)).is_equal(int(crystal.Health.MaxHealth))
	for _i in range(4):
		await get_tree().physics_frame
	assert_int(int(crystal.Ai105Ai0)).is_greater_equal(1)
	assert_bool(bool(crystal.Ai105DontTakeDamageFromHostiles)).is_true()
	assert_str(str(events.ActiveInvasion)).is_equal("OldOnesArmy")
	assert_bool(bool(events.OldOnesArmyLostThisRun)).is_true()
	for portal in portals:
		assert_int(int(portal.Ai106Ai1)).override_failure_message(
			"AI_105 loss start must close NPC 549 portals").is_equal(1)
		assert_bool(bool(portal.IsAi106Closing)).is_true()
	assert_bool(_projectile_ids().has(672)).override_failure_message(
		"AI_105 loss start should spawn Projectile 672").is_true()
	assert_bool(float(crystal.Ai105VelocityYScreenPx) < 0.0).is_true()

	# Fast-forward to ai0 == 600 for the StopInvasion loss cleanup.
	events.CompleteOldOnesArmyEndingForTest()
	for _i in range(3):
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_str(str(events.ActiveInvasion)).is_equal("")
	assert_bool(bool(events.LastInvasionLost)).is_true()
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_lane_portal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_enemy").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_projectile").size()).is_equal(0)
	await Helper.dispose_world(self, world)

func test_ai105_ai106_runtime_victory_scene_progressile713_portal_close_and_rewards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var crystal = await _place_stand_and_start(world, player)
	assert_object(crystal).override_failure_message("Eternia Crystal did not spawn").is_not_null()
	if crystal == null:
		await Helper.dispose_world(self, world)
		return
	var portals := _portals()
	assert_int(portals.size()).is_equal(2)
	if portals.size() != 2:
		await Helper.dispose_world(self, world)
		return

	# DD2Event.StartVictoryScene: crystal ai1=2 ai0=2, portals ai1=1 ai0=0.
	events.StartOldOnesArmyVictoryScene()
	assert_bool(bool(events.OldOnesArmyWonThisRun)).is_true()
	assert_int(int(crystal.Ai105Ai1)).is_equal(2)
	assert_int(int(crystal.Ai105Ai0)).is_equal(2)
	for portal in portals:
		assert_int(int(portal.Ai106Ai1)).is_equal(1)
		assert_int(int(portal.Ai106Ai0)).is_equal(0)
	assert_bool(bool(crystal.Ai105DontTakeDamageFromHostiles)).is_true()
	crystal.TakeDamage(10, Vector3.ZERO)
	assert_int(int(crystal.Health.CurrentHealth)).is_equal(int(crystal.Health.MaxHealth))

	# ai0 == 3: DD2_WinScene, portals reset to ai0=0, Projectile 713 spawned.
	for _i in range(4):
		await get_tree().physics_frame
	assert_int(int(crystal.Ai105Ai0)).is_greater_equal(4)
	assert_bool(_projectile_ids().has(713)).override_failure_message(
		"AI_105 victory ai0==3 should spawn Projectile 713").is_true()
	for portal in portals:
		assert_int(int(portal.Ai106Ai1)).is_equal(1)
		assert_float(float(portal.Ai106Scale)).is_equal_approx(1.0, 0.001)

	# Closing portals update idle loop volume and shrink via Lerp(1,0.05,(ai0-500)/100).
	var target_portal = portals[0]
	target_portal.AdvanceAi106TicksForTest(510)
	assert_int(int(target_portal.Ai106Ai0)).is_greater_equal(510)
	assert_float(float(target_portal.Ai106Scale)).is_less(1.0)
	assert_float(float(target_portal.Ai106Scale)).is_greater(0.05)
	assert_float(float(target_portal.Ai106LastIdleLoopVolume)).is_equal_approx(
		float(target_portal.Ai106Scale), 0.001)
	assert_float(absf(target_portal.scale.x - float(target_portal.Ai106Scale))).is_less(0.001)

	# ai0 == 600 completes StopInvasion(win): DownedInvasion flags, medals, cleanup.
	events.CompleteOldOnesArmyEndingForTest()
	for _i in range(3):
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_str(str(events.ActiveInvasion)).is_equal("")
	assert_bool(bool(events.LastInvasionLost)).is_false()
	assert_bool(world.IsDD2InvasionDefeated(1)).is_true()
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_lane_portal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_projectile").size()).is_equal(0)
	assert_int(_count_dropped("DefenderMedal") + int(player.CountInventoryItem("DefenderMedal"))).override_failure_message(
		"Tier 1 WinInvasionInternal victory reward should be 3 Defender Medals").is_equal(3)
	await Helper.dispose_world(self, world)
