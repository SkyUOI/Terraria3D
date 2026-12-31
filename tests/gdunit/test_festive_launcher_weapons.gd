class_name TestFestiveLauncherWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 festive launchers:
# - SnowmanCannon 1946 + all 12 rocket ammo -> Projectiles 338-341 / 803-810, fragments 862/863.
# - Celebration Mk2 3930 channel held Projectile 714 -> firework rockets 715-718 with 7 modes.

const SNOWMAN_AMMO_ROWS = [
	{"id": "RocketI", "dmg": 40, "kb": 4.0, "proj": 338, "width": 128.0, "ekb": 8.0, "tile": 0},
	{"id": "RocketII", "dmg": 40, "kb": 4.0, "proj": 339, "width": 128.0, "ekb": 8.0, "tile": 3},
	{"id": "RocketIII", "dmg": 65, "kb": 6.0, "proj": 340, "width": 200.0, "ekb": 10.0, "tile": 0},
	{"id": "RocketIV", "dmg": 65, "kb": 6.0, "proj": 341, "width": 200.0, "ekb": 10.0, "tile": 5},
	{"id": "ClusterRocketI", "dmg": 50, "kb": 4.0, "proj": 803, "width": 128.0, "ekb": 12.0, "tile": 0},
	{"id": "ClusterRocketII", "dmg": 50, "kb": 4.0, "proj": 804, "width": 128.0, "ekb": 12.0, "tile": 3},
	{"id": "WetRocket", "dmg": 40, "kb": 4.0, "proj": 805, "width": 48.0, "ekb": 12.0, "tile": 0},
	{"id": "LavaRocket", "dmg": 40, "kb": 4.0, "proj": 806, "width": 48.0, "ekb": 12.0, "tile": 0},
	{"id": "HoneyRocket", "dmg": 40, "kb": 4.0, "proj": 807, "width": 48.0, "ekb": 12.0, "tile": 0},
	{"id": "DryRocket", "dmg": 40, "kb": 4.0, "proj": 810, "width": 48.0, "ekb": 12.0, "tile": 0},
	{"id": "MiniNukeI", "dmg": 75, "kb": 4.0, "proj": 808, "width": 250.0, "ekb": 12.0, "tile": 0},
	{"id": "MiniNukeII", "dmg": 75, "kb": 4.0, "proj": 809, "width": 250.0, "ekb": 12.0, "tile": 7},
]

