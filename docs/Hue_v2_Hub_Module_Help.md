-----------------------------------------------------------------
BRIDGE PAIRING PROCESS
-----------------------------------------------------------------
This module automatically generates and stores its own API key 
securely on the 4-Series processor. 

To pair the processor with the Hue Bridge for the first time:

1. Enter the Hue Bridge IP address into the Bridge_IP parameter.
2. Pulse the [Initialize] digital input to load the IP address.
3. Press the large circular link button on top of the Hue Bridge.
4. Within 30 seconds, pulse the [Pair_Bridge] digital input.
   
Success: 
The [Is_Registered] output will drive high, and the API key is 
permanently saved to /nvram/HueApiKey.txt on the processor. On 
future reboots, the module will automatically read this file and 
connect instantly.
-----------------------------------------------------------------