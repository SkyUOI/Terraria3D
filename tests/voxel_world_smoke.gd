extends SceneTree

# Compares independently generated buffers and checks the real streamed collider.
# Use a disposable XDG_DATA_HOME. The main scene creates a world on first load.
var terrain: VoxelTerrain
var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start := Time.get_ticks_msec()

func _initialize():
	call_deferred("check_world")

func check_world():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	terrain = world.get_node("Terrarin")
	player = world.get_node("Player")
	if root.get_camera_3d() != player.get_node("FollowPlayer") or not terrain.scale.is_equal_approx(Vector3.ONE * 0.5):
		return fail("The player camera or terrain scale is incorrect.")
	var surface = generate(Vector3i(-25, 25, -23), Vector3i(50, 64, 48))
	var inset = generate(Vector3i(-17, 36, -11), Vector3i(32, 32, 32))
	for x in 32:
		for z in 32:
			for y in 32:
				if inset.get_voxel(x, y, z, 0) != surface.get_voxel(x + 8, y + 11, z + 12, 0):
					return fail("Tree or terrain mismatch where chunks overlap.")
	var library = terrain.mesher.library
	var grass = library.get_model_index_from_resource_name("grass")
	var dirt = library.get_model_index_from_resource_name("dirt")
	if surface.get_voxel(25, 25, 23, 0) != grass or surface.get_voxel(25, 26, 23, 0) != 0:
		return fail("Expected a clear spawn above ground at Y=50.")
	for depth in range(1, 5):
		if surface.get_voxel(25, 25 - depth, 23, 0) != dirt:
			return fail("Broken topsoil at depth %s." % depth)
	var trees = count_voxels(surface)
	for id in ["trunk", "leaves"]:
		if trees.get(library.get_model_index_from_resource_name(id), 0) == 0:
			return fail("No %s in the forest." % id)
	var origin = Vector3i(-32, -96, -32)
	var deep = generate(origin, Vector3i(64, 64, 64))
	var underground = count_voxels(deep)
	if underground.get(grass, 0) != 0 or underground.get(0, 0) == 0:
		return fail("Expected caves and no grass below the surface.")
	for id in ["copperore", "ironore", "silverore", "goldore"]:
		if underground.get(library.get_model_index_from_resource_name(id), 0) == 0:
			return fail("No vein of %s generated." % id)
	var lod1 = generate(origin, Vector3i(32, 32, 32), 1)
	for z in 32:
		for x in 32:
			for y in 32:
				if lod1.get_voxel(x, y, z, 0) != deep.get_voxel(x * 2, y * 2, z * 2, 0):
					return fail("LOD sampling moved an underground feature.")
	print("Surface, trees, ores, caves, LOD and overlapping buffers passed")

func generate(origin: Vector3i, size: Vector3i, lod := 0) -> VoxelBuffer:
	var buffer := VoxelBuffer.new()
	buffer.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buffer, origin, lod)
	return buffer

func count_voxels(buffer: VoxelBuffer) -> Dictionary:
	var counts := {}
	var size := buffer.get_size()
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var id = buffer.get_voxel(x, y, z, 0)
				counts[id] = counts.get(id, 0) + 1
	return counts

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.global_position.y < 26.4:
		fail("The player fell through the ground.")
	elif player.is_on_floor() and abs(player.global_position.y - 26.5) < 0.01:
		frames_on_floor += 1
		if frames_on_floor >= 120:
			print("World smoke passed at ", player.global_position)
			finish()
	else:
		frames_on_floor = 0
	if Time.get_ticks_msec() - start > 30000:
		fail("Timed out waiting for streamed terrain collision.")
	return false

func finish():
	finishing = true
	current_scene.queue_free()
	await create_timer(0.2).timeout
	quit()

func fail(reason: String):
	push_error(reason)
	quit(1)
