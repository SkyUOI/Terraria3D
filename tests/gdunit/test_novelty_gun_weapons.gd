class_name TestNoveltyGunWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 novelty gun batch:
# Flare Gun 930 + Flare/BlueFlare/SpelunkerFlare/CursedFlare/RainbowFlare/ShimmerFlare
#   -> Projectiles 163/310/1008-1011 (aiStyle33 sticky light flare);
# Celebration / FireworksLauncher 3546 + Rocket ammo -> 2x random Projectiles 167-170;
# PainterPaintballGun 3350 -> Projectile 587; WaterGun 2272 -> Projectile 358 (Wet);
# ShimmerGun 5495 -> Projectile 1042 (Shimmer).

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
	world.DayCycleNode.SetMinutes(600.0)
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
	for group_name in ["special_gun_projectile", "piranha_projectile", "ranged_projectile",
			"arrow_projectile", "special_ranged_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _use_weapon(player: CharacterBody3D, item_id: String, ammo_id: String = "", ammo_count: int = 50) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem(item_id, 1)
	if ammo_id != "":
		player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _projectiles(item_id: String = "", projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_gun_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if item_id != "" and str(node.SourceItemId) != item_id:
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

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
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _spawn_wall(world: Node, cam: Camera3D, forward: Vector3, distance: float) -> StaticBody3D:
	var wall := StaticBody3D.new()
	wall.name = "NoveltyGunTestWall"
	var shape_node := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(8.0, 8.0, 0.5)
	shape_node.shape = box
	wall.add_child(shape_node)
	world.add_child(wall)
	wall.global_position = cam.global_position + forward * distance
	wall.look_at(cam.global_position, Vector3.UP)
	await get_tree().physics_frame
	await get_tree().physics_frame
	return wall

func _is_base_or_crit(damage: int, base_damage: int) -> bool:
	return damage == base_damage or damage == base_damage * 2

func test_novelty_gun_sprites_exist() -> void:
	for sprite_id in [163, 310, 1008, 1009, 1010, 1011, 167, 168, 169, 170, 587]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing novelty gun projectile sprite Projectile_%d.png" % sprite_id).is_true()

func test_flare_gun_all_ammo_variants_and_sticky_light_flare() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	# [ammo item, projectile id]
	var variants := [
		["Flare", 163], ["BlueFlare", 310], ["SpelunkerFlare", 1008],
		["CursedFlare", 1009], ["RainbowFlare", 1010], ["ShimmerFlare", 1011],
	]
	for v in variants:
		await _clear_combat()
		var ammo_id := str(v[0])
		var proj_id := int(v[1])
		await _use_weapon(player, "FlareGun", ammo_id, 10)
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(ammo_id))).override_failure_message(
			"Flare Gun should consume one " + ammo_id).is_equal(9)
		assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(18.0 / 60.0, 0.006)
		var spawned := _projectiles("FlareGun", proj_id)
		assert_int(spawned.size()).override_failure_message(
			"Flare Gun + %s should spawn Projectile %d" % [ammo_id, proj_id]).is_equal(1)
		if spawned.size() != 1:
			continue
		var proj = spawned[0]
		assert_str(str(proj.SpriteName)).is_equal("Projectile_%d" % proj_id)
		assert_bool(_is_base_or_crit(int(proj.Damage), 3)).is_true()
		assert_float(float(proj.Knockback)).is_equal_approx(1.5, 0.02)
		assert_int(int(proj.PierceRemaining)).is_equal(-1)
		assert_int(int(proj.ExtraUpdates)).is_equal(0)
		assert_float(float(proj.LifeSeconds)).is_equal_approx(600.0, 0.1)
		assert_int(int(proj.GravityDelayUpdates)).is_equal(30)
		assert_float(float(proj.GravityPxPerUpdateSquared)).is_equal_approx(0.09, 0.001)
		assert_float(proj.Velocity.dot(forward)).is_equal_approx(22.5, 0.05)
	# Sticky flare: it stops in the wall, zeroes velocity/damage, stays alive as a light.
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	await _use_weapon(player, "FlareGun", "Flare", 5)
	player.UseSelectedItem()
	var flares := _projectiles("FlareGun", 163)
	assert_int(flares.size()).is_equal(1)
	var stuck := false
	for _i in range(90):
		await get_tree().physics_frame
		if flares.size() == 1 and is_instance_valid(flares[0]) and bool(flares[0].IsStuck):
			stuck = true
			break
	assert_bool(stuck).override_failure_message("Flare 163 should stick to the wall").is_true()
	if flares.size() == 1 and is_instance_valid(flares[0]):
		var flare = flares[0]
		assert_float(flare.Velocity.length()).is_equal_approx(0.0, 0.01)
		assert_int(int(flare.Damage)).is_equal(0)
		assert_int(int(flare.PierceRemaining)).is_equal(-1)
		assert_bool(bool(flare.Finished)).is_false()
		assert_float(flare.global_position.distance_to(wall.global_position)).is_less(0.6)
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	# Open-sky gravity after 30 updates.
	await _clear_combat()
	await _use_weapon(player, "FlareGun", "BlueFlare", 5)
	player.UseSelectedItem()
	var fly := _projectiles("FlareGun", 310)
	assert_int(fly.size()).is_equal(1)
	if fly.size() == 1:
		var initial_vy: float = fly[0].Velocity.y
		for _i in range(45):
			await get_tree().physics_frame
		if is_instance_valid(fly[0]) and not bool(fly[0].Finished):
			assert_float(float(fly[0].Velocity.y)).override_failure_message(
				"Flare 310 should gain gravity 0.09 px/update^2 after 30 updates").is_less(initial_vy - 0.5)
	# No flare ammo -> nothing fires.
	await _clear_combat()
	await _use_weapon(player, "FlareGun")
	player.UseSelectedItem()
	assert_int(_projectiles("FlareGun").size()).is_equal(0)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(18.0 / 60.0, 0.006)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_fireworks_launcher_consumes_rocket_and_fires_two_random_fireworks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	# [rocket ammo, expected damage, expected knockback]
	var cases := [
		["RocketI", 65, 8.0],
		["RocketIII", 90, 10.0],
		["MiniNukeI", 100, 8.0],
	]
	for c in cases:
		await _clear_combat()
		var ammo_id := str(c[0])
		await _use_weapon(player, "FireworksLauncher", ammo_id, 10)
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(ammo_id))).override_failure_message(
			"Celebration should consume one " + ammo_id).is_equal(9)
		assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(30.0 / 60.0, 0.006)
		var spawned := _projectiles("FireworksLauncher")
		assert_int(spawned.size()).override_failure_message(
			"Celebration should fire 2 fireworks per shot").is_equal(2)
		for proj in spawned:
			var pid := int(proj.ProjectileId)
			assert_int(pid).is_between(167, 170)
			assert_str(str(proj.SpriteName)).is_equal("Projectile_%d" % pid)
			assert_bool(_is_base_or_crit(int(proj.Damage), int(c[1]))).override_failure_message(
				"Firework damage expected %d, got %d" % [int(c[1]), int(proj.Damage)]).is_true()
			assert_float(float(proj.Knockback)).is_equal_approx(float(c[2]), 0.02)
			assert_float(float(proj.LifeSeconds)).is_equal_approx(45.0 / 60.0, 0.01)
			assert_int(int(proj.PierceRemaining)).is_equal(1)
			assert_int(int(proj.ExtraUpdates)).is_equal(0)
			assert_int(int(proj.GravityDelayUpdates)).is_equal(-1)
			assert_float(proj.Velocity.dot(forward)).is_equal_approx(28.125, 0.05)
	# No rocket ammo -> no fireworks.
	await _clear_combat()
	await _use_weapon(player, "FireworksLauncher")
	player.UseSelectedItem()
	assert_int(_projectiles("FireworksLauncher").size()).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_paintball_water_and_shimmer_guns() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# Painter Paintball Gun: no ammo, ±0.5 px/tick per-axis spread, crit+7, Projectile 587.
	await _clear_combat()
	await _use_weapon(player, "PainterPaintballGun")
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("PainterPaintballGun"))).is_equal(1)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(9.0 / 60.0, 0.006)
	var paintballs := _projectiles("PainterPaintballGun", 587)
	assert_int(paintballs.size()).is_equal(1)
	if paintballs.size() == 1:
		var ball = paintballs[0]
		assert_str(str(ball.SpriteName)).is_equal("Projectile_587")
		assert_bool(_is_base_or_crit(int(ball.Damage), 12)).is_true()
		assert_float(float(ball.Knockback)).is_equal_approx(1.25, 0.02)
		assert_int(int(ball.ExtraUpdates)).is_equal(0)
		assert_float(float(ball.LifeSeconds)).is_equal_approx(60.0, 0.05)
		var lateral: Vector3 = ball.Velocity - forward * ball.Velocity.dot(forward)
		assert_float(ball.Velocity.dot(forward)).is_equal_approx(18.75, 0.05)
		assert_float(lateral.length()).is_less_equal(1.33 * 1.42)
	# Water Gun: Projectile 358, extraUpdates2, ~0.372s lifetime, 0 damage, Wet 25s.
	await _clear_combat()
	var water_dummy = _spawn_dummy(world, cam.global_position + forward * 3.5 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var water_hp := int(water_dummy.Health.CurrentHealth)
	await _use_weapon(player, "WaterGun")
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("WaterGun"))).is_equal(1)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(20.0 / 60.0, 0.006)
	var waters := _projectiles("WaterGun", 358)
	assert_int(waters.size()).is_equal(1)
	if waters.size() == 1:
		var water = waters[0]
		assert_str(str(water.SpriteName)).is_equal("")
		assert_int(int(water.Damage)).is_equal(0)
		assert_int(int(water.ExtraUpdates)).is_equal(2)
		assert_int(int(water.PierceRemaining)).is_equal(-1)
		assert_float(float(water.LifeSeconds)).is_equal_approx(67.0 / 180.0, 0.01)
		assert_int(int(water.GravityDelayUpdates)).is_equal(-1)
		assert_float(water.Velocity.dot(forward)).is_equal_approx(61.875, 0.1)
	var wet := false
	for _i in range(60):
		await get_tree().physics_frame
		if water_dummy.HasDebuff("Wet"):
			wet = true
			break
	assert_bool(wet).override_failure_message("Water Gun should apply Wet to a hit enemy").is_true()
	var wet_remaining: float = float(water_dummy.GetDebuffRemaining("Wet"))
	assert_float(wet_remaining).is_between(24.0, 25.1)
	assert_int(int(water_dummy.Health.CurrentHealth)).override_failure_message(
		"Water Gun deals 0 damage").is_equal(water_hp)
	if water_dummy != null and is_instance_valid(water_dummy):
		water_dummy.queue_free()
	# Shimmer Gun: Projectile 1042, extraUpdates2, gravity after 30 updates, Shimmer buff.
	await _clear_combat()
	var shimmer_dummy = _spawn_dummy(world, cam.global_position + forward * 3.5 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var shimmer_hp := int(shimmer_dummy.Health.CurrentHealth)
	await _use_weapon(player, "ShimmerGun")
	player.UseSelectedItem()
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(20.0 / 60.0, 0.006)
	var shimmers := _projectiles("ShimmerGun", 1042)
	assert_int(shimmers.size()).is_equal(1)
	if shimmers.size() == 1:
		var shimmer = shimmers[0]
		assert_str(str(shimmer.SpriteName)).is_equal("")
		assert_int(int(shimmer.Damage)).is_equal(0)
		assert_int(int(shimmer.ExtraUpdates)).is_equal(2)
		assert_int(int(shimmer.PierceRemaining)).is_equal(-1)
		assert_float(float(shimmer.LifeSeconds)).is_equal_approx(67.0 / 180.0, 0.01)
		assert_int(int(shimmer.GravityDelayUpdates)).is_equal(30)
		assert_float(float(shimmer.GravityPxPerUpdateSquared)).is_equal_approx(0.1, 0.001)
		assert_float(shimmer.Velocity.dot(forward)).is_equal_approx(56.25, 0.1)
	var shimmery := false
	for _i in range(60):
		await get_tree().physics_frame
		if shimmer_dummy.HasDebuff("Shimmer"):
			shimmery = true
			break
	assert_bool(shimmery).override_failure_message("Shimmer Gun should apply Shimmer to a hit enemy").is_true()
	var shimmer_remaining: float = float(shimmer_dummy.GetDebuffRemaining("Shimmer"))
	assert_float(shimmer_remaining).is_between(1.2, 1.75)
	assert_int(int(shimmer_dummy.Health.CurrentHealth)).override_failure_message(
		"Shimmer Gun deals 0 damage").is_equal(shimmer_hp)
	if shimmer_dummy != null and is_instance_valid(shimmer_dummy):
		shimmer_dummy.queue_free()
	# Shimmer stream gravity in open sky: after 30 updates (+0.1 px/update^2).
	await _clear_combat()
	await _use_weapon(player, "ShimmerGun")
	player.UseSelectedItem()
	var open_shimmer := _projectiles("ShimmerGun", 1042)
	if open_shimmer.size() == 1:
		var initial_vy: float = open_shimmer[0].Velocity.y
		for _i in range(16):
			await get_tree().physics_frame
		if is_instance_valid(open_shimmer[0]) and not bool(open_shimmer[0].Finished):
			assert_float(float(open_shimmer[0].Velocity.y)).is_less(initial_vy - 0.1)
	await _clear_combat()
	await Helper.dispose_world(self, world)
