extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-BOSS-BAR-SPECIAL-RULES-PARITY:
# - PirateShipBigProgressBar: 4 x NPC492 cannon HP, shows NPC_Head_Boss_26.
# - MartianSaucerBigProgressBar: 2 turrets (NPC393) + 2 cannons (NPC394) + core (NPC395 Expert+ only).
# - GolemHeadProgressBar: body (NPC245) + attached head (NPC246), excluding Free Head (NPC249).

func _spawn_world() -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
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


func _clear_bosses() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "pirate_ship_cannon",
			"martian_saucer_part", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame


func _spawn_boss(world: Node, player: CharacterBody3D, type_id: String, offset: Vector3 = Vector3(0, 4, -9)) -> Node:
	var boss = world.SpawnManager.SpawnBossAt(type_id, player.global_position + offset)
	if boss == null:
		return null
	for _i in range(3):
		await get_tree().physics_frame
	await get_tree().process_frame
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part):
			part.set_physics_process(false)
	if is_instance_valid(boss):
		boss.set_physics_process(false)
	return boss


func _bar(world: Node) -> Control:
	return world.get_node("MainGameUI").find_child("BossHealthBar", true, false)


func _bar_text(bar: Control) -> Array:
	var cur: Label = bar.find_child("Current", true, false)
	var sep: Label = bar.find_child("Separator", true, false)
	var mx: Label = bar.find_child("Maximum", true, false)
	return [cur.text, sep.text, mx.text]


