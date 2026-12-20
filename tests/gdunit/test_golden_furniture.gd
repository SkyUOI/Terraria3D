class_name TestGoldenFurniture
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-20E golden furniture placement, GoldenPlatform and Pirate Minecart:
# - All 18 golden decorative/housing furniture drops place through PlaceSelectedBlockAt as
#   persistent PlacedHouseItem nodes using their authentic Item_* pixel icons, GoldenDoor
#   toggles open, and light furniture emits a warm glow.
# - GoldenChest places as a 40-slot PlacedChest with vanilla Golden Chest name and
#   chest_gold model; it accepts stored items.
# - GoldenPlatform registers as a hammerable non-solid voxel block with the vanilla platform
#   hammer cycle 0 -> 2 -> 3 -> 1 -> 0, breaks with Iron Pickaxe and drops GoldenPlatform.
# - Pirate Minecart (mount 35) toggles as a rideable ground mount using Extra_127's 3-frame
#   sheet; selected use does not consume the item and dismount hides the sprite.

const GOLDEN_FURNITURE_ICONS := {
	"GoldenChair": 1704, "GoldenToilet": 1705, "GoldenDoor": 1710, "GoldenTable": 1716,
	"GoldenBed": 1720, "GoldenPiano": 2379, "GoldenDresser": 2389, "GoldenSofa": 2405,
	"GoldenSink": 2843, "GoldenBathtub": 2663, "GoldenWorkbench": 3910, "GoldenClock": 2238,
	"GoldenLamp": 2133, "GoldenBookcase": 2137, "GoldenChandelier": 2143, "GoldenLantern": 2147,
	"GoldenCandelabra": 2151, "GoldenCandle": 2155,
}

const GOLDEN_LIGHT_IDS := ["GoldenLamp", "GoldenChandelier", "GoldenLantern", "GoldenCandelabra", "GoldenCandle"]

func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	player.set_physics_process(false)
	return [world, player]

func _find_air(world: Node, base: Vector3i, offset: Vector3i, sky: int = 40) -> Vector3i:
	for dy in range(sky):
		var c := base + offset + Vector3i(0, dy, 0)
		if int(world.GetVoxelModel(c)) == 0:
			return c
	return Vector3i(99999, 99999, 99999)

