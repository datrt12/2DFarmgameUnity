extends Node2D
## Cocotas Farm Starter: a playable mini farm (Cocotas Farm by Cocotas Lab).
##
## Walk with WASD or the arrow keys, or click a cell: the Farmer walks next to it and acts on it.
## - Hoe (key 1): click the grass to turn it into a tilled bed.
## - Click an empty bed: pick a seed in the panel (growing time and selling price).
## - Watering can (key 2): click a dry bed to water it. A crop only grows on wet soil.
## - Click a ripe crop to harvest it: the coins go up and the bed is dry and empty again.
## Space or E acts on the cell in front of the Farmer. Esc closes the seed panel.
##
## The beds fill their cell exactly with the "dual grid" of the Ground guide: the soil of each cell lives in this script,
## and the Ground layer, moved by (-32, -32), draws one tile per cell corner, picked by the 4 cells around that corner
## (the 4 digits of the tile name). Each cell is then made of 4 quarters of 4 corner tiles, so watering one cell only
## swaps its 4 quarters for the same quarters of tilled_wet.png, in the WetSoil layer (32 px tiles, on top of Ground).
## The Farmer only walks and stands: the Starter has no action animations.

const CELL := 64
## The field, in cells (the Ground layer has one more tile in each direction).
const SIZE := Vector2i(18, 10)
## Source ids of the Starter TileSet (the same ids as in the Ground pack TileSet).
const GRASS := 0
const DRY := 2
const WET := 3
## Atlas position of each tile of tilled_dry.png and tilled_wet.png, by its corners (NW, NE, SW, SE; 1 = tilled).
const WANG := {
	"0000": Vector2i(0, 0), "0100": Vector2i(1, 0), "1001": Vector2i(2, 0), "0010": Vector2i(3, 0),
	"0001": Vector2i(0, 1), "0011": Vector2i(1, 1), "0111": Vector2i(2, 1), "1010": Vector2i(3, 1),
	"0110": Vector2i(0, 2), "1101": Vector2i(1, 2), "1111": Vector2i(2, 2), "1011": Vector2i(3, 2),
	"1000": Vector2i(0, 3), "0101": Vector2i(1, 3), "1110": Vector2i(2, 3), "1100": Vector2i(3, 3),
}
## Where the Farmer stands to work a cell: this far from its center, on the side he comes from.
const STAND := 44.0

enum Tool { HOE, WATERING_CAN }

## The 2 seeds of the panel: the crop, the produce icon, the growing time (on wet soil) and the selling price.
const SEEDS := [
	{"name": "Carrot", "crop": CocotasCrop.Crop.CARROT, "produce": "carrot", "seconds": 8.0, "price": 8},
	{"name": "Tomato", "crop": CocotasCrop.Crop.TOMATO, "produce": "tomato", "seconds": 14.0, "price": 15},
]
const TOOL_HINTS := ["Hoe: click the grass to make a bed", "Watering can: click a dry bed to water it"]

## Cells that start tilled, and the ones of them that start wet. The crops that start planted are the CocotasCrop nodes
## under World (each one on the cell under it).
@export var start_tilled: Array[Vector2i] = []
@export var start_wet: Array[Vector2i] = []
## Multiplies the growing time (2.0 grows twice as fast).
@export var growth_speed := 1.0

var tool := Tool.HOE
var coins := 0
var tilled := {}     # cell -> true
var wet := {}        # cell -> true
var plants := {}     # cell -> {"node": CocotasCrop, "seed": int, "grown": float}
var pending := {}    # the action waiting for the Farmer to arrive: {"cell": Vector2i, "action": String}
var seed_cell := Vector2i(-1, -1)
var _grass := {}     # corner tile -> grass fill (grass_variant())
var _by_keys := false

