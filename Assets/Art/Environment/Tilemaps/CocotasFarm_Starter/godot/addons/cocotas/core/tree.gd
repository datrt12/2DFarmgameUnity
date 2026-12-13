@tool
class_name CocotasTree
extends Node2D
## A tree of the trees and orchards pack (Cocotas Farm by Cocotas Lab).
##
## Put the tree at the center of the trunk cell (TileMapLayer.map_to_local). The foot of the trunk is 18 px below the
## center, 14 px above the bottom edge of the cell, and the trunk, the canopy and the sign stand on it (FOOT). This
## node has y_sort_enabled on; turn it on in the parent node too: that way the tree is sorted by its foot, and whatever
## is lower on the screen goes in front. The collision is only the foot of the trunk; the canopy goes past the cell
## upwards and sideways and turns semi-transparent when a character (CharacterBody2D or RigidBody2D) walks behind it.

const _Assets := preload("assets.gd")

## Emitted when the stage changes (by the functions or by the property).
signal stage_changed(new_stage: int)
## Emitted by harvest(), with the type of the tree.
signal harvested(tree_type: int)

enum Type { ORANGE_TREE, LEMON_TREE, APPLE_TREE, PEACH_TREE, OAK, PINE, WILLOW }
enum Stage { SAPLING, YOUNG, ADULT, BLOOMING, FRUITING, STUMP }

## Names used in the animations of the SpriteFrames (canopies.tres and trunks.tres).
const TYPES: Array[String] = ["orange_tree", "lemon_tree", "apple_tree", "peach_tree", "oak", "pine", "willow"]
const STAGES: Array[String] = ["sapling", "young", "adult", "blooming", "fruiting", "stump"]
## The fruit of each fruit tree (the drawing on the sign).
const FRUITS: Array[String] = ["orange", "lemon", "apple", "peach"]
## The stump left after chopping, by type (the willow uses the oak one).
const STUMPS: Array[String] = ["stump_fruit_tree", "stump_fruit_tree", "stump_fruit_tree", "stump_fruit_tree", "stump_oak", "stump_pine", "stump_oak"]
## The foot of the trunk, from the center of the cell: the trunk and the canopy stand on it, and the y-sort sorts by it.
const FOOT := Vector2(0, 18)
## Where the foot of the sign is, from the center of the cell: 36 px to the right of the tree's foot, on the same baseline.
const SIGN_POSITION := Vector2(36, 18)
## Collision of the trunk: a rectangle centered on the foot.
const COLLISION_SAPLING := Vector2(12, 8)
const COLLISION_FRUIT_TREE := Vector2(28, 14)
const COLLISION_LARGE := Vector2(44, 18)
## Area of the canopy (x, y, width, height) in this node's space, by drawing.
const CANOPY_AREAS := {
	"fruit_tree_sapling": Rect2(-16, -36, 32, 36),
	"fruit_tree_young": Rect2(-37, -72, 74, 63),
	"fruit_tree_adult": Rect2(-58, -93, 116, 89),
	"orange_tree_blooming": Rect2(-58, -93, 116, 89),
	"orange_tree_fruiting": Rect2(-58, -93, 116, 89),
	"lemon_tree_blooming": Rect2(-58, -93, 116, 89),
	"lemon_tree_fruiting": Rect2(-58, -93, 116, 89),
	"apple_tree_blooming": Rect2(-58, -93, 116, 89),
	"apple_tree_fruiting": Rect2(-58, -93, 116, 89),
	"peach_tree_blooming": Rect2(-58, -93, 116, 89),
	"peach_tree_fruiting": Rect2(-58, -93, 116, 89),
	"oak": Rect2(-121, -222, 241, 165),
	"pine": Rect2(-82, -221, 164, 212),
	"willow": Rect2(-119, -218, 238, 199)
}

## The sign textures, one per fruit (filled on first use by signs()).
static var _signs: Array[Texture2D] = []

## The type of tree. The first 4 are fruit trees; the large ones only have the ADULT and STUMP stages.
@export var type: Type = Type.ORANGE_TREE:
	set(value):
		type = value
		if not is_fruit_tree() and stage != Stage.ADULT and stage != Stage.STUMP:
			stage = Stage.ADULT
		_update()

## The stage. FRUITING is the "ready to harvest" sign; after the harvest, the tree goes back to ADULT.
@export var stage: Stage = Stage.ADULT:
	set(value):
		if not is_fruit_tree() and value != Stage.ADULT and value != Stage.STUMP:
			value = Stage.ADULT
		var changed := value != stage
		stage = value
		_update()
		if changed:
			stage_changed.emit(stage)

## Shows the fruit sign at the foot of the fruit trees.
@export var show_sign := true:
	set(value):
		show_sign = value
		_update()

## Wind sway on the canopy of the adults and the large trees.
@export var sway := true:
	set(value):
		sway = value
		_update()

## Makes the canopy semi-transparent when a character walks behind it.
@export var fade_canopy := true:
	set(value):
		fade_canopy = value
		_update()

## Canopy transparency with the character behind (1 = opaque).
@export_range(0.0, 1.0, 0.05) var canopy_alpha_behind := 0.45


## The sign textures, one per fruit tree, in the order of Type (null where no installed pack has the file).
static func signs() -> Array[Texture2D]:
	if _signs.is_empty():
		for fruit_name in FRUITS:
			var path := "pieces/sign_%s.tres" % fruit_name
			var tex := _Assets.find(CocotasTree, path) as Texture2D
			if tex == null:
				push_warning("CocotasTree: %s not found in any installed pack" % path)
			_signs.append(tex)
	return _signs


