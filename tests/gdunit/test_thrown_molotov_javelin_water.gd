class_name TestThrownMolotovJavelinWater
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 remaining thrown Weapon-category consumables:
# - MolotovCocktail (2590 / Projectile 399 gaStyle 68): damage 23, KB 7, shootSpeed 6.5,
#   useTime 40, life 3600, gravity +0.2 after 15 ticks, drag 0.99, max fall 16px,
#   OnFire 3-6s on hit; death spawns 6 Projectiles 400-402 (damage*0.5, life 360=6s,
#   pierce 3, aiStyle14 gravity +0.2 after 5 ticks, bounce 0.5 + ground drag 0.97,
#   OnFire 3-6s).
# - Javelin (3094 / Projectile 507 aiStyle1): damage 17, KB 4.75, speed 11.5,
#   useTime 24, pierce 3, gravity +0.3 and drag 0.98 after 60 ticks, max fall 16px.
# - BoneJavelin (3378 / Projectile 598 aiStyle113): damage 20, KB 5, speed 10,
#   useTime 25 autoReuse, gravity +0.35 and drag 0.98 after 45 ticks; sticks to hit
#   target 15s, applies BoneJavelin buff 900 ticks, 3 DPS per attached javelin,
#   max 6 per target.
# - HolyWater (422 / Projectile 69), UnholyWater (423 / Projectile 70),
#   BloodWater (3477 / Projectile 621): damage 20, KB 3, speed 9, useTime 15,
#   gravity +0.25 after 10 ticks, drag 0.99, max fall 32px; shatter converts radius 4
#   to Hallow / Corruption / Crimson.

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
	player.ResetThrownConsumablesForTest()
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
	for group_name in ["magic_projectile", "magic_hazard", "moon_event_enemy", "enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _select(player: CharacterBody3D, item_id: String, count: int = 5) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn thrown follow-up dummy").is_not_null()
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

func _projectiles_for(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.SourceItemId) == item_id:
			out.append(node)
	return out

