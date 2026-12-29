class_name TestOldOnesArmyD3
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-18D3:
# - Eternia Crystal Stand interaction between waves cuts the 30s wait to 1s (vanilla 60 ticks).
# - Remaining Old One's Army armor/sentry synergies: Ballista Panic on damage, T3 Flameburst
#   explosion radius, T3 Lightning Aura radius / crit chance, Huntress T3 trap cooldown + Oiled.
# - Weapon special moves: Brand of the Inferno shield guard, Sleepy Octopod ground smash,
#   Ghastly Glaive monk ghast, Phantom Phoenix every-3rd-shot projectile, Tome of Infinite
#   Wisdom right-click tornado.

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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player]

func _find_air_above_solid(world: Node, player: CharacterBody3D) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for radius in range(1, 8):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(base.y + 4, base.y - 10, -1):
					var solid_cell := Vector3i(base.x + dx, y, base.z + dz)
					if world.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if world.GetVoxelModel(air_cell) == 0 and bool(world.WorldEvents.IsOldOnesArmyArenaValid(air_cell)):
							return air_cell
	return base + Vector3i(3, 4, -3)

func _place_stand_and_start(world: Node, player: CharacterBody3D) -> Array:
	var cell := _find_air_above_solid(world, player)
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(cell):
		return [null, null]
	await get_tree().process_frame
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().physics_frame
	var crystals := get_tree().get_nodes_in_group("eternia_crystal")
	return [null, crystals[0] if crystals.size() == 1 else null]

func _equip_set(player: CharacterBody3D, pieces: Array) -> void:
	for piece in pieces:
		player.GiveItem(str(piece), 1)
		assert_bool(player.EquipSelectedArmor(str(piece))).is_true()

