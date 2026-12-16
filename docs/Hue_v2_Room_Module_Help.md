-----------------------------------------------------------------
ROOM MODULE SETUP & OPERATION
-----------------------------------------------------------------
This child module controls a single Room or Zone from the Hue App. 
It requires the Master Hub module to be present and paired in your 
program to function.

SETUP:
1. Enter the exact name of the room or zone in the [Room_Name] 
   parameter (e.g., "Kitchen" or "Living Room"). 
   Note: The name must match the Hue App, but is case-insensitive.

OPERATION:
- [Room_On] / [Room_Off]: Instantly powers the entire room group.
- [Recall_Scene] 1-20: Pulse these digital inputs to trigger the 
  scenes automatically populated on the corresponding output pins.
- [Recall_Scene_By_Name]: Inject a string like "Relax" to trigger 
  a specific scene, or send "Off" / "On" to toggle the room power.

FEEDBACK:
- When the Master Hub connects, it automatically fetches all scenes 
  for this room and outputs their clean names alphabetically on the 
  [Scene_Name] 1-20 string outputs. Tie these to your UI.
- [Triggered_Scene_Name] will echo the name of the last recalled 
  scene, or output "Off" when the room is powered down natively 
  or via Crestron.
- [Room_Is_On] provides true power state tracking from the bridge.
-----------------------------------------------------------------