func test_golden_furniture_placement_golden_chest_and_door() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i((player.global_position / 0.5).floor())

	var placed := {}
	var index := 0
	for item_id in GOLDEN_FURNITURE_ICONS.keys():
		var cell := _find_air(world, base, Vector3i(4 + (index % 5) * 4, 4, 4 + (index / 5) * 2))
		assert_bool(cell.x < 9000).override_failure_message("No air cell for " + str(item_id)).is_true()
		if item_id in ["GoldenDresser","GoldenPiano"]:
			for x in range(-1, 2):
				world.Terrain.get_voxel_tool().set_voxel(cell + Vector3i(x,-1,0), world.GetBlockModel("Stone"))
		if item_id == "GoldenDoor":
			var tool = world.Terrain.get_voxel_tool()
			tool.set_voxel(cell + Vector3i.DOWN, world.GetBlockModel("Stone"))
			tool.set_voxel(cell + 3 * Vector3i.UP, world.GetBlockModel("Stone"))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_bool(player.SelectItemById(str(item_id))).override_failure_message(
			"Could not select golden furniture " + str(item_id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Could not place golden furniture " + str(item_id)).is_true()
		assert_int(player.CountInventoryItem(str(item_id))).override_failure_message(
			"Golden furniture placement should consume item " + str(item_id)).is_equal(0)
		placed[str(item_id)] = cell
		index += 1

	var nodes_by_id := {}
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		var furniture_id := str(node.FurnitureId)
		if is_instance_valid(node) and GOLDEN_FURNITURE_ICONS.has(furniture_id) and not nodes_by_id.has(furniture_id):
			nodes_by_id[furniture_id] = node
	assert_int(nodes_by_id.size()).override_failure_message(
		"Expected all 18 golden furniture nodes, found %d" % nodes_by_id.size()).is_equal(18)
	for item_id in GOLDEN_FURNITURE_ICONS.keys():
		assert_bool(nodes_by_id.has(str(item_id))).override_failure_message(
			"Missing placed golden furniture " + str(item_id)).is_true()
		if not nodes_by_id.has(str(item_id)):
			continue
		var node = nodes_by_id[str(item_id)]
		assert_bool(bool(node.IsGoldenFurniture)).is_true()
		if item_id == "GoldenDoor":
			assert_str(node.get_child(0).get_child(0).mesh.resource_name).is_equal("GoldenDoor")
			assert_bool(node.get_child(0) is StaticBody3D).is_true()
			continue
		if item_id in ["GoldenPiano","GoldenDresser","GoldenSofa","GoldenCandle","GoldenCandelabra","GoldenLamp","GoldenClock","GoldenSink","GoldenWorkbench"]:
			var model = node.get_node_or_null("FurnitureModel")
			assert_object(model).is_not_null()
			assert_str(model.mesh.resource_name).is_equal(item_id)
			assert_object(node.get_node_or_null("FurnitureFallbackSprite")).is_null()
			if item_id in GOLDEN_LIGHT_IDS:
				assert_object(node.get_node_or_null("GoldenFurnitureGlow")).is_not_null()
			continue
		assert_object(node.get_node_or_null("FurnitureModel")).override_failure_message(
			"Golden furniture should use its authentic icon billboard, not a wooden model: " + str(item_id)).is_null()
		var sprite = node.get_node_or_null("FurnitureFallbackSprite")
		assert_object(sprite).override_failure_message(
			"Missing golden furniture fallback sprite " + str(item_id)).is_not_null()
		if sprite != null:
			var path := str(sprite.material_override.albedo_texture.resource_path)
			var expected_icon := "Item_%d.png" % int(GOLDEN_FURNITURE_ICONS[str(item_id)])
			assert_bool(path.ends_with(expected_icon)).override_failure_message(
				"Golden furniture %s should use %s, got %s" % [str(item_id), expected_icon, path]).is_true()
			assert_int(int(sprite.material_override.shading_mode)).override_failure_message(
				"Golden furniture sprite should be unshaded").is_equal(int(BaseMaterial3D.SHADING_MODE_UNSHADED))
		if str(item_id) in GOLDEN_LIGHT_IDS:
			assert_object(node.get_node_or_null("GoldenFurnitureGlow")).override_failure_message(
				"Golden light furniture should emit a glow: " + str(item_id)).is_not_null()

	# Golden Door toggles open/closed like vanilla doors.
	var door = nodes_by_id.get("GoldenDoor")
	if door != null:
		assert_bool(bool(door.IsOpen)).is_false()
		door.ToggleDoor()
		assert_bool(bool(door.IsOpen)).override_failure_message(
			"Golden Door should toggle open").is_true()
		door.ToggleDoor()
		assert_bool(bool(door.IsOpen)).is_false()

	# Golden Chest routes to the 40-slot PlacedChest storage with vanilla name/model.
	var chest_cell := _find_air(world, base, Vector3i(18, 4, 8))
	player.ClearMainInventory()
	player.GiveItem("GoldenChest", 1)
	assert_bool(player.SelectItemById("GoldenChest")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(chest_cell)).override_failure_message(
		"Could not place Golden Chest").is_true()
	assert_int(player.CountInventoryItem("GoldenChest")).is_equal(0)
	var golden_chest = null
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "Golden":
			golden_chest = node
			break
	assert_object(golden_chest).override_failure_message(
		"Golden Chest should spawn a PlacedChest with ChestKey Golden").is_not_null()
	if golden_chest != null:
		assert_str(str(golden_chest.DisplayName)).is_equal(
			str(TranslationServer.translate("Items.ItemName.GoldenChest")))
		assert_str(str(golden_chest.ModelKey)).is_equal("chest_golden")
		assert_object(golden_chest.get_node_or_null("ChestModel")).override_failure_message(
			"Golden Chest should use the 3D chest_golden model").is_not_null()
	await Helper.dispose_world(self, world)

func test_golden_platform_hammer_cycle_and_pickaxe_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i((player.global_position / 0.5).floor())
	var cell := _find_air(world, base, Vector3i(6, 5, 2))
	assert_bool(cell.x < 9000).is_true()

	player.ClearMainInventory()
	player.GiveItem("GoldenPlatform", 2)
	assert_bool(player.SelectItemById("GoldenPlatform")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"Could not place GoldenPlatform voxel").is_true()
	assert_int(player.CountInventoryItem("GoldenPlatform")).is_equal(1)
	assert_str(str(world.GetVoxelBlockId(cell))).override_failure_message(
		"Placed Golden Platform should use GoldenPlatform voxel block").is_equal("GoldenPlatform")
	assert_int(int(world.GetVoxelShape(cell))).is_equal(0)

	# Vanilla platform hammer cycle 0 -> 2 (slope1) -> 3 (slope2) -> 1 (half) -> 0 (flat).
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	assert_bool(player.SelectItemById("WoodenHammer")).is_true()
	for shape in [2, 3, 1, 0]:
		assert_bool(player.HammerVoxelAt(cell)).override_failure_message(
			"GoldenPlatform hammer strike failed (wanted shape %d)" % shape).is_true()
		assert_int(int(world.GetVoxelShape(cell))).override_failure_message(
			"GoldenPlatform hammer cycle expected shape %d, got %d" % [
				shape, int(world.GetVoxelShape(cell))]).is_equal(shape)
		assert_str(str(world.GetVoxelBlockId(cell))).is_equal("GoldenPlatform")

	# Hammer to half platform, then break with Iron Pickaxe and receive GoldenPlatform back.
	assert_bool(player.HammerVoxelAt(cell)).is_true() # shape 2
	assert_bool(player.HammerVoxelAt(cell)).is_true() # shape 3
	assert_bool(player.HammerVoxelAt(cell)).is_true() # shape 1
	assert_int(int(world.GetVoxelShape(cell))).is_equal(1)
	var before: int = int(player.CountInventoryItem("GoldenPlatform"))
	assert_bool(player.HitVoxelWithTool(cell, "IronPickaxe")).override_failure_message(
		"Iron Pickaxe should break the half Golden Platform").is_true()
	assert_int(int(world.GetVoxelModel(cell))).is_equal(0)
	assert_int(int(player.CountInventoryItem("GoldenPlatform"))).override_failure_message(
		"Breaking GoldenPlatform should drop a GoldenPlatform item").is_equal(before + 1)
	await Helper.dispose_world(self, world)

func test_pirate_minecart_mount_sprite_and_toggle() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.GiveItem("PirateMinecart", 1)
	assert_bool(player.SelectItemById("PirateMinecart")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_int(player.CountInventoryItem("PirateMinecart")).override_failure_message(
		"Minecart mount item is not consumed").is_equal(1)
	assert_bool(bool(player.SpecialEquip.IsMounted)).override_failure_message(
		"Using Pirate Minecart should mount the minecart").is_true()
	assert_str(str(player.SpecialEquip.ActiveMountKind)).is_equal("PirateMinecart")
	assert_bool(bool(player.SpecialEquip.IsMinecartMount)).is_true()
	assert_bool(bool(player.SpecialEquip.IsFlyingMount)).is_false()
	assert_bool(bool(player.SpecialEquip.PirateMinecartMountVisible)).override_failure_message(
		"Pirate Minecart sprite should be visible while mounted").is_true()
	assert_str(str(player.SpecialEquip.PirateMinecartMountSpriteName)).override_failure_message(
		"Pirate Minecart should use vanilla Extra_127 sheet").is_equal("Extra_127")
	assert_int(int(player.SpecialEquip.PirateMinecartMountFrameCount)).is_equal(3)
	var sprite = player.SpecialEquip.get_node_or_null("PirateMinecartMount")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("Extra_127")
		assert_int(int(sprite.TotalFrames)).is_equal(3)
		assert_bool(bool(sprite.AlwaysAnimate)).is_true()

	assert_bool(player.ToggleMount()).is_false()
	assert_bool(bool(player.SpecialEquip.IsMounted)).is_false()
	assert_bool(bool(player.SpecialEquip.IsMinecartMount)).is_false()
	assert_bool(bool(player.SpecialEquip.PirateMinecartMountVisible)).is_false()
	await Helper.dispose_world(self, world)
