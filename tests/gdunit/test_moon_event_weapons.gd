class_name TestMoonEventWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-19B Pumpkin Moon / Frost Moon weapon behaviors:
# - Ranged guns consume vanilla ammo types and use authentic Projectile sprites
#   (311 candy corn, 312 jack-o'-lantern, 323 stake, 338 homing snowman rocket, 85 flames).
# - Magic weapons use vanilla mana costs and sprites (316 homing bat 4f, 336 pine needle,
#   337 four sky-falling 5-frame icicles); Raven Staff summons an 8-frame Projectile_317 raven.
# - Melee specials: The Horseman's Blade 997 spawns homing 321 pumpkins on hit; Christmas
#   Tree Sword 907 periodic 335 ornament shards; North Pole 342 spawns 344 snowflakes.
# - ScytheWhip (Dark Harvest) applies 15 tag damage, Harvest Time buff +35% whip speed, and
#   minion hits spawn Projectile_916 dark lightning.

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
		npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	player.ManaMax = 200
	player.Mana = 200
	world.SetWorldDifficulty("Classic")
	player.set_physics_process(false)
	return [world, player]

func _clear_combat() -> void:
	for group in ["magic_projectile", "ranged_projectile", "summon_minion", "moon_event_enemy",
			"moon_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _find_projectiles(group: String, sprite_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			out.append(node)
	return out

func _spawn_target(world: Node, pos: Vector3) -> Node:
	var enemy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(enemy).override_failure_message("Failed to spawn target enemy").is_not_null()
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = pos
		enemy.Health.MaxHealth = 5000
		enemy.Health.CurrentHealth = 5000
	return enemy

func _use(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.UseSelectedItem()

func test_ranged_moon_weapons_consume_vanilla_ammo_and_projectiles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for png in ["Projectile_311", "Projectile_312", "Projectile_323", "Projectile_338", "Projectile_85"]:
		assert_object(load("res://resources/images/%s.png" % png)).override_failure_message(
			"Missing projectile texture " + png).is_not_null()

	# CandyCornRifle: 60 + CandyCorn 9 damage, pierce 3, consumes one candy corn.
	player.ClearMainInventory()
	player.GiveItem("CandyCorn", 5)
	player.GiveItem("CandyCornRifle", 1)
	assert_bool(player.SelectItemById("CandyCornRifle")).is_true()
	assert_int(player.SelectedItemCritBonus).is_equal(6)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("CandyCorn")).is_equal(4)
	var candy := _find_projectiles("ranged_projectile", "Projectile_311")
	assert_int(candy.size()).override_failure_message("CandyCornRifle should fire Projectile_311").is_equal(1)
	if candy.size() == 1:
		assert_int(candy[0].Kind).is_equal(1) # DamageType.Ranged
		assert_int(candy[0].PierceRemaining).is_equal(3)
		assert_bool(int(candy[0].Damage) == 69 or int(candy[0].Damage) == 138).override_failure_message(
			"CandyCornRifle damage should be 69 (or crit 138), got %d" % int(candy[0].Damage)).is_true()
		assert_bool(absf(float(candy[0].Velocity.length()) - 18.75) < 0.1).is_true()
	await _clear_combat()

	# JackOLanternLauncher: 85 + ExplosiveJackOLantern 60, explosive Projectile_312.
	player.ClearMainInventory()
	player.GiveItem("ExplosiveJackOLantern", 3)
	player.GiveItem("JackOLanternLauncher", 1)
	assert_bool(player.SelectItemById("JackOLanternLauncher")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("ExplosiveJackOLantern")).is_equal(2)
	var lantern := _find_projectiles("ranged_projectile", "Projectile_312")
	assert_int(lantern.size()).override_failure_message("JackOLanternLauncher should fire Projectile_312").is_equal(1)
	if lantern.size() == 1:
		assert_bool(absf(float(lantern[0].ExplosionRadius) - 2.4) < 0.01).is_true()
		assert_bool(int(lantern[0].Damage) == 145 or int(lantern[0].Damage) == 290).is_true()
	await _clear_combat()

	# StakeLauncher: 75 + Stake 25, crit +10, pierce 10 Projectile_323.
	player.ClearMainInventory()
	player.GiveItem("Stake", 2)
	player.GiveItem("StakeLauncher", 1)
	assert_bool(player.SelectItemById("StakeLauncher")).is_true()
	assert_int(player.SelectedItemCritBonus).is_equal(10)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("Stake")).is_equal(1)
	var stakes := _find_projectiles("ranged_projectile", "Projectile_323")
	assert_int(stakes.size()).override_failure_message("StakeLauncher should fire Projectile_323").is_equal(1)
	if stakes.size() == 1:
		assert_int(stakes[0].PierceRemaining).is_equal(10)
		assert_bool(int(stakes[0].Damage) == 100 or int(stakes[0].Damage) == 200).is_true()
	await _clear_combat()

	# ChainGun: 38 + MusketBall 7, rapid 4-tick cooldown and Projectile 14 at
	# vanilla shootSpeed 14 + ammo 4 = 18 px/tick (extraUpdates 1 -> 67.5 world/s).
	player.ClearMainInventory()
	player.GiveItem("MusketBall", 3)
	player.GiveItem("ChainGun", 1)
	assert_bool(player.SelectItemById("ChainGun")).is_true()
	player.UseSelectedItem()
	assert_bool(float(player.UseCooldownRemaining) <= 0.081).override_failure_message(
		"ChainGun cooldown should clamp to 0.08s, got %.3f" % float(player.UseCooldownRemaining)).is_true()
	await get_tree().process_frame
	var chain_balls := int(player.CountInventoryItem("MusketBall"))
	assert_bool(chain_balls == 2 or chain_balls == 3).override_failure_message(
		"ChainGun has vanilla 2/3 ammo save; 3 balls should become 2 or 3, got %d" % chain_balls).is_true()
	var tracers := _find_projectiles("ranged_projectile", "Projectile_14")
	assert_int(tracers.size()).override_failure_message("ChainGun should fire a Projectile_14 bullet").is_equal(1)
	if tracers.size() == 1:
		assert_int(int(tracers[0].ProjectileId)).is_equal(14)
		assert_int(tracers[0].Damage).is_equal(45)
		var tracer_speed := float(tracers[0].Velocity.length())
		assert_bool(tracer_speed >= 67.0 and tracer_speed <= 70.0).override_failure_message(
			"ChainGun bullet speed expected ~67.5 world/s, got %.3f" % tracer_speed).is_true()
	await _clear_combat()

	# SnowmanCannon: 67 + RocketI 40, homing Projectile_338 (aiStyle16 homing, 128x128 explosion).
	player.ClearMainInventory()
	player.GiveItem("RocketI", 2)
	player.GiveItem("SnowmanCannon", 1)
	assert_bool(player.SelectItemById("SnowmanCannon")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("RocketI")).is_equal(1)
	var snowmen := _find_projectiles("ranged_projectile", "Projectile_338")
	assert_int(snowmen.size()).override_failure_message("SnowmanCannon should fire Projectile_338").is_equal(1)
	if snowmen.size() == 1:
		assert_int(int(snowmen[0].ProjectileId)).is_equal(338)
		assert_bool(float(snowmen[0].HomingSearchRangePx) > 500.0).is_true()
		assert_bool(absf(float(snowmen[0].ExplosionRadius) - 2.0) < 0.01).is_true()
		assert_int(int(snowmen[0].Damage)).is_equal(107)
		assert_float(float(snowmen[0].LifeSeconds)).is_equal_approx(60.0, 0.05)
	await _clear_combat()

	# ElfMelter: Gel ammo fires Projectile_85 flame ribbon (pierce 4, armor pen 15).
	player.ClearMainInventory()
	player.GiveItem("Gel", 2)
	player.GiveItem("ElfMelter", 1)
	assert_bool(player.SelectItemById("ElfMelter")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("Gel")).is_equal(1)
	var flames: Array = []
	for node in get_tree().get_nodes_in_group("ranged_projectile"):
		if is_instance_valid(node) and str(node.name) == "ElfMelterFlame":
			flames.append(node)
	assert_int(flames.size()).override_failure_message("ElfMelter should spawn an ElfMelterFlame").is_equal(1)
	if flames.size() == 1:
		assert_int(flames[0].Damage).is_equal(57)
		assert_int(flames[0].PierceRemaining).is_equal(4)
		assert_int(flames[0].ArmorPenetration).is_equal(15)
	await _clear_combat()

	# Missing ammo does not fire.
	_use(player, "CandyCornRifle")
	await get_tree().process_frame
	assert_bool((_find_projectiles("ranged_projectile", "Projectile_311").is_empty())).override_failure_message(
		"CandyCornRifle must not fire without CandyCorn ammo").is_true()
	await Helper.dispose_world(self, world)

