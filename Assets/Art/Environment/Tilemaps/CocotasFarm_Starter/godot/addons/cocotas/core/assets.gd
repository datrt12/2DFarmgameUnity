@tool
extends RefCounted
## Finds the art of the installed Cocotas packs (Cocotas Farm by Cocotas Lab).
##
## Every pack installs its art in addons/cocotas/farm/<pack>/, next to this core/ folder, and every pack ships
## the same core/ scripts. So the core scripts never preload pack art: they ask for a file by its path inside a pack
## (for example "icons/hoe.tres"), and this helper looks for it in every installed pack. The full packs are searched
## first and the free Starter last, so a full pack wins when both are installed.
##
## Usage from a core script (the class is the anchor that tells where core/ is):
##     const _Assets := preload("assets.gd")
##     var icon: Texture2D = _Assets.find(CocotasTools, "icons/hoe.tres")

const STARTER := "starter"

static var _cache := {}
static var _dirs := PackedStringArray()


## The resource at `relative_path` inside any installed pack, or null when no installed pack has it.
## `anchor` is any class of core/ (CocotasCrop, CocotasTools...): the packs are searched in ../farm/ from it.
static func find(anchor: Script, relative_path: String) -> Resource:
	if _cache.has(relative_path):
		return _cache[relative_path]
	for dir in pack_dirs(anchor):
		var path := dir.path_join(relative_path)
		if ResourceLoader.exists(path):
			var res := load(path)
			_cache[relative_path] = res
			return res
	return null


## True when some installed pack has the file.
static func has(anchor: Script, relative_path: String) -> bool:
	return find(anchor, relative_path) != null


## The folders of the installed packs (.../addons/cocotas/farm/<pack>), the full packs first and the Starter last.
static func pack_dirs(anchor: Script) -> PackedStringArray:
	if not _dirs.is_empty() and not Engine.is_editor_hint():
		return _dirs
	var farm := anchor.resource_path.get_base_dir().get_base_dir().path_join("farm")
	var full := PackedStringArray()
	var starter := PackedStringArray()
	for sub in DirAccess.get_directories_at(farm):
		if sub == STARTER:
			starter.append(farm.path_join(sub))
		else:
			full.append(farm.path_join(sub))
	full.sort()
	full.append_array(starter)
	_dirs = full
	return _dirs


## Forgets what was found (for example after installing a pack while the editor is open).
static func clear_cache() -> void:
	_cache.clear()
	_dirs = PackedStringArray()
