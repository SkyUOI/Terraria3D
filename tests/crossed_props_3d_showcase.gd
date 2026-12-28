extends SceneTree

# Live rendered showcase of ALL 22 newly sculpted 3D voxel tile props (replacing every
# crossed-quad plant, mushroom, flower, vine, cobweb, ash plant & Queen Bee Larva) plus
# 3D Plantera's Bulb on real VoxelTerrain blocks in Main world.

var _out_dir := ""

func _initialize() -> void:
	call_deferred("_run")

func _save_shot(filename: String) -> void:
	for _i in range(6):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var dst := _out_dir.path_join(filename)
	root.get_viewport().get_texture().get_image().save_png(dst)
	print("SAVED_SHOT=", dst)

func _run() -> void:
	_out_dir = OS.get_environment("SCREENSHOT_DIR")
	if _out_dir == "":
		_out_dir = "/tmp/crossed_props_3d"
	DirAccess.make_dir_recursive_absolute(_out_dir)

	var main_scene: PackedScene = load("res://src/main.tscn")
	var main := main_scene.instantiate()
	root.add_child(main)
	current_scene = main

	# Wait for player to land on real loaded chunks (same proven 900-frame budget as sickle_hay_drop_showcase.gd)
	var player = main.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player != null and player.is_on_floor():
			break

	if main.has_node("MainGameUI"):
		main.get_node("MainGameUI").visible = false
	main.get_node("SpawnManager/SpawnTimer").stop()
	for grp in ["enemy", "boss", "npc"]:
		for n in get_nodes_in_group(grp):
			if is_instance_valid(n) and not n.is_queued_for_deletion():
				if grp == "npc":
					if n.has_node("Ai"):
						n.get_node("Ai").set_physics_process(false)
					n.set_physics_process(false)
					n.visible = false
				else:
					n.queue_free()

	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.visible = false

	# Freeze bright sunlit noon weather so every 3D prop reads clearly
	main.SetWorldDifficulty("Classic")
	main.DayCycleNode.TimeFrozen = true
	main.DayCycleNode.SetMinutes(600.0)
	main.WorldEvents.AutoWeatherEnabled = false
	main.WorldEvents.set_process(false)
	main.WorldEvents.SetRain(false)
	main.HalloweenSeasonOverrideForTest = 0
	main.XMasSeasonOverrideForTest = 0
	main.Graveyard.AbigailGrowthEnabledForTest = false

	await create_timer(1.0).timeout
	await process_frame

	var terrain = main.Terrain
	var lib = terrain.mesher.library
	var tool = terrain.get_voxel_tool()
	tool.channel = VoxelBuffer.CHANNEL_TYPE

	# Compact 2-tier sunlit botanical terrace centered directly beside loaded spawn ground
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var cx: int = base.x
	var y_floor: int = base.y
	var cz: int = base.z - 5
	var edit_box := AABB(Vector3(cx - 8, y_floor - 2, cz - 4), Vector3(17, 13, 9))
	for _i in range(360):
		if tool.is_area_editable(edit_box):
			break
		await physics_frame
	var editable: bool = tool.is_area_editable(edit_box)
	print("DIORAMA_EDITABLE=", editable, " base=", base, " on_floor=", player.is_on_floor())
	assert(editable, "Voxel diorama edit_box was not editable!")

	var grass_id: int = lib.get_model_index_from_resource_name("grass")
	var mush_grass_id: int = lib.get_model_index_from_resource_name("mushroomgrass")
	var hive_id: int = lib.get_model_index_from_resource_name("hiveblock")
	var jungle_grass_id: int = lib.get_model_index_from_resource_name("junglegrass")
	var ash_grass_id: int = lib.get_model_index_from_resource_name("ashgrass")
	var stone_id: int = lib.get_model_index_from_resource_name("stone")

	# Clear trees/terrain overhead & build flat grass/stone terrace in 3 fast batch box ops
	tool.mode = VoxelTool.MODE_SET
	tool.value = 0
	tool.do_box(Vector3i(cx - 7, y_floor, cz - 3), Vector3i(cx + 7, y_floor + 10, cz + 3))
	tool.value = grass_id
	tool.do_box(Vector3i(cx - 7, y_floor - 1, cz - 3), Vector3i(cx + 7, y_floor - 1, cz + 3))
	tool.value = stone_id
	tool.do_box(Vector3i(cx - 7, y_floor - 2, cz - 3), Vector3i(cx + 7, y_floor - 2, cz + 3))

	# Row 1 (front, z = cz + 2): 7 Hero 3D voxel props
	var front_specs := [
		[-6, "tallgrass", grass_id],
		[-4, "yellowmarigold", grass_id],
		[-2, "mushroomplants", mush_grass_id],
		[0, "larva", hive_id],
		[2, "skyblueflower", grass_id],
		[4, "junglerose", jungle_grass_id],
		[6, "abigailsflower", grass_id],
	]
	for sp in front_specs:
		var vx: int = cx + int(sp[0])
		var vz: int = cz + 2
		tool.set_voxel(Vector3i(vx, y_floor - 1, vz), int(sp[2]))
		var mid: int = lib.get_model_index_from_resource_name(str(sp[1]))
		assert(mid > 0, "Missing model: " + str(sp[1]))
		tool.set_voxel(Vector3i(vx, y_floor, vz), mid)

	# Row 2 (mid, z = cz): HallowedPlants, CobwebBlock, live 3D PlanteraBulb, hanging Vines & JungleVines
	var mid_specs := [
		[-6, "hallowedplants", grass_id],
		[-4, "cobwebblock", stone_id],
	]
	for sp in mid_specs:
		var vx: int = cx + int(sp[0])
		tool.set_voxel(Vector3i(vx, y_floor - 1, cz), int(sp[2]))
		var mid: int = lib.get_model_index_from_resource_name(str(sp[1]))
		assert(mid > 0, "Missing model: " + str(sp[1]))
		tool.set_voxel(Vector3i(vx, y_floor, cz), mid)

	# Hanging 2-block-tall 3D Vines & JungleVines beneath grass/jungle ceiling anchors
	for pair in [[4, "vines", grass_id], [6, "junglevines", jungle_grass_id]]:
		var vx: int = cx + int(pair[0])
		tool.set_voxel(Vector3i(vx, y_floor + 3, cz), int(pair[2]))
		var vid: int = lib.get_model_index_from_resource_name(str(pair[1]))
		assert(vid > 0, "Missing model: " + str(pair[1]))
		tool.set_voxel(Vector3i(vx, y_floor + 2, cz), vid)
		tool.set_voxel(Vector3i(vx, y_floor + 1, cz), vid)

	# Row 3 (back raised terrace step, z = cz - 2, y = y_floor + 1): ALL 11 AshPlants frames (f0..f10) on AshGrass!
	for f in range(11):
		var vx: int = cx - 5 + f
		var vz: int = cz - 2
		var mname := "ashplants" if f == 0 else "ashplants_f%d" % f
		tool.set_voxel(Vector3i(vx, y_floor, vz), ash_grass_id)
		var aid: int = lib.get_model_index_from_resource_name(mname)
		assert(aid > 0, "Missing model: " + mname)
		tool.set_voxel(Vector3i(vx, y_floor + 1, vz), aid)

	# Place JungleGrass pedestal for live 3D Plantera's Bulb right beside Larva & Mushrooms!
	var bulb_cell := Vector3i(cx - 1, y_floor, cz)
	tool.set_voxel(Vector3i(bulb_cell.x, y_floor - 1, bulb_cell.z), jungle_grass_id)
	var verify_larva: int = int(tool.get_voxel(Vector3i(cx, y_floor, cz + 2)))
	print("VERIFY_LARVA_VOXEL=", verify_larva, " expected=", lib.get_model_index_from_resource_name("larva"))
	tool = null

	var BulbScript = load("res://src/entities/bosses/PlanteraBulb.cs")
	var bulb = BulbScript.new()
	bulb.BulbId = "showcase_bulb"
	main.add_child(bulb)
	# PlanteraBulb attaches its 3D mesh at local Y = -0.80 world meters, so sit flush on JungleGrass top
	bulb.global_position = terrain.to_global(Vector3(bulb_cell) + Vector3(0.5, 0.0, 0.5)) + Vector3(0.0, 0.80, 0.0)

	var world_center: Vector3 = terrain.to_global(Vector3(cx, y_floor + 0.6, cz + 0.2))
	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.98, 0.92)
	fill.light_energy = 1.6
	fill.omni_range = 12.0
	fill.shadow_enabled = false
	main.add_child(fill)
	fill.global_position = world_center + Vector3(0.0, 2.5, 3.0)

	var cam := Camera3D.new()
	cam.fov = 44.0
	cam.near = 0.05
	cam.far = 200.0
	main.add_child(cam)
	cam.make_current()

	# Shot 1: Complete 3/4 panoramic botanical terrace (ALL 22 voxel props + Plantera's Bulb!)
	cam.global_position = world_center + Vector3(0.0, 2.65, 5.2)
	cam.look_at(world_center + Vector3(0.0, 0.25, -0.1), Vector3.UP)

	# Give VoxelTerrain & LightingSystem deterministic time to finish async chunk remeshing
	await create_timer(2.2).timeout
	for _i in range(30):
		await process_frame
	for _i in range(180):
		await physics_frame
	await _save_shot("crossed_props_3d_pano.png")

	# Shot 2: Tight hero close-up on Forest Mushroom, Glowing Mushroom, Queen Bee Larva,
	# Plantera's Bulb, SkyBlueFlower, JungleRose, CobwebBlock & AshPlants!
	var hero_focus: Vector3 = terrain.to_global(Vector3(cx - 1.0, y_floor + 0.45, cz + 1.25))
	cam.global_position = hero_focus + Vector3(0.0, 1.15, 2.85)
	cam.look_at(hero_focus, Vector3.UP)
	await _save_shot("crossed_props_3d_closeup.png")

	print("CROSSED_PROPS_3D_SHOWCASE_OK")
	bulb.queue_free()
	main.queue_free()
	await process_frame
	await process_frame
	quit(0)