@onready var ground := $Ground as TileMapLayer
@onready var wet_soil := $WetSoil as TileMapLayer
@onready var world := $World as Node2D
@onready var farmer := $World/Farmer as CocotasCharacter
@onready var marker := $Marker as Sprite2D
@onready var signs := $Signs as Node2D
@onready var coins_label := $HUD/Root/Coins/Amount as Label
@onready var coins_box := $HUD/Root/Coins as Control
@onready var slots: Array[TextureRect] = [$HUD/Root/Hotbar/Slot1 as TextureRect, $HUD/Root/Hotbar/Slot2 as TextureRect]
@onready var tool_hint := $HUD/Root/ToolHint as Label
@onready var panel := $HUD/Root/SeedPanel as Control
@onready var slot_texture := preload("ui/hotbar_slot.png")
@onready var slot_selected_texture := preload("ui/hotbar_slot_selected.png")
@onready var soil_dry := preload("ui/soil_dry.png")
@onready var soil_watered := preload("ui/soil_watered.png")


func _ready() -> void:
	for y in SIZE.y + 1:
		for x in SIZE.x + 1:
			_grass[Vector2i(x, y)] = grass_variant(Vector2i(x, y))
	for c in start_tilled:
		tilled[c] = true
	for c in start_wet:
		wet[c] = true
	for n in world.get_children():
		var crop := n as CocotasCrop
		if crop:
			var c := cell_at(crop.position)
			var s := 0 if crop.crop == CocotasCrop.Crop.CARROT else 1
			var grown := 0.0
			if crop.stage == CocotasCrop.Stage.GROWING:
				grown = SEEDS[s].seconds * 0.5
			elif crop.stage == CocotasCrop.Stage.RIPE:
				grown = SEEDS[s].seconds
			plants[c] = {"node": crop, "seed": s, "grown": grown}
			tilled[c] = true
	for y in SIZE.y + 1:
		for x in SIZE.x + 1:
			_paint_corner(Vector2i(x, y))
	wet_soil.clear()
	for c in wet:
		_paint_wet(c)
	for c in plants:
		_update_sign(c)
	farmer.arrived.connect(_on_arrived)
	for i in slots.size():
		slots[i].gui_input.connect(_on_slot_input.bind(i))
	($HUD/Root/SeedPanel/Box/Carrot/Plant as Button).pressed.connect(plant_seed.bind(0))
	($HUD/Root/SeedPanel/Box/Tomato/Plant as Button).pressed.connect(plant_seed.bind(1))
	($HUD/Root/SeedPanel/Box/Cancel as Button).pressed.connect(close_seed_panel)
	for i in SEEDS.size():
		var row := $HUD/Root/SeedPanel/Box.get_child(i + 1)
		(row.get_node("Icon") as TextureRect).texture = CocotasProduce.icon(SEEDS[i].produce)
		(row.get_node("Text/Name") as Label).text = SEEDS[i].name
		(row.get_node("Text/Info") as Label).text = "Grows in %d s · Sells for %d" % [int(SEEDS[i].seconds), SEEDS[i].price]
	select_tool(Tool.HOE)
	_show_coins()


# ---------------------------------------------------------------- cells
static func cell_center(c: Vector2i) -> Vector2:
	return Vector2(c * CELL) + Vector2(CELL, CELL) * 0.5


static func cell_at(p: Vector2) -> Vector2i:
	return Vector2i(floori(p.x / CELL), floori(p.y / CELL))


static func inside(c: Vector2i) -> bool:
	return c.x >= 0 and c.y >= 0 and c.x < SIZE.x and c.y < SIZE.y


## What a click on the cell does with the tool in hand: "till", "plant", "water", "harvest" or "" (just walk there).
func action_for(c: Vector2i) -> String:
	if not inside(c):
		return ""
	if plants.has(c):
		if (plants[c].node as CocotasCrop).can_harvest():
			return "harvest"
		if tool == Tool.WATERING_CAN and not wet.has(c):
			return "water"
		return ""
	if tilled.has(c):
		if tool == Tool.WATERING_CAN and not wet.has(c):
			return "water"
		return "plant"
	return "till" if tool == Tool.HOE else ""


