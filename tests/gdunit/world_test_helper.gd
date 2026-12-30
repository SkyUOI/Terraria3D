class_name WorldTestHelper
extends RefCounted

# Shared scene bootstrapper for GdUnitTestSuite integration suites.

const STANDARD_TOWN_NPCS := [
	"Guide", "Merchant", "Nurse", "Demolitionist", "ArmsDealer", "Dryad",
	"GoblinTinkerer", "Clothier", "Wizard", "Steampunker", "DyeTrader",
	"PartyGirl", "Cyborg", "Painter", "WitchDoctor", "Pirate", "Stylist",
	"Angler", "TaxCollector", "Truffle", "Mechanic", "Golfer", "BestiaryGirl",
	"Princess", "TravellingMerchant", "SkeletonMerchant", "OldMan",
	"TownCat", "TownDog", "TownBunny",
	"TownSlimeBlue", "TownSlimeGreen", "TownSlimeOld", "TownSlimePurple",
	"TownSlimeRainbow", "TownSlimeRed", "TownSlimeYellow", "TownSlimeCopper",
]


static func spawn_world(suite: GdUnitTestSuite, disable_collisions: bool = false) -> Node:
	var world: Node = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	if DisplayServer.get_name() == "headless":
		viewer.requires_visuals = false
	if disable_collisions:
		viewer.requires_collisions = false
	suite.get_tree().root.add_child(world)
	# Keep seasonal regression tests deterministic regardless of system date.
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	return world


static func _resolve_world(tree: SceneTree, world: Node = null) -> Node:
	if world != null and is_instance_valid(world):
		return world
	if tree == null:
		return null
	if tree.current_scene != null and is_instance_valid(tree.current_scene) and tree.current_scene.get("SpawnManager") != null:
		return tree.current_scene
	for child in tree.root.get_children():
		if is_instance_valid(child) and child.get("SpawnManager") != null:
			return child
	return null


## Find an active town NPC by TypeId, or spawn it via SpawnManager when a test
## explicitly exercises that NPC in a fresh vanilla world (which starts with
## only the vanilla starter NPC + OldMan).
static func ensure_town_npc(tree: SceneTree, type_id: String, world: Node = null, ox: int = 6, oz: int = -6) -> Node:
	if tree == null:
		return null
	for npc in tree.get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == type_id:
			return npc
	var main := _resolve_world(tree, world)
	if main == null or main.SpawnManager == null:
		return null
	main.SpawnManager.SpawnNpcNearSpawn(type_id, ox, oz)
	for npc in tree.get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == type_id:
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
			return npc
	return null


## Populate the standard town NPC / pet / slime roster for roster-wide tests.
static func populate_town_npcs_for_test(world: Node, type_ids: Array = []) -> void:
	if world == null or not is_instance_valid(world) or world.SpawnManager == null:
		return
	var ids: Array = type_ids if type_ids.size() > 0 else STANDARD_TOWN_NPCS
	var tree := world.get_tree()
	var existing := {}
	if tree != null:
		for npc in tree.get_nodes_in_group("npc"):
			if is_instance_valid(npc) and not npc.is_queued_for_deletion():
				existing[str(npc.TypeId)] = true
	var idx := 0
	for raw_id in ids:
		var id := str(raw_id)
		if existing.has(id):
			continue
		var ox := ((idx % 7) - 3) * 4 + 6
		var oz := ((idx / 7) - 2) * 4 - 6
		idx += 1
		world.SpawnManager.SpawnNpcNearSpawn(id, ox, oz)
		existing[id] = true


static func wait_for_player_floor(
	suite: GdUnitTestSuite,
	player: CharacterBody3D,
	required_frames: int = 15,
	max_frames: int = 1800,
) -> bool:
	var on_floor := 0
	for _i in range(max_frames):
		await suite.get_tree().physics_frame
		if player.is_on_floor():
			on_floor += 1
			if on_floor >= required_frames:
				return true
	return false


## Shared deterministic test-world setup helper (stops natural spawns, freezes clock &
## weather, parks NPCs, and gives the player invulnerable test HP).
static func spawn_clean_world(
	suite: GdUnitTestSuite,
	disable_player_physics: bool = false,
	disable_collisions: bool = false,
) -> Dictionary:
	var world: Node = spawn_world(suite, disable_collisions)
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await wait_for_player_floor(suite, player)
	if not settled:
		await dispose_world(suite, world)
		return {}
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in suite.get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in suite.get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	if disable_player_physics:
		player.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await suite.get_tree().process_frame
	return {"world": world, "player": player}


static func dispose_world(suite: GdUnitTestSuite, world: Node) -> void:
	if is_instance_valid(world):
		world.queue_free()
	await suite.get_tree().create_timer(0.2).timeout
	# Complete managed finalization while Godot is alive and before the next
	# PackedScene.instantiate can race finalizers for the previous world.
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await suite.get_tree().process_frame
