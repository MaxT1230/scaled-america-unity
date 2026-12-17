# MAX ROAD TRIP USA — Unity

Completely fresh game (next41, 2026-12-17). The old game was
deleted. This is a sunset postcard stamp tour: drive city to
city across a bigger America, collect a stamp at every tour
stop, earn stars for clean fast legs.

Scale: 34 units = 1 real mile, 1 real minute = 1 game hour.
BIG divided highways, alive traffic and pedestrians, clean
cream/teal/coral UI, real recorded sounds.

## Edit it yourself in Unity

1. Unity Hub → Installs → Unity **2022.3.20f1**
2. Open this project folder. Open `Assets/Scenes/Main.unity`.
3. Menu **Scaled America > Bake World Into Scene** — terrain,
   rivers, city grids and the taxi appear under `EditorPreview`
   so you can see and move things. It is destroyed automatically
   when you press Play, so it never duplicates in the game.
4. Menu **Scaled America > Create Prefabs From Models** —
   creates editable prefabs in `Assets/Prefabs`.
5. Press **Play**. You spawn on I-95 in New York City.
   First stamp: Philadelphia.

Your computer is slow: pushing to GitHub cloud-builds the game
with your Unity license in about 5 minutes (Build WebGL
workflow). You do not need to build locally.

## Structure

```
Assets/
  Scenes/Main.unity        camera + GameBootstrap + EditorPreview
  Scripts/
    Core/GameBootstrap.cs  the whole fresh game
    Data/                  CityData, ElevationData
    Driving/               TaxiController, TrafficCar, ChaseCamera
  Prefabs/                 created by the editor menu above
  Resources/
    Models/                every visual: taxi, cars, highways,
                           buildings, trees, signs, terrain, rivers
    Audio/                 real recorded CC0 sounds
    LitTemplate.mat        shader template (do not move/delete)
    UnlitTemplate.mat      shader template (do not move/delete)
  Editor/                  BakeWorldScene.cs, BuildWebGL.cs
  link.xml                 keeps engine code (do not delete)
Tools/                     model generators + validate_world.py
```

## Rules that keep it working

- Everything visual is a model file in `Assets/Resources/Models`.
  Edit models in Blender, export OBJ with the same name.
- Code only places models and runs gameplay, HUD, driving, traffic.
- Signs only roadside or overhead gantry, never in the road.
- No invisible walls: collision only where something renders.
- No ding, static, near-miss, cockpit view or crash cam.
- `PlayerSettings.stripEngineCode = false` stays (blue screen).
- Never re-upload `scaled-america-unity.zip` to GitHub.

## Validate + build

```
python3 Tools/validate_world.py   # must print ALL CHECKS PASS
```

Push to `main` → GitHub Actions **Build WebGL (itch.io)** →
download artifact → zip contents with `index.html` at zip root.

## Credits

City and interstate data, elevation: Terrarium DEM.
Models and textures: Kenney, Quaternius, Poly Haven,
3DAssets.dev (CC0). Sounds: Freesound CC0 recordings.
Game by Max Tempelman (@max_111403).
