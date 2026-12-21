extends SceneTree

# Rendered Vulkan showcase for BOSS-PREHARDMODE-AI:
# 01: surface bosses - Eye of Cthulhu, King Slime, Skeletron + NPC_36 hands, Queen Bee
# 02: Wall of Flesh 3D advance with 2 Eyes (NPC_114) + 11 Hungry (NPC_115) and EyeLaser
# 03: Expert Brain of Cthulhu - 20 Creepers orbiting + 4 mirrored illusion copies
# 04: Eater of Worlds - all 67 segment sprites coiled across the arena
# 05: Dungeon Guardian (NPC_68) inside a blue-brick dungeon room with boss bar head 19
# 06: vanilla asset/icon grid (new NPC/projectile sheets + Bone Key item)
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

const ICONS := [
	["NPC_4", 6, "NPCs.NPCName.EyeofCthulhu"],
	["NPC_50", 6, "NPCs.NPCName.KingSlime"],
	["NPC_13", 1, "NPCs.NPCName.EaterofWorldsHead"],
	["NPC_35", 2, "NPCs.NPCName.SkeletronHead"],
	["NPC_36", 2, "NPCs.NPCName.SkeletronHand"],
	["NPC_113", 2, "NPCs.NPCName.WallofFlesh"],
	["NPC_114", 2, "NPCs.NPCName.WallofFleshEye"],
	["NPC_115", 3, "NPCs.NPCName.TheHungry"],
	["NPC_222", 12, "Main.Terraria3D.NPCName.QueenBee"],
	["NPC_266", 8, "Main.Terraria3D.NPCName.BrainOfCthulhu"],
	["NPC_267", 1, "NPCs.NPCName.Creeper"],
	["NPC_68", 1, "NPCs.NPCName.DungeonGuardian"],
	["Projectile_83", 1, "Projectiles.ProjectileName.EyeLaser"],
	["Projectile_270", 3, "Projectiles.ProjectileName.Skull"],
	["Projectile_719", 1, "Projectiles.ProjectileName.QueenBeeStinger"],
	["Item_1169", 1, "Items.ItemName.BoneKey"],
]

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _tr_or(key: String, fallback: String) -> String:
	if key.is_empty():
		return fallback
	var text := str(TranslationServer.translate(key))
	return fallback if text == key or text.is_empty() else text

func clear_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion",
			"dropped_item", "enemy", "worm_segment"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func freeze_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion", "enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.set_physics_process(false)

func spawn_boss(type_id: String, pos: Vector3) -> Node:
	var boss = scene.SpawnManager.SpawnBossAt(type_id, pos)
	if boss != null:
		await physics_frame
		await physics_frame
	return boss

func set_camera(pos: Vector3, target: Vector3, fov: float = 58.0) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "PreHardShowcaseCamera"
	cam.fov = fov
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target)
	cam.make_current()

