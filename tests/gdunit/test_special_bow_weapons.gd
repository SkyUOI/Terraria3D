class_name TestSpecialBowWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 non-channel bow batch (24 bows):
# WoodenBow 39, AshWoodBow 5282, BorealWoodBow 2747, CopperBow 3504,
# DemonBow 44, EbonwoodBow 655, GoldBow 3516, HellwingBow 3019, IceBow 725,
# IronBow 99, LeadBow 3492, PalmWoodBow 2515, PearlwoodBow 661,
# PlatinumBow 3480, RichMahoganyBow 658, ShadewoodBow 923, ShadowFlameBow 3052,
# SilverBow 3510, TendonBow 796, TinBow 3498, TungstenBow 3486,
# DaedalusStormbow 3029, ChlorophyteShotbow 1229, BloodRainBow 4381.

const STANDARD_BOWS := [
	# [id, damage, useTime, shootSpeed, knockback]
	["WoodenBow", 4, 30, 6.1, 0.0],
	["AshWoodBow", 10, 25, 6.6, 0.0],
	["BorealWoodBow", 6, 29, 6.6, 0.0],
	["CopperBow", 6, 29, 6.6, 0.0],
	["DemonBow", 14, 25, 6.7, 1.0],
	["EbonwoodBow", 8, 28, 6.6, 0.0],
	["GoldBow", 11, 26, 6.6, 0.0],
	["IceBow", 39, 14, 10.0, 4.5],
	["IronBow", 8, 28, 6.6, 0.0],
	["LeadBow", 9, 27, 6.6, 0.0],
	["PalmWoodBow", 6, 29, 6.6, 0.0],
	["PearlwoodBow", 12, 20, 7.0, 0.0],
	["PlatinumBow", 13, 25, 6.6, 0.0],
	["RichMahoganyBow", 6, 29, 6.6, 0.0],
	["ShadewoodBow", 8, 28, 6.6, 0.0],
	["SilverBow", 9, 27, 6.6, 0.0],
	["TendonBow", 19, 30, 6.7, 1.0],
	["TinBow", 7, 28, 6.6, 0.0],
	["TungstenBow", 10, 26, 6.6, 0.0],
]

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
	for group_name in ["special_arrow_projectile", "special_ammo_projectile",
			"special_gun_projectile", "ranged_projectile", "arrow_projectile",
			"crystal_shard_projectile", "dropped_item", "vanilla_dust",
			"confetti_dust", "moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _use_bow(player: CharacterBody3D, item_id: String, ammo_id: String = "WoodenArrow",
		ammo_count: int = 50, use_ammo_slot: bool = false) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem(item_id, 1)
	if use_ammo_slot and ammo_id != "":
		player.SetAmmoSlotForTest(0, ammo_id, ammo_count, 0)
	elif ammo_id != "":
		player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _arrows(projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_arrow_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.Finished):
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn bow test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func test_special_bow_sprites_exist() -> void:
	for sprite_id in [485, 495, 819]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing special bow projectile sprite Projectile_%d.png" % sprite_id).is_true()

