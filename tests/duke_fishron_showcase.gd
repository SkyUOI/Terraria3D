extends SceneTree

# Rendered Vulkan showcase for COM-11 Duke Fishron:
# 01: authentic vanilla icons for Truffle Worm, Fishron treasure bag and all drops
# 02: Duke Fishron (NPC_370 8-frame sprite) encounter with boss health bar (head 4)
# 03: Bubble Spit (NPC_371 bubbles) + Sharknado (Projectile_385) attacks
# 04: phase-2 Cthulhunado (Projectile_386)
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

const ICON_ROWS := [
	[2673, 3330, 2588, 2589, 4936],
	[5526, 2624, 2622, 2621, 5478],
	[3291, 2623, 3367, 2609, 4808],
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

func build_icon_grid() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	var dim := ColorRect.new()
	dim.color = Color(0.04, 0.055, 0.09, 0.93)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.09, 0.12, 0.18, 0.97)
	style.border_color = Color(0.25, 0.75, 0.92, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 22
	style.content_margin_right = 22
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 10)
	panel.add_child(rows)
	for row_ids in ICON_ROWS:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 10)
		for vanilla_id in row_ids:
			var icon := TextureRect.new()
			icon.texture = load("res://resources/images/Item_%d.png" % int(vanilla_id))
			icon.custom_minimum_size = Vector2(64, 64)
			icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
			row.add_child(icon)
		rows.add_child(row)
	return layer

func wait_projectile_sprite(sprite_name: String, frames: int, max_frames: int = 300) -> bool:
	var deadline: int = Engine.get_physics_frames() + max_frames
	while Engine.get_physics_frames() < deadline:
		for p in get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and not p.is_queued_for_deletion() and str(p.SpriteName) == sprite_name and int(p.SpriteFrames) == frames:
				return true
		await physics_frame
	return false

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
		push_error("Duke Fishron showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")

	# Stock the hotbar with Duke Fishron's summon, bag and drop weapons.
	player.ClearMainInventory()
	for item_id in ["TruffleWorm", "FlaironFlail", "Tsunami", "RazorbladeTyphoon", "TempestStaff", "EelWhip", "Kraken", "BubbleGun"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("BubbleGun")
	player.RefreshAppearance()
	player.SetThirdPersonView(true)
	await process_frame

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await physics_frame
	await process_frame

	# 1. Vanilla item icons for Duke Fishron's summon, bag and drops.
	var grid_layer := build_icon_grid()
	root.add_child(grid_layer)
	await shot("01_fishron_items")
	grid_layer.queue_free()
	await process_frame

	cam = Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(2.4, 2.6, -12.0)
	cam.look_at(stage + Vector3(2.9, 2.0, 0.0), Vector3.UP)
	await process_frame

	# Spawn Duke Fishron at its natural hover target so the AI composition is stable:
	# player at stage x=0, Duke Fishron hovering ~5.8 m to the right and ~3.2 m above.
	var boss = scene.SpawnManager.SpawnBossAt("DukeFishron", stage + Vector3(5.8, 3.2, 0.0))
	if boss == null:
		push_error("Duke Fishron showcase could not spawn DukeFishron.")
		world.queue_free()
		quit(1)
		return
	await physics_frame
	await physics_frame
	boss.set_physics_process(false)
	boss.MainSprite.ShowFrame(0)

	# 2. Duke Fishron encounter with authentic 8-frame NPC_370 sprite + boss bar head icon.
	await shot("02_duke_fishron")

	# 3. Attacks: Sharknado (Projectile_385) then Bubble Spit (NPC_371) hazards visible together.
	boss.set_physics_process(true)
	boss.ForceDukeFishronAttack("Sharknado")
	var saw_sharknado: bool = await wait_projectile_sprite("Projectile_385", 3, 300)
	boss.ForceDukeFishronAttack("BubbleSpit")
	var saw_bubbles: bool = await wait_projectile_sprite("NPC_371", 2, 120)
	# Freeze the boss so the hazard composition remains readable during capture.
	boss.set_physics_process(false)
	if not saw_sharknado or not saw_bubbles:
		push_error("Duke Fishron showcase missing attack hazards (sharknado=%s bubbles=%s)." % [str(saw_sharknado), str(saw_bubbles)])
	await shot("03_duke_fishron_attacks")
	for node in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame

	# 4. Phase 2 Cthulhunado (Projectile_386 6-frame sprite) in front of the player.
	boss.set_physics_process(true)
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.45)
	boss.ForceDukeFishronAttack("Cthulhunado")
	var saw_cthulhunado: bool = await wait_projectile_sprite("Projectile_386", 6, 300)
	boss.set_physics_process(false)
	if not saw_cthulhunado:
		push_error("Duke Fishron showcase missing Projectile_386 Cthulhunado hazard.")
	await shot("04_duke_cthulhunado")

	print("Duke Fishron showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