const CELEBRATION_AMMO_ROWS = [
	{"id": "RocketI", "dmg": 40, "kb": 4.0, "proj": 715, "width": 128.0, "tile": 0},
	{"id": "RocketII", "dmg": 40, "kb": 4.0, "proj": 716, "width": 128.0, "tile": 3},
	{"id": "RocketIII", "dmg": 65, "kb": 6.0, "proj": 717, "width": 240.0, "tile": 0},
	{"id": "RocketIV", "dmg": 65, "kb": 6.0, "proj": 718, "width": 240.0, "tile": 5},
	{"id": "ClusterRocketI", "dmg": 50, "kb": 4.0, "proj": 717, "width": 240.0, "tile": 0},
	{"id": "ClusterRocketII", "dmg": 50, "kb": 4.0, "proj": 718, "width": 240.0, "tile": 5},
	{"id": "WetRocket", "dmg": 40, "kb": 4.0, "proj": 717, "width": 240.0, "tile": 0},
	{"id": "LavaRocket", "dmg": 40, "kb": 4.0, "proj": 717, "width": 240.0, "tile": 0},
	{"id": "HoneyRocket", "dmg": 40, "kb": 4.0, "proj": 717, "width": 240.0, "tile": 0},
	{"id": "DryRocket", "dmg": 40, "kb": 4.0, "proj": 717, "width": 240.0, "tile": 0},
	{"id": "MiniNukeI", "dmg": 75, "kb": 4.0, "proj": 717, "width": 240.0, "tile": 0},
	{"id": "MiniNukeII", "dmg": 75, "kb": 4.0, "proj": 718, "width": 240.0, "tile": 5},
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
	for group_name in ["festive_launcher_projectile", "celebration_rocket_projectile",
			"celebration_held_projectile", "special_launcher_projectile", "ranged_projectile",
			"dropped_item"]:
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

func _festive_projectiles(item_id: String = "", projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("festive_launcher_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if item_id != "" and str(node.SourceItemId) != item_id:
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _celebration_rockets(active_only: bool = true) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("celebration_rocket_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if active_only and (bool(node.Finished) or bool(node.HasExploded)):
			continue
		out.append(node)
	return out

func _held_nodes() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("celebration_held_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.Finished):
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
	wall.name = "FestiveLauncherTestWall"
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

func _spawn_celebration_volley(player: CharacterBody3D, mode: int,
		ammo_id: String = "RocketI", ammo_count: int = 10) -> Array:
	await _clear_combat()
	await _use_weapon(player, "Celeb2", ammo_id, ammo_count)
	player.CelebrationForcedModeForTest = mode
	player.UseSelectedItem()
	var rockets: Array = []
	for _i in range(8):
		await get_tree().physics_frame
		rockets = _celebration_rockets(true)
		if rockets.size() > 0:
			break
	return rockets

func test_festive_launcher_sprites_exist() -> void:
	for sprite_id in [338, 339, 340, 341, 714, 715, 716, 717, 718,
			803, 804, 805, 806, 807, 808, 809, 810, 862, 863]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied festive launcher sprite Projectile_%d.png" % sprite_id).is_true()

func test_snowman_cannon_ammo_catalog_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	for row in SNOWMAN_AMMO_ROWS:
		await _clear_combat()
		var ammo_id := str(row["id"])
		var pid := int(row["proj"])
		await _use_weapon(player, "SnowmanCannon", ammo_id, 10)
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(ammo_id))).override_failure_message(
			"SnowmanCannon should consume one " + ammo_id).is_equal(9)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"SnowmanCannon use cooldown").is_equal_approx(15.0 / 60.0, 0.006)
		var spawned := _festive_projectiles("SnowmanCannon", pid)
		assert_int(spawned.size()).override_failure_message(
			"SnowmanCannon + %s should spawn Projectile %d" % [ammo_id, pid]).is_equal(1)
		if spawned.size() != 1:
			continue
		var proj = spawned[0]
		assert_str(str(proj.SpriteName)).is_equal("Projectile_%d" % pid)
		assert_int(int(proj.Damage)).is_equal(67 + int(row["dmg"]))
		assert_float(float(proj.Knockback)).is_equal_approx(4.0 + float(row["kb"]), 0.02)
		assert_float(float(proj.ExplosionWidthPx)).is_equal_approx(float(row["width"]), 0.01)
		assert_float(float(proj.ExplosionKnockback)).is_equal_approx(float(row["ekb"]), 0.01)
		assert_float(float(proj.ExplosionRadius)).is_equal_approx(
			float(row["width"]) * 0.5 * 0.03125, 0.001)
		assert_int(int(proj.TileBreakRadius)).is_equal(int(row["tile"]))
		assert_int(int(proj.ExtraUpdates)).is_equal(0)
		assert_int(int(proj.TimeLeftUpdates)).is_equal(3600)
		assert_float(float(proj.LifeSeconds)).is_equal_approx(60.0, 0.05)
		assert_float(float(proj.HomingSpeedPxPerTick)).is_equal_approx(16.0, 0.001)
		assert_float(float(proj.HomingSearchRangePx)).is_equal_approx(600.0, 0.001)
		assert_int(int(proj.PierceRemaining)).is_equal(-1)
		assert_float(proj.Velocity.dot(forward)).is_equal_approx(15.0 * 1.875, 0.05)
	# No ammo -> no projectile, cooldown still applied.
	await _clear_combat()
	await _use_weapon(player, "SnowmanCannon")
	player.UseSelectedItem()
	assert_int(_festive_projectiles("SnowmanCannon").size()).is_equal(0)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(15.0 / 60.0, 0.006)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_snowman_cannon_homing_direct_splash_and_cluster() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	# Homing: AI_016_Bombs snowman ai[0] double increment activates search on update 16.
	var homing_dummy = _spawn_dummy(world, cam.global_position + forward * 15.0 + right * 4.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _clear_combat()
	await _use_weapon(player, "SnowmanCannon", "RocketI", 5)
	player.UseSelectedItem()
	var snowmen := _festive_projectiles("SnowmanCannon", 338)
	assert_int(snowmen.size()).is_equal(1)
	if snowmen.size() == 1:
		var rocket = snowmen[0]
		var initial_speed := float(rocket.Velocity.length())
		assert_float(initial_speed).is_equal_approx(28.125, 0.05)
		assert_float(rocket.Velocity.dot(right)).is_equal_approx(0.0, 0.05)
		var homed := false
		for _i in range(40):
			await get_tree().physics_frame
			if not is_instance_valid(rocket) or bool(rocket.HasExploded):
				break
			if bool(rocket.HasHomingTarget) and float(rocket.HomingTargetId) == float(homing_dummy.get_instance_id()) \
					and float(rocket.Velocity.dot(right)) > 0.2:
				homed = true
				break
		assert_bool(homed).override_failure_message(
			"Snowman rocket 338 should lock onto the nearest enemy after ai[0] > 30 and steer toward it").is_true()
		if is_instance_valid(rocket):
			assert_float(rocket.Ai0).override_failure_message(
				"Snowman rocket ai[0] advances twice per update").is_greater(20.0)
	if homing_dummy != null and is_instance_valid(homing_dummy):
		homing_dummy.queue_free()
	# Direct hit + splash explosion AoE (128x128, kb 8).
	await _clear_combat()
	var cam_pos := cam.global_position
	var primary = _spawn_dummy(world, cam_pos + forward * 4.0 - Vector3.UP * 0.7)
	var secondary = _spawn_dummy(world, cam_pos + forward * 4.0 + right * 1.4 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var primary_hp := int(primary.Health.CurrentHealth)
	var secondary_hp := int(secondary.Health.CurrentHealth)
	await _use_weapon(player, "SnowmanCannon", "RocketI", 5)
	player.UseSelectedItem()
	var hit_rockets := _festive_projectiles("SnowmanCannon", 338)
	assert_int(hit_rockets.size()).is_equal(1)
	if hit_rockets.size() == 1:
		var rocket = hit_rockets[0]
		rocket.Crit = false
		rocket.CritChance = 0
		rocket.ApplyDamageVariance = false
		var exploded := false
		for _i in range(90):
			await get_tree().physics_frame
			if is_instance_valid(rocket) and bool(rocket.HasExploded):
				exploded = true
				break
		assert_bool(exploded).is_true()
		if is_instance_valid(rocket):
			assert_int(int(rocket.DirectHitCount)).is_equal(1)
			assert_int(int(rocket.ExplosionHitCount)).is_equal(1)
		assert_int(primary_hp - int(primary.Health.CurrentHealth)).is_equal(107)
		assert_int(secondary_hp - int(secondary.Health.CurrentHealth)).is_equal(107)
	if primary != null and is_instance_valid(primary):
		primary.queue_free()
	if secondary != null and is_instance_valid(secondary):
		secondary.queue_free()
	# ClusterRocketI -> 6 fragments 862; ClusterRocketII -> 6 fragments 863 (tile break radius 3).
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	await _use_weapon(player, "SnowmanCannon", "ClusterRocketI", 5)
	player.UseSelectedItem()
	var parents := _festive_projectiles("SnowmanCannon", 803)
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
		var children := _festive_projectiles("SnowmanCannon", 862)
		assert_int(children.size()).override_failure_message(
			"Snowman Cluster Rocket I should spawn 6 fragments 862").is_equal(6)
		for child in children:
			assert_int(int(child.Damage)).is_equal(58)
			assert_str(str(child.SpriteName)).is_equal("Projectile_862")
			assert_float(float(child.ExplosionWidthPx)).is_equal_approx(48.0, 0.01)
			assert_float(float(child.ExplosionKnockback)).is_equal_approx(8.0, 0.01)
			assert_int(int(child.TileBreakRadius)).is_equal(0)
			assert_int(int(child.SpriteFrames)).is_equal(4)
			assert_int(int(child.RemainingUpdates)).is_between(10, 60)
	await _clear_combat()
	await _use_weapon(player, "SnowmanCannon", "ClusterRocketII", 5)
	player.UseSelectedItem()
	var parents2 := _festive_projectiles("SnowmanCannon", 804)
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
		var children2 := _festive_projectiles("SnowmanCannon", 863)
		assert_int(children2.size()).override_failure_message(
			"Snowman Cluster Rocket II should spawn 6 fragments 863").is_equal(6)
		for child in children2:
			assert_int(int(child.Damage)).is_equal(58)
			assert_str(str(child.SpriteName)).is_equal("Projectile_863")
			assert_int(int(child.TileBreakRadius)).is_equal(3)
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_celebration_mk2_held_cadence_and_ammo_mapping() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	# First use spawns held Projectile 714, then the held projectile fires on its next update.
	player.CelebrationForcedModeForTest = 0
	await _use_weapon(player, "Celeb2", "RocketI", 10)
	player.UseSelectedItem()
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(6.0 / 60.0, 0.006)
	var held_list := _held_nodes()
	assert_int(held_list.size()).override_failure_message(
		"Celebration Mk2 should spawn held Projectile 714").is_equal(1)
	var rockets: Array = []
	for _i in range(8):
		await get_tree().physics_frame
		rockets = _celebration_rockets(true)
		if rockets.size() > 0:
			break
	assert_int(rockets.size()).override_failure_message(
		"Celebration Mk2 held projectile should fire one rocket volley").is_equal(1)
	assert_int(int(player.CountInventoryItem("RocketI"))).is_between(9, 10)
	if rockets.size() == 1:
		var rocket = rockets[0]
		assert_int(int(rocket.ProjectileId)).is_equal(715)
		assert_int(int(rocket.Mode)).is_equal(0)
		assert_str(str(rocket.SpriteName)).is_equal("Projectile_715")
		assert_int(int(rocket.ExtraUpdates)).is_equal(2)
		assert_int(int(rocket.TimeLeftUpdates)).is_equal(1080)
		assert_float(float(rocket.LifeSeconds)).is_equal_approx(6.0, 0.05)
		assert_int(int(rocket.Damage)).is_equal(90)
		assert_float(float(rocket.Knockback)).is_equal_approx(14.0, 0.02)
		assert_float(float(rocket.ExplosionWidthPx)).is_equal_approx(128.0, 0.01)
		assert_float(float(rocket.ExplosionRadius)).is_equal_approx(2.0, 0.001)
		assert_float(float(rocket.ExplosionKnockback)).is_equal_approx(14.0, 0.02)
		assert_int(int(rocket.TileBreakRadius)).is_equal(0)
		assert_float(rocket.Velocity.length()).is_equal_approx(45.0, 0.05)
		assert_float(rocket.Velocity.dot(forward)).is_greater(40.0)
	if held_list.size() == 1 and is_instance_valid(held_list[0]):
		assert_int(int(held_list[0].VolleysFired)).is_equal(1)
	# A single tap expires after the 8-tick lease without a second volley.
	var volleys_after_tap := int(player.CelebrationVolleysFired)
	for _i in range(10):
		await get_tree().physics_frame
	assert_int(int(player.CelebrationVolleysFired)).is_equal(volleys_after_tap)
	assert_int(volleys_after_tap).is_equal(1)
	assert_int(_held_nodes().size()).is_equal(0)
	# Holding refreshes the same held projectile and fires multiple volleys.
	await _clear_combat()
	var volleys_before_hold := int(player.CelebrationVolleysFired)
	player.CelebrationForcedModeForTest = 2
	await _use_weapon(player, "Celeb2", "RocketI", 30)
	var held_node = null
	for _i in range(24):
		if _i % 6 == 0:
			player.ResetUseCooldownForTest()
			player.UseSelectedItem()
		await get_tree().physics_frame
		var held_now := _held_nodes()
		assert_int(held_now.size()).is_less_equal(1)
		if held_now.size() == 1:
			if held_node == null:
				held_node = held_now[0]
			else:
				assert_object(held_now[0]).is_same(held_node)
	assert_int(int(player.CelebrationVolleysFired) - volleys_before_hold).is_greater_equal(2)
	# All 12 rocket ammo mappings to 715-718.
	for row in CELEBRATION_AMMO_ROWS:
		await _clear_combat()
		var ammo_id := str(row["id"])
		var rockets_for_ammo := await _spawn_celebration_volley(player, 0, ammo_id, 10)
		assert_int(rockets_for_ammo.size()).override_failure_message(
			"Celebration Mk2 + %s should fire one RocketI-mode rocket" % ammo_id).is_equal(1)
		if rockets_for_ammo.size() != 1:
			continue
		var rocket = rockets_for_ammo[0]
		assert_int(int(rocket.ProjectileId)).override_failure_message(
			"Celebration Mk2 + %s projectile" % ammo_id).is_equal(int(row["proj"]))
		assert_int(int(rocket.Damage)).is_equal(50 + int(row["dmg"]))
		assert_float(float(rocket.Knockback)).is_equal_approx(10.0 + float(row["kb"]), 0.02)
		assert_float(float(rocket.ExplosionWidthPx)).is_equal_approx(float(row["width"]), 0.01)
		assert_int(int(rocket.TileBreakRadius)).is_equal(int(row["tile"]))
		var remaining := int(player.CountInventoryItem(ammo_id))
		assert_int(remaining).is_between(9, 10)
	# No ammo -> no held projectile and no rockets.
	await _clear_combat()
	await _use_weapon(player, "Celeb2")
	player.UseSelectedItem()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(_held_nodes().size()).is_equal(0)
	assert_int(_celebration_rockets(false).size()).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_celebration_mk2_firework_modes_and_aoe() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	# Modes 0/1/2/3/6 fire one rocket; mode 4 fires two (second ai[1]=1);
	# mode 5 fires three fan rockets.
	for mode in [0, 1, 2, 3, 6]:
		var rockets := await _spawn_celebration_volley(player, mode)
		assert_int(rockets.size()).override_failure_message(
			"Mode %d should fire one rocket" % mode).is_equal(1)
		if rockets.size() == 1:
			assert_int(int(rockets[0].Mode)).is_equal(mode)
			assert_int(int(rockets[0].ProjectileId)).is_equal(715)
	var mode4_rockets := await _spawn_celebration_volley(player, 4)
	assert_int(mode4_rockets.size()).override_failure_message(
		"Mode 4 should fire two rockets (second with ai[1]=1)").is_equal(2)
	if mode4_rockets.size() == 2:
		assert_int(int(mode4_rockets[0].Mode)).is_equal(4)
		assert_int(int(mode4_rockets[1].Mode)).is_equal(4)
		var phases: Array = [float(mode4_rockets[0].ExtraRocketPhase), float(mode4_rockets[1].ExtraRocketPhase)]
		phases.sort()
		assert_array(phases).contains_exactly([0.0, 1.0])
		for _i in range(3):
			await get_tree().physics_frame
		assert_float(float(mode4_rockets[0].VisualScale)).is_equal_approx(2.0, 0.01)
		assert_float(mode4_rockets[0].global_position.distance_to(mode4_rockets[1].global_position)).is_greater(0.05)
	var mode5_rockets := await _spawn_celebration_volley(player, 5)
	assert_int(mode5_rockets.size()).override_failure_message(
		"Mode 5 should fire three fan rockets").is_equal(3)
	if mode5_rockets.size() == 3:
		assert_float(mode5_rockets[0].Velocity.distance_to(mode5_rockets[1].Velocity)).is_greater(0.1)
		assert_float(mode5_rockets[1].Velocity.distance_to(mode5_rockets[2].Velocity)).is_greater(0.1)
		for rocket in mode5_rockets:
			assert_int(int(rocket.Mode)).is_equal(5)
			assert_float(rocket.Velocity.length()).is_equal_approx(45.0, 0.05)
	# Mode 1: localAI==10 jumps up 10 px/update and grows scale.
	var mode1_rockets := await _spawn_celebration_volley(player, 1)
	assert_int(mode1_rockets.size()).is_equal(1)
	if mode1_rockets.size() == 1:
		var rocket = mode1_rockets[0]
		rocket.Crit = false
		rocket.CritChance = 0
		rocket.ApplyDamageVariance = false
		for _i in range(4):
			await get_tree().physics_frame
		if is_instance_valid(rocket) and not bool(rocket.HasExploded):
			assert_float(float(rocket.LocalAI0)).is_greater_equal(10.0)
			assert_float(float(rocket.VisualScale)).is_greater(1.0)
			assert_float(float(rocket.Velocity.y)).is_greater(20.0)
	# Mode 0: after 20 updates gravity +0.12 and penetrate=-1; bursts every 20 updates.
	var mode0_rockets := await _spawn_celebration_volley(player, 0)
	assert_int(mode0_rockets.size()).is_equal(1)
	if mode0_rockets.size() == 1:
		var rocket = mode0_rockets[0]
		rocket.Crit = false
		rocket.CritChance = 0
		rocket.ApplyDamageVariance = false
		for _i in range(16):
			await get_tree().physics_frame
			if not is_instance_valid(rocket) or bool(rocket.HasExploded):
				break
		if is_instance_valid(rocket) and not bool(rocket.HasExploded):
			assert_bool(bool(rocket.InfinitePierce)).is_true()
			assert_int(int(rocket.ExplosionBurstCount)).is_greater_equal(1)
			assert_float(float(rocket.Velocity.y)).is_less(-0.5)
	# Modes 2/5/6 gravity delays: 60/40/30 updates with 0.15/0.08/0.10 px/update^2.
	# Mode 5 is the 3-rocket fan; its fan projectiles each gain gravity after 40 updates.
	for entry in [[2, 22, 1], [5, 15, 3], [6, 12, 1]]:
		var mode := int(entry[0])
		var wait_frames := int(entry[1])
		var expected_count := int(entry[2])
		var rockets := await _spawn_celebration_volley(player, mode)
		assert_int(rockets.size()).is_equal(expected_count)
		if rockets.size() == expected_count and rockets.size() > 0:
			var rocket = rockets[0]
			for _i in range(wait_frames):
				await get_tree().physics_frame
				if not is_instance_valid(rocket) or bool(rocket.HasExploded):
					break
			if is_instance_valid(rocket) and not bool(rocket.HasExploded):
				assert_float(float(rocket.Velocity.y)).override_failure_message(
					"Celebration mode %d should gain gravity after its delay" % mode).is_less(-0.5)
	# Mode 3: speed 9 px/update, locks nearest enemy at localAI>=20 and steers at 1/8 blend.
	await _clear_combat()
	var homing_dummy = _spawn_dummy(world, cam.global_position + forward * 15.0 + right * 4.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var mode3_rockets := await _spawn_celebration_volley(player, 3)
	assert_int(mode3_rockets.size()).is_equal(1)
	if mode3_rockets.size() == 1:
		var rocket = mode3_rockets[0]
		assert_float(rocket.Velocity.length()).is_equal_approx(9.0 * 5.625, 0.05)
		var homed := false
		for _i in range(40):
			await get_tree().physics_frame
			if not is_instance_valid(rocket) or bool(rocket.HasExploded):
				break
			if bool(rocket.HasCelebrationHomingTarget) and \
					float(rocket.CelebrationHomingTargetId) == float(homing_dummy.get_instance_id()) and \
					float(rocket.Velocity.dot(right)) > 0.2:
				homed = true
				break
		assert_bool(homed).override_failure_message(
			"Celebration mode 3 rocket should lock and home toward the nearest enemy").is_true()
	if homing_dummy != null and is_instance_valid(homing_dummy):
		homing_dummy.queue_free()
	# Explosion AoE: direct 90 to primary, 90 splash to nearby secondary (128px rocket 715).
	await _clear_combat()
	var cam_pos := cam.global_position
	var primary = _spawn_dummy(world, cam_pos + forward * 4.5 - Vector3.UP * 0.7)
	var secondary = _spawn_dummy(world, cam_pos + forward * 4.5 + right * 0.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var primary_hp := int(primary.Health.CurrentHealth)
	var secondary_hp := int(secondary.Health.CurrentHealth)
	var aoe_rockets := await _spawn_celebration_volley(player, 0)
	assert_int(aoe_rockets.size()).is_equal(1)
	if aoe_rockets.size() == 1:
		var rocket = aoe_rockets[0]
		rocket.Crit = false
		rocket.CritChance = 0
		rocket.ApplyDamageVariance = false
		var exploded := false
		for _i in range(90):
			await get_tree().physics_frame
			if is_instance_valid(rocket) and bool(rocket.HasExploded):
				exploded = true
				break
		assert_bool(exploded).override_failure_message("Celebration rocket 715 should explode").is_true()
		assert_int(primary_hp - int(primary.Health.CurrentHealth)).is_equal(90)
		assert_int(secondary_hp - int(secondary.Health.CurrentHealth)).is_equal(90)
	if primary != null and is_instance_valid(primary):
		primary.queue_free()
	if secondary != null and is_instance_valid(secondary):
		secondary.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
