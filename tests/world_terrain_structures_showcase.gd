extends SceneTree

# Rendered showcase for WORLD-TERRAIN-GEN-PARITY & WORLD-STRUCTURES-3D (Vanilla 1.4.8.5 overhaul):
# Captures an overhead biome + elevation macro map, and real 3D Vulkan views of:
# 02: Surface Spawn hills + Living Tree (-42, 18)
# 03: Floating Sky Island at vanilla altitude (+200, 96/-96) with Cloud underside & Sunplate House
# 04: Jungle surface (JungleGrass + Rich Mahogany trees)
# 05: Desert Pyramid + Cacti (SandstoneBrick pyramid + CactusBlock)
# 06: East Ocean Deep Beach + Palm Trees + Horizon Ocean Water
# 07: Underground Glowing Mushroom Biome (MushroomGrass + Giant Glowing Mushrooms)
# 08: Subterranean Jungle Temple Golem Altar Hall + LihzahrdAltar
# 09: Underground Beehive (HiveBlock + Honey pool)
# 10: Underworld Ruined Obsidian Fortress + Hellforge + Lava Sea + Outer Ash Forest

var output := OS.get_environment("SCREENSHOT_DIR")
var world
var player: CharacterBody3D
var terrain
var progress
var free_cam: Camera3D
var map_layer: CanvasLayer
var map_rect: TextureRect

func _initialize():
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func show_image(img: Image) -> void:
	var ui = world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = false
	if map_layer == null:
		map_layer = CanvasLayer.new()
		map_layer.layer = 100
		root.add_child(map_layer)
		var bg := ColorRect.new()
		bg.color = Color("0c101a")
		map_layer.add_child(bg)
		bg.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		map_rect = TextureRect.new()
		map_rect.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		map_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		map_rect.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		map_layer.add_child(map_rect)
		map_rect.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	map_layer.visible = true
	map_rect.texture = ImageTexture.create_from_image(img)

func hide_image() -> void:
	if map_layer != null:
		map_layer.visible = false
	var ui = world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = true

func biome_color(name: String, wx: int) -> Color:
	if abs(wx) >= 167:
		return Color("2368b8")
	if abs(wx) >= 147:
		return Color("e6d08a")
	match name:
		"Forest": return Color("3a9b47")
		"Desert": return Color("d9be66")
		"Snow": return Color("d4ecf7")
		"Jungle": return Color("2c7d3b")
		"Corruption": return Color("6f558f")
		"Crimson": return Color("96353c")
		_: return Color("666666")

func draw_dot(img: Image, cx: int, cy: int, r: int, col: Color) -> void:
	for y in range(cy - r, cy + r + 1):
		for x in range(cx - r, cx + r + 1):
			if x < 0 or y < 0 or x >= img.get_width() or y >= img.get_height():
				continue
			if (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r:
				img.set_pixel(x, y, col)

func build_macro_biome_height_map() -> Image:
	var w := 360
	var h := 300
	var img := Image.create_empty(w, h, false, Image.FORMAT_RGBA8)
	for py in h:
		for px in w:
			var wx := px - 180
			var wz := py - 150
			var biome: String = world.DayCycleNode.GetSurfaceBiome(Vector2i(wx, wz))
			var elev: int = int(progress.GetSurfaceHeightAt(wx, wz))
			var shade := clampf((elev - 20.0) / 52.0, 0.0, 1.0)
			var col := biome_color(biome, wx).darkened(0.32 * (1.0 - shade))
			if elev % 4 == 0:
				col = col.lightened(0.08)
			img.set_pixel(px, py, col)
	var markers := [
		[Vector2i(0, 0), 4, Color("7dff6b")],           # Spawn
		[Vector2i(118, -26), 5, Color("487ae0")],       # Dungeon
		[Vector2i(-90, -70), 5, Color("d48d3b")],       # Subterranean Jungle Temple
		[Vector2i(-74, -40), 4, Color("f0b429")],       # Beehive
		[Vector2i(-42, 18), 4, Color("5a3b22")],        # Living Tree
		[Vector2i(-74, 82), 5, Color("f5c542")],        # Desert Pyramid
		[Vector2i(64, 34), 4, Color("4ee6ff")],         # Enchanted Sword Shrine
		[Vector2i(32, 72), 4, Color("4169ff")],         # Glowing Mushroom Biome
		[Vector2i(96, -96), 4, Color("fff3b0")],        # Sky Island 1
		[Vector2i(-112, 92), 4, Color("fff3b0")],       # Sky Island 2
		[Vector2i(108, 104), 4, Color("fff3b0")],       # Sky Island 3
		[Vector2i(-104, -24), 4, Color("8fd3ff")],      # Sky Lake 1
		[Vector2i(140, 40), 4, Color("9a6ad6")],        # Corruption Chasm
		[Vector2i(-140, 40), 4, Color("d94a4a")],       # Crimson Chasm
		[progress.AetherSite, 5, Color("f29ae1")],      # Aether (Jungle side)
	]
	for m in markers:
		var p: Vector2i = m[0]
		draw_dot(img, p.x + 180, p.y + 150, int(m[1]) + 1, Color("10131c"))
		draw_dot(img, p.x + 180, p.y + 150, int(m[1]) - 1, m[2])
	return img

func look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 220) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 74.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame

