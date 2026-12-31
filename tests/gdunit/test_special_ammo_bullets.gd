class_name TestSpecialAmmoBullets
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Bullet ammo effects:
# MusketBall/Tungsten 14, MeteorShot 36, SilverBullet 981, CrystalBullet 89 + CrystalShard 90,
# CursedBullet 104, ChlorophyteBullet 207, HighVelocityBullet 242, IchorBullet 279,
# VenomBullet 283, PartyBullet 284, NanoBullet 285, ExplodingBullet 286, GoldenBullet 287,
# MoonlordBullet 638.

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
	player.ClearSpecialAmmoStaticHitsForTest()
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
	for group_name in ["special_ammo_projectile", "crystal_shard_projectile",
			"special_gun_projectile", "special_ranged_projectile", "ranged_projectile",
			"arrow_projectile", "dropped_item", "vanilla_dust", "confetti_dust",
			"moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _use_weapon(player: CharacterBody3D, item_id: String, ammo_id: String, ammo_count: int = 50) -> void:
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
	for node in get_tree().get_nodes_in_group("special_ammo_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.Finished):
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
	return dummy

func _spawn_wall(world: Node, cam: Camera3D, forward: Vector3, distance: float) -> StaticBody3D:
	var wall := StaticBody3D.new()
	wall.name = "SpecialAmmoTestWall"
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

func _fire_and_wait_damage(player: CharacterBody3D, dummy: Node, ammo_id: String,
		frames: int = 120) -> bool:
	var before := int(dummy.Health.CurrentHealth)
	await _use_weapon(player, "Handgun", ammo_id, 50)
	player.UseSelectedItem()
	for _i in range(frames):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < before:
			return true
	return false

func test_special_ammo_bullet_sprites_exist() -> void:
	for sprite_id in [14, 36, 981, 89, 90, 104, 207, 242, 279, 283, 284, 285, 286, 287, 638]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing special ammo projectile sprite Projectile_%d.png" % sprite_id).is_true()

func test_bullet_ammo_maps_to_vanilla_projectile_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# [ammo item, projectile id, extraUpdates, pierce, life seconds, damage incl Handgun 26]
	var cases := [
		["MusketBall", 14, 1, 1, 5.0, 33],
		["MeteorShot", 36, 1, 2, 5.0, 34],
		["SilverBullet", 981, 1, 1, 5.0, 35],
		["CrystalBullet", 89, 1, 1, 5.0, 35],
		["CursedBullet", 104, 2, 1, 600.0 / 180.0, 41],
		["ChlorophyteBullet", 207, 2, 1, 600.0 / 180.0, 35],
		["HighVelocityBullet", 242, 7, 3, 1.25, 37],
		["IchorBullet", 279, 2, 1, 600.0 / 180.0, 39],
		["VenomBullet", 283, 2, 1, 600.0 / 180.0, 41],
		["PartyBullet", 284, 2, 1, 600.0 / 180.0, 36],
		["NanoBullet", 285, 2, 1, 600.0 / 180.0, 45],
		["ExplodingBullet", 286, 2, 1, 600.0 / 180.0, 36],
		["GoldenBullet", 287, 2, 1, 600.0 / 180.0, 36],
		["EndlessMusketPouch", 14, 1, 1, 5.0, 33],
		["MoonlordBullet", 638, 5, -1, 600.0 / 360.0, 46],
		["TungstenBullet", 14, 1, 1, 5.0, 35],
	]
	for c in cases:
		await _clear_combat()
		player.ClearSpecialAmmoStaticHitsForTest()
		var ammo_id := str(c[0])
		var endless := ammo_id == "EndlessMusketPouch"
		await _use_weapon(player, "Handgun", ammo_id, 1 if endless else 50)
		player.UseSelectedItem()
		var left := int(player.CountInventoryItem(ammo_id))
		if endless:
			assert_int(left).override_failure_message("Endless Musket Pouch must not be consumed").is_equal(1)
		else:
			assert_int(left).override_failure_message("%s should consume one round" % ammo_id).is_equal(49)
		var bullets := _projectiles("Handgun", int(c[1]))
		assert_int(bullets.size()).override_failure_message(
			"Handgun + %s should spawn Projectile %d" % [ammo_id, int(c[1])]).is_equal(1)
		if bullets.size() != 1:
			continue
		var p = bullets[0]
		assert_bool(_is_base_or_crit(int(p.Damage), int(c[5]))).override_failure_message(
			"Handgun + %s damage expected %d, got %d" % [ammo_id, int(c[5]), int(p.Damage)]).is_true()
		assert_int(int(p.ExtraUpdates)).override_failure_message(
			"Handgun + %s extraUpdates" % ammo_id).is_equal(int(c[2]))
		assert_int(int(p.PierceRemaining)).override_failure_message(
			"Handgun + %s starting pierce" % ammo_id).is_equal(int(c[3]))
		assert_float(float(p.LifeSeconds)).override_failure_message(
			"Handgun + %s lifetime" % ammo_id).is_equal_approx(float(c[4]), 0.02)
		assert_str(str(p.SpriteName)).override_failure_message(
			"Handgun + %s sprite" % ammo_id).is_equal("Projectile_%d" % int(c[1]))
		# Bullets carry extraUpdates sub-steps per tick: world speed = px/tick * MaxUpdates * 1.875.
		var bullet_speed := float(p.Velocity.dot(forward))
		assert_float(bullet_speed).override_failure_message(
			"Handgun + %s forward speed" % ammo_id).is_greater(20.0)
	# Special ranged catalog shares the same ammo mapping and Sniper/Uzi 14->242 conversion.
	await _clear_combat()
	await _use_weapon(player, "SniperRifle", "MusketBall", 10)
	player.UseSelectedItem()
	assert_int(_projectiles("SniperRifle", 242).size()).override_failure_message(
		"SniperRifle + MusketBall converts 14 -> 242").is_equal(1)
	await _clear_combat()
	await _use_weapon(player, "SniperRifle", "SilverBullet", 10)
	player.UseSelectedItem()
	var silver_sniper := _projectiles("SniperRifle", 981)
	assert_int(silver_sniper.size()).override_failure_message(
		"SniperRifle + SilverBullet keeps Projectile 981").is_equal(1)
	if silver_sniper.size() == 1:
		assert_bool(_is_base_or_crit(int(silver_sniper[0].Damage), 209)).is_true()
		assert_float(float(silver_sniper[0].Velocity.dot(forward))).is_equal_approx(76.875, 0.1)
	await _clear_combat()
	await _use_weapon(player, "Uzi", "TungstenBullet", 10)
	player.UseSelectedItem()
	assert_int(_projectiles("Uzi", 242).size()).override_failure_message(
		"Uzi + TungstenBullet (shoot 14 ammo) converts to 242").is_equal(1)
	await _clear_combat()
	await _use_weapon(player, "Uzi", "CrystalBullet", 10)
	player.UseSelectedItem()
	assert_int(_projectiles("Uzi", 89).size()).override_failure_message(
		"Uzi + CrystalBullet keeps Projectile 89").is_equal(1)
	await _clear_combat()
	await _use_weapon(player, "Shotgun", "CrystalBullet", 10)
	player.UseSelectedItem()
	var crystal_pellets := _projectiles("Shotgun", 89)
	assert_bool(crystal_pellets.size() >= 4 and crystal_pellets.size() <= 5).override_failure_message(
		"Shotgun + CrystalBullet should spawn 4-5 Projectile 89 pellets").is_true()
	if crystal_pellets.size() >= 1:
		assert_bool(_is_base_or_crit(int(crystal_pellets[0].Damage), 33)).is_true()
		assert_float(float(crystal_pellets[0].Velocity.dot(forward))).is_equal_approx(45.0, 0.05)
	await _clear_combat()
	await _use_weapon(player, "TacticalShotgun", "MoonlordBullet", 10)
	player.UseSelectedItem()
	var moon_pellets := _projectiles("TacticalShotgun", 638)
	assert_int(moon_pellets.size()).override_failure_message(
		"TacticalShotgun + MoonlordBullet should spawn 6 Projectile 638 pellets").is_equal(6)
	if moon_pellets.size() == 6:
		for proj in moon_pellets:
			assert_int(int(proj.ExtraUpdates)).is_equal(5)
			assert_int(int(proj.PierceRemaining)).is_equal(-1)
			assert_float(float(proj.LifeSeconds)).is_equal_approx(600.0 / 360.0, 0.005)
			assert_bool(_is_base_or_crit(int(proj.Damage), 56)).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func _is_base_or_crit(damage: int, base_damage: int) -> bool:
	return damage == base_damage or damage == base_damage * 2

func test_meteor_shot_pierces_two_enemies_and_bounces_off_walls() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# Pierce 2: hits two lined-up enemies before expiring.
	await _clear_combat()
	var d1 = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	var d2 = _spawn_dummy(world, cam.global_position + forward * 3.4 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp1 := int(d1.Health.CurrentHealth)
	var hp2 := int(d2.Health.CurrentHealth)
	await _use_weapon(player, "Handgun", "MeteorShot", 20)
	player.UseSelectedItem()
	var bullets := _projectiles("Handgun", 36)
	assert_int(bullets.size()).is_equal(1)
	var hit_two := false
	var first_hit_pierce := -1
	for _i in range(90):
		await get_tree().physics_frame
		if bullets.size() == 1 and is_instance_valid(bullets[0]) and int(bullets[0].HitCount) == 1:
			first_hit_pierce = int(bullets[0].PierceRemaining)
		if int(d1.Health.CurrentHealth) < hp1 and int(d2.Health.CurrentHealth) < hp2:
			hit_two = true
			break
	assert_bool(hit_two).override_failure_message(
		"Meteor Shot (penetrate 2) should hit both lined-up dummies").is_true()
	assert_int(first_hit_pierce).override_failure_message(
		"Meteor Shot should stay alive with 1 pierce left after its first enemy hit").is_equal(1)
	if bullets.size() == 1 and is_instance_valid(bullets[0]):
		assert_int(int(bullets[0].PierceRemaining)).is_equal(0)
		assert_bool(bool(bullets[0].Finished)).is_true()
		assert_int(int(bullets[0].HitCount)).is_equal(2)
	# Terrain bounce while penetrate > 1: reflect and spend one pierce point.
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	await _use_weapon(player, "Handgun", "MeteorShot", 20)
	player.UseSelectedItem()
	var bounce_bullets := _projectiles("Handgun", 36)
	assert_int(bounce_bullets.size()).is_equal(1)
	if bounce_bullets.size() == 1:
		var bullet = bounce_bullets[0]
		var bounced := false
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(bullet):
				break
			if int(bullet.BounceCount) >= 1:
				bounced = true
				break
		assert_bool(bounced).override_failure_message(
			"Meteor Shot should bounce off a wall while penetrate > 1").is_true()
		if bounced and is_instance_valid(bullet):
			assert_int(int(bullet.BounceCount)).is_equal(1)
			assert_int(int(bullet.PierceRemaining)).is_equal(1)
			assert_float(float(bullet.Velocity.dot(forward))).is_less(0.0)
			assert_bool(bool(bullet.Finished)).is_false()
			assert_int(int(bullet.LocalNpcHitCooldownTicks)).is_equal(7)
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_crystal_bullet_shatters_into_two_slow_shrinking_shards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	player.ClearSpecialAmmoStaticHitsForTest()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	await _use_weapon(player, "Handgun", "CrystalBullet", 20)
	player.UseSelectedItem()
	var bullets := _projectiles("Handgun", 89)
	assert_int(bullets.size()).is_equal(1)
	assert_int(bullets[0].ProjectileId).is_equal(89)
	var shards: Array = []
	for _i in range(90):
		await get_tree().physics_frame
		for node in get_tree().get_nodes_in_group("crystal_shard_projectile"):
			if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.Finished):
				if int(node.ProjectileId) == 90 and str(node.SourceItemId) == "Handgun" and not shards.has(node):
					shards.append(node)
		if shards.size() >= 2:
			break
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	assert_int(shards.size()).override_failure_message(
		"Crystal Bullet should shatter into 2 Crystal Shards (Projectile 90)").is_equal(2)
	if shards.size() == 2:
		for shard in shards:
			assert_str(str(shard.SpriteName)).is_equal("Projectile_90")
			assert_int(int(shard.Damage)).override_failure_message(
				"Crystal Shard damage should be half bullet damage (35/2=17)").is_equal(17)
			assert_int(int(shard.ExtraUpdates)).is_equal(0)
			assert_bool(bool(shard.TileCollide)).is_false()
			assert_float(float(shard.LifeSeconds)).is_equal_approx(10.0, 0.01)
		var tracked = shards[0]
		var speed_before := float(tracked.Velocity.length())
		assert_float(speed_before).is_greater(0.0)
		var slowed := false
		var shrunk := false
		for _i in range(40):
			await get_tree().physics_frame
			if not is_instance_valid(tracked) or bool(tracked.Finished):
				break
			if float(tracked.Velocity.length()) < speed_before * 0.95:
				slowed = true
			if float(tracked.VisualScale) < 0.99:
				shrunk = true
			if slowed and shrunk:
				break
		assert_bool(slowed).override_failure_message(
			"Crystal Shard aiStyle 24 should slow x0.96 per update").is_true()
		assert_bool(shrunk).override_failure_message(
			"Crystal Shard should shrink 0.05 per update after 15 updates").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_debuff_bullets_apply_vanilla_status_durations() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# [ammo, expected damage, buff id, expected seconds]
	var cases := [
		["CursedBullet", 41, "CursedInferno", 7.0],
		["IchorBullet", 39, "Ichor", 10.0],
		["VenomBullet", 41, "Venom", 10.0],
		["VenomBullet", 41, "PotentAcid", 2.0],
		["GoldenBullet", 36, "Midas", 2.0],
	]
	var venom_checked := false
	for c in cases:
		if str(c[0]) == "VenomBullet":
			if venom_checked:
				continue
			venom_checked = true
		await _clear_combat()
		var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
		await get_tree().physics_frame
		await get_tree().physics_frame
		var hp_before := int(dummy.Health.CurrentHealth)
		var ok := await _fire_and_wait_damage(player, dummy, str(c[0]))
		assert_bool(ok).override_failure_message(
			"%s should hit dummy" % str(c[0])).is_true()
		var dealt := hp_before - int(dummy.Health.CurrentHealth)
		assert_bool(_is_base_or_crit(dealt, int(c[1])) or (dealt >= int(c[1]) * 0.8 and dealt <= int(c[1]) * 2.2)).override_failure_message(
			"%s damage expected ~%d, got %d" % [str(c[0]), int(c[1]), dealt]).is_true()
		var buff_id := str(c[2])
		assert_bool(bool(dummy.HasDebuff(buff_id))).override_failure_message(
			"%s should apply %s" % [str(c[0]), buff_id]).is_true()
		assert_float(float(dummy.GetDebuffRemaining(buff_id))).override_failure_message(
			"%s %s duration" % [str(c[0]), buff_id]).is_equal_approx(float(c[3]), 0.05)
		if str(c[0]) == "VenomBullet":
			assert_bool(bool(dummy.HasDebuff("Venom"))).is_true()
			assert_bool(bool(dummy.HasDebuff("PotentAcid"))).is_true()
		if dummy != null and is_instance_valid(dummy):
			dummy.queue_free()
	# Nano Bullet: 1/3 chance Confused 180 ticks (3s), else 60 ticks (1s).
	await _clear_combat()
	var nano_dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var nano_ok := await _fire_and_wait_damage(player, nano_dummy, "NanoBullet")
	assert_bool(nano_ok).override_failure_message("Nano Bullet should hit dummy").is_true()
	assert_bool(bool(nano_dummy.HasDebuff("Confused"))).override_failure_message(
		"Nano Bullet should apply Confused").is_true()
	var confused := float(nano_dummy.GetDebuffRemaining("Confused"))
	assert_bool(absf(confused - 1.0) < 0.05 or absf(confused - 3.0) < 0.05).override_failure_message(
		"Nano Bullet Confused should be 60 or 180 ticks, got %.3fs" % confused).is_true()
	if nano_dummy != null and is_instance_valid(nano_dummy):
		nano_dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_chlorophyte_bullet_homes_onto_nearest_enemy() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	await _clear_combat()
	var target_pos := cam.global_position + forward * 6.0 + right * 2.5 - Vector3.UP * 0.7
	var dummy = _spawn_dummy(world, target_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_weapon(player, "Handgun", "ChlorophyteBullet", 20)
	player.UseSelectedItem()
	var bullets := _projectiles("Handgun", 207)
	assert_int(bullets.size()).is_equal(1)
	if bullets.size() == 1:
		var bullet = bullets[0]
		assert_bool(bool(bullet.Homing)).is_true()
		var homed := false
		var hit := false
		for _i in range(90):
			await get_tree().physics_frame
			if int(dummy.Health.CurrentHealth) < hp_before:
				hit = true
				break
			if not is_instance_valid(bullet) or bool(bullet.Finished):
				break
			if int(bullet.HomingTargetInstanceId) == int(dummy.get_instance_id()):
				homed = true
		assert_bool(homed).override_failure_message(
			"Chlorophyte Bullet should lock onto nearest enemy within 300px").is_true()
		assert_bool(hit).override_failure_message(
			"Chlorophyte Bullet should steer into off-axis dummy").is_true()
	if dummy != null and is_instance_valid(dummy):
		dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_nano_bullet_bounces_once_retargets_and_decays_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 + right * 4.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_weapon(player, "Handgun", "NanoBullet", 20)
	player.UseSelectedItem()
	var bullets := _projectiles("Handgun", 285)
	assert_int(bullets.size()).is_equal(1)
	if bullets.size() == 1:
		var bullet = bullets[0]
		assert_bool(_is_base_or_crit(int(bullet.Damage), 45)).override_failure_message(
			"Nano Bullet PickAmmo 1.25x damage: (26+10)*1.25=45, got %d" % int(bullet.Damage)).is_true()
		var bounced := false
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(bullet) or bool(bullet.Finished):
				break
			if int(bullet.BounceCount) >= 1:
				bounced = true
				break
		assert_bool(bounced).override_failure_message(
			"Nano Bullet should bounce off wall once").is_true()
		if bounced and is_instance_valid(bullet):
			assert_int(int(bullet.BounceCount)).is_equal(1)
			assert_int(int(bullet.RetargetCount)).is_equal(1)
			assert_int(int(bullet.PierceRemaining)).is_equal(1)
			assert_bool(_is_base_or_crit(int(bullet.Damage), 29)).override_failure_message(
				"Nano Bullet bounce damage should decay x0.66: 45->29, got %d" % int(bullet.Damage)).is_true()
			var to_dummy: Vector3 = (dummy.global_position + Vector3.UP * 0.7 - bullet.global_position).normalized()
			assert_float(bullet.Velocity.normalized().dot(to_dummy)).override_failure_message(
				"Nano Bullet should aim at nearest enemy after bounce").is_greater(0.85)
		var hit := false
		for _i in range(90):
			await get_tree().physics_frame
			if int(dummy.Health.CurrentHealth) < hp_before:
				hit = true
				break
		assert_bool(hit).override_failure_message(
			"Nano Bullet should hit retargeted dummy after bounce").is_true()
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	# Second terrain bounce kills the bullet (ai[1] >= 2f).
	await _clear_combat()
	var front_wall = await _spawn_wall(world, cam, forward, 2.5)
	var back_wall = await _spawn_wall(world, cam, -forward, 2.5)
	await _use_weapon(player, "Handgun", "NanoBullet", 20)
	player.UseSelectedItem()
	var second = _projectiles("Handgun", 285)
	if second.size() == 1:
		var died_after_bounce := false
		for _i in range(120):
			await get_tree().physics_frame
			if not is_instance_valid(second[0]) or bool(second[0].Finished):
				died_after_bounce = true
				break
		assert_bool(died_after_bounce).override_failure_message(
			"Nano Bullet should die on its second terrain hit").is_true()
	if front_wall != null and is_instance_valid(front_wall):
		front_wall.queue_free()
	if back_wall != null and is_instance_valid(back_wall):
		back_wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_exploding_bullet_aoe_radius_and_static_immunity() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	await _clear_combat()
	player.ClearSpecialAmmoStaticHitsForTest()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	var center := cam.global_position + forward * 2.5 - Vector3.UP * 0.7
	var dummy_a = _spawn_dummy(world, center + right * 1.15)
	var dummy_b = _spawn_dummy(world, center - right * 1.15)
	var dummy_far = _spawn_dummy(world, center + right * 3.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_a := int(dummy_a.Health.CurrentHealth)
	var hp_b := int(dummy_b.Health.CurrentHealth)
	var hp_far := int(dummy_far.Health.CurrentHealth)
	await _use_weapon(player, "Handgun", "ExplodingBullet", 20)
	player.UseSelectedItem()
	var bullets := _projectiles("Handgun", 286)
	assert_int(bullets.size()).is_equal(1)
	var exploded := false
	if bullets.size() == 1:
		var bullet = bullets[0]
		assert_float(float(bullet.ExplosionRadius)).override_failure_message(
			"Exploding Bullet 80x80 px blast radius = 40px * 0.03125 = 1.25").is_equal_approx(1.25, 0.001)
		for _i in range(90):
			await get_tree().physics_frame
			if is_instance_valid(bullet) and bool(bullet.HasExploded):
				exploded = true
				assert_int(int(bullet.ExplosionHitCount)).override_failure_message(
					"Exploding Bullet AoE should hit the two near dummies").is_equal(2)
				break
	assert_bool(exploded).override_failure_message(
		"Exploding Bullet should detonate on the wall").is_true()
	var hp_a_after := int(dummy_a.Health.CurrentHealth)
	var hp_b_after := int(dummy_b.Health.CurrentHealth)
	assert_int(hp_a_after).is_less(hp_a)
	assert_int(hp_b_after).is_less(hp_b)
	assert_int(int(dummy_far.Health.CurrentHealth)).override_failure_message(
		"Exploding Bullet 1.25 radius shouldn't hit dummy 3.0 units away").is_equal(hp_far)
	# Static NPC immunity 60 ticks: a second Exploding Bullet in the same window is ignored.
	for node in get_tree().get_nodes_in_group("special_ammo_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await _use_weapon(player, "Handgun", "ExplodingBullet", 20)
	player.UseSelectedItem()
	var second := _projectiles("Handgun", 286)
	if second.size() == 1:
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(second[0]) or bool(second[0].HasExploded) or bool(second[0].Finished):
				break
	await get_tree().physics_frame
	assert_int(int(dummy_a.Health.CurrentHealth)).override_failure_message(
		"Static immunity 60 ticks should block second Exploding Bullet AoE").is_equal(hp_a_after)
	assert_int(int(dummy_b.Health.CurrentHealth)).is_equal(hp_b_after)
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	# _clear_combat also frees the parked dummies/werewolf/enemies for the next test.
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_moonlord_bullet_infinite_pierce_and_096_damage_decay() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	var dummies: Array = []
	var hp_before: Array = []
	for i in range(4):
		var pos := cam.global_position + forward * (2.0 + i * 1.2) - Vector3.UP * 0.7
		var dummy = _spawn_dummy(world, pos)
		dummies.append(dummy)
		hp_before.append(int(dummy.Health.CurrentHealth))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_weapon(player, "Handgun", "MoonlordBullet", 20)
	player.UseSelectedItem()
	var bullets := _projectiles("Handgun", 638)
	assert_int(bullets.size()).is_equal(1)
	if bullets.size() == 1:
		var bullet = bullets[0]
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(bullet) or int(bullet.HitCount) >= 4:
				break
		assert_bool(is_instance_valid(bullet)).is_true()
		if is_instance_valid(bullet):
			assert_int(int(bullet.HitCount)).is_equal(4)
			assert_int(int(bullet.PierceRemaining)).override_failure_message(
				"Moonlord Bullet penetrate -1 should never decrement").is_equal(-1)
			assert_int(int(bullet.Damage)).override_failure_message(
				"Moonlord Bullet damage should decay x0.96 each hit: 46->44->42->40->38").is_equal(38)
			assert_bool(bool(bullet.Finished)).is_false()
	var all_hit := true
	for i in range(dummies.size()):
		if int(dummies[i].Health.CurrentHealth) >= int(hp_before[i]):
			all_hit = false
	assert_bool(all_hit).override_failure_message(
		"Moonlord Bullet should hit all four lined-up dummies").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_silver_bullet_triple_damage_to_werewolf() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	var pos := cam.global_position + forward * 2.0 - Vector3.UP * 0.7
	world.SpawnManager.SpawnMinion("Werewolf", pos)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var werewolf: Node = null
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) == "Werewolf":
			werewolf = enemy
			break
	assert_object(werewolf).override_failure_message("Werewolf spawn failed").is_not_null()
	if werewolf == null:
		await Helper.dispose_world(self, world)
		return
	werewolf.set_physics_process(false)
	werewolf.global_position = pos
	werewolf.velocity = Vector3.ZERO
	werewolf.Health.Defense = 0
	werewolf.Health.MaxHealth = 500000
	werewolf.Health.CurrentHealth = 500000
	var hp_before := int(werewolf.Health.CurrentHealth)
	var hit := await _fire_and_wait_damage(player, werewolf, "SilverBullet")
	assert_bool(hit).override_failure_message("Silver Bullet should hit Werewolf").is_true()
	var werewolf_drop := hp_before - int(werewolf.Health.CurrentHealth)
	# Base Handgun(26) + SilverBullet(9) = 35, x3 vs Werewolf = 105 (variance 0.85..1.15, crit x2).
	assert_int(werewolf_drop).override_failure_message(
		"Silver Bullet should deal 3x (105) to Werewolf, got %d" % werewolf_drop).is_between(89, 242)
	# Compare with the same bullet on a normal dummy: max crit variance is 35*2*1.15 = 80.
	await _clear_combat()
	var normal = _spawn_dummy(world, pos)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var normal_hp := int(normal.Health.CurrentHealth)
	var normal_hit := await _fire_and_wait_damage(player, normal, "SilverBullet")
	assert_bool(normal_hit).is_true()
	var normal_drop := normal_hp - int(normal.Health.CurrentHealth)
	assert_int(normal_drop).is_between(29, 81)
	assert_int(werewolf_drop).is_greater(normal_drop)
	if werewolf != null and is_instance_valid(werewolf):
		werewolf.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_party_bullet_spawns_confetti_burst_on_impact() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	await _use_weapon(player, "Handgun", "PartyBullet", 20)
	player.UseSelectedItem()
	var bullets := _projectiles("Handgun", 284)
	assert_int(bullets.size()).is_equal(1)
	var confetti_nodes := 0
	for _i in range(60):
		await get_tree().physics_frame
		var ids_ok := true
		confetti_nodes = 0
		for node in get_tree().get_nodes_in_group("confetti_dust"):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				confetti_nodes += 1
				var dust_id := int(node.DustId)
				if dust_id < 139 or dust_id > 142:
					ids_ok = false
		if confetti_nodes >= 4 and ids_ok:
			break
	assert_int(confetti_nodes).override_failure_message(
		"Party Bullet should emit 10 vanilla confetti dust bursts 139..142").is_greater_equal(4)
	for node in get_tree().get_nodes_in_group("confetti_dust"):
		if is_instance_valid(node):
			var dust_id := int(node.DustId)
			assert_int(dust_id).is_between(139, 142)
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
