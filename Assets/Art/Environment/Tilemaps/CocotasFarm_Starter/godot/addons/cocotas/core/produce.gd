class_name CocotasProduce
extends RefCounted
## The produce and crates of Cocotas Farm by Cocotas Lab.
##
## Each product is a ready AtlasTexture in produce/<name>.tres (a 64 × 64 inventory icon), and each crate is in
## crates/<name>.tres (a 64 × 64 world prop, with the foot at (32, 50)). This script only gathers the shortcuts: the
## icon and the crate by product name, the name to show the player and the group (crops, fruits or animals).
## The art comes from the installed pack (addons/cocotas/farm/<pack>/); without it, the shortcuts return null.

const _Assets := preload("assets.gd")

## The products, in atlas order.
const LIST: Array[String] = ["carrot", "onion", "potato", "lettuce", "kale", "tomato", "strawberry", "corn", "pumpkin", "watermelon", "wheat", "orange", "lemon", "apple", "peach", "egg", "milk", "beef", "pork", "bacon", "chicken_meat", "wool", "cheese", "flour", "bread"]

## The name of each product to show the player.
const NAMES := {
	"carrot": "Carrot",
	"onion": "Onion",
	"potato": "Potato",
	"lettuce": "Lettuce",
	"kale": "Kale",
	"tomato": "Tomato",
	"strawberry": "Strawberry",
	"corn": "Corn cob",
	"pumpkin": "Pumpkin",
	"watermelon": "Watermelon",
	"wheat": "Wheat sheaf",
	"orange": "Orange",
	"lemon": "Lemon",
	"apple": "Apple",
	"peach": "Peach",
	"egg": "Egg",
	"milk": "Milk",
	"beef": "Beef",
	"pork": "Pork",
	"bacon": "Bacon",
	"chicken_meat": "Chicken",
	"wool": "Wool",
	"cheese": "Cheese",
	"flour": "Flour",
	"bread": "Bread",
}

## The group of each product: "crops", "fruits" or "animals".
const GROUPS := {
	"carrot": "crops",
	"onion": "crops",
	"potato": "crops",
	"lettuce": "crops",
	"kale": "crops",
	"tomato": "crops",
	"strawberry": "crops",
	"corn": "crops",
	"pumpkin": "crops",
	"watermelon": "crops",
	"wheat": "crops",
	"orange": "fruits",
	"lemon": "fruits",
	"apple": "fruits",
	"peach": "fruits",
	"egg": "animals",
	"milk": "animals",
	"beef": "animals",
	"pork": "animals",
	"bacon": "animals",
	"chicken_meat": "animals",
	"wool": "animals",
	"cheese": "animals",
	"flour": "crops",
	"bread": "crops",
}

## Where the 64 icon of a new product goes on the label: shrunk to LABEL_ICON_SIZE, with its top-left corner at
## LABEL_ICON_CORNER, in the crate frame.
const LABEL_ICON_SIZE := Vector2i(24, 24)
const LABEL_ICON_CORNER := Vector2i(20, 31)


## The icon of each product ("carrot" -> produce/carrot.tres), in atlas order.
static func icons() -> Dictionary:
	var out := {}
	for p in LIST:
		out[p] = icon(p)
	return out


## The crate of each product ("crate_carrot"), plus the empty one ("crate_empty").
static func crates() -> Dictionary:
	var out := {"crate_empty": crate("empty")}
	for p in LIST:
		out["crate_" + p] = crate(p)
	return out


## The full crate of each product ("crate_carrot_full"), with the heap of the product showing through the top.
static func full_crates() -> Dictionary:
	var out := {}
	for p in LIST:
		out["crate_%s_full" % p] = crate(p, true)
	return out


## The loose label (64 × 64, aligned with the crate), to build the crate of a new product.
static func label() -> Texture2D:
	return _find("pieces/crate_label.png")


## The icon of the product (for example "carrot" or "beef"), or null if the name does not exist.
static func icon(product: String) -> Texture2D:
	if not LIST.has(product):
		return null
	return _find("produce/%s.tres" % product)


## The crate of the product, with the icon on the label (with full, the full crate, with the heap of the product
## showing through the top); with "" or "empty", the empty crate. Returns null if the name does not exist.
static func crate(product: String, full := false) -> Texture2D:
	if product == "" or product == "empty":
		return _find("crates/crate_empty.tres")
	if not LIST.has(product):
		return null
	if full:
		return _find("crates/crate_%s_full.tres" % product)
	return _find("crates/crate_%s.tres" % product)


## The name of the product to show the player, or the file name itself if it does not exist.
static func name(product: String) -> String:
	return NAMES.get(product, product)


## The products of a group ("crops", "fruits" or "animals"), in atlas order.
static func by_group(group: String) -> Array[String]:
	var out: Array[String] = []
	for p in LIST:
		if GROUPS[p] == group:
			out.append(p)
	return out


## A texture of the installed pack, or null (with a warning) when no installed pack has it.
static func _find(path: String) -> Texture2D:
	var tex := _Assets.find(CocotasProduce, path) as Texture2D
	if tex == null:
		push_warning("CocotasProduce: %s not found; install the Produce & Crates pack in addons/cocotas/farm/." % path)
	return tex
