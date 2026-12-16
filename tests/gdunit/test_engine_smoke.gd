class_name TestEngineSmoke
extends GdUnitTestSuite


func test_engine_and_voxel_pins_match_lock() -> void:
	var pins = JSON.parse_string(FileAccess.get_file_as_string("res://specified_godot.lock"))
	var godot = Engine.get_version_info()
	var voxel = Engine.get_singleton("VoxelEngine")

	assert_object(voxel).is_not_null()
	assert_bool(ClassDB.class_exists("CSharpScript")).is_true()
	assert_dict(pins).is_not_null()
	assert_str(str(godot.hash)).is_equal(str(pins.godot.hash))
	assert_str(str(voxel.get_version_git_hash())).is_equal(str(pins.voxel.hash))


func test_voxel_buffer_type_channel_round_trip() -> void:
	var buffer = ClassDB.instantiate("VoxelBuffer")
	buffer.create(16, 16, 16)
	buffer.fill_area(3, Vector3i.ZERO, Vector3i(16, 4, 16), 0)
	assert_int(buffer.get_voxel(15, 3, 15, 0)).is_equal(3)
	assert_int(buffer.get_voxel(0, 4, 0, 0)).is_equal(0)


func test_shared_generator_stays_pinned_across_world_reloads() -> void:
	# Regression test for Godot C# RefCounted GCHandle swap race:
	# generator.tres must keep native refcount >= 2 even after a world is freed
	# (plus +1 for our local reference here => >= 3) so it never transitions to a
	# weak GCHandle while Voxel Tools worker threads or scene reloads touch it.
	for _cycle in range(3):
		var world := WorldTestHelper.spawn_world(self, true)
		for _f in range(5):
			await get_tree().physics_frame
		await WorldTestHelper.dispose_world(self, world)
		var gen: Resource = load("res://src/generator.tres")
		assert_object(gen).is_not_null()
		assert_int(gen.get_reference_count()).is_greater_equal(3)
