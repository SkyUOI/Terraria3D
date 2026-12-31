class_name TestEndgameWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for endgame weapon fidelity (COM-07):
# - MusketBall / RocketI are proper Ammo items (7 / 40 ammo damage), MusketBall sold by Arms Dealer.
# - SDMG is a bullet gun: requires MusketBall ammo, fires fast Ranged projectiles, damage = 85 + 7 (x2 on crit).
# - Celebration Mk2 is a channeled rocket launcher: held Projectile_714 fires 715-718 rockets
#   every 8 ticks that explode for (50 + 40) Ranged damage in an AoE hitting multiple enemies.
# - Terrarian spawns an authentic Projectile_603 yoyo that flies out, deals Melee damage and returns.
# - Additional boss Magic weapons (LaserRifle, HeatRay, WaspGun, ...) cast with real mana specs and
#   PygmyStaff summons a Pygmy minion instead of melee swinging.


func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	return [world, player]


func _stage_sky_and_level_camera(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 24.0, -6.0)
	await get_tree().physics_frame
	await get_tree().process_frame
	var cam: Camera3D = get_tree().root.get_camera_3d()
	assert_object(cam).override_failure_message("Active player camera missing").is_not_null()
	if cam != null:
		cam.rotation = Vector3(0.0, cam.rotation.y, 0.0)
		await get_tree().process_frame
	return cam


func _spawn_dummy(world: Node, pos: Vector3) -> Node:
	var target = world.SpawnManager.SpawnLunarEnemy("VortexHornet", pos, "VortexPillar")
	if target != null:
		target.set_physics_process(false)
		target.global_position = pos
		target.Health.MaxHealth = 5000
		target.Health.CurrentHealth = 5000
	return target


