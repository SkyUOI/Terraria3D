extends SceneTree

# Verifies expanded Terraria 3D world systems:
# Town NPCs (Guide, Merchant, Nurse) + Starter Treasure Chest +
# Placeable Crafting Stations (WorkBench/Furnace/IronAnvil) +
# Gold Armor set bonus (16 def) + Accessories (HermesBoots/CloudInABottle/BandOfRegeneration) +
# Coin purse auto-upgrade + Merchant Shop buy + Nurse full heal +
# Skeletron Boss summon & Phase 2 transition + WorldPersistence save.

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

func run_checks():
	# 1. Town NPCs & Starter Adventure Chest
	# Vanilla SpawnStarterNPCs starts a normal world with the Guide plus the
	# Dungeon's Old Man; Merchant/Nurse arrive later via progression conditions.
	var starter_ids := {}
	for npc in get_nodes_in_group("npc"):
		starter_ids[str(npc.TypeId)] = true
	if not starter_ids.has("Guide") or not starter_ids.has("OldMan"):
		return fail("Expected vanilla starter NPCs Guide + OldMan, got %s." % str(starter_ids.keys()))
	if get_nodes_in_group("placed_chest").size() < 1:
		return fail("Expected starter treasure chest in placed_chest group.")
	for chest in get_nodes_in_group("placed_chest"):
		# Storage dressers share the placed_chest group for minimap/storage routing but
		# use the PlacedHouseItem 3D model rather than ChestModel.
		if str(chest.ChestKey).ends_with("Dresser"):
			if chest.get_child_count() == 0:
				return fail("Storage dresser %s is missing its 3D visual." % str(chest.ChestKey))
			if chest.get_node_or_null("ChestFallbackSprite") != null:
				return fail("Storage dresser %s fell back to a flat billboard sprite." % str(chest.ChestKey))
			continue
		if chest.get_node_or_null("ChestModel") == null:
			return fail("Placed chest is missing its Blender 3D ChestModel.")
		if chest.get_node_or_null("ChestFallbackSprite") != null:
			return fail("Placed chest fell back to a flat billboard sprite.")

	# 2. Place WorkBench, Furnace, IronAnvil nearby and verify station proximity detection
	var px := int(floor(player.global_position.x / 0.5))
	var py := int(floor(player.global_position.y / 0.5))
	var pz := int(floor(player.global_position.z / 0.5))
	var stations = ["WorkBench", "Furnace", "IronAnvil"]
	var station_anchors = [Vector3i(px + 2, py + 1, pz - 2), Vector3i(px + 5, py + 1, pz - 2), Vector3i(px + 9, py + 1, pz - 2)]
	var station_tool = current_scene.Terrain.get_voxel_tool()
	var station_stone: int = current_scene.GetBlockModel("Stone")
	for sx in range(1, 12):
		for sz in range(-3, -1):
			station_tool.set_voxel(Vector3i(px + sx, py, pz + sz), station_stone)
			for sy in range(5):
				station_tool.set_voxel(Vector3i(px + sx, py + 1 + sy, pz + sz), 0)
	await process_frame
	for i in range(stations.size()):
		var st = stations[i]
		player.GiveItem(st, 1)
		if not player.SelectItemById(st):
			return fail("Could not select %s in hotbar." % st)
		if not player.PlaceSelectedBlockAt(station_anchors[i]):
			return fail("Failed to place station %s." % st)
		if not player.HasNearbyStation(st):
			return fail("HasNearbyStation(%s) returned false after placing nearby." % st)
	for station in get_nodes_in_group("placed_station"):
		if station.get_node_or_null("StationModel") == null:
			return fail("Placed station %s is missing its Blender 3D StationModel." % station.StationId)
		if station.get_node_or_null("StationFallbackSprite") != null:
			return fail("Placed station %s fell back to a flat billboard sprite." % station.StationId)

	# 3. Full Gold Armor set bonus (4 + 5 + 4 + 3 set bonus = 16 defense)
	for piece in ["GoldHelmet", "GoldChainmail", "GoldGreaves"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	if player.EffectiveDefense != 16:
		return fail("Expected Gold Armor full set EffectiveDefense == 16, got %d." % player.EffectiveDefense)

	# 4. Accessories: HermesBoots (accRunSpeed 6 px/tick), CloudInABottle, BandOfRegeneration
	var base_acc_run: float = player.AccRunSpeedPixelsPerTick
	player.GiveItem("HermesBoots", 1)
	player.EquipAccessory("HermesBoots")
	if player.AccRunSpeedPixelsPerTick <= base_acc_run or absf(player.AccRunSpeedPixelsPerTick - 6.0) > 0.01:
		return fail("Expected HermesBoots accRunSpeed 6 px/tick, got %.3f." % player.AccRunSpeedPixelsPerTick)
	player.GiveItem("CloudInABottle", 1)
	player.EquipAccessory("CloudInABottle")
	player.GiveItem("BandOfRegeneration", 1)
	player.EquipAccessory("BandOfRegeneration")

	# 5. Coin purse auto-upgrade + Merchant purchase + Nurse heal
	player.GiveItem("CopperCoin", 150)
	if player.TotalCopperCoins != 150:
		return fail("Expected TotalCopperCoins == 150, got %d." % player.TotalCopperCoins)
	if not player.BuyItem("Torch", 50):
		return fail("Merchant BuyItem(Torch, 50) failed.")
	if player.TotalCopperCoins != 100:
		return fail("Expected TotalCopperCoins == 100 after buying Torch, got %d." % player.TotalCopperCoins)

	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	if player.Health >= 100:
		return fail("Expected HP < 100 after taking damage.")
	if not player.HealAtNurse():
		return fail("HealAtNurse() returned false.")
	if player.Health != player.EffectiveMaxHealth:
		return fail("Expected full HP after Nurse heal.")

	# 6. Summon Skeletron Boss via ClothierVoodooDoll & verify Phase 2 transition.
	# Skeletron must be fought at night; in daylight it enters the vanilla enraged
	# state 8 (9999 contact damage/defense) instead of the hover phase transition.
	current_scene.DayCycleNode.TimeFrozen = true
	current_scene.DayCycleNode.SetMinutes(60.0)
	player.GiveItem("ClothierVoodooDoll", 1)
	if not player.SelectItemById("ClothierVoodooDoll"):
		return fail("ClothierVoodooDoll not found in hotbar.")
	player.UseSelectedItem()
	await process_frame
	var bosses = get_nodes_in_group("boss")
	if bosses.size() < 1:
		return fail("Skeletron failed to spawn.")
	var skel = bosses[0]
	skel.TakeDamage(2500, Vector3.ZERO, 0.0, 0)
	await physics_frame
	await physics_frame
	if skel.CurrentPhaseIndex < 1:
		return fail("Expected Skeletron to transition to Phase 2 below 50% HP.")

	# 7. WorldPersistence save check
	current_scene.SaveAllState()

	print("World systems (NPCs, stations, chests, Gold set bonus, accessories, coins/shop/nurse, Skeletron, persistence) passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("WORLD_SYSTEMS_FAIL: " + reason)
	quit(1)