# ---------------------------------------------------------------- the 4 actions (the tests and your code can call them)
## Hoe: the grass of the cell becomes a dry tilled bed.
func till(c: Vector2i) -> bool:
	if not inside(c) or tilled.has(c):
		return false
	tilled[c] = true
	_repaint(c)
	return true


## Plants a seed (0 carrot, 1 tomato) in an empty bed.
func plant(c: Vector2i, seed_index: int) -> bool:
	if not tilled.has(c) or plants.has(c) or seed_index < 0 or seed_index >= SEEDS.size():
		return false
	var crop := preload("crop.tscn").instantiate() as CocotasCrop
	crop.position = cell_center(c)
	crop.crop = SEEDS[seed_index].crop
	crop.stage = CocotasCrop.Stage.SPROUT
	world.add_child(crop)
	plants[c] = {"node": crop, "seed": seed_index, "grown": 0.0}
	_update_sign(c)
	return true


## Watering can: the bed (empty or planted) becomes wet. A planted crop grows only while its bed is wet.
func water(c: Vector2i) -> bool:
	if not tilled.has(c) or wet.has(c):
		return false
	wet[c] = true
	_repaint(c)
	_update_sign(c, true)
	return true


## Harvests a ripe crop: adds its price to the coins and leaves the bed dry and empty.
func harvest(c: Vector2i) -> bool:
	if not plants.has(c) or not (plants[c].node as CocotasCrop).can_harvest():
		return false
	var p: Dictionary = plants[c]
	var s: Dictionary = SEEDS[p.seed]
	var crop := p.node as CocotasCrop
	plants.erase(c)
	wet.erase(c)
	_repaint(c)
	_update_sign(c)
	_pop_harvest(c, s)
	crop.queue_free()
	coins += int(s.price)
	_show_coins(true)
	return true


func select_tool(which: Tool) -> void:
	tool = which
	for i in slots.size():
		slots[i].texture = slot_selected_texture if i == int(which) else slot_texture
	tool_hint.text = TOOL_HINTS[which]


func open_seed_panel(c: Vector2i) -> void:
	seed_cell = c
	farmer.stop()
	pending.clear()
	panel.visible = true
	tool_hint.visible = false
	($HUD/Root/SeedPanel/Box/Carrot/Plant as Button).grab_focus()


func close_seed_panel() -> void:
	panel.visible = false
	tool_hint.visible = true
	seed_cell = Vector2i(-1, -1)


func plant_seed(seed_index: int) -> void:
	plant(seed_cell, seed_index)
	close_seed_panel()


func _do(c: Vector2i, action: String) -> void:
	match action:
		"till":
			till(c)
		"plant":
			open_seed_panel(c)
		"water":
			water(c)
		"harvest":
			harvest(c)


## Walks next to the cell and acts on it when he gets there (or just walks there, when the click has no action).
func act_on(c: Vector2i) -> void:
	if not inside(c) or panel.visible:
		return
	var action := action_for(c)
	if action == "":
		pending.clear()
		farmer.go_to(cell_center(c))
		return
	var stand := _stand_point(c)
	if farmer.position.distance_to(stand) < 6.0:
		farmer.look_toward(cell_center(c))
		_do(c, action)
		return
	pending = {"cell": c, "action": action}
	farmer.go_to(stand)


func _stand_point(c: Vector2i) -> Vector2:
	var center := cell_center(c)
	var side := CocotasCharacter.direction_of(farmer.position - center)
	if side == CocotasCharacter.Direction.SOUTH:
		# from the south his body would hide the crop: he works it from the side instead
		side = CocotasCharacter.Direction.WEST if farmer.position.x <= center.x else CocotasCharacter.Direction.EAST
	var p := center + CocotasCharacter.VECTORS[side] * STAND
	return p.clamp(Vector2(12, 24), Vector2(SIZE * CELL) - Vector2(12, 4))


func _on_arrived() -> void:
	if pending.is_empty():
		return
	var c: Vector2i = pending.cell
	var action := action_for(c)
	pending.clear()
	farmer.look_toward(cell_center(c))
	if action != "":
		_do(c, action)