func test_special_boss_bar_health_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var bar := _bar(world)
	assert_object(bar).is_not_null()
	if bar == null:
		return
	assert_bool(ResourceLoader.exists("res://resources/images/NPC_Head_Boss_26.png")).is_true()
	var head26: Texture2D = load("res://resources/images/NPC_Head_Boss_26.png")
	assert_object(head26).is_not_null()
	if head26 != null:
		assert_vector(head26.get_size()).is_equal(Vector2(30, 28))

	# ── Pirate Ship (vanilla PirateShipBigProgressBar) ──
	await _clear_bosses()
	world.SetWorldDifficulty("Classic")
	var ship = await _spawn_boss(world, player, "PirateShip")
	assert_object(ship).override_failure_message("PirateShip failed to spawn").is_not_null()
	if ship == null:
		return
	var cannons = get_tree().get_nodes_in_group("pirate_ship_cannon")
	assert_int(cannons.size()).override_failure_message(
		"Flying Dutchman should have four cannon parts").is_equal(4)
	for cannon in cannons:
		assert_int(int(cannon.Health.MaxHealth)).is_equal(2000)
	assert_bool(bool(ship.HideBossHealthBar)).is_false()
	assert_int(int(ship.DisplayHealthMax)).override_failure_message(
		"PirateShip bar max 4x2000").is_equal(8000)
	assert_int(int(ship.DisplayHealthCurrent)).is_equal(8000)
	cannons[0].Health.CurrentHealth = 1500
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ship.DisplayHealthCurrent)).override_failure_message(
		"PirateShip current sums cannon healths").is_equal(7500)
	assert_bool(bar.visible).is_true()
	assert_array(_bar_text(bar)).is_equal(["7500", "/", "8000"])
	assert_int(int(bar.FillWidth)).override_failure_message(
		"PirateShip bar width 456*7500/8000 rounded even").is_equal(426)
	assert_bool(bar.HeadTextureForTest != null and
		str(bar.HeadTextureForTest.resource_path).ends_with("NPC_Head_Boss_26.png")).override_failure_message(
		"PirateShip bar must use NPC_Head_Boss_26").is_true()
	cannons[1].Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ship.DisplayHealthCurrent)).override_failure_message(
		"Destroyed cannon excluded from current").is_equal(5500)
	assert_int(int(ship.DisplayHealthMax)).is_equal(8000)
	assert_array(_bar_text(bar)).is_equal(["5500", "/", "8000"])
	assert_int(int(bar.FillWidth)).is_equal(312)

	# ── Martian Saucer (vanilla MartianSaucerBigProgressBar) ──
	await _clear_bosses()
	world.SetWorldDifficulty("Classic")
	var saucer = await _spawn_boss(world, player, "MartianSaucer")
	assert_object(saucer).override_failure_message("MartianSaucer failed to spawn").is_not_null()
	if saucer == null:
		return
	var saucer_parts = get_tree().get_nodes_in_group("martian_saucer_part")
	assert_int(saucer_parts.size()).is_equal(4)
	var turret: Node = null
	for part in saucer_parts:
		if bool(part.IsTurret):
			turret = part
			break
	assert_object(turret).is_not_null()
	assert_int(int(saucer.DisplayHealthMax)).override_failure_message(
		"Classic Saucer max excludes core: 2x5000 + 2x3500").is_equal(17000)
	assert_int(int(saucer.DisplayHealthCurrent)).is_equal(17000)
	turret.Health.CurrentHealth = 4000
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(saucer.DisplayHealthCurrent)).is_equal(16000)
	assert_array(_bar_text(bar)).is_equal(["16000", "/", "17000"])
	assert_int(int(bar.FillWidth)).is_equal(428)
	assert_bool(bar.HeadTextureForTest != null and
		str(bar.HeadTextureForTest.resource_path).ends_with("NPC_Head_Boss_9.png")).is_true()

	await _clear_bosses()
	world.SetWorldDifficulty("Expert")
	var expert_saucer = await _spawn_boss(world, player, "MartianSaucer")
	assert_object(expert_saucer).is_not_null()
	if expert_saucer == null:
		return
	var expert_parts = get_tree().get_nodes_in_group("martian_saucer_part")
	assert_int(expert_parts.size()).is_equal(4)
	var exp_turret: Node = null
	var exp_cannon: Node = null
	for part in expert_parts:
		if bool(part.IsTurret) and exp_turret == null:
			exp_turret = part
		elif not bool(part.IsTurret) and exp_cannon == null:
			exp_cannon = part
	assert_object(exp_turret).is_not_null()
	assert_object(exp_cannon).is_not_null()
	var core_max := int(expert_saucer.Health.MaxHealth)
	var turret_max := int(exp_turret.Health.MaxHealth)
	var cannon_max := int(exp_cannon.Health.MaxHealth)
	assert_int(turret_max).is_equal(8500)
	assert_int(cannon_max).is_equal(5950)
	var expected_expert_max := turret_max * 2 + cannon_max * 2 + core_max
	assert_int(int(expert_saucer.DisplayHealthMax)).override_failure_message(
		"Expert Saucer max adds core HP").is_equal(expected_expert_max)
	assert_int(int(expert_saucer.DisplayHealthCurrent)).is_equal(expected_expert_max)
	exp_turret.Health.CurrentHealth -= 1000
	expert_saucer.Health.CurrentHealth -= 2000
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(expert_saucer.DisplayHealthCurrent)).override_failure_message(
		"Expert Saucer current includes core + living parts").is_equal(expected_expert_max - 3000)

	# ── Golem (vanilla GolemHeadProgressBar) ──
	await _clear_bosses()
	world.SetWorldDifficulty("Classic")
	var golem = await _spawn_boss(world, player, "Golem")
	assert_object(golem).override_failure_message("Golem failed to spawn").is_not_null()
	if golem == null:
		return
	var head: Node = null
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and str(part.TypeId) == "GolemHead":
			head = part
			break
	assert_object(head).override_failure_message("Golem attached head part missing").is_not_null()
	if head == null:
		return
	var body_max := int(golem.Health.MaxHealth)
	var golem_head_max := int(head.Health.MaxHealth)
	assert_int(int(golem.DisplayHealthMax)).override_failure_message(
		"Golem max = body + attached head").is_equal(body_max + golem_head_max)
	assert_int(int(golem.DisplayHealthCurrent)).is_equal(body_max + golem_head_max)
	head.Health.CurrentHealth -= 1500
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(golem.DisplayHealthCurrent)).is_equal(body_max + golem_head_max - 1500)
	assert_array(_bar_text(bar)).is_equal([str(body_max + golem_head_max - 1500), "/", str(body_max + golem_head_max)])
	assert_bool(bar.HeadTextureForTest != null and
		str(bar.HeadTextureForTest.resource_path).ends_with("NPC_Head_Boss_5.png")).is_true()
	head.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(golem.DisplayHealthCurrent)).override_failure_message(
		"Dead attached head excluded; Free Head not counted").is_equal(int(golem.Health.CurrentHealth))
	assert_int(int(golem.DisplayHealthMax)).override_failure_message(
		"Golem max keeps attached-head reference HP").is_equal(body_max + golem_head_max)
