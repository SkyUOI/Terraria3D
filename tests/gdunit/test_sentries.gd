class_name TestSentries
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for Moon Lord sentry staves (COM-06):
# - MoonlordTurretStaff (Lunar Portal, projectile 641) and RainbowCrystalStaff
#   (Rainbow Crystal, projectile 643) summon sentries using separate sentry slots
#   (base 1 + Stardust Helmet +1), evicting the oldest above cap.
# - Sentries use Summon damage scaling and attack hostile enemies:
#   Lunar Portal sweeps a damaging laser beam, Rainbow Crystal fires three
#   Projectile_644 bolts that explode in an AoE burst.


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


func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipSelectedArmor(item_id)).override_failure_message("Equip failed: " + item_id).is_true()


func _use_staff(player: CharacterBody3D, item_id: String) -> bool:
	player.GiveItem(item_id, 1)
	var selected: bool = player.SelectItemById(item_id)
	assert_bool(selected).override_failure_message("Missing staff item: " + item_id).is_true()
	player.UseSelectedItem()
	return selected


func test_sentry_slots_and_staff_summoning_evict_oldest() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_int(player.MaxSentryCount).is_equal(1)

	_equip(player, "StardustHelmet")
	_equip(player, "StardustBreastplate")
	_equip(player, "StardustLeggings")
	await get_tree().process_frame
	assert_int(player.MaxSentryCount).is_equal(2)
	assert_bool(player.HasArmorSet("Stardust")).is_true()
	assert_int(player.ActiveSentryCount).is_equal(0)

	# First: Lunar Portal Staff -> 100 * 1.66 = 166 Summon damage.
	_use_staff(player, "MoonlordTurretStaff")
	await get_tree().process_frame
	assert_int(player.ActiveSentryCount).is_equal(1)
	assert_int(player.SentriesSummoned).is_equal(1)
	var sentries := get_tree().get_nodes_in_group("player_sentry")
	assert_int(sentries.size()).is_equal(1)
	var first = sentries[0]
	assert_str(first.SentryKind).is_equal("LunarPortal")
	assert_str(first.ItemId).is_equal("MoonlordTurretStaff")
	assert_int(first.BaseDamage).is_equal(166)
	var sprite = first.get_node_or_null("SentrySprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(sprite.SpriteName).is_equal("Projectile_641")
		assert_int(sprite.TotalFrames).is_equal(1)

	# Wait out the weapon use cooldown in real process time.
	await get_tree().create_timer(0.4).timeout
	_use_staff(player, "RainbowCrystalStaff")
	await get_tree().process_frame
	assert_int(player.ActiveSentryCount).is_equal(2)
	assert_int(player.SentriesSummoned).is_equal(2)
	sentries = get_tree().get_nodes_in_group("player_sentry")
	assert_int(sentries.size()).is_equal(2)
	var rainbow = null
	for s in sentries:
		if is_instance_valid(s) and s.SentryKind == "RainbowCrystal":
			rainbow = s
	assert_object(rainbow).override_failure_message("Rainbow Crystal sentry missing").is_not_null()
	if rainbow != null:
		assert_int(rainbow.BaseDamage).is_equal(215) # (int)(130 * 1.66) vanilla GetWeaponDamage truncation
		var r_sprite = rainbow.get_node_or_null("SentrySprite")
		assert_object(r_sprite).is_not_null()
		if r_sprite != null:
			assert_str(r_sprite.SpriteName).is_equal("Projectile_643")
			assert_int(r_sprite.TotalFrames).is_equal(8)

	# Third sentry exceeds the two-slot cap dominated by Stardust Helmet (+1).
	await get_tree().create_timer(0.4).timeout
	_use_staff(player, "MoonlordTurretStaff")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(player.ActiveSentryCount).is_equal(2)
	assert_int(player.SentriesSummoned).is_equal(3)
	assert_bool(is_instance_valid(first)).override_failure_message("Oldest sentry should be evicted above cap").is_false()

	# Removing the Stardust Helmet drops the cap back to 1; the next summon evicts both old sentries.
	_equip(player, "CopperHelmet")
	await get_tree().process_frame
	assert_int(player.MaxSentryCount).is_equal(1)
	await get_tree().create_timer(0.4).timeout
	_use_staff(player, "RainbowCrystalStaff")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(player.ActiveSentryCount).is_equal(1)
	assert_int(player.SentriesSummoned).is_equal(4)
	sentries = get_tree().get_nodes_in_group("player_sentry")
	assert_int(sentries.size()).is_equal(1)
	assert_str(sentries[0].SentryKind).is_equal("RainbowCrystal")
	# Breastplate + leggings still provide +4 minions and 44% summon damage, but no more sentries.
	assert_int(player.MaxSentryCount).is_equal(1)

	await Helper.dispose_world(self, world)


func test_lunar_portal_sentry_sweeps_laser_and_damages_enemy() -> void:
	Engine.time_scale = 3.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_use_staff(player, "MoonlordTurretStaff")
	await get_tree().process_frame
	assert_int(player.ActiveSentryCount).is_equal(1)
	var sentries := get_tree().get_nodes_in_group("player_sentry")
	assert_int(sentries.size()).is_equal(1)
	var sentry = sentries[0]
	var target = world.SpawnManager.SpawnLunarEnemy(
		"VortexHornet", sentry.global_position + Vector3(1.8, -0.3, 0.0), "VortexPillar")
	assert_object(target).is_not_null()
	if target == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	target.set_physics_process(false)
	target.Health.CurrentHealth = 5000
	var before: int = target.Health.CurrentHealth

	var saw_laser := false
	var valid_laser_visual := false
	var laser_hits := 0
	var deadline_frame: int = Engine.get_physics_frames() + 160
	while Engine.get_physics_frames() < deadline_frame and target.Health.CurrentHealth == before:
		for laser in get_tree().get_nodes_in_group("sentry_laser"):
			if is_instance_valid(laser) and not laser.is_queued_for_deletion():
				saw_laser = true
				if laser.find_child("BeamGlow", true, false) != null and laser.find_child("BeamCore", true, false) != null:
					valid_laser_visual = true
				laser_hits = maxi(laser_hits, int(laser.HitCount))
		await get_tree().physics_frame
	# Allow one more frame window to observe a live laser if damage landed on the first sweep.
	for _i in range(4):
		for laser in get_tree().get_nodes_in_group("sentry_laser"):
			if is_instance_valid(laser) and not laser.is_queued_for_deletion():
				saw_laser = true
				if laser.find_child("BeamGlow", true, false) != null and laser.find_child("BeamCore", true, false) != null:
					valid_laser_visual = true
				laser_hits = maxi(laser_hits, int(laser.HitCount))
		await get_tree().physics_frame

	assert_bool(saw_laser).override_failure_message("Lunar Portal sentry did not spawn a sweeping laser").is_true()
	assert_bool(valid_laser_visual).override_failure_message("Sentry laser beam meshes missing").is_true()
	assert_int(sentry.AttacksPerformed).override_failure_message("Portal sentry did not attack").is_greater_equal(1)
	assert_int(target.Health.CurrentHealth).override_failure_message(
		"Lunar Portal laser did not damage the nearby enemy").is_less(before)
	var dealt := before - int(target.Health.CurrentHealth)
	# 100 base * 1.0 summon, health 20 defense reduction = 10, vanilla ±15%
	# DamageVar -> 75..105 non-crit or 150..210 crit per hit.
	assert_int(dealt).override_failure_message("Lunar Portal laser damage out of vanilla range: %d" % dealt).is_greater_equal(75)
	assert_int(laser_hits).override_failure_message("Laser reported no hits").is_greater_equal(1)

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_rainbow_crystal_sentry_bolts_explode_for_aoe_summon_damage() -> void:
	Engine.time_scale = 3.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_equip(player, "StardustHelmet")
	_use_staff(player, "RainbowCrystalStaff")
	await get_tree().process_frame
	var sentries := get_tree().get_nodes_in_group("player_sentry")
	assert_int(sentries.size()).is_equal(1)
	var sentry = sentries[0]
	assert_str(sentry.SentryKind).is_equal("RainbowCrystal")
	var pos: Vector3 = sentry.global_position
	var target_a = world.SpawnManager.SpawnLunarEnemy("VortexHornet", pos + Vector3(3.0, -0.3, 0.0), "VortexPillar")
	var target_b = world.SpawnManager.SpawnLunarEnemy("VortexHornet", pos + Vector3(3.8, -0.3, 0.0), "VortexPillar")
	assert_object(target_a).is_not_null()
	assert_object(target_b).is_not_null()
	if target_a == null or target_b == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	for t in [target_a, target_b]:
		t.set_physics_process(false)
		t.Health.CurrentHealth = 5000
	var before_a: int = target_a.Health.CurrentHealth
	var before_b: int = target_b.Health.CurrentHealth

	var saw_bolt := false
	var valid_bolt_sprite := false
	var saw_explosion := false
	var bolt_hits := 0
	var deadline_frame: int = Engine.get_physics_frames() + 180
	while Engine.get_physics_frames() < deadline_frame and (target_a.Health.CurrentHealth == before_a or target_b.Health.CurrentHealth == before_b):
		for bolt in get_tree().get_nodes_in_group("sentry_bolt"):
			if is_instance_valid(bolt) and not bolt.is_queued_for_deletion():
				saw_bolt = true
				if bool(bolt.HasExploded):
					saw_explosion = true
				bolt_hits = maxi(bolt_hits, int(bolt.HitCount))
				var bsprite = bolt.get_node_or_null("BoltSprite")
				if bsprite != null and str(bsprite.SpriteName) == "Projectile_644" and int(bsprite.TotalFrames) == 1:
					valid_bolt_sprite = true
		await get_tree().physics_frame
	for _i in range(4):
		for bolt in get_tree().get_nodes_in_group("sentry_bolt"):
			if is_instance_valid(bolt) and not bolt.is_queued_for_deletion():
				saw_bolt = true
				if bool(bolt.HasExploded):
					saw_explosion = true
				bolt_hits = maxi(bolt_hits, int(bolt.HitCount))
				var bsprite = bolt.get_node_or_null("BoltSprite")
				if bsprite != null and str(bsprite.SpriteName) == "Projectile_644" and int(bsprite.TotalFrames) == 1:
					valid_bolt_sprite = true
		await get_tree().physics_frame

	assert_bool(saw_bolt).override_failure_message("Rainbow Crystal sentry did not spawn bolts").is_true()
	assert_bool(valid_bolt_sprite).override_failure_message("Projectile_644 bolt sprite missing").is_true()
	assert_bool(saw_explosion).override_failure_message("Rainbow Crystal bolts did not explode").is_true()
	assert_int(sentry.AttacksPerformed).override_failure_message("Rainbow Crystal sentry did not attack").is_greater_equal(1)
	# Rainbow Crystal deals (int)(130 * 1.22) = 158 (Stardust Helmet) before defense 20/2 = 149+.
	assert_int(target_a.Health.CurrentHealth).override_failure_message("Rainbow Crystal bolt missed primary target").is_less(before_a)
	assert_int(target_b.Health.CurrentHealth).override_failure_message("Rainbow Crystal AoE burst missed nearby second target").is_less(before_b)
	assert_int(bolt_hits).override_failure_message("Rainbow Crystal bolt reported no hits").is_greater_equal(1)
	assert_int(sentry.BaseDamage).is_equal(158) # (int)(130 * 1.22) Stardust Helmet

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_sentry_lifetime_is_vanilla_600_seconds_and_expires() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_use_staff(player, "MoonlordTurretStaff")
	await get_tree().process_frame
	assert_int(player.ActiveSentryCount).is_equal(1)
	var sentries := get_tree().get_nodes_in_group("player_sentry")
	assert_int(sentries.size()).is_equal(1)
	var sentry = sentries[0]
	# Vanilla Projectile 641/643 spawn with timeLeft = 36000 ticks (600 s at 60 ticks/s).
	assert_bool(sentry.RemainingLifetime <= 600.0 and sentry.RemainingLifetime > 599.0).override_failure_message(
		"Sentries must spawn with vanilla 600 s lifetime, got %s" % str(sentry.RemainingLifetime)).is_true()
	assert_int(sentry.LifetimeTicksRemaining).override_failure_message(
		"Sentries must start near vanilla 36000 lifetime ticks").is_between(35900, 36000)

	# Fast-forward the countdown; the sentry must despawn and free its slot.
	sentry.RemainingLifetime = 0.05
	var deadline: int = Engine.get_physics_frames() + 30
	while Engine.get_physics_frames() < deadline and is_instance_valid(sentry) and not sentry.is_queued_for_deletion():
		await get_tree().physics_frame
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(is_instance_valid(sentry) and not sentry.is_queued_for_deletion()).override_failure_message(
		"Sentry did not despawn when its 10-minute lifetime elapsed").is_false()
	assert_int(player.ActiveSentryCount).override_failure_message(
		"Expired sentry still counts toward active sentry slots").is_equal(0)
	assert_int(get_tree().get_nodes_in_group("player_sentry").size()).is_equal(0)

	# A fresh summon after expiry starts with a new full 600 s lifetime.
	await get_tree().create_timer(0.35).timeout
	_use_staff(player, "RainbowCrystalStaff")
	await get_tree().process_frame
	assert_int(player.ActiveSentryCount).is_equal(1)
	var fresh = get_tree().get_nodes_in_group("player_sentry")[0]
	assert_bool(fresh.RemainingLifetime > 599.0 and fresh.RemainingLifetime <= 600.0).override_failure_message(
		"Re-summoned sentry did not start with a fresh lifetime").is_true()
	await Helper.dispose_world(self, world)
