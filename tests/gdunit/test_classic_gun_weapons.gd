class_name TestClassicGunWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 classic gun batch:
# Blowpipe 281 / Blowgun 986 (dart + Seed 51), Snowball Cannon 1319 (Projectile 166),
# Flintlock Pistol 95, Musket 96, Handgun 164, Phoenix Blaster 219, Boomstick 964,
# RedRyder 1870, Revolver 2269, Gatligator 2270 (Bullet 14).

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

func _right(cam: Camera3D) -> Vector3:
	return cam.global_basis.x.normalized()

func _is_base_or_crit(damage: int, base_damage: int) -> bool:
	return damage == base_damage or damage == base_damage * 2

func test_classic_gun_sprites_exist() -> void:
	for sprite_id in [14, 242, 51, 166]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing classic gun projectile sprite Projectile_%d.png" % sprite_id).is_true()

func test_classic_gun_use_selected_item_dispatch_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	# [item, ammo, projectile id, damage incl ammo, knockback incl ammo, use ticks,
	#  forward speed world, sprite, pierce, extra updates, life seconds, gravity delay, gravity px,
	#  min shots, max shots, forward speed tolerance]
	var cases := [
		["Blowpipe", "PoisonDart", 267, 19, 5.5, 25, 24.375, "Projectile_267", 1, 0, 60.0, 20, 0.075, 1, 1, 0.05],
		["Blowpipe", "Seed", 51, 13, 3.5, 25, 20.625, "Projectile_51", 1, 0, 60.0, -1, 0.0, 1, 1, 0.05],
		["Blowgun", "PoisonDart", 267, 37, 6.0, 35, 28.125, "Projectile_267", 1, 0, 60.0, 20, 0.075, 1, 1, 0.05],
		["SnowballCannon", "Snowball", 166, 18, 6.75, 19, 33.75, "Projectile_166", 1, 0, 60.0, 20, 0.3, 1, 1, 0.05],
		["FlintlockPistol", "MusketBall", 14, 20, 3.0, 16, 37.5, "Projectile_14", 1, 1, 5.0, -1, 0.0, 1, 1, 0.05],
		["Musket", "MusketBall", 14, 38, 7.25, 32, 48.75, "Projectile_14", 1, 1, 5.0, -1, 0.0, 1, 1, 0.05],
		["Handgun", "MusketBall", 14, 33, 5.0, 15, 52.5, "Projectile_14", 1, 1, 5.0, -1, 0.0, 1, 1, 0.05],
		["PhoenixBlaster", "MusketBall", 14, 37, 4.0, 14, 63.75, "Projectile_14", 1, 1, 5.0, -1, 0.0, 1, 1, 0.05],
		["Boomstick", "MusketBall", 14, 21, 7.75, 40, 35.0625, "Projectile_14", 1, 1, 5.0, -1, 0.0, 3, 4, 0.05],
		["RedRyder", "MusketBall", 14, 27, 5.75, 38, 45.0, "Projectile_14", 1, 1, 5.0, -1, 0.0, 1, 1, 0.05],
		["Revolver", "MusketBall", 14, 27, 6.5, 22, 75.0, "Projectile_14", 1, 1, 5.0, -1, 0.0, 1, 1, 0.05],
		["Gatligator", "MusketBall", 14, 28, 3.5, 7, 45.0, "Projectile_14", 1, 1, 5.0, -1, 0.0, 1, 1, 20.0],
	]
	for c in cases:
		await _clear_combat()
		var item_id := str(c[0])
		var ammo_id := str(c[1])
		await _use_weapon(player, item_id, ammo_id, 50)
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should not be consumed" % item_id).is_equal(1)
		var ammo_left := int(player.CountInventoryItem(ammo_id))
		if item_id == "Gatligator":
			assert_bool(ammo_left >= 49 and ammo_left <= 50).override_failure_message(
				"Gatligator should save ammo half the time, left=%d" % ammo_left).is_true()
		else:
			assert_int(ammo_left).override_failure_message(
				"%s + %s should consume one ammo" % [item_id, ammo_id]).is_equal(49)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown" % item_id).is_equal_approx(float(c[5]) / 60.0, 0.006)
		var spawned := _projectiles(item_id, int(c[2]))
		assert_int(spawned.size()).override_failure_message(
			"%s + %s projectile count" % [item_id, ammo_id]).is_between(int(c[13]), int(c[14]))
		if spawned.size() < int(c[13]) or spawned.size() > int(c[14]):
			continue
		for proj in spawned:
			assert_str(str(proj.SpriteName)).override_failure_message(
				"%s sprite" % item_id).is_equal(str(c[7]))
			assert_bool(_is_base_or_crit(int(proj.Damage), int(c[3]))).override_failure_message(
				"%s + %s damage expected %d, got %d" % [item_id, ammo_id, int(c[3]), int(proj.Damage)]).is_true()
			assert_float(float(proj.Knockback)).override_failure_message(
				"%s + %s knockback" % [item_id, ammo_id]).is_equal_approx(float(c[4]), 0.02)
			assert_int(int(proj.PierceRemaining)).override_failure_message(
				"%s starting pierce" % item_id).is_equal(int(c[8]))
			assert_int(int(proj.ExtraUpdates)).override_failure_message(
				"%s extraUpdates" % item_id).is_equal(int(c[9]))
			assert_float(float(proj.LifeSeconds)).override_failure_message(
				"%s lifetime" % item_id).is_equal_approx(float(c[10]), 0.02)
			assert_int(int(proj.GravityDelayUpdates)).override_failure_message(
				"%s gravity delay" % item_id).is_equal(int(c[11]))
			assert_float(float(proj.GravityPxPerUpdateSquared)).is_equal_approx(float(c[12]), 0.001)
			var forward_speed: float = proj.Velocity.dot(forward)
			assert_float(forward_speed).override_failure_message(
				"%s forward speed expected %.4f, got %.4f" % [item_id, float(c[6]), forward_speed]).is_equal_approx(
					float(c[6]), float(c[15]))
	# No dart ammo: Blowpipe fires nothing.
	await _clear_combat()
	await _use_weapon(player, "Blowpipe")
	player.UseSelectedItem()
	assert_int(_projectiles("Blowpipe").size()).override_failure_message(
		"Blowpipe must require dart/seed ammo").is_equal(0)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(25.0 / 60.0, 0.006)
	# Ammo slots take priority over main inventory bullets.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("Revolver", 1)
	player.GiveItem("MusketBall", 5)
	player.SetAmmoSlotForTest(0, "SilverBullet", 5, 0)
	assert_bool(player.SelectItemById("Revolver")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var revolver_shots := _projectiles("Revolver", 981)
	assert_int(revolver_shots.size()).is_equal(1)
	if revolver_shots.size() == 1:
		assert_bool(_is_base_or_crit(int(revolver_shots[0].Damage), 20 + 9)).is_true()
		assert_float(revolver_shots[0].Velocity.dot(forward)).is_equal_approx(76.875, 0.1)
	assert_int(int(player.GetSpecialRangedAmmoSlotAmountForTest(0))).is_equal(4)
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(5)
	# Endless Musket Pouch is never consumed by classic bullet guns.
	await _clear_combat()
	await _use_weapon(player, "Handgun", "EndlessMusketPouch", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessMusketPouch"))).is_equal(1)
	assert_int(_projectiles("Handgun", 14).size()).is_equal(1)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_snowball_projectile_gravity_and_horizontal_drag_after_20_updates() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	await _use_weapon(player, "SnowballCannon", "Snowball", 10)
	player.UseSelectedItem()
	var balls := _projectiles("SnowballCannon", 166)
	assert_int(balls.size()).is_equal(1)
	if balls.size() == 1:
		var ball = balls[0]
		var initial_forward: float = ball.Velocity.dot(forward)
		var initial_vertical: float = ball.Velocity.y
		assert_float(initial_forward).is_equal_approx(33.75, 0.05)
		for _i in range(30):
			await get_tree().physics_frame
			if not is_instance_valid(ball) or bool(ball.Finished):
				break
		if is_instance_valid(ball) and not bool(ball.Finished):
			assert_float(float(ball.Velocity.y)).override_failure_message(
				"Snowball 166 should gain downward gravity 0.3 px/update^2 after 20 updates").is_less(initial_vertical - 1.0)
			assert_float(ball.Velocity.dot(forward)).override_failure_message(
				"Snowball 166 should lose horizontal speed x0.98/update after gravity starts").is_less(initial_forward * 0.95)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_gatligator_ammo_save_spread_and_speed_jitter() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	await _use_weapon(player, "Gatligator", "MusketBall", 80)
	var shots := 40
	for _i in range(shots):
		player.UseSelectedItem()
	assert_int(_projectiles("Gatligator", 14).size()).override_failure_message(
		"Gatligator should spawn one bullet per shot").is_equal(shots)
	var remaining := int(player.CountInventoryItem("MusketBall"))
	var consumed := 80 - remaining
	assert_int(consumed).override_failure_message(
		"Gatligator 50 percent ammo save consumed %d of %d shots" % [consumed, shots]).is_between(4, 37)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(7.0 / 60.0, 0.006)
	var max_lateral := 0.0
	var saw_forward_jitter := false
	for proj in _projectiles("Gatligator", 14):
		var v: Vector3 = proj.Velocity
		var fwd := v.dot(forward)
		var lateral := (v - forward * fwd).length()
		if lateral > max_lateral:
			max_lateral = lateral
		if absf(fwd - 45.0) > 1.0:
			saw_forward_jitter = true
	assert_float(max_lateral).override_failure_message(
		"Gatligator dual ±50*0.03 + ±40*0.05 spread should produce lateral velocity").is_greater(1.0)
	assert_bool(saw_forward_jitter).override_failure_message(
		"Gatligator 1/3 ±40% velocity jitter should perturb forward speed in 40 shots").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
