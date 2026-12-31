class_name TestYoyoWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 yoyo family (Projectile.cs aiStyle 99 / AI_099_2_Yoyos):
# 17 weapons not covered by the existing Terrarian/Kraken/Reds/Valkyrie branch,
# from Item.cs + ProjectileID.Sets.YoyosLifeTimeMultiplier / MaximumRange / TopSpeed.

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
	for group_name in ["vanilla_yoyo_projectile", "yoyo_projectile", "magic_projectile", "magic_hazard", "boomerang_projectile", "spear_projectile", "spear_secondary_projectile", "moon_event_enemy", "dropped_item"]:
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

func _yoyos(item_id: String = "") -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("vanilla_yoyo_projectile"):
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

func _use_yoyo(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _hover_dummy_position(player: CharacterBody3D, range_world: float) -> Vector3:
	var owner_center := player.global_position + Vector3.UP * 1.05
	return owner_center + Vector3.FORWARD * (range_world - 0.2) - Vector3.UP * 0.7

func test_yoyo_sprites_exist() -> void:
	for sprite_id in [534, 541, 542, 543, 544, 545, 546, 547, 548, 549, 552, 553, 555, 562, 563, 564, 999, 1125, 1134, 1135, 1130, 566]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied yoyo sprite Projectile_%d.png" % sprite_id).is_true()

func test_yoyo_use_dispatch_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# item: [projectile_id, damage, knockback, scale, range_px, top_speed_px, life_seconds]
	var cases := {
		"Code1": [534, 21, 3.25, 1.0, 215.0, 13.0, 9.0],
		"WoodYoyo": [541, 9, 2.5, 1.0, 130.0, 9.0, 3.0],
		"CorruptYoyo": [542, 16, 4.5, 1.0, 195.0, 12.5, 7.0],
		"CrimsonYoyo": [543, 17, 4.0, 1.0, 207.0, 12.0, 6.0],
		"JungleYoyo": [544, 18, 3.75, 1.0, 215.0, 13.0, 8.0],
		"Cascade": [545, 27, 4.3, 1.0, 235.0, 14.0, 13.0],
		"Chik": [546, 34, 3.3, 1.0, 275.0, 15.0, 16.0],
		"Code2": [547, 54, 3.8, 1.1, 280.0, 17.0, -1.0],
		"Rally": [548, 14, 3.5, 1.0, 170.0, 11.0, 5.0],
		"Yelets": [549, 60, 3.1, 1.0, 290.0, 16.0, 14.0],
		"Amarok": [552, 47, 2.8, 1.0, 270.0, 14.0, 15.0],
		"HelFire": [553, 43, 4.5, 1.0, 330.0, 15.0, 12.0],
		"TheEyeOfCthulhu": [555, 115, 3.5, 1.15, 360.0, 16.5, -1.0],
		"FormatC": [562, 40, 3.25, 1.0, 320.0, 17.0, 16.0],
		"Gradient": [563, 53, 3.8, 1.05, 250.0, 16.0, 30.0],
		"Valor": [564, 28, 3.85, 1.075, 225.0, 14.0, 11.0],
		"HiveFive": [999, 24, 3.75, 1.0, 225.0, 14.0, 11.0],
	}
	player.UseHeldOverrideForTest = false
	for item_id in cases:
		await _clear_combat()
		var e = cases[item_id]
		await _use_yoyo(player, item_id)
		player.UseSelectedItem()
		assert_int(int(player.Mana)).override_failure_message(
			"%s should be a melee yoyo (no mana)" % item_id).is_equal(500)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown should be 25 ticks" % item_id).is_equal_approx(25.0 / 60.0, 0.006)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should not be consumed" % item_id).is_equal(1)
		var spawned := _yoyos(item_id)
		assert_int(spawned.size()).override_failure_message(
			"%s UseSelectedItem should spawn one yoyo" % item_id).is_equal(1)
		if spawned.size() != 1:
			continue
		var yoyo = spawned[0]
		assert_int(int(yoyo.ProjectileId)).override_failure_message(
			"%s projectile id" % item_id).is_equal(int(e[0]))
		assert_str(str(yoyo.SpriteName)).override_failure_message(
			"%s sprite" % item_id).is_equal("Projectile_%d" % int(e[0]))
		var base_damage := int(e[1])
		var damage := int(yoyo.Damage)
		var damage_ok := damage == base_damage
		if item_id == "FormatC":
			damage_ok = damage == base_damage or damage == base_damage * 2
		assert_bool(damage_ok).override_failure_message(
			"%s damage expected %d, got %d" % [item_id, base_damage, damage]).is_true()
		assert_float(float(yoyo.Knockback)).override_failure_message(
			"%s knockback" % item_id).is_equal_approx(float(e[2]), 0.01)
		assert_float(float(yoyo.SpritePixelWorldSize)).override_failure_message(
			"%s sprite scale" % item_id).is_equal_approx(0.03125 * float(e[3]), 0.0002)
		assert_float(float(yoyo.RangeWorld)).override_failure_message(
			"%s range" % item_id).is_equal_approx(float(e[4]) * 0.03125, 0.01)
		assert_float(float(yoyo.TopSpeedWorldPerSec)).override_failure_message(
			"%s top speed" % item_id).is_equal_approx(float(e[5]) * 1.875, 0.02)
		assert_float(float(yoyo.LifetimeSeconds)).override_failure_message(
			"%s lifetime" % item_id).is_equal_approx(float(e[6]), 0.01)
		assert_bool(bool(yoyo.ChainVisible)).override_failure_message(
			"%s chain visual" % item_id).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_yoyo_flight_hover_follows_aim_returns_and_no_duplicate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	await _use_yoyo(player, "Valor")
	player.UseSelectedItem()
	var yoyo = _yoyos("Valor")[0] if _yoyos("Valor").size() > 0 else null
	assert_object(yoyo).override_failure_message("Valor yoyo did not spawn").is_not_null()
	if yoyo != null:
		assert_bool(yoyo.ChainVisible).is_true()
		assert_bool(yoyo.IsHovering).is_false()
		var hovered := false
		for _i in range(150):
			await get_tree().physics_frame
			if bool(yoyo.IsHovering):
				hovered = true
				break
		assert_bool(hovered).override_failure_message(
			"Held yoyo should reach and hover at max range").is_true()
		if hovered:
			assert_bool(yoyo.IsReturning).is_false()
			var owner_center: Vector3 = player.global_position + Vector3.UP * 1.05
			var hover_distance: float = owner_center.distance_to(yoyo.global_position)
			assert_float(hover_distance).override_failure_message(
				"Held yoyo should hover near YoyosMaximumRange").is_equal_approx(
					float(yoyo.RangeWorld), 0.8)
			assert_int(int(yoyo.HoverTicks)).is_greater(0)
			var hover_x_before: float = yoyo.global_position.x
			player.AimOverrideForTest = Vector3.RIGHT
			for _i in range(40):
				await get_tree().physics_frame
			assert_bool(yoyo.global_position.x > hover_x_before + 0.5).override_failure_message(
				"Hovering yoyo should follow the aim direction").is_true()
		# Channeled held-use repeats must not spawn a second yoyo.
		player.AimOverrideForTest = Vector3.FORWARD
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		assert_int(_yoyos("Valor").size()).override_failure_message(
			"Repeated held use must not duplicate the active yoyo").is_equal(1)
		player.UseHeldOverrideForTest = false
		var returning := false
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(yoyo) or bool(yoyo.IsReturning):
				returning = true
				break
		assert_bool(returning).override_failure_message(
			"Releasing use should recall the yoyo").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_yoyo_lifetime_auto_return_uses_vanilla_multiplier() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	await _use_yoyo(player, "WoodYoyo")
	player.UseSelectedItem()
	var yoyo = _yoyos("WoodYoyo")[0] if _yoyos("WoodYoyo").size() > 0 else null
	assert_object(yoyo).override_failure_message("WoodYoyo did not spawn").is_not_null()
	if yoyo != null:
		assert_float(float(yoyo.LifetimeSeconds)).override_failure_message(
			"WoodYoyo YoyosLifeTimeMultiplier 3s at default meleeSpeed").is_equal_approx(3.0, 0.02)
		var returned := false
		for _i in range(240):
			await get_tree().physics_frame
			if not is_instance_valid(yoyo) or yoyo.is_queued_for_deletion() or bool(yoyo.IsReturning):
				returned = true
				break
		assert_bool(returned).override_failure_message(
			"Held WoodYoyo should auto-return after 3 seconds").is_true()
	player.UseHeldOverrideForTest = false
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_chik_every_third_hit_doubles_damage_and_spawns_shards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	var range_world := 275.0 * 0.03125
	var dummy = _spawn_dummy(world, _hover_dummy_position(player, range_world))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_yoyo(player, "Chik")
	player.UseSelectedItem()
	var yoyo = _yoyos("Chik")[0] if _yoyos("Chik").size() > 0 else null
	assert_object(yoyo).override_failure_message("Chik yoyo did not spawn").is_not_null()
	if yoyo != null:
		var saw_three_hits := false
		var hit_damages: Array = []
		var last_hit_count := 0
		for _i in range(420):
			await get_tree().physics_frame
			if not is_instance_valid(yoyo) or yoyo.is_queued_for_deletion():
				break
			if int(yoyo.HitCount) > last_hit_count:
				last_hit_count = int(yoyo.HitCount)
				hit_damages.append(int(yoyo.LastHitDamage))
			if int(yoyo.HitCount) >= 3:
				saw_three_hits = true
				break
		assert_bool(saw_three_hits).override_failure_message(
			"Chik should land three hits while hovering at the target").is_true()
		if saw_three_hits:
			assert_int(hit_damages.size()).is_greater_equal(3)
			assert_int(int(hit_damages[0])).override_failure_message(
				"Chik 1st hit should deal 34 ±15%").is_between(29, 39)
			assert_int(int(hit_damages[1])).override_failure_message(
				"Chik 2nd hit should deal 34 ±15%").is_between(29, 39)
			assert_int(int(hit_damages[2])).override_failure_message(
				"Chik every 3rd hit should deal 2x 34 ±15% = 58..78").is_between(58, 78)
			assert_int(int(yoyo.LastHitDamage)).override_failure_message(
				"Chik every 3rd hit should deal 2x 34 ±15% = 58..78").is_between(58, 78)
			assert_int(int(yoyo.ChikShardsSpawned)).override_failure_message(
				"Chik every 3rd hit should spawn five Projectile 1134 shards").is_equal(5)
			assert_int(int(yoyo.SpecialProcCount)).is_greater_equal(1)
			assert_str(str(yoyo.LastSpecialEffect)).is_equal("ChikShards")
			var shards := _magic_fx("Chik")
			assert_int(shards.size()).override_failure_message(
				"Chik shard projectiles should be present").is_equal(5)
			assert_int(hp_before - int(dummy.Health.CurrentHealth)).is_greater_equal(115)
	player.UseHeldOverrideForTest = false
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_eye_of_cthulhu_every_seventh_hit_doubles_damage_and_spawns_shockwave() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	var range_world := 360.0 * 0.03125
	var dummy = _spawn_dummy(world, _hover_dummy_position(player, range_world))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_yoyo(player, "TheEyeOfCthulhu")
	player.UseSelectedItem()
	var yoyo = _yoyos("TheEyeOfCthulhu")[0] if _yoyos("TheEyeOfCthulhu").size() > 0 else null
	assert_object(yoyo).override_failure_message("The Eye of Cthulhu yoyo did not spawn").is_not_null()
	if yoyo != null:
		var saw_seventh := false
		var hit_damages: Array = []
		var last_hit_count := 0
		for _i in range(520):
			await get_tree().physics_frame
			if not is_instance_valid(yoyo) or yoyo.is_queued_for_deletion():
				break
			if int(yoyo.HitCount) > last_hit_count:
				last_hit_count = int(yoyo.HitCount)
				hit_damages.append(int(yoyo.LastHitDamage))
			if int(yoyo.HitCount) >= 7:
				saw_seventh = true
				break
		assert_bool(saw_seventh).override_failure_message(
			"The Eye of Cthulhu should land seven hits while hovering at the target").is_true()
		if saw_seventh:
			assert_int(hit_damages.size()).is_greater_equal(7)
			if hit_damages.size() >= 7:
				for idx in range(6):
					assert_int(int(hit_damages[idx])).override_failure_message(
						"Eye of Cthulhu hits 1-6 should deal 115 ±15%").is_between(97, 133)
				assert_int(int(hit_damages[6])).override_failure_message(
					"Every 7th Eye of Cthulhu hit should deal 2x 115 ±15% = 195..265").is_between(195, 266)
			assert_int(int(yoyo.LastHitDamage)).override_failure_message(
				"Every 7th Eye of Cthulhu hit should deal 2x 115 ±15% = 195..265").is_between(195, 266)
			assert_int(int(yoyo.EyeShockwavesSpawned)).is_equal(1)
			assert_str(str(yoyo.LastSpecialEffect)).is_equal("EyeShockwave")
			assert_int(_magic_fx("TheEyeOfCthulhu").size()).is_greater_equal(1)
			assert_int(hp_before - int(dummy.Health.CurrentHealth)).is_greater_equal(780)
	player.UseHeldOverrideForTest = false
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_yoyo_status_buffs_and_cascade_hive_procs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	# item -> [range_world, expected buff, expected special effect]
	var cases := {
		"Yelets": [290.0 * 0.03125, "Ichor", ""],
		"HelFire": [330.0 * 0.03125, "OnFire3", ""],
		"Amarok": [270.0 * 0.03125, "Frostburn", ""],
		"Cascade": [235.0 * 0.03125, "OnFire", "CascadeFireball"],
		"HiveFive": [225.0 * 0.03125, "", "HiveBee"],
	}
	for item_id in cases:
		await _clear_combat()
		var e = cases[item_id]
		player.UseHeldOverrideForTest = true
		player.AimOverrideForTest = Vector3.FORWARD
		var dummy = _spawn_dummy(world, _hover_dummy_position(player, float(e[0])))
		await get_tree().physics_frame
		await get_tree().physics_frame
		await _use_yoyo(player, item_id)
		player.UseSelectedItem()
		var spawned := _yoyos(item_id)
		assert_int(spawned.size()).override_failure_message(item_id + " spawn").is_equal(1)
		if spawned.size() != 1:
			continue
		var yoyo = spawned[0]
		yoyo.ForceSpecialProcForTest = true
		var got_hit := false
		for _i in range(200):
			await get_tree().physics_frame
			if not is_instance_valid(yoyo) or yoyo.is_queued_for_deletion():
				break
			if int(yoyo.HitCount) >= 1:
				got_hit = true
				break
		assert_bool(got_hit).override_failure_message(item_id + " should hit dummy").is_true()
		if not got_hit:
			continue
		var expected_buff := str(e[1])
		var expected_effect := str(e[2])
		if expected_buff != "":
			assert_bool(dummy.HasDebuff(expected_buff)).override_failure_message(
				"%s should apply %s" % [item_id, expected_buff]).is_true()
			assert_str(str(yoyo.LastAppliedBuffId)).is_equal(expected_buff)
		if expected_effect != "":
			var saw_effect := false
			for _i in range(80):
				await get_tree().physics_frame
				if not is_instance_valid(yoyo) or yoyo.is_queued_for_deletion():
					break
				if str(yoyo.LastSpecialEffect) == expected_effect:
					saw_effect = true
					break
			assert_bool(saw_effect).override_failure_message(
				"%s should proc %s" % [item_id, expected_effect]).is_true()
			assert_int(int(yoyo.SpecialProcCount)).is_greater_equal(1)
			if expected_effect == "CascadeFireball":
				assert_int(int(yoyo.CascadeFireballsSpawned)).is_greater_equal(1)
				var fireballs := _magic_fx("Cascade")
				assert_bool(fireballs.size() >= 1).override_failure_message(
					"Cascade should spawn Projectile 1125 fireball").is_true()
				if fireballs.size() >= 1:
					assert_str(str(fireballs[0].SpriteName)).is_equal("Projectile_1125")
					assert_int(int(fireballs[0].Damage)).is_equal(int(int(yoyo.Damage) * 2))
			if expected_effect == "HiveBee":
				assert_int(int(yoyo.HiveBeesSpawned)).is_greater_equal(1)
				var bees := _magic_fx("HiveFive")
				assert_bool(bees.size() >= 1).override_failure_message(
					"HiveFive should spawn Projectile 566 bee").is_true()
				if bees.size() >= 1:
					assert_str(str(bees[0].SpriteName)).is_equal("Projectile_566")
					assert_int(int(bees[0].SpriteFrames)).is_equal(4)
					assert_int(int(bees[0].Damage)).is_equal(int(int(yoyo.Damage) / 2))
		player.UseHeldOverrideForTest = false
		dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
