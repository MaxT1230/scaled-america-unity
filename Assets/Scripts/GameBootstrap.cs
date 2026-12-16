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
  static Material litTemplate, unlitTemplate;
  // ROOT CAUSE of the blue screen (2026-12-16, deep debug): Unity
  // engine-code stripping. The scene contained only a Camera +
  // this script, and the code never referenced MeshFilter,
  // BoxCollider or SphereCollider by type, so the stripper removed
  // those classes from the WebGL build. GameObject.CreatePrimitive
  // then produced renderers with no mesh attached: simulation, HUD
  // and UI worked, every 3D object drew nothing, only the camera
  // background showed. Unity's CreatePrimitive docs warn about
  // exactly this and recommend declaring fields of these types.
  // (Shaders shipping was necessary but not sufficient.) Extra
  // insurance: Assets/link.xml, stripEngineCode=false in the
  // editor setup, and mesh objects in the scene itself.
  MeshFilter keepMeshFilter; MeshRenderer keepMeshRenderer;
  BoxCollider keepBoxCollider; SphereCollider keepSphereCollider;
  CapsuleCollider keepCapsuleCollider; TextMesh keepTextMesh;

  TaxiController taxi; ChaseCamera chase; Light sun;
  Text hud, fareText, toastText, subToastText;
  // Sites-version UI parity fields (dark navy plates, gold trim)
  Text cityText, cashText, speedText, gearText, wxText, radioText, clockText;
  Text streetText, destKind, destName, destTimer, offerRoute, offerMeta;
  Text logStats, pauseStats, soundHudText, debugText;
  int debugRendererCount, debugMeshCount; float debugCountT;
  string debugCounts = "";
  Renderer diagRed, diagGreen, diagMagenta, diagCyan, taxiBodyRenderer;
  Camera gameCam; // ROUND 4: fresh code-created camera (scene cam destroyed)
  RenderTexture probeRT; Texture2D probeTex;
  string debugVisibleNames = "", debugProbe = "rtProbe pending";
  RectTransform mapDot, mapTarget, bigMapDot, bigMapTarget, destArrow;
  RectTransform fuelFill, boostFill, dmgFill;
  GameObject hudRoot, startRoot, morePanel, pauseLabel, offerPanel;
  GameObject logPanel, mapOverlay, garagePanel, pauseOverlay, photoFlash;
  bool offerPending;
  float fuel = 100f, boost = 100f, damage = 0f, flashT;
  int radioIdx;
  static readonly string[] RadioNames = {
    "♪ RADIO OFF", "♪ 101.1 CITY FM", "♪ HIGHWAY GOLD", "♪ ROUTE 66 RADIO", "♪ COAST TO COAST" };
  static readonly Color PlateCol = new Color(0.031f, 0.071f, 0.133f, 0.82f);
  static readonly Color GoldCol = new Color(1f, 0.776f, 0.102f, 1f);
  static readonly Color GoldText = new Color(1f, 0.851f, 0.302f, 1f);
  static readonly Color MutedText = new Color(0.624f, 0.706f, 0.784f, 1f);
  static readonly Color InkText = new Color(0.098f, 0.063f, 0.016f, 1f);
  GameObject beacon, passenger;
  Renderer beaconRenderer;
  int cash, trips, fareFrom = -1, fareTo = -1, farePay;
  bool hasPassenger, started, paused, muted, audioReady;
  // Game clock in minutes since midnight. Max's scale: 1 real minute
  // = 1 game hour, so the clock advances 1 game minute per real second
  // and a full day/night cycle takes 24 real minutes.
  float clockMinutes = 9f * 60f;
  float fareTimer, farePar, fareMiles, toastT, cullT, hudT;
  Vector3 beaconPos;
  readonly List<Vector3> roadSegA = new List<Vector3>();
  readonly List<Vector3> roadSegB = new List<Vector3>();
  static Material windowMat;
  AudioSource engineSrc, sfxSrc;
  AudioClip pickupClip, dropoffClip, clickClip;
  Text soundBtnText;

  // Template materials live in Assets/Resources (always shipped,
  // shader referenced by an asset); every runtime material is a
  // clone of a template. Never Shader.Find an unreferenced shader:
  // it gets stripped from the WebGL build.
  static Material Template(bool unlit) {
    var t = unlit ? unlitTemplate : litTemplate;
    if (t) return t;
    t = Resources.Load<Material>(unlit ? "UnlitTemplate" : "LitTemplate");
    if (!t) { // last resort: a primitive's built-in default material
      var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
      t = probe.GetComponent<Renderer>().sharedMaterial;
      Destroy(probe);
    }
    if (unlit) unlitTemplate = t; else litTemplate = t;
    return t;
  }

  static Material Mat(Color c, bool unlit = false) {
    if (!unlit && matCache.TryGetValue(c, out var cached)) return cached;
    var m = new Material(Template(unlit));
    m.color = c;
    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
    // DIAG hardening (round 3): force opaque render state so a
    // hand-written template can never blend/ZWrite the world away.
    if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
    if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 1f);
    if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", 0f);
    if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
    m.DisableKeyword("_ALPHATEST_ON");
    m.DisableKeyword("_ALPHABLEND_ON");
    m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
    m.renderQueue = 2000;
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
    r.enabled = true;
    r.allowOcclusionWhenDynamic = false;
    r.material = Mat(c, unlit);
    r.shadowCastingMode = castShadow
      ? UnityEngine.Rendering.ShadowCastingMode.On
      : UnityEngine.Rendering.ShadowCastingMode.Off;
    return g;
  }

  static GameObject BoxMat(Transform parent, string name, Vector3 pos, Vector3 scale, Material m) {
    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
    g.name = name;
    var col = g.GetComponent<Collider>(); if (col) Destroy(col);
    g.transform.SetParent(parent);
    g.transform.position = pos;
    g.transform.localScale = scale;
    var r = g.GetComponent<Renderer>();
    r.enabled = true;
    r.allowOcclusionWhenDynamic = false;
    r.material = m;
    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
    r.enabled = true;
    r.allowOcclusionWhenDynamic = false;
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
    var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    if (font) {
      tm.font = font;
      var lr = g.GetComponent<MeshRenderer>();
      if (lr && font.material) lr.material = font.material;
    }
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
    QualitySettings.shadowDistance = 520f;
    // DIAG (round 3): AA + shadows OFF until 3D rendering is
    // verified on itch; both are suspects, neither is needed yet.
    QualitySettings.antiAliasing = 0;
    QualitySettings.shadows = ShadowQuality.Disable;

    // --- light / sky / fog ---
    sun = new GameObject("Sun").AddComponent<Light>();
    sun.type = LightType.Directional;
    sun.intensity = 1.2f;
    sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
    sun.shadows = LightShadows.None; // DIAG: was Soft, restore later
    sun.shadowStrength = 0.55f;
    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
    RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.7f);
    RenderSettings.fog = false; // DIAG: fog OFF until verified
    RenderSettings.fogMode = FogMode.Linear;
    RenderSettings.fogStartDistance = 1500f;
    RenderSettings.fogEndDistance = 7500f;
    var cam = MakeFreshCamera();

    muted = PlayerPrefs.GetInt("sart_muted", 0) == 1;
    windowMat = Mat(new Color(0.25f, 0.3f, 0.38f), true); // lit warm at night
    var world = new GameObject("World").transform;
    BuildGround(world);
    BuildCities(world);
    BuildRoads(world);
    BuildLandmarks(world);

    // --- player NYC taxi first, so traffic knows who to brake for ---
    var taxiGo = BuildCar(new Color(1f, 0.78f, 0.05f), true);
    Vector3 nyc = cityPos["New York City"];
    taxiGo.transform.position = nyc + new Vector3(-58f, 0.18f, 0f); // west edge of the NYC pad
    taxiGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // facing east into the city
    taxiBodyRenderer = taxiGo.GetComponentInChildren<Renderer>();
    taxi = taxiGo.AddComponent<TaxiController>();
    taxi.headlight = taxiGo.GetComponentInChildren<Light>();
    TrafficCar.player = taxiGo.transform;
    chase = cam.gameObject.AddComponent<ChaseCamera>();
    chase.target = taxiGo.transform;
    chase.SnapBehind();

    BuildDiagTests(cam, nyc);
    BuildTraffic(world);
    BuildBeacon(world);
    BuildHud();
    NewFare();
    UpdateBeacon();
  }

  // ROUND 4: the scene is hand-written YAML and its camera drew
  // nothing despite sane readbacks (red cam-cube isVisible yet zero
  // red pixels, green in-frustum yet isVisible False). Replace it
  // with a camera created entirely in code; disable+untag+destroy
  // the scene camera so Camera.main resolves to the fresh one and
  // only one AudioListener exists.
  Camera MakeFreshCamera() {
    var old = Camera.main;
    var go = new GameObject("FreshMainCamera");
    go.tag = "MainCamera";
    var cam = go.AddComponent<Camera>();
    go.AddComponent<AudioListener>();
    cam.backgroundColor = new Color(0.45f, 0.7f, 0.95f);
    cam.clearFlags = CameraClearFlags.SolidColor;
    cam.nearClipPlane = 0.3f;
    cam.farClipPlane = 14000f;
    cam.fieldOfView = 60f;
    cam.cullingMask = ~0;
    cam.useOcclusionCulling = false;
    cam.renderingPath = RenderingPath.Forward;
    cam.allowHDR = false;
    cam.allowMSAA = false;
    cam.depth = 0f;
    cam.rect = new Rect(0f, 0f, 1f, 1f);
    cam.targetTexture = null;
    cam.enabled = true;
    if (old && old != cam) {
      old.enabled = false;
      old.gameObject.tag = "Untagged";
      Destroy(old.gameObject);
    }
    gameCam = cam;
    return cam;
  }

  // ROUND 4 render probe: draw the fresh camera into a 64x64 RT and
  // read pixels back. Separates "camera renders nothing" (RT all
  // sky-blue) from "canvas/compositor covers it" (RT has red/world
  // but screen is blue). Red cam-cube should make center red.
  void RunRenderProbe() {
    var cm = gameCam ? gameCam : Camera.main;
    if (!cm) { debugProbe = "rtProbe noCam"; return; }
    if (!probeRT) {
      probeRT = new RenderTexture(64, 64, 24);
      probeRT.Create();
      probeTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
    }
    var prevActive = RenderTexture.active;
    cm.targetTexture = probeRT;
    cm.Render();
    cm.targetTexture = null;
    RenderTexture.active = probeRT;
    probeTex.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
    probeTex.Apply();
    RenderTexture.active = prevActive;
    System.Func<int, int, string> px = (x, y) => {
      var c = probeTex.GetPixel(x, y);
      return "(" + Mathf.RoundToInt(c.r * 255f) + "," +
        Mathf.RoundToInt(c.g * 255f) + "," + Mathf.RoundToInt(c.b * 255f) + ")";
    };
    debugProbe = "rtProbe C" + px(32, 32) + " L" + px(8, 32) +
      " R" + px(56, 32) + " T" + px(32, 56) + " B" + px(32, 8);
  }

  // DIAG round 3: pipeline bisect objects. RED = camera-parented
  // unlit cube (must fill center screen if camera+mesh+material
  // work at all). GREEN = world cube via Mat() unlit. MAGENTA =
  // world cube with primitive DEFAULT material untouched. CYAN =
  // code-built mesh + Mat() unlit. Remove once world renders.
  void BuildDiagTests(Camera cam, Vector3 nyc) {
    var red = GameObject.CreatePrimitive(PrimitiveType.Cube);
    red.name = "DIAG-RED-cam";
    var rc = red.GetComponent<Collider>(); if (rc) Destroy(rc);
    red.transform.SetParent(cam.transform, false);
    red.transform.localPosition = new Vector3(0f, 0f, 15f);
    red.transform.localScale = Vector3.one * 3f;
    diagRed = red.GetComponent<Renderer>();
    diagRed.material = Mat(Color.red, true);
    diagRed.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    diagRed.receiveShadows = false;

    var green = Box(null, "DIAG-GREEN-world", nyc + new Vector3(-28f, 5f, -14f),
                    Vector3.one * 8f, Color.green, 0f, false, true);
    diagGreen = green.GetComponent<Renderer>();

    var mag = GameObject.CreatePrimitive(PrimitiveType.Cube);
    mag.name = "DIAG-MAGENTA-default";
    var mc = mag.GetComponent<Collider>(); if (mc) Destroy(mc);
    mag.transform.position = nyc + new Vector3(-28f, 5f, 14f);
    mag.transform.localScale = Vector3.one * 8f;
    diagMagenta = mag.GetComponent<Renderer>(); // default material untouched
    diagMagenta.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    diagMagenta.receiveShadows = false;

    var cyan = new GameObject("DIAG-CYAN-codemesh");
    cyan.transform.position = nyc + new Vector3(-8f, 5f, 0f);
    cyan.transform.localScale = Vector3.one * 8f;
    var mf = cyan.AddComponent<MeshFilter>();
    var mesh = new Mesh();
    mesh.vertices = new[] {
      new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f),
      new Vector3(0.5f, -0.5f, 0.5f), new Vector3(-0.5f, -0.5f, 0.5f),
      new Vector3(0f, 0.5f, 0f) };
    mesh.triangles = new[] {
      0, 4, 1, 1, 4, 2, 2, 4, 3, 3, 4, 0, 0, 1, 2, 0, 2, 3 };
    mesh.RecalculateNormals(); mesh.RecalculateBounds();
    mf.sharedMesh = mesh;
    diagCyan = cyan.AddComponent<MeshRenderer>();
    diagCyan.material = Mat(Color.cyan, true);
    diagCyan.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    diagCyan.receiveShadows = false;
  }

  void BuildGround(Transform world) {
    // Ground/biome/lake layout scaled x60 with city positions, so the
    // relative geography is unchanged at 34 units per mile.
    var ocean = new Color(0.1f, 0.35f, 0.65f);
    Box(world, "Ocean", new Vector3(-CityData.WorldOffset.x, -1.2f, -CityData.WorldOffset.z), new Vector3(156000, 1, 102000), ocean, 0f, false);
    Box(world, "Canada", new Vector3(-2400 - CityData.WorldOffset.x, -0.5f, 38400 - CityData.WorldOffset.z), new Vector3(114000, 1, 15600), new Color(0.62f, 0.72f, 0.6f), 0f, false);
    Box(world, "Mexico", new Vector3(-25800 - CityData.WorldOffset.x, -0.5f, -38400 - CityData.WorldOffset.z), new Vector3(58800, 1, 15600), new Color(0.82f, 0.68f, 0.42f), 0f, false);
    Box(world, "USA", new Vector3(-2400 - CityData.WorldOffset.x, -0.55f, -CityData.WorldOffset.z), new Vector3(111000, 1, 64800), new Color(0.35f, 0.62f, 0.32f), 0f, false);
    Box(world, "DesertWest", new Vector3(-37200 - CityData.WorldOffset.x, -0.45f, -3600 - CityData.WorldOffset.z), new Vector3(31200, 1, 31200), new Color(0.85f, 0.72f, 0.45f), 0f, false);
    Box(world, "Plains", new Vector3(-10800 - CityData.WorldOffset.x, -0.47f, 3600 - CityData.WorldOffset.z), new Vector3(37200, 1, 33600), new Color(0.55f, 0.68f, 0.35f), 0f, false);
    Box(world, "Florida", new Vector3(33900 - CityData.WorldOffset.x, -0.45f, -21600 - CityData.WorldOffset.z), new Vector3(5700, 1, 19800), new Color(0.4f, 0.7f, 0.35f), -12f, false);
    // Great Lakes (real lat/lon centres), tops below city pads/roads
    float[,] lakes = { { 47f, -88f, 9000, 4200 }, { 44f, -87f, 4200, 7800 }, { 44.5f, -82.5f, 5400, 6600 },
                       { 42.2f, -81f, 7200, 2700 }, { 43.6f, -77.8f, 6600, 2400 } };
    for (int i = 0; i < lakes.GetLength(0); i++) {
      Vector3 p = CityData.Proj(lakes[i, 0], lakes[i, 1]);
      Box(world, "GreatLake", p + Vector3.up * -0.45f,
          new Vector3(lakes[i, 2], 1f, lakes[i, 3]), ocean, i * 18f, false);
    }
    // Rockies + Appalachians: angular peaks, no cone primitive in Unity.
    // Footprints scale with the map; heights scale less so peaks read
    // as mountains, not walls.
    for (int i = 0; i < 46; i++) {
      float lat = Random.Range(33f, 48f), lon = Random.Range(-114f, -104f);
      Vector3 p = CityData.Proj(lat, lon);
      float h = Random.Range(60f, 140f);
      Box(world, "Rocky", p + Vector3.up * (h / 2f - 4f),
          new Vector3(Random.Range(260f, 460f), h, Random.Range(260f, 460f)),
          new Color(0.5f, 0.48f, 0.5f), Random.Range(0f, 45f));
      Box(world, "Snowcap", p + Vector3.up * (h - 8f),
          new Vector3(200f, 26f, 200f), Color.white, Random.Range(0f, 45f));
    }
    for (int i = 0; i < 30; i++) {
      float lat = Random.Range(34f, 44f), lon = Random.Range(-84f, -74f);
      Vector3 p = CityData.Proj(lat, lon);
      float h = Random.Range(30f, 68f);
      Box(world, "Appalachian", p + Vector3.up * (h / 2f - 4f),
          new Vector3(Random.Range(300f, 520f), h, Random.Range(300f, 520f)),
          new Color(0.25f, 0.5f, 0.28f), Random.Range(0f, 45f));
    }
    Label(world, "CANADA", CityData.Proj(52f, -100f) + Vector3.up * 420f, 7f, Color.white);
    Label(world, "MEXICO", CityData.Proj(25f, -103f) + Vector3.up * 420f, 7f, Color.white);
    Label(world, "UNITED STATES", CityData.Proj(39f, -98f) + Vector3.up * 560f, 8f,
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
      Box(city.transform, "Pad", p + Vector3.up * 0.06f, new Vector3(150, 0.12f, 150),
          new Color(0.55f, 0.55f, 0.58f), 0f, false);
      // street grid lines on the pad
      for (int s = -1; s <= 1; s++) {
        Box(city.transform, "Street", p + new Vector3(s * 38f, 0.14f, 0),
            new Vector3(5f, 0.04f, 150f), new Color(0.2f, 0.2f, 0.22f), 0f, false);
        Box(city.transform, "Street", p + new Vector3(0, 0.14f, s * 38f),
            new Vector3(150f, 0.04f, 5f), new Color(0.2f, 0.2f, 0.22f), 0f, false);
      }
      int blocks = Mathf.Clamp(Mathf.RoundToInt(4 + c.pop * 1.6f), 4, 26);
      for (int i = 0; i < blocks; i++) {
        // keep the street grid clear so the taxi can drive through:
        // centre cross streets and the +/-38 grid lines stay open
        float bx, bz;
        do { bx = Random.Range(-64f, 64f); bz = Random.Range(-64f, 64f); }
        while (Mathf.Abs(bx) < 10f || Mathf.Abs(bz) < 10f ||
               Mathf.Abs(Mathf.Abs(bx) - 38f) < 9f || Mathf.Abs(Mathf.Abs(bz) - 38f) < 9f);
        float h = Random.Range(9f, Mathf.Min(88f, 18f + c.pop * 5.5f));
        float fp = Random.Range(7f, 13f);
        float shade = Random.Range(0.45f, 0.9f);
        var col = new Color(shade, shade * Random.Range(0.85f, 1f), shade * Random.Range(0.9f, 1.1f));
        if (Random.value < 0.18f) col = new Color(0.75f, 0.55f, 0.4f); // brick
        Box(city.transform, "Building", p + new Vector3(bx, h / 2f, bz),
            new Vector3(fp, h, fp), col);
        if (h > 26f) // window strip, shared material, glows warm at night
          BoxMat(city.transform, "Windows",
                 p + new Vector3(bx, h * 0.55f, bz + fp / 2f + 0.08f),
                 new Vector3(fp * 0.72f, h * 0.62f, 0.14f), windowMat);
      }
      Label(city.transform, c.n, p + Vector3.up * (100f + c.pop * 2.2f), 1.5f, Color.white);
    }
  }

  void BuildRoads(Transform world) {
    var roads = new GameObject("Roads").transform;
    roads.SetParent(world);
    int idx = 0;
    foreach (var r in CityData.Roads) {
      if (!cityPos.ContainsKey(r.a) || !cityPos.ContainsKey(r.b)) continue;
      Vector3 a = cityPos[r.a], b = cityPos[r.b];
      roadSegA.Add(a); roadSegB.Add(b); // for offroad detection
      Vector3 mid = (a + b) / 2f;
      // extend past both city centres so roads run continuous into the
      // city pads with no gaps at the junctions
      float len = Vector3.Distance(a, b) + 190f;
      float ang = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
      float y = 0.09f + (idx++ % 7) * 0.004f; // tiny offsets stop z-fighting at crossings
      Box(roads, r.hw + " " + r.a + "-" + r.b, mid + Vector3.up * y,
          new Vector3(10f, 0.18f, len), new Color(0.16f, 0.16f, 0.18f), ang, false);
      Box(roads, "CenterLine", mid + Vector3.up * (y + 0.11f),
          new Vector3(0.45f, 0.05f, len), new Color(1f, 0.85f, 0.2f), ang, false);
      Vector3 side = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f, -Mathf.Sin(ang * Mathf.Deg2Rad));
      Box(roads, "EdgeLine", mid + side * 4.6f + Vector3.up * (y + 0.11f),
          new Vector3(0.35f, 0.05f, len), Color.white, ang, false);
      Box(roads, "EdgeLine", mid - side * 4.6f + Vector3.up * (y + 0.11f),
          new Vector3(0.35f, 0.05f, len), Color.white, ang, false);
    }
  }

  void BuildLandmarks(Transform world) {
    // Statue of Liberty, on its island SE of NYC
    if (cityPos.TryGetValue("New York City", out var nyc)) {
      Vector3 p = nyc + new Vector3(150f, 0f, -120f);
      var g = new GameObject("StatueOfLiberty").transform; g.SetParent(world);
      Cyl(g, "Island", p + Vector3.up * 1.2f, new Vector3(52f, 2.4f, 52f), new Color(0.4f, 0.65f, 0.35f), false);
      Box(g, "Pedestal", p + Vector3.up * 12f, new Vector3(16f, 24f, 16f), new Color(0.75f, 0.7f, 0.6f));
      Cyl(g, "Body", p + Vector3.up * 40f, new Vector3(11f, 32f, 11f), new Color(0.3f, 0.75f, 0.65f));
      var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
      head.transform.SetParent(g); head.transform.position = p + Vector3.up * 60f;
      head.transform.localScale = Vector3.one * 9f;
      head.GetComponent<Renderer>().material = Mat(new Color(0.3f, 0.75f, 0.65f));
      var hc = head.GetComponent<Collider>(); if (hc) Destroy(hc);
      Box(g, "Arm", p + new Vector3(11f, 56f, 0f), new Vector3(14f, 3.4f, 3.4f),
          new Color(0.3f, 0.75f, 0.65f), -35f);
      var torch = GameObject.CreatePrimitive(PrimitiveType.Sphere);
      torch.transform.SetParent(g); torch.transform.position = p + new Vector3(18f, 64f, 0f);
      torch.transform.localScale = Vector3.one * 5.6f;
      torch.GetComponent<Renderer>().material = Mat(new Color(1f, 0.75f, 0.2f), true);
      var tc = torch.GetComponent<Collider>(); if (tc) Destroy(tc);
      Label(g, "Statue of Liberty", p + Vector3.up * 82f, 1.3f, Color.white);
    }
    // Golden Gate Bridge, west of San Francisco
    if (cityPos.TryGetValue("San Francisco", out var sf)) {
      Vector3 p = sf + new Vector3(-190f, 0f, 24f);
      var g = new GameObject("GoldenGate").transform; g.SetParent(world);
      var orange = new Color(0.85f, 0.3f, 0.12f);
      Box(g, "Deck", p + Vector3.up * 22f, new Vector3(230f, 3.6f, 14f), orange, 0f, false);
      Box(g, "Tower", p + new Vector3(-58f, 42f, 0f), new Vector3(7.5f, 84f, 16f), orange);
      Box(g, "Tower", p + new Vector3(58f, 42f, 0f), new Vector3(7.5f, 84f, 16f), orange);
      Label(g, "Golden Gate Bridge", p + Vector3.up * 100f, 1.3f, Color.white);
    }
    // Gateway Arch, St. Louis
    if (cityPos.TryGetValue("St. Louis", out var stl)) {
      Vector3 p = stl + new Vector3(120f, 0f, 0f);
      var g = new GameObject("GatewayArch").transform; g.SetParent(world);
      for (int i = 0; i <= 10; i++) {
        float a = i / 10f * Mathf.PI;
        Vector3 seg = p + new Vector3(Mathf.Cos(a) * 42f, Mathf.Sin(a) * 56f, 0f);
        Box(g, "ArchSeg", seg, new Vector3(7f, 21f, 7f),
            new Color(0.8f, 0.82f, 0.85f), 0f);
      }
      Label(g, "Gateway Arch", p + Vector3.up * 78f, 1.3f, Color.white);
    }
    // Space Needle, Seattle
    if (cityPos.TryGetValue("Seattle", out var sea)) {
      Vector3 p = sea + new Vector3(-120f, 0f, 60f);
      var g = new GameObject("SpaceNeedle").transform; g.SetParent(world);
      Cyl(g, "Legs", p + Vector3.up * 33f, new Vector3(6.5f, 66f, 6.5f), new Color(0.85f, 0.85f, 0.88f));
      Cyl(g, "Saucer", p + Vector3.up * 69f, new Vector3(36f, 7f, 36f), new Color(0.9f, 0.55f, 0.2f));
      Cyl(g, "Spire", p + Vector3.up * 86f, new Vector3(1.6f, 26f, 1.6f), Color.white);
      Label(g, "Space Needle", p + Vector3.up * 112f, 1.3f, Color.white);
    }
    // Hollywood sign, NW of Los Angeles
    if (cityPos.TryGetValue("Los Angeles", out var la)) {
      Vector3 p = la + new Vector3(-150f, 0f, 130f);
      var g = new GameObject("Hollywood").transform; g.SetParent(world);
      Box(g, "Hill", p + Vector3.up * 10f, new Vector3(150f, 22f, 52f), new Color(0.55f, 0.62f, 0.35f), 20f);
      Label(g, "HOLLYWOOD", p + Vector3.up * 36f, 2.6f, Color.white);
    }
    // White House, Washington DC
    if (cityPos.TryGetValue("Washington", out var dc)) {
      Vector3 p = dc + new Vector3(0f, 0f, -130f);
      var g = new GameObject("WhiteHouse").transform; g.SetParent(world);
      Box(g, "House", p + Vector3.up * 10f, new Vector3(54f, 20f, 24f), Color.white);
      Box(g, "Roof", p + Vector3.up * 23f, new Vector3(57f, 5.4f, 27f), new Color(0.35f, 0.35f, 0.4f));
      Label(g, "White House", p + Vector3.up * 42f, 1.3f, Color.white);
    }
    // Las Vegas sign
    if (cityPos.TryGetValue("Las Vegas", out var lv)) {
      Vector3 p = lv + new Vector3(120f, 0f, -90f);
      var g = new GameObject("VegasSign").transform; g.SetParent(world);
      Cyl(g, "Pole", p + Vector3.up * 17f, new Vector3(2.4f, 34f, 2.4f), Color.gray);
      Box(g, "Sign", p + Vector3.up * 40f, new Vector3(44f, 17f, 2.6f), new Color(0.9f, 0.2f, 0.45f), 0f, false, true);
      Label(g, "LAS VEGAS", p + Vector3.up * 40f, 1.9f, Color.white);
    }
  }

  void BuildTraffic(Transform world) {
    Color[] cols = { Color.red, Color.blue, Color.white, Color.black,
                     new Color(0.2f, 0.8f, 0.3f), new Color(0.9f, 0.5f, 0.1f),
                     new Color(0.6f, 0.3f, 0.8f), new Color(0.3f, 0.8f, 0.85f) };
    for (int i = 0; i < 64; i++) {
      var r = CityData.Roads[Random.Range(0, CityData.Roads.Length)];
      if (!cityPos.ContainsKey(r.a) || !cityPos.ContainsKey(r.b)) continue;
      var car = BuildCar(cols[i % cols.Length], false);
      car.transform.SetParent(world);
      var tc = car.AddComponent<TrafficCar>();
      tc.a = cityPos[r.a]; tc.b = cityPos[r.b];
      tc.t = Random.value;
      tc.cruise = CityData.MphToUps(Random.Range(52f, 64f)); // highway traffic MPH
    }
  }

  void BuildBeacon(Transform world) {
    beacon = new GameObject("FareBeacon");
    beacon.transform.SetParent(world);
    var pillar = Cyl(beacon.transform, "Pillar", Vector3.up * 70f,
                     new Vector3(7f, 140f, 7f), Color.green, false);
    beaconRenderer = pillar.GetComponent<Renderer>();
    beaconRenderer.material = Mat(Color.green, true);
    Cyl(beacon.transform, "Ring", Vector3.up * 0.35f,
        new Vector3(44f, 0.5f, 44f), Color.green, false)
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
      spot.spotAngle = 52f; spot.range = 150f; spot.intensity = 0f;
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
    btn.onClick.AddListener(() => { PlayClick(); onClick(); });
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
  GameObject MakeClickButtonC(Transform parent, string label, Vector2 anchor, Vector2 pivot,
                             Vector2 pos, Vector2 size, int fontSize, Color bg, Color fg,
                             System.Action onClick) {
    var g = MakeClickButton(parent, label, anchor, pivot, pos, size, fontSize, bg, onClick);
    g.GetComponentInChildren<Text>().color = fg;
    return g;
  }

  void MakeHoldButton(Transform parent, string label, bool rightSide, Vector2 pos,
                      System.Action<bool> onHold) {
    MakeHoldButton(parent, label, rightSide, pos, new Vector2(148f, 118f),
                   new Color(0.031f, 0.071f, 0.133f, 0.66f), onHold);
  }

  void MakeHoldButton(Transform parent, string label, bool rightSide, Vector2 pos,
                      Vector2 size, Color bg, System.Action<bool> onHold) {
    var g = new GameObject("Hold:" + label);
    g.transform.SetParent(parent, false);
    var img = g.AddComponent<Image>(); img.color = bg;
    var ol = g.AddComponent<Outline>();
    ol.effectColor = new Color(1f, 1f, 1f, 0.35f);
    ol.effectDistance = new Vector2(1.5f, -1.5f);
    g.AddComponent<Button>();
    var rt = g.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = new Vector2(rightSide ? 1f : 0f, 0f);
    rt.pivot = new Vector2(rightSide ? 1f : 0f, 0f);
    rt.anchoredPosition = pos;
    rt.sizeDelta = size; // big phone tap target
    var t = MakeText(g.transform, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                     Vector2.zero, size, TextAnchor.MiddleCenter, 30, Color.white);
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


  // Sites .plate: dark navy translucent, gold border, rounded feel
  GameObject Plate(Transform parent, Vector2 anchor, Vector2 pivot,
                   Vector2 pos, Vector2 size) {
    var g = MakePanel(parent, anchor, pivot, pos, size, PlateCol);
    var ol = g.AddComponent<Outline>();
    ol.effectColor = new Color(1f, 0.776f, 0.102f, 0.45f);
    ol.effectDistance = new Vector2(1.6f, -1.6f);
    return g;
  }

  static Sprite circleSprite;
  static Sprite CircleSprite() {
    if (circleSprite) return circleSprite;
    int n = 128; var tex = new Texture2D(n, n);
    for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
      float dx = x - n / 2f, dy = y - n / 2f;
      tex.SetPixel(x, y, dx * dx + dy * dy <= (n / 2f - 2) * (n / 2f - 2)
        ? Color.white : Color.clear);
    }
    tex.Apply();
    circleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    return circleSprite;
  }

  GameObject Circle(Transform parent, Vector2 anchor, Vector2 pivot,
                    Vector2 pos, float diam, Color color) {
    var g = new GameObject("Circle");
    g.transform.SetParent(parent, false);
    var img = g.AddComponent<Image>();
    img.sprite = CircleSprite(); img.color = color; img.raycastTarget = false;
    var rt = g.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot;
    rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(diam, diam);
    return g;
  }

  // Sites .minibar: label row + thin track + colored fill (0..1)
  RectTransform Bar(Transform parent, string label, string right, Vector2 pos,
                    float width, Color fillColor, out Text rightText) {
    MakeText(parent, label, new Vector2(0, 1), new Vector2(0, 1), pos,
             new Vector2(width * 0.6f, 16), TextAnchor.UpperLeft, 12, MutedText);
    rightText = MakeText(parent, right, new Vector2(0, 1), new Vector2(1, 1),
             pos + new Vector2(width, 0), new Vector2(width * 0.4f, 16),
             TextAnchor.UpperRight, 12, MutedText);
    MakePanel(parent, new Vector2(0, 1), new Vector2(0, 1),
              pos + new Vector2(0, -17), new Vector2(width, 8),
              new Color(1f, 1f, 1f, 0.14f));
    var fill = MakePanel(parent, new Vector2(0, 1), new Vector2(0, 1),
              pos + new Vector2(0, -17), new Vector2(width, 8), fillColor);
    return fill.GetComponent<RectTransform>();
  }

  void SetBar(RectTransform fill, float frac, float width) {
    if (fill) fill.sizeDelta = new Vector2(width * Mathf.Clamp01(frac), 8f);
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

    // ============ Sites-version HUD (hidden until START) ============
    hudRoot = new GameObject("HudRoot");
    hudRoot.transform.SetParent(root, false);
    var hudRt = hudRoot.AddComponent<RectTransform>();
    hudRt.anchorMin = Vector2.zero; hudRt.anchorMax = Vector2.one;
    hudRt.sizeDelta = Vector2.zero; hudRt.anchoredPosition = Vector2.zero;

    // --- top-left plate: city / CASH / speed circle / fuel / gear /
    //     TURBO + DAMAGE minibars / weather / radio (Sites #hud-topleft)
    var left = Plate(hudRoot.transform, new Vector2(0, 1), new Vector2(0, 1),
                     new Vector2(12, -12), new Vector2(252, 318));
    cityText = MakeText(left.transform, "NEW YORK CITY", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -8), new Vector2(224, 30), TextAnchor.UpperLeft, 25, Color.white);
    MakeText(left.transform, "C A S H", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(14, -40), new Vector2(120, 16), TextAnchor.UpperLeft, 12, MutedText);
    cashText = MakeText(left.transform, "$" + cash, new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -56), new Vector2(150, 34), TextAnchor.UpperLeft, 30, GoldText);
    // speed circle (Sites #speed-row: dark circle, white ring)
    Circle(left.transform, new Vector2(1, 1), new Vector2(1, 1),
           new Vector2(-12, -44), 88f, new Color(1f, 1f, 1f, 0.85f));
    var spdC = Circle(left.transform, new Vector2(1, 1), new Vector2(1, 1),
           new Vector2(-15, -47), 82f, new Color(0.024f, 0.047f, 0.094f, 0.95f));
    speedText = MakeText(spdC.transform, "0", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                   new Vector2(0, 8), new Vector2(82, 36), TextAnchor.MiddleCenter, 32, Color.white);
    MakeText(spdC.transform, "MPH", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
             new Vector2(0, -20), new Vector2(82, 16), TextAnchor.MiddleCenter, 12, MutedText);
    Text fuelPct;
    fuelFill = Bar(left.transform, "FUEL", "100%", new Vector2(14, -102), 224,
                   new Color(1f, 0.776f, 0.102f, 1f), out fuelPct);
    fuelPct.name = "FuelPct";
    gearText = MakeText(left.transform, "PARKED • NEW YORK CITY, NY",
                   new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -140),
                   new Vector2(224, 18), TextAnchor.UpperLeft, 13, MutedText);
    Text boostRight;
    boostFill = Bar(left.transform, "TURBO", "SHIFT", new Vector2(14, -166), 224,
                    new Color(0.216f, 0.714f, 1f, 1f), out boostRight);
    Text dmgPct;
    dmgFill = Bar(left.transform, "DAMAGE", "0%", new Vector2(14, -200), 224,
                  new Color(0.89f, 0.24f, 0.18f, 1f), out dmgPct);
    dmgPct.name = "DmgPct";
    wxText = MakeText(left.transform, "☀ CLEAR", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -238), new Vector2(224, 20), TextAnchor.UpperLeft, 14,
                   new Color(0.725f, 0.796f, 0.867f, 1f));
    radioText = MakeText(left.transform, RadioNames[0], new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -262), new Vector2(224, 20), TextAnchor.UpperLeft, 14, GoldText);
    hud = MakeText(left.transform, "", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -286), new Vector2(224, 20), TextAnchor.UpperLeft, 13, MutedText);
    // clock chip under the plate (Sites #p3-clock)
    var clockChip = Plate(hudRoot.transform, new Vector2(0, 1), new Vector2(0, 1),
                          new Vector2(12, -340), new Vector2(252, 36));
    clockText = MakeText(clockChip.transform, "🕐 9:00 AM  (1 min = 1 hr)",
                   new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                   new Vector2(244, 30), TextAnchor.MiddleCenter, 17, Color.white);

    // --- top-center destination plate (Sites #dest-plate) ---
    var dest = Plate(hudRoot.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                     new Vector2(30, -12), new Vector2(470, 66));
    var arrowGo = MakeText(dest.transform, "▲", new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f),
                   new Vector2(30, 0), new Vector2(40, 40), TextAnchor.MiddleCenter, 30, GoldCol);
    destArrow = arrowGo.GetComponent<RectTransform>();
    destKind = MakeText(dest.transform, "PICK UP", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(58, -6), new Vector2(300, 18), TextAnchor.UpperLeft, 13, GoldText);
    destName = MakeText(dest.transform, "—", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(58, -26), new Vector2(320, 32), TextAnchor.UpperLeft, 23, Color.white);
    destTimer = MakeText(dest.transform, "--:--", new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                   new Vector2(-14, 0), new Vector2(90, 34), TextAnchor.MiddleRight, 24, GoldText);
    fareText = destName; // legacy reference

    // toast + subtoast (Sites #toast at 22%)
    toastText = MakeText(hudRoot.transform, "", new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.5f),
                         Vector2.zero, new Vector2(900, 56), TextAnchor.MiddleCenter, 38, GoldText);
    subToastText = MakeText(hudRoot.transform, "", new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f),
                         Vector2.zero, new Vector2(900, 34), TextAnchor.MiddleCenter, 20, Color.white);

    // --- top-right: circular minimap + street plate + buttons ---
    Circle(hudRoot.transform, new Vector2(1, 1), new Vector2(1, 1),
           new Vector2(-12, -12), 164f, new Color(1f, 1f, 1f, 0.85f));
    var map = Circle(hudRoot.transform, new Vector2(1, 1), new Vector2(1, 1),
           new Vector2(-15, -15), 158f, new Color(0.125f, 0.141f, 0.173f, 0.95f));
    MakeText(map.transform, "USA", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -14), new Vector2(80, 22), TextAnchor.MiddleCenter, 15,
             new Color(1f, 1f, 1f, 0.75f));
    mapTarget = MakeDot(map.transform, GoldCol, 13f);
    mapDot = MakeDot(map.transform, Color.white, 11f);
    var street = Plate(hudRoot.transform, new Vector2(1, 1), new Vector2(1, 1),
                       new Vector2(-12, -186), new Vector2(196, 34));
    streetText = MakeText(street.transform, "New York, NY",
                   new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                   new Vector2(188, 28), TextAnchor.MiddleCenter, 16, Color.white);
    // hud buttons (Sites #hud-buttons): LOG GARAGE PHOTO RADIO / MAP CAM SOUND | |
    string[] hb = { "LOG", "GARAGE", "PHOTO", "RADIO", "MAP", "CAM", "SOUND ON", "| |" };
    for (int i = 0; i < hb.Length; i++) {
      int idx = i;
      var b = MakeClickButton(hudRoot.transform, hb[i], new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-12 - (3 - (i % 4)) * 104, -230 - (i / 4) * 52),
                    new Vector2(98, 46), 16, PlateCol, () => HudButton(idx));
      if (i == 6) soundHudText = b.GetComponentInChildren<Text>();
    }
    // ★ MORE+ gold button under the hud buttons (Sites pack bar)
    MakeClickButtonC(hudRoot.transform, "★ MORE+", new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-12, -340), new Vector2(200, 52), 24, PlateCol, GoldText,
                    () => morePanel.SetActive(!morePanel.activeSelf));

    // --- MORE+ panel (Sites .panel-card) ---
    morePanel = Plate(hudRoot.transform, new Vector2(1, 1), new Vector2(1, 1),
                      new Vector2(-12, -402), new Vector2(316, 316));
    MakeText(morePanel.transform, "ROAD TRIP MORE+", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -10), new Vector2(300, 34), TextAnchor.MiddleCenter, 25, Color.white);
    string[] mb = { "📷 CAMERA (C)", "🌗 DAY / NIGHT", "⟲ RESET TAXI", "🔊 SOUND: ON", "✕ CLOSE" };
    for (int i = 0; i < mb.Length; i++) {
      int idx = i;
      var b = MakeClickButton(morePanel.transform, mb[i], new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(0, -54 - i * 52), new Vector2(284, 46), 20,
                    new Color(1f, 1f, 1f, 0.08f), () => MoreButton(idx));
      if (i == 3) soundBtnText = b.GetComponentInChildren<Text>();
    }
    morePanel.SetActive(false);

    // --- trip log panel (Sites #log-panel) ---
    logPanel = Plate(hudRoot.transform, new Vector2(0, 1), new Vector2(0, 1),
                     new Vector2(276, -12), new Vector2(330, 380));
    MakeText(logPanel.transform, "TRIP LOG", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(16, -12), new Vector2(200, 26), TextAnchor.UpperLeft, 19, GoldText);
    logStats = MakeText(logPanel.transform, "", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(16, -48), new Vector2(300, 260), TextAnchor.UpperLeft, 19, Color.white);
    MakeClickButton(logPanel.transform, "CLOSE", new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2(0, 14), new Vector2(180, 46), 18,
                    new Color(1f, 1f, 1f, 0.12f), () => logPanel.SetActive(false));
    logPanel.SetActive(false);

    // --- garage panel (Sites #garage-overlay, Unity: cab only for now) ---
    garagePanel = Plate(hudRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(560, 420));
    MakeText(garagePanel.transform, "THE GARAGE", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -16), new Vector2(520, 40), TextAnchor.MiddleCenter, 32, Color.white);
    MakeText(garagePanel.transform,
             "🚕 NYC YELLOW CAB — DRIVING IT\n\nMore rides (cruiser, limo, sports car, RV,\nmonster truck) are on the Google Sites version.\nUnity version: bigger map, better graphics + sound!",
             new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -80),
             new Vector2(520, 190), TextAnchor.MiddleCenter, 22,
             new Color(0.725f, 0.796f, 0.867f, 1f));
    MakeClickButton(garagePanel.transform, "CLOSE", new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2(0, 20), new Vector2(200, 52), 20,
                    new Color(1f, 1f, 1f, 0.12f), () => garagePanel.SetActive(false));
    garagePanel.SetActive(false);

    // --- full map overlay (Sites #map-overlay) ---
    mapOverlay = MakePanel(hudRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                           Vector2.zero, new Vector2(1280, 720),
                           new Color(0.02f, 0.05f, 0.1f, 0.94f));
    var big = Plate(mapOverlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0, 36), new Vector2(980, 520));
    MakeText(big.transform, "SCALED AMERICA — 122 REAL CITIES",
             new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12),
             new Vector2(700, 32), TextAnchor.MiddleCenter, 24, GoldText);
    foreach (var c in CityData.Cities) {
      Vector3 cp = CityData.Proj(c.lat, c.lon) + CityData.WorldOffset;
      var d = MakeDot(big.transform, new Color(0.62f, 0.72f, 0.82f, 0.9f), 7f);
      d.anchoredPosition = new Vector2(
        Mathf.Clamp(cp.x / 54000f, -1f, 1f) * 460f,
        Mathf.Clamp((cp.z + 7000f) / 33000f, -1f, 1f) * 225f - 16f);
    }
    bigMapTarget = MakeDot(big.transform, GoldCol, 17f);
    bigMapDot = MakeDot(big.transform, Color.white, 15f);
    MakeText(mapOverlay.transform,
             "Gold dot = your destination • White dot = you",
             new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-150, 42),
             new Vector2(560, 30), TextAnchor.MiddleCenter, 18,
             new Color(0.725f, 0.796f, 0.867f, 1f));
    MakeClickButton(mapOverlay.transform, "CLOSE MAP", new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2(300, 28), new Vector2(220, 54), 20,
                    new Color(1f, 1f, 1f, 0.12f), () => mapOverlay.SetActive(false));
    mapOverlay.SetActive(false);

    // --- fare offer card (Sites #offer, bottom center) ---
    offerPanel = Plate(hudRoot.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                       new Vector2(0, 158), new Vector2(560, 168));
    MakeText(offerPanel.transform, "N E W   F A R E", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(18, -12), new Vector2(300, 22), TextAnchor.UpperLeft, 16, GoldText);
    offerRoute = MakeText(offerPanel.transform, "—", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(18, -38), new Vector2(524, 34), TextAnchor.UpperLeft, 25, Color.white);
    offerMeta = MakeText(offerPanel.transform, "—", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(18, -76), new Vector2(524, 28), TextAnchor.UpperLeft, 19,
             new Color(0.725f, 0.796f, 0.867f, 1f));
    MakeClickButtonC(offerPanel.transform, "ACCEPT FARE", new Vector2(0, 0), new Vector2(0, 0),
                    new Vector2(18, 16), new Vector2(350, 54), 22, GoldCol, InkText, AcceptFare);
    MakeClickButton(offerPanel.transform, "SKIP", new Vector2(1, 0), new Vector2(1, 0),
                    new Vector2(-18, 16), new Vector2(150, 54), 22,
                    new Color(1f, 1f, 1f, 0.12f), SkipFare);
    offerPanel.SetActive(false);

    // photo flash (Sites #photo-flash)
    photoFlash = MakePanel(hudRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                           Vector2.zero, new Vector2(1280, 720), new Color(1f, 1f, 1f, 0f));
    photoFlash.SetActive(false);

    // --- touch controls (Sites #touch-ui): steer left, pedals right ---
    MakeHoldButton(hudRoot.transform, "◀", false, new Vector2(16, 16),
                   new Vector2(124, 124), PlateCol, v => taxi.leftHeld = v);
    MakeHoldButton(hudRoot.transform, "▶", false, new Vector2(154, 16),
                   new Vector2(124, 124), PlateCol, v => taxi.rightHeld = v);
    MakeHoldButton(hudRoot.transform, "DRIFT", true, new Vector2(-412, 16),
                   new Vector2(112, 112), PlateCol, v => taxi.driftHeld = v);
    MakeHoldButton(hudRoot.transform, "TURBO", true, new Vector2(-286, 16),
                   new Vector2(112, 112), new Color(0.078f, 0.235f, 0.353f, 0.72f),
                   v => taxi.turboHeld = v);
    MakeHoldButton(hudRoot.transform, "BRAKE", true, new Vector2(-160, 16),
                   new Vector2(112, 124), new Color(0.314f, 0.086f, 0.071f, 0.72f),
                   v => taxi.brakeHeld = v);
    MakeHoldButton(hudRoot.transform, "GAS", true, new Vector2(-16, 16),
                   new Vector2(130, 156), new Color(0.078f, 0.275f, 0.118f, 0.72f),
                   v => taxi.gasHeld = v);
    // tiny debug line (blue-screen hunt): cam/taxi pos, renderer
    // count, template shaders. Remove once rendering is verified.
    debugText = MakeText(hudRoot.transform, "dbg", new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                         new Vector2(0, 4), new Vector2(1240, 118), TextAnchor.MiddleCenter, 14,
                         new Color(1f, 1f, 1f, 0.95f));
    hudRoot.SetActive(false);

    // ============ start screen (Sites #start-overlay) ============
    startRoot = new GameObject("StartRoot");
    startRoot.transform.SetParent(root, false);
    var sRt = startRoot.AddComponent<RectTransform>();
    sRt.anchorMin = Vector2.zero; sRt.anchorMax = Vector2.one;
    sRt.sizeDelta = Vector2.zero; sRt.anchoredPosition = Vector2.zero;
    MakePanel(startRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
              Vector2.zero, new Vector2(1280, 720), new Color(0.02f, 0.047f, 0.094f, 1f));
    MakeText(startRoot.transform, "M A X ' S", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -36), new Vector2(600, 26), TextAnchor.MiddleCenter, 19, GoldText);
    MakeText(startRoot.transform, "SCALED AMERICA", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -66), new Vector2(1000, 76), TextAnchor.MiddleCenter, 68, Color.white);
    MakeText(startRoot.transform, "ROAD TRIP", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -140), new Vector2(1000, 76), TextAnchor.MiddleCenter, 68, GoldCol);
    MakeText(startRoot.transform,
             "One modeled NYC yellow cab. All of America — 122 real cities, real interstates,\nCanada & Mexico. Pick up fares and drive coast to coast.\n⏰ UNITY VERSION: bigger map — 1 minute = 1 game hour, NYC→LA ≈ 43 min at cruise.",
             new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -226),
             new Vector2(1040, 92), TextAnchor.MiddleCenter, 23,
             new Color(0.812f, 0.878f, 0.937f, 1f));
    string[,] how = {
      { "DRIVE", "WASD / arrows or touch\npedals. Space = drift,\nShift = turbo boost." },
      { "EARN", "Accept fares, follow the\nbeacon, beat the timer\nfor a speed tip." },
      { "SURVIVE THE TRIP", "Watch fuel + damage.\nStop in any city to\nrefuel and repair." },
      { "COLLECT AMERICA", "122 cities, landmarks,\n★ MORE+ extras and a\ncoast-to-coast legend run." } };
    for (int i = 0; i < 4; i++) {
      var box = Plate(startRoot.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                      new Vector2(-438 + i * 292, -332), new Vector2(276, 108));
      MakeText(box.transform, how[i, 0], new Vector2(0, 1), new Vector2(0, 1),
               new Vector2(14, -8), new Vector2(250, 24), TextAnchor.UpperLeft, 17, Color.white);
      MakeText(box.transform, how[i, 1], new Vector2(0, 1), new Vector2(0, 1),
               new Vector2(14, -36), new Vector2(250, 68), TextAnchor.UpperLeft, 16,
               new Color(0.725f, 0.796f, 0.867f, 1f));
    }
    MakeClickButtonC(startRoot.transform, "START DRIVING",
                    new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 96),
                    new Vector2(430, 78), 32, GoldCol, InkText, StartDriving);
    MakeText(startRoot.transform,
             "A modeled-cab road trip by Max Tempelman • @max_111403 • Start: New York City",
             new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 48),
             new Vector2(1000, 30), TextAnchor.MiddleCenter, 18,
             new Color(0.561f, 0.651f, 0.741f, 1f));

    // ============ pause overlay (Sites #pause-overlay: PIT STOP) ============
    pauseOverlay = new GameObject("PauseRoot");
    pauseOverlay.transform.SetParent(root, false);
    var pRt = pauseOverlay.AddComponent<RectTransform>();
    pRt.anchorMin = Vector2.zero; pRt.anchorMax = Vector2.one;
    pRt.sizeDelta = Vector2.zero; pRt.anchoredPosition = Vector2.zero;
    MakePanel(pauseOverlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
              Vector2.zero, new Vector2(1280, 720), new Color(0.02f, 0.047f, 0.094f, 0.82f));
    MakeText(pauseOverlay.transform, "P A U S E D", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -150), new Vector2(600, 26), TextAnchor.MiddleCenter, 19, GoldText);
    MakeText(pauseOverlay.transform, "PIT STOP", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -184), new Vector2(800, 70), TextAnchor.MiddleCenter, 58, Color.white);
    pauseStats = MakeText(pauseOverlay.transform, "", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -268), new Vector2(800, 40), TextAnchor.MiddleCenter, 23,
             new Color(0.812f, 0.878f, 0.937f, 1f));
    MakeClickButtonC(pauseOverlay.transform, "KEEP DRIVING",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -30),
                    new Vector2(380, 72), 28, GoldCol, InkText, TogglePause);
    MakeClickButton(pauseOverlay.transform, "RESTART TRIP",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -122),
                    new Vector2(380, 64), 24, new Color(1f, 1f, 1f, 0.12f), RestartTrip);
    MakeText(pauseOverlay.transform, "C camera • M map • L trip log • P pause",
             new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 60),
             new Vector2(800, 30), TextAnchor.MiddleCenter, 18,
             new Color(0.561f, 0.651f, 0.741f, 1f));
    pauseOverlay.SetActive(false);
    pauseLabel = pauseOverlay;
  }

  void HudButton(int idx) {
    if (idx == 0) { logPanel.SetActive(!logPanel.activeSelf); RefreshLog(); }
    else if (idx == 1) garagePanel.SetActive(!garagePanel.activeSelf);
    else if (idx == 2) Photo();
    else if (idx == 3) CycleRadio();
    else if (idx == 4) mapOverlay.SetActive(!mapOverlay.activeSelf);
    else if (idx == 5) chase.ToggleMode();
    else if (idx == 6) ToggleMute();
    else if (idx == 7) TogglePause();
  }

  void MoreButton(int idx) {
    if (idx == 0) chase.ToggleMode();
    else if (idx == 1) ToggleDayNight();
    else if (idx == 2) ResetTaxi();
    else if (idx == 3) ToggleMute();
    else if (idx == 4) morePanel.SetActive(false);
  }

  void CycleRadio() {
    radioIdx = (radioIdx + 1) % RadioNames.Length;
    if (radioText) radioText.text = RadioNames[radioIdx];
    ShowToast(RadioNames[radioIdx]);
  }

  void Photo() {
    flashT = 0.35f;
    if (photoFlash) {
      photoFlash.SetActive(true);
      photoFlash.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.9f);
    }
    ShowToast("📸 POSTCARD SNAPPED!");
  }

  string CareerRank() {
    if (trips >= 25) return "COAST-TO-COAST LEGEND";
    if (trips >= 12) return "INTERSTATE PRO";
    if (trips >= 5) return "HIGHWAY CABBIE";
    if (trips >= 1) return "CITY DRIVER";
    return "NYC CABBIE";
  }

  void RefreshLog() {
    if (!logStats) return;
    logStats.text =
      "Cash  $" + cash + "\nTrips done  " + trips +
      "\n\nCAREER — " + CareerRank() +
      "\n\nFuel  " + Mathf.RoundToInt(fuel) + "%" +
      "\nDamage  " + Mathf.RoundToInt(damage) + "%" +
      "\nClock  " + ClockText() +
      "\n\nStop in any city to refuel\nand repair for free.";
  }

  void RestartTrip() {
    if (paused) TogglePause();
    Vector3 nyc = cityGroupPos[0];
    taxi.ResetTo(nyc + new Vector3(-58f, 0.18f, 0f), 90f);
    chase.SnapBehind();
    fuel = 100f; damage = 0f; boost = 100f;
    NewFare(); UpdateBeacon();
    ShowToast("Back in New York City!");
  }

  void AcceptFare() {
    if (!offerPending) return;
    offerPending = false;
    if (offerPanel) offerPanel.SetActive(false);
    UpdateBeacon();
    ShowToast("Pick up your fare in " + CityData.Cities[fareFrom].n + "!");
  }

  void SkipFare() {
    NewFare(); // reroll destination, offer card refreshes
    UpdateBeacon();
  }

  void StartDriving() {
    InitAudio(); // user gesture: safe to start WebGL audio now
    PlayClick();
    started = true;
    startRoot.SetActive(false);
    hudRoot.SetActive(true);
    taxi.canDrive = true;
    if (offerPending && offerPanel) offerPanel.SetActive(true);
    ShowToast("New fare in " + CityData.Cities[fareFrom].n + "!");
  }

  void TogglePause() {
    if (!started) return;
    paused = !paused;
    Time.timeScale = paused ? 0f : 1f;
    if (engineSrc) { if (paused) engineSrc.Pause(); else engineSrc.UnPause(); }
    if (pauseStats) pauseStats.text = "$" + cash + "  •  " + trips +
      " trips  •  " + CareerRank() + "  •  " + ClockText();
    if (pauseOverlay) pauseOverlay.SetActive(paused);
  }

  void ToggleDayNight() {
    // jump the game clock to the opposite half of the day
    float hour = clockMinutes / 60f;
    clockMinutes = (hour > 6f && hour < 18f) ? 21f * 60f : 9f * 60f;
  }

  void ToggleMute() {
    muted = !muted;
    PlayerPrefs.SetInt("sart_muted", muted ? 1 : 0);
    PlayerPrefs.Save();
    AudioListener.volume = muted ? 0f : 1f;
    if (soundBtnText) soundBtnText.text = muted ? "🔇 SOUND: OFF" : "🔊 SOUND: ON";
    if (soundHudText) soundHudText.text = muted ? "SOUND OFF" : "SOUND ON";
    if (!muted) PlayClick();
  }

  string ClockText() {
    int total = Mathf.FloorToInt(clockMinutes) % 1440;
    int h24 = total / 60, m = total % 60;
    int h12 = h24 % 12; if (h12 == 0) h12 = 12;
    return h12 + ":" + m.ToString("00") + (h24 < 12 ? " AM" : " PM");
  }

  // On a highway segment or a city pad = on road; anywhere else the
  // taxi is offroad (slow, loose grip). Checked against the 69 road
  // segments and 122 city pads.
  bool IsOnRoadOrPad(Vector3 p) {
    for (int i = 0; i < cityGroupPos.Count; i++) {
      Vector3 d = p - cityGroupPos[i]; d.y = 0f;
      if (Mathf.Abs(d.x) < 82f && Mathf.Abs(d.z) < 82f) return true;
    }
    for (int i = 0; i < roadSegA.Count; i++) {
      Vector3 a = roadSegA[i], ab = roadSegB[i] - a;
      float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
      Vector3 d = p - (a + ab * t); d.y = 0f;
      if (d.sqrMagnitude < 7.5f * 7.5f) return true;
    }
    return false;
  }

  void ResetTaxi() {
    int near = NearestCity(taxi.transform.position);
    Vector3 p = cityGroupPos[near];
    taxi.ResetTo(p + new Vector3(-58f, 0.18f, 0f), 90f);
    chase.SnapBehind();
    ShowToast("Back in " + CityData.Cities[near].n);
  }

  void ShowToast(string msg) { ShowToast(msg, ""); }

  void ShowToast(string msg, string sub) {
    if (toastText) toastText.text = msg;
    if (subToastText) subToastText.text = sub;
    toastT = 3.2f;
  }

  // ---------------- fare loop ----------------
  void NewFare() {
    fareFrom = NearestCity(taxi.transform.position);
    // prefer a destination a real drive away (90-780 miles), not
    // always coast-to-coast
    for (int tries = 0; tries < 24; tries++) {
      fareTo = Random.Range(0, CityData.Cities.Length);
      float miles = CityData.MilesBetween(cityGroupPos[fareFrom], cityGroupPos[fareTo]);
      if (fareTo != fareFrom && miles > 90f && miles < 780f) break;
    }
    if (fareTo == fareFrom) fareTo = (fareFrom + 1) % CityData.Cities.Length;
    fareMiles = CityData.MilesBetween(cityGroupPos[fareFrom], cityGroupPos[fareTo]);
    farePay = Mathf.RoundToInt(25f + fareMiles * 2.2f); // pay scales with miles
    // par time at a 55 MPH average, in real seconds (55 game-miles
    // per game-hour = 55 miles per real minute)
    farePar = fareMiles / 55f * 60f + 20f;
    fareTimer = 0f;
    hasPassenger = false;
    offerPending = true;
    if (offerRoute) {
      offerRoute.text = CityData.Cities[fareFrom].n + ", " + CityData.Cities[fareFrom].s +
        "  →  " + CityData.Cities[fareTo].n + ", " + CityData.Cities[fareTo].s;
      int etaMin = Mathf.RoundToInt(fareMiles);
      offerMeta.text = Mathf.RoundToInt(fareMiles) + " mi  •  ETA " +
        (etaMin / 60) + "h " + (etaMin % 60).ToString("00") + "m  •  pays $" + farePay;
    }
    if (started && offerPanel) offerPanel.SetActive(true);
  }

  Vector3 BeaconPoint(int cityIdx) {
    return cityGroupPos[cityIdx] + new Vector3(80f, 0f, 0f); // just east of the pad, clear of buildings
  }

  void UpdateBeacon() {
    if (beacon) beacon.SetActive(true); // visible while offer is up too
    if (passenger) passenger.SetActive(true);
    int target = hasPassenger ? fareTo : fareFrom;
    beaconPos = BeaconPoint(target);
    beacon.transform.position = beaconPos;
    var c = hasPassenger ? new Color(1f, 0.75f, 0.1f) : Color.green;
    beaconRenderer.material = Mat(c, true);
    foreach (var r in beacon.GetComponentsInChildren<Renderer>()) r.material = Mat(c, true);
    passenger.SetActive(!hasPassenger);
    passenger.transform.position = beaconPos + new Vector3(6f, 0.18f, 0f);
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
    if (started && Input.GetKeyDown(KeyCode.C)) chase.ToggleMode();
    if (started && Input.GetKeyDown(KeyCode.M) && mapOverlay)
      mapOverlay.SetActive(!mapOverlay.activeSelf);
    if (started && Input.GetKeyDown(KeyCode.L) && logPanel) {
      logPanel.SetActive(!logPanel.activeSelf); RefreshLog();
    }
    if (started && Input.GetKeyDown(KeyCode.G) && garagePanel)
      garagePanel.SetActive(!garagePanel.activeSelf);
    if (started && Input.GetKeyDown(KeyCode.F)) Photo();
    if (started && Input.GetKeyDown(KeyCode.N)) CycleRadio();
    if (!started && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
      StartDriving();
    if (paused) return;

    // game clock: 1 game minute per real second (1 real minute =
    // 1 game hour), full day = 24 real minutes. Runs after START.
    if (started) clockMinutes = (clockMinutes + Time.deltaTime) % 1440f;
    float hour = clockMinutes / 60f;
    float sunA = (hour - 6f) * 15f; // 6 AM horizon, noon overhead, 6 PM set
    sun.transform.rotation = Quaternion.Euler(sunA, -30f, 0f);
    float daylight = Mathf.Clamp01(Mathf.Sin((hour - 6f) / 12f * Mathf.PI) * 1.6f + 0.22f);
    if (windowMat) windowMat.color = Color.Lerp(
      new Color(1f, 0.78f, 0.35f), new Color(0.25f, 0.3f, 0.38f), daylight);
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
        bool show = d2 < 2800f * 2800f; // ~82 miles; fog softens the pop-in
        if (cityGroups[i].activeSelf != show) cityGroups[i].SetActive(show);
      }
    }

    if (!started) return;
    taxi.offroad = !IsOnRoadOrPad(taxi.transform.position);
    // Sites parity systems: fuel drains with miles, turbo meter,
    // damage from bumps; stopping in a city refuels + repairs free.
    float milesNow = taxi.Mph * Time.deltaTime / 60f;
    fuel = Mathf.Max(0f, fuel - milesNow * 0.28f);
    taxi.fuelEmpty = fuel <= 0f;
    bool wantTurbo = taxi.turboHeld || Input.GetKey(KeyCode.LeftShift) ||
                     Input.GetKey(KeyCode.RightShift);
    taxi.boostOn = wantTurbo && boost > 0f && fuel > 0f;
    boost = Mathf.Clamp(boost + (taxi.boostOn ? -16f : 7f) * Time.deltaTime, 0f, 100f);
    if (taxi.bumpedFlag) { taxi.bumpedFlag = false; damage = Mathf.Min(100f, damage + 6f); }
    bool inCity = Vector3.Distance(taxi.transform.position,
                    cityGroupPos[NearestCity(taxi.transform.position)]) < 82f;
    if (inCity && taxi.Mph < 3f && (fuel < 100f || damage > 0f)) {
      fuel = Mathf.Min(100f, fuel + 22f * Time.deltaTime);
      damage = Mathf.Max(0f, damage - 14f * Time.deltaTime);
    }
    if (flashT > 0f) {
      flashT -= Time.deltaTime;
      if (photoFlash) {
        photoFlash.GetComponent<Image>().color =
          new Color(1f, 1f, 1f, Mathf.Max(0f, flashT / 0.35f) * 0.9f);
        if (flashT <= 0f) photoFlash.SetActive(false);
      }
    }
    UpdateEngineAudio();

    // beacon pulse + passenger wave bob
    float pulse = 1f + Mathf.Sin(Time.time * 3.2f) * 0.12f;
    beacon.transform.localScale = new Vector3(pulse, 1f, pulse);
    if (passenger.activeSelf)
      passenger.transform.position = beaconPos + new Vector3(6f, 0.18f + Mathf.Abs(Mathf.Sin(Time.time * 4f)) * 0.35f, 0f);

    // fare state machine: pickup -> dropoff -> pay (+speed tip) -> next fare
    fareTimer += Time.deltaTime;
    float dist = Vector3.Distance(taxi.transform.position, beaconPos);
    if (!offerPending && dist < 16f && taxi.Mph < 8f) {
      if (!hasPassenger) {
        hasPassenger = true;
        fareTimer = 0f;
        PlaySfx(pickupClip);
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
        PlaySfx(dropoffClip);
        ShowToast("Delivered! +$" + farePay, tip > 0 ? "+ $" + tip + " speed tip 🎉" : "");
        NewFare();
        UpdateBeacon();
      }
    }

    if (toastT > 0f) {
      toastT -= Time.deltaTime;
      if (toastT <= 0f) {
        if (toastText) toastText.text = "";
        if (subToastText) subToastText.text = "";
      }
    }

    hudT -= Time.deltaTime;
    if (hudT <= 0f) {
      hudT = 0.12f;
      int nearIdx = NearestCity(taxi.transform.position);
      var nearCity = CityData.Cities[nearIdx];
      if (cityText) cityText.text = nearCity.n.ToUpper();
      if (cashText) cashText.text = "$" + cash;
      if (speedText) speedText.text = "" + Mathf.RoundToInt(taxi.Mph);
      if (gearText) gearText.text = (taxi.Mph < 1f ? "PARKED" :
        (taxi.SignedMph < 0f ? "REVERSE" : "DRIVING")) + " • " +
        nearCity.n.ToUpper() + ", " + nearCity.s + (taxi.offroad ? "  ⚠ OFFROAD" : "");
      SetBar(fuelFill, fuel / 100f, 224f);
      SetBar(boostFill, boost / 100f, 224f);
      SetBar(dmgFill, damage / 100f, 224f);
      if (wxText) wxText.text = (hour > 6f && hour < 18f) ? "☀ CLEAR" : "🌙 NIGHT";
      if (clockText) clockText.text = "🕐 " + ClockText() + "  (1 min = 1 hr)";
      if (streetText) streetText.text = nearCity.n + ", " + nearCity.s;
      if (hud) hud.text = "🚕 " + trips + " trips • " + CareerRank();
      Vector3 to = beaconPos - taxi.transform.position;
      int target = hasPassenger ? fareTo : fareFrom;
      float milesLeft = dist / CityData.UnitsPerMile;
      if (destKind) destKind.text = offerPending ? "NEW FARE — ACCEPT BELOW" :
        (hasPassenger ? "DROP OFF" : "PICK UP");
      if (destName) destName.text = CityData.Cities[target].n + ", " +
        CityData.Cities[target].s + " · " + Mathf.RoundToInt(milesLeft) + " mi" +
        (hasPassenger ? " · $" + farePay : "");
      if (destTimer) {
        float left = Mathf.Max(0f, farePar - fareTimer);
        destTimer.text = hasPassenger && !offerPending
          ? Mathf.FloorToInt(left / 60f) + ":" + Mathf.FloorToInt(left % 60f).ToString("00")
          : "--:--";
        destTimer.color = (hasPassenger && fareTimer > farePar)
          ? new Color(1f, 0.42f, 0.34f, 1f) : GoldText;
      }
      if (destArrow) {
        float ang = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float rel = Mathf.DeltaAngle(taxi.transform.eulerAngles.y, ang);
        destArrow.localRotation = Quaternion.Euler(0f, 0f, -rel);
      }
      // minimap: world x -54000..54000, z -40000..26000 -> circle r~72
      Vector3 taxiMap = taxi.transform.position + CityData.WorldOffset;
      Vector3 beaconMap = beaconPos + CityData.WorldOffset;
      mapDot.anchoredPosition = new Vector2(
        Mathf.Clamp(taxiMap.x / 54000f, -1f, 1f) * 68f,
        Mathf.Clamp((taxiMap.z + 7000f) / 33000f, -1f, 1f) * 62f);
      mapTarget.anchoredPosition = new Vector2(
        Mathf.Clamp(beaconMap.x / 54000f, -1f, 1f) * 68f,
        Mathf.Clamp((beaconMap.z + 7000f) / 33000f, -1f, 1f) * 62f);
      mapTarget.GetComponent<Image>().color =
        hasPassenger ? new Color(1f, 0.75f, 0.1f) : Color.green;
      if (debugText) {
        debugCountT -= 0.12f;
        if (debugCountT <= 0f) {
          debugCountT = 2f;
          var rends = FindObjectsOfType<Renderer>();
          debugRendererCount = rends.Length;
          int vis = 0;
          var visNames = new System.Text.StringBuilder();
          foreach (var r in rends) if (r.isVisible) {
            vis++;
            if (vis <= 15) {
              if (vis > 1) visNames.Append(",");
              visNames.Append(r.gameObject.name);
            }
          }
          debugVisibleNames = visNames.ToString();
          RunRenderProbe();
          var mfs = FindObjectsOfType<MeshFilter>();
          debugMeshCount = mfs.Length;
          int nonNull = 0, verts = 0;
          foreach (var f in mfs)
            if (f.sharedMesh) { nonNull++; verts += f.sharedMesh.vertexCount; }
          debugCounts = "renderers " + debugRendererCount + " visible " + vis +
            " meshFilters " + debugMeshCount + " meshNonNull " + nonNull +
            " verts " + verts;
        }
        var cm = Camera.main;
        string sample = "sample NULL";
        if (diagGreen) {
          var gm = diagGreen.sharedMaterial;
          sample = "green boundsC " + diagGreen.bounds.center.ToString("F0") +
            " size " + diagGreen.bounds.size.ToString("F0") +
            " layer " + diagGreen.gameObject.layer +
            " mat " + (gm ? gm.shader.name + " q" + gm.renderQueue + " col " +
              gm.color.ToString("F2") : "NULL") +
            " redVis " + (diagRed && diagRed.isVisible) +
            " greenVis " + diagGreen.isVisible +
            " magVis " + (diagMagenta && diagMagenta.isVisible) +
            " cyanVis " + (diagCyan && diagCyan.isVisible);
        }
        string taxiB = taxiBodyRenderer
          ? "taxiBoundsC " + taxiBodyRenderer.bounds.center.ToString("F0") +
            " size " + taxiBodyRenderer.bounds.size.ToString("F1") +
            " layer " + taxiBodyRenderer.gameObject.layer
          : "taxiBounds NULL";
        debugText.text =
          "DIAG RED=cam GREEN=worldMat MAGENTA=default CYAN=codemesh\n" +
          "dbg cam " + cm.transform.position.ToString("F0") +
          " taxi " + taxi.transform.position.ToString("F0") +
          " fwd " + cm.transform.forward.ToString("F2") + " " + debugCounts + "\n" +
          "cam aspect " + cm.aspect.ToString("F2") + " fov " + cm.fieldOfView.ToString("F0") +
          " near " + cm.nearClipPlane + " far " + cm.farClipPlane +
          " rect " + cm.rect + " depth " + cm.depth + " mask " + cm.cullingMask +
          " path " + cm.actualRenderingPath +
          " quality " + QualitySettings.names[QualitySettings.GetQualityLevel()] +
          " AA " + QualitySettings.antiAliasing +
          " fog " + RenderSettings.fog +
          " sun " + (sun ? sun.intensity + " rot " + sun.transform.eulerAngles.ToString("F0") : "NULL") +
          " gfx " + SystemInfo.graphicsDeviceType + "\n" +
          sample + " " + taxiB + "\n" +
          "visNames[" + debugVisibleNames + "]\n" +
          "proj m00 " + cm.projectionMatrix.m00.ToString("F3") +
          " m11 " + cm.projectionMatrix.m11.ToString("F3") +
          " m22 " + cm.projectionMatrix.m22.ToString("F5") +
          " m23 " + cm.projectionMatrix.m23.ToString("F3") +
          " w2cT " + cm.worldToCameraMatrix.GetColumn(3).ToString("F1") +
          " lossyScale " + cm.transform.lossyScale.ToString("F2") +
          " screen " + Screen.width + "x" + Screen.height + "\n" +
          "gfx " + SystemInfo.graphicsDeviceType + " " +
          SystemInfo.graphicsDeviceVersion +
          " litSup " + (litTemplate && litTemplate.shader && litTemplate.shader.isSupported) +
          " unlitSup " + (unlitTemplate && unlitTemplate.shader && unlitTemplate.shader.isSupported) +
          " redMat " + (diagRed && diagRed.sharedMaterial
            ? diagRed.sharedMaterial.shader.name + " q" + diagRed.sharedMaterial.renderQueue +
              " col " + diagRed.sharedMaterial.color.ToString("F2") : "NULL") +
          " camName " + cm.gameObject.name + "\n" +
          debugProbe;
      }
      if (bigMapDot) {
        bigMapDot.anchoredPosition = new Vector2(
          Mathf.Clamp(taxiMap.x / 54000f, -1f, 1f) * 460f,
          Mathf.Clamp((taxiMap.z + 7000f) / 33000f, -1f, 1f) * 225f - 16f);
        bigMapTarget.anchoredPosition = new Vector2(
          Mathf.Clamp(beaconMap.x / 54000f, -1f, 1f) * 460f,
          Mathf.Clamp((beaconMap.z + 7000f) / 33000f, -1f, 1f) * 225f - 16f);
      }
    }
  }  // ---------------- procedural sound ----------------
  // Engine hum + chimes generated in code. Created on START (user
  // gesture) so WebGL audio is allowed to play.
  void InitAudio() {
    if (audioReady) return;
    audioReady = true;
    if (!FindObjectOfType<AudioListener>())
      Camera.main.gameObject.AddComponent<AudioListener>();
    AudioListener.volume = muted ? 0f : 1f;
    engineSrc = gameObject.AddComponent<AudioSource>();
    engineSrc.clip = MakeEngineClip();
    engineSrc.loop = true;
    engineSrc.spatialBlend = 0f;
    engineSrc.volume = 0.05f;
    engineSrc.Play();
    sfxSrc = gameObject.AddComponent<AudioSource>();
    sfxSrc.spatialBlend = 0f;
    pickupClip = MakeChimeClip(new float[] { 880f, 1318f }, 0.14f);
    dropoffClip = MakeChimeClip(new float[] { 784f, 988f, 1175f, 1568f }, 0.13f);
    clickClip = MakeChimeClip(new float[] { 1560f }, 0.05f);
  }

  void PlayClick() { PlaySfx(clickClip); }

  void PlaySfx(AudioClip clip) {
    if (audioReady && sfxSrc && clip) sfxSrc.PlayOneShot(clip, 0.7f);
  }

  void UpdateEngineAudio() {
    if (!audioReady || !engineSrc) return;
    float mph = taxi.Mph;
    bool gassing = taxi.gasHeld || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
    engineSrc.pitch = 0.62f + (mph / 98f) * 1.55f + (gassing ? 0.12f : 0f);
    engineSrc.volume = 0.045f + (mph / 98f) * 0.11f + (gassing ? 0.02f : 0f);
  }

  AudioClip MakeEngineClip() {
    int rate = 22050, len = rate; // 1 second loop, 55 exact cycles
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float v = 0.5f * Mathf.Sin(2f * Mathf.PI * 55f * t)
              + 0.28f * Mathf.Sin(2f * Mathf.PI * 110f * t)
              + 0.16f * Mathf.Sin(2f * Mathf.PI * 165f * t)
              + 0.08f * Mathf.Sin(2f * Mathf.PI * 220f * t);
      data[i] = v * 0.75f;
    }
    var clip = AudioClip.Create("Engine", len, 1, rate, false);
    clip.SetData(data, 0);
    return clip;
  }

  AudioClip MakeChimeClip(float[] notes, float noteDur) {
    int rate = 22050;
    int per = Mathf.RoundToInt(rate * noteDur);
    var data = new float[per * notes.Length + rate / 4];
    for (int n = 0; n < notes.Length; n++) {
      for (int i = 0; i < per + rate / 4 && n * per + i < data.Length; i++) {
        float t = (float)i / rate;
        float env = Mathf.Exp(-t * 9f);
        data[n * per + i] += 0.55f * env * Mathf.Sin(2f * Mathf.PI * notes[n] * t)
                           + 0.18f * env * Mathf.Sin(4f * Mathf.PI * notes[n] * t);
      }
    }
    var clip = AudioClip.Create("Chime", data.Length, 1, rate, false);
    clip.SetData(data, 0);
    return clip;
  }
}

public class Billboard : MonoBehaviour {
  void LateUpdate() { if (Camera.main) transform.rotation = Camera.main.transform.rotation; }
}
