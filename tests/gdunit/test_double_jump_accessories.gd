extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 horseshoes and double-jump accessories:
# - LuckyHorseshoe 158 / ObsidianHorseshoe 396 and horseshoe balloons grant noFallDmg
#   + hasLuck_LuckyHorseshoe (+0.05 equipment luck); stoned falls are unaffected.
# - Balloon bundles grant jumpBoost + double jump options:
#   Cloud 0.75, Sail 1.25, Blizzard 1.5, Fart 2.0, Sandstorm 3.0 (jumpHeight ticks).
# - Priority: Sandstorm > Blizzard > Fart > Sail > Cloud; all options refill on ground.

const ITEM_CASES := [
	{"id": "LuckyHorseshoe", "no_fall": true, "luck": true, "jump_boost": false, "cloud": false, "sand": false, "blizz": false, "fart": false, "sail": false},
	{"id": "ObsidianHorseshoe", "no_fall": true, "luck": true, "jump_boost": false, "cloud": false, "sand": false, "blizz": false, "fart": false, "sail": false},
	{"id": "CloudinaBalloon", "no_fall": false, "luck": false, "jump_boost": true, "cloud": true, "sand": false, "blizz": false, "fart": false, "sail": false},
	{"id": "BlizzardinaBottle", "no_fall": false, "luck": false, "jump_boost": false, "cloud": false, "sand": false, "blizz": true, "fart": false, "sail": false},
	{"id": "BlizzardinaBalloon", "no_fall": false, "luck": false, "jump_boost": true, "cloud": false, "sand": false, "blizz": true, "fart": false, "sail": false},
	{"id": "SandstorminaBottle", "no_fall": false, "luck": false, "jump_boost": false, "cloud": false, "sand": true, "blizz": false, "fart": false, "sail": false},
	{"id": "SandstorminaBalloon", "no_fall": false, "luck": false, "jump_boost": true, "cloud": false, "sand": true, "blizz": false, "fart": false, "sail": false},
	{"id": "FartinaJar", "no_fall": false, "luck": false, "jump_boost": false, "cloud": false, "sand": false, "blizz": false, "fart": true, "sail": false},
	{"id": "FartInABalloon", "no_fall": false, "luck": false, "jump_boost": true, "cloud": false, "sand": false, "blizz": false, "fart": true, "sail": false},
	{"id": "TsunamiInABottle", "no_fall": false, "luck": false, "jump_boost": false, "cloud": false, "sand": false, "blizz": false, "fart": false, "sail": true},
	{"id": "SharkronBalloon", "no_fall": false, "luck": false, "jump_boost": true, "cloud": false, "sand": false, "blizz": false, "fart": false, "sail": true},
	{"id": "BundleofBalloons", "no_fall": false, "luck": false, "jump_boost": true, "cloud": true, "sand": true, "blizz": true, "fart": false, "sail": false},
	{"id": "BlueHorseshoeBalloon", "no_fall": true, "luck": true, "jump_boost": true, "cloud": true, "sand": false, "blizz": false, "fart": false, "sail": false},
	{"id": "WhiteHorseshoeBalloon", "no_fall": true, "luck": true, "jump_boost": true, "cloud": false, "sand": false, "blizz": true, "fart": false, "sail": false},
	{"id": "YellowHorseshoeBalloon", "no_fall": true, "luck": true, "jump_boost": true, "cloud": false, "sand": true, "blizz": false, "fart": false, "sail": false},
	{"id": "BalloonHorseshoeFart", "no_fall": true, "luck": true, "jump_boost": true, "cloud": false, "sand": false, "blizz": false, "fart": true, "sail": false},
	{"id": "BalloonHorseshoeSharkron", "no_fall": true, "luck": true, "jump_boost": true, "cloud": false, "sand": false, "blizz": false, "fart": false, "sail": true},
	{"id": "HorseshoeBundle", "no_fall": true, "luck": true, "jump_boost": true, "cloud": true, "sand": true, "blizz": true, "fart": false, "sail": false},
]

const DOUBLE_JUMP_FACTORS := {
	"CloudinaBalloon": [0.75],
	"BlizzardinaBottle": [1.5],
	"SandstorminaBottle": [3.0],
	"FartinaJar": [2.0],
	"TsunamiInABottle": [1.25],
	"BundleofBalloons": [3.0, 1.5, 0.75],
	"HorseshoeBundle": [3.0, 1.5, 0.75],
}

func _spawn_world(disable_physics: bool = true) -> Array:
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
	player.set_process(false)
	if disable_physics:
		player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ClearDoubleJumpOptionsForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _equip_list(player: CharacterBody3D, item_ids: Array) -> void:
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearDoubleJumpOptionsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"EquipAccessory failed for " + str(item_id)).is_true()
		player.ClearMainInventory()

