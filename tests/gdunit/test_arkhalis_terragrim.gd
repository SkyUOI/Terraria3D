class_name TestArkhalisTerragrim
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2:
# - Arkhalis 3368: useAnimation 25, useTime 15, useStyle 5, channel melee, noMelee,
#   shoot 595, shootSpeed 15, damage 25, KB 4. Projectile 595 aiStyle75: width 68
#   height 64, penetrate -1, ownerHitCheck, armorPenetration 20, 28-frame sheet,
#   centered on player, velocity tracks aim at 15px/tick, Item1 sound every 12 ticks,
#   target immune[owner] = 5 ticks, dies when channel releases/deselects.
# - Terragrim 4144: same but shoot 735, damage 17, KB 3, no armor penetration.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetArkhalisHeldForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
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
	for group_name in ["arkhalis_held", "moon_event_enemy", "enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn flurry dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_arkhalis_and_terragrim_held_flurry() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	for frame_sheet in [[595, 68, 1792], [735, 68, 1792]]:
		var path := "res://resources/images/Projectile_%d.png" % int(frame_sheet[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message("Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(frame_sheet[1]))
		assert_int(tex.get_height()).is_equal(int(frame_sheet[2]))

	# Arkhalis held projectile spawn and channel behavior.
	player.UseHeldOverrideForTest = true
	_select(player, "Arkhalis")
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("Arkhalis"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, "Arkhalis useTime 15 ticks")
	_close(float(player.LastSwingDuration), 25.0 / 60.0, "Arkhalis useAnimation 25 ticks")
	assert_int(int(player.ArkhalisHeldSpawnedForTest)).is_equal(1)
	var flurries := get_tree().get_nodes_in_group("arkhalis_held")
	assert_int(flurries.size()).is_equal(1)
	var held = flurries[0] if flurries.size() == 1 else null
	assert_object(held).is_not_null()
	if held == null:
		await Helper.dispose_world(self, world)
		return
	held.set_physics_process(false)
	assert_int(int(held.ProjectileId)).is_equal(595)
	assert_int(int(held.Damage)).is_equal(25)
	_close(float(held.Knockback), 4.0, "Arkhalis knockback 4")
	assert_int(int(held.ArmorPenetration)).is_equal(20)
	assert_int(int(held.VisualFrameCount)).is_equal(28)
	assert_bool(bool(held.ChannelActive)).is_true()
	assert_int(int(held.CurrentFrame)).is_equal(0)

	# Repeated use while an active held projectile exists does not duplicate it.
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.ArkhalisHeldSpawnedForTest)).is_equal(1)
	assert_int(get_tree().get_nodes_in_group("arkhalis_held").size()).is_equal(1)

	# Close-range hitbox: dummy within 68x64 px box takes damage; 5-tick immunity.
	var dummy = _spawn_dummy(world, player.global_position + Vector3(1.0, 0.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	held.StepTicksForTest(1)
	assert_int(int(held.CurrentFrame)).is_equal(1)
	assert_int(int(held.ElapsedTicks)).is_equal(1)
	assert_int(int(held.HitsRegistered)).is_equal(1)
	assert_str(str(held.LastHitTypeId)).is_equal(str(dummy.TypeId))
	assert_int(int(dummy.Health.CurrentHealth)).is_less(500000)
	var dealt := 500000 - int(dummy.Health.CurrentHealth)
	assert_bool(dealt >= 21 and dealt <= 30).override_failure_message(
		"Arkhalis base damage should be ~25 (+-variance), got %d" % dealt).is_true()
	var hp_after_first := int(dummy.Health.CurrentHealth)
	held.StepTicksForTest(4)
	assert_int(int(held.HitsRegistered)).override_failure_message(
		"5-tick per-target immunity should block immediate re-hit").is_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(hp_after_first)
	held.StepTicksForTest(1)
	assert_int(int(held.HitsRegistered)).override_failure_message(
		"Arkhalis should hit again after 5-tick immunity").is_equal(2)
	assert_int(int(dummy.Health.CurrentHealth)).is_less(hp_after_first)
	assert_int(int(held.CurrentFrame)).is_equal((1 + 5) % 28)

	# Enemy outside the 68x64 px hitbox is not hit.
	var far_dummy = _spawn_dummy(world, player.global_position + Vector3(4.0, 0.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hits_before_far := int(held.HitsRegistered)
	held.StepTicksForTest(6)
	assert_int(int(held.HitsRegistered)).is_greater_equal(hits_before_far)
	assert_int(int(far_dummy.Health.CurrentHealth)).override_failure_message(
		"Enemy outside the 68x64 px hitbox must not be hit").is_equal(500000)

	# Releasing use kills the held projectile.
	player.UseHeldOverrideForTest = false
	held.StepTicksForTest(1)
	assert_bool(bool(held.ChannelActive)).is_false()
	assert_bool(bool(held.Finished)).override_failure_message(
		"Arkhalis held projectile must die on release").is_true()
	await _clear_combat()

	# Switching selected item while channeling also kills the projectile.
	player.UseHeldOverrideForTest = true
	_select(player, "Arkhalis")
	player.UseSelectedItem()
	var held2 = player.ActiveArkhalisHeldForTest()
	assert_object(held2).is_not_null()
	if held2 != null:
		held2.set_physics_process(false)
		player.GiveItem("Meowmere", 1)
		player.SelectItemById("Meowmere")
		held2.StepTicksForTest(1)
		assert_bool(bool(held2.Finished)).override_failure_message(
			"Arkhalis projectile must die when item is deselected").is_true()
	await _clear_combat()
	player.UseHeldOverrideForTest = false

	# Feral Claws melee speed scales Arkhalis cooldown/swing animation.
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	player.UseHeldOverrideForTest = true
	_select(player, "Arkhalis")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0 / 1.12, "Arkhalis cooldown with melee speed")
	_close(float(player.LastSwingDuration), 25.0 / 60.0 / 1.12, "Arkhalis swing with melee speed")
	await _clear_combat()
	player.ClearEquippedGear()

	# Terragrim: Projectile 735, damage 17, KB 3, no armor penetration.
	player.UseHeldOverrideForTest = true
	player.ResetArkhalisHeldForTest()
	_select(player, "Terragrim")
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("Terragrim"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, "Terragrim useTime 15 ticks")
	_close(float(player.LastSwingDuration), 25.0 / 60.0, "Terragrim useAnimation 25 ticks")
	assert_int(int(player.ArkhalisHeldSpawnedForTest)).is_equal(1)
	var terra_flurries := get_tree().get_nodes_in_group("arkhalis_held")
	var terragrim = terra_flurries[0] if terra_flurries.size() == 1 else null
	assert_object(terragrim).is_not_null()
	if terragrim == null:
		await Helper.dispose_world(self, world)
		return
	terragrim.set_physics_process(false)
	assert_int(int(terragrim.ProjectileId)).is_equal(735)
	assert_int(int(terragrim.Damage)).is_equal(17)
	_close(float(terragrim.Knockback), 3.0, "Terragrim knockback 3")
	assert_int(int(terragrim.ArmorPenetration)).is_equal(0)
	assert_int(int(terragrim.VisualFrameCount)).is_equal(28)
	var dummy2 = _spawn_dummy(world, player.global_position + Vector3(0.9, 0.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	terragrim.StepTicksForTest(1)
	assert_int(int(dummy2.Health.CurrentHealth)).is_less(500000)
	assert_int(int(terragrim.HitsRegistered)).is_equal(1)
	var dealt2 := 500000 - int(dummy2.Health.CurrentHealth)
	assert_bool(dealt2 >= 13 and dealt2 <= 21).override_failure_message(
		"Terragrim base damage should be ~17 (+-variance), got %d" % dealt2).is_true()
	player.UseHeldOverrideForTest = false
	terragrim.StepTicksForTest(1)
	assert_bool(bool(terragrim.Finished)).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
