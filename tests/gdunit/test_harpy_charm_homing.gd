class_name TestHarpyCharmHoming
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Harpy Charm active arrow-homing proc:
# - HarpyCharm 6166: +5 ranged crit, accHarpyCharm, 90-tick cooldown.
# - SeraphNecklace 6180: accHarpyCharm, 72-tick cooldown (=90*0.8).
# - PhoenixQuiver 6181: accHarpyCharm, 90-tick cooldown, item id priority 6181.
# - Proc selects closest owned aiStyle-1 arrow 400..1200 px from player with an
#   enemy within 1600 px LOS; ApplyHarpyCharm redirects velocity, caps timeLeft
#   to 300 updates; homing steers toward LOS target, accelerates <12 px/update
#   by *1.05, stops on enemy hit / no target (Consumed).
# - StalkersQuiver 4006 adds -400 aggro (Equipment.AggroReduction += 400).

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
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearWeaponHitImmunityForTest()
	player.ClearSpecialAmmoStaticHitsForTest()
	player.ClearAllBuffsForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _stage(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in ["special_arrow_projectile", "special_ranged_projectile",
			"special_gun_projectile", "magic_projectile", "arrow_projectile",
			"phantasm_held_projectile", "phantasm_echo_projectile", "ranged_projectile",
			"special_ammo_projectile", "harpy_charm_dust", "deerclops_dust",
			"vanilla_dust", "confetti_dust", "moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _clear_accessories(player: CharacterBody3D) -> void:
	player.SpecialEquip.ClearAccessoriesForTest()

func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"Failed to equip " + item_id).is_true()

func _spawn_dummy(world: Node, center: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, center - Vector3.UP * 0.7)
	assert_object(dummy).override_failure_message("Failed to spawn Harpy Charm dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = center - Vector3.UP * 0.7
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _spawn_special_arrow(player: CharacterBody3D, pos: Vector3, velocity: Vector3,
		projectile_id: int = 1):
	return player.SpawnSpecialArrowProjectileForShowcase(projectile_id, pos, velocity, 30)

func _spawn_wall(world: Node, cam: Camera3D, pos: Vector3) -> StaticBody3D:
	var wall := StaticBody3D.new()
	wall.name = "HarpyCharmLosWall"
	var shape_node := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(5.0, 5.0, 0.5)
	shape_node.shape = box
	wall.add_child(shape_node)
	world.add_child(wall)
	wall.global_position = pos
	wall.look_at(cam.global_position, Vector3.UP)
	await get_tree().physics_frame
	await get_tree().physics_frame
	return wall

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _right(cam: Camera3D) -> Vector3:
	return cam.global_basis.x.normalized()

func test_harpy_charm_stats_seraph_phoenix_and_stalker_aggro() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	_clear_accessories(player)
	await get_tree().process_frame
	assert_int(int(player.RangedCritChance)).is_equal(0)
	assert_bool(bool(player.HasHarpyCharmAccessory)).is_false()
	assert_int(int(player.HarpyCharmCurrentCooldownTicks)).is_equal(90)
	assert_int(int(player.AggroReduction)).is_equal(0)

	_equip(player, "HarpyCharm")
	assert_int(int(player.RangedCritChance)).override_failure_message(
		"HarpyCharm grants +5 ranged crit").is_equal(5)
	assert_bool(bool(player.HasHarpyCharmAccessory)).is_true()
	assert_int(int(player.HarpyCharmCurrentCooldownTicks)).is_equal(90)
	assert_int(int(player.AggroReduction)).is_equal(0)

	_clear_accessories(player)
	_equip(player, "SeraphNecklace")
	# Vanilla case 6180 sets accHarpyCharm/longInvince/accSeraphNecklace but no rangedCrit+5.
	assert_int(int(player.RangedCritChance)).is_equal(0)
	assert_bool(bool(player.HasHarpyCharmAccessory)).is_true()
	assert_int(int(player.HarpyCharmCurrentCooldownTicks)).override_failure_message(
		"SeraphNecklace cooldown = int(90*0.8) = 72").is_equal(72)
	assert_bool(bool(player.HasMagicQuiver)).is_false()

	_clear_accessories(player)
	_equip(player, "PhoenixQuiver")
	assert_int(int(player.RangedCritChance)).is_equal(0)
	assert_bool(bool(player.HasHarpyCharmAccessory)).is_true()
	assert_int(int(player.HarpyCharmCurrentCooldownTicks)).is_equal(90)
	assert_bool(bool(player.HasMagicQuiver)).is_true()
	assert_bool(bool(player.HasMoltenQuiver)).is_true()

	_clear_accessories(player)
	_equip(player, "StalkersQuiver")
	assert_int(int(player.AggroReduction)).override_failure_message(
		"StalkersQuiver contributes -400 aggro").is_equal(400)
	assert_bool(bool(player.HasHarpyCharmAccessory)).is_false()
	_equip(player, "ScoutSling")
	assert_int(int(player.AggroReduction)).override_failure_message(
		"ScoutSling 400 + StalkersQuiver 400 aggro reduction stacks").is_equal(800)
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_harpy_charm_proc_range_los_and_closest_arrow_selection() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	_clear_accessories(player)
	_equip(player, "HarpyCharm")

	# Basic proc: arrow at 15u (480px), target 3u ahead, velocity sideways.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var arrow_pos := player.global_position + forward * 15.0
	var dummy = _spawn_dummy(world, arrow_pos + forward * 3.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var arrow = _spawn_special_arrow(player, arrow_pos, right * 2.0, 1)
	assert_object(arrow).is_not_null()
	await get_tree().physics_frame
	assert_bool(bool(arrow.HarpyCharmed)).override_failure_message(
		"Arrow at 480px should be HarpyCharmed on tick").is_true()
	assert_bool(bool(arrow.HarpyCharmConsumed)).is_false()
	assert_int(int(arrow.HarpyCharmItemId)).is_equal(6166)
	assert_int(int(player.HarpyCharmProcs)).is_equal(1)
	assert_int(int(player.LastHarpyCharmItemId)).is_equal(6166)
	assert_int(int(player.HarpyCharmCooldownRemainingTicks)).is_between(87, 90)
	assert_bool(bool(arrow.PhoenixQuivered)).is_false()
	assert_bool(bool(arrow.SeraphNecklaced)).is_false()
	assert_int(int(arrow.TimeLeftUpdates)).override_failure_message(
		"ApplyHarpyCharm caps timeLeft to 300 updates").is_equal(300)
	assert_float(float(arrow.LifeSeconds)).is_equal_approx(5.0, 0.02)
	assert_int(int(arrow.RemainingUpdates)).is_less_equal(300)
	var to_dummy: Vector3 = (dummy.global_position + Vector3.UP * 0.7 - arrow.global_position).normalized()
	assert_float(arrow.Velocity.normalized().dot(to_dummy)).override_failure_message(
		"ApplyHarpyCharm immediately rotates velocity toward target").is_greater(0.999)
	assert_float(arrow.Velocity.length()).is_greater(2.0) # first homing tick *1.05

	# Too close (<400px = 12.5u): no proc.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var procs_before := int(player.HarpyCharmProcs)
	var close_pos := player.global_position + forward * 10.0
	_spawn_dummy(world, close_pos + forward * 3.0)
	var close_arrow = _spawn_special_arrow(player, close_pos, Vector3.ZERO, 1)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(close_arrow.HarpyCharmed)).override_failure_message(
		"Arrows closer than 400px must not be charmed").is_false()
	assert_int(int(player.HarpyCharmProcs)).is_equal(procs_before)

	# Too far (>1200px = 37.5u): no proc.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	procs_before = int(player.HarpyCharmProcs)
	var far_pos := player.global_position + forward * 40.0
	_spawn_dummy(world, far_pos + forward * 3.0)
	var far_arrow = _spawn_special_arrow(player, far_pos, Vector3.ZERO, 1)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(far_arrow.HarpyCharmed)).override_failure_message(
		"Arrows farther than 1200px must not be charmed").is_false()
	assert_int(int(player.HarpyCharmProcs)).is_equal(procs_before)

	# Target beyond 1600px (50u) LOS search range: no charm.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	procs_before = int(player.HarpyCharmProcs)
	var loner_pos := player.global_position + forward * 15.0
	_spawn_dummy(world, loner_pos + forward * 52.0)
	var loner_arrow = _spawn_special_arrow(player, loner_pos, Vector3.ZERO, 1)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(loner_arrow.HarpyCharmed)).override_failure_message(
		"No target within 1600px -> arrow stays uncharmed").is_false()
	assert_int(int(player.HarpyCharmProcs)).is_equal(procs_before)

	# Wall blocks LOS: no charm until removed.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	procs_before = int(player.HarpyCharmProcs)
	var wall_pos := player.global_position + forward * 15.0
	var blocked_dummy = _spawn_dummy(world, wall_pos + forward * 4.0)
	var wall = await _spawn_wall(world, cam, wall_pos + forward * 2.0)
	var blocked_arrow = _spawn_special_arrow(player, wall_pos, Vector3.ZERO, 1)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(blocked_arrow.HarpyCharmed)).override_failure_message(
		"Solid wall blocks 1600px line of sight").is_false()
	assert_int(int(player.HarpyCharmProcs)).is_equal(procs_before)
	blocked_dummy.queue_free()
	wall.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await _clear_combat()

	# Closest eligible arrow is chosen (near 480px vs far 640px).
	player.ResetHarpyCharmCooldownForTest()
	var target_center := player.global_position + forward * 35.0
	_spawn_dummy(world, target_center)
	var far_arrow_pos := player.global_position + forward * 20.0
	var near_arrow_pos := player.global_position + forward * 15.0
	var far_candidate = _spawn_special_arrow(player, far_arrow_pos, Vector3.ZERO, 1)
	var near_candidate = _spawn_special_arrow(player, near_arrow_pos, Vector3.ZERO, 1)
	await get_tree().physics_frame
	assert_bool(bool(near_candidate.HarpyCharmed)).override_failure_message(
		"Closest arrow (480px) should be charmed first").is_true()
	assert_bool(bool(far_candidate.HarpyCharmed)).override_failure_message(
		"Farther arrow should stay uncharmed during cooldown").is_false()
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_harpy_charm_cooldown_item_priority_and_homing_acceleration() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	_clear_accessories(player)
	_equip(player, "HarpyCharm")
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var arrow_pos := player.global_position + forward * 15.0
	var dummy = _spawn_dummy(world, arrow_pos + forward * 5.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var arrow = _spawn_special_arrow(player, arrow_pos, right * 2.0, 1)
	await get_tree().physics_frame
	assert_int(int(player.HarpyCharmProcs)).is_equal(1)
	# Second arrow in range cannot proc during cooldown.
	var second_pos := player.global_position + forward * 16.0
	var second = _spawn_special_arrow(player, second_pos, Vector3.ZERO, 1)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(second.HarpyCharmed)).override_failure_message(
		"Cooldown prevents a second HarpyCharm proc").is_false()
	assert_int(int(player.HarpyCharmProcs)).is_equal(1)
	assert_int(int(player.HarpyCharmCooldownRemainingTicks)).is_greater(80)
	player.ResetHarpyCharmCooldownForTest()
	await get_tree().physics_frame
	assert_bool(bool(second.HarpyCharmed)).override_failure_message(
		"After cooldown reset the next arrow is charmed").is_true()
	assert_int(int(player.HarpyCharmProcs)).is_equal(2)
	assert_float(float(player.HarpyCharmCooldownRemainingTicks)).is_between(88, 90)

	# Homing acceleration: recorded speed grows *1.05 per update while speed < 12 px/update.
	var to_dummy: Vector3 = (dummy.global_position + Vector3.UP * 0.7 - arrow.global_position).normalized()
	assert_float(arrow.Velocity.normalized().dot(to_dummy)).is_greater(0.999)
	var speed_after_first: float = float(arrow.Velocity.length())
	for _i in range(2):
		await get_tree().physics_frame
	var speed_after_three: float = float(arrow.Velocity.length())
	assert_float(speed_after_three).override_failure_message(
		"Homing accelerates 1.05x/update below 12 px/update: %.4f -> %.4f" % [
			speed_after_first, speed_after_three]).is_equal_approx(
				speed_after_first * 1.05 * 1.05, 0.03)
	# Losing the target marks HarpyCharmConsumed and stops steering/acceleration.
	dummy.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_bool(bool(arrow.HarpyCharmConsumed)).override_failure_message(
		"No LOS target -> HarpyCharmConsumed = true").is_true()
	var speed_consumed: float = float(arrow.Velocity.length())
	await get_tree().physics_frame
	assert_float(float(arrow.Velocity.length())).is_equal_approx(speed_consumed, 0.01)

	# Seraph Necklace item id 6180 + 72-tick cooldown.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "SeraphNecklace")
	player.ResetHarpyCharmCooldownForTest()
	var seraph_pos := player.global_position + forward * 15.0
	_spawn_dummy(world, seraph_pos + forward * 4.0)
	await get_tree().physics_frame
	var seraph_arrow = _spawn_special_arrow(player, seraph_pos, Vector3.ZERO, 1)
	await get_tree().physics_frame
	assert_bool(bool(seraph_arrow.HarpyCharmed)).is_true()
	assert_int(int(player.LastHarpyCharmItemId)).is_equal(6180)
	assert_bool(bool(seraph_arrow.SeraphNecklaced)).is_true()
	assert_bool(bool(seraph_arrow.PhoenixQuivered)).is_false()
	assert_int(int(player.HarpyCharmCooldownRemainingTicks)).is_between(69, 72)

	# Phoenix Quiver item id 6181 + 90-tick cooldown.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "PhoenixQuiver")
	player.ResetHarpyCharmCooldownForTest()
	var phoenix_pos := player.global_position + forward * 15.0
	_spawn_dummy(world, phoenix_pos + forward * 4.0)
	await get_tree().physics_frame
	var phoenix_arrow = _spawn_special_arrow(player, phoenix_pos, Vector3.ZERO, 2)
	await get_tree().physics_frame
	assert_bool(bool(phoenix_arrow.HarpyCharmed)).is_true()
	assert_int(int(player.LastHarpyCharmItemId)).is_equal(6181)
	assert_bool(bool(phoenix_arrow.PhoenixQuivered)).is_true()
	assert_bool(bool(phoenix_arrow.SeraphNecklaced)).is_false()
	assert_int(int(player.HarpyCharmCooldownRemainingTicks)).is_between(87, 90)

	# Priority: Phoenix Quiver wins item id 6181, but Seraph equipped sets 72 cooldown.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "SeraphNecklace")
	_equip(player, "PhoenixQuiver")
	player.ResetHarpyCharmCooldownForTest()
	var both_pos := player.global_position + forward * 15.0
	_spawn_dummy(world, both_pos + forward * 4.0)
	await get_tree().physics_frame
	var both_arrow = _spawn_special_arrow(player, both_pos, Vector3.ZERO, 1)
	await get_tree().physics_frame
	assert_int(int(player.LastHarpyCharmItemId)).override_failure_message(
		"hasPhoenixQuiver has item-id priority over SeraphNecklace").is_equal(6181)
	assert_bool(bool(both_arrow.PhoenixQuivered)).is_true()
	assert_int(int(player.HarpyCharmCooldownRemainingTicks)).is_between(69, 72)
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_harpy_charm_consumed_on_arrow_hit_and_legacy_tunami_arrow() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	_clear_accessories(player)
	_equip(player, "HarpyCharm")

	# Piercing JestersArrow survives the hit: hit must set HarpyCharmConsumed.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var jest_pos := player.global_position + forward * 15.0
	var jest_dummy = _spawn_dummy(world, jest_pos + forward * 2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var jest = _spawn_special_arrow(player, jest_pos, right * 20.0, 5)
	await get_tree().physics_frame
	assert_bool(bool(jest.HarpyCharmed)).is_true()
	var jest_hit := false
	for _i in range(60):
		await get_tree().physics_frame
		if int(jest.HitCount) >= 1:
			jest_hit = true
			break
	assert_bool(jest_hit).override_failure_message(
		"Charmed piercing JestersArrow should home and hit dummy").is_true()
	if is_instance_valid(jest) and not bool(jest.Finished):
		assert_bool(bool(jest.HarpyCharmConsumed)).override_failure_message(
			"Projectile.Damage arrow branch consumes HarpyCharm on hit").is_true()
		assert_bool(bool(jest.HarpyCharmed)).is_true()

	# Legacy ArrowProjectile path (Tsunami): charm an off-axis arrow at 400..1200px,
	# then verify it redirects and homes onto the dummy.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var target_center := player.global_position + forward * 20.0 + right * 6.0
	var tsunami_dummy = _spawn_dummy(world, target_center)
	var hp_before := int(tsunami_dummy.Health.CurrentHealth)
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("Tsunami", 1)
	player.GiveItem("WoodenArrow", 30)
	assert_bool(player.SelectItemById("Tsunami")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var legacy_arrows: Array = []
	for node in get_tree().get_nodes_in_group("arrow_projectile"):
		if is_instance_valid(node) and node.get("SourceItemId") == null:
			legacy_arrows.append(node)
	assert_int(legacy_arrows.size()).override_failure_message(
		"Tsunami should spawn 5 legacy ArrowProjectile arrows").is_equal(5)
	var procs_before_legacy := int(player.HarpyCharmProcs)
	var procced := false
	for _i in range(70):
		await get_tree().physics_frame
		if int(player.HarpyCharmProcs) > procs_before_legacy:
			procced = true
			break
	assert_bool(procced).override_failure_message(
		"Legacy Tsunami arrow crossing 400px should trigger HarpyCharm proc").is_true()
	var charmed_legacy: Array = []
	for node in get_tree().get_nodes_in_group("arrow_projectile"):
		if is_instance_valid(node) and node.get("SourceItemId") == null and bool(node.get("HarpyCharmed")):
			charmed_legacy.append(node)
	assert_int(charmed_legacy.size()).override_failure_message(
		"Exactly one legacy ArrowProjectile should be marked by one proc, got %d" % charmed_legacy.size()).is_equal(1)
	if charmed_legacy.size() == 1:
		var legacy = charmed_legacy[0]
		assert_int(int(legacy.HarpyCharmItemId)).is_equal(6166)
		assert_float(float(legacy.RemainingLifeSeconds)).override_failure_message(
			"Legacy ApplyHarpyCharm caps remaining life to 300 updates / 5s").is_less_equal(5.01)
		var to_target: Vector3 = (tsunami_dummy.global_position - legacy.global_position).normalized()
		assert_float(legacy.Velocity.normalized().dot(to_target)).override_failure_message(
			"Legacy arrow velocity redirected toward off-axis target").is_greater(0.99)
	var tsunami_hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(tsunami_dummy.Health.CurrentHealth) < hp_before:
			tsunami_hit = true
			break
	assert_bool(tsunami_hit).override_failure_message(
		"Charmed legacy Tsunami arrow should home and hit the off-axis dummy").is_true()
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)
