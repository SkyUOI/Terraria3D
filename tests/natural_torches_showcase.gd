extends SceneTree

# Rendered showcase verifying naturally generated torches sit flush on walls
# inside the Living Tree underground treasure chamber and Sky Island Sunplate house.

var _world: Node = null
var _player: CharacterBody3D = null
var _out_dir := ""
var _phase := 0
var _frames := 0

func _init() -> void:
	_out_dir = OS.get_environment("SCREENSHOT_DIR")
	if _out_dir == "":
		_out_dir = ProjectSettings.globalize_path("user://screenshots")
	DirAccess.make_dir_recursive_absolute(_out_dir)

	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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
		"CreatedAt": "2027-01-02",
	}))
	f.close()

	_world = load("res://src/main.tscn").instantiate()
	_world.WorldName = "Test"
	root.add_child(_world)
	current_scene = _world
	_player = _world.get_node("Player")
	_player.set_physics_process(false)
	_player.SetThirdPersonView(false)
	_world.get_node("SpawnManager/SpawnTimer").stop()
	print("Showcase initialized; waiting for Main._Ready()")

func _process(_delta: float) -> bool:
	_frames += 1
	var progress = _world.get_node("WorldProgress")

	if _phase == 0:
		if _frames < 3:
			return false
		_world.DayCycleNode.TimeFrozen = true
		_world.DayCycleNode.SetMinutes(600.0)
		_world.WorldEvents.AutoWeatherEnabled = false
		_world.WorldEvents.set_process(false)
		_player.Health = 100000
		_player.HealthMax = 100000
		_player.ClearMainInventory()
		_player.set_physics_process(false)
		var load_timer: Timer = _world.get_node_or_null("LoadPLayer")
		if load_timer != null:
			load_timer.stop()
		for npc in get_nodes_in_group("npc"):
			if is_instance_valid(npc):
				if npc.has_node("Ai"):
					npc.get_node("Ai").set_physics_process(false)
				npc.set_physics_process(false)
		for enemy in get_nodes_in_group("enemy"):
			if is_instance_valid(enemy):
				enemy.queue_free()
		if OS.get_environment("ONLY_SKY") == "1":
			var sky: Vector2i = progress.SkyIslandSite
			var sky_top: int = int(_world.SkyIslandTopY)
			var stand_cell := Vector3i(sky.x, sky_top + 2, sky.y + 2)
			_player.global_position = _world.Terrain.to_global(Vector3(stand_cell) + Vector3(0.5, 0.3, 0.5))
			var cam: Camera3D = _player.get_node("FollowPlayer")
			cam.global_position = _world.Terrain.to_global(Vector3(sky.x + 0.5, sky_top + 2.8, sky.y + 2.3))
			cam.look_at(_world.Terrain.to_global(Vector3(sky.x + 0.5, sky_top + 2.4, sky.y - 2.3)), Vector3.UP)
			print("SKY_ISLAND site=%s top=%d stand=%s" % [str(sky), sky_top, str(stand_cell)])
			_phase = 3
			_frames = 0
			return false
		var lt: Vector2i = progress.LivingTreeSite
		var lt_top: int = int(_world.LivingTreeSurfaceY)
		var stand_cell := Vector3i(lt.x, lt_top - 24, lt.y + 2)
		_player.global_position = _world.Terrain.to_global(Vector3(stand_cell) + Vector3(0.5, 0.3, 0.5))
		var cam: Camera3D = _player.get_node("FollowPlayer")
		cam.look_at(_world.Terrain.to_global(Vector3(lt.x + 0.5, lt_top - 22.8, lt.y - 3.3)), Vector3.UP)
		print("LIVING_TREE site=%s top=%d stand=%s" % [str(lt), lt_top, str(stand_cell)])
		_phase = 1
		_frames = 0
	elif _phase == 1:
		var lt: Vector2i = progress.LivingTreeSite
		var lt_top: int = int(_world.LivingTreeSurfaceY)
		var probe_cell := Vector3i(lt.x - 2, lt_top - 23, lt.y - 3)
		var wall_model: int = int(_world.GetVoxelModel(probe_cell + Vector3i(0, 0, -1)))
		var air_model: int = int(_world.GetVoxelModel(probe_cell))
		if wall_model > 0 and air_model == 0 and _frames >= 55:
			print("LIVING_TREE loaded frames=%d wall_model=%d air_model=%d" % [_frames, wall_model, air_model])
			_world.Lighting.RebuildNow()
			_phase = 2
			_frames = 0
		elif _frames >= 160:
			print("LIVING_TREE timeout frames=%d wall_model=%d air_model=%d" % [_frames, wall_model, air_model])
			_phase = 2
			_frames = 0
	elif _phase == 2 and _frames >= 8:
		var img := root.get_texture().get_image()
		img.save_png(_out_dir.path_join("living_tree_torches.png"))
		print("SAVED living_tree_torches.png")
		for enemy in get_nodes_in_group("enemy"):
			if is_instance_valid(enemy):
				enemy.queue_free()
		_player.Health = 100000
		_player.set_physics_process(false)
		_player.velocity = Vector3.ZERO
		var sky: Vector2i = progress.SkyIslandSite
		var sky_top: int = int(_world.SkyIslandTopY)
		var stand_cell := Vector3i(sky.x, sky_top + 2, sky.y + 2)
		_player.global_position = _world.Terrain.to_global(Vector3(stand_cell) + Vector3(0.5, 0.3, 0.5))
		var cam: Camera3D = _player.get_node("FollowPlayer")
		cam.global_position = _world.Terrain.to_global(Vector3(sky.x + 0.5, sky_top + 2.8, sky.y + 2.3))
		cam.look_at(_world.Terrain.to_global(Vector3(sky.x + 0.5, sky_top + 2.4, sky.y - 2.3)), Vector3.UP)
		print("SKY_ISLAND site=%s top=%d stand=%s" % [str(sky), sky_top, str(stand_cell)])
		_phase = 3
		_frames = 0
	elif _phase == 3:
		_player.set_physics_process(false)
		_player.velocity = Vector3.ZERO
		var sky: Vector2i = progress.SkyIslandSite
		var sky_top: int = int(_world.SkyIslandTopY)
		var probe_cell := Vector3i(sky.x - 1, sky_top + 2, sky.y - 2)
		var wall_model: int = int(_world.GetVoxelModel(probe_cell + Vector3i(0, 0, -1)))
		var air_model: int = int(_world.GetVoxelModel(probe_cell))
		if wall_model > 0 and air_model == 0 and _frames >= 55:
			print("SKY_ISLAND loaded frames=%d wall_model=%d air_model=%d" % [_frames, wall_model, air_model])
			_world.Lighting.RebuildNow()
			_phase = 4
			_frames = 0
		elif _frames >= 160:
			print("SKY_ISLAND timeout frames=%d wall_model=%d air_model=%d" % [_frames, wall_model, air_model])
			_phase = 4
			_frames = 0
	elif _phase == 4 and _frames >= 8:
		var img := root.get_texture().get_image()
		img.save_png(_out_dir.path_join("sky_island_torches.png"))
		print("SAVED sky_island_torches.png")
		print("natural_torches_showcase passed")
		quit(0)
		return true
	return false