func test_standard_bows_vanilla_stats_and_arrow_consumption() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	for row in STANDARD_BOWS:
		await _clear_combat()
		var item_id := str(row[0])
		var base_damage := int(row[1])
		var use_ticks := int(row[2])
		var shoot_speed := float(row[3])
		var base_kb := float(row[4])
		await _use_bow(player, item_id, "WoodenArrow", 5)
		player.UseSelectedItem()
		assert_float(float(player.UseCooldownRemaining)).override_failure_message(
			"%s cooldown should be %d ticks" % [item_id, use_ticks]).is_equal_approx(
				float(use_ticks) / 60.0, 0.006)
		assert_int(int(player.CountInventoryItem("WoodenArrow"))).override_failure_message(
			"%s should consume one Arrow" % item_id).is_equal(4)
		var arrows := _arrows(1)
		assert_int(arrows.size()).override_failure_message(
			"%s should fire one Projectile 1 arrow" % item_id).is_equal(1)
		if arrows.size() != 1:
			continue
		var a = arrows[0]
		assert_str(str(a.SpriteName)).is_equal("Projectile_1")
		assert_int(int(a.Damage)).override_failure_message(
			"%s + WoodenArrow damage expected %d, got %d" % [item_id, base_damage + 5, int(a.Damage)]).is_equal(base_damage + 5)
		assert_float(float(a.Knockback)).override_failure_message(
			"%s + WoodenArrow knockback expected %.2f, got %.2f" % [item_id, base_kb + 2.0, float(a.Knockback)]).is_equal_approx(base_kb + 2.0, 0.02)
		var expected_speed := (shoot_speed + 3.0) * 1.875
		assert_float(a.Velocity.dot(forward)).override_failure_message(
			"%s + WoodenArrow forward speed expected %.4f, got %.4f" % [item_id, expected_speed, a.Velocity.dot(forward)]).is_equal_approx(expected_speed, 0.05)
		assert_int(int(a.ExtraUpdates)).is_equal(0)
		assert_float(float(a.GravityPxPerUpdateSquared)).is_equal_approx(0.1, 0.0005)
		assert_int(int(a.GravityDelayUpdates)).is_equal(15)
	# Endless Quiver is never consumed; ammo slot takes priority over main inventory.
	await _clear_combat()
	await _use_bow(player, "WoodenBow", "EndlessQuiver", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessQuiver"))).is_equal(1)
	assert_int(_arrows(1).size()).is_equal(1)
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("WoodenBow", 1)
	player.GiveItem("WoodenArrow", 5)
	player.SetAmmoSlotForTest(0, "FlamingArrow", 5, 0)
	assert_bool(player.SelectItemById("WoodenBow")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_arrows(2).size()).override_failure_message(
		"Ammo slot FlamingArrow should fire Projectile 2 before main inventory").is_equal(1)
	assert_int(int(player.GetSpecialRangedAmmoSlotAmountForTest(0))).is_equal(4)
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).is_equal(5)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_hellwing_bow_projectile_485_and_ammo_override() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# WoodenArrow (Projectile 1) -> Projectile 485 Hellwing (5 frames, penetrate -1).
	await _clear_combat()
	await _use_bow(player, "HellwingBow", "WoodenArrow", 5)
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).is_equal_approx(13.0 / 60.0, 0.006)
	var arrows := _arrows(485)
	assert_int(arrows.size()).override_failure_message(
		"Hellwing Bow + WoodenArrow should fire Projectile 485").is_equal(1)
	if arrows.size() == 1:
		var a = arrows[0]
		assert_str(str(a.SpriteName)).is_equal("Projectile_485")
		assert_int(int(a.SpriteFrames)).is_equal(5)
		assert_int(int(a.PierceRemaining)).is_equal(-1)
		assert_int(int(a.TimeLeftUpdates)).is_equal(1200)
		assert_int(int(a.Damage)).override_failure_message(
			"Hellwing Bow damage should be 22+5=27, got %d" % int(a.Damage)).is_equal(27)
		assert_float(float(a.Knockback)).is_equal_approx(7.5, 0.02) # 5.5 + 2
		assert_float(a.Velocity.length()).is_equal_approx(16.875, 0.05) # (6+3)*1.875
		assert_float(float(a.SteeringBlendDenominator)).is_equal_approx(40.0, 0.01)
		assert_float(a.SteeringTargetVelocity.length()).override_failure_message(
			"Hellwing steering target should be the rotated aim velocity vector").is_equal_approx(16.875, 0.05)
		assert_float(a.SteeringTargetVelocity.normalized().dot(forward)).is_greater(0.9)
	# Non-WoodenArrow ammo uses its own projectile (FlamingArrow -> Projectile 2)
	# while still applying vanilla bow stats.
	await _clear_combat()
	await _use_bow(player, "HellwingBow", "FlamingArrow", 5)
	player.UseSelectedItem()
	var flaming := _arrows(2)
	assert_int(flaming.size()).override_failure_message(
		"Hellwing Bow + FlamingArrow should keep Projectile 2").is_equal(1)
	assert_int(_arrows(485).size()).is_equal(0)
	if flaming.size() == 1:
		assert_int(int(flaming[0].Damage)).is_equal(29) # 22 + 7
		assert_float(flaming[0].Velocity.length()).is_equal_approx(17.8125, 0.05) # (6+3.5)*1.875
		assert_float(flaming[0].SteeringTargetVelocity.length()).is_equal_approx(0.0, 0.001)
	# Endless Quiver maps to Projectile 1 so it also fires 485 and is not consumed.
	await _clear_combat()
	await _use_bow(player, "HellwingBow", "EndlessQuiver", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessQuiver"))).is_equal(1)
	assert_int(_arrows(485).size()).is_equal(1)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_shadowflame_bow_forced_projectile_495_and_debuff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	await _use_bow(player, "ShadowFlameBow", "WoodenArrow", 5)
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).is_equal_approx(20.0 / 60.0, 0.006)
	var arrows := _arrows(495)
	assert_int(arrows.size()).override_failure_message(
		"ShadowFlame Bow should always fire Projectile 495").is_equal(1)
	if arrows.size() == 1:
		var a = arrows[0]
		assert_str(str(a.SpriteName)).is_equal("Projectile_495")
		assert_int(int(a.PierceRemaining)).is_equal(3)
		assert_int(int(a.TimeLeftUpdates)).is_equal(1200)
		assert_int(int(a.Damage)).is_equal(52) # 47 + 5
		assert_float(float(a.Knockback)).is_equal_approx(6.5, 0.02) # 4.5 + 2
		assert_float(float(a.GravityPxPerUpdateSquared)).is_equal_approx(0.04, 0.0005)
		assert_int(int(a.GravityDelayUpdates)).is_equal(30)
		assert_float(a.Velocity.dot(forward)).is_equal_approx(26.25, 0.05) # (11+3)*1.875
		assert_int(int(a.CritChance)).is_greater_equal(3)
	# FlamingArrow still fires Projectile 495 with ammo damage/speed applied.
	await _clear_combat()
	await _use_bow(player, "ShadowFlameBow", "FlamingArrow", 5)
	player.UseSelectedItem()
	var flaming := _arrows(495)
	assert_int(flaming.size()).is_equal(1)
	if flaming.size() == 1:
		assert_int(int(flaming[0].Damage)).is_equal(54) # 47 + 7
		assert_float(flaming[0].Velocity.dot(forward)).is_equal_approx(27.1875, 0.05) # (11+3.5)*1.875
	# Hit dummy: applies ShadowFlame buff 120..299 ticks (2..4.98s).
	await _clear_combat()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_bow(player, "ShadowFlameBow", "WoodenArrow", 5)
	player.UseSelectedItem()
	var hp_before := int(dummy.Health.CurrentHealth)
	var hit := false
	for _i in range(90):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before or bool(dummy.HasDebuff("ShadowFlame")):
			hit = true
			break
	assert_bool(hit).override_failure_message("ShadowFlame Bow arrow should hit dummy").is_true()
	if hit:
		assert_bool(bool(dummy.HasDebuff("ShadowFlame"))).override_failure_message(
			"Projectile 495 should apply ShadowFlame debuff").is_true()
		var remaining := float(dummy.GetDebuffRemaining("ShadowFlame"))
		assert_float(remaining).override_failure_message(
			"ShadowFlame duration should be 120..299 ticks (2..4.983s), got %.3f" % remaining).is_between(1.5, 5.0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_stormbow_and_bloodrainbow_sky_volleys() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	# Daedalus Stormbow + WoodenArrow: 3 or 4 arrows from ~600-1050px above aim.
	for _shot in range(6):
		await _clear_combat()
		await _use_bow(player, "DaedalusStormbow", "WoodenArrow", 5)
		player.UseSelectedItem()
		assert_float(float(player.UseCooldownRemaining)).is_equal_approx(19.0 / 60.0, 0.006)
		assert_int(int(player.CountInventoryItem("WoodenArrow"))).is_equal(4)
		var arrows := _arrows(1)
		assert_int(arrows.size()).override_failure_message(
			"Daedalus Stormbow should fire 3 or 4 arrows, got %d" % arrows.size()).is_between(3, 4)
		for a in arrows:
			assert_int(int(a.Damage)).override_failure_message(
				"Stormbow damage should be 38+5=43, got %d" % int(a.Damage)).is_equal(43)
			assert_str(str(a.SpriteName)).is_equal("Projectile_1")
			assert_float(a.global_position.y).override_failure_message(
				"Stormbow arrow should spawn ~600px+ above aim").is_greater(cam.global_position.y + 15.0)
			assert_float(float(a.Velocity.y)).is_less(0.0)
	# Piercing arrow ammo (HolyArrow 91): 2 or 3 arrows.
	await _clear_combat()
	await _use_bow(player, "DaedalusStormbow", "HolyArrow", 5)
	player.UseSelectedItem()
	var holy := _arrows(91)
	assert_int(holy.size()).override_failure_message(
		"Stormbow + HolyArrow should fire 2 or 3 arrows, got %d" % holy.size()).is_between(2, 3)
	for a in holy:
		assert_int(int(a.Damage)).is_equal(51) # 38 + 13
	# BloodRainBow + WoodenArrow: always Projectile 819, 1-3 arrows from sky.
	for _shot in range(8):
		await _clear_combat()
		await _use_bow(player, "BloodRainBow", "WoodenArrow", 5)
		player.UseSelectedItem()
		assert_float(float(player.UseCooldownRemaining)).is_equal_approx(19.0 / 60.0, 0.006)
		assert_int(int(player.CountInventoryItem("WoodenArrow"))).is_equal(4)
		var arrows := _arrows(819)
		assert_int(arrows.size()).override_failure_message(
			"BloodRainBow should fire 1-3 Projectile 819 arrows, got %d" % arrows.size()).is_between(1, 3)
		for a in arrows:
			assert_str(str(a.SpriteName)).is_equal("Projectile_819")
			assert_int(int(a.Damage)).is_equal(19) # 14 + 5
			assert_int(int(a.ExtraUpdates)).is_equal(1)
			assert_int(int(a.TimeLeftUpdates)).is_equal(3600)
			assert_int(int(a.PierceRemaining)).is_equal(1)
			assert_float(a.global_position.y).is_greater(cam.global_position.y + 15.0)
			assert_float(float(a.Velocity.y)).is_less(0.0)
	# Endless Quiver is never consumed by storm volleys.
	await _clear_combat()
	await _use_bow(player, "BloodRainBow", "EndlessQuiver", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessQuiver"))).is_equal(1)
	assert_int(_arrows(819).size()).is_between(1, 3)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_chlorophyte_shotbow_volley_count_spread_and_ammo_save() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var saw_two := false
	var saw_three := false
	for _shot in range(18):
		await _clear_combat()
		await _use_bow(player, "ChlorophyteShotbow", "WoodenArrow", 5)
		player.UseSelectedItem()
		assert_float(float(player.UseCooldownRemaining)).is_equal_approx(19.0 / 60.0, 0.006)
		assert_int(int(player.CountInventoryItem("WoodenArrow"))).is_equal(4)
		var arrows := _arrows(1)
		assert_int(arrows.size()).override_failure_message(
			"Chlorophyte Shotbow should fire 2 or 3 arrows, got %d" % arrows.size()).is_between(2, 3)
		if arrows.size() == 2:
			saw_two = true
		elif arrows.size() == 3:
			saw_three = true
		for a in arrows:
			assert_int(int(a.Damage)).is_equal(39) # 34 + 5
		if arrows.size() >= 1:
			assert_float(arrows[0].Velocity.dot(forward)).override_failure_message(
				"Chlorophyte Shotbow first arrow should aim exactly forward at (11.5+3)*1.875=27.1875").is_equal_approx(27.1875, 0.05)
		if arrows.size() >= 2:
			var lateral_delta: float = (arrows[1].Velocity - arrows[0].Velocity).length()
			assert_float(lateral_delta).override_failure_message(
				"Chlorophyte Shotbow extra arrows apply cumulative ±35*0.04 spread").is_greater(0.01)
	assert_bool(saw_two and saw_three).override_failure_message(
		"Chlorophyte Shotbow 1/3 extra-arrow roll should produce both 2 and 3 arrow volleys in 18 shots").is_true()
	# Endless Quiver never consumed.
	await _clear_combat()
	await _use_bow(player, "ChlorophyteShotbow", "EndlessQuiver", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessQuiver"))).is_equal(1)
	assert_int(_arrows(1).size()).is_between(2, 3)
	await _clear_combat()
	await Helper.dispose_world(self, world)
