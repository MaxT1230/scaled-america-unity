# Scaled America Road Trip — Unity Version
By Max Tempelman (@max_111403). Unity port of the browser game.
122 real cities at real lat/lon positions, a divided-interstate highway
network (I-95, I-10, I-40, I-70, I-80, I-90, I-5, I-35, I-75...) with
ramps, interchanges, bridges, shields, rest stops and billboards, an
America terrain model (coasts, Great Lakes, Florida, biomes, farmland,
mountain ranges, rivers, Canada + Mexico), NYC taxi with checker stripe
+ roof sign, fare missions, alive highway traffic, day/night, minimap,
touch + keyboard controls. EVERYTHING visual is a model asset in
`Assets/Resources/Models/` (60 OBJ+MTL models: terrain, highways, city
grids, ramps, interchanges, overpasses, sign gantries, traffic lights,
rivers, signs, cars, buildings, landmarks, props, sky dome),
authored by `Tools/make_models.py` — run that script to regenerate or
tweak them. Code only places model instances and runs the game logic.
Scale: 34 units = 1 mile, 1 real minute = 1 game hour (NYC->LA ~43 min
at cruise). Same UI as the Google Sites version.

## Open it (5 minutes)
1. Install **Unity Hub** (unity.com/download), then install **Unity 2022.3 LTS**
   (2023 LTS also works — if asked to upgrade the project, click Continue).
2. Unzip `scaled-america-unity.zip`.
3. Unity Hub → **Open** → pick the unzipped `scaled-america-road-trip-unity` folder.
4. Wait for import. Open `Assets/Scenes/Main.unity` (double-click it).
5. Press **Play** ▶. You start in New York City in the taxi.

If Main.unity ever looks empty/broken: File → New Scene, make sure there is a
Main Camera, create an empty GameObject (GameObject → Create Empty), drag
`Assets/Scripts/GameBootstrap.cs` onto it, press Play. That's the whole setup.

## Controls
- **WASD / arrows** drive · **Shift** turbo · **Space** brake · **C** camera (chase/hood/top)
- **Touch/mouse buttons** on screen: steer left, GAS/BRAKE right
- Fare: drive to the pickup city, slow down inside it, then deliver to the
  destination city. Cash + nearest city top-left, minimap top-right
  (yellow = you, green = fare target).

## Scripts (Assets/Scripts)
- `GameBootstrap.cs` — places model assets into the world, HUD, fares, day/night
- `CityData.cs` — the real 122-city + 69-road data (same as the web game)
- `TaxiController.cs` — arcade driving
- `ChaseCamera.cs` — chase/hood/top cameras
- `TrafficCar.cs` — traffic driving the interstates

## Build it
- **WebGL** (browser): File → Build Settings → WebGL → Switch Platform → Build.
  Note: WebGL builds are big/slow to load vs the coded web version — that's normal.
- **Android**: install Android Build Support in Unity Hub, Build Settings → Android → Build (.apk).
- **iOS**: needs a Mac + Xcode + Apple Developer account ($99/yr) for App Store.
  Build Settings → iOS → Build, open the Xcode project, run on your iPhone.

## Honest notes
- This project was written outside Unity and **not run in the Unity editor** —
  if a red error appears on first import, it's most likely a version difference;
  the fix is usually in the one line the Console names.
- It's a starter port, not 1:1 with the web game (no walk mode/multiplayer/MORE+ yet).
  Add features by editing GameBootstrap.cs — cities/roads are just data in CityData.cs.

## Real map data

Highway alignments for 35 segments are REAL geometry baked from
OpenStreetMap (ODbL, (c) OpenStreetMap contributors) via the Overpass
API on 2026-12-16, stored in `Assets/Scripts/RealRoads.cs`: I-95
Washington-Boston, I-87 NYC-Albany, I-10 Los Angeles-Jacksonville,
I-40 Barstow-Charlotte, I-70 Cove Fort-St. Louis, I-80 San
Francisco-Chicago, I-90 Seattle-Minneapolis + Albany-Boston, I-5
Seattle-San Diego, I-35 Minneapolis-Austin, I-75 Detroit-Orlando.
Albany-Cleveland-Chicago (I-90 east) and the remaining routes use
procedural curved alignments.

## Real models + textures (CC0)
- Cars: realistic GLB models from 3DAssets.dev "Car Park and Road
  Vehicle Fleet" (licensed taxi saloon, sedan, SUV, pickup, van,
  hatchback, box truck, minibus), CC0 1.0
  (https://3dassets.dev/packs/car-park-and-road-vehicle-fleet),
  vertex-cluster decimated for phone WebGL (hero taxi ~12k tris,
  traffic ~4.2k each) by `Tools/import_real_models.py`. Checker
  band + TAXI roof letters added in conversion.
- Buildings/houses/trees/streetlights/traffic lights/props:
  Kenney City Kit (Commercial/Suburban/Roads) + Nature Kit,
  CC0 1.0 (https://kenney.nl/assets), colormap colors baked to
  flat materials, decimated to ~1-2k tris per building.
- PBR diffuse textures (asphalt_02, brick_wall_001,
  concrete_pavement, grass_ground): Poly Haven, CC0 1.0
  (https://polyhaven.com), downscaled to 512px in
  `Assets/Resources/Textures/`.