# ---------------------------------------------------------------- ground (dual grid)
## The 4 quarters of a cell: the corner tile they come from (cell + offset) and the quarter of that tile (0 or 1 in x, y).
const QUARTERS := [[Vector2i(0, 0), Vector2i(1, 1)], [Vector2i(1, 0), Vector2i(0, 1)],
		[Vector2i(0, 1), Vector2i(1, 0)], [Vector2i(1, 1), Vector2i(0, 0)]]


func _repaint(c: Vector2i) -> void:
	for d in [Vector2i(0, 0), Vector2i(1, 0), Vector2i(0, 1), Vector2i(1, 1)]:
		_paint_corner(c + d)
	# the corner tiles changed, so the wet quarters of the cell and of its 8 neighbors may show another piece
	for y in range(-1, 2):
		for x in range(-1, 2):
			_paint_wet(c + Vector2i(x, y))


## Which of the 4 grass fills goes on the corner tile t: a fixed mix (an integer hash), so the grass never changes
## when a bed next to it is repainted.
static func grass_variant(t: Vector2i) -> int:
	var h := (t.x * 374761393 + t.y * 668265263) & 0xFFFFFFFF
	h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
	return (h ^ (h >> 16)) % 4


func _code(t: Vector2i) -> String:
	var code := ""
	for c in [t + Vector2i(-1, -1), t + Vector2i(0, -1), t + Vector2i(-1, 0), t]:
		code += "1" if tilled.has(c) else "0"
	return code


## The corner tile t sits on the corner shared by the cells t - (1, 1), t - (0, 1), t - (1, 0) and t.
func _paint_corner(t: Vector2i) -> void:
	var code := _code(t)
	if code == "0000":
		ground.set_cell(t, GRASS, Vector2i(_grass.get(t, 0), 0))
	else:
		ground.set_cell(t, DRY, WANG[code])


## The 4 quarters of a wet cell, taken from the same corner tiles in tilled_wet.png (erased when the cell is dry).
func _paint_wet(c: Vector2i) -> void:
	for q in QUARTERS:
		var t: Vector2i = c + q[0]
		var spot: Vector2i = t * 2 + q[1]
		if tilled.has(c) and wet.has(c):
			wet_soil.set_cell(spot, 0, WANG[_code(t)] * 2 + q[1])
		else:
			wet_soil.erase_cell(spot)


# ---------------------------------------------------------------- growing, signs and coins
func _process(delta: float) -> void:
	for c in plants:
		var p: Dictionary = plants[c]
		var crop := p.node as CocotasCrop
		if not wet.has(c) or crop.stage >= CocotasCrop.Stage.RIPE:
			continue
		var total: float = SEEDS[p.seed].seconds
		p.grown = minf(float(p.grown) + delta * growth_speed, total)
		var stage := CocotasCrop.Stage.SPROUT
		if p.grown >= total:
			stage = CocotasCrop.Stage.RIPE
		elif p.grown >= total * 0.5:
			stage = CocotasCrop.Stage.GROWING
		if stage != crop.stage:
			crop.stage = stage
	_update_marker()


## The sign over a planted bed: the dry-soil drop while it waits for water, and the watered drop for a moment after.
func _update_sign(c: Vector2i, just_watered := false) -> void:
	var name_ := "Sign_%d_%d" % [c.x, c.y]
	var old := signs.get_node_or_null(name_)
	if old:
		old.free()
	if not plants.has(c) or (wet.has(c) and not just_watered):
		return
	var s := Sprite2D.new()
	s.name = name_
	s.texture = soil_watered if just_watered else soil_dry
	s.scale = Vector2(0.5, 0.5)
	s.position = cell_center(c) + Vector2(20, -28)
	signs.add_child(s)
	if just_watered:
		var tw := s.create_tween()
		tw.tween_interval(0.8)
		tw.tween_property(s, "modulate:a", 0.0, 0.3)
		tw.tween_callback(s.queue_free)


