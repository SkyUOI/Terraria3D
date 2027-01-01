extends SceneTree

# Rendered Vulkan showcase for WEAPON-DEADCELLS-RUINOUS-KILLING-BARNACLE-SWARM:
# 01: item icons, Buff 394/356 and authentic Projectile 1024/1025/1026/1027/1119/1120 sheets.
# 02: Ruinous Staff ForbiddenMinion 1119 windup (frame 5) + Projectile 1120 + icons.
# 03: Killing Deck Projectile 1024 fan, reverse card, attached card + icons.
# 04: Barnacle Staff sentry Projectile 1025 + Projectile 1026 shot + dummy + icon.
# 05: Swarm Grenade pet Projectile 1027 (5 frames) + Buff 356 + icon.
# Run: bash scripts/capture-game.sh ruinous-killing-barnacle-swarm \
#   tests/ruinous_killing_barnacle_swarm_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D
var cam: Camera3D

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

func add_image(image_name: String, max_size: float, pos: Vector3) -> void:
	var path := "res://resources/images/%s.png" % image_name
	if not ResourceLoader.exists(path):
		return
	var tex: Texture2D = load(path)
	if tex == null:
		return
	var icon_size := Vector2(tex.get_width(), tex.get_height())
	var scale := minf(max_size / maxf(1.0, icon_size.x), max_size / maxf(1.0, icon_size.y))
	add_billboard(tex, icon_size * scale, pos)

func clear_stage() -> void:
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "DeadCellsBatch2ShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"killing_deck_card", "killing_deck_projectile", "ruinous_staff_shot",
		"forbidden_minion_shot", "barnacle_shot", "deadcells_barnacle_shot",
		"player_sentry", "summon_minion", "magic_projectile",
		"deadcells_swarm_pet_dust", "barnacle_spawn_dust",
		"barnacle_attach_dust", "barnacle_shot_firing_dust",
		"barnacle_shot_firing_smoke", "ruinous_shot_dust",
		"ruinous_shot_kill_dust", "killing_deck_card_spawn_dust",
		"killing_deck_card_attach_dust", "killing_deck_card_return_dust",
		"killing_deck_card_kill_dust", "moon_event_enemy", "enemy",
		"dropped_item", "vanilla_dust",
	]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame
	if player != null:
		player.SyncDeadCellsMinionBuffsForTest()
		player.SyncForbiddenMinionBuffForTest()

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

