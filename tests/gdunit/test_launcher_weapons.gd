class_name TestLauncherWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 launcher batch:
# GrenadeLauncher 758 -> Projectile 133/136/139/142 + variants
# RocketLauncher 759 -> 134/137/140/143 + variants
# ProximityMineLauncher 760 -> 135/138/141/144 + variants (20-mine cap)
# Rocket ammo 771-774/4445-4449/4457-4459 -> Projectiles 133-144 / 776-801.

const AMMO_ROWS = [
	{"id": "RocketI", "dmg": 40, "kb": 4.0, "proj": [133, 134, 135],
		"width": [128.0, 128.0, 128.0], "ekb": [8.0, 8.0, 8.0], "time": [180, 3600, 3600]},
	{"id": "RocketII", "dmg": 40, "kb": 4.0, "proj": [136, 137, 138],
		"width": [128.0, 128.0, 128.0], "ekb": [8.0, 8.0, 8.0], "time": [180, 3600, 3600]},
	{"id": "RocketIII", "dmg": 65, "kb": 6.0, "proj": [139, 140, 141],
		"width": [200.0, 200.0, 200.0], "ekb": [10.0, 10.0, 10.0], "time": [180, 3600, 3600]},
	{"id": "RocketIV", "dmg": 65, "kb": 6.0, "proj": [142, 143, 144],
		"width": [200.0, 200.0, 200.0], "ekb": [10.0, 10.0, 10.0], "time": [180, 3600, 3600]},
	{"id": "ClusterRocketI", "dmg": 50, "kb": 4.0, "proj": [777, 776, 778],
		"width": [128.0, 128.0, 128.0], "ekb": [12.0, 12.0, 12.0], "time": [180, 3600, 3600]},
	{"id": "ClusterRocketII", "dmg": 50, "kb": 4.0, "proj": [781, 780, 782],
		"width": [128.0, 128.0, 128.0], "ekb": [12.0, 12.0, 12.0], "time": [180, 3600, 3600]},
	{"id": "WetRocket", "dmg": 40, "kb": 4.0, "proj": [785, 784, 786],
		"width": [48.0, 48.0, 48.0], "ekb": [12.0, 12.0, 12.0], "time": [180, 3600, 3600]},
	{"id": "LavaRocket", "dmg": 40, "kb": 4.0, "proj": [788, 787, 789],
		"width": [48.0, 48.0, 48.0], "ekb": [12.0, 12.0, 12.0], "time": [180, 3600, 3600]},
	{"id": "HoneyRocket", "dmg": 40, "kb": 4.0, "proj": [791, 790, 792],
		"width": [48.0, 48.0, 48.0], "ekb": [12.0, 12.0, 12.0], "time": [180, 3600, 3600]},
	{"id": "DryRocket", "dmg": 40, "kb": 4.0, "proj": [800, 799, 801],
		"width": [48.0, 48.0, 48.0], "ekb": [12.0, 12.0, 12.0], "time": [180, 3600, 3600]},
	{"id": "MiniNukeI", "dmg": 75, "kb": 4.0, "proj": [794, 793, 795],
		"width": [250.0, 250.0, 250.0], "ekb": [12.0, 12.0, 12.0], "time": [180, 3600, 3600]},
	{"id": "MiniNukeII", "dmg": 75, "kb": 4.0, "proj": [797, 796, 798],
		"width": [250.0, 250.0, 250.0], "ekb": [12.0, 12.0, 12.0], "time": [180, 3600, 3600]},
]

const WEAPON_ROWS = [
	{"id": "GrenadeLauncher", "idx": 0, "use": 20, "dmg": 60, "kb": 4.0, "speed_px": 10.0},
	{"id": "RocketLauncher", "idx": 1, "use": 30, "dmg": 55, "kb": 4.0, "speed_px": 5.0},
	{"id": "ProximityMineLauncher", "idx": 2, "use": 50, "dmg": 80, "kb": 4.0, "speed_px": 12.0},
]

const MINE_PROJECTILE_IDS = [135, 138, 141, 144, 778, 782, 786, 789, 792, 795, 798, 801]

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
	for group_name in ["special_launcher_projectile", "special_gun_projectile", "piranha_projectile",
			"ranged_projectile", "arrow_projectile", "special_ranged_projectile", "dropped_item"]:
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

