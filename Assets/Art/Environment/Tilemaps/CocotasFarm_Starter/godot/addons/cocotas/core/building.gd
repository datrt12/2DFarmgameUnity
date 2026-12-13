@tool
class_name CocotasBuilding
extends Node2D
## A building from Cocotas Farm by Cocotas Lab: the 4 medium structures (coop, pigsty, well and silo) and the 4 large
## buildings (farmhouse, barn, windmill and shed).
##
## Put the node in the middle of the footprint's bottom row (grid_position() does the math): the foot is 18 px below the
## node, 14 px above the footprint's bottom edge, and the base and the top sit on it. This node has y_sort_enabled on;
## turn it on in the parent node too: the building is then sorted by its foot, and whatever is lower on screen is drawn
## in front. The collision is the footprint, minus what the character walks through (the pigsty opening, the farmhouse
## porch, the front of the shed bays). The top turns semi-transparent when a character walks behind it. The door area
## tells when someone steps in (door_entered).

## Emitted when the top turns semi-transparent (true) or opaque again (false).
signal top_changed(transparent: bool)
## Emitted when a body enters the door area (the threshold; on the shed, the front of the bays): that is where the game
## switches to the interior, for example.
signal door_entered(body: Node2D)
## Emitted when the body leaves the door area.
signal door_exited(body: Node2D)

enum Type { COOP, PIGSTY, WELL, SILO, FARMHOUSE, BARN, WINDMILL, SHED }
enum BladesMode { CODE, FRAMES }

const _Assets := preload("assets.gd")

## Names used by the animations in bases.tres and by the files.
const TYPES: Array[String] = ["coop", "pigsty", "well", "silo", "farmhouse", "barn", "windmill", "shed"]
## Frame size of each piece.
const SIZES: Array[Vector2] = [Vector2(128, 192), Vector2(128, 128), Vector2(128, 192), Vector2(128, 256), Vector2(448, 320), Vector2(320, 384), Vector2(320, 448), Vector2(384, 256)]
## The foot, from the node: the base and the top sit on it, and the y-sort orders by it.
const FOOT := Vector2(0, 18)
## The base's foot, when it is not the piece's foot: on the pigsty, the back line (32 px above the foot); on the
## farmhouse, the wall line (32 px above); on the shed, the front of the load (36 px above).
const BASE_FEET: Array[Vector2] = [Vector2(0, 18), Vector2(0, -14), Vector2(0, 18), Vector2(0, 18), Vector2(0, -14), Vector2(0, 18), Vector2(0, 18), Vector2(0, -18)]
## Collision of each piece: rectangles (x, y, width, height) in node space.
const COLLISIONS := [[Rect2(-64, -32, 128, 64)], [Rect2(-64, -32, 128, 22), Rect2(-60, 12, 10, 12), Rect2(50, 12, 10, 12)], [Rect2(-64, -32, 128, 64)], [Rect2(-64, -32, 128, 64)], [Rect2(-172, -96, 344, 82), Rect2(-186, 2, 146, 10), Rect2(40, 2, 146, 10)], [Rect2(-160, -96, 320, 128)], [Rect2(-96, -96, 192, 128)], [Rect2(-182, -96, 364, 78), Rect2(-180, 8, 16, 12), Rect2(-66, 8, 16, 12), Rect2(50, 8, 16, 12), Rect2(164, 8, 16, 12)]]
## Top area (x, y, width, height) in node space: a character with its foot here is behind the building.
const TOP_AREAS: Array[Rect2] = [Rect2(-59, -143, 118, 161), Rect2(-62, -88, 124, 106), Rect2(-60, -154, 120, 172), Rect2(-56, -221, 112, 239), Rect2(-206, -282, 412, 268), Rect2(-146, -345, 292, 363), Rect2(-158, -406, 316, 424), Rect2(-189, -211, 378, 193)]
## Door area (x, y, width, height) in node space; empty on the pieces without a door.
const DOORS: Array[Rect2] = [Rect2(), Rect2(), Rect2(), Rect2(), Rect2(-28, -14, 56, 16), Rect2(-60, 28, 120, 24), Rect2(-24, 28, 48, 24), Rect2(-165, -18, 330, 26)]
## Use cell (the door's; on the well, the crank's), from the bottom-left cell of the footprint.
const USE_CELLS: Array[Vector2i] = [Vector2i(1, 1), Vector2i(0, 1), Vector2i(1, 1), Vector2i(0, 1), Vector2i(3, 1), Vector2i(2, 1), Vector2i(1, 1), Vector2i(1, 1)]
## Footprint size, in cells (columns, rows).
const FOOTPRINTS: Array[Vector2i] = [Vector2i(2, 1), Vector2i(2, 1), Vector2i(2, 1), Vector2i(2, 1), Vector2i(7, 2), Vector2i(5, 2), Vector2i(3, 2), Vector2i(6, 2)]
## The pieces that have a base with the door open (the farmhouse and the barn).
const HAS_DOOR_OPEN: Array[bool] = [false, false, false, false, true, true, false, false]
## The windmill blades' axle, from the foot.
const BLADES_AXLE := Vector2(0, -266)

