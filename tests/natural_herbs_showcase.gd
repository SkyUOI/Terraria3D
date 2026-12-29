extends SceneTree

# Rendered Vulkan showcase for TASK-0027 natural alchemy herbs in the generated surface world.
# Run via bash scripts/capture-game.sh natural_herbs_1280x720 tests/natural_herbs_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")

const HERB_NAMES := [
	"Daybloom", "Moonglow", "Blinkroot", "Deathweed", "Waterleaf", "Fireblossom", "Shiverthorn",
]
const STAGE_SUFFIXES := ["Immature", "Mature", "Blooming"]

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	var ui: Control = world.get_node("MainGameUI")
	ui.visible = false
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.visible = false
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.MossSystem.SimulationEnabled = false
	world.Herbs.SimulationEnabled = false
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 40
	viewer.view_distance_vertical_ratio = 0.8
	for _i in range(30):
		await physics_frame

	var herb_models := {}
	for style in range(7):
		for stage in range(3):
			herb_models[int(world.GetBlockModel(str(HERB_NAMES[style]) + str(STAGE_SUFFIXES[stage])))] = stage
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var tool = world.Terrain.get_voxel_tool()
	var found := Vector3i.ZERO
	var found_stage := -1
	for x in range(base.x - 26, base.x + 27):
		for z in range(base.z - 26, base.z + 27):
			for y in range(base.y + 1, base.y + 10):
				var cell := Vector3i(x, y, z)
				var model := int(tool.get_voxel(cell))
				if model <= 0 or not herb_models.has(model):
					continue
				# Require an open side view in front (+Z) so the 3D cutout is clearly visible.
				var open := true
				for dz in range(1, 4):
					for dx in range(-1, 2):
						for dy in range(0, 2):
							var m := int(tool.get_voxel(cell + Vector3i(dx, dy, dz)))
							if m > 0 and not herb_models.has(m) and \
								not (str(world.MossSystem.BlockIdForModelForTest(m)) in ["TallGrass", "YellowMarigold", "SkyBlueFlower", "JungleRose", "Vines"]):
								open = false
								break
						if not open:
							break
					if not open:
						break
				if not open:
					continue
				var stage := int(herb_models[model])
				if stage > found_stage:
					found = cell
					found_stage = stage
	if found_stage < 0:
		push_error("natural_herbs_showcase: no natural herb found near spawn")
		quit(1)
		return
	# Clear only nearby decorative cutout plants so the naturally generated herb is readable.
	var cutout_ids := ["TallGrass", "YellowMarigold", "SkyBlueFlower", "JungleRose", "Vines"]
	for x in range(found.x - 3, found.x + 4):
		for z in range(found.z - 3, found.z + 4):
			for y in range(found.y, found.y + 3):
				var c := Vector3i(x, y, z)
				if c == found:
					continue
				var m := int(tool.get_voxel(c))
				if m > 0 and str(world.MossSystem.BlockIdForModelForTest(m)) in cutout_ids:
					tool.set_voxel(c, 0)
	tool = null
	# Move the viewer near the chosen natural herb so the chunk streams at LOD0.
	player.global_position = world.Terrain.to_global(Vector3(found) + Vector3(2.0, 2.0, 2.0))
	for _i in range(30):
		await physics_frame

	var cam := Camera3D.new()
	cam.fov = 34.0
	cam.near = 0.05
	root.add_child(cam)
	var center: Vector3 = world.Terrain.to_global(Vector3(found) + Vector3(0.5, 0.45, 0.5))
	cam.global_position = center + Vector3(0.05, 0.55, 1.55)
	cam.look_at(center, Vector3.UP)
	cam.make_current()
	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.97, 0.9)
	fill.light_energy = 2.2
	fill.omni_range = 10.0
	fill.shadow_enabled = false
	root.add_child(fill)
	fill.global_position = center + Vector3(0.0, 1.2, 2.4)
	for _i in range(200):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(20):
		await physics_frame
	await shot("01_natural_alchemy_herb_in_forest")
	print("natural_herbs_showcase passed at ", found, " id=",
		world.MossSystem.BlockIdForModelForTest(world.GetVoxelModel(found)))
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