func test_horseshoe_balloon_flags_no_fall_luck_and_priority() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for case in ITEM_CASES:
		var item_id := str(case["id"])
		_equip_list(player, [item_id])
		assert_bool(bool(player.NoFallDamageActive)).override_failure_message(
			item_id + " noFallDmg").is_equal(bool(case["no_fall"]))
		assert_bool(bool(player.HasLuckyHorseshoeEffect)).override_failure_message(
			item_id + " lucky horseshoe").is_equal(bool(case["luck"]))
		assert_bool(bool(player.BootJumpBoostActive)).override_failure_message(
			item_id + " jumpBoost").is_equal(bool(case["jump_boost"]))
		assert_bool(bool(player.HasCloudDoubleJumpOption)).override_failure_message(
			item_id + " Cloud option").is_equal(bool(case["cloud"]))
		assert_bool(bool(player.HasSandstormDoubleJumpOption)).override_failure_message(
			item_id + " Sandstorm option").is_equal(bool(case["sand"]))
		assert_bool(bool(player.HasBlizzardDoubleJumpOption)).override_failure_message(
			item_id + " Blizzard option").is_equal(bool(case["blizz"]))
		assert_bool(bool(player.HasFartDoubleJumpOption)).override_failure_message(
			item_id + " Fart option").is_equal(bool(case["fart"]))
		assert_bool(bool(player.HasSailDoubleJumpOption)).override_failure_message(
			item_id + " Sail option").is_equal(bool(case["sail"]))
		player.RefreshDoubleJumpOptionsForTest()
		var expected_count := int(case["cloud"]) + int(case["sand"]) + int(case["blizz"]) + int(case["fart"]) + int(case["sail"])
		assert_int(int(player.RemainingDoubleJumpOptionsForTest)).override_failure_message(
			item_id + " double jump option count").is_equal(expected_count)

	# No accessories: no noFallDmg/luck/options.
	_equip_list(player, [])
	assert_bool(bool(player.NoFallDamageActive)).is_false()
	assert_bool(bool(player.HasLuckyHorseshoeEffect)).is_false()
	assert_int(int(player.RemainingDoubleJumpOptionsForTest)).is_equal(0)

	# Priority and exact vanilla height factors for multi-option bundles.
	for item_id in DOUBLE_JUMP_FACTORS:
		_equip_list(player, [str(item_id)])
		player.RefreshDoubleJumpOptionsForTest()
		var factors: Array = DOUBLE_JUMP_FACTORS[item_id]
		for expected in factors:
			var got := float(player.ConsumeDoubleJumpOptionForTest())
			assert_float(got).override_failure_message(
				"%s double jump factor expected %.2f, got %.2f" % [str(item_id), float(expected), got]).is_equal_approx(float(expected), 0.001)
		assert_float(float(player.ConsumeDoubleJumpOptionForTest())).override_failure_message(
			str(item_id) + " should have no options left").is_equal_approx(0.0, 0.001)

	# hasLuck_LuckyHorseshoe is one +0.05 boolean and does not stack; ObsidianHorseshoe counts.
	_equip_list(player, [])
	player.ClearAllBuffsForTest()
	var base_luck := float(player.Luck)
	_equip_list(player, ["LuckyHorseshoe"])
	assert_float(float(player.Luck) - base_luck).override_failure_message(
		"LuckyHorseshoe +0.05 luck").is_equal_approx(0.05, 0.0001)
	_equip_list(player, ["ObsidianHorseshoe"])
	assert_float(float(player.Luck) - base_luck).override_failure_message(
		"ObsidianHorseshoe +0.05 luck").is_equal_approx(0.05, 0.0001)
	_equip_list(player, ["BlueHorseshoeBalloon"])
	assert_float(float(player.Luck) - base_luck).override_failure_message(
		"BlueHorseshoeBalloon +0.05 luck").is_equal_approx(0.05, 0.0001)
	_equip_list(player, ["LuckyHorseshoe", "ObsidianHorseshoe", "HorseshoeBundle"])
	assert_float(float(player.Luck) - base_luck).override_failure_message(
		"Multiple horseshoe luck booleans must not stack beyond +0.05").is_equal_approx(0.05, 0.0001)

	await Helper.dispose_world(self, world)

func _arena_spawn() -> Array:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var feet_cell_y := int(floor(terrain.to_local(player.global_position).y - float(player.FeetOffsetY) / 0.5))
	var floor_y := feet_cell_y - 1
	for x in range(base.x - 3, base.x + 18):
		for z in range(base.z - 2, base.z + 3):
			for y in range(feet_cell_y, feet_cell_y + 70):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, floor_y, z), int(world.GetBlockModel("Stone")))
	var stand_local := Vector3(base.x + 0.5, feet_cell_y + float(player.FeetOffsetY) / 0.5 + 0.05, base.z + 0.5)
	player.global_position = terrain.to_global(stand_local)
	player.velocity = Vector3.ZERO
	for _i in range(30):
		await get_tree().physics_frame
		if player.is_on_floor() and absf(float(player.velocity.y)) < 0.05:
			break
	assert_bool(player.is_on_floor()).is_true()
	return [world, player, terrain.to_global(stand_local)]