## Which piece.
@export var type: Type = Type.COOP:
	set(value):
		type = value
		_update()

## Shows the top layer (the roof). Turn it off to see inside, or to put the top on another layer.
@export var show_top := true:
	set(value):
		show_top = value
		_update()

## Turns the top (and the windmill blades) semi-transparent when a character walks behind the building.
@export var fade_top := true:
	set(value):
		fade_top = value
		_update()

## Opacity of the top with the character behind (1 = opaque).
@export_range(0.0, 1.0, 0.05) var top_alpha_behind := 0.45

## Only the bodies in this group fade the top and trigger the door (empty = any CharacterBody2D or RigidBody2D). The
## example scene uses "player", so the animals do not fade the roof.
@export var fade_with: StringName = &""

## Well only: the crank turning (4 frames, 6 per second).
@export var turn_crank := false:
	set(value):
		turn_crank = value
		_update()

## Farmhouse and barn only: the door open (swaps the base; the dark inside shows).
@export var door_open := false:
	set(value):
		door_open = value
		_update()

## Windmill only: the blades turning.
@export var turn_blades := true:
	set(value):
		turn_blades = value
		_update()

## Windmill only: CODE rotates the blades texture around the axle (smooth, at any speed; the light turns with it);
## FRAMES plays the 6 spritesheet frames, at 6 per second (the light always stays at the top left).
@export var blades_mode: BladesMode = BladesMode.CODE:
	set(value):
		blades_mode = value
		_update()

## Windmill only, turning from code: degrees per second, counterclockwise. 90 = one turn every 4 seconds, the same
## speed as the frames.
@export var blades_speed := 90

static var _tops: Array[Texture2D] = []

var _transparent := false


func _ready() -> void:
	if not Engine.is_editor_hint():
		var area := get_node_or_null("AreaTop") as Area2D
		if area:
			area.body_entered.connect(_body_changed.unbind(1))
			area.body_exited.connect(_body_changed.unbind(1))
		var door := get_node_or_null("Door") as Area2D
		if door:
			door.body_entered.connect(_on_door.bind(true))
			door.body_exited.connect(_on_door.bind(false))
	_update()


func _process(delta: float) -> void:
	var rotor := get_node_or_null("Blades/Rotor") as Node2D
	if rotor and type == Type.WINDMILL and turn_blades and blades_mode == BladesMode.CODE:
		rotor.rotation = wrapf(rotor.rotation - deg_to_rad(blades_speed) * delta, -PI, PI)


## The top layer of each piece, in Type order (the roof; on the silo, the top of the tower with the roof; on the
## windmill, the cap). An entry is null when no installed pack has that piece.
static func tops() -> Array[Texture2D]:
	if _tops.is_empty():
		for piece in TYPES:
			var path := "pieces/%s_top.tres" % piece
			var tex := _Assets.find(CocotasBuilding, path) as Texture2D
			if tex == null:
				push_warning("CocotasBuilding: %s was not found in any installed pack." % path)
			_tops.append(tex)
		_tops.make_read_only()
	return _tops


## Where to put the node of a building whose footprint starts at the cell (the bottom-left one) of the ground layer.
static func grid_position(ground: TileMapLayer, cell: Vector2i, piece_type: Type = Type.COOP) -> Vector2:
	return ground.map_to_local(cell) + Vector2(FOOTPRINTS[piece_type].x * 32 - 32, 0)


## The bottom-left cell of the footprint, in the ground layer (the node must be in the right place).
func grid_cell(ground: TileMapLayer) -> Vector2i:
	return ground.local_to_map(ground.to_local(global_position) - Vector2(FOOTPRINTS[type].x * 32 - 32, 0))


## The cells of the footprint (to block them in a grid game).
func footprint_cells(ground: TileMapLayer) -> Array[Vector2i]:
	var c := grid_cell(ground)
	var out: Array[Vector2i] = []
	for j in FOOTPRINTS[type].x:
		for i in FOOTPRINTS[type].y:
			out.append(c + Vector2i(j, -i))
	return out


## The cell where the character stands to use the building: just below the footprint, in the door's column (on the
## well, the crank's; on the pigsty, the opening takes both and the left one counts; on the shed, the crates' bay).
func use_cell(ground: TileMapLayer) -> Vector2i:
	return grid_cell(ground) + USE_CELLS[type]


