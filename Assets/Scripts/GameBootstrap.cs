using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Scaled America Road Trip - Unity version by Max Tempelman (@max_111403)
// Everything (world, 122 real cities, interstate roads, taxi, traffic,
// fare loop, HUD, start screen) is built from code at runtime.
// Standing decisions: MORE+ panel kept, no MAX+, no cockpit view,
// no crash cam, no police. Big phone touch controls.
public class GameBootstrap : MonoBehaviour {
  readonly Dictionary<string, Vector3> cityPos = new Dictionary<string, Vector3>();
  readonly List<GameObject> cityGroups = new List<GameObject>();
  readonly List<Vector3> cityGroupPos = new List<Vector3>();
  static readonly Dictionary<Color, Material> matCache = new Dictionary<Color, Material>();
  static Shader litShader, unlitShader;

  TaxiController taxi; ChaseCamera chase; Light sun;
  Text hud, fareText, toastText;
  RectTransform mapDot, mapTarget;
  GameObject hudRoot, startRoot, morePanel, pauseLabel;
  GameObject beacon, passenger;
  Renderer beaconRenderer;
  int cash, trips, fareFrom = -1, fareTo = -1, farePay;
  bool hasPassenger, started, paused, freezeDay;
  float dayT = 0.32f, fareTimer, farePar, toastT, cullT, hudT;
  Vector3 beaconPos;

  static Material Mat(Color c, bool unlit = false) {
    if (!unlit && matCache.TryGetValue(c, out var cached)) return cached;
    if (!litShader) {
      litShader = Shader.Find("Standard");
      if (!litShader) litShader = Shader.Find("Legacy Shaders/Diffuse");
      if (!litShader) litShader = Shader.Find("Unlit/Color");
    }
    if (!unlitShader) {
      unlitShader = Shader.Find("Unlit/Color");
      if (!unlitShader) unlitShader = litShader;
    }
    var m = new Material(unlit ? unlitShader : litShader);
    m.color = c;
    if (!unlit) matCache[c] = m;
    return m;
  }

