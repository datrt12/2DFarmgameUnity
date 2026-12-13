class_name CocotasTools
extends RefCounted
## Tool icons (Cocotas Farm by Cocotas Lab).
##
## Each icon is a ready AtlasTexture in icons/<name>.tres (64 × 64), inside the installed Crops & Tools pack. Use it
## in a TextureRect, a Button, a Sprite2D or anywhere a Texture2D fits. This script only gathers the shortcuts: the
## icon by name, the watering can by level, the basket and the bucket empty or full, and the level by the amount of
## water. When no installed pack has an icon, its shortcut returns null.

const _Assets := preload("assets.gd")

## Watering can level, shown in the can's window.
enum Level { EMPTY, HALF, FULL }

## Name of each icon to show the player, by file name (the 14 icons).
const NAMES := {
	"hoe": "Hoe",
	"shovel": "Shovel",
	"pickaxe": "Pickaxe",
	"axe": "Axe",
	"sickle": "Sickle",
	"plow": "Hand plow",
	"pitchfork": "Pitchfork",
	"basket_empty": "Harvest basket (empty)",
	"watering_can_empty": "Watering can (empty)",
	"watering_can_half": "Watering can (half)",
	"watering_can_full": "Watering can (full)",
	"basket_full": "Harvest basket (full)",
	"bucket_empty": "Bucket (empty)",
	"bucket_full": "Bucket (full)",
}

static var _icons := {}
static var _warned := false


## The icons by file name (for example "hoe"), found in the installed packs on first use: all 14 with the Crops &
## Tools pack, only the hoe and the watering can with the free Starter.
static func icons() -> Dictionary:
	if _icons.is_empty():
		for name: String in NAMES:
			var tex := _Assets.find(CocotasTools, "icons/%s.tres" % name) as Texture2D
			if tex != null:
				_icons[name] = tex
		if _icons.is_empty() and not _warned:
			_warned = true
			push_warning("Tool icons not found: install the Cocotas Farm Crops & Tools pack in addons/cocotas/farm/")
	return _icons


## The icon by name (for example "hoe" or "watering_can_half"), or null if the name does not exist.
static func icon(name: String) -> Texture2D:
	return icons().get(name)


## The watering can icon at the given level.
static func watering_can(level: Level) -> Texture2D:
	return icons().get(["watering_can_empty", "watering_can_half", "watering_can_full"][level])


## The basket icon, empty or full.
static func basket(full: bool) -> Texture2D:
	return icons().get("basket_full" if full else "basket_empty")


## The water bucket icon, empty or full.
static func bucket(full: bool) -> Texture2D:
	return icons().get("bucket_full" if full else "bucket_empty")


## The level the watering can shows for an amount of water: EMPTY at 0, FULL at the whole capacity and HALF for
## any amount in between.
static func water_level(water: int, capacity: int) -> Level:
	if water <= 0:
		return Level.EMPTY
	if water >= capacity:
		return Level.FULL
	return Level.HALF
