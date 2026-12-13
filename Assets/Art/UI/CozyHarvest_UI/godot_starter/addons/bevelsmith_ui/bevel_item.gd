@tool
class_name BevelItem
extends Resource
## An inventory item. Anywhere BevelUI takes an item, a Dictionary with the same keys works too.

@export var id: StringName = &""
@export var name: String = ""
@export_multiline var description: String = ""
@export var icon: Texture2D
@export var max_stack: int = 99