func test_no_fall_damage_horseshoes_and_balloons() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var stand_world: Vector3 = holder[2]
	for action in ["jump", "move_left", "move_right"]:
		Input.action_release(action)

	# Baseline: falling 20m (40 blocks) deals (40-25)*10 = 150 fall damage.
	_equip_list(player, [])
	var drop_pos := stand_world + Vector3(0.0, 20.0, 0.0)
	for case in [
		{"ids": [], "damaged": true},
		{"ids": ["LuckyHorseshoe"], "damaged": false},
		{"ids": ["ObsidianHorseshoe"], "damaged": false},
		{"ids": ["BlueHorseshoeBalloon"], "damaged": false},
		{"ids": ["HorseshoeBundle"], "damaged": false},
	]:
		_equip_list(player, case["ids"])
		player.Health = 1000
		player.ResetDamageInvincibilityForTest()
		player.velocity = Vector3.ZERO
		player.global_position = drop_pos
		for _i in range(100):
			await get_tree().physics_frame
			if player.is_on_floor() and _i > 5:
				break
		# Fall damage is evaluated at the start of the next Move tick after landing.
		await get_tree().physics_frame
		var took_damage := int(player.Health) < 1000
		assert_bool(took_damage).override_failure_message(
			"%s fall from 20m damaged=%s expected=%s (hp=%d)" % [
				str(case["ids"]), str(took_damage), str(case["damaged"]), int(player.Health)]).is_equal(bool(case["damaged"]))
		if not bool(case["damaged"]):
			assert_int(int(player.Health)).override_failure_message(
				str(case["ids"]) + " must prevent all normal fall damage").is_equal(1000)
		player.velocity = Vector3.ZERO
		player.global_position = stand_world
		for _i in range(10):
			await get_tree().physics_frame
	_equip_list(player, [])
	await Helper.dispose_world(self, world)

func _measure_double_jump_peak(player: CharacterBody3D, stand_world: Vector3) -> float:
	player.velocity = Vector3.ZERO
	player.global_position = stand_world
	for _i in range(15):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	for _i in range(3):
		await get_tree().physics_frame
	var ground_y := float(player.global_position.y)
	var peak := ground_y
	Input.action_press("jump")
	for _i in range(17):
		await get_tree().physics_frame
		peak = maxf(peak, float(player.global_position.y))
	Input.action_release("jump")
	await get_tree().physics_frame
	Input.action_press("jump")
	for _i in range(85):
		await get_tree().physics_frame
		peak = maxf(peak, float(player.global_position.y))
	Input.action_release("jump")
	for _i in range(90):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	return peak - ground_y

func test_double_jump_options_actual_physics() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var stand_world: Vector3 = holder[2]
	for action in ["jump", "move_left", "move_right"]:
		Input.action_release(action)

	# Baseline single held jump (~3.06m).
	_equip_list(player, [])
	var base_peak := await _measure_double_jump_peak(player, stand_world)
	# CloudInABottle/CloudinaBalloon: double jump adds height; Sandstorm/Fart/Blizzard > Cloud.
	var cloud_peak := 0.0
	for item_id in ["CloudInABottle", "CloudinaBalloon", "BlizzardinaBalloon",
			"FartInABalloon", "SharkronBalloon", "SandstorminaBalloon"]:
		_equip_list(player, [str(item_id)])
		player.RefreshDoubleJumpOptionsForTest()
		assert_bool(int(player.RemainingDoubleJumpOptionsForTest) > 0).override_failure_message(
			str(item_id) + " must provide a double jump option").is_true()
		var peak := await _measure_double_jump_peak(player, stand_world)
		if str(item_id) == "CloudinaBalloon":
			cloud_peak = peak
		assert_bool(peak > base_peak + 0.3).override_failure_message(
			"%s double jump peak %.3f should exceed single jump %.3f" % [
				str(item_id), peak, base_peak]).is_true()
		if str(item_id) == "SandstorminaBalloon":
			assert_bool(peak > cloud_peak + 1.0).override_failure_message(
				"Sandstorm in a Balloon peak %.3f should exceed Cloud in a Balloon %.3f" % [
					peak, cloud_peak]).is_true()

	# Bundle of Balloons has 3 options and priority Sandstorm > Blizzard > Cloud.
	_equip_list(player, ["BundleofBalloons"])
	player.RefreshDoubleJumpOptionsForTest()
	assert_int(int(player.RemainingDoubleJumpOptionsForTest)).is_equal(3)
	assert_float(float(player.ConsumeDoubleJumpOptionForTest())).is_equal_approx(3.0, 0.001)
	assert_bool(bool(player.CanDoubleJumpSandstormForTest)).is_false()
	assert_bool(bool(player.CanDoubleJumpBlizzardForTest)).is_true()
	assert_bool(bool(player.CanDoubleJumpCloudForTest)).is_true()
	assert_float(float(player.ConsumeDoubleJumpOptionForTest())).is_equal_approx(1.5, 0.001)
	assert_float(float(player.ConsumeDoubleJumpOptionForTest())).is_equal_approx(0.75, 0.001)
	assert_int(int(player.RemainingDoubleJumpOptionsForTest)).is_equal(0)

	_equip_list(player, [])
	await Helper.dispose_world(self, world)
