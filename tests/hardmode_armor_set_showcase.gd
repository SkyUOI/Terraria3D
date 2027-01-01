extends SceneTree

# Rendered Vulkan showcase for ARMOR-HARDMODE-SET-BONUSES:
# 01: Hardmode ore armor icons + authentic Buff_58 RapidHealing / Buff_306
#     Titanium Barrier icons + Projectile 221 petal and Projectile 908 shard.
# 02: Palladium full set hit -> Rapid Healing buff active.
# 03: Orichalcum full set hit -> Projectile 221 petal flying to the dummy.
# 04: Titanium full set -> 7 Projectile 908 shards orbiting the player.
# Run: bash scripts/capture-game.sh armor-hardmode-set-bonuses \
#        tests/hardmode_armor_set_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D
var cam: Camera3D
var icon_layer: CanvasLayer
var icon_rect: TextureRect
var icon_rect2: TextureRect

const FORWARD := Vector3.FORWARD
const RIGHT := Vector3.RIGHT
const UP := Vector3.UP

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func add_billboard(texture: Texture2D, world_size: Vector2, pos: Vector3,
		emission: Color = Color(0, 0, 0)) -> MeshInstance3D:
	if texture == null:
		return null
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = texture
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.billboard_mode = BaseMaterial3D.BILLBOARD_FIXED_Y
	if emission.r + emission.g + emission.b > 0.0:
		mat.emission_enabled = true
		mat.emission = emission
		mat.emission_energy_multiplier = 1.5
	var quad := MeshInstance3D.new()
	var mesh := QuadMesh.new()
	mesh.size = world_size
	quad.mesh = mesh
	quad.material_override = mat
	quad.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	showcase_root.add_child(quad)
	quad.global_position = pos
	return quad

func add_image(image_name: String, max_size: float, pos: Vector3,
		emission: Color = Color(0, 0, 0)) -> void:
	var path := "res://resources/images/%s.png" % image_name
	if not ResourceLoader.exists(path):
		return
	var tex: Texture2D = load(path)
	if tex == null:
		return
	var icon_size := Vector2(tex.get_width(), tex.get_height())
	var scale := minf(max_size / maxf(1.0, icon_size.x), max_size / maxf(1.0, icon_size.y))
	add_billboard(tex, icon_size * scale, pos, emission)

func add_sheet_frame(sheet_name: String, frame_index: int, frame_w: int, frame_h: int,
		columns: int, rows: int, max_size: float, pos: Vector3) -> void:
	var path := "res://resources/images/%s.png" % sheet_name
	if not ResourceLoader.exists(path):
		return
	var tex: Texture2D = load(path)
	if tex == null:
		return
	var img := tex.get_image()
	if img == null:
		return
	if img.is_compressed():
		img.decompress()
	var idx := clampi(frame_index, 0, columns * rows - 1)
	var col := idx % columns
	var row := idx / columns
	var rect := Rect2i(col * frame_w, row * frame_h, frame_w, frame_h)
	if rect.end.x > img.get_width() or rect.end.y > img.get_height():
		return
	var frame_tex: Texture2D = ImageTexture.create_from_image(img.get_region(rect))
	var frame_size := Vector2(frame_w, frame_h)
	var scale := max_size / maxf(1.0, maxf(frame_size.x, frame_size.y))
	add_billboard(frame_tex, frame_size * scale, pos)

func add_backdrop(center: Vector3, size: Vector2, color: Color) -> void:
	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	var quad := MeshInstance3D.new()
	quad.mesh = QuadMesh.new()
	(quad.mesh as QuadMesh).size = size
	quad.material_override = mat
	quad.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	showcase_root.add_child(quad)
	quad.global_transform = Transform3D(cam.global_basis, center)

func set_overlay_icon(icon_name: String, slot: int = 0) -> void:
	var rect := icon_rect if slot == 0 else icon_rect2
	if rect == null:
		return
	if icon_name.is_empty():
		rect.texture = null
		return
	var path := "res://resources/images/%s.png" % icon_name
	rect.texture = load(path) if ResourceLoader.exists(path) else null

func clear_stage() -> void:
	set_overlay_icon("", 0)
	set_overlay_icon("", 1)
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "HardmodeArmorShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"hardmode_armor_petal", "hardmode_armor_titanium_shard",
		"magic_projectile", "summon_minion", "player_sentry",
		"moon_event_enemy", "enemy", "dropped_item", "vanilla_dust",
	]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame
	if player != null:
		player.ClearAllBuffsForTest()
		player.ResetHardmodeArmorSetStateForTest()
		player.UseHardmodeArmorPetalStartOverrideForTest = false
		player.UseHardmodeArmorPetalTargetOverrideForTest = false

