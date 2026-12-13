Cozy Harvest - Godot 4 setup

Quick start (menus that work):
  1. Copy the folders ui_kit, addons and ui into your project (next to project.godot).
  2. Project > Project Settings > Plugins: enable Bevelsmith UI.
  3. Set ui/main_menu.tscn as the main scene (Project Settings > Application > Run), then select the root node of
     ui/main_menu.tscn and set Game Scene in the Inspector to your first level.
Esc opens the pause menu in your game. Options has volume and window settings.

The theme alone:
ui_kit/ is a ready Godot 4 theme. Copy the ui_kit folder into your project, then either
  - Project Settings > GUI > Theme > Custom: ui_kit/theme.tres (whole project), or
  - set it as the Theme of any Control (that node and its children).
Also set Project Settings > Rendering > Textures > Default Texture Filter to Nearest.
Includes a matching pixel font (font.fnt), drawn at 7px. Pixel fonts are only crisp at whole
multiples of that size: if you override font sizes, use 7, 14, 21, 28... (in-between sizes look lumpy).

Styled: buttons, dropdowns and their lists, check boxes, radio buttons, toggles, sliders, spin boxes, progress
bars, text fields and boxes, rich text, lists, trees, tabs, scroll bars, separators, tooltips, panels, and
windows/dialogs (title bar and close button). A focus frame marks the control that keyboard and gamepad input
go to.

Extra looks (type variations): select a control, then pick one under Theme > Theme Type Variation.
  Label:          TitleLabel (twice the size), HeaderLabel (accent colour), HintLabel (softer),
                  CountLabel (item counts on slots), NameTagLabel (text on a NameTagPanel)
  Button:         AccentButton, DangerButton (delete, quit), SlotButton (inventory slot)
  ProgressBar:    HPBar, MPBar, XPBar
  PanelContainer: NameTagPanel, ToastPanel (notifications), HUDPanel (less padding)

../godot_starter/ is a small Godot 4 project with all of this set up. Open project.godot in Godot and press Play.
Its ui_gallery.tscn shows every styled control and look: open it and press F6.