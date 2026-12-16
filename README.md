# Scaled America Road Trip — Unity Version
By Max Tempelman (@max_111403). Unity port of the browser game.
122 real cities at real lat/lon positions, 69 real interstate segments,
NYC taxi with checker stripe + roof sign, fare missions, traffic, day/night,
minimap, touch + keyboard controls. The taxi, traffic cars, buildings,
landmarks and props are real model assets in `Assets/Resources/Models/`
(OBJ+MTL), authored by `Tools/make_models.py` — run that script to
regenerate or tweak them. Code places the models into the world.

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