func _free_enemies() -> void:
	for enemy in get_tree().get_nodes_in_group("dd2_enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame

func _free_sentries() -> void:
	for group in ["dd2_sentry", "dd2_sentry_projectile", "dd2_sentry_explosion"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_crystal_skip_wave_interaction() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	var started: Array = await _place_stand_and_start(world, player)
	var crystal: Node = started[1]
	assert_object(crystal).override_failure_message("T1 crystal did not spawn").is_not_null()
	if crystal == null:
		await Helper.dispose_world(self, world)
		return
	var events = world.WorldEvents
	# Move away first: skip must require proximity to the crystal/stand.
	player.global_position = crystal.global_position + Vector3(30.0, 0.0, 0.0)
	events.AddOldOnesArmyKillsForTest(int(events.OldOnesArmyRequiredKills))
	assert_bool(bool(events.OldOnesArmyBetweenWaves)).is_true()
	assert_bool(bool(player.TrySkipOldOnesArmyWaveByInteraction())).override_failure_message(
		"Far-away player must not skip the wave wait").is_false()
	assert_bool(float(events.OldOnesArmyWaveDelayLeft) > 20.0).is_true()
	# Near the crystal, interaction cuts the countdown to 1 second (vanilla 60 ticks).
	player.global_position = crystal.global_position + Vector3(0.0, -1.0, 1.5)
	assert_bool(bool(player.TrySkipOldOnesArmyWaveByInteraction())).override_failure_message(
		"Nearby Eternia Crystal interaction should skip between-wave wait").is_true()
	assert_bool(float(events.OldOnesArmyWaveDelayLeft) <= 1.01).override_failure_message(
		"Skip should leave a 1 second countdown, got %.2f" % float(events.OldOnesArmyWaveDelayLeft)).is_true()
	assert_bool(bool(player.TrySkipOldOnesArmyWaveByInteraction())).override_failure_message(
		"Skip must not trigger again once <= 60 ticks remain").is_false()
	for _i in range(90):
		await get_tree().physics_frame
		if int(events.OldOnesArmyWave) >= 2:
			break
	assert_int(int(events.OldOnesArmyWave)).override_failure_message(
		"Wave should start in ~1 second after crystal skip").is_equal(2)
	assert_bool(bool(events.OldOnesArmyBetweenWaves)).is_false()
	await Helper.dispose_world(self, world)

func test_armor_sentry_synergies_panic_radius_crit_and_oiled() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var base: Vector3 = player.global_position
	var tower_pos := base + Vector3(0.0, 0.2, 0.0)

	# Apprentice T3 set: Flameburst range x1.5, projectile speed x1.4, smash radius 3.25m.
	_equip_set(player, ["ApprenticeAltHead", "ApprenticeAltShirt", "ApprenticeAltPants"])
	var flame = player.SpawnDd2SentryTowerAt("DD2FlameburstTowerT1Popper", 17, tower_pos)
	assert_object(flame).is_not_null()
	if flame != null:
		assert_bool(absf(float(flame.CurrentFlameburstRange) - 28.125 * 1.5) < 0.05).is_true()
		assert_bool(absf(float(flame.CurrentFlameburstExplosionRadius) - 3.25) < 0.001).is_true()
	await get_tree().process_frame
	await _free_sentries()

	# Squire T3 set: Ballista 100-tick delay; taking damage triggers Ballista Panic (30-tick delay)
	# and the bolt pierces 7 (Squire T2 bonus).
	_equip_set(player, ["SquireAltHead", "SquireAltShirt", "SquireAltPants"])
	var ballista = player.SpawnDd2SentryTowerAt("DD2BallistraTowerT3Popper", 156, tower_pos)
	assert_object(ballista).is_not_null()
	if ballista != null:
		assert_int(int(ballista.CurrentBallistaDelayTicks)).is_equal(100)
	player.TakeDamage(10, Vector3.ZERO, 0.0, 0)
	assert_bool(player.HasBuff("BallistaPanic")).override_failure_message(
		"Squire set must trigger Ballista Panic when damaged").is_true()
	assert_int(TranslationServer.translate("Game.BuffName.BallistaPanic") == "Game.BuffName.BallistaPanic" as int).is_equal(0)
	assert_object(load("res://resources/images/Buff_205.png")).is_not_null()
	if ballista != null:
		assert_int(int(ballista.CurrentBallistaDelayTicks)).override_failure_message(
			"Squire T3 + Ballista Panic should use 30-tick delay").is_equal(30)
	var enemy = events.SpawnDd2EnemyForTest(552, tower_pos + Vector3(7.0, 0.0, 0.0))
	if enemy != null:
		enemy.set_physics_process(false)
		if ballista != null:
			ballista.PrimeForTest()
			for _i in range(40):
				await get_tree().physics_frame
				if int(ballista.AttackCount) >= 1:
					break
		await get_tree().process_frame
		var bolts := []
		for node in get_tree().get_nodes_in_group("dd2_sentry_projectile"):
			if is_instance_valid(node) and str(node.Kind) == "Ballista":
				bolts.append(node)
		assert_int(bolts.size()).is_greater_equal(1)
		if bolts.size() >= 1:
			assert_int(int(bolts[0].Pierce)).override_failure_message(
				"Squire T2+ set should raise Ballista pierce to 7").is_equal(7)
		enemy.queue_free()
	await _free_enemies()
	await _free_sentries()

	# Huntress T3 set: Explosive Trap 30-tick cooldown and Oiled application.
	_equip_set(player, ["HuntressAltHead", "HuntressAltShirt", "HuntressAltPants"])
	var trap = player.SpawnDd2SentryTowerAt("DD2ExplosiveTrapT1Popper", 24, tower_pos)
	assert_object(trap).is_not_null()
	if trap != null:
		assert_int(int(trap.CurrentExplosiveTrapCooldownTicks)).is_equal(30)
	var enemy2 = events.SpawnDd2EnemyForTest(571, tower_pos + Vector3(1.4, 0.0, 0.0))
	assert_object(enemy2).is_not_null()
	if enemy2 != null:
		enemy2.set_physics_process(false)
		for _i in range(30):
			await get_tree().physics_frame
			if int(trap.AttackCount) >= 1:
				break
		# Explosion damage/Oiled is applied in the explosion's first _Process callback,
		# which runs after the process_frame signal that resumes this coroutine.
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(int(trap.AttackCount)).is_greater_equal(1)
		assert_bool(enemy2.has_meta("dd2_oiled")).override_failure_message(
			"Huntress set trap explosion should apply Oiled").is_true()
		assert_object(load("res://resources/images/Buff_204.png")).is_not_null()
		for node in get_tree().get_nodes_in_group("dd2_sentry_explosion"):
			if is_instance_valid(node):
				assert_bool(bool(node.ApplyOiled)).is_true()
		enemy2.queue_free()
	await _free_enemies()
	await _free_sentries()

	# Monk T3 set: Lightning Aura radius 3.5m and 25% crit chance.
	_equip_set(player, ["MonkAltHead", "MonkAltShirt", "MonkAltPants"])
	var aura = player.SpawnDd2SentryTowerAt("DD2LightningAuraT2Popper", 11, tower_pos)
	assert_object(aura).is_not_null()
	if aura != null:
		assert_bool(absf(float(aura.CurrentLightningAuraRadius) - 3.5) < 0.001).is_true()
		assert_bool(absf(float(aura.LightningCritChance) - 0.25) < 0.001).is_true()
		assert_int(int(aura.CurrentLightningAuraIntervalTicks)).is_equal(25)
	await get_tree().process_frame
	assert_bool(player.HasArmorSet("MonkAlt")).is_true()
	await Helper.dispose_world(self, world)

func _clear_combat() -> void:
	for group in ["magic_projectile", "arrow_projectile", "ranged_projectile", "dd2_shockwave", "dd2_tornado", "dd2_sentry", "dd2_sentry_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_remaining_weapon_special_moves() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cam := get_tree().root.get_camera_3d()
	var forward: Vector3 = -cam.global_basis.z
	var flat_forward := Vector3(forward.x, 0.0, forward.z).normalized()

	# Brand of the Inferno guard requires Squire's Shield and +20 defense / slower movement.
	player.ClearMainInventory()
	player.GiveItem("DD2SquireDemonSword", 1)
	player.GiveItem("SquireShield", 1)
	assert_bool(player.SelectItemById("DD2SquireDemonSword")).is_true()
	player.TryTogglingShield(true)
	assert_bool(player.ShieldRaised).override_failure_message(
		"Brand guard must require Squire's Shield accessory").is_false()
	assert_bool(player.EquipAccessory("SquireShield")).is_true()
	var def_before: int = int(player.EffectiveDefense)
	var speed_before: float = float(player.EffectiveSpeed)
	player.TryTogglingShield(true)
	assert_bool(player.ShieldRaised).is_true()
	assert_int(int(player.EffectiveDefense)).is_equal(def_before + 20)
	assert_bool(absf(float(player.EffectiveSpeed) - speed_before * 2.0 / 3.0) < 0.01).is_true()
	player.TryTogglingShield(false)
	assert_bool(player.ShieldRaised).is_false()

	# Sleepy Octopod: Projectile 698-style delayed ground smash (150 base x3, +25 crit).
	player.ClearMainInventory()
	player.GiveItem("MonkStaffT1", 1)
	assert_bool(player.SelectItemById("MonkStaffT1")).is_true()
	var sleepy_enemy = events.SpawnDd2EnemyForTest(571, player.global_position + flat_forward * 2.0)
	assert_object(sleepy_enemy).is_not_null()
	if sleepy_enemy != null:
		sleepy_enemy.set_physics_process(false)
	player.UseSelectedItem()
	await get_tree().process_frame
	var waves := get_tree().get_nodes_in_group("dd2_shockwave")
	assert_int(waves.size()).override_failure_message(
		"Sleepy Octopod should spawn a delayed shockwave").is_equal(1)
	if waves.size() == 1 and sleepy_enemy != null:
		var wave = waves[0]
		assert_bool(int(wave.Damage) == 150 or int(wave.Damage) == 300).override_failure_message(
			"Shockwave damage should be 150 (or 300 on crit), got %d" % int(wave.Damage)).is_true()
		sleepy_enemy.global_position = wave.global_position + Vector3(0.0, 0.2, 0.0)
		var hp_before: int = int(sleepy_enemy.Health.CurrentHealth)
		for _i in range(35):
			await get_tree().physics_frame
			if bool(wave.Applied):
				break
		assert_bool(bool(wave.Applied)).is_true()
		assert_int(int(wave.HitCount)).is_greater_equal(1)
		if is_instance_valid(sleepy_enemy):
			assert_bool(int(sleepy_enemy.Health.CurrentHealth) < hp_before).is_true()
			sleepy_enemy.queue_free()
	await _clear_combat()
	await _free_enemies()

	# Ghastly Glaive: hitting an enemy summons a homing Projectile_700 monk ghast.
	player.ClearMainInventory()
	player.GiveItem("MonkStaffT2", 1)
	assert_bool(player.SelectItemById("MonkStaffT2")).is_true()
	cam = get_tree().root.get_camera_3d()
	var ghast_point: Vector3 = cam.global_position - cam.global_basis.z * 2.2
	var ghast_enemy = events.SpawnDd2EnemyForTest(571, ghast_point)
	if ghast_enemy != null:
		ghast_enemy.set_physics_process(false)
		ghast_enemy.global_position = ghast_point
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	var ghasts := []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SpriteName) == "Projectile_700":
			ghasts.append(node)
	assert_int(ghasts.size()).override_failure_message(
		"Ghastly Glaive hit should summon Projectile_700 ghast").is_equal(1)
	if ghasts.size() == 1:
		assert_int(int(ghasts[0].SpriteFrames)).is_equal(4)
		assert_int(int(ghasts[0].PierceRemaining)).override_failure_message(
			"Ghast should keep effectively infinite pierce (999 minus any immediate hit)").is_greater_equal(998)
		assert_bool(absf(float(ghasts[0].LifeSeconds) - 1.0) < 0.001).is_true()
	if ghast_enemy != null:
		ghast_enemy.queue_free()
	await _clear_combat()
	await _free_enemies()

	# Phantom Phoenix (vanilla Projectile 705): each shot consumes one arrow and fires two arrows;
	# every third shot fires a single 2x damage Projectile_706 phoenix (8 frames, 120-tick life,
	# 10-tick local hit cooldown, infinite pierce).
	player.ClearMainInventory()
	player.GiveItem("WoodenArrow", 10)
	player.GiveItem("DD2PhoenixBow", 1)
	assert_bool(player.SelectItemById("DD2PhoenixBow")).is_true()
	for shot in range(3):
		player.UseSelectedItem()
		await get_tree().process_frame
		if shot < 2:
			assert_int(int(player.PhantomPhoenixCounter)).is_equal(shot + 1)
			assert_int(get_tree().get_nodes_in_group("arrow_projectile").size()).is_equal((shot + 1) * 2)
		else:
			assert_int(int(player.PhantomPhoenixCounter)).is_equal(0)
			var phoenix := []
			for node in get_tree().get_nodes_in_group("magic_projectile"):
				if is_instance_valid(node) and str(node.SpriteName) == "Projectile_706":
					phoenix.append(node)
			assert_int(phoenix.size()).override_failure_message(
				"Third Phantom Phoenix shot should spawn Projectile_706").is_equal(1)
			if phoenix.size() == 1:
				assert_int(int(phoenix[0].Kind)).is_equal(1) # DamageType.Ranged
				assert_bool(int(phoenix[0].Damage) == 74 or int(phoenix[0].Damage) == 148).is_true()
				assert_int(int(phoenix[0].SpriteFrames)).is_equal(8)
				assert_int(int(phoenix[0].PierceRemaining)).is_equal(999)
				assert_bool(absf(float(phoenix[0].RepeatHitCooldownSeconds) - 10.0 / 60.0) < 0.001).is_true()
				assert_bool(absf(float(phoenix[0].LifeSeconds) - 2.0) < 0.001).is_true()
	assert_int(player.CountInventoryItem("WoodenArrow")).is_equal(7)
	await _clear_combat()

	# Tome of Infinite Wisdom right-click tornado: vanilla doubles the 20 mana cost to 40,
	# spawns Projectile 704 (300-tick life, 11 px/tick drift, 60x210 px repeated hitbox).
	player.Mana = 200
	player.ClearMainInventory()
	player.GiveItem("BookStaff", 1)
	assert_bool(player.SelectItemById("BookStaff")).is_true()
	for _i in range(90):
		if float(player.UseCooldownRemaining) <= 0.0:
			break
		await get_tree().physics_frame
	assert_bool(player.UseAlternateItem()).is_true()
	await get_tree().process_frame
	assert_int(player.Mana).override_failure_message("Tome tornado should cost 40 mana (vanilla doubled)").is_equal(160)
	var tornadoes := get_tree().get_nodes_in_group("dd2_tornado")
	assert_int(tornadoes.size()).override_failure_message(
		"Tome right-click should spawn Projectile_704 tornado").is_equal(1)
	if tornadoes.size() == 1:
		assert_int(int(tornadoes[0].Kind)).is_equal(2) # DamageType.Magic
		assert_int(int(tornadoes[0].Damage)).is_equal(63)
		assert_bool(absf(float(tornadoes[0].LifeSeconds) - 5.0) < 0.001).is_true()
		assert_bool(absf(float(tornadoes[0].RepeatHitCooldownSeconds) - 0.5) < 0.001).is_true()
		assert_bool(absf(float(tornadoes[0].Velocity.length()) - 5.5) < 0.01).is_true()
		var layers := 0
		for child in tornadoes[0].get_children():
			if child is MeshInstance3D and str(child.name).begins_with("TornadoLayer"):
				layers += 1
		assert_int(layers).override_failure_message("Tornado should stack Projectile_704 sprite layers").is_equal(11)
	await Helper.dispose_world(self, world)

func test_war_table_banner_drops_placement_and_strategist_buff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# Assets and vanilla localization keys.
	for img in ["Item_3814", "Item_3815", "Tiles_464", "Tiles_465", "Buff_348"]:
		assert_object(load("res://resources/images/%s.png" % img)).override_failure_message(
			"Missing War Table asset " + img).is_not_null()
	for key in ["Items.ItemName.WarTable", "Items.ItemName.WarTableBanner",
			"Items.ItemTooltip.WarTable", "Game.BuffName.WarTable", "Game.BuffDescription.WarTable"]:
		var translated := str(TranslationServer.translate(key))
		assert_bool(translated != key and not translated.is_empty()).override_failure_message(
			"Missing localization for " + key).is_true()

	# Drops: all four Old One's Army bosses drop War Table / War Table Banner x4 at vanilla rates.
	for boss_id in ["DarkMage", "DarkMageT3", "Ogre", "OgreT3"]:
		var seen := {"WarTable": 0, "WarTableBanner": 0}
		for seed in range(120):
			for item_id in _split_drops(str(world.RollDd2BossDropsForTest(boss_id, "Classic", seed))):
				if seen.has(item_id):
					seen[item_id] = int(seen[item_id]) + 1
		assert_int(int(seen["WarTable"])).override_failure_message(
			boss_id + " classic drops should include WarTable").is_greater(0)
		assert_int(int(seen["WarTableBanner"])).override_failure_message(
			boss_id + " classic drops should include WarTableBanner").is_greater(0)
	var expert_drops := _split_drops(str(world.RollDd2BossDropsForTest("DarkMage", "Expert", 0)))
	assert_bool(expert_drops.has("WarTable")).override_failure_message(
		"Expert Dark Mage guarantees War Table").is_true()
	assert_bool(expert_drops.has("WarTableBanner")).override_failure_message(
		"Expert Dark Mage guarantees War Table Banner").is_true()

	# Actual Expert Dark Mage death drops the furniture, banner in a stack of 4.
	world.SetWorldDifficulty("Expert")
	var boss = world.SpawnManager.SpawnBossAt("DarkMage", player.global_position + Vector3(0, 1, -6))
	assert_object(boss).is_not_null()
	if boss != null:
		boss.set_physics_process(false)
		boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().process_frame
	var table_drops := 0
	var banner_amount := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if not is_instance_valid(node):
			continue
		if str(node.ItemId) == "WarTable":
			table_drops += 1
		elif str(node.ItemId) == "WarTableBanner":
			banner_amount += int(node.Amount)
	assert_int(table_drops).override_failure_message("Expert Dark Mage should drop War Table").is_equal(1)
	assert_int(banner_amount).override_failure_message(
		"Expert Dark Mage should drop 4x War Table Banner").is_equal(4)
	# Clean up loose drops so placement checks are isolated.
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame

	# Placement + Tiles_464 animated billboard + Strategist buff (+1 sentry, 1800 s).
	player.ClearMainInventory()
	var table_base := Vector3i((player.global_position / 0.5).floor()) + Vector3i(2, 1, 2)
	var table_tool = world.Terrain.get_voxel_tool()
	var table_stone: int = world.GetBlockModel("Stone")
	for x in range(-2, 3):
		for y in range(-1, 5):
			table_tool.set_voxel(table_base + Vector3i(x, y, 0),
				table_stone if y == -1 else 0)
	await get_tree().process_frame
	var cell := table_base
	player.GiveItem("WarTable", 1)
	assert_bool(player.SelectItemById("WarTable")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"War Table should place on solid ground").is_true()
	await get_tree().process_frame
	var table: Node = null
	for node in get_tree().get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and str(node.StationId) == "WarTable" and node.VoxelPos == cell:
			table = node
	assert_object(table).override_failure_message("War Table placed station missing").is_not_null()
	if table != null:
		var quad = table.get_node_or_null("WarTableQuad")
		assert_object(quad).is_not_null()
		if quad != null and quad.material_override != null:
			assert_object(quad.material_override.albedo_texture).is_not_null()
		# Far away interaction does nothing; near the table it applies vanilla buff 348.
		player.global_position = table.global_position + Vector3(12.0, 0.0, 0.0)
		assert_bool(player.TryUseWarTableNearby()).is_false()
		assert_int(player.MaxSentryCount).is_equal(1)
		player.global_position = table.global_position + Vector3(0.0, 0.0, 1.0)
		assert_bool(player.TryUseWarTableNearby()).override_failure_message(
			"War Table interaction should grant Strategist").is_true()
		assert_bool(player.HasBuff("WarTable")).is_true()
		assert_bool(player.GetBuffRemainingTime("WarTable") > 1790.0).is_true()
		assert_int(player.MaxSentryCount).override_failure_message(
			"Strategist buff should raise max sentries by 1").is_equal(2)
		# Hammering returns the War Table item.
		player.GiveItem("WoodenHammer", 1)
		assert_bool(player.SelectItemById("WoodenHammer")).is_true()
		assert_bool(player.HammerVoxelAt(cell)).override_failure_message(
			"Hammer should reclaim War Table").is_true()
		await get_tree().process_frame
		player.CollectAllWorldDropsForTest()
		assert_int(player.CountInventoryItem("WarTable")).is_equal(1)

	# War Table Banner placement (Tiles_465 2x3 billboard) and hammer reclaim.
	player.ClearMainInventory()
	player.GiveItem("WarTableBanner", 1)
	assert_bool(player.SelectItemById("WarTableBanner")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"War Table Banner should place").is_true()
	await get_tree().process_frame
	var banner: Node = null
	for node in get_tree().get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and str(node.StationId) == "WarTableBanner" and node.VoxelPos == cell:
			banner = node
	assert_object(banner).override_failure_message("War Table Banner placed station missing").is_not_null()
	if banner != null:
		var quad = banner.get_node_or_null("WarTableBannerQuad")
		assert_object(quad).is_not_null()
		player.GiveItem("WoodenHammer", 1)
		assert_bool(player.SelectItemById("WoodenHammer")).is_true()
		assert_bool(player.HammerVoxelAt(cell)).is_true()
		await get_tree().process_frame
		player.CollectAllWorldDropsForTest()
		assert_int(player.CountInventoryItem("WarTableBanner")).is_equal(1)
	await Helper.dispose_world(self, world)

func _split_drops(text: String) -> Array:
	var result: Array = []
	if text.is_empty():
		return result
	for part in text.split(","):
		result.append(str(part))
	return result
