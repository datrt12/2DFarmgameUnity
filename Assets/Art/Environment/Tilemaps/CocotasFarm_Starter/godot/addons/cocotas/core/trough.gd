@tool
class_name CocotasTrough
extends Node2D
## A trough from Cocotas Farm by Cocotas Lab: for water or feed, empty or full.
##
## Put the node at the center of the footprint (2 cells wide): the foot is 18 px below, and the sprite sits on it, so the
## y-sort orders by the foot. The collision is the trough's body (104 × 18, centered on the foot); in a grid game, block
## the 2 cells.

## Emitted when the trough fills up (true) or empties (false).
signal level_changed(full: bool)

enum Type { WATER, FEED }

const _Assets := preload("assets.gd")

## Where the 4 drawings are inside a pack, in the order of textures().
const _PATHS: Array[String] = ["pieces/trough_water_empty.tres", "pieces/trough_water_full.tres", "pieces/trough_feed_empty.tres", "pieces/trough_feed_full.tres"]
const FOOT := Vector2(0, 18)

## Water or feed trough.
@export var type: Type = Type.WATER:
	set(value):
		type = value
		_update()

## Full (water or feed showing) or empty.
@export var full := true:
	set(value):
		var changed := value != full
		full = value
		_update()
		if changed:
			level_changed.emit(full)

static var _textures: Array[Texture2D] = []


func _ready() -> void:
	_update()


## The 4 drawings: [water empty, water full, feed empty, feed full]. An entry is null when no installed pack has it.
static func textures() -> Array[Texture2D]:
	if _textures.is_empty():
		for path in _PATHS:
			var tex := _Assets.find(CocotasTrough, path) as Texture2D
			if tex == null:
				push_warning("CocotasTrough: %s was not found in any installed pack." % path)
			_textures.append(tex)
		_textures.make_read_only()
	return _textures


## Fills the trough.
func fill() -> void:
	full = true


## Empties the trough (the animal ate or drank it all).
func empty() -> void:
	full = false


## The texture on display.
func texture() -> Texture2D:
	return textures()[type * 2 + (1 if full else 0)]


func _update() -> void:
	var spr := get_node_or_null("Sprite") as Sprite2D
	if spr:
		spr.texture = texture()
