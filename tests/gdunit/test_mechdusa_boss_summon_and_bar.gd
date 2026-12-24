extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-MECHUSA-RAZOR-SUMMON-VANILLA-BAR:
# Vanilla NPC.SpawnMechQueen requires SpecialSeedFeatures.Mechdusa (Get Fixed Boi)
# and no target mechanical boss alive, then spawns SkeletronPrime, Retinazer,
# Spazmatism, TheDestroyer and two NPC 139 Probes together.
# Vanilla BigProgressBarSystem has no four-boss combined bar: it tracks the nearest
# boss, while the Twins still share their two-eye health bar.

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _live_boss_types() -> Array:
	var ids: Array = []
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.IsDead):
			ids.append(str(node.TypeId))
	return ids

func _find_boss(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.TypeId) == type_id and not bool(node.IsDead):
			return node
	return null

func _probe_count() -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.PartKind) == "Probe" and not bool(node.IsDead):
			count += 1
	return count

func _clear_drops_and_bosses() -> void:
	for group in ["boss", "boss_part", "boss_minion", "boss_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_mechdusa_razor_summon_and_vanilla_boss_bar() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_drops_and_bosses()

	# Outside Get Fixed Boi, Ocram's Razor is unusable and not consumed.
	world.SetSpecialSeedFlagsForTest(false, false, false)
	player.ClearMainInventory()
	player.GiveItem("MechdusaSummon", 2)
	player.SelectItemById("MechdusaSummon")
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("MechdusaSummon"))).override_failure_message(
		"MechdusaSummon must not be consumed outside Get Fixed Boi").is_equal(2)
	assert_int(_live_boss_types().size()).is_equal(0)
	assert_int(_probe_count()).is_equal(0)

	# Get Fixed Boi (GetGood+Remix): spawns four mech bosses and two Destroyer Probes.
	world.SetSpecialSeedFlagsForTest(false, true, true)
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_int(int(player.CountInventoryItem("MechdusaSummon"))).is_equal(1)
	var types := _live_boss_types()
	for expected in ["SkeletronPrime", "Retinazer", "Spazmatism", "TheDestroyer"]:
		assert_bool(str(expected) in types).override_failure_message(
			"Mechdusa summon missing %s (got %s)" % [str(expected), str(types)]).is_true()
	assert_int(int(world.SpawnManager.MechdusaTargetCountForTest())).is_equal(4)
	assert_int(_probe_count()).override_failure_message(
		"Vanilla SpawnMechQueen spawns two NPC 139 Probes with The Destroyer").is_equal(2)

	# A second use while any target mechanical boss is alive is rejected.
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("MechdusaSummon"))).override_failure_message(
		"Second Mechdusa summon must not be consumed while bosses are alive").is_equal(1)
	assert_int(int(world.SpawnManager.MechdusaTargetCountForTest())).is_equal(4)

	# Freeze the bosses so the test controls which mechanical boss is nearest.
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.set_process(false)
	var prime: Node = _find_boss("SkeletronPrime")
	var rein: Node = _find_boss("Retinazer")
	var spaz: Node = _find_boss("Spazmatism")
	var destroyer: Node = _find_boss("TheDestroyer")
	assert_object(prime).is_not_null()
	assert_object(rein).is_not_null()
	assert_object(spaz).is_not_null()
	assert_object(destroyer).is_not_null()
	if prime == null or rein == null or spaz == null or destroyer == null:
		await Helper.dispose_world(self, world)
		return
	var base: Vector3 = player.global_position
	var far: Vector3 = base + Vector3(0.0, 0.0, 40.0)
	var bar := world.get_node("MainGameUI").find_child("BossHealthBar", true, false) as Control
	assert_object(bar).override_failure_message("Missing BossHealthBar").is_not_null()
	var current_label: Label = null
	var max_label: Label = null
	if bar != null:
		current_label = bar.find_child("Current", true, false) as Label
		max_label = bar.find_child("Maximum", true, false) as Label
		assert_object(current_label).is_not_null()
		assert_object(max_label).is_not_null()

	# Nearest Spazmatism: vanilla TwinsBigProgressBar sums both eyes, not all four bosses.
	for boss in [prime, rein, spaz, destroyer]:
		boss.global_position = far
	spaz.global_position = base + Vector3(0.5, 1.0, -3.0)
	await get_tree().process_frame
	await get_tree().process_frame
	if bar != null and current_label != null and max_label != null:
		assert_bool(bar.visible).override_failure_message(
			"Mechdusa boss bar should be visible").is_true()
		assert_str(current_label.text).override_failure_message(
			"Nearest Spazmatism bar current must sum twins").is_equal(
				str(int(spaz.DisplayHealthCurrent)))
		assert_str(max_label.text).override_failure_message(
			"Nearest Spazmatism bar max must sum both eyes, not all four bosses").is_equal(
				str(int(spaz.DisplayHealthMax)))
		assert_int(int(bar.FillWidth)).is_equal((456 * int(spaz.DisplayHealthCurrent) \
			/ int(spaz.DisplayHealthMax)) & ~1)
		assert_bool(bar.HeadTextureForTest != null and
			str(bar.HeadTextureForTest.resource_path).ends_with("NPC_Head_Boss_20.png")).override_failure_message(
				"Nearest Spazmatism should show head icon 20").is_true()

	# Nearest Retinazer swaps the icon to 15 while keeping the twins summed HP.
	spaz.global_position = far
	rein.global_position = base + Vector3(-0.5, 1.0, -3.0)
	await get_tree().process_frame
	await get_tree().process_frame
	if bar != null and current_label != null and max_label != null:
		assert_str(max_label.text).is_equal(str(int(rein.DisplayHealthMax)))
		assert_str(current_label.text).is_equal(str(int(rein.DisplayHealthCurrent)))
		assert_bool(bar.HeadTextureForTest != null and
			str(bar.HeadTextureForTest.resource_path).ends_with("NPC_Head_Boss_15.png")).override_failure_message(
				"Nearest Retinazer should show head icon 15").is_true()

	# Kill Spazmatism: the surviving twin bar no longer sums the dead eye.
	spaz.set_physics_process(false)
	spaz.set_process(false)
	spaz.TakeDamage(99999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_int(int(world.SpawnManager.MechdusaTargetCountForTest())).is_equal(3)
	assert_int(int(rein.DisplayHealthMax)).override_failure_message(
		"After Spazmatism dies, Retinazer bar shows only its own max").is_equal(
			int(rein.Health.MaxHealth))

	# Nearest Skeletron Prime shows only Prime's own HP, never a four-boss aggregate.
	rein.global_position = far
	destroyer.global_position = far
	prime.global_position = base + Vector3(0.0, 1.0, -3.0)
	await get_tree().process_frame
	await get_tree().process_frame
	if bar != null and current_label != null and max_label != null:
		assert_str(current_label.text).override_failure_message(
			"Nearest Skeletron Prime current").is_equal(str(int(prime.DisplayHealthCurrent)))
		assert_str(max_label.text).override_failure_message(
			"Nearest Skeletron Prime max must be its own HP, not a combined Mechdusa pool").is_equal(
				str(int(prime.DisplayHealthMax)))
		assert_bool(bar.HeadTextureForTest != null and
			str(bar.HeadTextureForTest.resource_path).ends_with("NPC_Head_Boss_18.png")).is_true()

	world.SetSpecialSeedFlagsForTest(false, false, false)
	await _clear_drops_and_bosses()
	player.SetTeamForTest(0)
	await Helper.dispose_world(self, world)