func add_stage_light(pos: Vector3, color: Color, energy: float) -> void:
	var light := OmniLight3D.new()
	light.light_color = color
	light.light_energy = energy
	light.omni_range = 12.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = pos

func spawn_dummy(pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func freeze_group_dynamics(group_name: String) -> Array:
	var out: Array = []
	for node in get_nodes_in_group(str(group_name)):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if node.has_method("set_process"):
				node.set_process(false)
			if node.has_method("set_physics_process"):
				node.set_physics_process(false)
			out.append(node)
	return out

func equip_set(pieces: Array) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	for piece in pieces:
		player.GiveItem(str(piece), 1)
		if not player.EquipSelectedArmor(str(piece)):
			push_error("Equip failed: " + str(piece))
	player.ClearMainInventory()

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	var on_floor_frames := 0
	for _i in range(1500):
		await physics_frame
		if player.is_on_floor():
			on_floor_frames += 1
			if on_floor_frames >= 15:
				break
		else:
			on_floor_frames = 0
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
	player.Godmode = false
	player.HealthMax = 1000000
	player.Health = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ResetHardmodeArmorSetStateForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = false
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = FORWARD
	player.SetThirdPersonView(false)
	player.Mana = 500
	player.ManaMax = 500
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	var base_cell := Vector3i((player.global_position / 0.5).floor())
	var stage_tool = world.Terrain.get_voxel_tool()
	for dx in range(-16, 17):
		for dz in range(-22, 8):
			for dy in range(1, 34):
				stage_tool.set_voxel(base_cell + Vector3i(dx, dy, dz), 0)
	await process_frame
	cam = Camera3D.new()
	cam.fov = 45.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	icon_layer = CanvasLayer.new()
	icon_layer.layer = 5
	root.add_child(icon_layer)
	icon_rect = _make_icon_rect(28.0)
	icon_rect2 = _make_icon_rect(166.0)
	icon_layer.add_child(icon_rect)
	icon_layer.add_child(icon_rect2)
	await process_frame
	await physics_frame
	await physics_frame
	clear_stage()

	# 01: hardmode armor icons + buff icons + authentic projectile frames.
	player.visible = false
	cam.global_position = player.global_position + UP * 34.0
	cam.look_at(cam.global_position + FORWARD * 6.0, UP)
	await process_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var board := cam.global_position + fwd * 6.6
	add_stage_light(board - fwd * 1.2, Color(0.94, 0.95, 1.0), 3.4)
	add_backdrop(board + fwd * 0.08, Vector2(7.6, 3.4), Color(0.045, 0.055, 0.10, 0.94))
	var top_icons := [
		"Item_371", "Item_376", "Item_400", "Item_1205", "Item_1210", "Item_1215",
	]
	for i in range(top_icons.size()):
		var x := (float(i) - 2.5) * 0.86
		add_image(top_icons[i], 0.66, board + right * x + up * 0.86)
	var buff_icons := ["Buff_58", "Buff_306"]
	for i in range(buff_icons.size()):
		var x := (float(i) - 0.5) * 1.0
		add_image(buff_icons[i], 0.72, board + right * x + up * -0.02)
	add_sheet_frame("Projectile_221", 0, 20, 20, 1, 3, 1.15, board + right * -1.85 - up * 0.78)
	add_sheet_frame("Projectile_908", 3, 24, 28, 12, 1, 1.25, board + right * 1.85 - up * 0.78)
	add_image("Item_1213", 0.62, board + right * -1.85 - up * 1.42)
	add_image("Item_1218", 0.62, board + right * 1.85 - up * 1.42)
	await physics_frame
	await physics_frame
	await shot("01_icons_buff_icons_and_sprites")

	# 02: Palladium full set hit -> Rapid Healing buff.
	clear_stage()
	await clear_combat()
	player.visible = true
	equip_set(["PalladiumMask", "PalladiumBreastplate", "PalladiumLeggings"])
	var origin2 := player.global_position + FORWARD * 4.4
	var target2 = spawn_dummy(origin2)
	target2.TakeDamage(10, RIGHT, 0.0, 0)
	cam.global_position = origin2 + FORWARD * 5.4 + UP * 1.9 + RIGHT * 0.8
	cam.look_at(origin2 + UP * 0.9, UP)
	await process_frame
	add_stage_light(origin2 + UP * 1.3, Color(0.42, 1.0, 0.55), 4.0)
	set_overlay_icon("Item_1205", 0)
	set_overlay_icon("Buff_58", 1)
	print("Showcase Palladium: buff=%s remaining=%.2f procs=%d" % [
		str(player.HasBuff("RapidHealing")),
		float(player.GetBuffRemainingTime("RapidHealing")),
		int(player.HardmodeArmorPalladiumProcs)])
	await physics_frame
	await physics_frame
	await shot("02_palladium_rapid_healing")

	# 03: Orichalcum full set hit -> Projectile 221 petal.
	clear_stage()
	await clear_combat()
	equip_set(["OrichalcumMask", "OrichalcumBreastplate", "OrichalcumLeggings"])
	player.UseHardmodeArmorPetalStartOverrideForTest = true
	var origin3 := player.global_position + FORWARD * 4.4
	var target3 = spawn_dummy(origin3)
	player.HardmodeArmorPetalStartOverrideForTest = origin3 + UP * 1.4 + RIGHT * 2.2
	target3.TakeDamage(10, RIGHT, 0.0, 0)
	var petals := freeze_group_dynamics("hardmode_armor_petal")
	for pe in petals:
		pe.VelocityPxPerUpdate = Vector3.ZERO
		pe.StepTicksForTest(1)
		pe.global_position = origin3 + RIGHT * 1.25 + UP * 1.35
	cam.global_position = origin3 + FORWARD * 5.1 + UP * 1.75 + RIGHT * 0.9
	cam.look_at(origin3 + UP * 0.95, UP)
	await process_frame
	add_stage_light(origin3 + UP * 1.3, Color(1.0, 0.5, 0.95), 4.2)
	set_overlay_icon("Item_1210", 0)
	set_overlay_icon("Projectile_221", 1)
	print("Showcase Orichalcum: petals=%d spawned=%d cooldown=%d frame=%d" % [
		petals.size(), int(player.HardmodeArmorOrichalcumPetalsSpawned),
		int(player.HardmodeArmorOrichalcumCooldownRemainingTicks),
		int(petals[0].Frame) if petals.size() > 0 else -1])
	await physics_frame
	await physics_frame
	await shot("03_orichalcum_petal_221")

	# 04: Titanium full set -> 7 Projectile 908 shards orbiting player.
	clear_stage()
	await clear_combat()
	equip_set(["TitaniumMask", "TitaniumBreastplate", "TitaniumLeggings"])
	for i in range(7):
		if i > 0:
			player.AdvanceHardmodeArmorSetTicksForTest(10)
		var trigger = spawn_dummy(player.global_position + Vector3(40.0 + i, 0.0, 40.0))
		trigger.TakeDamage(10, RIGHT, 0.0, 0)
		trigger.queue_free()
	var shards := freeze_group_dynamics("hardmode_armor_titanium_shard")
	# Keep miscCounter fixed while settling for an evenly spread 7-shard ring.
	for sh in shards:
		sh.StepTicksForTest(24)
	var ring_center := player.global_position + UP * 0.9
	cam.global_position = ring_center + Vector3(5.8, 2.8, 5.8)
	cam.look_at(ring_center, UP)
	await process_frame
	add_stage_light(ring_center + UP * 1.4, Color(0.66, 0.78, 1.0), 4.6)
	set_overlay_icon("Item_1215", 0)
	set_overlay_icon("Buff_306", 1)
	print("Showcase Titanium: shards=%d buff=%s procs=%d frames=%s" % [
		shards.size(), str(player.HasBuff("TitaniumStorm")),
		int(player.HardmodeArmorTitaniumProcs),
		str(shards.map(func(s): return int(s.Frame)))])
	await physics_frame
	await physics_frame
	await shot("04_titanium_storm_shards")
	print("Showcase complete")
	world.queue_free()
	await process_frame
	await create_timer(0.2).timeout
	quit(0)

func _make_icon_rect(left_offset: float) -> TextureRect:
	var rect := TextureRect.new()
	rect.anchor_left = 0.0
	rect.anchor_top = 1.0
	rect.anchor_right = 0.0
	rect.anchor_bottom = 1.0
	rect.offset_left = left_offset
	rect.offset_top = -172.0
	rect.offset_right = left_offset + 132.0
	rect.offset_bottom = -40.0
	rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	rect.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return rect
