class_name TestHarpyCharmMagic710
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# HarpyCharm/SeraphNecklace/PhoenixQuiver active proc on MagicProjectile 710
# (Aerial Bane / DD2BetsyBow main arrows + split shards, vanilla arrow=true aiStyle1):
# - Rings 400..1200 px, 1600 px LOS target, closest arrow
# - ApplyHarpyCharm full turn, item flags/item id, remaining time <= 2.5s
# - Homing steering / 1.05x accel below 12 px/update / consumed on hit or target loss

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
	for group_name in ["special_arrow_projectile", "magic_projectile", "arrow_projectile",
			"special_ranged_projectile", "special_gun_projectile", "ranged_projectile",
			"phantasm_held_projectile", "phantasm_echo_projectile", "special_ammo_projectile",
			"harpy_charm_dust", "deerclops_dust", "vanilla_dust", "confetti_dust",
			"moon_event_enemy", "enemy"]:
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

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _right(cam: Camera3D) -> Vector3:
	return cam.global_basis.x.normalized()

func _spawn_dummy(world: Node, body_pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, body_pos)
	assert_object(dummy).override_failure_message("Failed to spawn Magic710 dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = body_pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _spawn_wall(world: Node, cam: Camera3D, pos: Vector3) -> StaticBody3D:
	var wall := StaticBody3D.new()
	wall.name = "Magic710LosWall"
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

func _magic710_nodes() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if not bool(node.HarpyCharmEligible):
			continue
		if bool(node.Finished):
			continue
		out.append(node)
	return out

func test_magic710_proc_ring_los_items_and_cooldown() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	_clear_accessories(player)
	_equip(player, "HarpyCharm")

	# Basic proc on one 710 arrow at 15u (480px) with off-axis velocity.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var arrow_pos := player.global_position + forward * 15.0
	var dummy_pos := arrow_pos + forward * 6.0
	var dummy = _spawn_dummy(world, dummy_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var arrow = player.SpawnHarpyCharmArrow710ForTest(arrow_pos, right * 2.0, 3)
	assert_object(arrow).is_not_null()
	await get_tree().physics_frame
	assert_bool(bool(arrow.HarpyCharmed)).override_failure_message(
		"MagicProjectile 710 at 480px must be HarpyCharmed").is_true()
	assert_bool(bool(arrow.HarpyCharmConsumed)).is_false()
	assert_int(int(arrow.HarpyCharmItemId)).is_equal(6166)
	assert_int(int(player.HarpyCharmProcs)).is_equal(1)
	assert_int(int(player.LastHarpyCharmItemId)).is_equal(6166)
	assert_int(int(player.HarpyCharmCooldownRemainingTicks)).is_between(87, 90)
	assert_float(float(arrow.RemainingLifeSeconds)).override_failure_message(
		"MagicProjectile 710 ApplyHarpyCharm caps remaining life to 2.5s").is_less_equal(2.55)
	assert_float(arrow.Velocity.normalized().dot((dummy.global_position - arrow.global_position).normalized())).override_failure_message(
		"710 arrow velocity must redirect toward the dummy body").is_greater(0.999)
	assert_float(arrow.Velocity.length()).is_greater(2.0)

	# Too close (<400px) and too far (>1200px) reject.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var before := int(player.HarpyCharmProcs)
	var close_pos := player.global_position + forward * 10.0
	_spawn_dummy(world, close_pos + forward * 4.0)
	var close_arrow = player.SpawnHarpyCharmArrow710ForTest(close_pos, Vector3.ZERO, 1)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(close_arrow.HarpyCharmed)).is_false()
	assert_int(int(player.HarpyCharmProcs)).is_equal(before)
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var far_pos := player.global_position + forward * 40.0
	_spawn_dummy(world, far_pos + forward * 4.0)
	var far_arrow = player.SpawnHarpyCharmArrow710ForTest(far_pos, Vector3.ZERO, 1)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(far_arrow.HarpyCharmed)).is_false()
	assert_int(int(player.HarpyCharmProcs)).is_equal(before)

	# Wall blocks 1600px LOS: no proc; removing wall allows proc.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var blocked_pos := player.global_position + forward * 15.0
	var blocked_dummy = _spawn_dummy(world, blocked_pos + forward * 6.0)
	var wall = await _spawn_wall(world, cam, blocked_pos + forward * 3.0)
	var blocked_arrow = player.SpawnHarpyCharmArrow710ForTest(blocked_pos, Vector3.ZERO, 1)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(blocked_arrow.HarpyCharmed)).override_failure_message(
		"Solid wall blocks MagicProjectile 710 HarpyCharm LOS").is_false()
	wall.queue_free()
	blocked_dummy.queue_free()
	await get_tree().process_frame
	await _clear_combat()

	# SeraphNecklace (6180, 72 ticks) and PhoenixQuiver (6181, 90 ticks).
	for entry in [["SeraphNecklace", 6180, 72], ["PhoenixQuiver", 6181, 90]]:
		await _clear_combat()
		_clear_accessories(player)
		_equip(player, str(entry[0]))
		player.ResetHarpyCharmCooldownForTest()
		var item_pos := player.global_position + forward * 15.0
		_spawn_dummy(world, item_pos + forward * 5.0)
		await get_tree().physics_frame
		var item_arrow = player.SpawnHarpyCharmArrow710ForTest(item_pos, Vector3.ZERO, 1)
		await get_tree().physics_frame
		assert_bool(bool(item_arrow.HarpyCharmed)).is_true()
		assert_int(int(player.LastHarpyCharmItemId)).is_equal(int(entry[1]))
		assert_int(int(item_arrow.HarpyCharmItemId)).is_equal(int(entry[1]))
		assert_bool(bool(item_arrow.SeraphNecklaced)).is_equal(int(entry[1]) == 6180)
		assert_bool(bool(item_arrow.PhoenixQuivered)).is_equal(int(entry[1]) == 6181)
		assert_int(int(player.HarpyCharmCooldownRemainingTicks)).is_between(
			int(entry[2]) - 3, int(entry[2]))
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_magic710_homing_acceleration_loss_and_hit_consumed() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	_clear_accessories(player)
	_equip(player, "HarpyCharm")

	# Acceleration below 12px/update and stop on target loss.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var arrow_pos := player.global_position + forward * 15.0
	var dummy = _spawn_dummy(world, arrow_pos + forward * 8.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var arrow = player.SpawnHarpyCharmArrow710ForTest(arrow_pos, right * 2.0, 3)
	await get_tree().physics_frame
	assert_bool(bool(arrow.HarpyCharmed)).is_true()
	var speed_first: float = float(arrow.Velocity.length())
	assert_float(speed_first).is_greater(2.0)
	for _i in range(2):
		await get_tree().physics_frame
	var speed_third: float = float(arrow.Velocity.length())
	assert_float(speed_third).override_failure_message(
		"710 HarpyCharm acceleration should be 1.05x/update: %.4f -> %.4f" % [
			speed_first, speed_third]).is_equal_approx(speed_first * 1.05 * 1.05, 0.03)
	var to_dummy: Vector3 = (dummy.global_position - arrow.global_position).normalized()
	assert_float(arrow.Velocity.normalized().dot(to_dummy)).is_greater(0.999)
	dummy.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_bool(bool(arrow.HarpyCharmConsumed)).override_failure_message(
		"710 loses HarpyCharm when target is gone").is_true()
	var consumed_speed: float = float(arrow.Velocity.length())
	await get_tree().physics_frame
	assert_float(float(arrow.Velocity.length())).is_equal_approx(consumed_speed, 0.01)

	# Piercing 710 hit marks Consumed and survives with remaining pierce.
	await _clear_combat()
	player.ResetHarpyCharmCooldownForTest()
	var hit_pos := player.global_position + forward * 15.0
	var hit_dummy = _spawn_dummy(world, hit_pos + forward * 3.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(hit_dummy.Health.CurrentHealth)
	var hit_arrow = player.SpawnHarpyCharmArrow710ForTest(hit_pos, right * 20.0, 3)
	await get_tree().physics_frame
	assert_bool(bool(hit_arrow.HarpyCharmed)).is_true()
	var hit := false
	for _i in range(90):
		await get_tree().physics_frame
		if int(hit_dummy.Health.CurrentHealth) < hp_before:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Charmed MagicProjectile 710 should home and hit dummy").is_true()
	if is_instance_valid(hit_arrow) and not bool(hit_arrow.Finished):
		assert_bool(bool(hit_arrow.HarpyCharmConsumed)).override_failure_message(
			"MagicProjectile 710 NPC hit marks HarpyCharmConsumed").is_true()
		assert_int(int(hit_arrow.PierceRemaining)).is_equal(2)
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_aerial_bane_spawned_710_arrows_participate_in_proc() -> void:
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
	# Off-axis dummy at ~25u forward + 8u right (within 1600px of ring arrows).
	var dummy_body := player.global_position + Vector3.UP * 0.4 + forward * 25.0 + right * 8.0
	var dummy = _spawn_dummy(world, dummy_body)
	var hp_before := int(dummy.Health.CurrentHealth)
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("DD2BetsyBow", 1)
	player.GiveItem("WoodenArrow", 30)
	assert_bool(player.SelectItemById("DD2BetsyBow")).is_true()
	player.ResetUseCooldownForTest()
	var procs_before := int(player.HarpyCharmProcs)
	player.UseSelectedItem()
	var spawned := _magic710_nodes()
	assert_int(spawned.size()).override_failure_message(
		"Aerial Bane should spawn 6 MagicProjectile 710 arrows, got %d" % spawned.size()).is_equal(6)
	if spawned.size() == 6:
		assert_bool(bool(spawned[0].HarpyCharmEligible)).is_true()
	var procced := false
	for _i in range(75):
		await get_tree().physics_frame
		if int(player.HarpyCharmProcs) > procs_before:
			procced = true
			break
	assert_bool(procced).override_failure_message(
		"Aerial Bane arrow crossing 400px ring should trigger HarpyCharm proc").is_true()
	var charmed: Array = []
	for node in _magic710_nodes():
		if bool(node.HarpyCharmed):
			charmed.append(node)
	assert_int(charmed.size()).override_failure_message(
		"Exactly one Aerial Bane 710 arrow should be charmed, got %d" % charmed.size()).is_equal(1)
	if charmed.size() == 1:
		var a = charmed[0]
		assert_int(int(a.HarpyCharmItemId)).is_equal(6166)
		assert_float(float(a.RemainingLifeSeconds)).is_less_equal(2.55)
		assert_float(a.Velocity.normalized().dot((dummy.global_position - a.global_position).normalized())).is_greater(0.99)
	var hit := false
	for _i in range(150):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Charmed Aerial Bane 710 arrow should home and hit the off-axis dummy").is_true()
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)
