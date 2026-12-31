class_name TestLegacyBulletGuns
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 legacy Bullet-ammo weapons now routed through special bullet ammo:
# SDMG (1553), Chain Gun (1929), Pew-matic Horn (5117), Xenopopper (2797).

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
	for group_name in ["special_ammo_projectile", "special_gun_projectile",
			"special_arrow_projectile", "xenopopper_bubble", "ranged_projectile",
			"arrow_projectile", "crystal_shard_projectile", "dropped_item",
			"vanilla_dust", "confetti_dust", "moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _use_weapon(player: CharacterBody3D, item_id: String, ammo_id: String = "",
		ammo_count: int = 50, use_ammo_slot: bool = false) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem(item_id, 1)
	if use_ammo_slot and ammo_id != "":
		player.SetAmmoSlotForTest(0, ammo_id, ammo_count, 0)
	elif ammo_id != "":
		player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _projectiles(projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("ranged_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		var finished_value = node.get("Finished")
		if finished_value != null and bool(finished_value):
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn legacy bullet test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
	return dummy

func test_sdmg_accepts_any_bullet_and_applies_special_projectiles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# No bullet ammo: SDMG sets its 5-tick cooldown and does not fire.
	await _clear_combat()
	await _use_weapon(player, "SDMG")
	player.UseSelectedItem()
	assert_int(_projectiles().size()).override_failure_message(
		"SDMG must not fire without Bullet ammo").is_equal(0)
	assert_float(float(player.UseCooldownRemaining)).is_equal_approx(5.0 / 60.0, 0.006)
	# Musket Ball -> Projectile 14, damage 85+7=92, vanilla speed 16 px/tick
	# (extraUpdates 1 -> 60 world/s), tiny spread ±40*0.005 px/tick.
	await _clear_combat()
	await _use_weapon(player, "SDMG", "MusketBall", 50)
	player.UseSelectedItem()
	var bullets := _projectiles(14)
	assert_int(bullets.size()).is_equal(1)
	if bullets.size() == 1:
		var b = bullets[0]
		assert_str(str(b.SpriteName)).is_equal("Projectile_14")
		assert_int(int(b.SpriteFrames)).is_equal(1)
		assert_int(int(b.Damage)).is_equal(92)
		assert_int(int(b.PierceRemaining)).is_equal(1)
		assert_int(int(b.ExtraUpdates)).is_equal(1)
		assert_int(int(b.CritChance)).is_greater_equal(10)
		assert_float(b.Velocity.dot(forward)).is_equal_approx(60.0, 1.0)
		assert_float(float(b.Velocity.length())).is_between(59.0, 61.0)
	# Crystal Bullet -> Projectile 89 at +5 shootSpeed (12+5=17 px/tick -> 63.75),
	# damage 85+9=94 and shatters into 2 Crystal Shards on death.
	await _clear_combat()
	await _use_weapon(player, "SDMG", "CrystalBullet", 50)
	player.UseSelectedItem()
	var crystal := _projectiles(89)
	assert_int(crystal.size()).override_failure_message(
		"SDMG should fire Crystal Bullet Projectile 89").is_equal(1)
	if crystal.size() == 1:
		assert_str(str(crystal[0].SpriteName)).is_equal("Projectile_89")
		assert_int(int(crystal[0].Damage)).is_equal(94)
		assert_float(crystal[0].Velocity.dot(forward)).is_equal_approx(63.75, 1.0)
	# Silver Bullet -> 981 damage 85+9=94, speed (12+4.5)=16.5 -> 61.875.
	await _clear_combat()
	await _use_weapon(player, "SDMG", "SilverBullet", 50)
	player.UseSelectedItem()
	var silver := _projectiles(981)
	assert_int(silver.size()).is_equal(1)
	if silver.size() == 1:
		assert_str(str(silver[0].SpriteName)).is_equal("Projectile_981")
		assert_int(int(silver[0].Damage)).is_equal(94)
		assert_float(silver[0].Velocity.dot(forward)).is_equal_approx(61.875, 1.0)
	# Nano Bullet applies PickAmmo 1.25x on total (85+10)*1.25=118.
	await _clear_combat()
	await _use_weapon(player, "SDMG", "NanoBullet", 50)
	player.UseSelectedItem()
	var nano := _projectiles(285)
	assert_int(nano.size()).is_equal(1)
	if nano.size() == 1:
		assert_int(int(nano[0].Damage)).override_failure_message(
			"SDMG + Nano Bullet should be int((85+10)*1.25)=118, got %d" % int(nano[0].Damage)).is_equal(118)
		# Nano Bullet Projectile 285 has extraUpdates=2 (MaxUpdates 3):
		# (12+4.6) px/update * 3 * 1.875 = 93.375 world/s.
		assert_float(nano[0].Velocity.dot(forward)).override_failure_message(
			"SDMG Nano Bullet speed expected 93.375, got %.3f" % nano[0].Velocity.dot(forward)).is_equal_approx(93.375, 1.0)
	# Endless Musket Pouch is never consumed and fires Projectile 14.
	await _clear_combat()
	await _use_weapon(player, "SDMG", "EndlessMusketPouch", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessMusketPouch"))).is_equal(1)
	assert_int(_projectiles(14).size()).is_equal(1)
	# Vanilla 2/3 ammo save chance occurs over 60 shots.
	await _clear_combat()
	await _use_weapon(player, "SDMG", "MusketBall", 100)
	for _i in range(60):
		player.UseSelectedItem()
	var consumed := 100 - int(player.CountInventoryItem("MusketBall"))
	assert_int(consumed).override_failure_message(
		"SDMG 2/3 ammo save should consume between 2 and 58 of 60 shots, consumed %d" % consumed).is_between(2, 58)
	assert_int(_projectiles(14).size()).is_equal(60)
	# Ammo slots take priority over main inventory bullets.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("SDMG", 1)
	player.GiveItem("SilverBullet", 5)
	player.SetAmmoSlotForTest(0, "CrystalBullet", 5, 0)
	assert_bool(player.SelectItemById("SDMG")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_projectiles(89).size()).is_equal(1)
	var slot_left := int(player.GetSpecialRangedAmmoSlotAmountForTest(0))
	assert_bool(slot_left == 4 or slot_left == 5).override_failure_message(
		"SDMG 2/3 ammo save should leave 4 or 5 CrystalBullet in ammo slot, got %d" % slot_left).is_true()
	assert_int(int(player.CountInventoryItem("SilverBullet"))).is_equal(5)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_chain_gun_special_bullets_spread_save_and_speed() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# Musket Ball -> Projectile 14 damage 38+7=45, vanilla 14+4=18 px/update
	# (extraUpdates 1 -> 67.5 world/s), 4-tick use cooldown clamp 0.08.
	await _clear_combat()
	await _use_weapon(player, "ChainGun", "MusketBall", 50)
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).is_equal_approx(4.0 / 60.0, 0.006)
	var bullets := _projectiles(14)
	assert_int(bullets.size()).is_equal(1)
	if bullets.size() == 1:
		var b = bullets[0]
		assert_str(str(b.SpriteName)).is_equal("Projectile_14")
		assert_int(int(b.Damage)).is_equal(45)
		assert_float(b.Velocity.dot(forward)).is_equal_approx(67.5, 10.5)
		assert_float(float(b.Velocity.length())).is_between(67.0, 71.0)
	# Chain Gun spread has pre ±50*0.03 + post ±40*0.03 px/tick per axis:
	# across 30 shots lateral velocity must vary visibly.
	await _clear_combat()
	await _use_weapon(player, "ChainGun", "MusketBall", 200)
	for _i in range(30):
		player.UseSelectedItem()
	var max_lateral := 0.0
	var sum_fwd := 0.0
	var shots := _projectiles(14)
	assert_int(shots.size()).is_equal(30)
	for proj in shots:
		var v: Vector3 = proj.Velocity
		var fwd := v.dot(forward)
		sum_fwd += fwd
		var lateral := (v - forward * fwd).length()
		if lateral > max_lateral:
			max_lateral = lateral
	assert_float(max_lateral).override_failure_message(
		"ChainGun dual ±50*0.03 + ±40*0.03 spread must produce lateral velocity").is_greater(4.0)
	assert_float(sum_fwd / 30.0).override_failure_message(
		"ChainGun average forward speed should center on 67.5, got %.3f" % (sum_fwd / 30.0)).is_equal_approx(67.5, 5.0)
	# Venom Bullet -> Projectile 283 damage 38+15=53, special debuff applied on hit.
	await _clear_combat()
	await _use_weapon(player, "ChainGun", "VenomBullet", 50)
	player.UseSelectedItem()
	var venom := _projectiles(283)
	assert_int(venom.size()).is_equal(1)
	if venom.size() == 1:
		assert_str(str(venom[0].SpriteName)).is_equal("Projectile_283")
		assert_int(int(venom[0].Damage)).is_equal(53)
		# Venom Bullet Projectile 283 extraUpdates=2 (MaxUpdates 3):
		# (14+5.3) px/update * 3 * 1.875 = 108.5625 world/s (spread is lateral only).
		assert_float(venom[0].Velocity.dot(forward)).override_failure_message(
			"ChainGun Venom Bullet speed expected 108.5625, got %.3f" % venom[0].Velocity.dot(forward)).is_equal_approx(108.5625, 0.01)
	# Endless Musket Pouch never consumed.
	await _clear_combat()
	await _use_weapon(player, "ChainGun", "EndlessMusketPouch", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessMusketPouch"))).is_equal(1)
	assert_int(_projectiles(14).size()).is_equal(1)
	# 2/3 ammo save over 60 shots.
	await _clear_combat()
	await _use_weapon(player, "ChainGun", "MusketBall", 100)
	for _i in range(60):
		player.UseSelectedItem()
	var consumed := 100 - int(player.CountInventoryItem("MusketBall"))
	assert_int(consumed).override_failure_message(
		"ChainGun 2/3 ammo save should consume between 2 and 58 of 60 shots, consumed %d" % consumed).is_between(2, 58)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_pewmatic_horn_accepts_any_bullet_and_keeps_projectile_968() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# Musket Ball -> forced Projectile 968 24-frame sprite, damage 20+7=27,
	# speed 14+4=18 px/tick -> 33.75 world/s, cooldown 15/60=0.25s.
	await _clear_combat()
	await _use_weapon(player, "PewMaticHorn", "MusketBall", 50)
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).is_equal_approx(15.0 / 60.0, 0.006)
	var shots := _projectiles()
	assert_int(shots.size()).is_equal(1)
	if shots.size() == 1:
		var s = shots[0]
		assert_str(str(s.SpriteName)).is_equal("Projectile_968")
		assert_int(int(s.SpriteFrames)).is_equal(24)
		assert_int(int(s.Damage)).is_equal(27)
		assert_object(s.get_node_or_null("BulletSprite")).is_not_null()
		assert_float(s.Velocity.dot(forward)).is_equal_approx(33.75, 2.5)
		assert_float(float(s.Velocity.length())).is_between(33.0, 36.0)
	# Crystal Bullet -> still Projectile 968, damage 20+9=29, +5 speed (19 px/tick=35.625).
	await _clear_combat()
	await _use_weapon(player, "PewMaticHorn", "CrystalBullet", 50)
	player.UseSelectedItem()
	var crystals := _projectiles()
	assert_int(crystals.size()).is_equal(1)
	if crystals.size() == 1:
		assert_str(str(crystals[0].SpriteName)).is_equal("Projectile_968")
		assert_int(int(crystals[0].Damage)).is_equal(29)
		assert_float(crystals[0].Velocity.dot(forward)).is_equal_approx(35.625, 2.5)
	# Nano Bullet applies PickAmmo 1.25x: int((20+10)*1.25)=37, +4.6 speed (18.6 px/tick=34.875).
	await _clear_combat()
	await _use_weapon(player, "PewMaticHorn", "NanoBullet", 50)
	player.UseSelectedItem()
	var nano := _projectiles()
	assert_int(nano.size()).is_equal(1)
	if nano.size() == 1:
		assert_str(str(nano[0].SpriteName)).is_equal("Projectile_968")
		assert_int(int(nano[0].Damage)).override_failure_message(
			"Pew-matic Horn + Nano Bullet damage should be int((20+10)*1.25)=37, got %d" % int(nano[0].Damage)).is_equal(37)
		assert_float(nano[0].Velocity.dot(forward)).is_equal_approx(34.875, 2.5)
	# Endless Musket Pouch never consumed.
	await _clear_combat()
	await _use_weapon(player, "PewMaticHorn", "EndlessMusketPouch", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessMusketPouch"))).is_equal(1)
	assert_int(_projectiles().size()).is_equal(1)
	# Ammo slot bullet must be accepted and take priority.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("PewMaticHorn", 1)
	player.GiveItem("MusketBall", 5)
	player.SetAmmoSlotForTest(0, "SilverBullet", 5, 0)
	assert_bool(player.SelectItemById("PewMaticHorn")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var slot_shots := _projectiles()
	assert_int(slot_shots.size()).is_equal(1)
	if slot_shots.size() == 1:
		assert_int(int(slot_shots[0].Damage)).is_equal(29)
	assert_int(int(player.GetSpecialRangedAmmoSlotAmountForTest(0))).is_equal(4)
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(5)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_xenopopper_bubbles_burst_special_bullets_and_debuffs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# Venom Bullet -> bubble damage 45+15=60, ammo projectile 283, burst speed
	# (12+5.3)=17.3 px/update with Projectile 283 extraUpdates 2 (MaxUpdates 3)
	# -> 97.3125 world/s.
	await _clear_combat()
	await _use_weapon(player, "Xenopopper", "VenomBullet", 50)
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).is_greater(0.3)
	var bubbles: Array = []
	for node in get_tree().get_nodes_in_group("xenopopper_bubble"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			bubbles.append(node)
	assert_int(bubbles.size()).override_failure_message(
		"Xenopopper should spawn 4 or 5 Projectile 444 bubbles").is_between(4, 5)
	var expected := bubbles.size()
	for bubble in bubbles:
		assert_int(int(bubble.Damage)).is_equal(60)
		assert_int(int(bubble.AmmoProjectileId)).is_equal(283)
		assert_float(float(bubble.BulletSpeed)).is_equal_approx(97.3125, 0.05)
	var seen_bullets := {}
	var captured_bullet: Node = null
	for _i in range(180):
		await get_tree().physics_frame
		for node in get_tree().get_nodes_in_group("special_ammo_projectile"):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				if int(node.ProjectileId) == 283 and str(node.SourceItemId) == "Xenopopper":
					seen_bullets[node.get_instance_id()] = true
					if captured_bullet == null:
						captured_bullet = node
						# Freeze one burst shot so we can stage the Venom debuff hit
						# deterministically despite the fan-out from the bubbles.
						node.set_physics_process(false)
		if seen_bullets.size() >= expected and get_tree().get_nodes_in_group("xenopopper_bubble").size() == 0:
			break
	assert_int(seen_bullets.size()).override_failure_message(
		"Xenopopper bubbles should burst into %d Projectile 283 Venom Bullet shots, saw %d" % [
			expected, seen_bullets.size()]).is_equal(expected)
	assert_object(captured_bullet).is_not_null()
	if captured_bullet != null and is_instance_valid(captured_bullet):
		assert_int(int(captured_bullet.Damage)).is_equal(60)
		assert_float(float(captured_bullet.Velocity.length())).is_equal_approx(97.3125, 0.05)
		# Stage a dummy overlapping the next substep so the burst projectile's
		# StatusNPC Venom/PotentAcid on-hit path is verified.
		var staged_dummy = _spawn_dummy(world,
			captured_bullet.global_position - Vector3.UP * 0.7)
		await get_tree().physics_frame
		captured_bullet.set_physics_process(true)
		var applied := false
		for _i in range(30):
			await get_tree().physics_frame
			if bool(staged_dummy.HasDebuff("Venom")):
				applied = true
				break
		assert_bool(applied).override_failure_message(
			"Xenopopper Venom Bullet burst should apply Venom on hit").is_true()
		if applied:
			assert_bool(bool(staged_dummy.HasDebuff("PotentAcid"))).is_true()
			assert_float(float(staged_dummy.GetDebuffRemaining("Venom"))).is_equal_approx(10.0, 0.1)
			assert_float(float(staged_dummy.GetDebuffRemaining("PotentAcid"))).is_equal_approx(2.0, 0.1)
		if staged_dummy != null and is_instance_valid(staged_dummy):
			staged_dummy.queue_free()
		await get_tree().process_frame
	# Crystal Bullet bubbles -> 89 shards effect: burst projectiles are Projectile 89.
	await _clear_combat()
	await _use_weapon(player, "Xenopopper", "CrystalBullet", 50)
	player.UseSelectedItem()
	var crystal_bubbles := 0
	for node in get_tree().get_nodes_in_group("xenopopper_bubble"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			crystal_bubbles += 1
			assert_int(int(node.AmmoProjectileId)).is_equal(89)
			assert_int(int(node.Damage)).is_equal(54)
			assert_float(float(node.BulletSpeed)).is_equal_approx(63.75, 0.05)
	var crystal_bursts := 0
	for _i in range(150):
		await get_tree().physics_frame
		for node in get_tree().get_nodes_in_group("special_ammo_projectile"):
			if is_instance_valid(node) and not node.is_queued_for_deletion() and int(node.ProjectileId) == 89 and str(node.SourceItemId) == "Xenopopper":
				crystal_bursts += 1
		if crystal_bursts >= crystal_bubbles and get_tree().get_nodes_in_group("xenopopper_bubble").size() == 0:
			break
	assert_int(crystal_bursts).override_failure_message(
		"Xenopopper Crystal Bullet bubbles should burst into Projectile 89").is_greater_equal(crystal_bubbles)
	await _clear_combat()
	await Helper.dispose_world(self, world)