func _ready() -> void:
	if not Engine.is_editor_hint():
		var area := get_node_or_null("AreaCanopy") as Area2D
		if area:
			area.body_entered.connect(_on_body_changed.unbind(1))
			area.body_exited.connect(_on_body_changed.unbind(1))
	_update()


## True for the 4 fruit trees (orange, lemon, apple and peach tree).
func is_fruit_tree() -> bool:
	return type <= Type.PEACH_TREE


## Name of the fruit ("orange", "lemon", "apple" or "peach"); empty for the large trees.
func fruit() -> String:
	return FRUITS[type] if is_fruit_tree() else ""


## Name of the canopy animation in canopies.tres (empty for the stump).
func canopy_name() -> String:
	if stage == Stage.STUMP:
		return ""
	if not is_fruit_tree():
		return TYPES[type]
	if stage <= Stage.ADULT:
		return "fruit_tree_%s" % STAGES[stage]
	return "%s_%s" % [TYPES[type], STAGES[stage]]


## Name of the trunk (or stump) animation in trunks.tres.
func trunk_name() -> String:
	if stage == Stage.STUMP:
		return STUMPS[type]
	if not is_fruit_tree():
		return TYPES[type]
	return "fruit_tree_%s" % STAGES[mini(stage, Stage.ADULT)]


## Sapling, young, adult: moves up one stage and stops at adult (fruit trees only).
func grow() -> void:
	if is_fruit_tree() and stage < Stage.ADULT:
		stage = (stage + 1) as Stage


## The adult blooms (spring).
func bloom() -> void:
	if is_fruit_tree() and stage == Stage.ADULT:
		stage = Stage.BLOOMING


## The blooming (or adult) tree bears fruit, ready to harvest.
func bear_fruit() -> void:
	if is_fruit_tree() and (stage == Stage.ADULT or stage == Stage.BLOOMING):
		stage = Stage.FRUITING


## True only when fruiting.
func can_harvest() -> bool:
	return stage == Stage.FRUITING


## Picks the fruit: the fruiting tree goes back to the adult without fruit and emits harvested. Returns false if there was
## nothing to harvest.
func harvest() -> bool:
	if not can_harvest():
		return false
	stage = Stage.ADULT
	harvested.emit(type)
	return true


## Chops the tree down: the stump of that type is left (the collision stays at the foot).
func chop() -> void:
	stage = Stage.STUMP


## Makes the canopy semi-transparent (true) or opaque (false).
func canopy_transparent(on: bool) -> void:
	var canopy := get_node_or_null("Canopy") as CanvasItem
	if canopy:
		canopy.modulate.a = canopy_alpha_behind if on else 1.0


func _on_body_changed() -> void:
	var area := get_node_or_null("AreaCanopy") as Area2D
	if area == null:
		return
	var behind := false
	for body in area.get_overlapping_bodies():
		if not (body is StaticBody2D):
			behind = true
	canopy_transparent(behind and fade_canopy)


func _offset(frame_size: Vector2) -> Vector2:
	# the sprite stands on the foot; the frame, centered on it, ends 14 px lower (on the bottom edge of the cell)
	var foot_x := frame_size.x / 2.0
	return Vector2(-foot_x, 14.0 - frame_size.y)


func _update() -> void:
	var trunk := get_node_or_null("Trunk") as AnimatedSprite2D
	var canopy := get_node_or_null("Canopy") as AnimatedSprite2D
	if trunk == null or canopy == null or trunk.sprite_frames == null or canopy.sprite_frames == null:
		return
	var tn := StringName(trunk_name())
	if trunk.sprite_frames.has_animation(tn):
		trunk.animation = tn
		trunk.position = FOOT
		trunk.offset = _offset(trunk.sprite_frames.get_frame_texture(tn, 0).get_size())
	var cn := canopy_name()
	canopy.visible = cn != ""
	if cn != "" and canopy.sprite_frames.has_animation(StringName(cn)):
		canopy.animation = StringName(cn)
		canopy.position = FOOT
		canopy.offset = _offset(canopy.sprite_frames.get_frame_texture(StringName(cn), 0).get_size())
		if sway and canopy.sprite_frames.get_frame_count(StringName(cn)) > 1:
			canopy.play()
			# each tree starts at a different point of the sway (by its position), so the orchard does not sway in step
			var phase := fposmod(position.x / 211.0 + position.y / 89.0, 1.0) * 4.0
			canopy.frame = int(phase)
			canopy.frame_progress = phase - int(phase)
		else:
			canopy.stop()
			canopy.frame = 0
	canopy.modulate.a = 1.0
	var sign_sprite := get_node_or_null("Sign") as Sprite2D
	if sign_sprite:
		sign_sprite.visible = show_sign and is_fruit_tree() and stage != Stage.STUMP
		sign_sprite.texture = signs()[type] if is_fruit_tree() else null
		sign_sprite.position = SIGN_POSITION
	var shape := get_node_or_null("Collision/Shape") as CollisionShape2D
	if shape:
		var r := RectangleShape2D.new()
		if is_fruit_tree():
			r.size = COLLISION_SAPLING if stage == Stage.SAPLING else COLLISION_FRUIT_TREE
		else:
			r.size = COLLISION_LARGE
		shape.shape = r
		shape.position = FOOT
	var area_shape := get_node_or_null("AreaCanopy/Shape") as CollisionShape2D
	if area_shape:
		var has_area := cn != "" and CANOPY_AREAS.has(cn) and stage != Stage.SAPLING
		area_shape.disabled = not (has_area and fade_canopy)
		if has_area:
			var a: Rect2 = CANOPY_AREAS[cn]
			var ra := RectangleShape2D.new()
			ra.size = a.size
			area_shape.shape = ra
			area_shape.position = a.position + a.size / 2.0