func _use_item(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message("Could not select " + item_id).is_true()
	player.UseSelectedItem()


func test_ammo_items_are_registered_and_selectable() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.GiveItem("MusketBall", 10)
	player.GiveItem("RocketI", 5)
	assert_bool(player.SelectItemById("MusketBall")).override_failure_message("MusketBall item missing").is_true()
	player.ClearMainInventory()
	player.GiveItem("RocketI", 5)
	assert_bool(player.SelectItemById("RocketI")).override_failure_message("RocketI item missing").is_true()
	await Helper.dispose_world(self, world)


func test_sdmg_requires_musket_balls_and_fires_ranged_bullets() -> void:
	Engine.time_scale = 2.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage_sky_and_level_camera(player)
	if cam == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	var forward: Vector3 = -cam.global_basis.z.normalized()
	var hit_point: Vector3 = cam.global_position + forward * 5.0
	var target = _spawn_dummy(world, hit_point)
	assert_object(target).is_not_null()
	if target == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return

	# No ammo -> nothing fires and no bullet is created.
	player.ClearMainInventory()
	_use_item(player, "SDMG")
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("ranged_projectile").size()).is_equal(0)
	await get_tree().create_timer(0.15).timeout

	# Supply Musket Ball ammo and fire at the lined-up enemy.
	player.GiveItem("MusketBall", 5)
	assert_bool(player.SelectItemById("SDMG")).is_true()
	player.UseSelectedItem()
	# Read metadata immediately: under slow headless frames multiple physics ticks can pass
	# before the next process_frame, letting the fast bullet hit and despawn first.
	var bullets := get_tree().get_nodes_in_group("ranged_projectile")
	assert_int(bullets.size()).override_failure_message("SDMG did not spawn a ranged projectile").is_equal(1)
	if bullets.size() == 1:
		var bullet = bullets[0]
		var dmg: int = int(bullet.Damage)
		assert_bool(dmg == 92 or dmg == 184).override_failure_message(
			"SDMG bullet damage should be (85 + 7) = 92 or crit 184, got %d" % dmg).is_true()
		assert_str(str(bullet.SpriteName)).is_equal("Projectile_14")
		assert_int(int(bullet.SpriteFrames)).is_equal(1)
		assert_bool(float(bullet.ExplosionRadius) <= 0.001).is_true()
	# SDMG has a 2/3 chance not to consume ammo; at most one ball may be consumed.
	var balls_after: int = int(player.CountInventoryItem("MusketBall"))
	assert_bool(balls_after >= 4 and balls_after <= 5).override_failure_message(
		"MusketBall count should be 4 or 5 after one SDMG shot, got %d" % balls_after).is_true()

	var before: int = target.Health.CurrentHealth
	var deadline_frame: int = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline_frame and target.Health.CurrentHealth == before:
		await get_tree().physics_frame
	var dealt := before - int(target.Health.CurrentHealth)
	# 92 ranged damage rolls vanilla ±15% DamageVar, then target defense reduces
	# half its value (critical hits double the post-defense result).
	var sdm_min_hit := maxi(1, int(round(92.0 * 0.85)) - int(int(target.Health.Defense) * 0.5))
	assert_int(dealt).override_failure_message(
		"SDMG bullet damage out of vanilla range: %d (min %d)" % [dealt, sdm_min_hit]).is_greater_equal(sdm_min_hit)

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_celebration_mk2_fires_authentic_rockets_with_aoe() -> void:
	Engine.time_scale = 2.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage_sky_and_level_camera(player)
	if cam == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	var forward: Vector3 = -cam.global_basis.z.normalized()
	var right: Vector3 = cam.global_basis.x.normalized()
	var center: Vector3 = cam.global_position + forward * 4.5
	var target_a = _spawn_dummy(world, center)
	var target_b = _spawn_dummy(world, center + right * 0.8)
	assert_object(target_a).is_not_null()
	assert_object(target_b).is_not_null()
	if target_a == null or target_b == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	var before_a: int = target_a.Health.CurrentHealth
	var before_b: int = target_b.Health.CurrentHealth

	player.GiveItem("RocketI", 5)
	player.CelebrationForcedModeForTest = 0
	var rockets_before: int = int(player.CountInventoryItem("RocketI"))
	_use_item(player, "Celeb2")
	var held := get_tree().get_nodes_in_group("celebration_held_projectile")
	assert_int(held.size()).override_failure_message(
		"Celebration Mk2 should spawn held Projectile 714").is_equal(1)
	var rockets: Array = []
	var deadline_frame: int = Engine.get_physics_frames() + 60
	while Engine.get_physics_frames() < deadline_frame:
		await get_tree().physics_frame
		rockets.clear()
		for r in get_tree().get_nodes_in_group("celebration_rocket_projectile"):
			if is_instance_valid(r) and not r.is_queued_for_deletion() and not bool(r.Finished) and not bool(r.HasExploded):
				rockets.append(r)
		if rockets.size() > 0:
			break
	assert_int(rockets.size()).override_failure_message(
		"Celebration Mk2 held projectile should fire one rocket").is_equal(1)
	if rockets.size() == 1:
		var rocket = rockets[0]
		rocket.Crit = false
		rocket.CritChance = 0
		rocket.ApplyDamageVariance = false
		assert_int(int(rocket.ProjectileId)).is_between(715, 718)
		assert_int(int(rocket.Mode)).is_equal(0)
		assert_int(int(rocket.Damage)).is_equal(90)
		assert_float(float(rocket.ExplosionRadius)).is_greater(1.9)
		var rsprite = rocket.get_node_or_null("FestiveLauncherSprite")
		if rsprite != null:
			assert_bool(str(rsprite.SpriteName).begins_with("Projectile_71")).is_true()
	var rockets_after: int = int(player.CountInventoryItem("RocketI"))
	assert_bool(rockets_after >= rockets_before - 1 and rockets_after <= rockets_before).override_failure_message(
		"Celebration Mk2 50% ammo save should consume 0 or 1 RocketI").is_true()

	var saw_explosion := false
	deadline_frame = Engine.get_physics_frames() + 150
	while Engine.get_physics_frames() < deadline_frame:
		for r in get_tree().get_nodes_in_group("celebration_rocket_projectile"):
			if is_instance_valid(r) and not r.is_queued_for_deletion() and bool(r.HasExploded):
				saw_explosion = true
		if target_a.Health.CurrentHealth < before_a and target_b.Health.CurrentHealth < before_b and saw_explosion:
			break
		await get_tree().physics_frame
	assert_bool(saw_explosion).override_failure_message("Celebration rocket did not explode").is_true()
	assert_int(target_a.Health.CurrentHealth).override_failure_message("Rocket explosion missed primary target").is_less(before_a)
	assert_int(target_b.Health.CurrentHealth).override_failure_message("Rocket AoE explosion missed nearby second target").is_less(before_b)
	assert_int(before_a - int(target_a.Health.CurrentHealth)).override_failure_message("Rocket AoE damage too low").is_greater_equal(75)

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_terrarian_yoyo_hits_returns_and_uses_projectile_603_sprite() -> void:
	Engine.time_scale = 2.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage_sky_and_level_camera(player)
	if cam == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	var forward: Vector3 = -cam.global_basis.z
	forward.y = 0.0
	forward = forward.normalized()
	var target = _spawn_dummy(world, player.global_position + forward * 3.2 + Vector3(0.0, 0.3, 0.0))
	assert_object(target).is_not_null()
	if target == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	var before: int = target.Health.CurrentHealth

	_use_item(player, "Terrarian")
	var yoyos := get_tree().get_nodes_in_group("yoyo_projectile")
	assert_int(yoyos.size()).override_failure_message("Terrarian did not spawn a yoyo projectile").is_equal(1)
	var yoyo_valid := false
	var yoyo = null
	if yoyos.size() == 1:
		yoyo = yoyos[0]
		var ysprite = yoyo.get_node_or_null("YoyoSprite")
		if ysprite != null and str(ysprite.SpriteName) == "Projectile_603":
			yoyo_valid = true
	assert_bool(yoyo_valid).override_failure_message("Terrarian yoyo missing Projectile_603 sprite").is_true()

	var deadline_frame: int = Engine.get_physics_frames() + 120
	while Engine.get_physics_frames() < deadline_frame and target.Health.CurrentHealth == before:
		await get_tree().physics_frame
	assert_int(target.Health.CurrentHealth).override_failure_message("Terrarian yoyo did not damage the enemy").is_less(before)
	var dealt := before - int(target.Health.CurrentHealth)
	# 190 melee rolls vanilla ±15% DamageVar (162..218), then 20/2 defense -> 152..208.
	assert_int(dealt).override_failure_message("Terrarian yoyo damage too low: %d" % dealt).is_greater_equal(152)
	if is_instance_valid(yoyo):
		assert_int(int(yoyo.HitCount)).is_greater_equal(1)

	# Yoyo returns to the owner and despawns after its lifetime.
	var return_deadline: int = Engine.get_physics_frames() + 220
	while Engine.get_physics_frames() < return_deadline and get_tree().get_nodes_in_group("yoyo_projectile").size() > 0:
		await get_tree().physics_frame
	assert_int(get_tree().get_nodes_in_group("yoyo_projectile").size()).override_failure_message(
		"Terrarian yoyo did not return/despawn").is_equal(0)

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_boss_magic_weapon_specs_and_pygmy_staff_minion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ManaMax = 100
	player.Mana = 100
	assert_int(player.GetMagicManaCost("LaserRifle")).is_equal(8)
	assert_int(player.GetMagicManaCost("HeatRay")).is_equal(8)
	assert_int(player.GetMagicManaCost("WaspGun")).is_equal(10)
	assert_int(player.GetMagicManaCost("NettleBurst")).is_equal(12)
	assert_int(player.GetMagicManaCost("BeeGun")).is_equal(5)
	assert_int(player.GetMagicManaCost("StaffofEarth")).is_equal(18)
	assert_int(player.GetMagicManaCost("LeafBlower")).is_equal(5)
	# Hive Wand (Item 1129) is a vanilla tile wand, not a magic weapon.
	assert_int(player.GetMagicManaCost("HiveWand")).is_equal(-1)

	var mana_before: int = player.Mana
	_use_item(player, "LaserRifle")
	await get_tree().process_frame
	assert_int(player.Mana).override_failure_message("LaserRifle should consume 8 mana").is_equal(mana_before - 8)
	assert_int(get_tree().get_nodes_in_group("magic_projectile").size()).override_failure_message(
		"LaserRifle did not fire a magic projectile").is_equal(1)

	# Pygmy Staff is a summon weapon, not a generic melee swing.
	await get_tree().create_timer(0.2).timeout
	_use_item(player, "PygmyStaff")
	await get_tree().process_frame
	var pygmy_found := false
	for minion in get_tree().get_nodes_in_group("summon_minion"):
		if is_instance_valid(minion) and str(minion.MinionKind) == "Pygmy":
			pygmy_found = true
	assert_bool(pygmy_found).override_failure_message("PygmyStaff did not summon a Pygmy minion").is_true()

	await Helper.dispose_world(self, world)


func test_hive_wand_places_hive_block_and_consumes_hive() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var cell := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	tool.set_voxel(cell, 0)
	player.ClearMainInventory()
	player.GiveItem("HiveWand", 1)
	player.GiveItem("Hive", 2)
	assert_bool(player.SelectItemById("HiveWand")).is_true()
	assert_int(player.SelectedItemBaseDamage).is_equal(0)
	assert_bool(player.PlaceHiveBlockAt(cell)).override_failure_message(
		"HiveWand should place HiveBlock with Hive in inventory").is_true()
	assert_int(world.GetVoxelModel(cell)).is_not_equal(0)
	assert_int(int(player.CountInventoryItem("Hive"))).is_equal(1)
	# No Hive left: placement must fail without changing the world.
	tool.set_voxel(cell, 0)
	player.ClearMainInventory()
	player.GiveItem("HiveWand", 1)
	assert_bool(player.SelectItemById("HiveWand")).is_true()
	assert_bool(player.PlaceHiveBlockAt(cell)).override_failure_message(
		"HiveWand must require Hive to place HiveBlock").is_false()
	assert_int(world.GetVoxelModel(cell)).is_equal(0)
	await Helper.dispose_world(self, world)
