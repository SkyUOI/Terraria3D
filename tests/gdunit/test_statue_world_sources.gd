extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-STATUE-WORLD-SOURCES:
# All 54 remaining statue items are generated in world structures on solid floors,
# each has a placed model, and mining one with a pickaxe recovers its item.

const EXPECTED_STATUES := [
	"StarStatue", "SwordStatue", "SlimeStatue", "GoblinStatue", "ShieldStatue", "BatStatue",
	"SkeletonStatue", "ReaperStatue", "WomanStatue", "ImpStatue", "GargoyleStatue", "GloomStatue",
	"HornetStatue", "BombStatue", "CrabStatue", "HammerStatue", "PotionStatue", "SpearStatue",
	"CrossStatue", "JellyfishStatue", "BowStatue", "BoomerangStatue", "BootStatue", "ChestStatue",
	"AxeStatue", "CorruptStatue", "TreeStatue", "AnvilStatue", "PickaxeStatue", "EyeballStatue",
	"PillarStatue", "HeartStatue", "PotStatue", "SunflowerStatue", "KingStatue", "QueenStatue",
	"PiranhaStatue", "SharkStatue", "LihzahrdStatue", "LihzahrdWatcherStatue", "LihzahrdGuardianStatue",
	"WallCreeperStatue", "UnicornStatue", "DripplerStatue", "WraithStatue", "BoneSkeletonStatue",
	"UndeadVikingStatue", "MedusaStatue", "HarpyStatue", "PigronStatue", "HopliteStatue",
	"GraniteGolemStatue", "ZombieArmStatue", "BloodZombieStatue",
]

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

func _generator_cell(world: Node, origin: Vector3i, local: Vector3i) -> int:
	var buf := VoxelBuffer.new()
	buf.create(3, 4, 3)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return int(buf.get_voxel(local.x, local.y, local.z, 0))

func test_statue_world_sites_are_generated_and_mineable() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var found := {}
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			var id := str(node.FurnitureId)
			if EXPECTED_STATUES.has(id):
				found[id] = node
	for id in EXPECTED_STATUES:
		assert_bool(found.has(id)).override_failure_message(
			"Missing generated statue " + str(id)).is_true()
		if not found.has(id):
			continue
		var statue: Node3D = found[id]
		var pos: Vector3i = statue.VoxelPos
		var origin := pos + Vector3i(-1, -1, -1)
		assert_int(_generator_cell(world, origin, Vector3i(1, 2, 1))).override_failure_message(
			"%s must be in air at %s" % [str(id), str(pos)]).is_equal(0)
		assert_int(_generator_cell(world, origin, Vector3i(1, 0, 1))).override_failure_message(
			"%s must have solid floor below %s" % [str(id), str(pos)]).is_greater(0)

	var temple_statue: Node3D = found.get("LihzahrdStatue")
	assert_object(temple_statue).override_failure_message("Missing LihzahrdStatue").is_not_null()
	if temple_statue != null:
		player.ClearMainInventory()
		var before := 0
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and str(drop.ItemId) == "LihzahrdStatue":
				before += int(drop.Amount)
		# Vanilla floor furniture needs 100 damage: CopperPickaxe 35 x 3 hits.
		for _i in range(2):
			assert_bool(player.HitVoxelWithTool(temple_statue.VoxelPos, "CopperPickaxe")).override_failure_message(
				"LihzahrdStatue should accumulate HitTile damage before breaking").is_true()
			assert_bool(not temple_statue.is_queued_for_deletion()).is_true()
		assert_bool(player.HitVoxelWithTool(temple_statue.VoxelPos, "CopperPickaxe")).override_failure_message(
			"Mining LihzahrdStatue should succeed on the 3rd hit").is_true()
		await get_tree().process_frame
		var after := 0
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and str(drop.ItemId) == "LihzahrdStatue":
				after += int(drop.Amount)
		assert_int(after - before).override_failure_message(
			"Mining LihzahrdStatue should drop its item").is_equal(1)
		assert_bool(not is_instance_valid(temple_statue) or temple_statue.is_queued_for_deletion()).override_failure_message(
			"Mined statue should be removed").is_true()
	await Helper.dispose_world(self, world)
