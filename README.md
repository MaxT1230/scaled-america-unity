# Scaled America Road Trip — Unity

Exact Google Sites game, bigger. 34 units = 1 real mile,
1 real minute = 1 game hour. BIG 4-lane highways, alive
traffic/peds, clean Sites HUD, real recorded sounds.

Play: https://maxt1230.itch.io/scaled-america-road-trip
Sites original: https://sites.google.com/view/scaled-america-road-trip

## Edit it yourself in Unity

1. Unity Hub → Installs → Unity **2022.3.20f1**
2. Open this project folder. Open `Assets/Scenes/Main.unity`.
3. Menu **Scaled America > Bake World Into Scene** — terrain,
   rivers, city grids and the taxi appear under `EditorPreview`
   so you can see/move things. It is destroyed automatically
   when you press Play, so it never duplicates in the game.
4. Menu **Scaled America > Create Prefabs From Models** —
   creates editable prefabs in `Assets/Prefabs`.
5. Press **Play**. You spawn on I-95 in New York City.

Your computer is slow: pushing to GitHub cloud-builds the game
with your Unity license in about 5 minutes (Build WebGL
workflow). You do not need to build locally.

## Clean project structure

```
Assets/
  Scenes/Main.unity        camera + GameBootstrap + EditorPreview
  Scripts/
    Core/                  GameBootstrap.cs, SitesImport.cs
    Data/                  CityData, SitesMapData, ElevationData, RealCities
    Driving/               TaxiController, TrafficCar, ChaseCamera
  Prefabs/                 created by the editor menu above
  Materials/               notes (templates live in Resources)
  Resources/
    Models/                every visual: taxi, cars, highways,
                           buildings, trees, signs, terrain, rivers
    Audio/                 real recorded CC0 sounds
    Textures/              CC0 textures
    LitTemplate.mat        shader template (do not move/delete)
    UnlitTemplate.mat      shader template (do not move/delete)
  Editor/                  BakeWorldScene.cs, BuildWebGL.cs
  link.xml                 keeps engine code (do not delete)
Tools/                     model generators + validate_world.py
```

## Rules that keep it working

- Everything visual is a model file in `Assets/Resources/Models`.
  Edit models in Blender, export OBJ with the same name.
- Code only places models + runs gameplay/HUD/driving/traffic.
- Signs only roadside/gantry, never in the road.
- No invisible walls: collision only where something renders.
- No cockpit view, crash cam, MAX+, near-miss, ding, static.
- `PlayerSettings.stripEngineCode = false` stays (blue screen).
- Never re-upload `scaled-america-unity.zip` to GitHub.

## Validate + build

```
python3 Tools/validate_world.py   # must print ALL CHECKS PASS
```

Push to `main` → GitHub Actions **Build WebGL (itch.io)** →
download artifact → zip contents with `index.html` at zip
root → replace file on itch.io (Public, $0 or donate,
1280x720, fullscreen, mobile friendly).

## Credits

Real interstate/city geometry © OpenStreetMap contributors
(ODbL). Elevation: Terrarium DEM. Models/textures: Kenney,
Quaternius, Poly Haven, 3DAssets.dev (CC0). Sounds: Freesound
CC0 recordings credited in-game. Sites game by Max Tempelman
(@max_111403).