## Name of the piece ("coop", "pigsty", "well", "silo", "farmhouse", "barn", "windmill" or "shed").
func type_name() -> String:
	return TYPES[type]


## Turns the top (and the blades) semi-transparent (true) or opaque (false).
func set_top_transparent(transparent: bool) -> void:
	var a := top_alpha_behind if transparent else 1.0
	var top := get_node_or_null("Top") as CanvasItem
	if top:
		top.modulate.a = a
	var blades := get_node_or_null("Blades") as CanvasItem
	if blades:
		blades.modulate.a = a
	if transparent != _transparent:
		_transparent = transparent
		top_changed.emit(transparent)


## Only characters and animals count (CharacterBody2D or RigidBody2D); the collision of buildings and fences does not.
func _counts(body: Node) -> bool:
	if not (body is CharacterBody2D or body is RigidBody2D):
		return false
	return fade_with == &"" or body.is_in_group(fade_with)


func _body_changed() -> void:
	var area := get_node_or_null("AreaTop") as Area2D
	if area == null:
		return
	var behind := false
	for body in area.get_overlapping_bodies():
		if _counts(body):
			behind = true
	set_top_transparent(behind and fade_top and show_top)


func _on_door(body: Node2D, entered: bool) -> void:
	if not _counts(body):
		return
	if entered:
		door_entered.emit(body)
	else:
		door_exited.emit(body)


func _update() -> void:
	var base := get_node_or_null("Base") as AnimatedSprite2D
	var top := get_node_or_null("Top") as Sprite2D
	if base == null or top == null or base.sprite_frames == null:
		return
	var frame_size: Vector2 = SIZES[type]
	var anim := StringName(TYPES[type])
	if type == Type.WELL and turn_crank:
		anim = &"well_spinning"
	elif door_open and HAS_DOOR_OPEN[type]:
		anim = StringName(TYPES[type] + "_door_open")
	base.animation = anim
	base.position = BASE_FEET[type]
	base.offset = Vector2(-frame_size.x / 2.0, 32.0 - frame_size.y - BASE_FEET[type].y)
	if anim == &"well_spinning":
		base.play()
	else:
		base.stop()
		base.frame = 0
	top.texture = tops()[type]
	top.position = FOOT
	top.offset = Vector2(-frame_size.x / 2.0, 32.0 - frame_size.y - FOOT.y)
	top.visible = show_top
	top.modulate.a = 1.0
	_transparent = false
	var blades := get_node_or_null("Blades") as Node2D
	if blades:
		var windmill := type == Type.WINDMILL
		blades.visible = windmill and show_top
		blades.position = FOOT
		blades.modulate.a = 1.0
		var rotor := blades.get_node_or_null("Rotor") as AnimatedSprite2D
		if rotor:
			rotor.position = BLADES_AXLE
			if windmill and turn_blades and blades_mode == BladesMode.FRAMES:
				rotor.rotation = 0.0
				rotor.play(&"spinning")
			else:
				rotor.stop()
				rotor.animation = &"spinning"
				rotor.frame = 0
				if blades_mode == BladesMode.FRAMES or not windmill:
					rotor.rotation = 0.0
		set_process(windmill and turn_blades and blades_mode == BladesMode.CODE and not Engine.is_editor_hint())
	var body := get_node_or_null("Collision") as StaticBody2D
	if body:
		var rects: Array = COLLISIONS[type]
		while body.get_child_count() < rects.size():
			var extra := CollisionShape2D.new()
			extra.name = "Shape%d" % (body.get_child_count() + 1)
			body.add_child(extra)
		for i in body.get_child_count():
			var shape := body.get_child(i) as CollisionShape2D
			shape.disabled = i >= rects.size()
			if i < rects.size():
				var r: Rect2 = rects[i]
				var rect := RectangleShape2D.new()
				rect.size = r.size
				shape.shape = rect
				shape.position = r.position + r.size / 2.0
	var area_shape := get_node_or_null("AreaTop/Shape") as CollisionShape2D
	if area_shape:
		var a: Rect2 = TOP_AREAS[type]
		var ra := RectangleShape2D.new()
		ra.size = a.size
		area_shape.shape = ra
		area_shape.position = a.position + a.size / 2.0
		area_shape.disabled = not fade_top
	var door_shape := get_node_or_null("Door/Shape") as CollisionShape2D
	if door_shape:
		var d: Rect2 = DOORS[type]
		var rd := RectangleShape2D.new()
		rd.size = d.size if d.has_area() else Vector2(1, 1)
		door_shape.shape = rd
		door_shape.position = d.position + d.size / 2.0
		door_shape.disabled = not d.has_area()