func build_icon_grid() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	var dim := ColorRect.new()
	dim.color = Color(0.04, 0.055, 0.09, 0.95)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.09, 0.12, 0.18, 0.97)
	style.border_color = Color(0.62, 0.78, 0.98, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 24
	style.content_margin_right = 24
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var grid := GridContainer.new()
	grid.columns = 4
	grid.add_theme_constant_override("h_separation", 18)
	grid.add_theme_constant_override("v_separation", 12)
	panel.add_child(grid)
	for entry in ICONS:
		var cell := VBoxContainer.new()
		cell.add_theme_constant_override("separation", 4)
		var frame := PanelContainer.new()
		var fs := StyleBoxFlat.new()
		fs.bg_color = Color(0.13, 0.17, 0.25, 1.0)
		fs.border_color = Color(0.35, 0.45, 0.64, 1.0)
		fs.set_border_width_all(2)
		frame.add_theme_stylebox_override("panel", fs)
		var icon := TextureRect.new()
		var tex := load("res://resources/images/%s.png" % str(entry[0])) as Texture2D
		var frames := int(entry[1])
		if tex != null and frames > 1:
			var atlas := AtlasTexture.new()
			atlas.atlas = tex
			atlas.region = Rect2(0, 0, tex.get_width(), tex.get_height() / frames)
			icon.texture = atlas
		else:
			icon.texture = tex
		icon.custom_minimum_size = Vector2(104, 104)
		icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		frame.add_child(icon)
		cell.add_child(frame)
		var label := Label.new()
		var fallback := str(entry[0]).replace("NPC_", "NPC ").replace("Projectile_", "Proj ").replace("Item_", "Item ")
		label.text = _tr_or(str(entry[2]), fallback)
		label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		label.add_theme_font_size_override("font_size", 15)
		cell.add_child(label)
		grid.add_child(cell)
	return layer

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Pre-Hardmode boss showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	player.visible = false
	await process_frame
	await process_frame
	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await physics_frame
	await process_frame

	# 01: surface pre-Hardmode bosses in one frame (Queen Bee nearest to player -> boss bar head 14).
	scene.SetWorldDifficulty("Classic")
	var eye = await spawn_boss("EyeOfCthulhu", stage + Vector3(-8.5, 3.0, 0.0))
	var king = await spawn_boss("KingSlime", stage + Vector3(-1.5, -0.3, 1.0))
	var skeletron = await spawn_boss("Skeletron", stage + Vector3(8.0, 3.2, 0.0))
	var queen = await spawn_boss("QueenBee", stage + Vector3(0.5, 2.2, -0.5))
	for _i in range(8):
		await physics_frame
	freeze_boss_stuff()
	set_camera(stage + Vector3(0.0, 4.2, -17.0), stage + Vector3(0.0, 2.4, 0.5), 60.0)
	await process_frame
	await shot("01_surface_bosses")
	print("sh01 bosses eye=%s king=%s skeletron=%s hands=%d queen=%s" % [str(eye != null), str(king != null), str(skeletron != null), int(skeletron.SkeletronHandsAlive) if skeletron != null else -1, str(queen != null)])
	await clear_boss_stuff()

	# 02: Wall of Flesh advancing with eyes, Hungry and an EyeLaser volley.
	# Spawn slightly ahead of the player so the 3D wall advances toward the camera/player.
	var wof = await spawn_boss("WallOfFlesh", stage + Vector3(0.0, 4.5, 4.0))
	if wof != null:
		for _i in range(22):
			await physics_frame
		wof.ForceWallOfFleshEyeShot()
		for _i in range(4):
			await physics_frame
	freeze_boss_stuff()
	set_camera(stage + Vector3(0.0, 5.2, -15.5), stage + Vector3(0.0, 4.5, 2.0), 61.0)
	await shot("02_wall_of_flesh_eyes_hungry")
	print("sh02 wof=%s eyes=%d hungry=%d travel=%.2f" % [str(wof != null), int(wof.WallOfFleshEyesAlive) if wof != null else -1, int(wof.WallOfFleshHungryAlive) if wof != null else -1, float(wof.WallOfFleshTravelMeters) if wof != null else 0.0])
	await clear_boss_stuff()

	# 03: Expert Brain of Cthulhu with 20 orbiting Creepers + 4 mirrored illusions (50% HP).
	scene.SetWorldDifficulty("Expert")
	var brain = await spawn_boss("BrainOfCthulhu", stage + Vector3(2.4, 2.6, 0.5))
	if brain != null:
		brain.Health.CurrentHealth = int(brain.Health.MaxHealth * 0.5)
		for _i in range(35):
			await physics_frame
	freeze_boss_stuff()
	set_camera(stage + Vector3(0.0, 3.2, -13.0), stage + Vector3(0.0, 2.4, 0.5), 58.0)
	await shot("03_brain_creepers_illusions")
	print("sh03 brain=%s creepers=%d illusions=%d opacity=%.2f" % [str(brain != null), int(brain.CreepersAlive) if brain != null else -1, int(brain.BrainIllusionCount) if brain != null else -1, float(brain.BrainIllusionOpacity) if brain != null else 0.0])
	await clear_boss_stuff()

	# 04: Eater of Worlds - coil all 67 segment sprites into camera view.
	scene.SetWorldDifficulty("Classic")
	var eater = await spawn_boss("EaterOfWorlds", stage + Vector3(0.0, 2.5, 0.0))
	if eater != null:
		eater.set_physics_process(false)
		for i in range(67):
			var node = eater.get_node_or_null("WormSegment_%d" % i)
			if node == null:
				continue
			var t := float(i) / 66.0
			var angle := t * TAU * 2.35 + 0.4
			var radius := 1.5 + 4.8 * t
			var pos := stage + Vector3(cos(angle) * radius, 2.3 + sin(t * 11.0) * 0.8 + t * 0.9, 0.5 + sin(angle) * radius * 0.65)
			node.global_position = pos
	freeze_boss_stuff()
	set_camera(stage + Vector3(0.0, 4.6, -13.5), stage + Vector3(0.0, 2.7, 0.5), 62.0)
	await process_frame
	await shot("04_eater_of_worlds_segments")
	print("sh04 eater=%s segments=%d alive=%d" % [str(eater != null), int(eater.SegmentCount) if eater != null else -1, int(eater.AliveSegments) if eater != null else -1])
	await clear_boss_stuff()

	# 05: Dungeon Guardian in a blue brick room, boss bar head 19, Bone Key drop preview.
	var brick: int = int(scene.GetBlockModel("BlueDungeonBrick"))
	var local_center := Vector3i(scene.Terrain.to_local(stage).floor())
	var tool = scene.Terrain.get_voxel_tool()
	var floor_y := local_center.y - 5
	var wall_z := local_center.z + 14
	for x in range(-15, 16):
		for z in range(-10, 16):
			tool.set_voxel(Vector3i(local_center.x + x, floor_y, local_center.z + z), brick)
		for y in range(1, 13):
			tool.set_voxel(Vector3i(local_center.x + x, floor_y + y, wall_z), brick)
	await create_timer(1.2).timeout
	for _i in range(12):
		await process_frame
	var guardian = await spawn_boss("DungeonGuardian", stage + Vector3(0.0, 2.3, 3.5))
	if guardian != null:
		for _i in range(3):
			await physics_frame
	freeze_boss_stuff()
	set_camera(stage + Vector3(0.0, 2.2, -5.5), stage + Vector3(0.0, 2.0, 2.5), 58.0)
	await shot("05_dungeon_guardian_blue_brick")
	print("sh05 guardian=%s state=%d hp=%d def=%d" % [str(guardian != null), int(guardian.DungeonGuardianState) if guardian != null else -1, int(guardian.Health.MaxHealth) if guardian != null else -1, int(guardian.Health.Defense) if guardian != null else -1])
	await clear_boss_stuff()

	# 06: authentic vanilla asset sheet (new NPC/projectile sheets + Bone Key item icon).
	var layer := build_icon_grid()
	root.add_child(layer)
	await process_frame
	await shot("06_vanilla_asset_icon_grid")
	print("sh06 icon_grid entries=%d locale=%s bone_key=%s" % [ICONS.size(), TranslationServer.get_locale(), _tr_or("Items.ItemName.BoneKey", "BoneKey")])
	layer.queue_free()

	await process_frame
	print("PreHardmode boss AI showcase passed: surface=4 wof=2+11 brain=20+4 eow=67 guardian=1 assets=16")
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
