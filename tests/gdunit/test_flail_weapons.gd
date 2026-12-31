class_name TestFlailWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 channeled flail family (Projectile.cs aiStyle 15 / AI_015_Flails):
# 9 weapons from Item.cs SetDefaults with exact useTime/damage/knockback/scale, AI_015
# throw/retract speeds & timeouts, 10-tick local immunity, on-hit status effects,
# FlowerPow petal projectiles (248) and DripplerFlail blood shots (928).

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
	for group_name in ["vanilla_flail_projectile", "flail_projectile", "vanilla_yoyo_projectile", "yoyo_projectile", "magic_projectile", "magic_hazard", "boomerang_projectile", "spear_projectile", "spear_secondary_projectile", "moon_event_enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn weapon test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
	return dummy

func _flails(item_id: String = "") -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("vanilla_flail_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if item_id == "" or str(node.SourceItemId) == item_id:
				out.append(node)
	return out

func _magic_fx(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if str(node.SourceItemId) == item_id:
				out.append(node)
	return out

func _use_flail(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _dummy_on_forward_line(player: CharacterBody3D, distance: float) -> Vector3:
	var owner_center := player.global_position + Vector3.UP * 1.05
	return owner_center + Vector3.FORWARD * distance - Vector3.UP * 0.7

func test_flail_sprites_exist() -> void:
	for sprite_id in [25, 26, 35, 63, 154, 247, 757, 947, 948, 248, 928]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied flail sprite Projectile_%d.png" % sprite_id).is_true()

func test_flail_use_dispatch_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# item: [projectile_id, damage, knockback, use_ticks, scale, throw_px, retract_px, timeout_ticks, kill_px]
	var cases := {
		"BallOHurt": [25, 15, 5.5, 45, 0.9, 14.0, 10.0, 15.0, 15.0],
		"BlueMoon": [26, 27, 6.0, 45, 0.8, 16.0, 13.0, 15.0, 17.0],
		"Sunfury": [35, 32, 6.75, 45, 0.8, 17.0, 14.0, 15.0, 18.0],
		"DaoofPow": [63, 50, 6.0, 45, 1.0, 21.0, 20.0, 13.0, 24.0],
		"TheMeatball": [154, 17, 5.5, 45, 0.8, 15.0, 11.0, 15.0, 16.0],
		"FlowerPow": [247, 65, 6.5, 40, 1.0, 23.0, 16.0, 13.0, 48.0],
		"DripplerFlail": [757, 55, 6.5, 40, 1.0, 22.0, 22.0, 13.0, 26.0],
		"Mace": [947, 9, 4.6, 45, 1.0, 12.0, 8.0, 13.0, 13.0],
		"FlamingMace": [948, 9, 4.6, 45, 1.0, 12.0, 8.0, 13.0, 13.0],
	}
	player.UseHeldOverrideForTest = true
	for item_id in cases:
		await _clear_combat()
		var e = cases[item_id]
		await _use_flail(player, item_id)
		player.UseSelectedItem()
		assert_int(int(player.Mana)).override_failure_message(
			"%s should be a melee flail (no mana)" % item_id).is_equal(500)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown should be %d ticks" % [item_id, int(e[3])]).is_equal_approx(
				float(e[3]) / 60.0, 0.006)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should not be consumed" % item_id).is_equal(1)
		var spawned := _flails(item_id)
		assert_int(spawned.size()).override_failure_message(
			"%s UseSelectedItem should spawn one flail" % item_id).is_equal(1)
		if spawned.size() != 1:
			continue
		var flail = spawned[0]
		assert_int(int(flail.ProjectileId)).override_failure_message(
			"%s projectile id" % item_id).is_equal(int(e[0]))
		assert_str(str(flail.SpriteName)).override_failure_message(
			"%s sprite" % item_id).is_equal("Projectile_%d" % int(e[0]))
		var base_damage := int(e[1])
		var damage := int(flail.Damage)
		var damage_ok := damage == base_damage
		if item_id == "Sunfury":
			damage_ok = damage == base_damage or damage == base_damage * 2
		assert_bool(damage_ok).override_failure_message(
			"%s damage expected %d, got %d" % [item_id, base_damage, damage]).is_true()
		assert_float(float(flail.Knockback)).override_failure_message(
			"%s knockback" % item_id).is_equal_approx(float(e[2]), 0.01)
		assert_float(float(flail.SpritePixelWorldSize)).override_failure_message(
			"%s sprite scale" % item_id).is_equal_approx(0.03125 * float(e[4]), 0.0002)
		assert_float(float(flail.ThrowSpeedWorld)).override_failure_message(
			"%s throw speed" % item_id).is_equal_approx(float(e[5]) * 1.875, 0.02)
		assert_float(float(flail.RetractSpeedWorld)).override_failure_message(
			"%s retract speed" % item_id).is_equal_approx(float(e[6]) * 1.875, 0.02)
		assert_float(float(flail.OutRangeWorld)).override_failure_message(
			"%s out range" % item_id).is_equal_approx(float(e[5]) * float(e[7]) * 0.03125, 0.02)
		assert_float(float(flail.ReturnKillDistanceWorld)).override_failure_message(
			"%s return kill distance" % item_id).is_equal_approx(float(e[8]) * 0.03125, 0.01)
		assert_float(float(flail.TimeoutTicks)).override_failure_message(
			"%s timeout" % item_id).is_equal_approx(float(e[7]), 0.01)
		assert_bool(bool(flail.ChainVisible)).override_failure_message(
			"%s chain visual" % item_id).is_true()
	player.UseHeldOverrideForTest = false
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_flail_throw_hits_returns_and_no_duplicate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	var dummy = _spawn_dummy(world, _dummy_on_forward_line(player, 2.2))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_flail(player, "BlueMoon")
	player.UseSelectedItem()
	var flail = _flails("BlueMoon")[0] if _flails("BlueMoon").size() > 0 else null
	assert_object(flail).override_failure_message("BlueMoon flail did not spawn").is_not_null()
	if flail != null:
		assert_bool(flail.ChainVisible).is_true()
		assert_bool(flail.IsReturning).is_false()
		var saw_hit := false
		for _i in range(60):
			await get_tree().physics_frame
			if not is_instance_valid(flail) or flail.is_queued_for_deletion():
				break
			if int(flail.HitCount) > 0:
				saw_hit = true
				break
		assert_bool(saw_hit).override_failure_message(
			"BlueMoon flail should hit dummy on the forward line").is_true()
		if saw_hit:
			assert_int(int(flail.LastHitDamage)).override_failure_message(
				"BlueMoon hit should deal 27 ±15%").is_between(23, 31)
			assert_float(float(flail.LastHitKnockback)).is_equal_approx(6.0, 0.01)
			assert_int(hp_before - int(dummy.Health.CurrentHealth)).is_greater_equal(22)
		# Held-use repeated call while flail is out must not spawn duplicates.
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		assert_int(_flails("BlueMoon").size()).override_failure_message(
			"Active flail must not duplicate on repeated UseSelectedItem").is_equal(1)
		var saw_returning := false
		var gone := false
		for _i in range(140):
			await get_tree().physics_frame
			if not is_instance_valid(flail) or flail.is_queued_for_deletion():
				gone = true
				break
			if bool(flail.IsReturning):
				saw_returning = true
		assert_bool(saw_returning).override_failure_message(
			"Flail should enter return phase after AI_015 timeout").is_true()
		assert_bool(gone).override_failure_message(
			"Flail should despawn after returning to owner").is_true()
	player.UseHeldOverrideForTest = false
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_flail_on_hit_status_buffs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	var cases := {
		"Sunfury": "OnFire",
		"DaoofPow": "Confused",
		"FlamingMace": "OnFire",
	}
	for item_id in cases:
		await _clear_combat()
		player.UseHeldOverrideForTest = true
		player.AimOverrideForTest = Vector3.FORWARD
		var dummy = _spawn_dummy(world, _dummy_on_forward_line(player, 2.2))
		await get_tree().physics_frame
		await get_tree().physics_frame
		await _use_flail(player, item_id)
		player.UseSelectedItem()
		var spawned := _flails(item_id)
		assert_int(spawned.size()).override_failure_message(item_id + " spawn").is_equal(1)
		if spawned.size() != 1:
			continue
		var flail = spawned[0]
		flail.ForceSpecialProcForTest = true
		var got_hit := false
		for _i in range(80):
			await get_tree().physics_frame
			if not is_instance_valid(flail) or flail.is_queued_for_deletion():
				break
			if int(flail.HitCount) >= 1:
				got_hit = true
				break
		assert_bool(got_hit).override_failure_message(item_id + " should hit dummy").is_true()
		if not got_hit:
			continue
		var expected_buff := str(cases[item_id])
		assert_bool(dummy.HasDebuff(expected_buff)).override_failure_message(
			"%s should apply %s" % [item_id, expected_buff]).is_true()
		assert_str(str(flail.LastAppliedBuffId)).is_equal(expected_buff)
		if item_id == "Sunfury":
			assert_float(float(dummy.GetDebuffRemaining("OnFire"))).is_greater(4.5)
		elif item_id == "DaoofPow":
			assert_float(float(dummy.GetDebuffRemaining("Confused"))).is_greater(1.8)
		elif item_id == "FlamingMace":
			assert_float(float(dummy.GetDebuffRemaining("OnFire"))).is_greater(1.8)
		player.UseHeldOverrideForTest = false
		dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_flower_pow_petals_and_drippler_blood_shots() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# FlowerPow: spawns Projectile 248 at the nearest target every 20 ticks.
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	var dummy = _spawn_dummy(world, _dummy_on_forward_line(player, 3.5))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_flail(player, "FlowerPow")
	player.UseSelectedItem()
	var flower = _flails("FlowerPow")[0] if _flails("FlowerPow").size() > 0 else null
	assert_object(flower).override_failure_message("FlowerPow flail did not spawn").is_not_null()
	if flower != null:
		var flower_damage := int(flower.Damage)
		var saw_petal := false
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(flower) or flower.is_queued_for_deletion():
				break
			if int(flower.PetalsSpawned) >= 1:
				saw_petal = true
				break
		assert_bool(saw_petal).override_failure_message(
			"FlowerPow should emit a Projectile 248 petal after 20 ticks").is_true()
		if saw_petal:
			assert_int(int(flower.PetalsSpawned)).is_greater_equal(1)
			var petals := _magic_fx("FlowerPow")
			assert_bool(petals.size() >= 1).override_failure_message(
				"FlowerPow petal MagicProjectile should exist").is_true()
			if petals.size() >= 1:
				assert_str(str(petals[0].SpriteName)).is_equal("Projectile_248")
				assert_int(int(petals[0].Damage)).is_equal(int(flower_damage / 1.5))
				assert_float(petals[0].Velocity.length()).is_equal_approx(14.0 * 1.875, 0.1)
	player.UseHeldOverrideForTest = false
	dummy.queue_free()
	await _clear_combat()
	# DripplerFlail: spawns Projectile 928 blood shot while throwing.
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	var dummy2 = _spawn_dummy(world, _dummy_on_forward_line(player, 3.5))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_flail(player, "DripplerFlail")
	player.UseSelectedItem()
	var drippler = _flails("DripplerFlail")[0] if _flails("DripplerFlail").size() > 0 else null
	assert_object(drippler).override_failure_message("DripplerFlail did not spawn").is_not_null()
	if drippler != null:
		var drippler_damage := int(drippler.Damage)
		for _i in range(3):
			await get_tree().physics_frame
		assert_int(int(drippler.BloodShotsSpawned)).override_failure_message(
			"DripplerFlail should spawn one blood shot on throw").is_equal(1)
		var bloods := _magic_fx("DripplerFlail")
		assert_bool(bloods.size() >= 1).override_failure_message(
			"DripplerFlail blood MagicProjectile should exist").is_true()
		if bloods.size() >= 1:
			assert_str(str(bloods[0].SpriteName)).is_equal("Projectile_928")
			assert_int(int(bloods[0].Damage)).is_equal(drippler_damage)
			assert_float(bloods[0].Velocity.length()).is_equal_approx(22.0 * 1.875 * 0.39, 0.2)
	player.UseHeldOverrideForTest = false
	dummy2.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