func select_item(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.ResetUseCooldownForTest()

func frame_player(forward_dist: float, height: float, side: float, look_up: float, look_forward: float) -> void:
	cam.global_position = player.global_position + FORWARD * forward_dist + UP * height + RIGHT * side
	cam.look_at(player.global_position + UP * look_up + FORWARD * look_forward, UP)
	await process_frame

func _first_group(group_name: String) -> Node:
	for node in get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if node.get("Finished") != null and bool(node.get("Finished")):
				continue
			return node
	return null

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
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ResetDeadCellsBatch2ForTest()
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
	# Clear a small open-air staging volume above the player so dummy, minion,
	# sentry and projectile framing is independent of local tree/terrain cover.
	var base_cell := Vector3i((player.global_position / 0.5).floor())
	var stage_tool = world.Terrain.get_voxel_tool()
	for dx in range(-10, 11):
		for dz in range(-18, 7):
			for dy in range(1, 26):
				stage_tool.set_voxel(base_cell + Vector3i(dx, dy, dz), 0)
	await process_frame
	cam = Camera3D.new()
	cam.fov = 45.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	await process_frame
	await physics_frame
	await physics_frame
	clear_stage()

	# 01: icons + buff icons + authentic projectile/minion sheets on sky backdrop.
	player.visible = false
	cam.global_position = player.global_position + UP * 34.0
	cam.look_at(cam.global_position + FORWARD * 6.0, UP)
	await process_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var board := cam.global_position + fwd * 6.6
	add_stage_light(board - fwd * 1.2, Color(0.94, 0.95, 1.0), 3.4)
	var top_icons := ["Item_6164", "Item_5461", "Item_5463", "Item_5466",
		"Buff_394", "Buff_356"]
	for i in range(top_icons.size()):
		var x := (float(i) - 2.5) * 0.78
		add_image(top_icons[i], 0.64, board + right * x + up * 0.85)
	var bottom_sprites := ["Projectile_1119", "Projectile_1120", "Projectile_1024",
		"Projectile_1025", "Projectile_1026", "Projectile_1027"]
	for i in range(bottom_sprites.size()):
		var x := (float(i) - 2.5) * 0.92
		add_image(bottom_sprites[i], 0.95, board + right * x - up * 0.62)
	await physics_frame
	await physics_frame
	await shot("01_icons_and_authentic_sprites")

	# 02: Ruinous Staff ForbiddenMinion in frame-5 windup + Projectile 1120.
	clear_stage()
	player.visible = false
	await clear_combat()
	select_item("ForbiddenMinion")
	player.UseSelectedItem()
	var minion = player.FindActiveMinionByKindForTest("ForbiddenMinion")
	if minion != null:
		minion.set_physics_process(false)
		minion.VanillaRandomRollOverrideForTest = 0
		minion.global_position = player.global_position + FORWARD * 1.7 + RIGHT * 0.8 + UP * 1.45
		var dummy2 = spawn_dummy(player.global_position + FORWARD * 4.5 + RIGHT * -1.2 + UP * 0.05)
		minion.StepTicksForTest(71)  # initial ai0=45 + 26 = 124 -> frame 5 windup
		var shot2 = load("res://src/items/RuinousStaffShot.cs").new()
		shot2.OwnerPlayer = player
		shot2.Damage = 40
		shot2.Knockback = 4.0
		showcase_root.add_child(shot2)
		shot2.global_position = minion.global_position + (dummy2.global_position + UP * 0.7 - minion.global_position) * 0.62
		shot2.set_physics_process(false)
		var midpoint2: Vector3 = (minion.global_position + dummy2.global_position) * 0.5 + UP * 0.35
		cam.global_position = midpoint2 + FORWARD * 3.5 + UP * 1.1 + RIGHT * 1.3
		cam.look_at(midpoint2, UP)
		await process_frame
		add_stage_light(midpoint2 + FORWARD * 0.8 + UP * 0.4, Color(1.0, 0.56, 0.22), 3.6)
		var fwd2: Vector3 = -cam.global_basis.z.normalized()
		var right2: Vector3 = cam.global_basis.x.normalized()
		var up2: Vector3 = cam.global_basis.y.normalized()
		var icon2 = cam.global_position + fwd2 * 3.3 - right2 * 1.6 + up2 * 0.35
		add_image("Item_6164", 0.60, icon2)
		add_image("Buff_394", 0.50, icon2 - up2 * 0.78)
		print("Showcase Ruinous: ai0=%d frame=%d shots=%d target=%s" % [
			int(minion.ForbiddenAi0), int(minion.ForbiddenFrame),
			int(minion.ForbiddenShotCount), str(minion.CurrentTargetTypeId)])
	await physics_frame
	await physics_frame
	await shot("02_ruinous_staff_forbidden_minion_and_shot")

	# 03: Killing Deck fan + attached card + icon.
	clear_stage()
	player.visible = false
	await clear_combat()
	player.ResetDeadCellsBatch2ForTest()
	select_item("DeadCellsKillingDeck")
	player.Mana = 500
	player.UseSelectedItem()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var cards: Array = []
	for node in get_nodes_in_group("killing_deck_card"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.Finished):
			cards.append(node)
	for card in cards:
		card.set_physics_process(false)
		card.VelocityPxPerUpdate = Vector3.ZERO
		card.CurveParam = 0.0
	var fan_cards: Array = []
	for i in range(cards.size()):
		if i >= 3:
			fan_cards.append(cards[i])
	var dummy3 = spawn_dummy(player.global_position + FORWARD * 3.2 + RIGHT * 1.2 + UP * 0.05)
	for i in range(fan_cards.size()):
		var fc = fan_cards[i]
		var angle := (float(i) - 2.5) * 0.23
		fc.global_position = player.global_position + FORWARD * (1.5 + absf(angle) * 1.2) + RIGHT * sin(angle) * 2.1 + UP * 0.95
		fc.StepTicksForTest(4)
	# One reverse card for contrast.
	if cards.size() >= 2:
		var rev = cards[1]
		rev.global_position = player.global_position + FORWARD * 0.35 + RIGHT * -1.65 + UP * 0.9
		rev.StepTicksForTest(4)
	# One card sticking to the dummy (frame 0).
	if cards.size() >= 1:
		var stuck = cards[0]
		stuck.CritChance = 0
		stuck.global_position = dummy3.global_position + UP * 0.7
		stuck.StepTicksForTest(1)
	var midpoint3: Vector3 = player.global_position + FORWARD * 2.0 + UP * 0.95
	cam.global_position = midpoint3 + FORWARD * 4.6 + UP * 1.6 + RIGHT * 1.1
	cam.look_at(midpoint3, UP)
	await process_frame
	add_stage_light(midpoint3 + FORWARD * 0.8 + UP * 0.5, Color(0.55, 0.94, 0.72), 3.4)
	var fwd3: Vector3 = -cam.global_basis.z.normalized()
	var right3: Vector3 = cam.global_basis.x.normalized()
	var up3: Vector3 = cam.global_basis.y.normalized()
	var icon3 = cam.global_position + fwd3 * 3.4 - right3 * 2.0 + up3 * 1.05
	add_image("Item_5461", 0.62, icon3)
	print("Showcase KillingDeck: cards=%d fan=%d dummy_hp=%d" % [
		int(cards.size()), int(fan_cards.size()), int(dummy3.Health.CurrentHealth)])
	await physics_frame
	await physics_frame
	await shot("03_killing_deck_fan_and_attached_card")

	# 04: Barnacle sentry 1025 + Projectile 1026 shot + dummy.
	clear_stage()
	player.visible = false
	await clear_combat()
	select_item("DeadCellsBarnacleSummonItem")
	player.UseSelectedItem()
	var sentry = _first_group("player_sentry")
	if sentry != null:
		sentry.set_physics_process(false)
		sentry.global_position = player.global_position + FORWARD * 1.8 + UP * 1.1
		sentry.StepBarnacleTicksForTest(50)
		var dummy4 = spawn_dummy(sentry.global_position + RIGHT * 2.0 + UP * -0.25)
		sentry.StepBarnacleTicksForTest(1)
		var shot4 = _first_group("barnacle_shot")
		if shot4 != null:
			shot4.set_physics_process(false)
			shot4.global_position = sentry.global_position + (dummy4.global_position + UP * 0.7 - sentry.global_position) * 0.55 + UP * 0.15
			shot4.Velocity = Vector3.ZERO
		var midpoint4: Vector3 = (sentry.global_position + dummy4.global_position) * 0.5 + UP * 0.25
		cam.global_position = midpoint4 + FORWARD * 4.6 + UP * 1.35 + RIGHT * 0.8
		cam.look_at(midpoint4, UP)
		await process_frame
		if dummy4 != null:
			dummy4.visible = false
		add_stage_light(midpoint4 + FORWARD * 0.8 + UP * 0.4, Color(0.56, 0.92, 0.78), 3.4)
		var fwd4: Vector3 = -cam.global_basis.z.normalized()
		var right4: Vector3 = cam.global_basis.x.normalized()
		var up4: Vector3 = cam.global_basis.y.normalized()
		var icon4 = cam.global_position + fwd4 * 3.4 - right4 * 1.6 + up4 * 0.3
		add_image("Item_5463", 0.62, icon4)
		print("Showcase Barnacle: mode=%s frame=%d fired=%d shots=%d shot=%s" % [
			"attached" if bool(sentry.BarnacleAttached) else "rising",
			int(sentry.BarnacleFrame), int(sentry.BarnacleShotsFired),
			int(sentry.AttacksPerformed), str(shot4 != null)])
	await physics_frame
	await physics_frame
	await shot("04_barnacle_sentry_and_onfire_shot")

	# 05: Swarm Grenade pet Projectile 1027 + Buff 356 + icon.
	clear_stage()
	player.visible = true
	await clear_combat()
	select_item("DeadCellsSwarmGrenade")
	player.UseSelectedItem()
	player.SpecialEquip.SyncDeadCellsSwarmPetForTest()
	player.SpecialEquip.AdvanceDeadCellsSwarmPetForTest(60)
	await process_frame
	var pet_pos: Vector3 = player.SpecialEquip.DeadCellsSwarmPetPosition
	var midpoint5: Vector3 = (player.global_position + pet_pos) * 0.5 + UP * 0.75
	cam.global_position = midpoint5 + FORWARD * 2.7 + UP * 1.0 + RIGHT * 1.5
	cam.look_at(midpoint5, UP)
	await process_frame
	add_stage_light(midpoint5 + FORWARD * 0.5 + UP * 0.4, Color(0.55, 0.92, 0.62), 3.2)
	var fwd5: Vector3 = -cam.global_basis.z.normalized()
	var right5: Vector3 = cam.global_basis.x.normalized()
	var up5: Vector3 = cam.global_basis.y.normalized()
	var icon5 = cam.global_position + fwd5 * 3.2 - right5 * 1.85 + up5 * 0.45
	add_image("Item_5466", 0.58, icon5)
	add_image("Buff_356", 0.48, icon5 - up5 * 0.7)
	print("Showcase Swarm: visible=%s frame=%s frames=%s pet_pos=%s" % [
		str(player.SpecialEquip.DeadCellsSwarmPetVisible),
		str(player.SpecialEquip.DeadCellsSwarmPetFrame),
		str(player.SpecialEquip.DeadCellsSwarmPetFrameCount), str(pet_pos)])
	await physics_frame
	await physics_frame
	await shot("05_swarm_biter_pet_and_buff")
	print("Showcase complete")
	quit(0)
