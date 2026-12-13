@tool
class_name CocotasCrate
extends Node2D
## A wooden crate of Cocotas Farm by Cocotas Lab.
##
## Put the crate at the center of the cell (TileMapLayer.map_to_local). The foot sits 18 px below the center, 14 px
## above the bottom edge of the cell, at the middle of the crate's floor, and the sprites sit on it (FOOT). This node
## has y_sort_enabled on; turn it on in the parent node too: then the crate is sorted by its foot, and whatever is
## lower on the screen is drawn in front. The collision is the crate's footprint on the ground (COLLISION, centered on
## the foot).
##
## Pick the product in the Inspector and turn on full for the crate with the heap of the product showing through the
## top. For a product that is not in the pack, leave the product on "empty" and put its 64 × 64 icon in custom_icon:
## the crate shows the label with the icon shrunk.

const Produce := preload("produce.gd")
## The foot, from the center of the cell: the sprites sit on it, and the y-sort sorts by it.
const FOOT := Vector2(0, 18)
## The 64 × 64 frame, from the foot (the foot is at (32, 50) in the frame).
const OFFSET := Vector2(-32, -50)
## The collision: the crate's footprint on the ground, centered on the foot.
const COLLISION := Vector2(50, 14)

## The product in the crate ("empty" shows the crate without a label).
@export_enum("empty", "carrot", "onion", "potato", "lettuce", "kale", "tomato", "strawberry", "corn", "pumpkin", "watermelon", "wheat", "orange", "lemon", "apple", "peach", "egg", "milk", "beef", "pork", "bacon", "chicken_meat", "wool", "cheese", "flour", "bread") var product: String = "empty":
	set(value):
		product = value
		_update()

## Shows the full crate, with the heap of the product showing through the top (not for the empty crate nor for the
## custom icon).
@export var full := false:
	set(value):
		full = value
		_update()

## The 64 × 64 icon of a product that is not in the pack: with the product on "empty", it goes shrunk on the label.
@export var custom_icon: Texture2D:
	set(value):
		custom_icon = value
		_shrunk_icon = null
		_update()

var _shrunk_icon: Texture2D


func _ready() -> void:
	_update()


## The texture of the crate being shown (the product's ready crate, full or not, or the empty one).
func texture() -> Texture2D:
	var t := Produce.crate(product, full)
	return t if t else Produce.crate("empty")


## True when the crate shows the label with the custom_icon.
func shows_custom_icon() -> bool:
	return custom_icon != null and (product == "empty" or product == "")


func _update() -> void:
	var crate := get_node_or_null("Crate") as Sprite2D
	var label := get_node_or_null("Label") as Sprite2D
	var icon := get_node_or_null("Icon") as Sprite2D
	if crate == null or label == null or icon == null:
		return
	crate.texture = texture()
	crate.position = FOOT
	crate.offset = OFFSET
	var custom := shows_custom_icon()
	label.visible = custom
	icon.visible = custom
	label.position = FOOT
	label.offset = OFFSET
	icon.position = FOOT
	icon.offset = OFFSET + Vector2(Produce.LABEL_ICON_CORNER)
	if custom:
		icon.texture = _shrink(custom_icon)
	var shape := get_node_or_null("Collision/Shape") as CollisionShape2D
	if shape:
		var r := RectangleShape2D.new()
		r.size = COLLISION
		shape.shape = r
		shape.position = FOOT


## The 64 icon shrunk for the label (24 px), with the Lanczos filter, only once.
func _shrink(t: Texture2D) -> Texture2D:
	if _shrunk_icon:
		return _shrunk_icon
	var img := t.get_image()
	if img == null:
		return t
	img = img.duplicate()
	if img.is_compressed():
		img.decompress()
	img.convert(Image.FORMAT_RGBA8)
	img.resize(Produce.LABEL_ICON_SIZE.x, Produce.LABEL_ICON_SIZE.y, Image.INTERPOLATE_LANCZOS)
	_shrunk_icon = ImageTexture.create_from_image(img)
	return _shrunk_icon
