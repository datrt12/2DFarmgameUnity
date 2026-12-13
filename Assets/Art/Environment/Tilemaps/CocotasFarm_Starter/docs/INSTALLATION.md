# Cocotas Farm — Starter: installation guide

The Starter is the free taste of Cocotas Farm: everything a tiny farming game needs, and a playable Godot demo that
uses all of it. The Godot package needs **Godot 4.3 or newer** and was **tested on Godot 4.7.2**.

## 1. What's in the pack

- **Ground:** 4 grass fills and the dry and wet tilled soil autotiles (16 corner tiles each), with a small ready
  TileSet.
- **Crops:** carrot and tomato in 4 stages: sprout, growing, ripe (with a 2-frame sway) and wilted.
- **Tools:** the hoe and the watering can (empty, half and full).
- **The Farmer:** idle and walking, in 4 directions.
- **UI for the planting loop:** hotbar (background, slot and selected slot), wooden 9-slice panel, text button
  (normal, hover and pressed), coins (icon and sign), dry and watered soil signs, grid marker, and the Fredoka font
  (SIL Open Font License).
- **Produce icons:** carrot and tomato.

| Folder | What it is for |
|---|---|
| `godot/addons/cocotas/` | **For Godot:** `farm/starter/` has the art, the TileSet, the SpriteFrames, the scenes and the demo; `core/` has the scripts shared by every Cocotas pack. |
| `atlas/` | Sprite sheets for other engines (section 4). |
| `png/` | Every piece as a loose 32-bit RGBA PNG. |
| `svg/` | The vector sources, with named layers: scale to any size, edit the colors. |
| `fonts/` | Fredoka (variable) and its license, `OFL.txt`. |
| `palette/` | The series palette: `palette.gpl` (GIMP, Krita, Aseprite) and `palette.hex`. |
| `preview/` | The store images. |

## 2. Godot 4: install and play the demo

1. Copy the folder `godot/addons/cocotas/` into your project, so it becomes `res://addons/cocotas/`. If you already
   have another Cocotas pack, let the copy merge and overwrite: `core/` is the same in every pack.
2. Open `res://addons/cocotas/farm/starter/demo.tscn` and press F6.

**How the demo plays.** Walk with WASD or the arrow keys, or click a cell: the Farmer walks next to it and works it.

| Do | How |
|---|---|
| Make a bed | Hoe (key 1) selected, click the grass |
| Plant | Click an empty bed and pick the carrot or the tomato in the panel (it shows the growing time and the price) |
| Water | Watering can (key 2) selected, click a dry bed. A crop only grows on wet soil |
| Harvest | Click a ripe crop: the coins go up and the bed is dry and empty again |

Space or E works the cell in front of the Farmer, and Esc closes the seed panel. The Farmer of the Starter only stands
and walks, so he works without an action animation. The whole demo is one readable script, `farm/starter/demo.gd`:
take what you need.

## 3. Using the pieces in your game

### 3.1 The ground TileSet
`farm/starter/cocotas_starter_ground.tres` has 3 sources and 1 terrain set (*Match Corners*):

| Source id | Source | Terrain |
|---|---|---|
| 0 | `grass` (the 4 grass fills) | 0 grass |
| 2 | `tilled_dry` (16 corner tiles) | 1 tilled_dry |
| 3 | `tilled_wet` (16 corner tiles) | 2 tilled_wet |

Add a **TileMapLayer**, load the TileSet, paint the grass with the normal brush (select the 4 grass tiles and turn on
**Place Random Tile**), then paint tilled soil with the terrain brush, at least 2 cells wide. Watering is swapping the
source and keeping the atlas position:

```gdscript
const DRY := 2
const WET := 3

func water(ground: TileMapLayer, cell: Vector2i) -> void:
    if ground.get_cell_source_id(cell) == DRY:
        ground.set_cell(cell, WET, ground.get_cell_atlas_coords(cell))
```

### 3.2 A bed that fills its cell exactly (what the demo does)
The terrain brush puts the soil half a tile inside the painted area. For beds that fill one game cell exactly, the demo
uses a **dual grid**: it keeps the soil of each cell in the script, and the `Ground` layer, moved by (-32, -32), draws
one tile per cell corner. The tile at (x, y) looks at the 4 cells around that corner, (x - 1, y - 1), (x, y - 1),
(x - 1, y) and (x, y), writes 1 for tilled and 0 for grass, and uses the tile with those 4 digits (all 0: a grass
fill). The 4 digits sit in the atlases like this:

| row \ column | 0 | 1 | 2 | 3 |
|---|---|---|---|---|
| 0 | `0000` | `0100` | `1001` | `0010` |
| 1 | `0001` | `0011` | `0111` | `1010` |
| 2 | `0110` | `1101` | `1111` | `1011` |
| 3 | `1000` | `0101` | `1110` | `1100` |

Each cell is then made of 4 quarters of 4 corner tiles, so watering a single cell swaps only its 4 quarters for the same
quarters of `tilled_wet.png`, on a second layer with 32 px tiles (`WetSoil`). See `_paint_corner()` and `_paint_wet()`
in `demo.gd`.

### 3.3 Crops
Instance `farm/starter/crop.tscn` (class `CocotasCrop`) at the center of a ground cell
(`TileMapLayer.map_to_local`). The plant stands on its foot, 18 px below the center of the cell, and the node has
`y_sort_enabled` on: turn it on in the parent too.

