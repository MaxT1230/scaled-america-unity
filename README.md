# Scaled America Road Trip — Unity Version
By Max Tempelman (@max_111403). Unity port of the browser game.
122 real cities at real lat/lon positions, a divided-interstate highway
network (I-95, I-10, I-40, I-70, I-80, I-90, I-5, I-35, I-75...) with
ramps, interchanges, bridges, shields, rest stops and billboards, an
America terrain model (coasts, Great Lakes, Florida, biomes, farmland,
mountain ranges, rivers, Canada + Mexico), NYC taxi with checker stripe
+ roof sign, fare missions, alive highway traffic, day/night, minimap,
touch + keyboard controls. Modes on the start screen: Taxi Fares, Free Roam, Coast to Coast (NYC->LA). Real downtowns (NYC/Chicago/LA/Las Vegas/Atlanta) are baked from OpenStreetMap street/building/park/water data (ODbL) into model assets by Tools/make_real_cities.py; far cities build lazily for fast loading. EVERYTHING visual is a model asset in
`Assets/Resources/Models/` (117 OBJ+MTL models: terrain, highways, city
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
- **WASD / arrows** drive · **Shift** turbo · **Space** drift · **C** camera (chase/top) · **H** horn · **M** map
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

Highway alignments for ALL 69 road entries are REAL geometry baked
from OpenStreetMap (ODbL, (c) OpenStreetMap contributors) via the
Overpass API on 2026-12-16, stored in `Assets/Scripts/RealRoads.cs`
(68 keys; the duplicate San Diego|Phoenix entry reuses
Phoenix|San Diego in reverse). St. Louis-Washington is I-70 + I-270.

Downtown layouts for New York City, Chicago, Los Angeles, Las Vegas
and Atlanta are REAL OpenStreetMap street grids, building
footprints/heights, parks/water and motorway-junction exits baked
into `Assets/Resources/Models/city_<slug>.obj` +
`Assets/Scripts/RealCities.cs` by `Tools/make_real_cities.py`
(locally exaggerated ~4.0-4.6x around the real center so streets are
drivable at game scale; orientation, grid, avenue order and relative
heights are real). Buildings are validated clear of every street
ribbon at bake time. San Francisco, Seattle, Miami, Washington,
Boston, Dallas and Denver are deferred to the next pass and use the
generic city grid for now.

Terrain elevation is real: Terrarium DEM (AWS Open Data;
SRTM/GMTED/ETOPO1 sources), log-compressed and damped flat near
roads/cities, baked into the terrain model + `ElevationData.cs`.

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

## Models vs code (Max: "Stop coding everything")
- **Models (assets):** everything visual is an OBJ+MTL model file in
  `Assets/Resources/Models/` — terrain, sea, rivers, real OSM
  downtowns (`city_nyc` etc. from `Tools/make_real_cities.py`),
  highways/avenues/ramps/interchanges/bridges/gantries, cars
  (imported CC0 realistic GLBs converted by
  `Tools/import_real_models.py`), buildings, landmarks, trees,
  props, sky. Generated geometry is baked to model files by the
  Python tools in `Tools/` and committed as assets — edit the
  models in Blender or tweak the generator and re-run it.
- **Code (only):** placing/loading model assets, gameplay, fares,
  HUD/UI, physics/collision, traffic logic, sound synthesis.
  No procedural box-building of cars/buildings/roads/terrain in C#
  (no CreatePrimitive / runtime mesh building).
- **See it in the editor:** open the project, then menu
  **Scaled America > Bake World Into Scene**
  (`Assets/Editor/BakeWorldScene.cs`) — places the same model
  assets (terrain, rivers, downtowns, taxi at spawn) into the
  scene so the world is visible without pressing Play. Delete the
  `BakedWorld` root before saving/building if you don't want it
  in the scene; the runtime builds its own copy either way.
  Next step toward a fully baked scene: save that root as a
  prefab/scene variant and have runtime load it instead of
  placing instances (needs an editor pass to verify materials).
- **Validate:** `python3 Tools/validate_world.py` — buildings-on-
  road count per city, spawn on asphalt, spawn/route corridor
  clearance, Hudson/East River water presence.

## Real recorded audio (CC0, Freesound)
Primary sounds are real recordings in `Assets/Resources/Audio/`
(trimmed/normalized/mono 22.05kHz, ~0.8MB total), all CC0 1.0:
- engine: "auto engine running.wav" by jasonlee3071 (freesound.org/s/688745)
- skid: "car park skiding corner.wav" by martian (/s/178889)
- crash: "Crash.wav" by CogFireStudios (/s/420356)
- city: "ambience, street, traffic, city, Moscow" by AlexanderChe (/s/362948)
- nature: "Forest birds.wav" by AbsynthFactory (/s/643731)
- coast: "Ocean Waves 02.wav" by Lucas_Schacht (/s/534911)
- night: "Crickets chirping at Night 002" by Borgory (/s/751469)
- horn: "J1_Car_Horn.mp3" by Iamgiorgio (/s/371833)
- door: "Car Door Close 1" by AardsReal (/s/842579)
- passby: "Passing Car (Wet road)" by Breviceps (/s/462862)
- road: "Car Driving (Wind).mp3" by Yin_Yang_Jake007 (/s/411882)
- wind: "driving in a car window open" by deleted_user_7146007 (/s/383463)
- gear: "Gear Shift - Park Reverse Drive - Interior Honda.wav" by UnplugTheFridge (/s/529222)
- siren: "Police_Siren_Final.wav" by TheDoctorGoat (/s/240207)
- splash: "Waboba Moon Ball Water Splash 6" by qubodup (/s/867461)
