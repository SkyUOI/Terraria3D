class_name TestBookSkullsStaffEarthBoneGlove
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 batch: Book of Skulls 1313 / Projectile 837, Staff of Earth 1296 /
# Projectile 261, and Bone Glove 3245 / Projectile 532.
# - Book of Skulls: Weapon category (items.json fix), mana 18, damage 29, KB 3.5,
#   useTime 32, autoReuse. Projectile 837: 480-tick life, 3 pierce, 3-frame 26x30 sheet,
#   alpha fade, gravity after tick 15, 300px LOS acquire / 1000px retention homing,
#   33-tick solid-tile drain.
# - Staff of Earth: mana 18, damage 125, crit +20, useTime 24, KB 7.5. Projectile 261:
#   extraUpdates 1, 12 px/update, 6 pierce, gravity 0.2 px/update after 15 updates,
#   -0.5 terrain bounce, high-speed impact explosion dust/sound, 0.97 ground friction,
#   kill <= 0.01 horizontal speed; damage/KB halved below 3.5 px/update, zero below 1.5.
# - Bone Glove: accessory 60-tick cooldown fired on damage>0 item use; Projectile 532:
#   damage 25, KB 5, pierce 3, extraUpdates 1, 10 px/update, dual ai0 increment ->
#   gravity from 8th update, -0.75 bounce with Terraria's ratio normalization,
#   5-tick local NPC immunity, 25 armor penetration.

const PX := 0.5 / 16.0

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
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetBoneGloveForTest()
	player.ClearWeaponHitImmunityForTest()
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
	for group_name in [
		"book_of_skulls_projectile", "staff_of_earth_boulder",
		"bone_glove_crossbone", "magic_projectile", "moon_event_enemy",
		"enemy", "dropped_item", "vanilla_dust",
	]:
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

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 1000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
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

func _stage_floor(world: Node, origin: Vector3i) -> Vector3:
	var tool = world.Terrain.get_voxel_tool()
	for x in range(origin.x - 7, origin.x + 8):
		for z in range(origin.z - 5, origin.z + 6):
			for y in range(origin.y, origin.y + 9):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, origin.y - 1, z), int(world.GetBlockModel("Stone")))
	tool = null
	await get_tree().process_frame
	return world.Terrain.to_global(Vector3(origin.x + 0.5, origin.y, origin.z + 0.5))

func _floor_origin(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-4, 6, 8)

