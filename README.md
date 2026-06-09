# Roblox Map Renderer

Small local renderer for exporting Roblox world-map scan data into transparent PNG overlays.

## Workflow

1. Double-click `RobloxMapRenderer.exe`.
2. Leave the console window open.
3. In Roblox Studio, enable `Game Settings > Security > Allow HTTP Requests`.
4. Create scan parts under `workspace.MapPoints`.
5. Give each scan part a direct child `Radius` value.
6. Paste `Roblox command bar map PNG exporter.txt` into the Studio command bar.
7. Outputs are written under `roblox map/map-overlays*`.

Each overlay export folder contains transparent PNGs plus `map-layout.json`, which provides normalized `x`, `y`, `w`, and `h` values for positioning the images inside your map base frame.
