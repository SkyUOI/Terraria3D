extends SceneTree

# Rendered Vulkan showcase for VISUAL-FROSTBURN-ICHOR-NIMBUS-3RES:
# 01_angry_nimbus_rain_nimbus: Angry Nimbus (NPC 250, NPC_250.png) cloud with a
#    Rain Nimbus projectile (Projectile 264, Projectile_264.png) plus the real HUD
#    showing Frostburn (Buff_44.png) and Ichor (Buff_69.png) in the buff bar.
# 02_frostburn_tooltip: hover Frostburn buff icon to raise alpha and show vanilla
#    localized tooltip.
# 03_ichor_tooltip: hover Ichor buff icon to verify its tooltip text/icon.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

func setup_world() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 100
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true

	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(scene.GetBlockModel("Snow"))
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28), Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28), Vector3i(floor_x + 42, floor_y + 24, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(0.85, 0.92, 1.0)
	fill.light_energy = 3.2
	fill.omni_range = 34.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 7.0, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 4.8, -13.5)
	cam.look_at(floor_top + Vector3(0.0, 2.6, 0.0), Vector3.UP)

	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func _find_projectile(sprite_name: String) -> Node:
	for projectile in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile) and str(projectile.SpriteName) == sprite_name:
			return projectile
	return null

func _hover_icon(index: int) -> Dictionary:
	var icon := ui.find_child("BuffIcon_%d" % index, true, false) as Control
	if icon == null:
		return {"ok": false}
	var center := icon.get_global_rect().get_center()
	Input.warp_mouse(center)
	root.warp_mouse(center)
	_push_motion(center)
	for _i in range(10):
		await process_frame
	var mouse_pos := ui.get_viewport().get_mouse_position()
	var alpha := float(icon.modulate.a)
	var tip := ui.find_child("BuffTooltip", true, false) as Control
	var visible := tip != null and tip.is_visible_in_tree()
	var tip_text := ""
	if tip != null:
		var label := tip.find_child("BuffTooltipText", true, false) as Label
		if label != null:
			tip_text = label.text
		else:
			var rich := tip.find_child("Text", true, false) as RichTextLabel
			if rich != null:
				tip_text = rich.text
	return {"ok": true, "alpha": alpha, "visible": visible, "text": tip_text, "icon": icon, "mouse": mouse_pos}

func run() -> void:
	await setup_world()
	for buff_id in ["Chilled", "Frozen", "Warmth", "Frostburn", "Ichor"]:
		player.RemoveBuff(buff_id)
	await process_frame
	player.ApplyBuff("Frostburn", 6.0)
	player.ApplyBuff("Ichor", 15.0)

	# Verify vanilla texture dimensions and HUD icon mapping before capture.
	var frost_tex := load("res://resources/images/Buff_44.png") as Texture2D
	var ichor_tex := load("res://resources/images/Buff_69.png") as Texture2D
	var drop_tex := load("res://resources/images/Projectile_264.png") as Texture2D
	var cloud_tex := load("res://resources/images/NPC_250.png") as Texture2D
	var dims_ok := frost_tex != null and frost_tex.get_size() == Vector2(32, 32) \
		and ichor_tex != null and ichor_tex.get_size() == Vector2(32, 32) \
		and drop_tex != null and drop_tex.get_size() == Vector2(2, 40) \
		and cloud_tex != null and cloud_tex.get_size() == Vector2(48, 168)

	# Spawn Angry Nimbus and fire one Rain Nimbus projectile into view.
	scene.SpawnManager.SpawnMinion("AngryNimbus", floor_top + Vector3(0.0, 4.2, 0.0))
	await process_frame
	await process_frame
	await create_timer(0.2).timeout
	var cloud: Node = null
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) == "AngryNimbus":
			cloud = enemy
			break
	if cloud == null:
		push_error("Failed to spawn AngryNimbus for showcase")
		scene.queue_free()
		quit(1)
		return
	cloud.set_physics_process(false)
	if cloud.has_node("Ai"):
		cloud.get_node("Ai").set_physics_process(false)
	cloud.global_position = floor_top + Vector3(0.0, 4.1, 0.0)
	player.global_position = floor_top + Vector3(0.0, 0.93, 0.0)
	cloud.ResetAngryNimbusStateForTest()
	cloud.SetAngryNimbusVelocityForTest(Vector3.ZERO)
	cloud.AdvanceAngryNimbusForTest(9)
	await process_frame
	var drop := _find_projectile("Projectile_264")
	var drop_ok := drop != null and int(cloud.AngryNimbusShotsFired) == 1
	if drop != null:
		drop.set_physics_process(false)
		drop.Velocity = Vector3.ZERO
		drop.global_position = floor_top + Vector3(0.85, 2.35, -1.2)
	# Restore hidden player away from the arena after triggering the cloud attack.
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	await create_timer(0.4).timeout

	var icon0 := ui.find_child("BuffIcon_0", true, false) as Control
	var icon1 := ui.find_child("BuffIcon_1", true, false) as Control
	var icons_ok := icon0 != null and icon1 != null \
		and int(ui.VisibleBuffSlotCount) == 2
	if icon0 != null:
		var t0 := icon0.find_child("Icon", true, false) as TextureRect
		icons_ok = icons_ok and t0 != null and t0.texture != null \
			and str(t0.texture.resource_path).ends_with("Buff_44.png")
	if icon1 != null:
		var t1 := icon1.find_child("Icon", true, false) as TextureRect
		icons_ok = icons_ok and t1 != null and t1.texture != null \
			and str(t1.texture.resource_path).ends_with("Buff_69.png")
	await shot("01_angry_nimbus_rain_nimbus")

	var frost := await _hover_icon(0)
	await shot("02_frostburn_tooltip")
	var ichor := await _hover_icon(1)
	await shot("03_ichor_tooltip")

	var hover_ok: bool = bool(frost.get("ok", false)) and float(frost.get("alpha", 0.0)) >= 0.95 \
		and bool(frost.get("visible", false)) and not str(frost.get("text", "")).is_empty() \
		and bool(ichor.get("ok", false)) and float(ichor.get("alpha", 0.0)) >= 0.95 \
		and bool(ichor.get("visible", false)) and not str(ichor.get("text", "")).is_empty()
	var res := DisplayServer.window_get_size()
	print("Frostburn/Ichor/Nimbus showcase complete: resolution=%dx%d dims_ok=%s cloud_ok=%s drop_ok=%s icons_ok=%s frost_alpha=%.2f ichor_alpha=%.2f frost_mouse=%s frost_tip=%s ichor_tip=%s" % [
		res.x, res.y, str(dims_ok), str(cloud != null), str(drop_ok), str(icons_ok),
		float(frost.get("alpha", 0.0)), float(ichor.get("alpha", 0.0)),
		str(frost.get("mouse", Vector2.ZERO)),
		str(frost.get("text", "")).replace("\n", " / "), str(ichor.get("text", "")).replace("\n", " / ")])
	var ok := dims_ok and drop_ok and icons_ok and hover_ok
	if scene != null and is_instance_valid(scene):
		scene.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
