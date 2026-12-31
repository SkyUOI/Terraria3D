class_name TestSandgunConfettiWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Sandgun (266) + Sand/Ebonsand/Pearlsand/Crimsand -> 42/65/68/354;
# Confetti Gun (1000, consumable) -> Projectile 178 (2-update invisible marker, 85 dust + 40 gore).

const SAND_AMMO_ROWS = [
	{"id": "SandBlock", "proj": 42, "damage": 30, "block": "Sand", "pierce": 1},
	{"id": "EbonsandBlock", "proj": 65, "damage": 34, "block": "EbonsandBlock", "pierce": -1},
	{"id": "PearlsandBlock", "proj": 68, "damage": 34, "block": "Pearlsand", "pierce": -1},
	{"id": "CrimsandBlock", "proj": 354, "damage": 34, "block": "CrimsandBlock", "pierce": -1},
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
	var cam: Camera3D = get_tree().root.get_camera_3d()
	cam.rotation = Vector3.ZERO
	await get_tree().process_frame
	player.velocity = Vector3.ZERO
	return cam

func _clear_combat() -> void:
	for group_name in ["sandgun_projectile", "confetti_gun_projectile", "ranged_projectile",
			"confetti_dust", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _use_weapon(player: CharacterBody3D, item_id: String, ammo_id: String = "", ammo_count: int = 10) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem(item_id, 1)
	if ammo_id != "":
		player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO

func _sandgun_projectiles(projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("sandgun_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _confetti_projectiles() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("confetti_gun_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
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

func _build_sand_target(world: Node, cam: Camera3D) -> Dictionary:
	var tool = world.Terrain.get_voxel_tool()
	var cam_local: Vector3 = world.Terrain.to_local(cam.global_position)
	var cx := floori(cam_local.x)
	var cy := floori(cam_local.y)
	var cz := floori(cam_local.z)
	var wall_z := cz - 10
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(cx - 1, cx + 2):
		for y in range(cy - 1, cy + 3):
			for z in range(wall_z - 1, cz + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)
	# Support floor under the target cell and wall.
	for x in range(cx - 1, cx + 2):
		for z in range(wall_z - 1, cz + 1):
			tool.set_voxel(Vector3i(x, cy - 1, z), stone)
	# Wall to stop the sand projectile.
	for x in range(cx - 1, cx + 2):
		for y in range(cy, cy + 3):
			tool.set_voxel(Vector3i(x, y, wall_z), stone)
	await get_tree().physics_frame
	await get_tree().physics_frame
	return {
		"cx": cx, "cy": cy, "cz": cz, "wall_z": wall_z,
		"target": Vector3i(cx, cy, wall_z + 1),
		"tool": tool,
	}

func test_sandgun_confetti_sprites_exist() -> void:
	for sprite_id in [42, 65, 68, 354, 178]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied sprite Projectile_%d.png" % sprite_id).is_true()

func test_sandgun_ammo_catalog_stats_and_gravity_delay() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	assert_float(forward.dot(Vector3.FORWARD)).override_failure_message(
		"Stage camera should aim horizontally").is_greater(0.99)
	for row in SAND_AMMO_ROWS:
		await _clear_combat()
		var ammo_id := str(row["id"])
		var pid := int(row["proj"])
		await _use_weapon(player, "Sandgun", ammo_id, 5)
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(ammo_id))).override_failure_message(
			"Sandgun should consume one " + ammo_id).is_equal(4)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"Sandgun use cooldown").is_equal_approx(16.0 / 60.0, 0.006)
		var spawned := _sandgun_projectiles(pid)
		assert_int(spawned.size()).override_failure_message(
			"Sandgun + %s should spawn Projectile %d" % [ammo_id, pid]).is_equal(1)
		if spawned.size() != 1:
			continue
		var proj = spawned[0]
		assert_str(str(proj.SpriteName)).is_equal("Projectile_%d" % pid)
		assert_int(int(proj.Damage)).is_equal(int(row["damage"]))
		assert_float(float(proj.Knockback)).is_equal_approx(5.0, 0.02)
		assert_int(int(proj.ExtraUpdates)).is_equal(1)
		assert_int(int(proj.TimeLeftUpdates)).is_equal(3600)
		assert_float(float(proj.LifeSeconds)).is_equal_approx(30.0, 0.05)
		assert_int(int(proj.PierceRemaining)).is_equal(int(row["pierce"]))
		assert_int(int(proj.GravityDelayUpdates)).is_equal(60)
		assert_float(float(proj.GravityPxPerUpdateSquared)).is_equal_approx(0.2, 0.001)
		assert_float(proj.Velocity.dot(forward)).is_equal_approx(45.0, 0.05)
	# No sand ammo -> no projectile, cooldown still consumed.
	await _clear_combat()
	await _use_weapon(player, "Sandgun")
	player.UseSelectedItem()
	assert_int(_sandgun_projectiles().size()).is_equal(0)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(16.0 / 60.0, 0.006)
	# AI_010: no gravity for 60 updates, then +0.2 px/update^2 (2 updates per tick).
	await _clear_combat()
	await _use_weapon(player, "Sandgun", "SandBlock", 5)
	player.UseSelectedItem()
	var flying := _sandgun_projectiles(42)
	assert_int(flying.size()).is_equal(1)
	if flying.size() == 1:
		var proj = flying[0]
		for _i in range(28):
			await get_tree().physics_frame
		if is_instance_valid(proj) and not bool(proj.Finished):
			assert_float(float(proj.Velocity.y)).override_failure_message(
				"Sandgun projectile must not fall before 60 updates").is_equal_approx(0.0, 0.05)
		for _i in range(4):
			await get_tree().physics_frame
		if is_instance_valid(proj) and not bool(proj.Finished):
			assert_float(float(proj.Velocity.y)).override_failure_message(
				"Sandgun projectile should gain downward velocity after 60 updates").is_less(-0.3)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_sandgun_places_all_sand_tile_variants_and_requires_support() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	assert_float(forward.dot(Vector3.FORWARD)).is_greater(0.99)
	await _clear_combat()
	var layout := await _build_sand_target(world, cam)
	var target: Vector3i = layout["target"]
	var tool = layout["tool"]
	for row in SAND_AMMO_ROWS:
		await _clear_combat()
		tool.set_voxel(target, 0)
		await get_tree().physics_frame
		await get_tree().physics_frame
		var before_placed := int(player.SandgunSandBlocksPlaced)
		await _use_weapon(player, "Sandgun", str(row["id"]), 3)
		player.UseSelectedItem()
		var spawned := _sandgun_projectiles(int(row["proj"]))
		assert_int(spawned.size()).is_equal(1)
		var finished := false
		for _i in range(80):
			await get_tree().physics_frame
			if spawned.size() == 1 and is_instance_valid(spawned[0]) and bool(spawned[0].Finished):
				finished = true
				break
		assert_bool(finished).override_failure_message(
			"Sandgun projectile %d should impact the wall" % int(row["proj"])).is_true()
		assert_int(int(player.SandgunSandBlocksPlaced) - before_placed).override_failure_message(
			"Sandgun %s should place one tile" % str(row["id"])).is_equal(1)
		assert_str(str(world.GetVoxelBlockId(target))).override_failure_message(
			"Sandgun %s should place %s" % [str(row["id"]), str(row["block"])]).is_equal(str(row["block"]))
		if spawned.size() == 1 and is_instance_valid(spawned[0]):
			assert_int(int(spawned[0].PlacedBlockCount)).is_equal(1)
			assert_bool(spawned[0].PlacedBlockCell == target).is_true()
	# Unsupported air cell (remove support below target) must not place or drop.
	await _clear_combat()
	tool.set_voxel(target, 0)
	tool.set_voxel(target + Vector3i.DOWN, 0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var placed_before := int(player.SandgunSandBlocksPlaced)
	await _use_weapon(player, "Sandgun", "SandBlock", 3)
	player.UseSelectedItem()
	var unsupported := _sandgun_projectiles(42)
	assert_int(unsupported.size()).is_equal(1)
	for _i in range(80):
		await get_tree().physics_frame
		if unsupported.size() == 1 and is_instance_valid(unsupported[0]) and bool(unsupported[0].Finished):
			break
	assert_int(int(player.SandgunSandBlocksPlaced)).is_equal(placed_before)
	assert_int(int(tool.get_voxel(target))).is_equal(0)
	if unsupported.size() == 1 and is_instance_valid(unsupported[0]):
		assert_int(int(unsupported[0].PlacedBlockCount)).is_equal(0)
	# Occupied target cell also rejects placement (and front air cell has no support).
	tool.set_voxel(target, int(world.GetBlockModel("Stone")))
	tool.set_voxel(target + Vector3i.DOWN, int(world.GetBlockModel("Stone")))
	tool.set_voxel(target + Vector3i(0, 0, 1), 0)
	tool.set_voxel(target + Vector3i(0, -1, 1), 0)
	await get_tree().physics_frame
	var placed_before_occupied := int(player.SandgunSandBlocksPlaced)
	await _use_weapon(player, "Sandgun", "SandBlock", 3)
	player.UseSelectedItem()
	var occupied := _sandgun_projectiles(42)
	for _i in range(80):
		await get_tree().physics_frame
		if occupied.size() == 1 and is_instance_valid(occupied[0]) and bool(occupied[0].Finished):
			break
	assert_int(int(player.SandgunSandBlocksPlaced)).is_equal(placed_before_occupied)
	assert_str(str(world.GetVoxelBlockId(target))).is_equal("Stone")
	assert_int(int(tool.get_voxel(target + Vector3i(0, 0, 1)))).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_sandgun_enemy_damage_and_pierce_behavior() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var cam_pos := cam.global_position
	# Projectile 42 penetrate 1 dies on hit (30 damage).
	await _clear_combat()
	var dummy_a = _spawn_dummy(world, cam_pos + forward * 4.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_a := int(dummy_a.Health.CurrentHealth)
	await _use_weapon(player, "Sandgun", "SandBlock", 5)
	player.UseSelectedItem()
	var shots_a := _sandgun_projectiles(42)
	assert_int(shots_a.size()).is_equal(1)
	if shots_a.size() == 1:
		shots_a[0].Crit = false
		shots_a[0].CritChance = 0
		shots_a[0].ApplyDamageVariance = false
	var ended_a := false
	for _i in range(60):
		await get_tree().physics_frame
		if shots_a.size() == 1 and is_instance_valid(shots_a[0]) and bool(shots_a[0].Finished):
			ended_a = true
			break
		if int(dummy_a.Health.CurrentHealth) < hp_a and shots_a.size() == 1:
			shots_a[0].Crit = false
			shots_a[0].CritChance = 0
			shots_a[0].ApplyDamageVariance = false
	assert_bool(ended_a).override_failure_message(
		"SandBlock projectile 42 should die on hitting an enemy").is_true()
	assert_int(hp_a - int(dummy_a.Health.CurrentHealth)).is_equal(30)
	if dummy_a != null and is_instance_valid(dummy_a):
		dummy_a.queue_free()
	# Ebonsand projectile 65 penetrate -1 deals 34 and continues flying.
	await _clear_combat()
	var dummy_b = _spawn_dummy(world, cam_pos + forward * 4.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_b := int(dummy_b.Health.CurrentHealth)
	await _use_weapon(player, "Sandgun", "EbonsandBlock", 5)
	player.UseSelectedItem()
	var shots_b := _sandgun_projectiles(65)
	assert_int(shots_b.size()).is_equal(1)
	if shots_b.size() == 1:
		shots_b[0].Crit = false
		shots_b[0].CritChance = 0
		shots_b[0].ApplyDamageVariance = false
	var pierced := false
	for _i in range(30):
		await get_tree().physics_frame
		if hp_b - int(dummy_b.Health.CurrentHealth) >= 34:
			pierced = true
			break
	assert_bool(pierced).override_failure_message(
		"EbonsandBlock projectile 65 should damage an enemy for 34").is_true()
	if shots_b.size() == 1 and is_instance_valid(shots_b[0]):
		assert_int(int(shots_b[0].DirectHitCount)).is_equal(1)
		assert_bool(bool(shots_b[0].Finished)).override_failure_message(
			"EbonsandBlock projectile 65 has penetrate -1 and must not die on enemy hit").is_false()
		assert_int(int(shots_b[0].PierceRemaining)).is_equal(-1)
	if dummy_b != null and is_instance_valid(dummy_b):
		dummy_b.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_confetti_gun_consumes_item_and_bursts_confetti() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	assert_float(forward.dot(Vector3.FORWARD)).is_greater(0.99)
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("ConfettiGun", 2)
	assert_int(int(player.CountInventoryItem("ConfettiGun"))).is_equal(2)
	assert_bool(player.SelectItemById("ConfettiGun")).is_true()
	player.ResetUseCooldownForTest()
	var origin := cam.global_position + forward * 0.9
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("ConfettiGun"))).override_failure_message(
		"Confetti Gun is consumable and should be consumed on use").is_equal(1)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(15.0 / 60.0, 0.006)
	assert_int(int(player.ConfettiGunShotsFired)).is_equal(1)
	var confetti := _confetti_projectiles()
	assert_int(confetti.size()).override_failure_message(
		"Confetti Gun should fire Projectile 178").is_equal(1)
	var proj = confetti[0]
	assert_int(int(proj.ProjectileId)).is_equal(178)
	assert_int(int(proj.TimeLeftUpdates)).is_equal(2)
	assert_int(int(proj.ExtraUpdates)).is_equal(0)
	assert_str(str(proj.SpriteName)).is_equal("Projectile_178")
	assert_float(proj.Velocity.dot(forward)).is_equal_approx(18.75, 0.05)
	assert_bool(bool(proj.HasBurst)).is_false()
	var burst := false
	for _i in range(5):
		await get_tree().physics_frame
		if is_instance_valid(proj) and bool(proj.HasBurst):
			burst = true
			break
	assert_bool(burst).override_failure_message(
		"Projectile 178 should burst after timeLeft=2 updates").is_true()
	if is_instance_valid(proj):
		assert_int(int(proj.BurstDustCount)).is_equal(85)
		assert_int(int(proj.BurstGoreCount)).is_equal(40)
		var expected_burst: Vector3 = origin + forward * (18.75 / 60.0)
		assert_float(proj.BurstPosition.distance_to(expected_burst)).override_failure_message(
			"Confetti burst should occur after one 10px/update flight step").is_less(0.05)
		var strip_count := 0
		for child in proj.get_children():
			if is_instance_valid(child) and str(child.name).begins_with("ConfettiStrip_"):
				strip_count += 1
		assert_int(strip_count).is_equal(40)
	var dust_total := 0
	for node in get_tree().get_nodes_in_group("confetti_dust"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			dust_total += int(node.PuffCount)
	assert_int(dust_total).override_failure_message(
		"Projectile 178 death should spawn 85 party dust particles (IDs 139-142)").is_equal(85)
	# Second use consumes the remaining Confetti Gun stack.
	await _clear_combat()
	assert_bool(player.SelectItemById("ConfettiGun")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("ConfettiGun"))).is_equal(0)
	assert_int(int(player.ConfettiGunShotsFired)).is_equal(2)
	player.UseSelectedItem()
	assert_int(int(player.ConfettiGunShotsFired)).is_equal(2)
	await _clear_combat()
	await Helper.dispose_world(self, world)