func test_item_data_assets_and_dispatch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	for spec in [[837, 26, 90], [261, 32, 32], [532, 22, 22]]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))

	# Book of Skulls must be a Weapon (not Accessory), damage 29 / KB 3.5 / autoReuse.
	_select(player, "BookofSkulls")
	assert_int(int(player.SelectedItemCategoryForTest)).override_failure_message(
		"BookofSkulls must be ItemCategory.Weapon (1)").is_equal(1)
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"BookofSkulls autoReuse must allow held use").is_true()
	assert_int(int(player.GetMagicManaCost("BookofSkulls"))).is_equal(18)
	player.Mana = 500
	player.UseSelectedItem()
	assert_int(int(player.Mana)).override_failure_message(
		"Book of Skulls should consume 18 mana").is_equal(482)
	_close(float(player.GetUseCooldownForTest()), 32.0 / 60.0, "Book of Skulls useTime 32")
	var book_nodes := get_tree().get_nodes_in_group("book_of_skulls_projectile")
	assert_int(book_nodes.size()).is_equal(1)
	if book_nodes.size() == 1:
		var skull = book_nodes[0]
		assert_int(int(skull.ProjectileId)).is_equal(837)
		assert_int(int(skull.Damage)).is_equal(29)
		_close(float(skull.Knockback), 3.5, "Book of Skulls knockback")
		assert_int(int(skull.PierceRemaining)).is_equal(3)
		assert_int(int(skull.TicksRemaining)).is_equal(480)
		assert_int(int(skull.CritChance)).is_equal(
			int(player.MagicCritChance) + int(player.SelectedItemCriticalBonus))
		assert_float(float(skull.VelocityPxPerTick.length())).is_equal_approx(4.5, 0.001)
	await _clear_combat()

	# Staff of Earth metadata and cast.
	_select(player, "StaffofEarth")
	assert_int(int(player.SelectedItemCategoryForTest)).is_equal(1)
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Staff of Earth is not autoReuse").is_false()
	assert_int(int(player.GetMagicManaCost("StaffofEarth"))).is_equal(18)
	assert_int(int(player.SelectedItemCriticalBonus)).is_greater_equal(20)
	player.Mana = 500
	player.UseSelectedItem()
	assert_int(int(player.Mana)).override_failure_message(
		"Staff of Earth should consume 18 mana").is_equal(482)
	_close(float(player.GetUseCooldownForTest()), 24.0 / 60.0, "Staff of Earth useTime 24")
	var boulder_nodes := get_tree().get_nodes_in_group("staff_of_earth_boulder")
	assert_int(boulder_nodes.size()).is_equal(1)
	if boulder_nodes.size() == 1:
		var boulder = boulder_nodes[0]
		assert_int(int(boulder.ProjectileId)).is_equal(261)
		assert_int(int(boulder.Damage)).is_equal(125)
		_close(float(boulder.Knockback), 7.5, "Staff of Earth knockback")
		assert_int(int(boulder.PierceRemaining)).is_equal(6)
		assert_int(int(boulder.CritChance)).is_equal(
			int(player.MagicCritChance) + int(player.SelectedItemCriticalBonus))
		assert_float(float(boulder.CurrentSpeedPxPerUpdate)).is_equal_approx(12.0, 0.001)
	await _clear_combat()

	# Bone Glove metadata.
	_select(player, "BoneGlove")
	assert_int(int(player.SelectedItemCategoryForTest)).override_failure_message(
		"BoneGlove must remain ItemCategory.Accessory (3)").is_equal(3)
	await Helper.dispose_world(self, world)

