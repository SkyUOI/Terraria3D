extends SceneTree

# WLD-03 rendered capture: deterministic macro world plan map, Hardmode V-strip
# cross-section map, and an in-game Aether/Shimmer cavern view (with HUD minimap).
# Run via capture-game.sh.

var output := OS.get_environment("SCREENSHOT_DIR")
var world
var player: CharacterBody3D
var terrain
var progress
var map_layer: CanvasLayer
var map_rect: TextureRect
var free_cam: Camera3D

func _initialize():
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func show_map(img: Image) -> void:
	var ui = world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = false
	if map_layer == null:
		map_layer = CanvasLayer.new()
		map_layer.layer = 100
		root.add_child(map_layer)
		var bg := ColorRect.new()
		bg.color = Color("090b12")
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

func hide_map() -> void:
	if map_layer != null:
		map_layer.visible = false
	var ui = world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = true

func biome_color(name: String) -> Color:
	match name:
		"Forest": return Color("2f8f3e")
		"Desert": return Color("d9c16a")
		"Snow": return Color("cfe8f2")
		"Jungle": return Color("449b3e")
		"Corruption": return Color("6e5a8a")
		"Crimson": return Color("8f3439")
		"Hallow": return Color("4ec1e3")
		"Aether": return Color("f1a7dc")
		_: return Color("555555")

func block_color(id: String) -> Color:
	match id:
		"Pearlstone": return Color("85758c")
		"Pearlsand": return Color("cec1c5")
		"HallowedGrass": return Color("4ec1e3")
		"CorruptGrass": return Color("8d89df")
		"CrimsonGrass": return Color("b74544")
		"ShimmerBlock": return Color("f1a7dc")
		"Ebonstone": return Color("4b3a5e")
		"Crimstone": return Color("7a2c38")
		"FleshBlock": return Color("8f3340")
		"Stone": return Color("74747e")
		"Dirt": return Color("8a5f48")
		"Grass": return Color("3f9c45")
		"Sand": return Color("d9c37a")
		"Sandstone": return Color("c58b58")
		"Snow": return Color("d5f0ff")
		"Ice": return Color("789deb")
		"Mud": return Color("644532")
		"Wood", "Trunk": return Color("8b5a3a")
		"Leaves": return Color("2f7a35")
		"BlueDungeonBrick": return Color("3b5a94")
		"PinkDungeonBrick": return Color("b35b86")
		"GreenDungeonBrick": return Color("4f8860")
		"LihzahrdBrick": return Color("a06c36")
		_: return Color("9aa0a8")