```gdscript
var crop := preload("res://addons/cocotas/farm/starter/crop.tscn").instantiate() as CocotasCrop
crop.crop = CocotasCrop.Crop.TOMATO      # the Starter has CARROT and TOMATO
crop.stage = CocotasCrop.Stage.SPROUT
crop.position = ground.map_to_local(cell)
add_child(crop)
crop.grow()                # sprout -> growing -> ripe
if crop.can_harvest():     # true only when ripe
    crop.queue_free()
crop.wilt()                # the wilted stage
```

The `stage_changed` signal fires on every change. The other 9 crops are in the Crops & Tools pack.

### 3.4 The Farmer
Instance `farm/starter/character.tscn` (class `CocotasCharacter`, a `CharacterBody2D`). The node sits at the foot;
put the characters in a `Node2D` with *Y Sort Enabled*.

```gdscript
farmer.go_to(target)       # walks there and emits arrived
farmer.walk(CocotasCharacter.Direction.EAST)   # plays the walk; your code moves the node
farmer.stop()              # idle
farmer.look_toward(point)  # turns to a point
```

`speed` sets the walking speed (the walk animation follows it). In the Starter he only stands and walks: the 15
action animations (till, water, harvest, chop...) and the tools in hand come with The Farmer pack, and then the same
scene plays them.

### 3.5 Icons
```gdscript
var hoe := CocotasTools.icon("hoe")
var can := CocotasTools.watering_can(CocotasTools.Level.HALF)   # EMPTY, HALF or FULL
var tomato := CocotasProduce.icon("tomato")                     # "carrot" or "tomato" in the Starter
```

They are 64 × 64 `AtlasTexture` resources (`farm/starter/icons/` and `farm/starter/produce/`): use them in a
`TextureRect`, a `Button` or a `Sprite2D`.

### 3.6 UI pieces
The PNGs are in `farm/starter/ui/`. Stretch the panels with a **NinePatchRect** (or a **StyleBoxTexture** in a Theme)
and these margins:

| Piece | Size | 9-slice margins (left, top, right, bottom) |
|---|---|---|
| `panel_wood` | 192 × 192 | 40, 40, 40, 44 |
| `hotbar_background` | 192 × 88 | 26, 26, 26, 28 |
| `button_text_normal`, `_hover`, `_pressed` | 160 × 64 | 24, 22, 24, 26 |
| `coins_sign` | 200 × 56 | 28, 0, 28, 0 (stretches only in width) |
| `hotbar_slot`, `hotbar_slot_selected`, `coins_icon`, `soil_dry`, `soil_watered`, `grid_marker` | 64 × 64 | not stretched |

The demo builds its Theme in `demo.tscn`: the Fredoka font at weight 600 (a `FontVariation` of
`fonts/Fredoka-VF.ttf`), the text buttons as `StyleBoxTexture`, and cream text with a dark outline.

## 4. Other engines

Use the loose PNGs in `png/` or these sheets in `atlas/` (no margin, no spacing):

| Sheet | Grid | What is where |
|---|---|---|
| `atlas/grass.png` | 4 × 1, 64 px | `grass_1` to `grass_4` |
| `atlas/tilled_dry.png`, `atlas/tilled_wet.png` | 4 × 4, 64 px | the 16 corner tiles (order in 3.2) |
| `atlas/crops_carrot_tomato.png` | 5 × 2, cells of 64 × 128 | row 0 carrot, row 1 tomato; columns: sprout, growing, ripe, wilted, ripe frame 2 (the plant stands on the bottom of the cell) |
| `atlas/tools_hoe_watering_can.png` | 4 × 1, 64 px | hoe, watering can empty, half, full |
| `atlas/produce_carrot_tomato.png` | 2 × 1, 64 px | carrot, tomato |
| `atlas/farmer_body_idle_walk.png` | 6 × 8, 128 px | rows 0 to 3: idle south, north, west, east (4 frames, 4 fps); rows 4 to 7: walk south, north, west, east (6 frames, 10 fps). The foot is at (64, 114) of each frame |

The tilled soil follows the same corner rule as in 3.2: in Tiled, add a **Corner Set** and mark the corners by the
4 digits of each name.

## 5. Using several packs together

- **Godot:** every Cocotas pack installs in `res://addons/cocotas/`. Its own files go in `farm/<pack>/` (this one in
  `farm/starter/`), so packs never overwrite each other's art. The `core/` folder has the same files in every pack:
  when a copy asks to overwrite them, say yes. A script class (`class_name`) is never declared twice.
- **The full packs win:** the core scripts look for art in every installed pack, the full ones first and the Starter
  last. With The Farmer pack installed, the Farmer of this demo gets all his animations; with Crops & Tools,
  `CocotasTools` finds all the tool icons, and the `crop.tscn` of that pack has all 11 crops (the Starter's
  `crop.tscn` keeps its carrot and tomato).
- **The Ground pack:** its TileSet uses the same source ids for the same tiles (0 grass, 2 dry tilled, 3 wet tilled),
  and its `fills.png` starts with these 4 grass fills. A layer painted with the Starter TileSet keeps its tiles if you
  switch it to `farm/ground/cocotas_ground.tres`.
- **Loose files:** file names are unique across the series. When the Starter and a full pack bring the same file, it is
  the same file, byte for byte, so extracting both into one folder is safe.
- **Demos:** the demo of each full pack uses only that pack and this Starter.

## 6. Godot Asset Store version

The Starter is also on the Godot Asset Store, as an addon with only `addons/cocotas/` (the same Godot files as here,
plus `README.txt`, `LICENSE.txt` and `CHANGELOG.txt` in `addons/cocotas/`). The SVG sources, the loose PNGs, the sheets
for other engines and these guides are in this itch.io version.