  static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Color c,
                        float rotY = 0f, bool castShadow = true, bool unlit = false) {
    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
    g.name = name;
    var col = g.GetComponent<Collider>(); if (col) Destroy(col);
    g.transform.SetParent(parent);
    g.transform.position = pos;
    g.transform.localScale = scale;
    g.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
    var r = g.GetComponent<Renderer>();
    r.material = Mat(c, unlit);
    r.shadowCastingMode = castShadow
      ? UnityEngine.Rendering.ShadowCastingMode.On
      : UnityEngine.Rendering.ShadowCastingMode.Off;
    return g;
  }

  static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Color c,
                        bool castShadow = true) {
    var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
    g.name = name;
    var col = g.GetComponent<Collider>(); if (col) Destroy(col);
    g.transform.SetParent(parent);
    g.transform.position = pos;
    g.transform.localScale = scale;
    var r = g.GetComponent<Renderer>();
    r.material = Mat(c);
    r.shadowCastingMode = castShadow
      ? UnityEngine.Rendering.ShadowCastingMode.On
      : UnityEngine.Rendering.ShadowCastingMode.Off;
    return g;
  }

  static GameObject Label(Transform parent, string text, Vector3 pos, float size, Color c) {
    var g = new GameObject("Label:" + text);
    g.transform.SetParent(parent);
    g.transform.position = pos;
    var tm = g.AddComponent<TextMesh>();
    tm.text = text; tm.fontSize = 64; tm.characterSize = size;
    tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
    tm.color = c;
    g.AddComponent<Billboard>();
    return g;
  }

  void Start() {
    Random.InitState(111403);
    cash = PlayerPrefs.GetInt("sart_cash", 100);
    trips = PlayerPrefs.GetInt("sart_trips", 0);
    QualitySettings.shadowDistance = 260f;
    QualitySettings.antiAliasing = 2;

    // --- light / sky / fog ---
    sun = new GameObject("Sun").AddComponent<Light>();
    sun.type = LightType.Directional;
    sun.intensity = 1.2f;
    sun.shadows = LightShadows.Soft;
    sun.shadowStrength = 0.55f;
    RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.7f);
    RenderSettings.fog = true;
    RenderSettings.fogMode = FogMode.Linear;
    RenderSettings.fogStartDistance = 380f;
    RenderSettings.fogEndDistance = 1500f;
    var cam = Camera.main;
    cam.backgroundColor = new Color(0.45f, 0.7f, 0.95f);
    cam.farClipPlane = 2600f;
    cam.clearFlags = CameraClearFlags.SolidColor; // no skybox gradient surprises

    var world = new GameObject("World").transform;
    BuildGround(world);
    BuildCities(world);
    BuildRoads(world);
    BuildLandmarks(world);

    // --- player NYC taxi first, so traffic knows who to brake for ---
    var taxiGo = BuildCar(new Color(1f, 0.78f, 0.05f), true);
    Vector3 nyc = cityPos["New York City"];
    taxiGo.transform.position = nyc + new Vector3(24f, 0.18f, 0f);
    taxiGo.transform.rotation = Quaternion.Euler(0f, -90f, 0f); // facing west into the city
    taxi = taxiGo.AddComponent<TaxiController>();
    taxi.headlight = taxiGo.GetComponentInChildren<Light>();
    TrafficCar.player = taxiGo.transform;
    chase = cam.gameObject.AddComponent<ChaseCamera>();
    chase.target = taxiGo.transform;
    chase.SnapBehind();

    BuildTraffic(world);
    BuildBeacon(world);
    BuildHud();
    NewFare();
    UpdateBeacon();
  }

  void BuildGround(Transform world) {
    var ocean = new Color(0.1f, 0.35f, 0.65f);
    Box(world, "Ocean", new Vector3(0, -1.2f, 0), new Vector3(2600, 1, 1700), ocean, 0f, false);
    Box(world, "Canada", new Vector3(-40, -0.5f, 640), new Vector3(1900, 1, 260), new Color(0.62f, 0.72f, 0.6f), 0f, false);
    Box(world, "Mexico", new Vector3(-430, -0.5f, -640), new Vector3(980, 1, 260), new Color(0.82f, 0.68f, 0.42f), 0f, false);
    Box(world, "USA", new Vector3(-40, -0.55f, 0), new Vector3(1850, 1, 1080), new Color(0.35f, 0.62f, 0.32f), 0f, false);
    Box(world, "DesertWest", new Vector3(-620, -0.45f, -60), new Vector3(520, 1, 520), new Color(0.85f, 0.72f, 0.45f), 0f, false);
    Box(world, "Plains", new Vector3(-180, -0.47f, 60), new Vector3(620, 1, 560), new Color(0.55f, 0.68f, 0.35f), 0f, false);
    Box(world, "Florida", new Vector3(565, -0.45f, -360), new Vector3(95, 1, 330), new Color(0.4f, 0.7f, 0.35f), -12f, false);
    // Great Lakes (real lat/lon centres)
    float[,] lakes = { { 47f, -88f, 150, 70 }, { 44f, -87f, 70, 130 }, { 44.5f, -82.5f, 90, 110 },
                       { 42.2f, -81f, 120, 45 }, { 43.6f, -77.8f, 110, 40 } };
    for (int i = 0; i < lakes.GetLength(0); i++) {
      Vector3 p = CityData.Proj(lakes[i, 0], lakes[i, 1]);
      Box(world, "GreatLake", p + Vector3.up * -0.35f,
          new Vector3(lakes[i, 2], 1f, lakes[i, 3]), ocean, i * 18f, false);
    }
    // Rockies + Appalachians: angular peaks, no cone primitive in Unity
    for (int i = 0; i < 46; i++) {
      float lat = Random.Range(33f, 48f), lon = Random.Range(-114f, -104f);
      Vector3 p = CityData.Proj(lat, lon);
      float h = Random.Range(14f, 34f);
      Box(world, "Rocky", p + Vector3.up * (h / 2f - 2f),
          new Vector3(Random.Range(16f, 30f), h, Random.Range(16f, 30f)),
          new Color(0.5f, 0.48f, 0.5f), Random.Range(0f, 45f));
      Box(world, "Snowcap", p + Vector3.up * (h - 3f),
          new Vector3(9f, 5f, 9f), Color.white, Random.Range(0f, 45f));
    }
    for (int i = 0; i < 30; i++) {
      float lat = Random.Range(34f, 44f), lon = Random.Range(-84f, -74f);
      Vector3 p = CityData.Proj(lat, lon);
      float h = Random.Range(7f, 16f);
      Box(world, "Appalachian", p + Vector3.up * (h / 2f - 2f),
          new Vector3(Random.Range(18f, 32f), h, Random.Range(18f, 32f)),
          new Color(0.25f, 0.5f, 0.28f), Random.Range(0f, 45f));
    }
    Label(world, "CANADA", CityData.Proj(52f, -100f) + Vector3.up * 26f, 1.6f, Color.white);
    Label(world, "MEXICO", CityData.Proj(25f, -103f) + Vector3.up * 26f, 1.6f, Color.white);
    Label(world, "UNITED STATES", CityData.Proj(39f, -98f) + Vector3.up * 40f, 1.8f,
          new Color(1f, 1f, 1f, 0.85f));
  }

  void BuildCities(Transform world) {
    foreach (var c in CityData.Cities) {
      Vector3 p = CityData.Proj(c.lat, c.lon);
      cityPos[c.n] = p;
      var city = new GameObject(c.n);
      city.transform.SetParent(world);
      city.transform.position = p;
      cityGroups.Add(city); cityGroupPos.Add(p);
      Box(city.transform, "Pad", p + Vector3.up * 0.06f, new Vector3(30, 0.12f, 30),
          new Color(0.55f, 0.55f, 0.58f), 0f, false);
      // street grid lines on the pad
      for (int s = -1; s <= 1; s++) {
        Box(city.transform, "Street", p + new Vector3(s * 10f, 0.14f, 0),
            new Vector3(2.4f, 0.04f, 30f), new Color(0.2f, 0.2f, 0.22f), 0f, false);
        Box(city.transform, "Street", p + new Vector3(0, 0.14f, s * 10f),
            new Vector3(30f, 0.04f, 2.4f), new Color(0.2f, 0.2f, 0.22f), 0f, false);
      }
      int blocks = Mathf.Clamp(Mathf.RoundToInt(4 + c.pop * 1.6f), 4, 26);
      for (int i = 0; i < blocks; i++) {
        // keep the centre cross streets clear so the taxi can drive through
        float bx, bz;
        do { bx = Random.Range(-13f, 13f); bz = Random.Range(-13f, 13f); }
        while (Mathf.Abs(bx) < 3.4f || Mathf.Abs(bz) < 3.4f);
        float h = Random.Range(3f, 6f + c.pop * 2.2f);
        float shade = Random.Range(0.45f, 0.9f);
        var col = new Color(shade, shade * Random.Range(0.85f, 1f), shade * Random.Range(0.9f, 1.1f));
        if (Random.value < 0.18f) col = new Color(0.75f, 0.55f, 0.4f); // brick
        Box(city.transform, "Building", p + new Vector3(bx, h / 2f, bz),
            new Vector3(Random.Range(2.2f, 4.2f), h, Random.Range(2.2f, 4.2f)), col);
      }
      Label(city.transform, c.n, p + Vector3.up * (15f + c.pop * 0.8f), 0.42f, Color.white);
    }
  }

  void BuildRoads(Transform world) {
    var roads = new GameObject("Roads").transform;
    roads.SetParent(world);
    int idx = 0;
    foreach (var r in CityData.Roads) {
      if (!cityPos.ContainsKey(r.a) || !cityPos.ContainsKey(r.b)) continue;
      Vector3 a = cityPos[r.a], b = cityPos[r.b];
      Vector3 mid = (a + b) / 2f;
      float len = Vector3.Distance(a, b);
      float ang = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
      float y = 0.09f + (idx++ % 7) * 0.004f; // tiny offsets stop z-fighting at crossings
      Box(roads, r.hw + " " + r.a + "-" + r.b, mid + Vector3.up * y,
          new Vector3(7.4f, 0.18f, len), new Color(0.16f, 0.16f, 0.18f), ang, false);
      Box(roads, "CenterLine", mid + Vector3.up * (y + 0.11f),
          new Vector3(0.35f, 0.05f, len), new Color(1f, 0.85f, 0.2f), ang, false);
      Vector3 side = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f, -Mathf.Sin(ang * Mathf.Deg2Rad));
      Box(roads, "EdgeLine", mid + side * 3.4f + Vector3.up * (y + 0.11f),
          new Vector3(0.28f, 0.05f, len), Color.white, ang, false);
      Box(roads, "EdgeLine", mid - side * 3.4f + Vector3.up * (y + 0.11f),
          new Vector3(0.28f, 0.05f, len), Color.white, ang, false);
    }
  }

  void BuildLandmarks(Transform world) {
    // Statue of Liberty, on its island SE of NYC
    if (cityPos.TryGetValue("New York City", out var nyc)) {
      Vector3 p = nyc + new Vector3(38f, 0f, -30f);
      var g = new GameObject("StatueOfLiberty").transform; g.SetParent(world);
      Cyl(g, "Island", p + Vector3.up * 0.4f, new Vector3(16f, 0.8f, 16f), new Color(0.4f, 0.65f, 0.35f), false);
      Box(g, "Pedestal", p + Vector3.up * 4f, new Vector3(5f, 8f, 5f), new Color(0.75f, 0.7f, 0.6f));
      Cyl(g, "Body", p + Vector3.up * 13f, new Vector3(3.4f, 10f, 3.4f), new Color(0.3f, 0.75f, 0.65f));
      var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
      head.transform.SetParent(g); head.transform.position = p + Vector3.up * 19.5f;
      head.transform.localScale = Vector3.one * 3f;
      head.GetComponent<Renderer>().material = Mat(new Color(0.3f, 0.75f, 0.65f));
      var hc = head.GetComponent<Collider>(); if (hc) Destroy(hc);
      Box(g, "Arm", p + new Vector3(3.4f, 18f, 0f), new Vector3(4.5f, 1.1f, 1.1f),
          new Color(0.3f, 0.75f, 0.65f), -35f);
      var torch = GameObject.CreatePrimitive(PrimitiveType.Sphere);
      torch.transform.SetParent(g); torch.transform.position = p + new Vector3(5.6f, 20.5f, 0f);
      torch.transform.localScale = Vector3.one * 1.8f;
      torch.GetComponent<Renderer>().material = Mat(new Color(1f, 0.75f, 0.2f), true);
      var tc = torch.GetComponent<Collider>(); if (tc) Destroy(tc);
      Label(g, "Statue of Liberty", p + Vector3.up * 26f, 0.4f, Color.white);
    }
    // Golden Gate Bridge, west of San Francisco
    if (cityPos.TryGetValue("San Francisco", out var sf)) {
      Vector3 p = sf + new Vector3(-42f, 0f, 6f);
      var g = new GameObject("GoldenGate").transform; g.SetParent(world);
      var orange = new Color(0.85f, 0.3f, 0.12f);
      Box(g, "Deck", p + Vector3.up * 7f, new Vector3(70f, 1.2f, 5f), orange, 0f, false);
      Box(g, "Tower", p + new Vector3(-18f, 13f, 0f), new Vector3(2.4f, 26f, 5.4f), orange);
      Box(g, "Tower", p + new Vector3(18f, 13f, 0f), new Vector3(2.4f, 26f, 5.4f), orange);
      Label(g, "Golden Gate Bridge", p + Vector3.up * 32f, 0.4f, Color.white);
    }
    // Gateway Arch, St. Louis
    if (cityPos.TryGetValue("St. Louis", out var stl)) {
      Vector3 p = stl + new Vector3(20f, 0f, 0f);
      var g = new GameObject("GatewayArch").transform; g.SetParent(world);
      for (int i = 0; i <= 10; i++) {
        float a = i / 10f * Mathf.PI;
        Vector3 seg = p + new Vector3(Mathf.Cos(a) * 13f, Mathf.Sin(a) * 17f, 0f);
        Box(g, "ArchSeg", seg, new Vector3(2.2f, 6.5f, 2.2f),
            new Color(0.8f, 0.82f, 0.85f), 0f);
      }
      Label(g, "Gateway Arch", p + Vector3.up * 24f, 0.4f, Color.white);
    }
    // Space Needle, Seattle
    if (cityPos.TryGetValue("Seattle", out var sea)) {
      Vector3 p = sea + new Vector3(-16f, 0f, 10f);
      var g = new GameObject("SpaceNeedle").transform; g.SetParent(world);
      Cyl(g, "Legs", p + Vector3.up * 10f, new Vector3(2f, 20f, 2f), new Color(0.85f, 0.85f, 0.88f));
      Cyl(g, "Saucer", p + Vector3.up * 21f, new Vector3(11f, 2.2f, 11f), new Color(0.9f, 0.55f, 0.2f));
      Cyl(g, "Spire", p + Vector3.up * 26f, new Vector3(0.5f, 8f, 0.5f), Color.white);
      Label(g, "Space Needle", p + Vector3.up * 34f, 0.4f, Color.white);
    }
    // Hollywood sign, NW of Los Angeles
    if (cityPos.TryGetValue("Los Angeles", out var la)) {
      Vector3 p = la + new Vector3(-24f, 0f, 20f);
      var g = new GameObject("Hollywood").transform; g.SetParent(world);
      Box(g, "Hill", p + Vector3.up * 3f, new Vector3(44f, 7f, 16f), new Color(0.55f, 0.62f, 0.35f), 20f);
      Label(g, "HOLLYWOOD", p + Vector3.up * 11f, 0.75f, Color.white);
    }
    // White House, Washington DC
    if (cityPos.TryGetValue("Washington", out var dc)) {
      Vector3 p = dc + new Vector3(0f, 0f, -20f);
      var g = new GameObject("WhiteHouse").transform; g.SetParent(world);
      Box(g, "House", p + Vector3.up * 3f, new Vector3(16f, 6f, 7f), Color.white);
      Box(g, "Roof", p + Vector3.up * 7f, new Vector3(17f, 1.6f, 8f), new Color(0.35f, 0.35f, 0.4f));
      Label(g, "White House", p + Vector3.up * 13f, 0.4f, Color.white);
    }
    // Las Vegas sign
    if (cityPos.TryGetValue("Las Vegas", out var lv)) {
      Vector3 p = lv + new Vector3(18f, 0f, -14f);
      var g = new GameObject("VegasSign").transform; g.SetParent(world);
      Cyl(g, "Pole", p + Vector3.up * 5f, new Vector3(0.7f, 10f, 0.7f), Color.gray);
      Box(g, "Sign", p + Vector3.up * 12f, new Vector3(13f, 5f, 0.8f), new Color(0.9f, 0.2f, 0.45f), 0f, false, true);
      Label(g, "LAS VEGAS", p + Vector3.up * 12f, 0.55f, Color.white);
    }
  }

  void BuildTraffic(Transform world) {
    Color[] cols = { Color.red, Color.blue, Color.white, Color.black,
                     new Color(0.2f, 0.8f, 0.3f), new Color(0.9f, 0.5f, 0.1f),
                     new Color(0.6f, 0.3f, 0.8f), new Color(0.3f, 0.8f, 0.85f) };
    for (int i = 0; i < 36; i++) {
      var r = CityData.Roads[Random.Range(0, CityData.Roads.Length)];
      if (!cityPos.ContainsKey(r.a) || !cityPos.ContainsKey(r.b)) continue;
      var car = BuildCar(cols[i % cols.Length], false);
      car.transform.SetParent(world);
      var tc = car.AddComponent<TrafficCar>();
      tc.a = cityPos[r.a]; tc.b = cityPos[r.b];
      tc.t = Random.value;
      tc.cruise = Random.Range(13f, 21f);
    }
  }

  void BuildBeacon(Transform world) {
    beacon = new GameObject("FareBeacon");
    beacon.transform.SetParent(world);
    var pillar = Cyl(beacon.transform, "Pillar", Vector3.up * 16f,
                     new Vector3(3.2f, 32f, 3.2f), Color.green, false);
    beaconRenderer = pillar.GetComponent<Renderer>();
    beaconRenderer.material = Mat(Color.green, true);
    Cyl(beacon.transform, "Ring", Vector3.up * 0.35f,
        new Vector3(15f, 0.5f, 15f), Color.green, false)
        .GetComponent<Renderer>().material = Mat(Color.green, true);
    passenger = new GameObject("Passenger");
    passenger.transform.SetParent(world);
    var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
    body.transform.SetParent(passenger.transform);
    body.transform.localPosition = Vector3.up * 1.1f;
    body.transform.localScale = new Vector3(0.9f, 1.1f, 0.9f);
    body.GetComponent<Renderer>().material = Mat(new Color(0.2f, 0.45f, 0.95f));
    var bc = body.GetComponent<Collider>(); if (bc) Destroy(bc);
    Box(passenger.transform, "Suitcase", new Vector3(0.85f, 0.45f, 0f),
        new Vector3(0.55f, 0.9f, 0.35f), new Color(0.6f, 0.35f, 0.15f));
    Label(passenger.transform, "TAXI!", Vector3.up * 3.4f, 0.4f, Color.yellow);
  }

  GameObject BuildCar(Color body, bool isTaxi) {
    var car = new GameObject(isTaxi ? "NYC Taxi" : "Traffic");
    Box(car.transform, "Body", new Vector3(0, 0.62f, 0), new Vector3(1.9f, 0.72f, 4.4f), body);
    Box(car.transform, "Hood", new Vector3(0, 0.78f, 1.55f), new Vector3(1.8f, 0.35f, 1.3f), body);
    Box(car.transform, "Cabin", new Vector3(0, 1.28f, -0.25f), new Vector3(1.7f, 0.68f, 2.1f),
        new Color(0.08f, 0.14f, 0.22f));
    Box(car.transform, "BumperF", new Vector3(0, 0.42f, 2.28f), new Vector3(1.95f, 0.32f, 0.22f),
        new Color(0.25f, 0.25f, 0.28f));
    Box(car.transform, "BumperR", new Vector3(0, 0.42f, -2.28f), new Vector3(1.95f, 0.32f, 0.22f),
        new Color(0.25f, 0.25f, 0.28f));
    Box(car.transform, "HeadlightL", new Vector3(-0.62f, 0.72f, 2.21f), new Vector3(0.42f, 0.26f, 0.06f),
        new Color(1f, 0.95f, 0.7f), 0f, false, true);
    Box(car.transform, "HeadlightR", new Vector3(0.62f, 0.72f, 2.21f), new Vector3(0.42f, 0.26f, 0.06f),
        new Color(1f, 0.95f, 0.7f), 0f, false, true);
    Box(car.transform, "TaillightL", new Vector3(-0.62f, 0.72f, -2.21f), new Vector3(0.42f, 0.24f, 0.06f),
        new Color(0.9f, 0.12f, 0.12f), 0f, false, true);
    Box(car.transform, "TaillightR", new Vector3(0.62f, 0.72f, -2.21f), new Vector3(0.42f, 0.24f, 0.06f),
        new Color(0.9f, 0.12f, 0.12f), 0f, false, true);
    string[] wNames = { "WheelFL", "WheelFR", "WheelRL", "WheelRR" };
    Vector3[] wPos = { new Vector3(-0.95f, 0.38f, 1.45f), new Vector3(0.95f, 0.38f, 1.45f),
                       new Vector3(-0.95f, 0.38f, -1.45f), new Vector3(0.95f, 0.38f, -1.45f) };
    for (int i = 0; i < 4; i++) {
      var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
      wheel.name = wNames[i];
      wheel.transform.SetParent(car.transform);
      wheel.transform.localPosition = wPos[i];
      wheel.transform.localScale = new Vector3(0.76f, 0.24f, 0.76f);
      wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
      wheel.GetComponent<Renderer>().material = Mat(new Color(0.08f, 0.08f, 0.08f));
      var wc = wheel.GetComponent<Collider>(); if (wc) Destroy(wc);
    }
    if (isTaxi) {
      Box(car.transform, "RoofSign", new Vector3(0, 1.92f, -0.25f), new Vector3(1.15f, 0.42f, 0.55f),
          Color.white, 0f, false, true);
      for (int i = 0; i < 8; i++) {
        Color cc = i % 2 == 0 ? Color.black : Color.white;
        Box(car.transform, "Checker", new Vector3(-0.97f, 0.62f, -1.75f + i * 0.5f),
            new Vector3(0.04f, 0.34f, 0.5f), cc, 0f, false);
        Box(car.transform, "Checker", new Vector3(0.97f, 0.62f, -1.75f + i * 0.5f),
            new Vector3(0.04f, 0.34f, 0.5f), cc, 0f, false);
      }
      var sign = new GameObject("TaxiText");
      sign.transform.SetParent(car.transform);
      sign.transform.localPosition = new Vector3(0, 1.92f, 0.06f);
      var tm = sign.AddComponent<TextMesh>();
      tm.text = "TAXI"; tm.fontSize = 48; tm.characterSize = 0.16f;
      tm.anchor = TextAnchor.MiddleCenter; tm.color = Color.black;
      var hl = new GameObject("HeadlightBeam");
      hl.transform.SetParent(car.transform);
      hl.transform.localPosition = new Vector3(0f, 1.1f, 2.2f);
      hl.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
      var spot = hl.AddComponent<Light>();
      spot.type = LightType.Spot;
      spot.spotAngle = 52f; spot.range = 65f; spot.intensity = 0f;
      spot.color = new Color(1f, 0.95f, 0.8f);
      // wired to TaxiController.headlight in Start via GetComponentInChildren
    }
    return car;
  }

  // ---------------- HUD ----------------
  Font UiFont() {
    var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    if (!f) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
    return f;
  }

  Text MakeText(Transform parent, string s, Vector2 anchor, Vector2 pivot,
                Vector2 pos, Vector2 size, TextAnchor align, int fontSize, Color color) {
    var g = new GameObject("Text");
    g.transform.SetParent(parent, false);
    var t = g.AddComponent<Text>();
    t.text = s; t.font = UiFont(); t.fontSize = fontSize; t.color = color;
    t.alignment = align; t.raycastTarget = false;
    t.horizontalOverflow = HorizontalWrapMode.Wrap;
    t.verticalOverflow = VerticalWrapMode.Overflow;
    var rt = g.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = anchor;
    rt.pivot = pivot;
    rt.anchoredPosition = pos;
    rt.sizeDelta = size;
    return t;
  }

  GameObject MakePanel(Transform parent, Vector2 anchor, Vector2 pivot,
                       Vector2 pos, Vector2 size, Color color) {
    var g = new GameObject("Panel");
    g.transform.SetParent(parent, false);
    var img = g.AddComponent<Image>();
    img.color = color; img.raycastTarget = false;
    var rt = g.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = anchor;
    rt.pivot = pivot;
    rt.anchoredPosition = pos;
    rt.sizeDelta = size;
    return g;
  }

  GameObject MakeClickButton(Transform parent, string label, Vector2 anchor, Vector2 pivot,
                             Vector2 pos, Vector2 size, int fontSize, Color bg,
                             System.Action onClick) {
    var g = new GameObject("Btn:" + label);
    g.transform.SetParent(parent, false);
    g.AddComponent<Image>().color = bg;
    var btn = g.AddComponent<Button>();
    btn.onClick.AddListener(() => onClick());
    var rt = g.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = anchor;
    rt.pivot = pivot;
    rt.anchoredPosition = pos;
    rt.sizeDelta = size;
    var t = MakeText(g.transform, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                     Vector2.zero, size, TextAnchor.MiddleCenter, fontSize, Color.white);
    t.rectTransform.anchorMin = Vector2.zero;
    t.rectTransform.anchorMax = Vector2.one;
    t.rectTransform.sizeDelta = Vector2.zero;
    t.rectTransform.anchoredPosition = Vector2.zero;
    return g;
  }

  // Big hold-to-drive touch button. PointerExit also clears, so a finger
  // sliding off never leaves the gas stuck on.
  void MakeHoldButton(Transform parent, string label, bool rightSide, Vector2 pos,
                      System.Action<bool> onHold) {
    var g = new GameObject("Hold:" + label);
    g.transform.SetParent(parent, false);
    g.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
    g.AddComponent<Button>();
    var rt = g.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = new Vector2(rightSide ? 1f : 0f, 0f);
    rt.pivot = new Vector2(rightSide ? 1f : 0f, 0f);
    rt.anchoredPosition = pos;
    rt.sizeDelta = new Vector2(148f, 118f); // big phone tap target
    var t = MakeText(g.transform, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                     Vector2.zero, new Vector2(148f, 118f), TextAnchor.MiddleCenter, 34, Color.white);
    t.rectTransform.anchorMin = Vector2.zero;
    t.rectTransform.anchorMax = Vector2.one;
    t.rectTransform.sizeDelta = Vector2.zero;
    t.rectTransform.anchoredPosition = Vector2.zero;
    var trigger = g.AddComponent<EventTrigger>();
    var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
    down.callback.AddListener(_ => onHold(true)); trigger.triggers.Add(down);
    var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
    up.callback.AddListener(_ => onHold(false)); trigger.triggers.Add(up);
    var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
    exit.callback.AddListener(_ => onHold(false)); trigger.triggers.Add(exit);
  }

  RectTransform MakeDot(Transform parent, Color c, float size) {
    var g = new GameObject("Dot");
    g.transform.SetParent(parent, false);
    var img = g.AddComponent<Image>();
    img.color = c; img.raycastTarget = false;
    var rt = g.GetComponent<RectTransform>();
    rt.sizeDelta = new Vector2(size, size);
    return rt;
  }

  void BuildHud() {
    var canvasGo = new GameObject("HUD");
    var canvas = canvasGo.AddComponent<Canvas>();
    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
    var scaler = canvasGo.AddComponent<CanvasScaler>();
    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
    scaler.referenceResolution = new Vector2(1280f, 720f);
    scaler.matchWidthOrHeight = 0.5f;
    canvasGo.AddComponent<GraphicRaycaster>();
    if (!EventSystem.current) {
      var es = new GameObject("EventSystem");
      es.AddComponent<EventSystem>();
      es.AddComponent<StandaloneInputModule>();
    }
    Transform root = canvasGo.transform;

    // --- in-game HUD (hidden until START) ---
    hudRoot = new GameObject("HudRoot");
    hudRoot.transform.SetParent(root, false);
    var hudRt = hudRoot.AddComponent<RectTransform>();
    hudRt.anchorMin = Vector2.zero; hudRt.anchorMax = Vector2.one;
    hudRt.sizeDelta = Vector2.zero; hudRt.anchoredPosition = Vector2.zero;

    var leftPanel = MakePanel(hudRoot.transform, new Vector2(0, 1), new Vector2(0, 1),
                              new Vector2(14, -14), new Vector2(300, 104),
                              new Color(0f, 0f, 0f, 0.45f));
    hud = MakeText(leftPanel.transform, "", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -10), new Vector2(280, 92),
                   TextAnchor.UpperLeft, 27, Color.white);

    var farePanel = MakePanel(hudRoot.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                              new Vector2(0, -14), new Vector2(560, 64),
                              new Color(0f, 0f, 0f, 0.5f));
    fareText = MakeText(farePanel.transform, "", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(545, 58),
                        TextAnchor.MiddleCenter, 25, new Color(1f, 0.92f, 0.55f));

    toastText = MakeText(hudRoot.transform, "", new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f),
                         Vector2.zero, new Vector2(700, 60),
                         TextAnchor.MiddleCenter, 36, Color.green);

    // minimap top-right: yellow = you, green/gold = fare target
    var map = MakePanel(hudRoot.transform, new Vector2(1, 1), new Vector2(1, 1),
                        new Vector2(-14, -14), new Vector2(232, 152),
                        new Color(0.05f, 0.12f, 0.2f, 0.72f));
    MakeText(map.transform, "USA", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(8, -4), new Vector2(80, 24), TextAnchor.UpperLeft, 17,
             new Color(1f, 1f, 1f, 0.75f));
    mapTarget = MakeDot(map.transform, Color.green, 11f);
    mapDot = MakeDot(map.transform, Color.yellow, 11f);

    // ★ MORE+ under the minimap
    MakeClickButton(hudRoot.transform, "★ MORE+", new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-14, -178), new Vector2(150, 56), 26,
                    new Color(0.12f, 0.35f, 0.75f, 0.92f),
                    () => morePanel.SetActive(!morePanel.activeSelf));
    MakeClickButton(hudRoot.transform, "❚❚", new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-176, -178), new Vector2(64, 56), 24,
                    new Color(0f, 0f, 0f, 0.55f), TogglePause);

    morePanel = MakePanel(hudRoot.transform, new Vector2(1, 1), new Vector2(1, 1),
                          new Vector2(-14, -246), new Vector2(300, 330),
                          new Color(0.05f, 0.08f, 0.14f, 0.92f));
    MakeText(morePanel.transform, "★ MORE+", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -8), new Vector2(280, 36), TextAnchor.MiddleCenter, 27, Color.white);
    MakeClickButton(morePanel.transform, "📷 Camera (C)", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(0, -52), new Vector2(264, 52), 24,
                    new Color(0.2f, 0.2f, 0.28f, 0.95f), () => chase.ToggleMode());
    MakeClickButton(morePanel.transform, "🌗 Day / Night", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(0, -112), new Vector2(264, 52), 24,
                    new Color(0.2f, 0.2f, 0.28f, 0.95f), ToggleDayNight);
    MakeClickButton(morePanel.transform, "⟲ Reset taxi (R)", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(0, -172), new Vector2(264, 52), 24,
                    new Color(0.2f, 0.2f, 0.28f, 0.95f), ResetTaxi);
    MakeClickButton(morePanel.transform, "⏸ Pause (P)", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(0, -232), new Vector2(264, 52), 24,
                    new Color(0.2f, 0.2f, 0.28f, 0.95f), TogglePause);
    MakeText(morePanel.transform, "WASD drive · Shift turbo\nSpace brake · follow the beacon",
             new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8),
             new Vector2(280, 44), TextAnchor.MiddleCenter, 19,
             new Color(1f, 1f, 1f, 0.8f));
    morePanel.SetActive(false);

    pauseLabel = MakeText(hudRoot.transform, "⏸ PAUSED — tap ❚❚ or press P",
                          new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero,
                          new Vector2(700, 60), TextAnchor.MiddleCenter, 38, Color.white)
                          .gameObject;
    pauseLabel.SetActive(false);

    // big touch controls: steer bottom-left, pedals bottom-right
    MakeHoldButton(hudRoot.transform, "◀", false, new Vector2(18, 18), v => taxi.leftHeld = v);
    MakeHoldButton(hudRoot.transform, "▶", false, new Vector2(182, 18), v => taxi.rightHeld = v);
    MakeHoldButton(hudRoot.transform, "BRAKE", true, new Vector2(-182, 18), v => taxi.brakeHeld = v);
    MakeHoldButton(hudRoot.transform, "GAS", true, new Vector2(-18, 18), v => taxi.gasHeld = v);
    hudRoot.SetActive(false);

    // --- start screen ---
    startRoot = new GameObject("StartRoot");
    startRoot.transform.SetParent(root, false);
    var sRt = startRoot.AddComponent<RectTransform>();
    sRt.anchorMin = Vector2.zero; sRt.anchorMax = Vector2.one;
    sRt.sizeDelta = Vector2.zero; sRt.anchoredPosition = Vector2.zero;
    MakePanel(startRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
              Vector2.zero, new Vector2(1280, 720), new Color(0.02f, 0.06f, 0.14f, 0.62f));
    MakeText(startRoot.transform, "🚕 SCALED AMERICA\nROAD TRIP",
             new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.5f), Vector2.zero,
             new Vector2(900, 170), TextAnchor.MiddleCenter, 64, Color.white);
    MakeText(startRoot.transform,
             "Unity version by Max Tempelman (@max_111403)\n122 real cities · coast-to-coast fares · Canada & Mexico",
             new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero,
             new Vector2(900, 80), TextAnchor.MiddleCenter, 27,
             new Color(1f, 0.92f, 0.55f));
    MakeClickButton(startRoot.transform, "▶  START DRIVING",
                    new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(420, 96), 38, new Color(0.1f, 0.65f, 0.25f, 0.97f), StartDriving);
    MakeText(startRoot.transform,
             "WASD / arrows drive · Shift turbo · Space brake · C camera · P pause\nPhone: hold the big GAS / BRAKE / ◀ ▶ buttons. Follow the beacon to your fare!",
             new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.5f), Vector2.zero,
             new Vector2(980, 80), TextAnchor.MiddleCenter, 23,
             new Color(1f, 1f, 1f, 0.9f));
  }

  void StartDriving() {
    started = true;
    startRoot.SetActive(false);
    hudRoot.SetActive(true);
    taxi.canDrive = true;
    ShowToast("Pick up your fare in " + CityData.Cities[fareFrom].n + "!");
  }

  void TogglePause() {
    if (!started) return;
    paused = !paused;
    Time.timeScale = paused ? 0f : 1f;
    pauseLabel.SetActive(paused);
  }

  void ToggleDayNight() {
    // jump to the opposite half of the cycle
    dayT = (dayT > 0.05f && dayT < 0.55f) ? 0.78f : 0.32f;
    freezeDay = false;
  }

  void ResetTaxi() {
    int near = NearestCity(taxi.transform.position);
    Vector3 p = cityGroupPos[near];
    taxi.ResetTo(p + new Vector3(24f, 0.18f, 0f), -90f);
    chase.SnapBehind();
    ShowToast("Back in " + CityData.Cities[near].n);
  }

  void ShowToast(string msg) {
    if (toastText) toastText.text = msg;
    toastT = 3.2f;
  }

  // ---------------- fare loop ----------------
  void NewFare() {
    fareFrom = NearestCity(taxi.transform.position);
    // prefer a destination a real drive away, not always coast-to-coast
    for (int tries = 0; tries < 24; tries++) {
      fareTo = Random.Range(0, CityData.Cities.Length);
      float d = Vector3.Distance(cityGroupPos[fareFrom], cityGroupPos[fareTo]);
      if (fareTo != fareFrom && d > 90f && d < 900f) break;
    }
    if (fareTo == fareFrom) fareTo = (fareFrom + 1) % CityData.Cities.Length;
    float tripDist = Vector3.Distance(cityGroupPos[fareFrom], cityGroupPos[fareTo]);
    farePay = Mathf.RoundToInt(40f + tripDist * 0.7f);
    farePar = tripDist / 34f + 25f; // generous par time for a tip
    fareTimer = 0f;
    hasPassenger = false;
  }

  Vector3 BeaconPoint(int cityIdx) {
    return cityGroupPos[cityIdx] + new Vector3(20f, 0f, 0f); // east edge, clear of buildings
  }

  void UpdateBeacon() {
    int target = hasPassenger ? fareTo : fareFrom;
    beaconPos = BeaconPoint(target);
    beacon.transform.position = beaconPos;
    var c = hasPassenger ? new Color(1f, 0.75f, 0.1f) : Color.green;
    beaconRenderer.material = Mat(c, true);
    foreach (var r in beacon.GetComponentsInChildren<Renderer>()) r.material = Mat(c, true);
    passenger.SetActive(!hasPassenger);
    passenger.transform.position = beaconPos + new Vector3(3.5f, 0.18f, 0f);
    passenger.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
  }

  int NearestCity(Vector3 p) {
    int best = 0; float bd = 1e12f;
    for (int i = 0; i < cityGroupPos.Count; i++) {
      float d = (p - cityGroupPos[i]).sqrMagnitude;
      if (d < bd) { bd = d; best = i; }
    }
    return best;
  }

  string Compass(Vector3 to) {
    float ang = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
    float rel = Mathf.DeltaAngle(taxi.transform.eulerAngles.y, ang);
    if (Mathf.Abs(rel) < 25f) return "⬆ ahead";
    if (rel > 155f || rel < -155f) return "⬇ behind you";
    return rel > 0f ? "➡ to your right" : "⬅ to your left";
  }

  void Update() {
    if (!taxi) return;
    if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)) TogglePause();
    if (started && Input.GetKeyDown(KeyCode.R)) ResetTaxi();
    if (!started && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
      StartDriving();
    if (paused) return;

    // day/night cycle (~6 min), headlights at night
    if (!freezeDay) dayT = (dayT + Time.deltaTime / 360f) % 1f;
    float sunA = dayT * 360f - 90f;
    sun.transform.rotation = Quaternion.Euler(sunA, -30f, 0f);
    float daylight = Mathf.Clamp01(Mathf.Sin(dayT * Mathf.PI * 2f) * 1.7f + 0.3f);
    sun.intensity = 0.12f + daylight * 1.1f;
    RenderSettings.ambientLight = Color.Lerp(new Color(0.14f, 0.16f, 0.28f),
                                             new Color(0.55f, 0.6f, 0.7f), daylight);
    var sky = Color.Lerp(new Color(0.03f, 0.05f, 0.14f), new Color(0.45f, 0.7f, 0.95f), daylight);
    Camera.main.backgroundColor = sky;
    RenderSettings.fogColor = sky;
    if (taxi.headlight) taxi.headlight.intensity = daylight < 0.45f ? 2.4f : 0f;

    // distance-cull city detail (labels/buildings) for WebGL perf
    cullT -= Time.deltaTime;
    if (cullT <= 0f) {
      cullT = 0.6f;
      Vector3 tp = taxi.transform.position;
      for (int i = 0; i < cityGroups.Count; i++) {
        float d2 = (tp - cityGroupPos[i]).sqrMagnitude;
        bool show = d2 < 950f * 950f;
        if (cityGroups[i].activeSelf != show) cityGroups[i].SetActive(show);
      }
    }

    if (!started) return;

    // beacon pulse + passenger wave bob
    float pulse = 1f + Mathf.Sin(Time.time * 3.2f) * 0.12f;
    beacon.transform.localScale = new Vector3(pulse, 1f, pulse);
    if (passenger.activeSelf)
      passenger.transform.position = beaconPos + new Vector3(3.5f, 0.18f + Mathf.Abs(Mathf.Sin(Time.time * 4f)) * 0.35f, 0f);

    // fare state machine: pickup -> dropoff -> pay (+speed tip) -> next fare
    fareTimer += Time.deltaTime;
    float dist = Vector3.Distance(taxi.transform.position, beaconPos);
    if (dist < 17f && taxi.Mph < 7f) {
      if (!hasPassenger) {
        hasPassenger = true;
        fareTimer = 0f;
        ShowToast("Passenger in! → " + CityData.Cities[fareTo].n + ", " + CityData.Cities[fareTo].s);
        UpdateBeacon();
      } else {
        int tip = fareTimer < farePar
          ? Mathf.RoundToInt(farePay * 0.5f * (1f - fareTimer / farePar)) : 0;
        cash += farePay + tip;
        trips++;
        PlayerPrefs.SetInt("sart_cash", cash);
        PlayerPrefs.SetInt("sart_trips", trips);
        PlayerPrefs.Save();
        ShowToast("Delivered! +$" + farePay + (tip > 0 ? " + $" + tip + " tip 🎉" : ""));
        NewFare();
        UpdateBeacon();
      }
    }

    if (toastT > 0f) {
      toastT -= Time.deltaTime;
      if (toastT <= 0f && toastText) toastText.text = "";
    }

    hudT -= Time.deltaTime;
    if (hudT <= 0f) {
      hudT = 0.12f;
      string near = CityData.Cities[NearestCity(taxi.transform.position)].n;
      hud.text = "$" + cash + "    " + Mathf.RoundToInt(taxi.Mph) + " MPH\n" +
                 "📍 " + near + "\n🚕 " + trips + " trips done";
      Vector3 to = beaconPos - taxi.transform.position;
      int target = hasPassenger ? fareTo : fareFrom;
      fareText.text = (hasPassenger ? "🏁 Drop off: " : "🧍 Pick up: ") +
                      CityData.Cities[target].n + ", " + CityData.Cities[target].s +
                      " · " + Mathf.RoundToInt(dist) + " mi · " + Compass(to) +
                      (hasPassenger ? " · pays $" + farePay : "");
      // minimap: world x -1000..1000, z -700..700 -> panel 232x152
      mapDot.anchoredPosition = new Vector2(
        Mathf.Clamp(taxi.transform.position.x / 1000f, -1f, 1f) * 108f,
        Mathf.Clamp(taxi.transform.position.z / 700f, -1f, 1f) * 68f);
      mapTarget.anchoredPosition = new Vector2(
        Mathf.Clamp(beaconPos.x / 1000f, -1f, 1f) * 108f,
        Mathf.Clamp(beaconPos.z / 700f, -1f, 1f) * 68f);
      mapTarget.GetComponent<Image>().color =
        hasPassenger ? new Color(1f, 0.75f, 0.1f) : Color.green;
    }
  }
}

public class Billboard : MonoBehaviour {
  void LateUpdate() { if (Camera.main) transform.rotation = Camera.main.transform.rotation; }
}