func run():
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.get_node("Terrarin")
	progress = world.get_node("WorldProgress")
	for _i in range(90):
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	player.visible = false
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(660.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()

	# 01: Macro biome & smooth elevation contour map
	show_image(build_macro_biome_height_map())
	await shot("01_macro_biome_elevation_map")
	hide_image()

	# 02: Surface Spawn hills + Living Tree (-42, 18)
	var lt_y: int = int(world.LivingTreeSurfaceY)
	await look_at_site(Vector3(-16, lt_y + 18, 42), Vector3(-42, lt_y + 12, 18), 240)
	await shot("02_surface_living_tree_hills")

	# 03: Floating Sky Island at vanilla altitude (+200 above surface) with Cloud & Sunplate House
	var sky_y: int = int(world.SkyIslandTopY)
	await look_at_site(Vector3(114, sky_y + 7, -80), Vector3(96, sky_y + 2, -96), 240)
	await shot("03_sky_island_sunplate_house")

	# 04: Jungle surface (JungleGrass + Rich Mahogany trees)
	var jg_y: int = int(progress.GetSurfaceHeightAt(-74, -40))
	await look_at_site(Vector3(-56, jg_y + 14, -22), Vector3(-76, jg_y + 2, -42), 240)
	await shot("04_jungle_grass_mahogany")

	# 05: Desert Pyramid + Cacti (SandstoneBrick pyramid + CactusBlock)
	var py_y: int = int(world.PyramidSurfaceY)
	await look_at_site(Vector3(-54, py_y + 14, 98), Vector3(-74, py_y + 2, 82), 240)
	await shot("05_desert_pyramid_cacti")

	# 06: East Ocean Deep Sandy Beach + Palm Trees + Horizon Ocean Water
	var ocean_y: int = int(progress.GetSurfaceHeightAt(158, 0))
	await look_at_site(Vector3(148, ocean_y + 18, 26), Vector3(174, ocean_y - 4, 0), 240)
	await shot("06_ocean_beach_palms_water")

	# 07: Underground Glowing Mushroom Biome (MushroomGrass + Giant Glowing Mushrooms)
	var mu_y: int = int(world.MushroomCenterY)
	await look_at_site(Vector3(32.0, mu_y + 1.5, 79.0), Vector3(32.0, mu_y - 3.5, 70.0), 240)
	await shot("07_glowing_mushroom_biome")

	# 08: Subterranean Jungle Temple Golem Altar Chamber + LihzahrdAltar
	var t_y: int = int(world.TempleTopY)
	await look_at_site(Vector3(-94.0, t_y - 24.5, -74.5), Vector3(-90.0, t_y - 28.5, -70.0), 240)
	await shot("08_subterranean_jungle_temple")

	# 09: Underground Beehive (HiveBlock + Honey pool + Beehive chest)
	var hcy: int = int(world.HiveCenterY)
	await look_at_site(Vector3(-68.5, hcy + 1.5, -34.5), Vector3(-74.0, hcy - 3.5, -40.0), 240)
	await shot("09_underground_beehive")

	# 10: Underworld Ruined Obsidian Fortress + Hellforge + Lava Sea
	var hf_y: int = int(world.HellFortFloorY)
	await look_at_site(Vector3(2.0, hf_y + 10.0, 18.0), Vector3(18.0, hf_y + 4.0, 0.0), 260)
	await shot("10_underworld_obsidian_fortress")

	# 11: Outer Underworld Ash Forest (AshGrass + AshTrunk trees + Lava glow)
	await look_at_site(Vector3(122.0, hf_y + 12.0, 14.0), Vector3(138.0, hf_y + 1.0, 0.0), 240)
	await shot("11_underworld_ash_forest")

	print("World terrain & structures showcase rendered successfully.")
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
