class_name TestChainWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 special chain weapons: Golem Fist (1297/262), KO Cannon (1314/271),
# Chain Knife (1325/273), Anchor (2424/383) and Chain Guillotines (3012/481).
# Data from Item.cs + Projectile.cs SetDefaults / aiStyle 13 / Anchor aiStyle 3.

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
	for group_name in ["vanilla_chain_projectile", "chain_weapon_projectile", "vanilla_flail_projectile", "flail_projectile", "vanilla_yoyo_projectile", "yoyo_projectile", "magic_projectile", "magic_hazard", "boomerang_projectile", "spear_projectile", "spear_secondary_projectile", "moon_event_enemy", "dropped_item"]:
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

func _chains(item_id: String = "") -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("vanilla_chain_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if item_id == "" or str(node.SourceItemId) == item_id:
				out.append(node)
	return out

func _use_chain(player: CharacterBody3D, item_id: String) -> void:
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

func test_chain_weapon_sprites_exist() -> void:
	for sprite_id in [262, 271, 273, 383, 481]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied chain weapon sprite Projectile_%d.png" % sprite_id).is_true()

func test_chain_weapon_use_dispatch_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# item: [projectile_id, damage, knockback, use_ticks, scale, throw_speed, return_speed, threshold_world]
	var cases := {
		"GolemFist": [262, 90, 12.0, 24, 1.0, 52.5, 112.5, 15.625],
		"KOCannon": [271, 40, 6.5, 28, 1.2, 28.125, 37.5, 6.25],
		"ChainKnife": [273, 12, 3.5, 20, 1.0, 22.5, 37.5, 4.6875],
		"Anchor": [383, 70, 8.0, 20, 1.0, 37.5, 30.0, 25.0],
		"ChainGuillotines": [481, 59, 3.25, 14, 1.0, 33.75, 112.5, 16.40625],
	}
	player.UseHeldOverrideForTest = true
	for item_id in cases:
		await _clear_combat()
		var e = cases[item_id]
		await _use_chain(player, item_id)
		player.UseSelectedItem()
		assert_int(int(player.Mana)).override_failure_message(
			"%s should be a melee chain weapon (no mana)" % item_id).is_equal(500)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown should be %d ticks" % [item_id, int(e[3])]).is_equal_approx(
				float(e[3]) / 60.0, 0.006)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should not be consumed" % item_id).is_equal(1)
		var spawned := _chains(item_id)
		assert_int(spawned.size()).override_failure_message(
			"%s UseSelectedItem should spawn one chain projectile" % item_id).is_equal(1)
		if spawned.size() != 1:
			continue
		var chain = spawned[0]
		assert_int(int(chain.ProjectileId)).override_failure_message(
			"%s projectile id" % item_id).is_equal(int(e[0]))
		assert_str(str(chain.SpriteName)).override_failure_message(
			"%s sprite" % item_id).is_equal("Projectile_%d" % int(e[0]))
		assert_int(int(chain.Damage)).override_failure_message(
			"%s damage" % item_id).is_equal(int(e[1]))
		assert_float(float(chain.Knockback)).override_failure_message(
			"%s knockback" % item_id).is_equal_approx(float(e[2]), 0.01)
		assert_float(float(chain.SpritePixelWorldSize)).override_failure_message(
			"%s sprite scale" % item_id).is_equal_approx(0.03125 * float(e[4]), 0.0002)
		assert_float(float(chain.ThrowSpeedWorld)).override_failure_message(
			"%s throw speed" % item_id).is_equal_approx(float(e[5]), 0.02)
		assert_float(float(chain.ReturnSpeedWorld)).override_failure_message(
			"%s return speed" % item_id).is_equal_approx(float(e[6]), 0.02)
		assert_float(float(chain.ReturnThresholdWorld)).override_failure_message(
			"%s return threshold" % item_id).is_equal_approx(float(e[7]), 0.01)
		assert_bool(bool(chain.ChainVisible)).override_failure_message(
			"%s chain visual" % item_id).is_true()
	player.UseHeldOverrideForTest = false
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_chain_knife_throw_hits_returns_and_no_duplicate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	var dummy = _spawn_dummy(world, _dummy_on_forward_line(player, 2.2))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_chain(player, "ChainKnife")
	player.UseSelectedItem()
	var chain = _chains("ChainKnife")[0] if _chains("ChainKnife").size() > 0 else null
	assert_object(chain).override_failure_message("Chain Knife did not spawn").is_not_null()
	if chain != null:
		assert_bool(chain.ChainVisible).is_true()
		assert_bool(chain.IsReturning).is_false()
		var saw_hit := false
		for _i in range(60):
			await get_tree().physics_frame
			if not is_instance_valid(chain) or chain.is_queued_for_deletion():
				break
			if int(chain.HitCount) > 0:
				saw_hit = true
				break
		assert_bool(saw_hit).override_failure_message(
			"Chain Knife should hit dummy on the forward line").is_true()
		if saw_hit:
			assert_int(int(chain.LastHitDamage)).override_failure_message(
				"Chain Knife should deal 12 ±15% damage").is_between(10, 14)
			assert_float(float(chain.LastHitKnockback)).is_equal_approx(3.5, 0.01)
			assert_int(hp_before - int(dummy.Health.CurrentHealth)).is_greater_equal(10)
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		assert_int(_chains("ChainKnife").size()).override_failure_message(
			"Active chain weapon must not duplicate on repeated UseSelectedItem").is_equal(1)
		var saw_returning := false
		var gone := false
		for _i in range(140):
			await get_tree().physics_frame
			if not is_instance_valid(chain) or chain.is_queued_for_deletion():
				gone = true
				break
			if bool(chain.IsReturning):
				saw_returning = true
		assert_bool(saw_returning).override_failure_message(
			"Chain Knife should return after the 150px threshold").is_true()
		assert_bool(gone).override_failure_message(
			"Chain Knife should despawn after returning to owner").is_true()
	player.UseHeldOverrideForTest = false
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_golem_fist_return_explosion_and_confused() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	var owner_center := player.global_position + Vector3.UP * 1.05
	# Place dummy off the flight line but inside the 200px Golem Fist return explosion.
	var dummy_pos := owner_center + Vector3.FORWARD * 15.625 + Vector3.RIGHT * 2.5 - Vector3.UP * 0.7
	var dummy = _spawn_dummy(world, dummy_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_chain(player, "GolemFist")
	player.UseSelectedItem()
	var chain = _chains("GolemFist")[0] if _chains("GolemFist").size() > 0 else null
	assert_object(chain).override_failure_message("Golem Fist did not spawn").is_not_null()
	if chain != null:
		chain.ForceSpecialProcForTest = true
		var exploded := false
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(chain) or chain.is_queued_for_deletion():
				break
			if bool(chain.ExplosionTriggered):
				exploded = true
				break
		assert_bool(exploded).override_failure_message(
			"Golem Fist should trigger its 200px return explosion at 500px").is_true()
		if exploded:
			assert_float(float(chain.ExplosionRadiusWorld)).is_equal_approx(3.125, 0.01)
			assert_int(int(chain.ExplosionHits)).override_failure_message(
				"Golem Fist explosion should hit the off-line dummy").is_greater_equal(1)
			assert_int(hp_before - int(dummy.Health.CurrentHealth)).override_failure_message(
				"Golem Fist explosion should deal at least 90 ±15% damage").is_greater_equal(76)
			assert_bool(dummy.HasDebuff("Confused")).override_failure_message(
				"Golem Fist explosion should apply Confused 1-2s").is_true()
			assert_str(str(chain.LastAppliedBuffId)).is_equal("Confused")
	player.UseHeldOverrideForTest = false
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_anchor_gravity_confused_hit_and_return() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	var dummy = _spawn_dummy(world, _dummy_on_forward_line(player, 3.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_chain(player, "Anchor")
	player.UseSelectedItem()
	var chain = _chains("Anchor")[0] if _chains("Anchor").size() > 0 else null
	assert_object(chain).override_failure_message("Anchor did not spawn").is_not_null()
	if chain != null:
		chain.ForceSpecialProcForTest = true
		assert_bool(chain.ChainVisible).is_true()
		var saw_hit := false
		for _i in range(40):
			await get_tree().physics_frame
			if not is_instance_valid(chain) or chain.is_queued_for_deletion():
				break
			if int(chain.HitCount) > 0:
				saw_hit = true
				break
		assert_bool(saw_hit).override_failure_message(
			"Anchor should hit dummy at 3 units").is_true()
		if saw_hit:
			assert_int(int(chain.LastHitDamage)).is_between(59, 81)
			assert_float(float(chain.LastHitKnockback)).is_equal_approx(8.0, 0.01)
			assert_int(hp_before - int(dummy.Health.CurrentHealth)).is_greater_equal(59)
			assert_bool(dummy.HasDebuff("Confused")).override_failure_message(
				"Anchor should apply Confused 1-2s").is_true()
			var remaining: float = float(dummy.GetDebuffRemaining("Confused"))
			assert_float(remaining).is_between(0.8, 2.1)
			assert_bool(chain.IsReturning).is_false()
		var saw_returning := false
		var gone := false
		for _i in range(180):
			await get_tree().physics_frame
			if not is_instance_valid(chain) or chain.is_queued_for_deletion():
				gone = true
				break
			if bool(chain.IsReturning):
				saw_returning = true
		assert_bool(saw_returning).override_failure_message(
			"Anchor should switch to return after 30 ticks (ai[1] >= 30)").is_true()
		assert_bool(gone).override_failure_message(
			"Anchor should despawn after returning to owner").is_true()
	player.UseHeldOverrideForTest = false
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
