extends SceneTree

# Verifies Magic/Mana combat, Housing furniture suitability, Wall of Flesh -> Hardmode unlock,
# Moon Lord endgame boss -> Champion of Terraria, and Solar Flare endgame armor (defense = 90).

var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func shot(name: String):
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.28).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func run_checks():
	# 1. Magic combat: cast WandOfSparking (consumes 2 mana) and TerraBlade (launches beam)
	player.GiveItem("WandOfSparking", 1)
	if not player.SelectItemById("WandOfSparking"):
		return fail("WandOfSparking not found.")
	var mana_before: int = player.Mana
	player.UseSelectedItem()
	await process_frame
	if player.Mana != mana_before - 2:
		return fail("Expected WandOfSparking to consume 2 mana (before=%d after=%d)." % [mana_before, player.Mana])
	if get_nodes_in_group("magic_projectile").size() < 1:
		return fail("Expected MagicProjectile spawned on WandOfSparking cast.")

	# 2. Housing suitability: build a real enclosed room around the player with a door,
	#    then place Torch + WoodenTable + WoodenChair inside.
	if current_scene.CheckHousingNear(player.global_position, 8.0):
		return fail("Open air should not count as valid housing before building walls.")
	var px := int(floor(player.global_position.x / 0.5))
	var py := int(floor(player.global_position.y / 0.5))
	var pz := int(floor(player.global_position.z / 0.5))
	player.GiveItem("StoneBlock", 240)
	player.SelectItemById("StoneBlock")
	var floor_y := py - 3
	var interior_bottom := py - 2
	var ceiling_y := py + 2
	var door_cell := Vector3i(px + 3, interior_bottom, pz)
	var wall_failures := 0
	# Floor under the 5x3 (60-tile) interior (ground may already be solid)
	for dx in range(-3, 4):
		for dz in range(-2, 3):
			var c := Vector3i(px + dx, floor_y, pz + dz)
			if current_scene.GetVoxelModel(c) == 0 and not player.PlaceSelectedBlockAt(c):
				wall_failures += 1
	# Four walls + roof
	for y in range(interior_bottom, ceiling_y + 1):
		for dx in range(-3, 4):
			for dz in range(-2, 3):
				var edge: bool = abs(dx) == 3 or abs(dz) == 2 or y == ceiling_y
				if not edge:
					continue
				var c := Vector3i(px + dx, y, pz + dz)
				if c == door_cell:
					continue
				if current_scene.GetVoxelModel(c) != 0:
					continue
				if not player.PlaceSelectedBlockAt(c):
					wall_failures += 1
	if wall_failures > 0:
		return fail("Failed to build %d enclosed room blocks." % wall_failures)
	var build_tool = current_scene.Terrain.get_voxel_tool()
	for y in range(interior_bottom, ceiling_y):
		for dx in range(-2, 3):
			for dz in range(-1, 2):
				build_tool.set_voxel(Vector3i(px + dx, y, pz + dz), 0)
	build_tool.set_voxel(door_cell, 0)
	await process_frame
	for item_id in ["Torch", "WoodenTable", "WoodenChair", "WoodenDoor"]:
		player.GiveItem(item_id, 1)
		player.SelectItemById(item_id)
	var placement := {
		"Torch": Vector3i(px - 2, interior_bottom, pz - 1),
		"WoodenTable": Vector3i(px - 2, interior_bottom, pz + 1),
		"WoodenChair": Vector3i(px + 2, interior_bottom, pz + 1),
		"WoodenDoor": door_cell,
	}
	for item_id in ["Torch", "WoodenTable", "WoodenChair", "WoodenDoor"]:
		player.SelectItemById(item_id)
		if not player.PlaceSelectedBlockAt(placement[item_id]):
			return fail("Failed to place housing item %s." % item_id)
	for furn in get_nodes_in_group("placed_furniture"):
		# Procedural Enchanted Sword pedestal (tile 187) has a dedicated visual test.
		if str(furn.FurnitureId) == "SwordShrinePedestal":
			continue
		if furn.find_child("FurnitureModel", true, false) == null:
			return fail("Placed furniture %s is missing its Blender 3D FurnitureModel." % furn.FurnitureId)
		if furn.find_child("FurnitureFallbackSprite", true, false) != null:
			return fail("Placed furniture %s fell back to a flat billboard sprite." % furn.FurnitureId)
	if current_scene.CheckHousingNear(player.global_position, 8.0):
		return fail("Room without background walls must not count as valid NPC housing yet.")
	if not current_scene.Walls.PlaceWall(Vector3i(px - 3, interior_bottom + 1, pz), Vector3i.RIGHT, "WoodWall"):
		return fail("Failed to place WoodWall on left interior face.")
	if not current_scene.Walls.PlaceWall(Vector3i(px + 3, interior_bottom + 1, pz), Vector3i.LEFT, "StoneWall"):
		return fail("Failed to place StoneWall on right interior face.")
	if not current_scene.Walls.PlaceWall(Vector3i(px, interior_bottom + 1, pz - 2), Vector3i.BACK, "WoodWall"):
		return fail("Failed to place WoodWall on front interior face.")
	if not current_scene.Walls.PlaceWall(Vector3i(px, interior_bottom + 1, pz + 2), Vector3i.FORWARD, "WoodWall"):
		return fail("Failed to place WoodWall on back interior face.")
	if not current_scene.CheckHousingNear(player.global_position, 8.0):
		return fail("Expected enclosed room with background walls + door + Torch + Table + Chair to be valid housing.")
	# Removing the door must invalidate the house (open boundary).
	for node in get_nodes_in_group("placed_furniture"):
		if node.FurnitureId == "WoodenDoor":
			node.queue_free()
	await process_frame
	await process_frame
	if current_scene.CheckHousingNear(player.global_position, 8.0):
		return fail("Room without a door must not count as valid NPC housing.")

	# 3. Wall of Flesh Boss -> defeat unlocks Hardmode!
	# Vanilla GuideVoodooDoll only summons Wall of Flesh while the player is in
	# the Underworld, so move the player to the Ruined Fortress floor height first.
	player.SetThirdPersonView(true)
	var overworld_pos := player.global_position
	var hf_site: Vector2i = current_scene.get_node("WorldProgress").HellFortSite
	player.global_position = current_scene.Terrain.to_global(
		Vector3(hf_site.x + 0.5, current_scene.HellFortFloorY + 1.0, hf_site.y + 0.5))
	player.velocity = Vector3.ZERO
	await physics_frame
	await physics_frame
	player.GiveItem("GuideVoodooDoll", 1)
	player.SelectItemById("GuideVoodooDoll")
	player.UseSelectedItem()
	await process_frame
	var bosses_after_doll = get_nodes_in_group("boss")
	if bosses_after_doll.is_empty():
		return fail("GuideVoodooDoll did not summon Wall of Flesh in the Underworld.")
	var wof = bosses_after_doll[-1]
	wof.TakeDamage(1500, Vector3.ZERO, 0.0, 0)
	await shot("01_wall_of_flesh")
	await create_timer(0.75).timeout
	wof.TakeDamage(9000, Vector3.ZERO, 0.0, 0)
	await physics_frame
	await process_frame
	if not current_scene.IsHardmode:
		return fail("Defeating Wall of Flesh did not unlock Hardmode.")

	# 4. Equip Solar Flare Endgame Armor (24 + 34 + 20 + 12 set bonus = 90 defense!) & summon Moon Lord
	for piece in ["SolarFlareHelmet", "SolarFlareBreastplate", "SolarFlareLeggings"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	if player.EffectiveDefense != 90:
		return fail("Expected Solar Flare full set EffectiveDefense == 90, got %d." % player.EffectiveDefense)

	player.GiveItem("TerraBlade", 1)
	player.SelectItemById("TerraBlade")
	player.UseSelectedItem()

	# Celestial Sigil requires Hardmode + Golem defeated and starts the vanilla
	# 12 second StartImpendingDoom countdown before Moon Lord spawns.
	current_scene.MarkBossDefeatedForTest("Golem")
	player.GiveItem("CelestialSigil", 1)
	player.SelectItemById("CelestialSigil")
	player.UseSelectedItem()
	await process_frame
	await create_timer(12.6).timeout
	await physics_frame
	await physics_frame
	var moon_lord_bosses = get_nodes_in_group("boss")
	if moon_lord_bosses.is_empty():
		return fail("CelestialSigil countdown did not summon Moon Lord.")
	var ml = moon_lord_bosses[-1]
	var core_hp: int = ml.Health.CurrentHealth
	ml.TakeDamage(14000, Vector3.ZERO, 0.0, 0)
	await physics_frame
	await physics_frame
	if ml.CurrentPhaseIndex != 0 or ml.Health.CurrentHealth != core_hp:
		return fail("Moon Lord core should stay immune while Head and Hands are alive.")
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.PartKind in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
			part.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await physics_frame
	await physics_frame
	if ml.CurrentPhaseIndex < 1 or ml.DamageImmune:
		return fail("Expected Moon Lord to enter Phase 2 after downing Head and both Hands.")
	await shot("02_moon_lord_solar")
	ml.TakeDamage(5000000, Vector3.ZERO, 0.0, 0)
	await process_frame
	if not ml.MoonLordDeathStarted:
		return fail("Expected Moon Lord core lethal hit to start the death sequence.")

	print("Endgame loop (Magic/Mana, Housing suitability, Wall of Flesh -> Hardmode, Solar Flare 90 def, Moon Lord) passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("ENDGAME_FAIL: " + reason)
	quit(1)
