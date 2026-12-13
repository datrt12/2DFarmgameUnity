Cozy Harvest - Unity setup (tested with Unity 6.3)

Quick start (about a minute, nothing to configure):

1. In Unity, open or create a project (the UI package and TextMeshPro that come with a new project are enough).
   Double-click "Bevelsmith - Cozy Harvest.unitypackage" (or Assets > Import Package > Custom Package) and press Import.
   Prefer folders? Copy the "Bevelsmith" folder from this ZIP into your project's Assets folder instead.
   Unity imports the PNGs as pixel-perfect sprites with their 9-slice borders set, then builds the prefabs,
   a pixel font for TextMeshPro and a sample scene by itself (this happens once per kit).

2. Open Assets/Bevelsmith/Cozy Harvest/Cozy Harvest Sample.unity and press Play: every control of the kit on one screen.
   Buttons, sliders, toggles, tabs, the dropdown and the text field all work.

3. Drag prefabs from Assets/Bevelsmith/Cozy Harvest/Prefabs into the Canvas of your own scene: Window, Panel, Button,
   Slider, Toggle, Checkbox, Radio Group, Tabs, Progress Bar, Scrollbar, Scroll View, Input Field, Dropdown,
   Tooltip, Inventory Slot, Dialogue Box. Add the Bevelsmith Pixel Scaler component to your Canvas to keep pixels
   square (it picks a whole-number scale for the window size).

Good to know:
- Your own edits are safe: the prefabs are only built when the kit has no Prefabs folder yet. To rebuild them on
  purpose use Tools > Bevelsmith > Build prefabs and sample scene (this overwrites the generated prefabs).
- If sprites look blurry or have no borders, run Tools > Bevelsmith > Reimport UI kits.
- Without the Unity UI or TextMeshPro packages only the sprites import (a message in the Console says so). Add the packages, then use the Build prefabs and sample scene menu item.
- The project's Active Input Handling can be the new Input System or the old Input Manager: the sample scene's
  EventSystem is made for the one the project uses. Only Unity 6.3 was tested.

Using the sprites by hand (uGUI / Canvas):
   - Panel: add UI > Image, Source Image = panel, Image Type = Tiled (the texture repeats instead of stretching).
   - Button: Image = button_normal (Image Type = Tiled), Transition = Sprite Swap:
     Highlighted = button_hover, Pressed = button_pressed, Selected = button_hover, Disabled = button_disabled.
   - Toggle: Background = checkbox_off, Checkmark = checkbox_on (or radio_off / radio_on).
   - Slider: Background = inset, Fill = bar_fill, Handle = slider_grabber_normal
     (Transition = Sprite Swap, Highlighted = slider_grabber_hover).
   - Scrollbar: Background = inset, Handle = scroll_thumb_normal (Sprite Swap: scroll_thumb_hover / _pressed).
   - Tabs: tab_selected, tab_unselected, tab_hover, tab_disabled. Tooltips: tooltip. Inventory: slot.
   Use Image Type = Tiled for these pieces so textures and ornaments repeat cleanly:
     panel, button_normal, button_hover, button_pressed, button_disabled, scroll_thumb_normal, scroll_thumb_hover, scroll_thumb_pressed
   All other resizable pieces: Image Type = Sliced.

Pixel size: this kit was exported at 1x. To draw borders bigger without re-exporting, lower the Image's
"Pixels Per Unit Multiplier" (0.5 = twice as big, 0.25 = four times). Keep the Canvas at whole-number scales so
pixels stay square.

Text: the kit's pixel font is imported as a TextMeshPro font asset (Assets/Bevelsmith/Cozy Harvest/Font). Pixel fonts
are only crisp at whole multiples of their size: keep the Font Size of the prefabs, or multiply it by 2, 3...

Mouse cursor: the sample scene's Canvas has a Bevelsmith Cursor component. It shows cursor_normal, cursor_hover
over clickable controls and cursor_pressed while one is held down, drawn sharp at the UI's pixel scale. The prefabs'
controls carry a Bevelsmith Cursor Target; add one to your own buttons to give them the hover cursor too.
For your own Cursor.SetCursor calls, the click points are:
     cursor_normal.png: click point x=0, y=0
     cursor_hover.png: click point x=3, y=0
     cursor_pressed.png: click point x=3, y=0

9-slice margins in pixels (Unity reads these from bevelsmith_slices.json automatically):
  piece                     size   left  top  right  bottom  centre
  panel.png                 70x72  5     5    5      7       repeat
  button_normal.png         20x24  4     6    4      6       repeat
  button_hover.png          20x24  4     6    4      6       repeat
  button_pressed.png        20x24  4     6    4      6       repeat
  button_disabled.png       20x24  4     6    4      6       repeat
  inset.png                 18x18  3     3    3      3       stretch
  bar_fill.png              16x4   2     0    2      0       stretch
  tab_selected.png          24x16  6     8    6      0       stretch
  tab_unselected.png        24x16  6     8    6      0       stretch
  tab_hover.png             24x16  6     8    6      0       stretch
  tab_disabled.png          24x16  6     8    6      0       stretch
  tooltip.png               21x21  4     4    5      5       stretch
  scroll_thumb_normal.png   18x18  3     3    3      3       repeat
  scroll_thumb_hover.png    18x18  3     3    3      3       repeat
  scroll_thumb_pressed.png  18x18  3     3    3      3       repeat
  separator_h.png           8x2    0     0    0      0       stretch
  separator_v.png           2x8    0     0    0      0       stretch
  focus_frame.png           8x8    3     3    3      3       stretch
