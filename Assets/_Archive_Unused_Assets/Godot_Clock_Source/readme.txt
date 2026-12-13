Godot Analog Clock Asset
A simple, node-based analog clock for the Godot 4.x.
This asset provides a Clock.tscn scene that you can drop into any project to get a working 3-hand (hour, minute, second) analog clock.
Features
    -Clock.tscn scene, ready to be instanced.
    -Clock.gd script, fully commented.Includes hour_hand, minute_hand, and second_hand.
    -A public @export var time_scale to easily control the speed of the clock from the Inspector.

How to Use
    -Copy all the files from this asset pack into your Godot project. (Make sure clock_face.png is in the root res:// folder, or update the path in Clock.tscn!)
    -Open your main scene (e.g., Main.tscn).
    -Click the "Instance Child Scene" button (the chain link icon).
    -Select Clock.tscn and press OK.
    -Move the clock to where you want it on the screen.(Optional)
    -Select the Clock node in your scene tree and change its Time Scale property in the Inspector to make it run faster or slower.

Customizing the Clock Hands
    -The hands in the base scene are just black and red placeholder blocks. To use your own sprites:Open Clock.tscn by double-clicking it.Select the hour_hand node (or minute_hand, second_hand).
    -Change its type: Right-click the node, select "Change Type," and choose Sprite2D.Drag your custom hand texture into the Texture property.

IMPORTANT: In the Node2D section, open the Transform property and set the pivot_offset to the base of your sprite. For example, if your hand sprite is 10px wide and 100px tall, set pivot_offset to (5, 100) to make it rotate from the bottom-center.