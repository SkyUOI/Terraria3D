extends SceneTree

# Rendered showcase for the Blender-built 3D chests, crafting stations and furniture.
# Run via capture-game.sh (requires a rendering display and SCREENSHOT_DIR).

var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D

func _initialize():
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func ground_y(x: float, z: float, fallback: float) -> float:
	var space := player.get_world_3d().direct_space_state
	var q := PhysicsRayQueryParameters3D.create(Vector3(x, fallback + 8.0, z), Vector3(x, fallback - 12.0, z))
	q.exclude = [player.get_rid()]
	var hit := space.intersect_ray(q)
	return hit.position.y if hit.has("position") else fallback

func spawn_model(path: String, x: float, z: float, base_y: float, yaw: float) -> void:
	var packed := load(path) as PackedScene
	if packed == null:
		push_error("Missing model: " + path)
		return
	var node := packed.instantiate() as Node3D
	node.position = Vector3(x, ground_y(x, z, base_y) + 0.01, z)
	node.rotation.y = yaw
	current_scene.add_child(node)

func run():
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	for _i in range(90):
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
	var base_y := player.global_position.y
	var cam := Camera3D.new()
	cam.fov = 62.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	# Row 1: all 3D chest families.
	var chests := ["chest_wood", "chest_gold", "chest_skyware", "chest_lihzahrd", "chest_shadow", "chest_crimson", "chest_jungle", "chest_corruption"]
	for i in chests.size():
		spawn_model("res://resources/model/%s.glb" % chests[i], -3.5 + i * 1.0, -2.4, base_y, 0.0)
	cam.global_position = player.global_position + Vector3(0.0, 1.25, 1.9)
	cam.look_at(player.global_position + Vector3(0.0, 0.28, -2.4), Vector3.UP)
	for _i in range(20):
		await physics_frame
	await shot("01_chest_family")

	# Remove chest row, show crafting stations + housing furniture.
	for node in current_scene.get_children():
		if node is Node3D and node.scene_file_path.begins_with("res://resources/model/"):
			node.queue_free()
	await process_frame
	var stations := ["station_workbench", "station_furnace", "station_ironanvil"]
	for i in stations.size():
		spawn_model("res://resources/model/%s.glb" % stations[i], -2.75 + i * 1.45, -2.4, base_y, 0.20)
	var furniture := ["furniture_woodentable", "furniture_woodenchair", "furniture_woodendoor", "furniture_woodplatform"]
	for i in furniture.size():
		spawn_model("res://resources/model/%s.glb" % furniture[i], 0.85 + i * 0.92, -2.4, base_y, 0.20)
	cam.global_position = player.global_position + Vector3(0.35, 1.35, 2.05)
	cam.look_at(player.global_position + Vector3(0.35, 0.34, -2.4), Vector3.UP)
	for _i in range(20):
		await physics_frame
	await shot("02_stations_and_furniture")
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