func test_magic_and_summon_moon_weapons() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for png in ["Projectile_316", "Projectile_336", "Projectile_337", "Projectile_317"]:
		assert_object(load("res://resources/images/%s.png" % png)).override_failure_message(
			"Missing projectile texture " + png).is_not_null()
	assert_int(player.GetMagicManaCost("BatScepter")).is_equal(6)
	assert_int(player.GetMagicManaCost("Razorpine")).is_equal(5)
	assert_int(player.GetMagicManaCost("BlizzardStaff")).is_equal(9)

	# Bat Scepter: 6 mana, homing 4-frame Projectile_316 bat, 45 magic damage.
	player.Mana = 200
	_use(player, "BatScepter")
	await get_tree().process_frame
	assert_int(player.Mana).is_equal(194)
	var bats := _find_projectiles("magic_projectile", "Projectile_316")
	assert_int(bats.size()).override_failure_message("BatScepter should fire Projectile_316").is_equal(1)
	if bats.size() == 1:
		assert_int(bats[0].Kind).is_equal(2) # DamageType.Magic
		assert_int(bats[0].SpriteFrames).is_equal(4)
		assert_int(bats[0].Damage).is_equal(45)
		assert_bool(float(bats[0].HomingRange) > 10.0).is_true()
	await _clear_combat()

	# Razorpine: 5 mana, rapid single-frame Projectile_336 pine needle, 48 magic damage.
	player.Mana = 200
	_use(player, "Razorpine")
	await get_tree().process_frame
	assert_int(player.Mana).is_equal(195)
	var needles := _find_projectiles("magic_projectile", "Projectile_336")
	assert_int(needles.size()).override_failure_message("Razorpine should fire Projectile_336").is_equal(1)
	if needles.size() == 1:
		assert_int(needles[0].Kind).is_equal(2)
		assert_int(needles[0].SpriteFrames).is_equal(1)
		assert_int(needles[0].Damage).is_equal(48)
	await _clear_combat()

	# Blizzard Staff: 9 mana, four 5-frame Projectile_337 icicles falling from the sky.
	player.Mana = 200
	_use(player, "BlizzardStaff")
	await get_tree().process_frame
	assert_int(player.Mana).is_equal(191)
	var icicles := _find_projectiles("magic_projectile", "Projectile_337")
	assert_int(icicles.size()).override_failure_message("BlizzardStaff should drop 4 icicles").is_equal(4)
	for icicle in icicles:
		assert_int(icicle.Kind).is_equal(2)
		assert_int(icicle.SpriteFrames).is_equal(5)
		assert_int(icicle.Damage).is_equal(58)
		assert_bool(float(icicle.Velocity.y) < -10.0).is_true()
	await _clear_combat()

	# Insufficient mana consumes nothing and spawns nothing.
	player.Mana = 0
	_use(player, "Razorpine")
	await get_tree().process_frame
	assert_int(player.Mana).is_equal(0)
	assert_int(_find_projectiles("magic_projectile", "Projectile_336").size()).is_equal(0)

	# Raven Staff summons an 8-frame Projectile_317 raven minion with 55 base damage.
	_use(player, "RavenStaff")
	await get_tree().process_frame
	assert_bool(float(player.UseCooldownRemaining) > 0.3).is_true()
	var ravens: Array = []
	for minion in get_tree().get_nodes_in_group("summon_minion"):
		if is_instance_valid(minion) and str(minion.MinionKind) == "Raven":
			ravens.append(minion)
	assert_int(ravens.size()).override_failure_message("RavenStaff should summon a Raven minion").is_equal(1)
	if ravens.size() == 1:
		assert_int(ravens[0].BaseDamage).is_equal(55)
		var sprite = ravens[0].get_node_or_null("RavenMinionSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(sprite.SpriteName).is_equal("Projectile_317")
			assert_int(sprite.TotalFrames).is_equal(8)
	await Helper.dispose_world(self, world)

func test_melee_specials_and_dark_harvest_proc() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = get_tree().root.get_camera_3d()
	assert_object(cam).is_not_null()
	if cam == null:
		await Helper.dispose_world(self, world)
		return
	var forward: Vector3 = -cam.global_basis.z.normalized()
	for png in ["Projectile_997", "Projectile_321", "Projectile_907", "Projectile_335",
			"Projectile_342", "Projectile_344", "Projectile_916", "Buff_311"]:
		assert_object(load("res://resources/images/%s.png" % png)).override_failure_message(
			"Missing weapon effect texture " + png).is_not_null()

	# The Horseman's Blade: Projectile_997 (4 frames, pierce 3) spawns homing 321 pumpkin on hit.
	var enemy = _spawn_target(world, cam.global_position + forward * 3.0)
	assert_object(enemy).is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	var hp_before: int = int(enemy.Health.CurrentHealth)
	_use(player, "TheHorsemansBlade")
	await get_tree().process_frame
	var blades := _find_projectiles("magic_projectile", "Projectile_997")
	assert_int(blades.size()).override_failure_message("Horseman's Blade should fire Projectile_997").is_equal(1)
	if blades.size() == 1:
		assert_int(blades[0].Kind).is_equal(0) # DamageType.Melee
		assert_int(blades[0].Damage).is_equal(150)
		assert_int(blades[0].PierceRemaining).is_equal(3)
		assert_int(blades[0].SpriteFrames).is_equal(4)
		assert_int(blades[0].SpawnOnHitCount).is_equal(1)
		assert_str(blades[0].SpawnOnHitSprite).is_equal("Projectile_321")
	var pumpkin_seen := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(enemy.Health.CurrentHealth) < hp_before:
			var pumpkins := _find_projectiles("magic_projectile", "Projectile_321")
			if pumpkins.size() >= 1:
				pumpkin_seen = true
				assert_int(pumpkins[0].Kind).is_equal(0)
				assert_int(pumpkins[0].SpriteFrames).is_equal(3)
				assert_bool(float(pumpkins[0].HomingRange) > 20.0).is_true()
				assert_bool(int(pumpkins[0].Damage) == 150 or int(pumpkins[0].Damage) == 300).is_true()
				break
	assert_bool(pumpkin_seen).override_failure_message(
		"Horseman's Blade hit should spawn a homing Projectile_321 pumpkin").is_true()
	await _clear_combat()
	await get_tree().process_frame

	# Christmas Tree Sword: Projectile_907 periodically fires side Projectile_335 shards.
	_use(player, "ChristmasTreeSword")
	await get_tree().process_frame
	var stars := _find_projectiles("magic_projectile", "Projectile_907")
	assert_int(stars.size()).override_failure_message("Christmas Tree Sword should fire Projectile_907").is_equal(1)
	if stars.size() == 1:
		assert_int(stars[0].Damage).is_equal(86)
		assert_int(stars[0].PierceRemaining).is_equal(2)
		assert_str(stars[0].PeriodicChildSprite).is_equal("Projectile_335")
		assert_int(stars[0].PeriodicChildDamage).is_equal(86)
	var shard_seen := false
	for _i in range(40):
		await get_tree().physics_frame
		var shards := _find_projectiles("magic_projectile", "Projectile_335")
		if shards.size() >= 1:
			shard_seen = true
			assert_int(shards[0].Kind).is_equal(0)
			assert_int(shards[0].SpriteFrames).is_equal(4)
			assert_bool(float(shards[0].GravityScale) > 0.1).is_true()
			break
	assert_bool(shard_seen).override_failure_message(
		"OrnamentStar Projectile_907 should emit Projectile_335 ornament shards").is_true()
	await _clear_combat()
	await get_tree().process_frame

	# North Pole: Projectile_342 spear spawns Projectile_344 snowflakes on enemy hit.
	enemy = _spawn_target(world, cam.global_position + forward * 3.0)
	assert_object(enemy).is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	hp_before = int(enemy.Health.CurrentHealth)
	_use(player, "NorthPole")
	await get_tree().process_frame
	var spears := _find_projectiles("magic_projectile", "Projectile_342")
	assert_int(spears.size()).override_failure_message("North Pole should fire Projectile_342").is_equal(1)
	if spears.size() == 1:
		assert_int(spears[0].Kind).is_equal(0)
		assert_int(spears[0].Damage).is_equal(80)
		assert_int(spears[0].PierceRemaining).is_between(2, 3)
		assert_int(spears[0].SpawnOnHitCount).is_equal(3)
		assert_str(spears[0].SpawnOnHitSprite).is_equal("Projectile_344")
	var snowflake_seen := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(enemy.Health.CurrentHealth) < hp_before:
			var flakes := _find_projectiles("magic_projectile", "Projectile_344")
			if flakes.size() >= 1:
				snowflake_seen = true
				assert_int(flakes[0].Kind).is_equal(0)
				assert_int(flakes[0].SpriteFrames).is_equal(3)
				assert_int(flakes[0].Damage).is_equal(45)
				break
	assert_bool(snowflake_seen).override_failure_message(
		"North Pole spear hit should spawn Projectile_344 snowflakes").is_true()
	await _clear_combat()
	await get_tree().process_frame

	# ScytheWhip (Dark Harvest): 15 tag bonus, Harvest Time buff +35% whip cooldown reduction.
	var whip_target = _spawn_target(world, cam.global_position + forward * 4.2)
	assert_object(whip_target).is_not_null()
	if whip_target == null:
		await Helper.dispose_world(self, world)
		return
	whip_target.Health.MaxHealth = 50000
	whip_target.Health.CurrentHealth = 50000
	# Let the physics server sync the freshly spawned target before the immediate melee shape query.
	await get_tree().physics_frame
	await get_tree().physics_frame
	_use(player, "ScytheWhip")
	assert_bool(whip_target.has_meta("whip_tagged")).override_failure_message(
		"ScytheWhip should tag its target").is_true()
	assert_bool(bool(whip_target.get_meta("whip_tagged", false))).is_true()
	assert_int(int(whip_target.get_meta("whip_tag_bonus", 0))).is_equal(15)
	assert_bool(bool(whip_target.get_meta("scythe_whip_tagged", false))).is_true()
	assert_bool(player.HasBuff("ScytheWhip")).override_failure_message(
		"Dark Harvest should apply Harvest Time buff 311").is_true()
	assert_bool(float(player.GetBuffRemainingTime("ScytheWhip")) > 2.5).is_true()
	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in ["Game.BuffName.ScytheWhipPlayerBuff", "Game.BuffDescription.ScytheWhipPlayerBuff"]:
			var translated := str(TranslationServer.translate(key))
			assert_bool(translated != key and not translated.is_empty()).override_failure_message(
				"Missing %s localization for %s" % [locale, key]).is_true()
	TranslationServer.set_locale(previous_locale)
	# With Harvest Time active, ScytheWhip cooldown drops from 27/60=0.45s to 0.333s.
	player.UseSelectedItem()
	assert_bool(float(player.UseCooldownRemaining) <= 0.34).override_failure_message(
		"Harvest Time should reduce ScytheWhip cooldown, got %.3f" % float(player.UseCooldownRemaining)).is_true()
	await _clear_combat()

	# A raven minion hitting a Dark Harvest tagged enemy procs Projectile_916 black lightning.
	var marked_target = _spawn_target(world, player.global_position + Vector3(0.0, 0.0, -2.0))
	assert_object(marked_target).is_not_null()
	if marked_target == null:
		await Helper.dispose_world(self, world)
		return
	marked_target.Health.MaxHealth = 50000
	marked_target.Health.CurrentHealth = 50000
	marked_target.set_meta("scythe_whip_tagged", true)
	player.ClearMainInventory()
	player.GiveItem("RavenStaff", 1)
	assert_bool(player.SelectItemById("RavenStaff")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var raven = null
	for minion in get_tree().get_nodes_in_group("summon_minion"):
		if is_instance_valid(minion) and str(minion.MinionKind) == "Raven":
			raven = minion
			break
	assert_object(raven).is_not_null()
	if raven == null:
		await Helper.dispose_world(self, world)
		return
	raven.global_position = marked_target.global_position + Vector3(0.4, 0.4, 0.0)
	var lash_seen := false
	for _i in range(60):
		await get_tree().physics_frame
		var lashes := _find_projectiles("magic_projectile", "Projectile_916")
		if lashes.size() >= 1:
			lash_seen = true
			assert_int(lashes[0].Kind).is_equal(3) # DamageType.Summon
			assert_int(lashes[0].SpriteFrames).is_equal(6)
			assert_int(lashes[0].PierceRemaining).is_greater_equal(2)
			assert_int(lashes[0].ArmorPenetration).is_equal(50)
			assert_int(lashes[0].Damage).is_equal(15)
			break
	assert_bool(lash_seen).override_failure_message(
		"Raven minion hit on Dark Harvest tagged enemy should spawn Projectile_916").is_true()
	await Helper.dispose_world(self, world)