func _pop_harvest(c: Vector2i, s: Dictionary) -> void:
	var icon := Sprite2D.new()
	icon.texture = CocotasProduce.icon(s.produce)
	icon.position = cell_center(c) + Vector2(0, -64)
	icon.z_index = 10
	add_child(icon)
	var gain := Label.new()
	gain.text = "+%d" % s.price
	gain.theme = $HUD/Root.theme
	gain.add_theme_font_size_override("font_size", 26)
	gain.position = cell_center(c) + Vector2(22, -104)
	gain.z_index = 10
	add_child(gain)
	for n: CanvasItem in [icon, gain]:
		var tw := n.create_tween().set_parallel()
		tw.tween_property(n, "position:y", n.position.y - 48.0, 0.8).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		tw.tween_property(n, "modulate:a", 0.0, 0.35).set_delay(0.45)
		tw.chain().tween_callback(n.queue_free)


func _show_coins(bump := false) -> void:
	coins_label.text = str(coins)
	if bump:
		coins_box.pivot_offset = coins_box.size * 0.5
		var tw := coins_box.create_tween()
		tw.tween_property(coins_box, "scale", Vector2(1.08, 1.08), 0.08)
		tw.tween_property(coins_box, "scale", Vector2.ONE, 0.16)


func _update_marker() -> void:
	var c := cell_at(get_global_mouse_position())
	marker.visible = inside(c) and not panel.visible
	if marker.visible:
		marker.position = cell_center(c)
		marker.modulate.a = 1.0 if action_for(c) != "" else 0.4


# ---------------------------------------------------------------- input
func _physics_process(_delta: float) -> void:
	if panel.visible:
		return
	var v := Vector2(
		float(Input.is_physical_key_pressed(KEY_RIGHT) or Input.is_physical_key_pressed(KEY_D))
		- float(Input.is_physical_key_pressed(KEY_LEFT) or Input.is_physical_key_pressed(KEY_A)),
		float(Input.is_physical_key_pressed(KEY_DOWN) or Input.is_physical_key_pressed(KEY_S))
		- float(Input.is_physical_key_pressed(KEY_UP) or Input.is_physical_key_pressed(KEY_W)))
	if v != Vector2.ZERO:
		pending.clear()
		_by_keys = true
		var d := CocotasCharacter.direction_of(v)
		if farmer.state != CocotasCharacter.State.WALK or farmer.direction != d:
			farmer.walk(d)
		farmer.velocity = v.normalized() * farmer.speed
		farmer.move_and_slide()
		farmer.position = farmer.position.clamp(Vector2(12, 24), Vector2(SIZE * CELL) - Vector2(12, 4))
	elif _by_keys:
		_by_keys = false
		farmer.stop()


func _unhandled_input(event: InputEvent) -> void:
	var mb := event as InputEventMouseButton
	if mb and mb.pressed and not panel.visible:
		if mb.button_index == MOUSE_BUTTON_LEFT:
			act_on(cell_at(get_global_mouse_position()))
		elif mb.button_index == MOUSE_BUTTON_WHEEL_UP or mb.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			select_tool(Tool.WATERING_CAN if tool == Tool.HOE else Tool.HOE)
		return
	var k := event as InputEventKey
	if k == null or not k.pressed or k.echo:
		return
	if panel.visible:
		if k.physical_keycode == KEY_ESCAPE:
			close_seed_panel()
			get_viewport().set_input_as_handled()
		return
	match k.physical_keycode:
		KEY_1:
			select_tool(Tool.HOE)
		KEY_2:
			select_tool(Tool.WATERING_CAN)
		KEY_SPACE, KEY_E:
			var c := cell_at(farmer.target_point())
			var action := action_for(c)
			if action != "":
				_do(c, action)


func _on_slot_input(event: InputEvent, i: int) -> void:
	var mb := event as InputEventMouseButton
	if mb and mb.pressed and mb.button_index == MOUSE_BUTTON_LEFT:
		select_tool(i as Tool)
