class_name TestVortexBeater
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Vortex Beater (Item 3475):
# - Channeled held Projectile 615 (7-frame 68x30 sheet), fires any Bullet ammo
#   every 5 updates (14 + ammo shootSpeed, 50 + ammo damage, 2/3 save).
# - Every 7th volley (Ai0/5 % 7 == 0) fires extra Projectile 616:
#   speed 8 px/update, extraUpdates 2 (MaxUpdates 3), timeLeft 270 (1.5 s),
#   Damage+20, Knockback*1.25, homing after 20 updates within 800px/1000px
#   blend 8, death expands 80x80px (radius 1.25).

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
	for group_name in ["vortex_beater_held_projectile", "vortex_beater_shot_projectile",
			"special_ammo_projectile", "special_gun_projectile", "special_arrow_projectile",
			"ranged_projectile", "arrow_projectile", "crystal_shard_projectile",
			"dropped_item", "vanilla_dust", "confetti_dust", "moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _use_weapon(player: CharacterBody3D, ammo_id: String = "", ammo_count: int = 50,
		use_ammo_slot: bool = false) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("VortexBeater", 1)
	if use_ammo_slot and ammo_id != "":
		player.SetAmmoSlotForTest(0, ammo_id, ammo_count, 0)
	elif ammo_id != "":
		player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById("VortexBeater")).override_failure_message(
		"Could not select VortexBeater").is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO

