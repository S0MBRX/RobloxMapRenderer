Roblox Map Overlay Renderer
===========================

How to use:

1. Double-click RobloxMapRenderer.exe.
2. Leave the little black window open.
3. In Roblox Studio, enable:
   Game Settings > Security > Allow HTTP Requests
4. Create scan parts under:
   workspace.MapPoints

   Each scan part needs an IntValue child named:
   Radius

   The part position is the scan center.
   Radius.Value is how far around it to scan.
4. Open:
   Roblox command bar map PNG exporter.txt
5. Copy all of it into Roblox Studio's Command Bar and press Enter.
6. Wait until Studio prints "Overlay PNG export complete."
7. The finished files will appear in:
   roblox map\map-overlays

Each run creates a new folder if one already exists:
   map-overlays
   map-overlays (1)
   map-overlays (2)

The useful output files are:
   001-YourMapPoint.png
   002-AnotherMapPoint.png
   map-layout.json

The latest raw export is overwritten at:
   roblox map\map-overlays-export.json

Close the RobloxMapRenderer.exe window when you are done.

You can change FINE_GRID_STEP near the top of the Roblox script.
Smaller values are more detailed and slower. Larger values are lighter.
