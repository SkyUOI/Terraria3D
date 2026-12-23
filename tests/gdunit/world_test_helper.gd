class_name WorldTestHelper
extends RefCounted

# Shared scene bootstrapper for GdUnitTestSuite integration suites.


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


static func dispose_world(suite: GdUnitTestSuite, world: Node) -> void:
	if is_instance_valid(world):
		world.queue_free()
	await suite.get_tree().create_timer(0.2).timeout
	# Complete managed finalization while Godot is alive and before the next
	# PackedScene.instantiate can race finalizers for the previous world.
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await suite.get_tree().process_frame
