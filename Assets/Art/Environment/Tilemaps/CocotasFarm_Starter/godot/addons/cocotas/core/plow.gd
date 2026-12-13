@tool
class_name CocotasPlow
extends Node2D
## The horse-drawn plow from Cocotas Farm by Cocotas Lab: a prop pulled by an animal, facing west or east.
##
## Put the node at the center of the footprint (2 cells wide): the foot is 18 px below, and the sprite sits on it. The
## horse from the Animals pack goes in front, with its foot 100 px ahead of the plow's foot, on the same line
## (horse_position()). The collision is the footprint on the ground (96 × 14, centered on the foot).

enum Direction { WEST, EAST }

const _Assets := preload("assets.gd")

## Where the 2 drawings are inside a pack, in the order of textures().
const _PATHS: Array[String] = ["pieces/plow_horse_west.tres", "pieces/plow_horse_east.tres"]
const FOOT := Vector2(0, 18)
## Where the horse's foot goes relative to the plow's foot, by direction.
const HITCHES: Array[Vector2] = [Vector2(-100, 0), Vector2(100, 0)]

## Where the plow is heading (the horse pulls this way).
@export var direction: Direction = Direction.WEST:
	set(value):
		direction = value
		_update()

static var _textures: Array[Texture2D] = []


func _ready() -> void:
	_update()


## The 2 drawings: [west, east]. An entry is null when no installed pack has it.
static func textures() -> Array[Texture2D]:
	if _textures.is_empty():
		for path in _PATHS:
			var tex := _Assets.find(CocotasPlow, path) as Texture2D
			if tex == null:
				push_warning("CocotasPlow: %s was not found in any installed pack." % path)
			_textures.append(tex)
		_textures.make_read_only()
	return _textures


## Where to put the horse's foot (its node), in the parent node's space: in front of the plow, on the foot's line.
func horse_position() -> Vector2:
	return position + FOOT + HITCHES[direction]


func _update() -> void:
	var spr := get_node_or_null("Sprite") as Sprite2D
	if spr:
		spr.texture = textures()[direction]