func test_book_of_skulls_projectile_ai_and_pierce() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	var BookScript = load("res://src/items/BookOfSkullsProjectile.cs")

	# Alpha/frame cycle, gravity delay and solid-tile drain.
	var proj = BookScript.new()
	proj.OwnerPlayer = player
	proj.InitialDirection = Vector3.FORWARD
	proj.Damage = 29
	proj.CritChance = 0
	proj.ApplyDamageVariance = false
	proj.Knockback = 3.5
	var air_start: Vector3 = player.global_position + Vector3.UP * 5.0 + Vector3.FORWARD * 3.0
	world.add_child(proj)
	proj.global_position = air_start
	assert_int(int(proj.ProjectileId)).is_equal(837)
	proj.StepTicksForTest(1)
	assert_int(int(proj.CurrentFrame)).is_equal(1)
	_close(float(proj.CurrentOpacity), 1.0 - 180.0 / 255.0, "first alpha update 255-50-25")
	proj.StepTicksForTest(3)
	assert_int(int(proj.CurrentFrame)).is_equal(1)
	_close(float(proj.CurrentOpacity), 1.0, "alpha reaches zero after 4 updates")
	proj.StepTicksForTest(10)
	assert_int(int(proj.SimulatedTicks)).is_equal(14)
	assert_int(int(proj.GravityStepsApplied)).is_equal(0)
	assert_float(float(proj.VelocityWorldPerTick.y)).is_equal_approx(0.0, 0.00001)
	assert_int(int(proj.TicksRemaining)).is_equal(466)
	proj.StepTicksForTest(1)
	assert_int(int(proj.GravityStepsApplied)).is_equal(1)
	_close(float(proj.VelocityWorldPerTick.y), -0.1 * PX, "tick 15 gravity 0.1 px")
	assert_int(int(proj.TicksRemaining)).is_equal(465)
	await _clear_combat()

	# Solid tile drain: 33 extra timeLeft before the normal 1-tick decrement.
	var origin := _floor_origin(world, player)
	var floor_top: Vector3 = await _stage_floor(world, origin)
	var buried = BookScript.new()
	buried.OwnerPlayer = player
	buried.InitialDirection = Vector3.FORWARD
	buried.Damage = 29
	buried.CritChance = 0
	buried.ApplyDamageVariance = false
	world.add_child(buried)
	buried.global_position = floor_top - Vector3.UP * 0.2
	buried.StepTicksForTest(1)
	assert_int(int(buried.SolidTileTicks)).is_equal(1)
	assert_int(int(buried.TicksRemaining)).override_failure_message(
		"Solid tile drain should be 480-33-1=446").is_equal(446)
	buried.StepTicksForTest(1)
	assert_int(int(buried.TicksRemaining)).is_equal(412)
	await _clear_combat()

	# Acquire 300px (LOS raycast) and retain/homing 1000px.
	var target = _spawn_dummy(world, air_start + Vector3(10.9375, 0.0, 0.0), 5000)
	var far_proj = BookScript.new()
	far_proj.OwnerPlayer = player
	far_proj.InitialDirection = Vector3.FORWARD
	far_proj.Damage = 29
	far_proj.CritChance = 0
	far_proj.ApplyDamageVariance = false
	world.add_child(far_proj)
	far_proj.global_position = air_start
	far_proj.StepTicksForTest(1)
	assert_str(str(far_proj.TargetTypeId)).is_equal("")
	if target != null:
		target.global_position = air_start + Vector3(7.8125, 0.0, 0.0) # 250 px
	far_proj.StepTicksForTest(1)
	assert_str(str(far_proj.TargetTypeId)).override_failure_message(
		"Book of Skulls should acquire within 300 px LOS, got '%s'" % str(far_proj.TargetTypeId)).is_equal("MoonEnemy_305")
	assert_bool(bool(far_proj.TargetRetained)).is_true()
	assert_int(int(far_proj.HomingSteers)).is_greater_equal(1)
	var steers_before := int(far_proj.HomingSteers)
	if target != null:
		target.global_position = far_proj.global_position + Vector3(40.0, 0.0, 0.0)
	far_proj.StepTicksForTest(1)
	assert_bool(bool(far_proj.TargetRetained)).override_failure_message(
		"Retained target beyond 1000 px must remain ai[1] locked").is_true()
	assert_int(int(far_proj.HomingSteers)).override_failure_message(
		"Beyond 1000 px homing must pause").is_equal(steers_before)
	if target != null:
		target.global_position = far_proj.global_position + Vector3(8.0, 0.0, 0.0)
	far_proj.StepTicksForTest(1)
	assert_int(int(far_proj.HomingSteers)).is_greater_equal(steers_before + 1)
	await _clear_combat()

	# Pierce 3: four overlapping targets -> exactly three hits and projectile finishes.
	var start: Vector3 = player.global_position + Vector3.UP * 4.0 + Vector3.FORWARD * 4.0
	var dummies: Array = []
	var offsets := [Vector3(-0.3, 0, 0), Vector3(0.3, 0, 0), Vector3(0, 0, -0.3), Vector3(0, 0, 0.3)]
	for offset in offsets:
		dummies.append(_spawn_dummy(world, start + offset, 1000))
	var piercer = BookScript.new()
	piercer.OwnerPlayer = player
	piercer.InitialDirection = Vector3.FORWARD
	piercer.Damage = 29
	piercer.CritChance = 0
	piercer.ApplyDamageVariance = false
	piercer.Knockback = 3.5
	world.add_child(piercer)
	piercer.global_position = start + Vector3.UP * 0.6
	piercer.StepTicksForTest(1)
	assert_int(int(piercer.HitsRegistered)).override_failure_message(
		"Book of Skulls pierce 3 should land exactly 3 hits").is_equal(3)
	assert_int(int(piercer.PierceRemaining)).is_equal(0)
	assert_bool(bool(piercer.Finished)).is_true()
	var damaged_count := 0
	for d in dummies:
		if d != null and int(d.Health.CurrentHealth) < 1000:
			damaged_count += 1
			assert_int(1000 - int(d.Health.CurrentHealth)).override_failure_message(
				"Projectile 837 hit should deal 29 damage").is_equal(29)
	assert_int(damaged_count).override_failure_message(
		"Only 3 of 4 overlapping dummies should be hit").is_equal(3)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_staff_of_earth_projectile_ai_damage_and_terrain() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	var BoulderScript = load("res://src/items/StaffOfEarthBoulderProjectile.cs")

	# AI_014: 15 updates without gravity; update 16 applies friction + gravity.
	var ai_proj = BoulderScript.new()
	ai_proj.OwnerPlayer = player
	ai_proj.InitialDirection = Vector3.RIGHT
	ai_proj.InitialSpeedPxPerUpdate = 12.0
	ai_proj.Damage = 125
	ai_proj.Knockback = 7.5
	ai_proj.CritChance = 0
	ai_proj.ApplyDamageVariance = false
	var air_start: Vector3 = player.global_position + Vector3.UP * 8.0 + Vector3.FORWARD * 2.0
	world.add_child(ai_proj)
	ai_proj.global_position = air_start
	ai_proj.StepUpdatesForTest(15)
	assert_int(int(ai_proj.UpdatesProcessed)).is_equal(15)
	assert_int(int(ai_proj.Ai0)).is_equal(15)
	assert_int(int(ai_proj.GravityUpdatesApplied)).is_equal(0)
	assert_float(float(ai_proj.VelocityPxPerUpdate.y)).is_equal_approx(0.0, 0.0001)
	_close(float(ai_proj.RotationRadians), 15.0 * 0.6, "rotation +vx*0.05 per update")
	ai_proj.StepUpdatesForTest(1)
	assert_int(int(ai_proj.Ai0)).is_equal(15)
	assert_int(int(ai_proj.GravityUpdatesApplied)).is_equal(1)
	_close(float(ai_proj.VelocityPxPerUpdate.x), 12.0 * 0.97,
		"update 16 ground friction when velocity.Y == 0")
	_close(float(ai_proj.VelocityPxPerUpdate.y), -0.2, "update 16 gravity")
	ai_proj.StepUpdatesForTest(2)
	_close(float(ai_proj.VelocityPxPerUpdate.y), -0.6, "updates 17-18 gravity 0.2 each")
	_close(float(ai_proj.VelocityPxPerUpdate.x), 12.0 * 0.97,
		"friction only while velocity.Y == 0")
	await _clear_combat()

	# Speed-based damage/knockback scaling (3.5 and 1.5 px/update thresholds).
	var scaler = BoulderScript.new()
	scaler.Damage = 100
	scaler.Knockback = 7.5
	assert_int(int(scaler.EffectiveDamageForSpeedPxForTest(1.0))).is_equal(0)
	assert_int(int(scaler.EffectiveDamageForSpeedPxForTest(2.0))).is_equal(50)
	assert_int(int(scaler.EffectiveDamageForSpeedPxForTest(3.4))).is_equal(50)
	assert_int(int(scaler.EffectiveDamageForSpeedPxForTest(3.5))).is_equal(100)
	assert_int(int(scaler.EffectiveDamageForSpeedPxForTest(12.0))).is_equal(100)
	_close(float(scaler.EffectiveKnockbackForSpeedPxForTest(1.0)), 0.0, "speed 1 KB 0")
	_close(float(scaler.EffectiveKnockbackForSpeedPxForTest(2.0)), 3.75, "speed 2 KB half")
	_close(float(scaler.EffectiveKnockbackForSpeedPxForTest(4.0)), 7.5, "speed 4 KB full")
	scaler.free()

	for case in [[2.0, 50, 3.75], [1.0, 0, 0.0], [4.0, 100, 7.5]]:
		await _clear_combat()
		var speed_px: float = float(case[0])
		var expected_damage: int = int(case[1])
		var expected_kb: float = float(case[2])
		var center: Vector3 = player.global_position + Vector3.UP * 6.0 + Vector3.FORWARD * 5.0
		var dummy = _spawn_dummy(world, center - Vector3.UP * 0.6, 1000)
		var hit_proj = BoulderScript.new()
		hit_proj.OwnerPlayer = player
		hit_proj.InitialDirection = Vector3.RIGHT
		hit_proj.InitialSpeedPxPerUpdate = speed_px
		hit_proj.Damage = 100
		hit_proj.Knockback = 7.5
		hit_proj.CritChance = 0
		hit_proj.ApplyDamageVariance = false
		world.add_child(hit_proj)
		hit_proj.global_position = center
		for _i in range(3):
			hit_proj.StepUpdatesForTest(1)
		if dummy != null:
			assert_int(1000 - int(dummy.Health.CurrentHealth)).override_failure_message(
				"speed %.1f should deal %d" % [speed_px, expected_damage]).is_equal(expected_damage)
		if expected_damage > 0:
			assert_int(int(hit_proj.LastEffectiveDamage)).is_equal(expected_damage)
			_close(float(hit_proj.LastEffectiveKnockback), expected_kb,
				"speed %.1f knockback" % speed_px)
		else:
			assert_int(int(hit_proj.HitsRegistered)).is_equal(0)
	await _clear_combat()

	# Terrain bounce, high-speed explosion effect and friction kill on flat voxel floor.
	var origin := _floor_origin(world, player)
	var floor_top: Vector3 = await _stage_floor(world, origin)
	var bouncer = BoulderScript.new()
	bouncer.OwnerPlayer = player
	bouncer.InitialDirection = Vector3.DOWN
	bouncer.InitialSpeedPxPerUpdate = 8.0
	bouncer.Damage = 125
	bouncer.CritChance = 0
	bouncer.ApplyDamageVariance = false
	world.add_child(bouncer)
	bouncer.global_position = floor_top + Vector3.UP * 2.0
	var bounced := false
	for _i in range(12):
		bouncer.StepTicksForTest(1)
		if int(bouncer.BounceCount) > 0:
			bounced = true
			break
	assert_bool(bounced).override_failure_message("Boulder should bounce on floor").is_true()
	assert_int(int(bouncer.ExplosionCount)).override_failure_message(
		"8 px/update floor impact should trigger explosion").is_greater_equal(1)
	assert_int(int(bouncer.LastExplosionVelocityTier)).is_greater_equal(1)
	assert_bool(float(bouncer.VelocityPxPerUpdate.y) > 0.0).override_failure_message(
		"Downward bounce should reflect upward at -0.5x").is_true()
	assert_float(float(bouncer.VelocityPxPerUpdate.y)).is_equal_approx(4.0, 0.2)
	await _clear_combat()

	var friction = BoulderScript.new()
	friction.OwnerPlayer = player
	friction.InitialDirection = Vector3.RIGHT
	friction.InitialSpeedPxPerUpdate = 0.05
	friction.Damage = 125
	friction.CritChance = 0
	friction.ApplyDamageVariance = false
	world.add_child(friction)
	friction.global_position = floor_top + Vector3.UP * (13.0 * PX + 0.005)
	friction.StepTicksForTest(80)
	assert_bool(bool(friction.Finished)).override_failure_message(
		"Boulder at <=0.01 horizontal speed on ground should be killed").is_true()
	assert_bool(bool(friction.KilledByGroundFriction)).is_true()
	assert_int(int(friction.GroundFrictionUpdates)).is_greater_equal(50)
	assert_int(int(friction.PierceRemaining)).is_equal(6)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_bone_glove_dispatch_cooldown_and_crossbone() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Without Bone Glove equipped no crossbone is thrown.
	_select(player, "CopperShortsword")
	player.UseSelectedItem()
	assert_int(get_tree().get_nodes_in_group("bone_glove_crossbone").size()).is_equal(0)
	assert_int(int(player.BoneGloveThrowCount)).is_equal(0)
	await _clear_combat()

	# Equipped Bone Glove: first damage>0 use throws 532 and sets a 60-tick timer.
	player.ClearMainInventory()
	player.GiveItem("BoneGlove", 1)
	assert_bool(player.EquipAccessory("BoneGlove")).override_failure_message(
		"BoneGlove must equip as an accessory").is_true()
	player.ResetBoneGloveForTest()
	_select(player, "CopperShortsword")
	player.UseSelectedItem()
	var bones := get_tree().get_nodes_in_group("bone_glove_crossbone")
	assert_int(bones.size()).override_failure_message(
		"Bone Glove should throw one crossbone").is_equal(1)
	assert_int(int(player.BoneGloveThrowCount)).is_equal(1)
	assert_int(int(player.BoneGloveCooldownTicksRemaining)).is_equal(60)
	if bones.size() == 1:
		var bone = bones[0]
		assert_int(int(bone.ProjectileId)).is_equal(532)
		assert_int(int(bone.Damage)).is_equal(25)
		_close(float(bone.Knockback), 5.0, "Bone Glove KB")
		assert_int(int(bone.ArmorPenetration)).is_equal(25)
		assert_int(int(bone.PierceRemaining)).is_equal(3)
		assert_float(float(bone.CurrentSpeedPxPerUpdate)).is_equal_approx(10.0, 0.001)
		var expected_dir := Vector3.FORWARD
		var dir: Vector3 = bone.VelocityPxPerUpdate.normalized()
		assert_float(dir.dot(expected_dir)).is_greater(0.99)

	# Cooldown blocks immediate re-use; 59 ticks still blocked, 60th unlocks.
	player.AdvanceBoneGloveTimerForTest(0)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(get_tree().get_nodes_in_group("bone_glove_crossbone").size()).is_equal(1)
	player.AdvanceBoneGloveTimerForTest(59)
	assert_int(int(player.BoneGloveCooldownTicksRemaining)).is_equal(1)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(get_tree().get_nodes_in_group("bone_glove_crossbone").size()).is_equal(1)
	player.AdvanceBoneGloveTimerForTest(1)
	assert_int(int(player.BoneGloveCooldownTicksRemaining)).is_equal(0)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(get_tree().get_nodes_in_group("bone_glove_crossbone").size()).is_equal(2)
	assert_int(int(player.BoneGloveThrowCount)).is_equal(2)
	await _clear_combat()

	# Zero-damage consumable does not trigger the glove; unequipping disables it.
	player.AdvanceBoneGloveTimerForTest(60)
	_select(player, "HealingPotion")
	player.Health = 500
	player.UseSelectedItem()
	assert_int(get_tree().get_nodes_in_group("bone_glove_crossbone").size()).is_equal(0)
	player.ClearEquippedGear()
	player.ResetBoneGloveForTest()
	_select(player, "CopperShortsword")
	player.UseSelectedItem()
	assert_int(get_tree().get_nodes_in_group("bone_glove_crossbone").size()).is_equal(0)
	await _clear_combat()

	# Projectile 532 direct AI: dual ai0 increment -> gravity at update 8, rotation.
	var CrossboneScript = load("res://src/items/BoneGloveCrossboneProjectile.cs")
	var air_start: Vector3 = player.global_position + Vector3.UP * 7.0 + Vector3.FORWARD * 4.0
	var bone_ai = CrossboneScript.new()
	bone_ai.OwnerPlayer = player
	bone_ai.InitialDirection = Vector3.RIGHT
	bone_ai.Damage = 25
	bone_ai.Knockback = 5.0
	bone_ai.ApplyDamageVariance = false
	bone_ai.PierceRemaining = 3
	world.add_child(bone_ai)
	bone_ai.global_position = air_start
	assert_float(float(bone_ai.CurrentSpeedPxPerUpdate)).is_equal_approx(10.0, 0.001)
	bone_ai.StepTicksForTest(3)
	assert_int(int(bone_ai.UpdatesProcessed)).is_equal(6)
	assert_int(int(bone_ai.Ai0)).is_equal(12)
	assert_int(int(bone_ai.GravityUpdatesApplied)).is_equal(0)
	_close(float(bone_ai.VelocityPxPerUpdate.y), 0.0, "no gravity before update 8")
	_close(float(bone_ai.RotationRadians), 6.0 * 1.2, "rotation 0.2+|vx|*0.1 per update")
	bone_ai.StepTicksForTest(1)
	assert_int(int(bone_ai.UpdatesProcessed)).is_equal(8)
	assert_int(int(bone_ai.Ai0)).is_equal(15)
	assert_int(int(bone_ai.GravityUpdatesApplied)).is_equal(1)
	_close(float(bone_ai.VelocityPxPerUpdate.y), -0.1, "update 8 first gravity 0.1")
	bone_ai.StepTicksForTest(1)
	assert_int(int(bone_ai.GravityUpdatesApplied)).is_equal(3)
	_close(float(bone_ai.VelocityPxPerUpdate.y), -0.3, "updates 9-10 gravity")
	await _clear_combat()

	# Entity hit: fixed 25 damage, 25 armor penetration, pierce and local immunity.
	var hit_center: Vector3 = player.global_position + Vector3.UP * 6.0 + Vector3.FORWARD * 6.0
	var dummy = _spawn_dummy(world, hit_center - Vector3.UP * 0.6, 1000)
	var bone_hit = CrossboneScript.new()
	bone_hit.OwnerPlayer = player
	bone_hit.InitialDirection = Vector3.RIGHT
	bone_hit.Damage = 25
	bone_hit.Knockback = 5.0
	bone_hit.ArmorPenetration = 25
	bone_hit.ApplyDamageVariance = false
	world.add_child(bone_hit)
	bone_hit.global_position = hit_center
	bone_hit.StepTicksForTest(1)
	if dummy != null:
		assert_int(1000 - int(dummy.Health.CurrentHealth)).override_failure_message(
			"Crossbone should deal 25 fixed damage").is_equal(25)
		assert_int(int(bone_hit.LocalImmunityTicksForTest(dummy.get_instance_id()))).is_equal(5)
	assert_int(int(bone_hit.HitsRegistered)).is_equal(1)
	assert_int(int(bone_hit.PierceRemaining)).is_equal(2)
	await _clear_combat()

	# Terrain bounce: -0.75 component reflection followed by Terraria's ratio divide.
	var origin := _floor_origin(world, player)
	var floor_top: Vector3 = await _stage_floor(world, origin)
	var bone_bounce = CrossboneScript.new()
	bone_bounce.OwnerPlayer = player
	bone_bounce.InitialDirection = Vector3.DOWN
	bone_bounce.Damage = 25
	bone_bounce.Knockback = 5.0
	bone_bounce.ApplyDamageVariance = false
	world.add_child(bone_bounce)
	bone_bounce.global_position = floor_top + Vector3.UP * 1.5
	var did_bounce := false
	for _i in range(8):
		bone_bounce.StepTicksForTest(1)
		if int(bone_bounce.BounceCount) > 0:
			did_bounce = true
			break
	assert_bool(did_bounce).override_failure_message(
		"Crossbone should bounce off the floor").is_true()
	assert_int(int(bone_bounce.BounceCount)).is_equal(1)
	assert_int(int(bone_bounce.PierceRemaining)).override_failure_message(
		"532 bounce consumes one penetrate").is_equal(2)
	assert_bool(float(bone_bounce.VelocityPxPerUpdate.y) > 0.0).is_true()
	_close(float(bone_bounce.CurrentSpeedPxPerUpdate), 10.0 * 0.75 * 0.75,
		"bounce -0.75 then last/new ratio divide -> 0.5625x speed")
	await _clear_combat()
	await Helper.dispose_world(self, world)