func _held_nodes() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("vortex_beater_held_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.Finished):
			out.append(node)
	return out

func _shots(projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_ammo_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.Finished):
			continue
		if str(node.SourceItemId) != "VortexBeater":
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _shot616s() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("vortex_beater_shot_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.Finished):
			continue
		out.append(node)
	return out

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _right(cam: Camera3D) -> Vector3:
	return cam.global_basis.x.normalized()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn Vortex Beater test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func test_vortex_beater_sprites_and_no_ammo_behavior() -> void:
	for sprite_id in [615, 616]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing Vortex Beater projectile sprite Projectile_%d.png" % sprite_id).is_true()
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	await _use_weapon(player, "", 0)
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).is_equal_approx(20.0 / 60.0, 0.006)
	assert_int(_held_nodes().size()).override_failure_message(
		"Vortex Beater without Bullet ammo must not spawn held Projectile 615").is_equal(0)
	assert_int(_shots().size()).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_vortex_beater_held_615_first_volley_and_616_burst() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	player.VortexBeaterInitialAi0OverrideForTest = 0
	await _use_weapon(player, "MusketBall", 50)
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).is_equal_approx(20.0 / 60.0, 0.006)
	var held := _held_nodes()
	assert_int(held.size()).override_failure_message(
		"Vortex Beater first use should spawn held Projectile 615").is_equal(1)
	if held.size() == 1:
		assert_str(str(held[0].SourceItemId)).is_equal("VortexBeater")
		var sprite = held[0].get_node_or_null("VortexBeaterHeldSprite")
		assert_object(sprite).override_failure_message(
			"Held Projectile 615 should build its 7-frame sprite").is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("Projectile_615")
			assert_int(int(sprite.TotalFrames)).is_equal(7)
	# First update fires one main bullet (MusketBall -> Projectile 14) and, with
	# initial ai[0]=0, the 7th-volley rule ((0+1)/5 %7 == 0) also fires 616.
	for _i in range(3):
		await get_tree().physics_frame
	var main_shots := _shots(14)
	assert_int(main_shots.size()).override_failure_message(
		"Vortex Beater should fire one Projectile 14 main shot on its first update").is_equal(1)
	if main_shots.size() == 1:
		var shot = main_shots[0]
		assert_int(int(shot.Damage)).is_equal(57) # 50 + 7
		assert_int(int(shot.PierceRemaining)).is_equal(1)
		assert_int(int(shot.ExtraUpdates)).is_equal(1) # Projectile 14
		assert_str(str(shot.SpriteName)).is_equal("Projectile_14")
		assert_float(float(shot.Knockback)).is_equal_approx(4.0, 0.02) # 2 + 2
		# (14+4) px/update at extraUpdates 1 -> 67.5 world/s.
		assert_float(shot.Velocity.length()).is_equal_approx(67.5, 0.05)
		assert_float(shot.Velocity.dot(forward)).is_greater(60.0)
	var specials := _shot616s()
	assert_int(specials.size()).override_failure_message(
		"Vortex Beater 7th-volley rule should spawn Projectile 616 at ai[0]=0 start").is_equal(1)
	if specials.size() == 1:
		var s = specials[0]
		assert_int(int(s.ProjectileId)).is_equal(616)
		assert_str(str(s.SpriteName)).is_equal("Projectile_616")
		assert_int(int(s.ExtraUpdates)).is_equal(2)
		assert_int(int(s.MaxUpdates)).is_equal(3)
		assert_int(int(s.TimeLeftUpdates)).is_equal(270)
		assert_float(float(s.LifeSeconds)).is_equal_approx(1.5, 0.005)
		assert_int(int(s.PierceRemaining)).is_equal(1)
		assert_int(int(s.Damage)).is_equal(77) # 57 + 20
		assert_float(float(s.Knockback)).is_equal_approx(5.0, 0.02) # 4 * 1.25
		assert_float(s.Velocity.length()).is_equal_approx(45.0, 0.05) # 8 * 3 * 1.875
		assert_float(s.Velocity.dot(forward)).is_greater(35.0)
		assert_bool(bool(s.ExplodeOnDeath)).is_true()
		assert_float(float(s.ExplosionRadius)).is_equal_approx(1.25, 0.001)
		assert_bool(bool(s.Homing)).is_true()
		assert_int(int(s.HomingDelayUpdates)).is_equal(20)
		assert_float(float(s.HomingRangePx)).is_equal_approx(800.0, 0.01)
		assert_float(float(s.HomingHoldRangePx)).is_equal_approx(1000.0, 0.01)
		assert_int(int(s.HomingBlend)).is_equal(8)
	# Musket Ball consumption respects 2/3 save chance (49 or 50 left).
	var left := int(player.CountInventoryItem("MusketBall"))
	assert_bool(left == 49 or left == 50).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_vortex_beater_special_bullets_endless_and_ammo_slot_priority() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# Pick a non-special initial phase (5 -> first volley ai0=6, /5=1) so only main shots spawn.
	player.VortexBeaterInitialAi0OverrideForTest = 5
	# Crystal Bullet -> Projectile 89, damage 50+9=59, speed (14+5)*2*1.875=71.25.
	await _clear_combat()
	await _use_weapon(player, "CrystalBullet", 50)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	var crystal := _shots(89)
	assert_int(crystal.size()).override_failure_message(
		"Vortex Beater should fire Crystal Bullet Projectile 89").is_equal(1)
	if crystal.size() == 1:
		assert_str(str(crystal[0].SpriteName)).is_equal("Projectile_89")
		assert_int(int(crystal[0].Damage)).is_equal(59)
		assert_float(crystal[0].Velocity.length()).is_equal_approx(71.25, 0.06)
		assert_float(crystal[0].Velocity.dot(forward)).is_greater(65.0)
	# Venom Bullet -> Projectile 283, damage 50+15=65, speed (14+5.3)*3*1.875=108.5625.
	await _clear_combat()
	await _use_weapon(player, "VenomBullet", 50)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	var venom := _shots(283)
	assert_int(venom.size()).is_equal(1)
	if venom.size() == 1:
		assert_str(str(venom[0].SpriteName)).is_equal("Projectile_283")
		assert_int(int(venom[0].Damage)).is_equal(65)
		assert_float(venom[0].Velocity.length()).is_equal_approx(108.5625, 0.1)
	# Nano Bullet applies PickAmmo 1.25x: int((50+10)*1.25)=75, speed (14+4.6)*3*1.875=104.625.
	await _clear_combat()
	await _use_weapon(player, "NanoBullet", 50)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	var nano := _shots(285)
	assert_int(nano.size()).is_equal(1)
	if nano.size() == 1:
		assert_int(int(nano[0].Damage)).override_failure_message(
			"Vortex Beater + Nano Bullet should be int(60*1.25)=75, got %d" % int(nano[0].Damage)).is_equal(75)
		assert_float(nano[0].Velocity.length()).is_equal_approx(104.625, 0.1)
	# Moonlord Bullet -> Projectile 638, damage 70, speed (14+2)*6*1.875=180.
	await _clear_combat()
	await _use_weapon(player, "MoonlordBullet", 50)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	var moon := _shots(638)
	assert_int(moon.size()).is_equal(1)
	if moon.size() == 1:
		assert_int(int(moon[0].Damage)).is_equal(70)
		assert_float(moon[0].Velocity.length()).is_equal_approx(180.0, 0.2)
		assert_int(int(moon[0].PierceRemaining)).is_equal(-1)
	# Endless Musket Pouch never consumed, fires Projectile 14.
	await _clear_combat()
	await _use_weapon(player, "EndlessMusketPouch", 1)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	assert_int(int(player.CountInventoryItem("EndlessMusketPouch"))).is_equal(1)
	assert_int(_shots(14).size()).is_equal(1)
	# Ammo slot bullet takes priority over main inventory.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("VortexBeater", 1)
	player.GiveItem("MusketBall", 5)
	player.SetAmmoSlotForTest(0, "CrystalBullet", 5, 0)
	assert_bool(player.SelectItemById("VortexBeater")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	assert_int(_shots(89).size()).is_equal(1)
	var slot_left := int(player.GetSpecialRangedAmmoSlotAmountForTest(0))
	assert_bool(slot_left == 4 or slot_left == 5).override_failure_message(
		"Ammo-slot CrystalBullet should be consumed or saved (4 or 5), got %d" % slot_left).is_true()
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(5)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_vortex_beater_hold_cadence_lease_and_special_bullet_debuff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	player.VortexBeaterInitialAi0OverrideForTest = 0
	# Hold simulation: first use then refresh every 20 ticks (item useTime);
	# held Projectile 615 fires every 5 updates and expires ~21 ticks after release.
	await _clear_combat()
	await _use_weapon(player, "MusketBall", 100)
	player.UseSelectedItem()
	var first_held := _held_nodes()
	assert_int(first_held.size()).is_equal(1)
	var held_node = first_held[0] if first_held.size() == 1 else null
	var volleys_before := int(player.VortexBeaterVolleysFired)
	var specials_before := int(player.VortexBeaterSpecialShotsSpawned)
	var main_before := int(player.VortexBeaterMainShotsSpawned)
	for frame in range(120):
		if frame > 0 and frame % 20 == 0:
			player.ResetUseCooldownForTest()
			player.UseSelectedItem()
			var held_now := _held_nodes()
			assert_int(held_now.size()).is_equal(1)
			if held_node != null and held_now.size() == 1:
				assert_object(held_now[0]).is_same(held_node)
		await get_tree().physics_frame
	var volleys := int(player.VortexBeaterVolleysFired) - volleys_before
	var main_shots := int(player.VortexBeaterMainShotsSpawned) - main_before
	var special_shots := int(player.VortexBeaterSpecialShotsSpawned) - specials_before
	assert_int(volleys).override_failure_message(
		"Vortex Beater hold should fire multiple 5-tick volleys, got %d" % volleys).is_greater_equal(23)
	assert_int(main_shots).is_equal(volleys)
	assert_int(special_shots).override_failure_message(
		"Vortex Beater special 616 should fire every 7th volley (4 in 24 volleys), got %d" % special_shots).is_greater_equal(4)
	var consumed := 100 - int(player.CountInventoryItem("MusketBall"))
	assert_int(consumed).override_failure_message(
		"Vortex Beater 2/3 ammo save should consume between 1 and 20 of %d volleys, got %d" % [volleys, consumed]).is_between(1, 20)
	# Release: no refresh for >21 ticks; held 615 expires and stops firing.
	await _clear_combat()
	await _use_weapon(player, "MusketBall", 50)
	player.VortexBeaterInitialAi0OverrideForTest = 5
	player.UseSelectedItem()
	for _i in range(6):
		await get_tree().physics_frame
	assert_int(_held_nodes().size()).is_equal(1)
	for _i in range(30):
		await get_tree().physics_frame
	assert_int(_held_nodes().size()).override_failure_message(
		"Vortex Beater held Projectile 615 should expire ~21 ticks after release").is_equal(0)
	var volleys_after_release := int(player.VortexBeaterVolleysFired)
	for _i in range(12):
		await get_tree().physics_frame
	assert_int(int(player.VortexBeaterVolleysFired)).override_failure_message(
		"Vortex Beater must stop firing after held 615 expires").is_equal(volleys_after_release)
	# Special bullet integration: Venom Bullet main shot applies Venom+PotentAcid.
	await _clear_combat()
	player.VortexBeaterInitialAi0OverrideForTest = 5
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_weapon(player, "VenomBullet", 50)
	player.UseSelectedItem()
	var hp_before := int(dummy.Health.CurrentHealth)
	var hit := false
	for _i in range(90):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before or bool(dummy.HasDebuff("Venom")):
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Vortex Beater Venom Bullet should hit dummy").is_true()
	if hit:
		assert_bool(bool(dummy.HasDebuff("Venom"))).is_true()
		assert_bool(bool(dummy.HasDebuff("PotentAcid"))).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_vortex_beater_616_homing_and_80px_explosion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	await _clear_combat()
	player.VortexBeaterInitialAi0OverrideForTest = 0
	# Place a target off-axis within 800px homing range (6 + 4 forward, right)
	# plus a second dummy within the 80x80px blast and a far dummy outside it.
	var target_pos := cam.global_position + forward * 7.0 + right * 4.0 - Vector3.UP * 0.7
	var target = _spawn_dummy(world, target_pos)
	var blast_neighbor = _spawn_dummy(world, target_pos + right * 0.9)
	var far_dummy = _spawn_dummy(world, target_pos + right * 4.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var target_hp := int(target.Health.CurrentHealth)
	var neighbor_hp := int(blast_neighbor.Health.CurrentHealth)
	var far_hp := int(far_dummy.Health.CurrentHealth)
	await _use_weapon(player, "MusketBall", 50)
	player.UseSelectedItem()
	var specials := []
	for _i in range(90):
		await get_tree().physics_frame
		specials = _shot616s()
		if int(target.Health.CurrentHealth) < target_hp:
			break
		if specials.size() == 0 and _shot616s().size() == 0 and _shots().size() == 0:
			# 616 may have exploded and freed already; stop waiting on target damage.
			pass
	assert_int(int(target.Health.CurrentHealth)).override_failure_message(
		"Vortex Beater Projectile 616 should home onto off-axis dummy and hit it").is_less(target_hp)
	assert_int(int(blast_neighbor.Health.CurrentHealth)).override_failure_message(
		"Projectile 616 80x80px explosion must damage a dummy 0.9 units away").is_less(neighbor_hp)
	assert_int(int(far_dummy.Health.CurrentHealth)).override_failure_message(
		"Projectile 616 1.25-radius explosion must not damage a dummy 4.9 units away").is_equal(far_hp)
	if specials.size() > 0:
		var s = specials[0]
		assert_int(int(s.ProjectileId)).is_equal(616)
		assert_bool(bool(s.Homing)).is_true()
		assert_float(float(s.ExplosionRadius)).is_equal_approx(1.25, 0.001)
	await _clear_combat()
	await Helper.dispose_world(self, world)