func draw_circle_px(img: Image, cx: int, cy: int, r: int, color: Color) -> void:
	for y in range(cy - r, cy + r + 1):
		for x in range(cx - r, cx + r + 1):
			if x < 0 or y < 0 or x >= img.get_width() or y >= img.get_height():
				continue
			if (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r:
				img.set_pixel(x, y, color)

func build_macro_map() -> Image:
	var w := 360
	var h := 300
	var img := Image.create_empty(w, h, false, Image.FORMAT_RGBA8)
	for py in h:
		for px in w:
			var wx := px - 180
			var wz := py - 150
			var biome: String = world.DayCycleNode.GetSurfaceBiome(Vector2i(wx, wz))
			img.set_pixel(px, py, biome_color(biome))
	var sites := [
		[progress.DungeonSite, 5, Color("4d7bd6")],
		[progress.TempleSite, 5, Color("d68c3a")],
		[progress.CorruptionSite, 4, Color("9b6bd6")],
		[progress.CrimsonSite, 4, Color("d65050")],
		[progress.PondSite, 3, Color("4fa9ff")],
		[progress.SkyIslandSite, 3, Color("f5f5f5")],
	]
	for s in sites:
		var p: Vector2i = s[0]
		draw_circle_px(img, p.x + 180, p.y + 150, int(s[1]) + 1, Color("10141c"))
	for s in sites:
		var p: Vector2i = s[0]
		draw_circle_px(img, p.x + 180, p.y + 150, int(s[1]) - 1, s[2])
	var aether: Vector2i = progress.AetherSite
	draw_circle_px(img, aether.x + 180, aether.y + 150, 11, Color("2a1428"))
	draw_circle_px(img, aether.x + 180, aether.y + 150, 9, Color("f1a7dc"))
	draw_circle_px(img, 180, 150, 4, Color("10141c"))
	draw_circle_px(img, 180, 150, 2, Color("8ef06a"))
	for side in [-1, 1]:
		draw_circle_px(img, side * progress.VSurfaceHalfWidth + 180, 150, 3, Color("ffe96a"))
	return img

func floor_div16(v: int) -> int:
	return int(floor(v / 16.0))

func build_vstrip_section() -> Image:
	var min_x := -90
	var max_x := 90
	var max_y := 76
	var min_y := -108
	var w := max_x - min_x
	var h := max_y - min_y
	var img := Image.create_empty(w, h, false, Image.FORMAT_RGBA8)
	for py in h:
		for px in w:
			img.set_pixel(px, py, Color("090b12"))
	var cache := {}
	for py in h:
		var wy := max_y - 1 - py
		for px in w:
			var wx := min_x + px
			var cx := floor_div16(wx)
			var cy := floor_div16(wy)
			var key := Vector2i(cx, cy)
			if not cache.has(key):
				var buf := VoxelBuffer.new()
				buf.create(16, 16, 16)
				terrain.generator.generate_block(buf, Vector3i(cx * 16, cy * 16, 0), 0)
				cache[key] = buf
			var buf: VoxelBuffer = cache[key]
			var lx := wx - cx * 16
			var ly := wy - cy * 16
			var model: int = buf.get_voxel(lx, ly, 0, 0)
			if model == 0:
				continue
			var id: String = progress.GetBlockIdForModel(model)
			var col: Color = block_color(id)
			if id in ["Stone", "Dirt", "Grass", "Sand"]:
				col = col.darkened(0.25)
			img.set_pixel(px, py, col)
	return img

func is_air(cell: Vector3i) -> bool:
	return world.GetVoxelModel(cell) == 0

func run():
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.get_node("Terrarin")
	progress = world.get_node_or_null("WorldProgress")
	if progress == null:
		print("WorldProgress missing")
		quit(1)
		return
	for _i in range(90):
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()

	# 1. Macro world plan map (seed/evil specific profile + sites).
	var macro := build_macro_map()
	show_map(macro)
	await shot("01_world_plan_map")
	hide_map()

	# 2. Hardmode V-strip cross-section (actual generated blocks at z=0 after unlock).
	progress.ApplyHardmodeNow()
	progress.ProcessPendingVStrip(1000000)
	var section := build_vstrip_section()
	show_map(section)
	await shot("02_hardmode_vstrip_section")
	hide_map()
	print("Map captures done. plan seed=", progress.PlanSeed, " evil=", progress.PlanEvil, " aether=", progress.AetherSite)

	# 3. Actual Aether/Shimmer cavern view with HUD corner minimap.
	var aether: Vector2i = progress.AetherSite
	var cy: int = progress.AetherCenterY
	player.global_position = terrain.to_global(Vector3(aether.x + 4.5, cy + 1.0, aether.y + 4.5))
	for _i in range(320):
		await physics_frame
	player.GiveItem("Torch", 6)
	player.SelectItemById("Torch")
	var placed := 0
	for off in [Vector3i(-7, -4, 5), Vector3i(5, -4, -3), Vector3i(-2, 2, -7), Vector3i(7, 3, 4)]:
		for dy in range(4, -6, -1):
			var c := Vector3i(aether.x + off.x, cy + off.y + dy, aether.y + off.z)
			if is_air(c) and is_air(c + Vector3i(0, 1, 0)):
				if player.PlaceSelectedBlockAt(c):
					placed += 1
				break
	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	print("Aether torches placed=", placed)

	free_cam = Camera3D.new()
	free_cam.fov = 72.0
	free_cam.near = 0.05
	root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(Vector3(aether.x + 7.0, cy + 2.0, aether.y + 11.0))
	free_cam.look_at(terrain.to_global(Vector3(aether.x, cy - 4.0, aether.y)), Vector3.UP)
	player.visible = false
	world.Lighting.RebuildNow()
	for _i in range(40):
		await physics_frame
	await shot("03_aether_cavern")
	print("World plan showcase rendered.")
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
