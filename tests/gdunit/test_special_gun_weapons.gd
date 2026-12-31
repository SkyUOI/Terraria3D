class_name TestSpecialGunWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 special guns:
# Star Cannon (197) -> Projectile 955, Super Star Cannon (4060) -> 728 (+ slash 729),
# Piranha Gun (1156) -> 190 (max 3, local immunity 14, Hemorrhage),
# Dart Pistol (3007) / Dart Rifle (3008) -> Poison 267 / Crystal 477 / Cursed 478 / Ichor 479
# Nail Gun (3107) -> Nail 514, Stynger (1258) -> 246 + shrapnel 249.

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

func _active_projectiles(item_id: String, projectile_id: int) -> Array:
	var out: Array = []
	for node in _projectiles(item_id, projectile_id):
		if not bool(node.Finished):
			out.append(node)
	return out

func _piranhas() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("piranha_projectile"):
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
	wall.name = "SpecialGunTestWall"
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

func _dummy_pos(cam: Camera3D, forward: Vector3, distance: float, right: Vector3 = Vector3.ZERO, lateral: float = 0.0) -> Vector3:
	return cam.global_position + forward * distance + right * lateral - Vector3.UP * 0.7

func test_special_gun_sprites_exist() -> void:
	for sprite_id in [955, 728, 729, 190, 267, 477, 478, 479, 480, 514, 246, 249]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied special gun sprite Projectile_%d.png" % sprite_id).is_true()