func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_molotov_cocktail_projectile_399_and_fire_flakes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()
	for sprite_id in [399, 400, 401, 402, 507, 598, 69, 70, 621]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing thrown follow-up projectile sprite Projectile_%d.png" % sprite_id).is_true()

	# Fuse/terrain-style FinishProjectile spawns 6 fire flakes 400-402, damage 23/2=11.
	player.ResetThrownConsumablesForTest()
	_select(player, "MolotovCocktail", 5)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 40.0 / 60.0, "Molotov useTime 40 ticks")
	assert_int(int(player.CountInventoryItem("MolotovCocktail"))).override_failure_message(
		"Molotov should consume one per throw").is_equal(4)
	var molotovs := _projectiles_for("MolotovCocktail")
	assert_int(molotovs.size()).is_equal(1)
	if molotovs.size() == 1:
		var m = molotovs[0]
		assert_str(str(m.SpriteName)).is_equal("Projectile_399")
		assert_int(int(m.Damage)).is_equal(23)
		assert_float(float(m.Knockback)).is_equal_approx(7.0, 0.001)
		_close(m.Velocity.length(), 6.5 * 1.875, "Molotov speed 6.5 px/tick")
		assert_bool(m.Velocity.normalized().dot(forward) > 0.99).is_true()
		assert_int(int(m.PierceRemaining)).is_equal(1)
		_close(float(m.LifeSeconds), 60.0, "Molotov timeLeft 3600")
		_close(float(m.GravityScale), 0.2 * (0.5 / 16.0) * 3600.0 / 9.8, "Molotov gravity 0.2", 0.005)
		_close(float(m.GravityDelaySeconds), 15.0 / 60.0, "Molotov gravity after 15 ticks", 0.001)
		assert_float(float(m.AirDragPerTick)).is_equal_approx(0.99, 0.001)
		_close(float(m.MaxFallSpeed), 16.0 * 1.875, "Molotov max fall 16 px/tick")
		assert_bool(bool(m.DieOnTerrain)).is_true()
		assert_str(str(m.HitBuffId)).is_equal("OnFire")
		assert_float(float(m.HitBuffSeconds)).is_between(3.0, 6.0)
		assert_int(int(m.FinishDustId)).is_equal(31)
		assert_int(int(m.FinishDustCount)).is_equal(10)
		m.FinishProjectile()
		assert_int(int(player.MolotovBurstsForTest)).override_failure_message(
			"Molotov death should burst once").is_equal(1)
		assert_int(int(player.MolotovFireSpawnedForTest)).is_equal(6)
	var fire := _projectiles_for("MolotovFire")
	assert_int(fire.size()).override_failure_message(
		"Molotov should spawn 6 fire flakes 400-402").is_equal(6)
	for flake in fire:
		var sprite := str(flake.SpriteName)
		assert_bool(sprite in ["Projectile_400", "Projectile_401", "Projectile_402"]).override_failure_message(
			"Unexpected Molotov fire sprite " + sprite).is_true()
		assert_int(int(flake.Damage)).is_equal(11)
		assert_int(int(flake.PierceRemaining)).is_equal(3)
		_close(float(flake.LifeSeconds), 6.0, "Molotov fire timeLeft 360")
		_close(float(flake.GravityScale), 0.2 * (0.5 / 16.0) * 3600.0 / 9.8, "Fire gravity 0.2", 0.005)
		_close(float(flake.GravityDelaySeconds), 5.0 / 60.0, "Fire gravity after 5 ticks", 0.001)
		assert_bool(bool(flake.BounceOnTerrain)).is_true()
		assert_int(int(flake.MaxTerrainBounces)).is_equal(-1)
		assert_float(float(flake.TerrainBounceDamping)).is_equal_approx(0.5, 0.001)
		assert_float(float(flake.TerrainGroundFrictionPerTick)).is_equal_approx(0.97, 0.001)
		assert_float(float(flake.Knockback)).is_equal_approx(0.0, 0.001)
		assert_str(str(flake.HitBuffId)).is_equal("OnFire")
		assert_float(float(flake.HitBuffSeconds)).is_between(3.0, 6.0)
	await _clear_combat()

	# Direct Molotov hit applies OnFire and bursts fire flakes at the target.
	player.ResetThrownConsumablesForTest()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "MolotovCocktail", 2)
	var hp_before := int(dummy.Health.CurrentHealth)
	player.UseSelectedItem()
	var hit := false
	for _i in range(90):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before and int(player.MolotovBurstsForTest) >= 1:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Molotov should hit dummy and burst fire flakes").is_true()
	if dummy != null:
		assert_bool(bool(dummy.HasDebuff("OnFire"))).override_failure_message(
			"Projectile 399 hit applies OnFire").is_true()
		var remaining := float(dummy.GetDebuffRemaining("OnFire"))
		assert_float(remaining).is_between(2.5, 6.0)
	assert_int(_projectiles_for("MolotovFire").size()).is_equal(6)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_javelin_and_bone_javelin_attach_dps_limit_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	# Javelin: gravity +0.3 and 0.98 drag after 60 ticks, pierce 3.
	player.ResetThrownConsumablesForTest()
	_select(player, "Javelin", 5)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 24.0 / 60.0, "Javelin useTime 24 ticks")
	assert_int(int(player.CountInventoryItem("Javelin"))).override_failure_message(
		"Javelin should consume one per throw").is_equal(4)
	var javelins := _projectiles_for("Javelin")
	assert_int(javelins.size()).is_equal(1)
	if javelins.size() == 1:
		var j = javelins[0]
		assert_str(str(j.SpriteName)).is_equal("Projectile_507")
		assert_int(int(j.Damage)).is_equal(17)
		assert_float(float(j.Knockback)).is_equal_approx(4.75, 0.001)
		_close(j.Velocity.length(), 11.5 * 1.875, "Javelin speed 11.5 px/tick")
		assert_int(int(j.PierceRemaining)).is_equal(3)
		_close(float(j.LifeSeconds), 60.0, "Javelin timeLeft 3600")
		_close(float(j.GravityScale), 0.3 * (0.5 / 16.0) * 3600.0 / 9.8, "Javelin gravity 0.3", 0.005)
		_close(float(j.GravityDelaySeconds), 60.0 / 60.0, "Javelin gravity after 60 ticks", 0.001)
		assert_float(float(j.AirDragPerTick)).is_equal_approx(0.98, 0.001)
		_close(float(j.MaxFallSpeed), 16.0 * 1.875, "Javelin max fall 16 px/tick")
		assert_bool(bool(j.DieOnTerrain)).is_true()
		assert_int(int(j.FinishDustId)).is_equal(81)
		assert_int(int(j.FinishDustCount)).is_equal(20)
	await _clear_combat()

	# Bone Javelin: flight stats + attach debuff + 3 DPS while attached.
	_select(player, "BoneJavelin", 5)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 25.0 / 60.0, "Bone Javelin useTime 25 ticks")
	assert_int(int(player.CountInventoryItem("BoneJavelin"))).is_equal(4)
	var bones := _projectiles_for("BoneJavelin")
	assert_int(bones.size()).is_equal(1)
	if bones.size() == 1:
		var b = bones[0]
		assert_str(str(b.SpriteName)).is_equal("Projectile_598")
		assert_int(int(b.Damage)).is_equal(20)
		assert_float(float(b.Knockback)).is_equal_approx(5.0, 0.001)
		_close(b.Velocity.length(), 10.0 * 1.875, "Bone Javelin speed 10 px/tick")
		_close(float(b.LifeSeconds), 60.0, "Bone Javelin timeLeft 3600")
		_close(float(b.GravityScale), 0.35 * (0.5 / 16.0) * 3600.0 / 9.8, "Bone Javelin gravity 0.35", 0.005)
		_close(float(b.GravityDelaySeconds), 45.0 / 60.0, "Bone Javelin gravity after 45 ticks", 0.001)
		assert_float(float(b.AirDragPerTick)).is_equal_approx(0.98, 0.001)
		assert_bool(bool(b.AttachOnHit)).is_true()
		assert_float(float(b.AttachDurationSeconds)).is_equal_approx(15.0, 0.001)
		assert_float(float(b.AttachDamagePerSecond)).is_equal_approx(3.0, 0.001)
		assert_int(int(b.AttachMaxPerTarget)).is_equal(6)
		assert_str(str(b.AttachDebuffId)).is_equal("BoneJavelin")
		assert_float(float(b.AttachDebuffSeconds)).is_equal_approx(15.0, 0.001)
		assert_int(int(b.FinishDustId)).is_equal(81)
		assert_int(int(b.FinishDustCount)).is_equal(20)
	await _clear_combat()

	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "BoneJavelin", 2)
	player.UseSelectedItem()
	var fired = _projectiles_for("BoneJavelin")
	var attached_proj = fired[0] if fired.size() > 0 else null
	var attached := false
	for _i in range(120):
		await get_tree().physics_frame
		if attached_proj != null and is_instance_valid(attached_proj) and bool(attached_proj.IsAttached):
			attached = true
			break
	assert_bool(attached).override_failure_message("Bone Javelin should stick to dummy").is_true()
	if dummy != null:
		assert_bool(bool(dummy.HasDebuff("BoneJavelin"))).override_failure_message(
			"Bone Javelin attach applies BoneJavelin (Penetrated) buff").is_true()
		assert_float(float(dummy.GetDebuffRemaining("BoneJavelin"))).is_between(13.5, 15.0)
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	for _i in range(60):
		await get_tree().physics_frame
	if dummy != null and attached_proj != null and is_instance_valid(attached_proj):
		var drop := hp_before - int(dummy.Health.CurrentHealth)
		assert_bool(drop >= 2 and drop <= 4).override_failure_message(
			"Bone Javelin attached DPS should deal ~3 damage/s, got %d" % drop).is_true()
		assert_float(float(attached_proj.AttachedElapsedSeconds)).is_greater_equal(0.9)
		assert_int(int(attached_proj.AttachedTotalDamage)).is_greater_equal(2)
		assert_bool(bool(attached_proj.IsAttached)).is_true()
	await _clear_combat()

	# Max 6 attached Bone Javelins per target: the oldest is killed.
	var dummy2 = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var center: Vector3 = dummy2.global_position + Vector3.UP * 0.7
	for _i in range(7):
		var spawned = player.ThrowThrownConsumableForTest(
			"BoneJavelin", center, Vector3.RIGHT, 20, 0)
		assert_object(spawned).is_not_null()
	for _i in range(12):
		await get_tree().physics_frame
	var attached_count := 0
	for p in _projectiles_for("BoneJavelin"):
		if bool(p.IsAttached):
			attached_count += 1
	assert_bool(attached_count <= 6).override_failure_message(
		"Bone Javelin max 6 attached per target, got %d" % attached_count).is_true()
	assert_int(attached_count).is_equal(6)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_holy_unholy_blood_water_stats_and_world_conversion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	var cases := [
		["HolyWater", "Projectile_69", "Pearlstone"],
		["UnholyWater", "Projectile_70", "Ebonstone"],
		["BloodWater", "Projectile_621", "Crimstone"],
	]
	var base_cell := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 2, 4)
	var cursor := 0
	for row in cases:
		var item_id := str(row[0])
		var sprite := str(row[1])
		var expected_block := str(row[2])
		await _clear_combat()
		_select(player, item_id, 5)
		player.UseSelectedItem()
		_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, "%s useTime 15 ticks" % item_id)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should consume one per throw" % item_id).is_equal(4)
		var projectiles := _projectiles_for(item_id)
		assert_int(projectiles.size()).is_equal(1)
		if projectiles.size() == 1:
			var p = projectiles[0]
			assert_str(str(p.SpriteName)).is_equal(sprite)
			assert_int(int(p.Damage)).is_equal(20)
			assert_float(float(p.Knockback)).is_equal_approx(3.0, 0.001)
			_close(p.Velocity.length(), 9.0 * 1.875, "%s speed 9 px/tick" % item_id)
			assert_bool(p.Velocity.normalized().dot(forward) > 0.99).is_true()
			assert_int(int(p.PierceRemaining)).is_equal(1)
			_close(float(p.LifeSeconds), 60.0, "%s timeLeft 3600" % item_id)
			_close(float(p.GravityScale), 0.25 * (0.5 / 16.0) * 3600.0 / 9.8, "%s gravity 0.25" % item_id, 0.005)
			_close(float(p.GravityDelaySeconds), 10.0 / 60.0, "%s gravity after 10 ticks" % item_id, 0.001)
			assert_float(float(p.AirDragPerTick)).is_equal_approx(0.99, 0.001)
			_close(float(p.MaxFallSpeed), 32.0 * 1.875, "%s max fall 32 px/tick" % item_id)
			assert_bool(bool(p.DieOnTerrain)).is_true()
			assert_int(int(p.FinishDustId)).is_equal(13)
			assert_int(int(p.FinishDustCount)).is_equal(5)

		# Shatter conversion: Stone -> biome stone in radius 4 around impact.
		await _clear_combat()
		player.ResetThrownConsumablesForTest()
		var cell := base_cell + Vector3i(cursor * 12, 0, 0)
		cursor += 1
		world.SetVoxelForTest(cell, "Stone")
		var world_pos: Vector3 = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 0.5, 0.5))
		var flask = player.ThrowThrownConsumableForTest(item_id, world_pos, Vector3.RIGHT, 20, 0)
		assert_object(flask).is_not_null()
		if flask != null:
			flask.FinishProjectile()
		assert_int(int(player.WaterFlaskConversionsForTest)).override_failure_message(
			"%s shatter should trigger world conversion" % item_id).is_equal(1)
		assert_int(int(player.LastWaterFlaskConvertedCells)).is_greater_equal(1)
		assert_int(int(world.GetVoxelModel(cell))).override_failure_message(
			"%s should convert Stone at impact to %s" % [item_id, expected_block]).is_equal(
				int(world.GetBlockModel(expected_block)))
		await _clear_combat()
	await Helper.dispose_world(self, world)
