extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for NPC-ITEM-TARGET-DUMMY-PARITY:
# Vanilla Item 3202 Target Dummy places tile 378 (2x3); TETrainingDummy activates NPC 488
# with 1000 HP, 0 DEF, 0 damage and immortal=true. Hits never reduce life, show damage/
# DPS, clamp recoil ticks to 20..120 (4/6 ticks per frame across 11 frames), and breaking
# the placed dummy tile drops the TargetDummy item instead of NPC loot.

func _write_world() -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world()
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
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _dummy_drop_count() -> int:
	var total := 0
	for drop in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop) and str(drop.ItemId) == "TargetDummy":
			total += int(drop.Amount)
	return total

func test_target_dummy_place_immortal_hits_recoil_dps_and_break_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var cell := base + Vector3i(4, 4, 4)
	var tool = world.Terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	# Build a clear platform around the 2x3 TargetDummy tile so nearby sloped terrain
	# cannot push its physics body during the settle check.
	for x in range(-2, 4):
		for z in range(-2, 3):
			tool.set_voxel(cell + Vector3i(x, -1, z), stone)
			for y in range(0, 6):
				tool.set_voxel(cell + Vector3i(x, y, z), 0)
	# Let the threaded voxel mesher rebuild collision for the edited platform before
	# spawning the physics body, otherwise the dummy free-falls through it.
	for _i in range(45):
		await get_tree().physics_frame
	await get_tree().process_frame

	player.ClearMainInventory()
	player.GiveItem("TargetDummy", 1)
	assert_bool(player.SelectItemById("TargetDummy")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"TargetDummy placement should succeed on valid floor").is_true()
	assert_int(player.CountInventoryItem("TargetDummy")).is_equal(0)
	for _i in range(3):
		await get_tree().physics_frame
	await get_tree().process_frame

	var furn: Node = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "TargetDummy":
			furn = node
	assert_object(furn).override_failure_message("Placed TargetDummy furniture missing").is_not_null()
	if furn == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(furn.FurnitureId)).is_equal("TargetDummy")
	assert_bool(bool(furn.is_in_group("floor_models"))).is_true()
	var static_model := furn.get_child(0) as MeshInstance3D
	assert_object(static_model).override_failure_message(
		"Static furniture model must remain first child for placed-model registry").is_not_null()
	if static_model != null:
		assert_bool(static_model.visible).override_failure_message(
			"Static furniture mesh must be hidden behind live TargetDummy enemy").is_false()

	var dummy := furn.get_node_or_null("TrainingDummyEnemy")
	assert_object(dummy).override_failure_message(
		"TargetDummy placement must spawn TrainingDummyEnemy child").is_not_null()
	if dummy == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(dummy.TypeId)).is_equal("TargetDummy")
	assert_bool(bool(dummy.Immortal)).override_failure_message("NPC 488 must be immortal").is_true()
	assert_int(int(dummy.Health.MaxHealth)).is_equal(1000)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(1000)
	assert_bool(bool(dummy.IsDead)).is_false()
	assert_int(int(dummy.ContactDamage)).is_equal(0)
	assert_bool(dummy.is_in_group("enemy")).is_true()
	assert_bool(bool(dummy.get_node("Ai").is_physics_processing())).override_failure_message(
		"TargetDummy AI must be disabled (AI_092 static)").is_false()
	assert_bool(world.WorldEvents.HasBestiarySighted("TargetDummy")).override_failure_message(
		"Placing dummy should record Bestiary sight").is_true()
	if ResourceLoader.exists("res://src/entities/enemies/models/TargetDummy.scn"):
		assert_object(dummy.get_node_or_null("Enemy3dModel")).override_failure_message(
			"TargetDummy 3D model should be attached when model asset exists").is_not_null()
	else:
		var fallback_sprite = dummy.get_node_or_null("Hd2dSprite")
		assert_object(fallback_sprite).override_failure_message(
			"TargetDummy fallback Hd2dSprite missing in clean baseline").is_not_null()
		if fallback_sprite != null:
			assert_str(str(fallback_sprite.SpriteName)).is_equal("NPC_488")

	# Wait for physics settle and confirm the dummy stays put (no AI chase/contact).
	var home_pos: Vector3 = dummy.global_position
	for _i in range(20):
		await get_tree().physics_frame
	assert_float(dummy.global_position.distance_to(home_pos)).is_less(0.35)

	# First hit: damage shown / DPS recorded / recoil starts, but life stays 1000 and alive.
	var dps_before := int(player.CurrentInfoDps())
	dummy.TakeDamage(50, Vector3.RIGHT, 5.0, 0)
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Target Dummy life must not decrease").is_equal(1000)
	assert_int(int(dummy.Health.MaxHealth)).is_equal(1000)
	assert_bool(bool(dummy.IsDead)).is_false()
	assert_int(int(dummy.TargetDummyHitCount)).is_equal(1)
	assert_int(int(dummy.TargetDummyLastDamage)).is_greater_equal(50)
	assert_int(int(dummy.TargetDummyAnimationFrame)).is_greater(0)
	assert_float(float(dummy.TargetDummyRecoilTicks)).is_greater(0.0)
	assert_int(int(player.CurrentInfoDps())).override_failure_message(
		"Target Dummy hit should record DPS meter damage").is_greater(dps_before)

	# Invincibility frames suppress an immediate second hit.
	dummy.TakeDamage(30, Vector3.LEFT, 5.0, 0)
	assert_int(int(dummy.TargetDummyHitCount)).is_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(1000)

	# Recoil ticks decay over time and animation returns toward idle.
	var recoil_before := float(dummy.TargetDummyRecoilTicks)
	await get_tree().create_timer(0.2).timeout
	assert_float(float(dummy.TargetDummyRecoilTicks)).is_less(recoil_before)

	# After i-frames expire, direction flips and a huge lethal hit still leaves 1000 HP.
	await get_tree().create_timer(0.75).timeout
	dummy.TakeDamage(100, Vector3.LEFT, 5.0, 0)
	assert_int(int(dummy.TargetDummyHitCount)).is_equal(2)
	assert_int(int(dummy.TargetDummyHitDirection)).is_equal(-1)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(1000)
	await get_tree().create_timer(0.75).timeout
	dummy.TakeDamage(999999, Vector3.RIGHT, 5.0, 0)
	assert_int(int(dummy.TargetDummyHitCount)).is_equal(3)
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Even 999999 damage must not kill an immortal Training Dummy").is_equal(1000)
	assert_bool(bool(dummy.IsDead)).is_false()
	assert_int(_dummy_drop_count()).override_failure_message(
		"Immortal dummy hits must not drop loot").is_equal(0)

	# Breaking the placed tile removes the live dummy and drops Item 3202 TargetDummy.
	# Vanilla furniture HitTile accumulation needs 100 damage: CopperPickaxe (35) x 3 hits.
	var drops_before := _dummy_drop_count()
	for _strike in range(3):
		assert_bool(player.HitVoxelWithTool(cell + Vector3i(1, 2, 0), "CopperPickaxe")).override_failure_message(
			"Pickaxe should mine TargetDummy furniture").is_true()
		await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(not is_instance_valid(dummy) or dummy.is_queued_for_deletion()).override_failure_message(
		"Mined dummy must despawn its live enemy").is_true()
	assert_int(_dummy_drop_count() - drops_before).override_failure_message(
		"Mined TargetDummy should drop one item").is_equal(1)

	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)