func test_special_gun_use_selected_item_dispatch_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	# [item, ammo, proj id, damage incl ammo, knockback incl ammo, use ticks, forward speed world,
	#  sprite, pierce, extra updates, life seconds, gravity delay, gravity px/update^2]
	var cases := [
		["StarCannon", "FallenStar", 955, 55, 3.0, 12, 26.25, "Projectile_955", -1, 0, 60.0, -1, 0.0],
		["SuperStarCannon", "FallenStar", 728, 60, 5.0, 18, 37.5, "Projectile_728", -1, 0, 60.0, -1, 0.0],
		["DartPistol", "PoisonDart", 267, 38, 5.5, 22, 28.125, "Projectile_267", 1, 0, 60.0, 20, 0.075],
		["DartPistol", "CrystalDart", 477, 42, 7.0, 22, 52.5, "Projectile_477", 5, 1, 30.0, -1, 0.0],
		["DartPistol", "CursedDart", 478, 37, 5.7, 22, 30.0, "Projectile_478", 3, 0, 5.0, 20, 0.075],
		["DartPistol", "IchorDart", 479, 38, 6.0, 22, 30.0, "Projectile_479", 1, 0, 60.0, 20, 0.075],
		["DartRifle", "PoisonDart", 267, 62, 7.5, 38, 30.9375, "Projectile_267", 1, 0, 60.0, 20, 0.075],
		["NailGun", "Nail", 514, 115, 3.0, 15, 30.0, "Projectile_514", 3, 0, 60.0, -1, 0.0],
		["Stynger", "StyngerBolt", 246, 62, 6.0, 22, 41.25, "Projectile_246", 1, 1, 30.0, 60, 0.15],
	]
	for c in cases:
		await _clear_combat()
		var item_id := str(c[0])
		var ammo_id := str(c[1])
		await _use_weapon(player, item_id, ammo_id, 50)
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should not be consumed" % item_id).is_equal(1)
		assert_int(int(player.CountInventoryItem(ammo_id))).override_failure_message(
			"%s + %s should consume one ammo" % [item_id, ammo_id]).is_equal(49)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown" % item_id).is_equal_approx(float(c[5]) / 60.0, 0.006)
		var spawned := _projectiles(item_id, int(c[2]))
		assert_int(spawned.size()).override_failure_message(
			"%s + %s should spawn one projectile" % [item_id, ammo_id]).is_equal(1)
		if spawned.size() != 1:
			continue
		var proj = spawned[0]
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
		assert_float(float(proj.Velocity.dot(forward))).override_failure_message(
			"%s forward speed expected %.4f, got %.4f" % [
				item_id, float(c[6]), float(proj.Velocity.dot(forward))]).is_equal_approx(
					float(c[6]), 0.05)
	# No ammo: no projectile and cooldown still consumed.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("StarCannon", 1)
	assert_bool(player.SelectItemById("StarCannon")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_projectiles("StarCannon", 955).size()).override_failure_message(
		"Star Cannon must not fire without Fallen Star").is_equal(0)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(12.0 / 60.0, 0.006)
	# Ammo slots take priority over main inventory dart ammo.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("DartPistol", 1)
	player.GiveItem("PoisonDart", 5)
	player.SetAmmoSlotForTest(0, "CrystalDart", 5, 0)
	assert_bool(player.SelectItemById("DartPistol")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_projectiles("DartPistol", 477).size()).override_failure_message(
		"Dart Pistol should use Crystal Dart from the ammo slot").is_equal(1)
	assert_int(int(player.GetSpecialRangedAmmoSlotAmountForTest(0))).is_equal(4)
	assert_int(int(player.CountInventoryItem("PoisonDart"))).is_equal(5)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_star_and_super_star_cannons_pierce_and_super_star_spawns_slash() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	var star_dummies: Array = []
	var star_hp: Array = []
	for i in range(3):
		var dummy = _spawn_dummy(world, _dummy_pos(cam, forward, 3.0 + i * 1.5))
		star_dummies.append(dummy)
		star_hp.append(int(dummy.Health.CurrentHealth))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_weapon(player, "StarCannon", "FallenStar", 10)
	player.UseSelectedItem()
	var stars := _projectiles("StarCannon", 955)
	assert_int(stars.size()).is_equal(1)
	var star_all_hit := false
	for _i in range(90):
		await get_tree().physics_frame
		var all_hit := true
		for i in range(star_dummies.size()):
			if int(star_dummies[i].Health.CurrentHealth) >= int(star_hp[i]):
				all_hit = false
				break
		if all_hit:
			star_all_hit = true
			break
	assert_bool(star_all_hit).override_failure_message(
		"Star Cannon projectile 955 penetrate -1 should hit all three lined-up dummies").is_true()
	if stars.size() == 1 and is_instance_valid(stars[0]):
		assert_int(int(stars[0].PierceRemaining)).is_equal(-1)
		assert_int(int(stars[0].HitCount)).is_greater_equal(3)
	for dummy in star_dummies:
		if dummy != null and is_instance_valid(dummy):
			dummy.queue_free()
	await _clear_combat()

	var super_dummies: Array = []
	var super_hp: Array = []
	for i in range(2):
		var dummy = _spawn_dummy(world, _dummy_pos(cam, forward, 3.0 + i * 1.5))
		super_dummies.append(dummy)
		super_hp.append(int(dummy.Health.CurrentHealth))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_weapon(player, "SuperStarCannon", "FallenStar", 10)
	player.UseSelectedItem()
	var supers := _projectiles("SuperStarCannon", 728)
	assert_int(supers.size()).is_equal(1)
	var main_proj = supers[0] if supers.size() == 1 else null
	var slash_proj = null
	var slash_seen := false
	var super_all_hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if main_proj != null and is_instance_valid(main_proj):
			if int(main_proj.SpawnedSlashCount) >= 1 and not slash_seen:
				var slashes := _projectiles("SuperStarCannon", 729)
				if slashes.size() >= 1:
					slash_proj = slashes[0]
					slash_seen = true
			var all_hit := true
			for i in range(super_dummies.size()):
				if int(super_dummies[i].Health.CurrentHealth) >= int(super_hp[i]):
					all_hit = false
					break
			if all_hit and slash_seen:
				super_all_hit = true
				break
	assert_bool(super_all_hit).override_failure_message(
		"Super Star Cannon should pierce both dummies and spawn Projectile 729 slash").is_true()
	if main_proj != null and is_instance_valid(main_proj):
		assert_int(int(main_proj.PierceRemaining)).is_equal(-1)
		assert_int(int(main_proj.SpawnedSlashCount)).is_greater_equal(1)
	if slash_proj != null and is_instance_valid(slash_proj):
		assert_str(str(slash_proj.SpriteName)).is_equal("Projectile_729")
		assert_int(int(slash_proj.ExtraUpdates)).is_equal(2)
		assert_int(int(slash_proj.TimeLeftUpdates)).is_equal(30)
		assert_bool(bool(slash_proj.TileCollide)).is_false()
		assert_bool(_is_base_or_crit(int(slash_proj.Damage), int(60 * 0.75))).is_true()
		var slash_hit := false
		for _i in range(30):
			await get_tree().physics_frame
			if not is_instance_valid(slash_proj):
				break
			if int(slash_proj.HitCount) >= 1:
				slash_hit = true
				break
		assert_bool(slash_hit).override_failure_message(
			"Super Star Slash should damage an enemy along its short 10-tick path").is_true()
	for dummy in super_dummies:
		if dummy != null and is_instance_valid(dummy):
			dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_piranha_gun_three_cap_latch_hemorrhage_and_return() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	var dummy = _spawn_dummy(world, _dummy_pos(cam, forward, 4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_weapon(player, "PiranhaGun")
	player.UseSelectedItem()
	var piranhas := _piranhas()
	assert_int(piranhas.size()).override_failure_message(
		"Piranha Gun first use should launch 3 Projectile 190 piranhas").is_equal(3)
	assert_int(int(player.PiranhaProjectilesSpawned)).is_equal(3)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(30.0 / 60.0, 0.006)
	for piranha in piranhas:
		assert_int(int(piranha.ProjectileId)).is_equal(190)
		assert_str(str(piranha.SpriteName)).is_equal("Projectile_190")
		assert_int(int(piranha.SpriteFrames)).is_equal(4)
		assert_float(float(piranha.Velocity.dot(forward))).is_equal_approx(26.25, 0.05)
	var latched := false
	var poisoned := false
	for _i in range(120):
		await get_tree().physics_frame
		for piranha in _piranhas():
			if bool(piranha.IsLatched):
				latched = true
				break
		if dummy.HasDebuff("Hemorrhage"):
			poisoned = true
		if latched and poisoned and int(dummy.Health.CurrentHealth) < hp_before:
			break
	assert_bool(latched).override_failure_message(
		"Piranha should home and latch onto the dummy").is_true()
	assert_bool(poisoned).override_failure_message(
		"Piranha hit should apply Hemorrhage").is_true()
	var remaining: float = float(dummy.GetDebuffRemaining("Hemorrhage"))
	assert_float(remaining).override_failure_message(
		"Hemorrhage should last 4-6s, got %.2f" % remaining).is_between(3.5, 6.2)
	# Re-using while 3 piranhas are alive must not spawn a fourth; refresh the channel.
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_piranhas().size()).override_failure_message(
		"Piranha Gun must keep at most 3 active piranhas").is_equal(3)
	assert_int(int(player.PiranhaProjectilesSpawned)).is_equal(3)
	var first_hp := int(dummy.Health.CurrentHealth)
	var multiple_hits := false
	for _i in range(75):
		await get_tree().physics_frame
		if first_hp - int(dummy.Health.CurrentHealth) >= 30:
			multiple_hits = true
			break
	assert_bool(multiple_hits).override_failure_message(
		"Latched piranhas should keep dealing damage on the 14-tick local immunity cadence").is_true()
	var total_hits := 0
	for piranha in _piranhas():
		total_hits += int(piranha.HitCount)
	assert_int(total_hits).is_greater_equal(4)
	# Stop refreshing the channel; piranhas return to the owner and disappear.
	var returned := false
	for _i in range(180):
		await get_tree().physics_frame
		if _piranhas().size() == 0:
			returned = true
			break
	assert_bool(returned).override_failure_message(
		"Releasing the Piranha Gun channel should retract all piranhas").is_true()
	if dummy != null and is_instance_valid(dummy):
		dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_poison_crystal_cursed_and_ichor_dart_effects() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)

	# Poison Dart: Poisoned 30s (or 1/3 chance 60s).
	await _clear_combat()
	var poison_dummy = _spawn_dummy(world, _dummy_pos(cam, forward, 3.5))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_weapon(player, "DartPistol", "PoisonDart", 10)
	player.UseSelectedItem()
	var poison_hit := false
	for _i in range(90):
		await get_tree().physics_frame
		if poison_dummy.HasDebuff("Poisoned"):
			poison_hit = true
			break
	assert_bool(poison_hit).override_failure_message("Poison Dart should apply Poisoned").is_true()
	var poison_remaining: float = float(poison_dummy.GetDebuffRemaining("Poisoned"))
	assert_float(poison_remaining).is_between(29.0, 60.2)
	if poison_dummy != null and is_instance_valid(poison_dummy):
		poison_dummy.queue_free()
	await _clear_combat()

	# Crystal Dart: pierces 5 and retargets to another hostile after a hit.
	var dummy_a = _spawn_dummy(world, _dummy_pos(cam, forward, 3.0))
	var dummy_b = _spawn_dummy(world, _dummy_pos(cam, forward, 5.0, right, 2.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_a := int(dummy_a.Health.CurrentHealth)
	var hp_b := int(dummy_b.Health.CurrentHealth)
	await _use_weapon(player, "DartPistol", "CrystalDart", 10)
	player.UseSelectedItem()
	var crystals := _projectiles("DartPistol", 477)
	assert_int(crystals.size()).is_equal(1)
	var crystal = crystals[0] if crystals.size() == 1 else null
	var crystal_both := false
	var retargeted := false
	for _i in range(120):
		await get_tree().physics_frame
		if crystal != null and is_instance_valid(crystal):
			if int(crystal.RetargetCount) >= 1:
				retargeted = true
		if int(dummy_a.Health.CurrentHealth) < hp_a and int(dummy_b.Health.CurrentHealth) < hp_b:
			crystal_both = true
			if retargeted:
				break
	assert_bool(retargeted).override_failure_message(
		"Crystal Dart should redirect toward another hostile after the first hit").is_true()
	assert_bool(crystal_both).override_failure_message(
		"Crystal Dart should hit both the first and retargeted dummy").is_true()
	if crystal != null and is_instance_valid(crystal):
		assert_int(int(crystal.PierceRemaining)).is_less_equal(3)
	if dummy_a != null and is_instance_valid(dummy_a):
		dummy_a.queue_free()
	if dummy_b != null and is_instance_valid(dummy_b):
		dummy_b.queue_free()
	await _clear_combat()

	# Cursed Dart: CursedInferno 3-6s, periodic stationary 480 flames.
	var cursed_dummy = _spawn_dummy(world, _dummy_pos(cam, forward, 8.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_weapon(player, "DartPistol", "CursedDart", 10)
	player.UseSelectedItem()
	var cursed_projs := _projectiles("DartPistol", 478)
	assert_int(cursed_projs.size()).is_equal(1)
	var cursed_proj = cursed_projs[0] if cursed_projs.size() == 1 else null
	var cursed_hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if cursed_dummy.HasDebuff("CursedInferno"):
			cursed_hit = true
			break
	assert_bool(cursed_hit).override_failure_message("Cursed Dart should apply CursedInferno").is_true()
	var cursed_remaining: float = float(cursed_dummy.GetDebuffRemaining("CursedInferno"))
	assert_float(cursed_remaining).is_between(2.5, 6.2)
	if cursed_proj != null and is_instance_valid(cursed_proj):
		assert_int(int(cursed_proj.SpawnedFlamesCount)).override_failure_message(
			"Cursed Dart should leave Projectile 480 flames along its path").is_greater_equal(1)
	var flames := _projectiles("DartPistol", 480)
	assert_int(flames.size()).is_greater_equal(1)
	if flames.size() >= 1:
		assert_float(flames[0].Velocity.length()).override_failure_message(
			"Projectile 480 Cursed Dart Flame should be stationary").is_equal_approx(0.0, 0.01)
	if cursed_dummy != null and is_instance_valid(cursed_dummy):
		cursed_dummy.queue_free()
	await _clear_combat()

	# Ichor Dart: applies Ichor 7-14s and splits into 2-4 children (damage x0.9).
	var ichor_dummy = _spawn_dummy(world, _dummy_pos(cam, forward, 3.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_weapon(player, "DartPistol", "IchorDart", 10)
	player.UseSelectedItem()
	var ichor_hit := false
	for _i in range(90):
		await get_tree().physics_frame
		if ichor_dummy.HasDebuff("Ichor"):
			ichor_hit = true
			break
	assert_bool(ichor_hit).override_failure_message("Ichor Dart should apply Ichor").is_true()
	var ichor_remaining: float = float(ichor_dummy.GetDebuffRemaining("Ichor"))
	assert_float(ichor_remaining).is_between(6.0, 14.2)
	if ichor_dummy != null and is_instance_valid(ichor_dummy):
		ichor_dummy.queue_free()
	await _clear_combat()

	# Split test in open sky: fire directly up/forward with no enemies so the split is observable.
	await _use_weapon(player, "DartPistol", "IchorDart", 10)
	player.UseSelectedItem()
	var ichor_projs := _projectiles("DartPistol", 479)
	assert_int(ichor_projs.size()).is_equal(1)
	var ichor_main = ichor_projs[0] if ichor_projs.size() == 1 else null
	var split := false
	for _i in range(90):
		await get_tree().physics_frame
		if ichor_main != null and is_instance_valid(ichor_main):
			if int(ichor_main.SpawnedChildrenCount) >= 2:
				split = true
				break
	assert_bool(split).override_failure_message(
		"Ichor Dart should split into 2-4 children within 30 updates").is_true()
	if ichor_main != null and is_instance_valid(ichor_main):
		assert_int(int(ichor_main.SpawnedChildrenCount)).is_between(2, 4)
		assert_int(int(ichor_main.SplitState)).is_equal(-1000)
		await get_tree().physics_frame
		await get_tree().physics_frame
		if is_instance_valid(ichor_main):
			assert_int(int(ichor_main.PierceRemaining)).is_equal(1)
	var all_ichor := _projectiles("DartPistol", 479)
	assert_int(all_ichor.size()).is_greater_equal(3)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_nail_gun_latches_deals_ticks_and_explodes_in_aoe() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	await _clear_combat()
	var dummy_a = _spawn_dummy(world, _dummy_pos(cam, forward, 3.0))
	var dummy_b = _spawn_dummy(world, _dummy_pos(cam, forward, 3.0, right, 1.2))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_a := int(dummy_a.Health.CurrentHealth)
	var hp_b := int(dummy_b.Health.CurrentHealth)
	await _use_weapon(player, "NailGun", "Nail", 10)
	player.UseSelectedItem()
	var nails := _projectiles("NailGun", 514)
	assert_int(nails.size()).is_equal(1)
	var nail = nails[0] if nails.size() == 1 else null
	if nail != null and is_instance_valid(nail):
		var initial_damage := int(nail.Damage)
		assert_bool(_is_base_or_crit(initial_damage, 115)).is_true()
		assert_float(float(nail.Damage)).is_greater(100.0)
		assert_float(float(nail.ExplosionRadius)).is_equal_approx(1.75, 0.001)
	var saw_latched := false
	var exploded := false
	for _i in range(150):
		await get_tree().physics_frame
		if nail != null and is_instance_valid(nail):
			if bool(nail.IsLatched):
				saw_latched = true
			if bool(nail.HasExploded):
				exploded = true
				break
	assert_bool(saw_latched).override_failure_message(
		"Nail 514 should latch onto the first dummy it hits").is_true()
	assert_bool(exploded).override_failure_message(
		"Latched Nail should explode after 3 damage ticks").is_true()
	if nail != null and is_instance_valid(nail):
		assert_int(int(nail.HitCount)).is_greater_equal(3)
		assert_int(int(nail.ExplosionHitCount)).override_failure_message(
			"Nail 112x112 explosion should hit the latched dummy and nearby dummy").is_greater_equal(2)
	var damage_a := hp_a - int(dummy_a.Health.CurrentHealth)
	var damage_b := hp_b - int(dummy_b.Health.CurrentHealth)
	assert_int(damage_a).override_failure_message(
		"Nail latch ticks (3x15%%) + 1.35x explosion should deal at least 150").is_greater_equal(150)
	assert_int(damage_b).override_failure_message(
		"Nail explosion AoE should damage the nearby second dummy").is_greater_equal(100)
	if dummy_a != null and is_instance_valid(dummy_a):
		dummy_a.queue_free()
	if dummy_b != null and is_instance_valid(dummy_b):
		dummy_b.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_stynger_explodes_spawns_shrapnel_and_damages_aoe() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	var dummy_a = _spawn_dummy(world, _dummy_pos(cam, forward, 3.8, right, 1.0))
	var dummy_b = _spawn_dummy(world, _dummy_pos(cam, forward, 3.8, right, -1.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_a := int(dummy_a.Health.CurrentHealth)
	var hp_b := int(dummy_b.Health.CurrentHealth)
	await _use_weapon(player, "Stynger", "StyngerBolt", 10)
	player.UseSelectedItem()
	var styngers := _projectiles("Stynger", 246)
	assert_int(styngers.size()).is_equal(1)
	var stynger = styngers[0] if styngers.size() == 1 else null
	if stynger != null and is_instance_valid(stynger):
		assert_float(float(stynger.ExplosionRadius)).is_equal_approx(2.34375, 0.001)
		assert_int(int(stynger.GravityDelayUpdates)).is_equal(60)
		assert_float(float(stynger.GravityPxPerUpdateSquared)).is_equal_approx(0.15, 0.001)
		var initial_damage := int(stynger.Damage)
		assert_bool(_is_base_or_crit(initial_damage, 62)).is_true()
	var exploded := false
	var shrapnel: Array = []
	for _i in range(180):
		await get_tree().physics_frame
		if stynger != null and is_instance_valid(stynger) and bool(stynger.HasExploded):
			exploded = true
			shrapnel = _projectiles("Stynger", 249)
			break
	assert_bool(exploded).override_failure_message(
		"Stynger projectile 246 should explode on the test wall").is_true()
	if stynger != null and is_instance_valid(stynger):
		var spawned_count := int(stynger.SpawnedChildrenCount)
		assert_int(spawned_count).override_failure_message(
			"Stynger should spawn 2-5 shrapnel projectiles 249").is_between(2, 5)
		assert_int(shrapnel.size()).is_greater_equal(2)
		assert_int(shrapnel.size()).is_less_equal(5)
		if shrapnel.size() >= 1:
			var shard = shrapnel[0]
			assert_int(int(shard.ProjectileId)).is_equal(249)
			assert_str(str(shard.SpriteName)).is_equal("Projectile_249")
			assert_int(int(shard.SpriteFrames)).is_equal(5)
			assert_float(float(shard.ExplosionRadius)).is_equal_approx(1.5625, 0.001)
			assert_int(int(shard.GravityDelayUpdates)).is_equal(0)
			assert_float(float(shard.GravityPxPerUpdateSquared)).is_equal_approx(0.25, 0.001)
			assert_bool(_is_base_or_crit(int(shard.Damage), int(stynger.Damage))).is_true()
	assert_int(int(dummy_a.Health.CurrentHealth)).override_failure_message(
		"Stynger 150x150 explosion should damage nearby dummy A").is_less(hp_a)
	assert_int(int(dummy_b.Health.CurrentHealth)).override_failure_message(
		"Stynger 150x150 explosion should damage nearby dummy B").is_less(hp_b)
	if dummy_a != null and is_instance_valid(dummy_a):
		dummy_a.queue_free()
	if dummy_b != null and is_instance_valid(dummy_b):
		dummy_b.queue_free()
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