func _projectiles(item_id: String = "", projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_launcher_projectile"):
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
	wall.name = "LauncherTestWall"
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

func _spawn_platform(world: Node, center: Vector3, size: Vector3) -> StaticBody3D:
	var platform := StaticBody3D.new()
	platform.name = "LauncherTestPlatform"
	var shape_node := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = size
	shape_node.shape = box
	platform.add_child(shape_node)
	world.add_child(platform)
	platform.global_position = center
	await get_tree().physics_frame
	await get_tree().physics_frame
	return platform

func _expected_tile_radius(proj_id: int) -> int:
	if [136, 137, 138, 780, 781, 782, 783].has(proj_id):
		return 3
	if [142, 143, 144].has(proj_id):
		return 5
	if [796, 797, 798].has(proj_id):
		return 7
	return 0

func test_launcher_projectile_sprites_exist() -> void:
	for sprite_id in range(133, 145) + range(776, 802):
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied launcher sprite Projectile_%d.png" % sprite_id).is_true()

func test_launcher_use_selected_item_dispatch_ammo_catalog_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	for w in WEAPON_ROWS:
		var item_id := str(w["id"])
		var weapon_idx := int(w["idx"])
		for a in AMMO_ROWS:
			await _clear_combat()
			var ammo_id := str(a["id"])
			var pid := int(a["proj"][weapon_idx])
			await _use_weapon(player, item_id, ammo_id, 10)
			player.UseSelectedItem()
			assert_int(int(player.CountInventoryItem(ammo_id))).override_failure_message(
				"%s + %s should consume one ammo" % [item_id, ammo_id]).is_equal(9)
			assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
				"%s use cooldown" % item_id).is_equal_approx(float(w["use"]) / 60.0, 0.006)
			var spawned := _projectiles(item_id, pid)
			assert_int(spawned.size()).override_failure_message(
				"%s + %s should spawn Projectile %d" % [item_id, ammo_id, pid]).is_equal(1)
			if spawned.size() != 1:
				continue
			var proj = spawned[0]
			assert_str(str(proj.SpriteName)).override_failure_message(
				"%s sprite" % item_id).is_equal("Projectile_%d" % pid)
			assert_int(int(proj.Damage)).override_failure_message(
				"%s + %s damage" % [item_id, ammo_id]).is_equal(int(w["dmg"]) + int(a["dmg"]))
			assert_float(float(proj.Knockback)).override_failure_message(
				"%s + %s knockback" % [item_id, ammo_id]).is_equal_approx(
					float(w["kb"]) + float(a["kb"]), 0.02)
			assert_float(float(proj.ExplosionWidthPx)).is_equal_approx(float(a["width"][weapon_idx]), 0.01)
			assert_float(float(proj.ExplosionKnockback)).is_equal_approx(float(a["ekb"][weapon_idx]), 0.01)
			assert_float(float(proj.ExplosionRadius)).is_equal_approx(
				float(a["width"][weapon_idx]) * 0.5 * 0.03125, 0.001)
			assert_int(int(proj.TimeLeftUpdates)).is_equal(int(a["time"][weapon_idx]))
			assert_int(int(proj.RemainingUpdates)).is_equal(int(a["time"][weapon_idx]))
			assert_int(int(proj.ExtraUpdates)).is_equal(0)
			assert_bool(bool(proj.IsProximityMine)).is_equal(weapon_idx == 2)
			assert_bool(bool(proj.IsRocketDoubleDamage)).is_equal(weapon_idx == 1)
			assert_bool(bool(proj.DealsTripleDamageWhenStationary)).is_equal(weapon_idx == 2)
			assert_int(int(proj.TileBreakRadius)).is_equal(_expected_tile_radius(pid))
			assert_float(proj.Velocity.dot(forward)).override_failure_message(
				"%s + %s forward speed" % [item_id, ammo_id]).is_equal_approx(
					float(w["speed_px"]) * 1.875, 0.05)
	# No ammo -> no projectile, use time still consumed.
	await _clear_combat()
	await _use_weapon(player, "GrenadeLauncher")
	player.UseSelectedItem()
	assert_int(_projectiles("GrenadeLauncher").size()).is_equal(0)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(20.0 / 60.0, 0.006)
	# Ammo slots take priority over main inventory.
	await _clear_combat()
	await _use_weapon(player, "RocketLauncher", "RocketI", 5)
	player.SetAmmoSlotForTest(0, "RocketII", 5, 0)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_projectiles("RocketLauncher", 137).size()).override_failure_message(
		"Rocket Launcher should use RocketII from the ammo slot").is_equal(1)
	assert_int(int(player.CountInventoryItem("RocketI"))).is_equal(5)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_grenade_gravity_delay_bounce_and_rocket_wall_fuse() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# Grenade: no gravity for first 15 updates, then +0.2 px/update^2 downward.
	await _clear_combat()
	await _use_weapon(player, "GrenadeLauncher", "RocketI", 5)
	player.UseSelectedItem()
	var grenades := _projectiles("GrenadeLauncher", 133)
	assert_int(grenades.size()).is_equal(1)
	if grenades.size() == 1:
		var grenade = grenades[0]
		assert_int(int(grenade.GravityDelayUpdates)).is_equal(15)
		assert_float(float(grenade.GravityPxPerUpdateSquared)).is_equal_approx(0.2, 0.001)
		var initial_vy := float(grenade.Velocity.y)
		for _i in range(10):
			await get_tree().physics_frame
		if is_instance_valid(grenade) and not bool(grenade.HasExploded):
			assert_float(float(grenade.Velocity.y)).is_equal_approx(initial_vy, 0.001)
		for _i in range(10):
			await get_tree().physics_frame
		if is_instance_valid(grenade) and not bool(grenade.HasExploded):
			assert_float(float(grenade.Velocity.y)).override_failure_message(
				"Grenade should fall after 15-update delay").is_less(initial_vy - 0.2)
	# Grenade bounces off wall with restitution 0.4 and stays alive.
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	await _use_weapon(player, "GrenadeLauncher", "RocketI", 5)
	player.UseSelectedItem()
	var bouncers := _projectiles("GrenadeLauncher", 133)
	assert_int(bouncers.size()).is_equal(1)
	var bounced := false
	for _i in range(60):
		await get_tree().physics_frame
		if bouncers.size() == 1 and is_instance_valid(bouncers[0]) and int(bouncers[0].BounceCount) > 0:
			bounced = true
			break
	assert_bool(bounced).override_failure_message("Grenade 133 should bounce off the wall").is_true()
	if bounced and is_instance_valid(bouncers[0]):
		assert_bool(bool(bouncers[0].HasExploded)).is_false()
		assert_float(bouncers[0].Velocity.dot(forward)).is_less(0.0)
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	# Rocket accelerates x1.1/update up to 15 px/tick and fuses to explosion on wall hit.
	await _clear_combat()
	await _use_weapon(player, "RocketLauncher", "RocketI", 5)
	player.UseSelectedItem()
	var rockets := _projectiles("RocketLauncher", 134)
	assert_int(rockets.size()).is_equal(1)
	if rockets.size() == 1:
		var rocket = rockets[0]
		var v0: float = rocket.Velocity.length()
		for _i in range(3):
			await get_tree().physics_frame
		if is_instance_valid(rocket) and not bool(rocket.HasExploded):
			assert_float(rocket.Velocity.length()).override_failure_message(
				"Rocket should accelerate x1.1 per update").is_greater(v0 * 1.2)
	await _clear_combat()
	var wall2 = await _spawn_wall(world, cam, forward, 2.5)
	await _use_weapon(player, "RocketLauncher", "RocketI", 5)
	player.UseSelectedItem()
	var wall_rockets := _projectiles("RocketLauncher", 134)
	assert_int(wall_rockets.size()).is_equal(1)
	if wall_rockets.size() == 1:
		var wr = wall_rockets[0]
		wr.Crit = false
		wr.CritChance = 0
		wr.ApplyDamageVariance = false
		var exploded := false
		for _i in range(60):
			await get_tree().physics_frame
			if is_instance_valid(wr) and bool(wr.HasExploded):
				exploded = true
				break
		assert_bool(exploded).override_failure_message(
			"Rocket should stop and explode shortly after hitting the wall").is_true()
		if is_instance_valid(wr):
			assert_float(float(wr.ExplosionWidthPx)).is_equal_approx(128.0, 0.01)
	if wall2 != null and is_instance_valid(wall2):
		wall2.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_rocket_direct_double_and_cluster_fragments() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	# Rocket direct hit deals 2x to primary enemy; splash deals 1x to a nearby secondary.
	await _clear_combat()
	var cam_pos := cam.global_position
	var primary = _spawn_dummy(world, cam_pos + forward * 4.0 - Vector3.UP * 0.7)
	var secondary = _spawn_dummy(world, cam_pos + forward * 4.0 + right * 1.4 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var primary_hp := int(primary.Health.CurrentHealth)
	var secondary_hp := int(secondary.Health.CurrentHealth)
	await _use_weapon(player, "RocketLauncher", "RocketI", 5)
	player.UseSelectedItem()
	var rockets := _projectiles("RocketLauncher", 134)
	assert_int(rockets.size()).is_equal(1)
	if rockets.size() == 1:
		var rocket = rockets[0]
		rocket.Crit = false
		rocket.CritChance = 0
		rocket.ApplyDamageVariance = false
		var exploded := false
		for _i in range(90):
			await get_tree().physics_frame
			if is_instance_valid(rocket) and bool(rocket.HasExploded):
				exploded = true
				break
		assert_bool(exploded).override_failure_message("Rocket should explode on enemy hit").is_true()
		if is_instance_valid(rocket):
			assert_int(int(rocket.DirectHitCount)).is_equal(1)
			assert_int(int(rocket.ExplosionHitCount)).is_equal(1)
		assert_int(primary_hp - int(primary.Health.CurrentHealth)).override_failure_message(
			"Rocket direct hit should deal 2x (95*2=190)").is_equal(190)
		assert_int(secondary_hp - int(secondary.Health.CurrentHealth)).override_failure_message(
			"Rocket explosion splash should deal 1x (95)").is_equal(95)
	if primary != null and is_instance_valid(primary):
		primary.queue_free()
	if secondary != null and is_instance_valid(secondary):
		secondary.queue_free()
	# Cluster Rocket I spawns 6 firing fragments 779 with timeLeft 60-rand(30), damage half.
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	await _use_weapon(player, "RocketLauncher", "ClusterRocketI", 5)
	player.UseSelectedItem()
	var parents := _projectiles("RocketLauncher", 776)
	assert_int(parents.size()).is_equal(1)
	if parents.size() == 1:
		var parent = parents[0]
		parent.Crit = false
		parent.CritChance = 0
		parent.ApplyDamageVariance = false
		var exploded := false
		for _i in range(90):
			await get_tree().physics_frame
			if is_instance_valid(parent) and bool(parent.HasExploded):
				exploded = true
				break
		assert_bool(exploded).is_true()
		if is_instance_valid(parent):
			assert_int(int(parent.SpawnedChildrenCount)).is_equal(6)
		var children := _projectiles("", 779)
		assert_int(children.size()).override_failure_message(
			"Cluster Rocket I should spawn 6 fragments 779").is_equal(6)
		for child in children:
			assert_int(int(child.Damage)).is_equal(52)
			assert_str(str(child.SpriteName)).is_equal("Projectile_779")
			assert_float(float(child.ExplosionWidthPx)).is_equal_approx(48.0, 0.01)
			assert_float(float(child.ExplosionKnockback)).is_equal_approx(8.0, 0.01)
			assert_int(int(child.TileBreakRadius)).is_equal(0)
			assert_int(int(child.RemainingUpdates)).is_between(10, 60)
	# Cluster Rocket II spawns fragments 783 and destroys radius-3 tiles.
	await _clear_combat()
	await _use_weapon(player, "RocketLauncher", "ClusterRocketII", 5)
	player.UseSelectedItem()
	var parents2 := _projectiles("RocketLauncher", 780)
	assert_int(parents2.size()).is_equal(1)
	if parents2.size() == 1:
		var parent2 = parents2[0]
		parent2.Crit = false
		parent2.CritChance = 0
		parent2.ApplyDamageVariance = false
		for _i in range(90):
			await get_tree().physics_frame
			if is_instance_valid(parent2) and bool(parent2.HasExploded):
				break
		if is_instance_valid(parent2):
			assert_int(int(parent2.SpawnedChildrenCount)).is_equal(6)
			assert_int(int(parent2.TileBreakRadius)).is_equal(3)
		var children2 := _projectiles("", 783)
		assert_int(children2.size()).override_failure_message(
			"Cluster Rocket II should spawn 6 fragments 783").is_equal(6)
		for child in children2:
			assert_int(int(child.Damage)).is_equal(52)
			assert_str(str(child.SpriteName)).is_equal("Projectile_783")
			assert_int(int(child.TileBreakRadius)).is_equal(3)
			assert_int(int(child.SpriteFrames)).is_equal(4)
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_proximity_mine_settles_triple_damage_and_20_cap() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var platform = await _spawn_platform(world,
		cam.global_position + forward * 6.0 - Vector3.UP * 2.0, Vector3(30.0, 0.5, 30.0))
	await _clear_combat()
	await _use_weapon(player, "ProximityMineLauncher", "RocketI", 5)
	player.UseSelectedItem()
	var mines := _projectiles("ProximityMineLauncher", 135)
	assert_int(mines.size()).is_equal(1)
	if mines.size() == 1:
		var mine = mines[0]
		mine.Crit = false
		mine.CritChance = 0
		mine.ApplyDamageVariance = false
		assert_int(int(mine.GravityDelayUpdates)).is_equal(0)
		assert_float(float(mine.GravityPxPerUpdateSquared)).is_equal_approx(0.2, 0.001)
		var settled := false
		var settled_frames := 0
		for _i in range(240):
			await get_tree().physics_frame
			if is_instance_valid(mine) and bool(mine.IsStationary) and float(mine.Velocity.length()) < 0.3:
				settled_frames += 1
				if settled_frames >= 5:
					settled = true
					break
			else:
				settled_frames = 0
		assert_bool(settled).override_failure_message("Proximity mine should settle to a stop").is_true()
		if settled and is_instance_valid(mine):
			var dummy = _spawn_dummy(world, mine.global_position - Vector3.UP * 0.7)
			var hp0 := int(dummy.Health.CurrentHealth)
			var exploded := false
			for _i in range(30):
				await get_tree().physics_frame
				if is_instance_valid(mine) and bool(mine.HasExploded):
					exploded = true
					break
			assert_bool(exploded).override_failure_message(
				"Proximity mine should explode when an enemy comes near").is_true()
			assert_int(hp0 - int(dummy.Health.CurrentHealth)).override_failure_message(
				"Stationary mine deals 3x damage (120*3=360)").is_equal(360)
			if is_instance_valid(mine):
				assert_bool(bool(mine.WasStationaryAtExplosion)).is_true()
				assert_int(int(mine.StationaryDamageMultiplier)).is_equal(3)
			if dummy != null and is_instance_valid(dummy):
				dummy.queue_free()
	# 21st mine detonates the oldest so only 20 active mines remain.
	await _clear_combat()
	await _use_weapon(player, "ProximityMineLauncher", "RocketI", 40)
	var first_mine: Node = null
	for i in range(21):
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		if i == 0:
			var just = _projectiles("ProximityMineLauncher", 135)
			if just.size() > 0:
				first_mine = just[0]
	await get_tree().process_frame
	var active_mines: Array = []
	for node in _projectiles("ProximityMineLauncher"):
		if MINE_PROJECTILE_IDS.has(int(node.ProjectileId)) and not bool(node.HasExploded) and not bool(node.Finished):
			active_mines.append(node)
	assert_int(active_mines.size()).override_failure_message(
		"Proximity Mine Launcher must keep at most 20 active mines").is_equal(20)
	assert_int(int(player.LauncherMinesDestroyedOverCap)).is_equal(1)
	if first_mine != null and is_instance_valid(first_mine):
		assert_bool(bool(first_mine.HasExploded)).override_failure_message(
			"The oldest mine should be detonated when the 21st is fired").is_true()
	if platform != null and is_instance_valid(platform):
		platform.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
