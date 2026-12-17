using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Scaled America Road Trip - Unity version by Max Tempelman (@max_111403)
// EVERYTHING visual is a model asset in Assets/Resources/Models
// (terrain, highways, city grids, rivers, signs, cars, buildings,
// landmarks, props), authored by Tools/make_models.py. Code only
// places instances and runs gameplay/HUD/physics/traffic logic.
// next30 EXACT SITES PORT: start/HUD/layout/colors/texts/
// fare formula/sky/map/garage ported from Sites source
// (scaled-america-road-trip-sites.html), bigger Unity world.
// next28 GREEN VOID + ALIVE + TERRAIN: route corridor asphalt
// always (straight avenue lead-ins, guidance from 120u, deck
// chunks named/cull-exempt, decks spawn ahead), TAXI sign
// letter order flipped, traffic/peds/parked/density everywhere,
// terrain detail/biomes/normals. next27 CONTINUITY: road chunks
// deck props spawn in bulk so road never disappears to green void.
// next27 START OVER GOOGLE SITES VERSION BIGGER: Sites UI/HUD/
// features restored (dark start, left+destination plates, LOG/
// GARAGE/PHOTO/RADIO/MAP/CAM/SOUND/pause, MORE+, fare card,
// touch controls, modes, garage/deliveries) on the bigger Unity
// world: 34u/mile, 1min=1hr, BIG real highways, models visuals,
// real sounds, no invisible walls/gaps, real water/elevation.
// Standing decisions: MORE+ panel kept, no MAX+, no cockpit view,
// no crash cam, no police. Big phone touch controls.
public partial class GameBootstrap : MonoBehaviour { // next29 Sites import partial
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
  Text hud, fareText, toastText, subToastText, cityBigText;
  // Sites-version UI parity fields (dark navy plates, gold trim)
  Text cityText, cashText, speedText, gearText, wxText, radioText, clockText;
  Text streetText, destKind, destName, destTimer, offerRoute, offerMeta, offerKindText;
  Text logStats, pauseStats, soundHudText;
  Camera gameCam; // fresh code-created camera (scene cam destroyed)
  RectTransform mapDot, mapTarget, bigMapDot, bigMapTarget, destArrow;
  RectTransform fuelFill, boostFill, dmgFill;
  // Drive Forever-style HUD (Max video, 2026-12-16)
  Text dirSignText, dirSignText2, cashTopText, dialText; RectTransform dialNeedle;
  GameObject bigMapPlate; float mapZoom = 1f;
  UnityEngine.UI.InputField mapSearch;
  RectTransform mapSearchDot;
  readonly System.Collections.Generic.List<RectTransform> localLines =
    new System.Collections.Generic.List<RectTransform>();
  Transform localMapRoot; float localMapT;
  readonly List<Transform> billboardTexts = new List<Transform>();
  readonly List<Vector3> parkedSpots = new List<Vector3>();
  readonly List<GameObject> parkedCars = new List<GameObject>(); // next28 alive: culled by distance
  readonly List<TrafficCar> avenueCars = new List<TrafficCar>(); // next28 alive avenue traffic
  readonly List<RectTransform> bigStreetLines = new List<RectTransform>();
  int engineLvl, gripLvl, turboLvl; Text garageText;
  GameObject hudRoot, startRoot, morePanel, pauseLabel, offerPanel;
  GameObject logPanel, mapOverlay, garagePanel, pauseOverlay, photoFlash;
  bool offerPending;
  int gameMode; // 0 taxi fares, 1 free roam, 2 coast-to-coast
  readonly List<int> pendingCities = new List<int>();
  // lazy visual props (far highway/avenue decks, scatter): queued at
  // Start, instantiated near the taxi -- load-time fix (60s live test)
  struct PendingProp { public Transform parent; public string model;
    public Vector3 pos, scale; public float rotY, pitch; public bool shadow;
    // solid travels with the prop and is inserted only when the
    // model spawns -- a queued model with a live solid is an
    // invisible wall (Max, next15/next16)
    public bool hasSolid; public float solidHalfX, solidHalfZ;
    public float solidRot, solidHeight, solidRadius;
    public bool stripBarriers; } // next17: no rails across roads
  readonly List<PendingProp> pendingProps = new List<PendingProp>();
  readonly List<string> pendingCityLife = new List<string>();
  readonly List<int> pendingGenericLife = new List<int>();
  Vector3 spawnApproxPos;
  // drivable bridge/tunnel decks over water (world segment + half width)
  struct BridgeDeck { public Vector3 a, b; public float half; }
  readonly List<BridgeDeck> bridgeDecks = new List<BridgeDeck>();
  string guidanceText;
  float splashCooldown;
  readonly List<float> pedSide = new List<float>();
  Color[] trafficCols; int cityCarsBuilt;
  float fuel = 100f, boost = 100f, damage = 0f, flashT, stoppedT;
  int radioIdx;
  static readonly string[] RadioNames = {
    "♪ RADIO OFF", "♪ 101.1 CITY FM", "♪ HIGHWAY GOLD", "♪ ROUTE 66 RADIO", "♪ COAST TO COAST" };
  static readonly Color PlateCol = new Color(0.031f, 0.071f, 0.133f, 0.78f); // Sites .plate rgba(8,18,34,.78)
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
  // highway polylines (curved, bypassing city centres) + cull groups
  readonly List<List<Vector3>> roadLines = new List<List<Vector3>>();
  // city-center -> interstate connector avenues (roads CONNECT:
  // street grid -> avenue -> ramp merge -> divided highway)
  readonly List<List<Vector3>> connectorLines = new List<List<Vector3>>();
  readonly List<int> connectorCity = new List<int>();
  readonly Dictionary<string, float> cityRadius =
    new Dictionary<string, float>();
  readonly List<string> roadNames = new List<string>();
  readonly List<int> roadFrom = new List<int>();
  readonly List<int> roadTo = new List<int>();
  readonly List<GameObject> cullGroups = new List<GameObject>();
  readonly List<Vector3> cullCenters = new List<Vector3>();
  readonly List<float> cullRadii = new List<float>();
  readonly List<Transform> clouds = new List<Transform>();
  readonly List<Transform> peds = new List<Transform>();
  readonly List<List<Vector3>> pedRoutes = new List<List<Vector3>>();
  readonly List<float> pedDist = new List<float>();
  readonly List<float> pedDir = new List<float>();
  readonly List<Transform> birds = new List<Transform>();
  readonly List<Vector3> birdCenters = new List<Vector3>();
  readonly List<Transform> rotors = new List<Transform>();
  readonly List<TrafficCar> trafficPool = new List<TrafficCar>();
  GameObject skyDome, sunDisc;
  float trafficT; float bumpSfxCooldown; float damageCooldown;
  struct SolidBox { public Vector3 c; public Vector2 half;
    public float cos, sin, height, radius, boundR; }
  // road/connector crossing + merge points: barrier collision is
  // exempt there so intersections/merges never act as invisible
  // walls across the road you are driving on (Max, 2026-12-17)
  readonly List<Vector3> mergeCrossings = new List<Vector3>();
  // next26 ZERO INVISIBLE WALLS: barrier collision exists ONLY
  // on segments whose guardrail/median model actually renders
  // (not stripped at crossings, not clipped in city grids).
  // The old analytic barrier ran along every roadLine even
  // where StripBarriers hid the visual = invisible wall.
  readonly List<Vector4> visibleBarrierSegs = new List<Vector4>();
  readonly List<Vector4> visibleMedianSegs = new List<Vector4>();
  Vector3 routeAimPos; bool routeAimValid;
  float mapHeadingSmooth; bool mapHeadingInit;
  Vector2 mapFocus; float mapPanX, mapPanY;
  readonly List<RectTransform> localTextPool =
    new List<RectTransform>();
  int localLineCursor, localTextCursor;
  RectTransform mapNorth;
  readonly Dictionary<long, List<SolidBox>> solidGrid =
    new Dictionary<long, List<SolidBox>>();
  static Material windowMat;
  AudioSource engineSrc, sfxSrc;
  Text soundBtnText;

  // Template materials live in Assets/Resources (always shipped,
  // shader referenced by an asset); every runtime material is a
  // clone of a template. Never Shader.Find an unreferenced shader:
  // it gets stripped from the WebGL build.
  static Material Template(bool unlit) {
    var t = unlit ? unlitTemplate : litTemplate;
    if (t) return t;
    t = Resources.Load<Material>(unlit ? "UnlitTemplate" : "LitTemplate");
    if (!t) Debug.LogError("Missing template material in Resources");
    if (unlit) unlitTemplate = t; else litTemplate = t;
    return t;
  }

  static readonly Dictionary<Color, Material> glossCache =
    new Dictionary<Color, Material>();
  // next18 STABILITY: unlit materials were NEVER cached, so every
  // road chunk / lane marking / sky part created a brand-new
  // Material -- thousands of leaked materials while driving =
  // phone tab memory-kill / page refresh (Max). Cache them too.
  static readonly Dictionary<Color, Material> unlitCache =
    new Dictionary<Color, Material>();
  // gloss: 0 matte, 1 car-paint/glass (sun specular + env sheen),
  // 2 wet-look asphalt. Shared cached materials keep draw calls low.
  static Material Mat(Color c, bool unlit = false, int gloss = 0) {
    var cache = unlit ? unlitCache : gloss > 0 ? glossCache : matCache;
    if (cache.TryGetValue(c, out var cached)) return cached;
    var m = new Material(Template(unlit));
    m.color = c;
    if (m.HasProperty("_Glossiness"))
      m.SetFloat("_Glossiness", gloss == 1 ? 0.88f : gloss == 2 ? 0.55f : 0.08f);
    if (m.HasProperty("_Metallic"))
      m.SetFloat("_Metallic", gloss == 1 ? 0.35f : 0f);
    // Force opaque render state so a hand-written template can
    // never blend/ZWrite the world away.
    if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
    if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 1f);
    if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", 0f);
    if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
    m.DisableKeyword("_ALPHATEST_ON");
    m.DisableKeyword("_ALPHABLEND_ON");
    m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
    m.renderQueue = 2000;
    cache[c] = m;
    return m;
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
    clockMinutes = 9f * 60f; // next17: ALWAYS daylight spawn
    cash = PlayerPrefs.GetInt("sart_cash", 50); // Sites start $50
    engineLvl = PlayerPrefs.GetInt("sart_engine", 0);
    gripLvl = PlayerPrefs.GetInt("sart_grip", 0);
    turboLvl = PlayerPrefs.GetInt("sart_turbo", 0);
    trips = PlayerPrefs.GetInt("sart_trips", 0);
    // Graphics push (WebGL/phone budget): soft shadows, AA, haze fog,
    // glossy paint/glass/wet asphalt via shared materials, sky dome +
    // sun disc models, emissive windows/lamps at night.
    // next18 STABILITY (Max: game keeps refreshing while playing
    // = phone browser killing the tab for memory/GPU pressure).
    // Cap frame rate + shadow/MSAA/aniso cost; visuals unchanged
    // at phone size, far less heat + memory bandwidth.
    Application.targetFrameRate = 30;
    QualitySettings.vSyncCount = 0;
    QualitySettings.shadowDistance = 460f;
    QualitySettings.shadowCascades = 1;
    QualitySettings.shadowResolution = ShadowResolution.Medium;
    QualitySettings.antiAliasing = 0;
    QualitySettings.shadows = ShadowQuality.HardOnly;
    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
    QualitySettings.pixelLightCount = 1;
    QualitySettings.globalTextureMipmapLimit = 1;

    // --- light / sky / fog ---
    sun = new GameObject("Sun").AddComponent<Light>();
    sun.type = LightType.Directional;
    sun.intensity = 1.5f;
    sun.color = new Color(1f, 0.98f, 0.94f); // clean daylight
    sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
    sun.shadows = LightShadows.Hard;
    sun.shadowStrength = 0.22f;
    sun.shadowBias = 0.04f;
    sun.shadowNormalBias = 0.25f;
    // hemisphere ambient: blue sky bounce / warm ground bounce
    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
    RenderSettings.ambientSkyColor = new Color(0.55f, 0.68f, 0.92f);
    RenderSettings.ambientEquatorColor = new Color(0.62f, 0.72f, 0.62f);
    RenderSettings.ambientGroundColor = new Color(0.52f, 0.58f, 0.46f);
    RenderSettings.ambientIntensity = 1.12f; // next17 daylight floor
    RenderSettings.fog = true;
    RenderSettings.fogMode = FogMode.Linear;
    RenderSettings.fogStartDistance = 3000f;
    RenderSettings.fogEndDistance = 6600f;
    RenderSettings.fogColor = new Color(0.612f, 0.769f, 0.886f); // Sites fog #9cc4e2
    var cam = MakeFreshCamera();

    muted = PlayerPrefs.GetInt("sart_muted", 0) == 1;
    windowMat = Mat(new Color(0.16f, 0.30f, 0.48f), false, 1); // glossy glass, warm at night
    // CLEAN REBUILD (Max: remove everything, start over, exactly
    // like the video): the baked real-city models caused whiteout
    // ground, lost markings, grey buildings and garbled floating
    // labels. They are removed. Every city now uses the clean
    // flat-color presentation; real OSM interstates, DEM terrain,
    // water, city positions and scale rule remain.
    RealCities.ByCity.Clear();
    var world = new GameObject("World").transform;
    foreach (var c in CityData.Cities) {
      cityPos[c.n] = CityData.Proj(c.lat, c.lon);
      RealCities.Info ri;
      cityRadius[c.n] = RealCities.ByCity.TryGetValue(c.n, out ri)
        ? ri.radius : 172f;
    }
    // Each world section is isolated: a runtime exception in one
    // (e.g. a bad baked-data row for one city) must never abort
    // Start() before the taxi/HUD exist -- that was the
    // blue/black/blue no-start-screen hang. Log and continue.
    spawnApproxPos = cityPos[CityData.Cities[0].n];
    SafeBuild("BuildRoads", () => BuildRoads(world));
    // next24 load faster: roadside density + scatter placement
    // loops run AFTER the first frame (DeferredWorldBuild), so
    // the start screen/HUD appear sooner; props already lazy-
    // spawn by distance, so visuals fill in identically.
    SafeBuild("BuildCrossings", BuildCrossings);
    // city bridges removed (warped ribbons over generic grid)
    SafeBuild("BuildCities", () => BuildCities(world));
    SafeBuild("BuildTerrain", () => BuildTerrain(world));
    SafeBuild("BuildLandmarks", () => BuildLandmarks(world));

    // --- player NYC taxi first, so traffic knows who to brake for ---
    // Spawn ON the east-west city street, facing the fare beacon.
    var taxiGo = BuildCar(new Color(1f, 0.78f, 0.05f), true);
    // Spawn in the proper right-hand lane of real West 42nd Street,
    // Times Square, heading east toward the fare beacon.
    Vector3 spawnPos; float spawnYaw;
    CitySpawn(0, out spawnPos, out spawnYaw);
    taxiGo.transform.position = spawnPos;
    taxiGo.transform.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
    taxi = taxiGo.AddComponent<TaxiController>();
    taxi.collideFn = ResolveTaxiCollision;
    taxi.groundFn = GroundHeightAt;
    taxi.headlight = taxiGo.GetComponentInChildren<Light>();
    TrafficCar.player = taxiGo.transform;
    chase = cam.gameObject.AddComponent<ChaseCamera>();
    chase.target = taxiGo.transform;
    chase.resolveFn = ResolveCameraPos;
    chase.groundFn = GroundHeightAt;
    chase.SnapBehind();
    InitSitesSystems(); // next29 import entire Sites version
    if (vehicleIdx != 0 || paintIdx != 0) ApplyVehicleBody();

    SafeBuild("BuildTraffic", () => BuildTraffic(world));
    // initial distance cull before first frame: 12 real downtowns
    // (~30k tris each) must not all render at spawn on a phone
    // next17 CULL GUARD: spawn city + anything near spawn is
    // ALWAYS visible (dark/black spawn, buildings missing).
    for (int i = 0; i < cityGroups.Count; i++) {
      float cullR = cityRadius[CityData.Cities[i].n] + 3300f;
      cityGroups[i].SetActive(i == 0 ||
        (spawnPos - cityGroupPos[i]).sqrMagnitude < cullR * cullR);
    }
    for (int i = 0; i < cullGroups.Count; i++) {
      bool road0 = cullGroups[i] &&
        (cullGroups[i].name.Contains("Highway") ||
         cullGroups[i].name.Contains("Avenue"));
      float cr0 = road0 ? 1000000f
        : Mathf.Clamp(cullRadii[i], 1500f, 4200f); // next28
      if (cullGroups[i]) cullGroups[i].SetActive(
        (spawnPos - cullCenters[i]).sqrMagnitude < cr0 * cr0);
    }
    ProcessPendingProps(spawnPos, 700); // next28 spawn decks bulk
    chase.SnapBehind();
    BuildBeacon(world);
    BuildHud();
    NewFare();
    UpdateBeacon();
    StartCoroutine(DeferredWorldBuild(world, spawnPos));
  }

  // next24 load faster: far-world placement after first frame.
  System.Collections.IEnumerator DeferredWorldBuild(
      Transform world, Vector3 spawnPos) {
    yield return null; // start screen paints first
    yield return null;
    SafeBuild("BuildRoadsideDensity",
      () => BuildRoadsideDensity(world));
    yield return null;
    SafeBuild("BuildScatter", () => BuildScatter(world));
    ProcessPendingProps(spawnPos, 220);
  }

  void SafeBuild(string name, System.Action fn) {
    try { fn(); }
    catch (System.Exception e) {
      Debug.LogError("SafeBuild " + name + " failed: " + e);
    }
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
    cam.backgroundColor = new Color(0.561f, 0.765f, 0.910f); // Sites #8fc3e8
    cam.clearFlags = CameraClearFlags.SolidColor;
    cam.nearClipPlane = 0.3f;
    cam.farClipPlane = 7000f; // next18: was 12500 (draw/memory)
    cam.fieldOfView = 60f;
    cam.cullingMask = ~0;
    cam.useOcclusionCulling = false;
    cam.renderingPath = RenderingPath.Forward;
    cam.allowHDR = false;
    cam.allowMSAA = false; // next18 phone memory bandwidth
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



  // ---------------- model assets (Assets/Resources/Models) ----------------
  // Authored by Tools/make_models.py. Each OBJ part is named
  // partname_materialkey; materials are assigned from this palette
  // by suffix, and "paint"/"wall" parts take the instance color.
  static readonly Dictionary<string, GameObject> modelCache =
    new Dictionary<string, GameObject>();
  static readonly Dictionary<string, Color> palette =
    new Dictionary<string, Color> {
      {"glass", new Color(0.08f,0.16f,0.26f)}, {"tire", new Color(0.05f,0.05f,0.06f)},
      {"hub", new Color(0.75f,0.76f,0.78f)}, {"chrome", new Color(0.72f,0.74f,0.78f)},
      {"black", new Color(0.07f,0.07f,0.08f)}, {"white", new Color(0.96f,0.96f,0.94f)},
      {"checker", new Color(0.05f,0.05f,0.05f)}, {"grille", new Color(0.16f,0.17f,0.20f)},
      {"brick", new Color(0.55f,0.30f,0.22f)}, {"roof", new Color(0.42f,0.42f,0.46f)},
      {"trim", new Color(0.88f,0.86f,0.80f)}, {"door", new Color(0.36f,0.22f,0.14f)},
      {"concrete", new Color(0.58f,0.58f,0.60f)}, {"steel", new Color(0.55f,0.58f,0.62f)},
      {"copper", new Color(0.30f,0.75f,0.65f)}, {"orange", new Color(0.85f,0.30f,0.12f)},
      {"red", new Color(0.78f,0.16f,0.14f)}, {"blue", new Color(0.16f,0.34f,0.72f)},
      {"cream", new Color(0.94f,0.88f,0.74f)}, {"teal", new Color(0.10f,0.55f,0.55f)},
      {"green", new Color(0.22f,0.50f,0.26f)}, {"leaves", new Color(0.19f,0.47f,0.23f)}, {"leaves2", new Color(0.27f,0.55f,0.26f)},
      {"trunk", new Color(0.40f,0.28f,0.18f)}, {"rock", new Color(0.50f,0.48f,0.50f)},
      {"snow", new Color(0.97f,0.97f,0.99f)}, {"skin", new Color(0.96f,0.76f,0.60f)},
      {"shirt", new Color(0.20f,0.45f,0.95f)}, {"pants", new Color(0.18f,0.20f,0.32f)},
      {"hair", new Color(0.16f,0.10f,0.06f)}, {"suitcase", new Color(0.60f,0.35f,0.15f)},
      // NOTE: no duplicate keys here — a duplicate in a static
      // dictionary initializer throws at type load and the game
      // hangs on the blue camera-clear screen with no UI.
      {"signboard", new Color(0.08f,0.42f,0.24f)},
      {"bikelane", new Color(0.10f,0.48f,0.30f)},
      {"storeglass", new Color(0.38f,0.56f,0.68f)},
      {"gold", new Color(0.95f,0.72f,0.20f)},
      {"pink", new Color(0.90f,0.20f,0.45f)},
      {"sand", new Color(0.80f,0.68f,0.46f)},
      {"asphalt", new Color(0.10f,0.10f,0.12f)}, {"asphalt2", new Color(0.16f,0.16f,0.18f)},
      {"median", new Color(0.19f,0.40f,0.20f)}, {"guardrail", new Color(0.70f,0.72f,0.76f)},
      {"lane", new Color(0.97f,0.97f,0.95f)}, {"lance", new Color(0.99f,0.81f,0.18f)},
      {"water", new Color(0.05f,0.42f,0.85f)}, {"forest", new Color(0.14f,0.35f,0.18f)}, {"forest2", new Color(0.20f,0.43f,0.21f)},
      {"meadow", new Color(0.42f,0.60f,0.28f)}, {"scrub", new Color(0.55f,0.52f,0.30f)},
      {"plains", new Color(0.48f,0.54f,0.28f)}, {"desert", new Color(0.76f,0.59f,0.37f)},
      {"farm1", new Color(0.32f,0.50f,0.24f)}, {"farm2", new Color(0.63f,0.58f,0.31f)},
      {"canada", new Color(0.52f,0.66f,0.50f)}, {"mexico", new Color(0.80f,0.66f,0.40f)},
      {"sidewalk", new Color(0.50f,0.50f,0.52f)}, {"shieldblue", new Color(0.10f,0.23f,0.62f)},
      {"urbanground", new Color(0.23f,0.24f,0.27f)}, {"plaza", new Color(0.60f,0.60f,0.58f)},
      {"cloudshade", new Color(0.78f,0.82f,0.90f)},
      {"shieldred", new Color(0.82f,0.15f,0.17f)}, {"cloud", new Color(0.98f,0.99f,1f)},
      {"cactus", new Color(0.16f,0.48f,0.28f)}, {"pine", new Color(0.17f,0.48f,0.27f)},
      {"palm", new Color(0.20f,0.54f,0.28f)}, {"barn", new Color(0.70f,0.23f,0.18f)},
      {"whitewall", new Color(0.95f,0.95f,0.93f)}, {"dirt", new Color(0.56f,0.43f,0.30f)},
      {"sky_low", new Color(0.75f,0.88f,1.0f)}, {"sky_mid", new Color(0.30f,0.62f,0.98f)},
      {"df_tan", new Color(0.85f,0.72f,0.55f)}, {"df_cream", new Color(0.93f,0.88f,0.78f)},
      {"df_brick", new Color(0.78f,0.38f,0.28f)}, {"df_grey", new Color(0.72f,0.72f,0.74f)},
      {"df_white", new Color(0.94f,0.93f,0.90f)}, {"df_orange", new Color(0.88f,0.55f,0.35f)},
      {"df_win", new Color(0.10f,0.16f,0.28f)}, {"df_roof", new Color(0.45f,0.45f,0.48f)},
      {"sky_high", new Color(0.18f,0.48f,0.95f)}, {"sky_top", new Color(0.08f,0.32f,0.85f)},
    };
  static readonly Dictionary<string, Color> unlitPalette =
    new Dictionary<string, Color> {
      {"sign", new Color(1f,0.98f,0.90f)}, {"headlight", new Color(1f,0.95f,0.70f)},
      {"taillight", new Color(0.90f,0.12f,0.12f)}, {"gold", new Color(1f,0.75f,0.20f)},
      {"lamp", new Color(1f,0.90f,0.55f)}, {"beacon", new Color(0.45f,0.78f,0.55f)},
    };

  static readonly Dictionary<string, Material> texCache =
    new Dictionary<string, Material>();
  static Material TexMat(string tex, Color tint, int gloss = 0) {
    string id = tex + tint;
    if (texCache.TryGetValue(id, out var cached)) return cached;
    var m = new Material(Template(false));
    var t = Resources.Load<Texture2D>("Textures/" + tex);
    if (t) m.mainTexture = t;
    m.color = tint;
    if (m.HasProperty("_Glossiness"))
      m.SetFloat("_Glossiness", gloss == 2 ? 0.45f : 0.06f);
    if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
    if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
    m.DisableKeyword("_ALPHABLEND_ON");
    m.renderQueue = 2000;
    texCache[id] = m;
    return m;
  }

  static Material waterMat;
  static Material WaterMat() {
    if (waterMat) return waterMat;
    waterMat = new Material(Template(false));
    waterMat.color = new Color(0.06f, 0.42f, 0.82f);
    if (waterMat.HasProperty("_Glossiness"))
      waterMat.SetFloat("_Glossiness", 0.85f);
    if (waterMat.HasProperty("_Metallic"))
      waterMat.SetFloat("_Metallic", 0.10f);
    if (waterMat.HasProperty("_Cull"))
      waterMat.SetFloat("_Cull", 0f); // render both faces: water
    // winding bugs made Hudson/ocean invisible (Max, 2026-12-16)
    if (waterMat.HasProperty("_EmissionColor")) {
      waterMat.EnableKeyword("_EMISSION");
      waterMat.SetColor("_EmissionColor",
                        new Color(0.01f, 0.07f, 0.16f));
    }
    if (waterMat.HasProperty("_Mode")) waterMat.SetFloat("_Mode", 0f);
    if (waterMat.HasProperty("_ZWrite")) waterMat.SetFloat("_ZWrite", 1f);
    waterMat.renderQueue = 2000;
    return waterMat;
  }

  static Material PaletteMat(string key, Color paint) {
    // imported real models: baked color materials k_<rrggbb>
    if (key.Length == 8 && key.StartsWith("k_")) {
      int r = System.Convert.ToInt32(key.Substring(2, 2), 16);
      int g = System.Convert.ToInt32(key.Substring(4, 2), 16);
      int b = System.Convert.ToInt32(key.Substring(6, 2), 16);
      return Mat(new Color(r / 255f, g / 255f, b / 255f));
    }
    // FLAT-COLOR presentation like the reference video: no PBR
    // textures, clean solid surfaces (Max: stop making it how
    // it is, make it like the game I sent).
    if (key == "asphalt") return Mat(new Color(0.09f,0.09f,0.10f));
    if (key == "asphalt2") return Mat(new Color(0.13f,0.13f,0.14f));
    if (key == "sidewalk") return Mat(new Color(0.72f,0.71f,0.67f));
    if (key == "urbanground") return Mat(new Color(0.23f,0.24f,0.27f)); // next22 natural grass: no neon
    if (key == "median" || key == "farm1") return Mat(new Color(0.25f,0.45f,0.21f));
    if (key == "concrete") return Mat(new Color(0.78f,0.78f,0.76f));
    if (key == "leaves") return Mat(new Color(0.16f,0.40f,0.19f));
    if (key == "leaves2") return Mat(new Color(0.24f,0.48f,0.22f));
    if (key == "df_win") return Mat(new Color(0.08f,0.14f,0.26f), false, 1);
    if (key == "brick") return Mat(new Color(0.78f,0.52f,0.42f));
    // real-city building facades: procedural window-grid texture,
    // tinted per building family (UVs baked by make_real_cities.py)
    if (key == "facade_a") return TexMat("tex_facade", new Color(1.02f,0.96f,0.88f));
    if (key == "facade_b") return TexMat("tex_facade", new Color(0.92f,0.80f,0.72f));
    if (key == "facade_c") return TexMat("tex_facade", new Color(0.80f,0.88f,0.98f));
    if (key == "facade_d") return TexMat("tex_facade", new Color(0.98f,0.86f,0.72f));
    if (key == "facade_e") return TexMat("tex_facade", new Color(0.88f,0.76f,0.68f));
    if (key == "facade_f") return TexMat("tex_facade", new Color(0.96f,0.94f,0.90f));
    if (key == "storeglass") return Mat(new Color(0.55f,0.72f,0.82f), false, 1);
    if (key == "water") return WaterMat(); // bright blue, double-sided
    // saturated natural biomes, no pale void (Max, 2026-12-17):
    // real DEM terrain tinted by biome -- forest/plains/farm green,
    // desert/sand warm, rock grey-brown, snow only on peaks
    if (key == "desert") return Mat(new Color(0.78f,0.50f,0.22f));
    if (key == "sand") return Mat(new Color(0.85f,0.64f,0.34f));
    if (key == "farm2") return Mat(new Color(0.48f,0.55f,0.26f));
    if (key == "plains") return Mat(new Color(0.37f,0.50f,0.25f));
    if (key == "forest") return Mat(new Color(0.15f,0.36f,0.19f));
    if (key == "forest2") return Mat(new Color(0.22f,0.45f,0.23f));
    if (key == "meadow") return Mat(new Color(0.40f,0.58f,0.27f)); // next28 better terrain
    if (key == "scrub") return Mat(new Color(0.54f,0.50f,0.29f)); // next28 better terrain
    if (key == "canada") return Mat(new Color(0.34f,0.50f,0.32f));
    if (key == "mexico") return Mat(new Color(0.82f,0.58f,0.30f));
    if (key == "rock") return Mat(new Color(0.46f,0.42f,0.40f));
    if (key == "dirt") return Mat(new Color(0.48f,0.34f,0.20f));
    if (key == "snow") return Mat(new Color(0.95f,0.97f,1.0f));
    if (key == "lane") return Mat(new Color(0.99f,0.99f,0.97f), true);
    if (key == "lance") return Mat(new Color(1f,0.80f,0.16f), true);
    if (key == "paint") return Mat(paint, false, 1);      // glossy car paint
    if (key == "wall") return Mat(paint);
    if (key == "window") return windowMat;
    if (key == "glass") return Mat(new Color(0.07f,0.15f,0.26f), false, 1);
    if (key == "chrome" || key == "hub" || key == "guardrail")
      return Mat(new Color(0.74f,0.76f,0.80f), false, 1);
    if (key == "asphalt" || key == "asphalt2") {
      var am = Mat(palette[key], false, 2);                // wet-look roads
      if (am.HasProperty("_Cull")) am.SetFloat("_Cull", 0f); // next24 green highway: asphalt never culled away
      return am;
    }
    if (key.StartsWith("sky_") || key == "cloud" || key == "cloudshade")
      return Mat(palette[key], true);                      // unlit sky/clouds
    Color c;
    if (unlitPalette.TryGetValue(key, out c)) return Mat(c, true);
    if (palette.TryGetValue(key, out c)) return Mat(c);
    return Mat(new Color(0.7f, 0.7f, 0.7f));
  }

  // Spawn a model asset. Returns null if the asset failed to load so
  // callers can fall back to a primitive and the game never breaks.
  static GameObject SpawnModel(Transform parent, string name, Vector3 pos,
                               Vector3 scale, float rotY, Color paint,
                               bool castShadow = true) {
    GameObject tpl;
    if (!modelCache.TryGetValue(name, out tpl)) {
      tpl = Resources.Load<GameObject>("Models/" + name);
      modelCache[name] = tpl;
    }
    if (!tpl) return null;
    var go = Instantiate(tpl);
    go.name = name;
    go.transform.SetParent(parent, false);
    go.transform.position = pos;
    go.transform.localScale = scale;
    go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
    foreach (var r in go.GetComponentsInChildren<Renderer>()) {
      // OBJ import merges parts into one mesh with a submesh per
      // usemtl material; assign palette materials by imported
      // material name, falling back to the part-name suffix.
      var mats = r.sharedMaterials;
      if (mats != null && mats.Length > 0 && mats[0]) {
        var assigned = new Material[mats.Length];
        for (int i = 0; i < mats.Length; i++)
          assigned[i] = PaletteMat(mats[i] ? mats[i].name : "", paint);
        r.sharedMaterials = assigned;
      } else {
        string n = r.gameObject.name;
        int cut = n.LastIndexOf('_');
        string key = cut >= 0 ? n.Substring(cut + 1) : "";
        r.sharedMaterial = PaletteMat(key, paint);
      }
      r.enabled = true;
      r.allowOcclusionWhenDynamic = false;
      r.shadowCastingMode = castShadow
        ? UnityEngine.Rendering.ShadowCastingMode.On
        : UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    return go;
  }

  static GameObject SpawnModelPitch(Transform parent, string name,
      Vector3 pos, Vector3 scale, float rotY, float pitchDeg,
      Color paint, bool castShadow = true) {
    var go = SpawnModel(parent, name, pos, scale, rotY, paint, castShadow);
    if (go) go.transform.rotation = Quaternion.Euler(pitchDeg, rotY, 0f);
    return go;
  }
  // Instantiate now if near spawn, else queue for lazy build near taxi.
  void QueueProp(Transform parent, string model, Vector3 pos,
                 Vector3 scale, float rotY, bool shadow = false,
                 float pitch = 0f, bool stripBarriers = false) {
    QueuePropSolid(parent, model, pos, scale, rotY, shadow, pitch,
                   0f, 0f, 0f, 0f, 0f, 2400f, stripBarriers);
  }
  // next17 BARRIERS ONLY AT ROAD EDGES: where a highway/avenue
  // chunk crosses another road (city junction mess, Max
  // screenshot: guardrails/barriers across the drivable road
  // blocking the taxi at 0 MPH), hide the median/barrier/
  // guardrail/posts parts of that chunk. Asphalt stays.
  static void StripBarriers(GameObject go) {
    if (!go) return;
    foreach (var r in go.GetComponentsInChildren<Renderer>(true)) {
      string n = r.gameObject.name.ToLowerInvariant();
      if (n.Contains("guardrail") || n.Contains("barrier") ||
          n.Contains("median") || n.Contains("posts") ||
          n.Contains("reflectors") || n.Contains("apron") ||
          n.Contains("embankment"))
        r.enabled = false;
    }
  }
  bool ChunkCrossesRoad(Vector3 mid) {
    return ChunkCrossesRoadSeg(mid, mid, null);
  }
  // next22 guardrails never through road/taxi (Max portrait
  // screenshot: rails diagonal across the cab). Old check tested
  // only the chunk MIDPOINT against interstates, so a crossing
  // near a chunk end -- or any avenue crossing -- kept its
  // guardrails/median/apron straight across the drivable road.
  // Now sample the WHOLE chunk segment against interstates AND
  // connector/exit avenues (excluding its own line), plus the
  // city grid zone. Barriers only survive on clean road edges.
  bool ChunkCrossesRoadSeg(Vector3 p0, Vector3 p1,
                           List<Vector3> own) {
    Vector3 mid = (p0 + p1) / 2f;
    // next25 highway system: strip zone 700/560 -> 445 so
    // median + guardrails are VISIBLE on the route out of town
    // (grid streets end at 430; crossing check still strips
    // rails that would cross another drivable road)
    if (DistToCities(mid) < 445f) return true;
    float len = Vector3.Distance(p0, p1);
    int samples = Mathf.Clamp(Mathf.CeilToInt(len / 24f), 1, 14);
    for (int si = 0; si <= samples; si++) {
      Vector3 q = Vector3.Lerp(p0, p1, (float)si / samples);
      if (DistToCities(q) < 445f) return true;
      foreach (var lines in new[] { roadLines, connectorLines }) {
        foreach (var line in lines) {
          if (line == own) continue;
          if (LineFar(line, q, 52f)) continue;
          for (int i = 0; i + 1 < line.Count; i++) {
            Vector3 a = line[i], ab = line[i+1] - a; ab.y = 0f;
            float seg2 = ab.sqrMagnitude; if (seg2 < 1f) continue;
            float t = Mathf.Clamp01(Vector3.Dot(q - a, ab) / seg2);
            Vector3 d = q - (a + ab * t); d.y = 0f;
            if (d.magnitude < 58f) return true; // next26 big decks
          }
        }
      }
    }
    return false;
  }
  void QueuePropSolid(Transform parent, string model, Vector3 pos,
                 Vector3 scale, float rotY, bool shadow, float pitch,
                 float halfX, float halfZ, float solidRot,
                 float height, float radius, float immediateR = 1500f, // next19 load fast
                 bool stripBarriers = false) {
    var pp = new PendingProp { parent = parent, model = model,
      pos = pos, scale = scale, rotY = rotY, pitch = pitch,
      shadow = shadow, hasSolid = height > 0f,
      solidHalfX = halfX, solidHalfZ = halfZ, solidRot = solidRot,
      solidHeight = height, solidRadius = radius,
      stripBarriers = stripBarriers };
    if (Vector3.Distance(pos, spawnApproxPos) < immediateR) {
      var spawned = SpawnModelPitch(parent, model, pos, scale, rotY,
                      pitch, Color.white, shadow);
      if (stripBarriers) StripBarriers(spawned);
      AddPendingSolid(pp);
      return;
    }
    pendingProps.Add(pp);
  }
  void AddPendingSolid(PendingProp pp) {
    if (!pp.hasSolid) return;
    if (pp.solidRadius > 0f)
      AddSolidCircle(pp.pos, pp.solidRadius, pp.solidHeight);
    else
      AddSolid(pp.pos, pp.solidHalfX, pp.solidHalfZ, pp.solidRot,
               pp.solidHeight);
  }
  // next18 STABILITY: reused scratch lists (no per-tick allocs),
  // squared distances, single-pass removal (was Remove(pp) in a
  // loop = O(n*budget) over tens of thousands of queued props),
  // spawn radius 7500 -> 4300 (fog/cull hide beyond that; road decks FIRST
  // + nearest, so the road never vanishes).
  readonly List<int> ppCand = new List<int>();
  readonly List<float> ppCandD = new List<float>();
  readonly List<int> ppOrder = new List<int>();
  readonly List<PendingProp> ppChosen = new List<PendingProp>();
  readonly HashSet<int> ppChosenIdx = new HashSet<int>();
  void ProcessPendingProps(Vector3 tp, int budget) {
    ppCand.Clear(); ppCandD.Clear(); ppOrder.Clear();
    ppChosen.Clear(); ppChosenIdx.Clear();
    float r2 = 9000f * 9000f; // next30 decks spawn far ahead, no green void
    for (int i = 0; i < pendingProps.Count; i++) {
      float d2 = (pendingProps[i].pos - tp).sqrMagnitude;
      if (d2 <= r2) { ppCand.Add(i); ppCandD.Add(d2); }
    }
    for (int i = 0; i < ppCand.Count; i++) ppOrder.Add(i);
    Vector3 aheadDir = taxi ? taxi.transform.forward : Vector3.forward;
    aheadDir.y = 0f;
    if (aheadDir.sqrMagnitude > 0.01f) aheadDir.Normalize();
    ppOrder.Sort((x, y) => {
      var a = pendingProps[ppCand[x]]; var b = pendingProps[ppCand[y]];
      bool da = a.model == "highway_1000" || a.model == "avenue_100" ||
                a.model == "road_joint" || a.model == "bridge" ||
                a.model == "ramp_wedge";
      bool db = b.model == "highway_1000" || b.model == "avenue_100" ||
                b.model == "road_joint" || b.model == "bridge" ||
                b.model == "ramp_wedge";
      if (da != db) return da ? -1 : 1;
      // next28: decks AHEAD of the taxi spawn before decks behind,
      // so the road in view is never the missing piece
      float sa = ppCandD[x] - 900f * 900f *
        Mathf.Max(0f, Vector3.Dot((a.pos - tp).normalized, aheadDir));
      float sb = ppCandD[y] - 900f * 900f *
        Mathf.Max(0f, Vector3.Dot((b.pos - tp).normalized, aheadDir));
      return sa.CompareTo(sb);
    });
    for (int i = 0; i < ppOrder.Count && ppChosen.Count < budget; i++) {
      int idx = ppCand[ppOrder[i]];
      ppChosen.Add(pendingProps[idx]); ppChosenIdx.Add(idx);
    }
    if (ppChosen.Count > 0) {
      int w = 0;
      for (int i = 0; i < pendingProps.Count; i++)
        if (!ppChosenIdx.Contains(i)) pendingProps[w++] = pendingProps[i];
      pendingProps.RemoveRange(w, pendingProps.Count - w);
    }
    foreach (var pp in ppChosen)
      if (pp.parent) {
        var spawned2 = SpawnModelPitch(pp.parent, pp.model, pp.pos,
                        pp.scale, pp.rotY, pp.pitch, Color.white,
                        pp.shadow);
        if (pp.stripBarriers) StripBarriers(spawned2);
        AddPendingSolid(pp); // solid only once model is visible
      }
  }
  // ---------------- world: model instances only ----------------
  void RegisterCull(GameObject go, Vector3 center, float radius) {
    cullGroups.Add(go); cullCenters.Add(center); cullRadii.Add(radius);
  }
  // LOAD HANG FIX (next13, 2026-12-17): distance queries over
  // thousands of road/connector segments ran millions of times
  // during Start (scatter, avenues, terrain) and froze the Unity
  // loading bar. Per-line bounds reject far lines in O(1).
  readonly Dictionary<List<Vector3>, Vector4> lineBounds =
    new Dictionary<List<Vector3>, Vector4>();
  Vector4 LineBounds(List<Vector3> line) {
    Vector4 b;
    if (lineBounds.TryGetValue(line, out b) &&
        (int)b.w == line.Count) return b;
    float minX = 1e9f, minZ = 1e9f, maxX = -1e9f, maxZ = -1e9f;
    foreach (var q in line) {
      minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x);
      minZ = Mathf.Min(minZ, q.z); maxZ = Mathf.Max(maxZ, q.z);
    }
    b = new Vector4(minX, minZ, maxX, line.Count);
    // pack maxZ into a second cache via bounds2
    lineBounds[line] = b; lineBounds2[line] = maxZ;
    return b;
  }
  readonly Dictionary<List<Vector3>, float> lineBounds2 =
    new Dictionary<List<Vector3>, float>();
  bool LineFar(List<Vector3> line, Vector3 p, float best) {
    Vector4 b = LineBounds(line);
    float maxZ = lineBounds2[line];
    float dx = Mathf.Max(Mathf.Max(b.x - p.x, p.x - b.z), 0f);
    float dz = Mathf.Max(Mathf.Max(b.y - p.z, p.z - maxZ), 0f);
    return dx * dx + dz * dz > best * best;
  }
  float DistToRoads(Vector3 p) { return DistToLines(roadLines, p); }
  float DistToCities(Vector3 p) {
    float best = 1e9f;
    foreach (var c in cityPos.Values) best = Mathf.Min(best, Vector3.Distance(p, c));
    return best;
  }
  float DistToLines(List<List<Vector3>> lines, Vector3 p) {
    float best = 1e9f;
    foreach (var line in lines) {
      if (LineFar(line, p, best)) continue;
      for (int i = 0; i + 1 < line.Count; i++) {
        Vector3 a = line[i], ab = line[i+1] - a; ab.y = 0f;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
        float d = Vector3.Distance(p, a + ab * t);
        if (d < best) best = d;
      }
    }
    return best;
  }
  float DistToConnectors(Vector3 p) { return DistToLines(connectorLines, p); }
  float DistToLinesExcept(List<List<Vector3>> lines, Vector3 p,
                          List<Vector3> except) {
    float best = 1e9f;
    foreach (var line in lines) {
      if (line == except) continue;
      if (LineFar(line, p, best)) continue;
      for (int i = 0; i + 1 < line.Count; i++) {
        Vector3 a = line[i], ab = line[i+1] - a; ab.y = 0f;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) /
                                Mathf.Max(1f, ab.sqrMagnitude));
        float d = Vector3.Distance(p, a + ab * t);
        if (d < best) best = d;
      }
    }
    return best;
  }
  // True if p (with margin) clears every generic city grid street
  // band, so roadside buildings never sit on a grid street.
  bool ClearOfGridStreets(Vector3 p, float margin) {
    int near = NearestCity(p);
    Vector3 d = p - cityPos[CityData.Cities[near].n]; d.y = 0f;
    if (Mathf.Abs(d.x) > 452f || Mathf.Abs(d.z) > 452f) return true;
    foreach (float st in new[] { -300f,-180f,-60f,0f,60f,180f,300f })
      if (Mathf.Abs(d.x - st) < margin ||
          Mathf.Abs(d.z - st) < margin) return false;
    return true;
  }
  // Roadside density placement rule (next16): clear of water, grid
  // streets, every OTHER avenue and every highway (own line is
  // the road being lined). No building on a road, ever.
  bool RoadsideClear(Vector3 p, List<Vector3> own, bool isHighway) {
    if (PointInWaterWorld(p)) return false;
    if (!ClearOfGridStreets(p, 25f)) return false;
    if (isHighway)
      return DistToLinesExcept(connectorLines, p, null) > 40f &&
             DistToLinesExcept(roadLines, p, own) > 56f; // next26 big highway
    return DistToLinesExcept(roadLines, p, null) > 56f &&
           DistToLinesExcept(connectorLines, p, own) > 42f; // next26
  }
  // Distance to the nearest REAL street ribbon edge in a real city
  // (negative = on the street). Used for placement validation:
  // buildings/props must never sit on a road (Max, 2026-12-16).
  float RealStreetClearance(string city, Vector3 worldP) {
    RealCities.Info info;
    if (!RealCities.ByCity.TryGetValue(city, out info)) return 1e9f;
    Vector3 c = cityPos[city];
    float lx = worldP.x - c.x, lz = worldP.z - c.z;
    float best = 1e9f;
    for (int i = 0; i < info.segs.GetLength(0); i++) {
      float ax = info.segs[i,0], az = info.segs[i,1];
      float dx = info.segs[i,2] - ax, dz = info.segs[i,3] - az;
      float seg2 = dx*dx + dz*dz;
      float t = seg2 > 0f ? Mathf.Clamp01(
        ((lx-ax)*dx + (lz-az)*dz) / seg2) : 0f;
      float px = ax + dx*t - lx, pz = az + dz*t - lz;
      float d = Mathf.Sqrt(px*px + pz*pz) - info.segs[i,4];
      if (d < best) best = d;
    }
    return best;
  }
  // Hard placement rule: a footprint of the given radius centered at
  // p must clear every interstate, connector avenue and real street
  // (plus setback). Returns true only when fully clear.
  bool ClearOfRoads(Vector3 p, float radius, string city = null) {
    if (DistToRoads(p) < radius + 34f) return false; // next26 big highway
    if (DistToConnectors(p) < radius + 20f) return false; // next26
    // next20 SPAWN BLACK WALL root cause: this check never knew
    // about generic city GRID streets, so landmarks (One WTC at
    // (-6,6), 90u dead ahead of spawn, dark glass, 157 tall)
    // spawned IN the spawn street. Grid bands are roads too.
    if (!ClearOfGridStreets(p, radius + 10f)) return false;
    if (city != null && RealStreetClearance(city, p) < radius + 2.5f)
      return false;
    return true;
  }
  // True inside a real downtown (or generic city pad) + pad.
  // NOTHING generic may spawn in there: no scatter, bridges,
  // overpasses, gantries, shields, avenues, landmarks solids --
  // the decorative bridge at (40.70,-74.02) snapped onto the NYC
  // spawn street was the huge structure blocking the taxi.
  bool InsideDowntown(Vector3 p, float pad = 0f) {
    foreach (var c in CityData.Cities) {
      Vector3 d = p - cityPos[c.n]; d.y = 0f;
      RealCities.Info ri;
      if (RealCities.ByCity.TryGetValue(c.n, out ri) &&
          ri.radiusX > 0f) {
        // ELLIPSE extent: NYC is ~464u wide but 715u tall; the old
        // circle pushed connector avenues 280u past the east/west
        // street edge, leaving the grass gap Max drove into.
        float ex = d.x / (ri.radiusX + pad);
        float ez = d.z / (ri.radiusZ + pad);
        if (ex * ex + ez * ez < 1f) return true;
      } else {
        float r = cityRadius[c.n] + pad;
        if (d.sqrMagnitude < r * r) return true;
      }
    }
    return false;
  }
  // downtown extent in a given direction (ellipse radius)
  float DowntownDirRadius(string city, Vector3 dir) {
    RealCities.Info ri;
    if (RealCities.ByCity.TryGetValue(city, out ri) && ri.radiusX > 0f) {
      float q = (dir.x * dir.x) / (ri.radiusX * ri.radiusX) +
                (dir.z * dir.z) / (ri.radiusZ * ri.radiusZ);
      return q > 0f ? 1f / Mathf.Sqrt(q) : ri.radius;
    }
    return cityRadius[city];
  }
  // ---- REAL elevation (Terrarium DEM, ElevationData.cs) ----
  // next21 elevations + real better water: stronger DEM, graded roads, rivers/lakes/coasts blocked
  float ElevMeters(float lat, float lon) {
    float x = Mathf.Clamp((lon + 126f) / 0.5f, 0f, 121.999f);
    float z = Mathf.Clamp((lat - 16.8f) / 0.5f, 0f, 75.999f);
    int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z);
    float fx = x - i, fz = z - j;
    float a = ElevationData.Grid[j, i], b = ElevationData.Grid[j, i+1];
    float c = ElevationData.Grid[j+1, i], d = ElevationData.Grid[j+1, i+1];
    return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
  }
  // Terrain surface height at a world point, mirroring
  // make_models.py: log-compressed DEM, damped flat near
  // roads/cities (graded corridors under the decks).
  // DEM height mapping mirrored from Tools/make_models.py
  // elev_height: log-compressed Terrarium DEM (real locations/order,
  // compressed vertical). Rockies ~46u, Appalachians ~26u, plains
  // ~20u, coastal plain ~1u. Deck = 55% (graded passes).
  static float ElevHeight(float meters) {
    return 20f * Mathf.Log(1f + Mathf.Max(0f, meters) / 220f); // next21 elevations stronger DEM
  }
  static float Smooth01(float a, float b, float x) {
    float t = Mathf.Clamp01((x - a) / (b - a));
    return t * t * (3f - 2f * t);
  }
  float TerrainY(Vector3 p) {
    Vector3 m = p + CityData.WorldOffset;
    float lon = m.x / CityData.KX + CityData.CLON;
    float lat = m.z / CityData.KZ + CityData.CLAT;
    float h = ElevHeight(ElevMeters(lat, lon));
    float deck = h * 0.60f; // next21 graded deck
    // next25 HIGHWAY IN GROUND: terrain corridor was 200-1500u
    // around the STRAIGHT city-city line while the real highway
    // bends up to ~730u off it, and coarse 457x586u terrain
    // triangles interpolated up through the deck (top ~deck+0.5).
    // Corridor now 900-2600u and sunk 0.65u under deck height,
    // mirrored in make_models.py make_terrain.
    float yRoad = -0.65f + deck +
      (h - deck) * Smooth01(900f, 2600f, DistToRoads(p));
    return yRoad * Smooth01(260f, 1300f, DistToCities(p));
  }
  // nearest point on a polyline set: distance + interpolated deck Y
  float NearestLineY(List<List<Vector3>> lines, Vector3 p,
                     out float dist) {
    dist = 1e9f; float bestY = 0f;
    foreach (var line in lines) {
      if (LineFar(line, p, dist)) continue;
      for (int i = 0; i + 1 < line.Count; i++) {
        Vector3 a = line[i], ab = line[i+1] - a; ab.y = 0f;
        float seg2 = ab.sqrMagnitude;
        if (seg2 < 1f) continue;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / seg2);
        Vector3 q = a + ab * t;
        float d = Vector3.Distance(p, q);
        if (d < dist) {
          dist = d;
          bestY = Mathf.Lerp(line[i].y, line[i+1].y, t);
        }
      }
    }
    return bestY;
  }
  bool OnBridgeDeck(Vector3 p) {
    foreach (var bd in bridgeDecks) {
      Vector3 ab = bd.b - bd.a; ab.y = 0f;
      float t = Mathf.Clamp01(Vector3.Dot(p - bd.a, ab) /
                              Mathf.Max(1f, ab.sqrMagnitude));
      Vector3 q = bd.a + ab * t;
      if (Vector3.Distance(p, q) < bd.half) return true;
    }
    return false;
  }
  // Real water where it belongs (Max next15): river ribbons
  // (Hudson, East River, Mississippi, Missouri, Colorado, Ohio,
  // Columbia, Rio Grande...), Great Lakes + big lakes, coasts
  // via DEM below sea level. Same lat/lon data as the river /
  // terrain models in Tools/make_models.py.
  static readonly float[][] RiverPts = {
    new float[] { 47.5f,-95.2f,46.8f,-92.1f,45.0f,-93.3f,43.5f,-91.2f,41.8f,-90.6f,40.4f,-91.4f,38.8f,-90.2f,37.0f,-89.2f,35.2f,-90.1f,33.5f,-91.0f,31.5f,-91.4f,30.4f,-91.2f,29.95f,-90.1f,29.2f,-89.4f }, // river_mississippi
    new float[] { 45.9f,-111.5f,47.5f,-110.7f,48.0f,-106.6f,47.0f,-103.0f,46.8f,-100.8f,45.5f,-100.3f,43.5f,-98.5f,42.5f,-96.4f,41.3f,-95.9f,39.8f,-94.6f,39.1f,-94.6f,38.8f,-90.2f }, // river_missouri
    new float[] { 40.3f,-105.8f,39.3f,-108.6f,38.6f,-109.6f,37.0f,-111.5f,36.1f,-112.1f,35.2f,-114.6f,34.3f,-114.2f,32.7f,-114.6f,31.8f,-114.8f }, // river_colorado
    new float[] { 37.8f,-107.5f,35.7f,-105.9f,35.1f,-106.7f,32.3f,-106.8f,31.8f,-106.5f,29.3f,-104.0f,27.5f,-99.5f,26.0f,-97.2f }, // river_riogrande
    new float[] { 43.9f,-73.9f,42.7f,-73.8f,41.7f,-73.9f,40.9f,-73.95f,40.7f,-74.02f,40.55f,-74.05f }, // river_hudson
    new float[] { 40.87f,-73.93f,40.78f,-73.95f,40.72f,-73.97f,40.65f,-74.02f }, // river_eastriver
    new float[] { 39.6f,-78.6f,39.1f,-77.8f,38.9f,-77.05f,38.3f,-76.9f,38.0f,-76.3f }, // river_potomac
    new float[] { 42.0f,-75.2f,41.0f,-75.0f,40.2f,-74.9f,39.9f,-75.15f,39.5f,-75.5f }, // river_delaware
    new float[] { 42.1f,-75.9f,41.2f,-76.0f,40.3f,-76.9f,39.55f,-76.1f }, // river_susquehanna
    new float[] { 35.95f,-83.9f,35.0f,-85.3f,34.7f,-87.6f,37.05f,-88.4f }, // river_tennessee
    new float[] { 38.6f,-106.3f,38.0f,-102.8f,37.7f,-97.3f,35.4f,-94.4f,34.8f,-92.3f,33.9f,-91.1f }, // river_arkansas
    new float[] { 34.6f,-100.5f,33.9f,-96.6f,33.6f,-94.0f,32.5f,-93.7f,31.3f,-91.8f }, // river_red
    new float[] { 43.8f,-110.7f,42.6f,-114.5f,43.6f,-116.9f,45.9f,-117.0f,46.2f,-119.0f }, // river_snake
    new float[] { 41.3f,-122.3f,40.6f,-122.4f,39.5f,-121.9f,38.6f,-121.5f }, // river_sacramento
    new float[] { 43.6f,-76.2f,44.1f,-76.5f,44.9f,-75.0f,45.5f,-73.6f }, // river_stlawrence
    new float[] { 42.9f,-82.5f,42.3f,-83.1f,41.9f,-83.2f }, // river_detroit
    new float[] { 42.9f,-78.9f,43.25f,-79.05f }, // river_niagara
    new float[] { 34.4f,-83.1f,33.5f,-81.9f,32.1f,-81.1f }, // river_savannah
    new float[] { 32.4f,-86.3f,31.5f,-87.1f,30.7f,-87.9f }, // river_alabama
    new float[] { 49.0f,-117.6f,46.2f,-119.0f,45.7f,-121.5f,46.2f,-123.9f }, // river_columbia
    new float[] { 40.4f,-80.0f,39.1f,-84.5f,38.3f,-85.8f,37.8f,-87.9f,37.0f,-89.2f }, // river_ohio
  };
  static readonly float[] LakePts = { 47.0f,-88.0f,2.6f,1.1f,44.0f,-87.0f,1.1f,2.0f,44.5f,-82.5f,1.6f,1.9f,42.2f,-81.0f,2.0f,0.75f,43.6f,-77.8f,1.8f,0.65f,41.2f,-112.6f,0.75f,0.55f,26.9f,-80.8f,0.42f,0.36f,44.5f,-73.35f,0.28f,1.0f,39.1f,-120.0f,0.3f,0.22f,33.3f,-115.85f,0.28f,0.45f,37.0f,-111.3f,0.55f,0.3f,36.1f,-114.7f,0.45f,0.22f,35.9f,-114.6f,0.2f,0.35f,48.0f,-94.6f,0.9f,0.45f,43.9f,-103.4f,0.25f,0.18f,31.5f,-93.8f,0.35f,0.25f };
  List<Vector4> riverSegs;
  bool PointInWaterWorld(Vector3 p) {
    Vector3 m = p + CityData.WorldOffset;
    float lon = m.x / CityData.KX + CityData.CLON;
    float lat = m.z / CityData.KZ + CityData.CLAT;
    for (int i = 0; i + 3 < LakePts.Length; i += 4) {
      float ex = (lon - LakePts[i+1]) / LakePts[i+2];
      float ez = (lat - LakePts[i]) / LakePts[i+3];
      if (ex*ex + ez*ez < 1f) return true; // Great Lakes etc
    }
    if (ElevMeters(lat, lon) < -8f) return true; // ocean / coast
    if (riverSegs == null) {
      riverSegs = new List<Vector4>();
      foreach (var pts in RiverPts)
        for (int i = 0; i + 3 < pts.Length; i += 2) {
          Vector3 a = CityData.Proj(pts[i], pts[i+1]);
          Vector3 b = CityData.Proj(pts[i+2], pts[i+3]);
          riverSegs.Add(new Vector4(a.x, a.z, b.x, b.z));
        }
    }
    foreach (var g in riverSegs) {
      float dx = g.z - g.x, dz = g.w - g.y;
      float t = Mathf.Clamp01(((p.x-g.x)*dx + (p.z-g.y)*dz) /
                              Mathf.Max(1f, dx*dx + dz*dz));
      float ex = p.x - (g.x + dx*t), ez = p.z - (g.y + dz*t);
      if (ex*ex + ez*ez < 23f * 23f) return true; // river ribbon
    }
    return false;
  }
  // Water is NOT drivable (taxi-on-river defect): only bridge/tunnel
  // decks, street ribbons over water, avenues and interstates cross.
  bool WaterBlocked(Vector3 p) {
    // city grid pad is built land over the river ribbons (Hudson
    // passes through NYC center under the pad): never block on
    // the pad, that read as an invisible wall on dry ground
    // next19: NO blanket city-pad exemption -- that made the
    // Hudson/East River drivable blue void around NYC. Only
    // actual decks below (bridge/connector/interstate/grid
    // street bands) cross water.
    if (OnPortalIsland(p)) return false; // next29 island pads
    if (!PointInWaterWorld(p)) return false;
    if (OnBridgeDeck(p)) return false;
    if (DistToConnectors(p) < 17f) return false; // next26 big avenue
    float rd; NearestLineY(roadLines, p, out rd);
    if (rd < 30f) return false; // next26 big highway deck
    int near = NearestCity(p);
    string cn = CityData.Cities[near].n;
    if (RealCities.ByCity.ContainsKey(cn) &&
        RealStreetClearance(cn, p) < 2.5f) return false;
    // city grid streets cross rivers on bridges: on a grid
    // street band = on a deck, never blocked mid-crossing
    Vector3 gd = p - cityPos[cn]; gd.y = 0f;
    if (Mathf.Abs(gd.x) < 432f && Mathf.Abs(gd.z) < 432f) {
      // streets at multiples of 60 (-300..300): distance to the
      // nearest street centerline on each axis
      float rx = ((gd.x % 60f) + 60f) % 60f;
      float rz = ((gd.z % 60f) + 60f) % 60f;
      float sx = Mathf.Min(rx, 60f - rx);
      float sz = Mathf.Min(rz, 60f - rz);
      if (Mathf.Min(sx, sz) < 10f) return false;
    }
    return true;
  }
  float GroundHeightAt(Vector3 p) {
    if (OnPortalIsland(p)) return 0.34f; // next29 island grid deck
    // NEVER below the road surface (Max: "don't go through the
    // roads"): deck heights come from the same polylines the road
    // models are placed on; bridge decks interpolate endpoint Y.
    foreach (var bd in bridgeDecks) {
      Vector3 ab = bd.b - bd.a; ab.y = 0f;
      float t = Mathf.Clamp01(Vector3.Dot(p - bd.a, ab) /
                              Mathf.Max(1f, ab.sqrMagnitude));
      if (Vector3.Distance(p, bd.a + ab * t) < bd.half)
        return Mathf.Lerp(bd.a.y, bd.b.y, t) + 0.42f;
    }
    if (WaterBlocked(p)) return -0.55f; // splash sink, pushback follows
    int near = NearestCity(p);
    var c = CityData.Cities[near];
    if (RealCities.ByCity.ContainsKey(c.n) &&
        Vector3.Distance(p, cityPos[c.n]) < cityRadius[c.n] + 160f)
      return RealStreetClearance(c.n, p) < 6f ? 0.34f
             : TerrainY(p) + 0.34f;
    float rd; float ry = NearestLineY(roadLines, p, out rd);
    float cd; float cy = NearestLineY(connectorLines, p, out cd);
    float deckY = -1e9f;
    if (rd < 31f) deckY = Mathf.Max(deckY, ry + 0.46f); // next26
    if (cd < 18f) deckY = Mathf.Max(deckY, cy + 0.34f); // next26
    if (deckY > -1e8f) return deckY; // highest deck wins at merges
    if (!RealCities.ByCity.ContainsKey(c.n)) {
      Vector3 d = p - cityPos[c.n]; d.y = 0f;
      if (Mathf.Abs(d.x) < 432f && Mathf.Abs(d.z) < 432f) return 0.34f;
    }
    return TerrainY(p) + 0.34f;
  }
  // Spawn/reset point in a proper lane: real street for real
  // cities, east street right lane for generic grids.
  void CitySpawn(int cityIdx, out Vector3 pos, out float yaw) {
    var c = CityData.Cities[cityIdx];
    RealCities.Info info;
    if (RealCities.ByCity.TryGetValue(c.n, out info)) {
      pos = cityPos[c.n] + new Vector3(info.spawn.x, 0.34f, info.spawn.y);
      yaw = info.spawnYaw;
    } else {
      pos = cityPos[c.n] + new Vector3(-96f, 0.34f, -4.2f); // next19 long daylight street view
      yaw = 90f;
    }
    // guaranteed open street view: if taxi/camera/ahead corridor
    // is obstructed, step along the street until it is clear
    if (!SpawnCorridorClear(pos, yaw)) {
      float r = yaw * Mathf.Deg2Rad;
      Vector3 fwd = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
      foreach (float off in new[] { 18f, -18f, 36f, -36f, 60f,
                                    -60f, 90f, -90f, 130f }) {
        Vector3 cand = pos + fwd * off;
        if (SpawnCorridorClear(cand, yaw)) { pos = cand; break; }
      }
    }
  }
  // Real lat/lon -> world point through a real city's local
  // exaggerated transform (landmarks at their real spots).
  Vector3 RealLocal(string city, float lat, float lon) {
    RealCities.Info info;
    if (!RealCities.ByCity.TryGetValue(city, out info))
      return CityData.Proj(lat, lon);
    float kx = 111320f * Mathf.Cos(info.centerLat * Mathf.Deg2Rad) *
               (34f / 1609.34f) * info.exaggeration;
    float kz = 110540f * (34f / 1609.34f) * info.exaggeration;
    return cityPos[city] + new Vector3((lon - info.centerLon) * kx, 0f,
                                       (lat - info.centerLat) * kz);
  }
  // TextMesh sign text mounted on a sign model (text, not geometry).
  void SignText(Transform parent, string text, Vector3 localPos,
                float size, Color c, float rotY = 0f) {
    var g = new GameObject("SignText");
    g.transform.SetParent(parent, false);
    g.transform.localPosition = localPos;
    g.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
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
  }

  // Sign text on BOTH faces, correctly oriented each side: a single
  // TextMesh reads mirrored from behind (IIXAT/EXIT live defect).
  // Face A (+Z local) rotY 180, face B (-Z local) rotY 0 -- the
  // pairing verified on the exit signs.
  void SignTextBoth(Transform parent, string text, Vector3 localPos,
                    float size, Color c, float faceOff = 0.24f) {
    // ONE camera-facing text (billboard yaw in Update). Two fixed
    // faces showed through each other mirrored/garbled live.
    var g = new GameObject("SignText");
    g.transform.SetParent(parent, false);
    g.transform.localPosition = localPos;
    var tm = g.AddComponent<TextMesh>();
    var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    if (font) { tm.font = font;
      var lr = g.GetComponent<MeshRenderer>();
      if (lr && font.material) lr.material = font.material; }
    tm.text = text; tm.fontSize = 64;
    // fit ON the board: callers sized for a much smaller glyph
    // scale; full size floated huge across the junction (next14
    // screenshot I-95 PHILADELPHIA label spanning the screen)
    tm.characterSize = size * 0.22f; // next24 floating signs smaller, on board, no floating labels
    tm.anchor = TextAnchor.MiddleCenter;
    tm.alignment = TextAlignment.Center; tm.color = c;
    billboardTexts.Add(g.transform);
  }


  // ---------------- solid world (no driving through objects) ----
  void AddSolid(Vector3 center, float halfX, float halfZ, float rotYDeg,
                float height = 40f) {
    float r = rotYDeg * Mathf.Deg2Rad;
    var b = new SolidBox { c = center, half = new Vector2(halfX, halfZ),
                           cos = Mathf.Cos(r), sin = Mathf.Sin(r),
                           height = height, radius = 0f,
                           boundR = Mathf.Sqrt(halfX*halfX + halfZ*halfZ) };
    InsertSolid(b);
  }
  void InsertSolid(SolidBox b) {
    // insert into every grid cell the footprint overlaps, so a
    // large solid is never missed (or phantom) at a cell edge
    float ext = b.boundR + 4f; // + taxi radius / camera pad
    int gx0 = Mathf.FloorToInt((b.c.x - ext) / 400f);
    int gx1 = Mathf.FloorToInt((b.c.x + ext) / 400f);
    int gz0 = Mathf.FloorToInt((b.c.z - ext) / 400f);
    int gz1 = Mathf.FloorToInt((b.c.z + ext) / 400f);
    for (int gx = gx0; gx <= gx1; gx++)
    for (int gz = gz0; gz <= gz1; gz++) {
      long key = ((long)gx << 32) | (uint)gz;
      List<SolidBox> list;
      if (!solidGrid.TryGetValue(key, out list)) {
        list = new List<SolidBox>(); solidGrid[key] = list;
      }
      list.Add(b);
    }
  }
  // Every place two drivable lines cross or merge (interstate x
  // interstate, avenue x interstate, avenue x avenue). Barrier
  // collision is exempt near these points: a guardrail/median of
  // the crossing road must never wall off the road being driven.
  void BuildCrossings() {
    var segs = new List<Vector4>(); // ax, az, bx, bz
    var segLine = new List<int>();
    int lineId = 0;
    foreach (var lines in new[] { roadLines, connectorLines }) {
      foreach (var line in lines) {
        for (int i = 0; i + 1 < line.Count; i++) {
          segs.Add(new Vector4(line[i].x, line[i].z,
                               line[i+1].x, line[i+1].z));
          segLine.Add(lineId);
        }
        lineId++;
      }
    }
    var grid = new Dictionary<long, List<int>>();
    for (int i = 0; i < segs.Count; i++) {
      Vector4 g = segs[i];
      float len = Mathf.Sqrt((g.z-g.x)*(g.z-g.x) + (g.w-g.y)*(g.w-g.y));
      int steps = Mathf.Max(1, Mathf.CeilToInt(len / 180f));
      for (int k = 0; k <= steps; k++) {
        float x = Mathf.Lerp(g.x, g.z, (float)k / steps);
        float z = Mathf.Lerp(g.y, g.w, (float)k / steps);
        long key = ((long)Mathf.FloorToInt(x / 300f) << 32) |
                   (uint)Mathf.FloorToInt(z / 300f);
        List<int> list;
        if (!grid.TryGetValue(key, out list)) {
          list = new List<int>(); grid[key] = list;
        }
        if (!list.Contains(i)) list.Add(i);
      }
    }
    var seen = new HashSet<long>();
    var crossKeys = new HashSet<long>();
    foreach (var cell in grid.Values) {
      for (int a = 0; a < cell.Count; a++)
      for (int b = a + 1; b < cell.Count; b++) {
        int i = cell[a], j = cell[b];
        if (segLine[i] == segLine[j]) continue;
        long pk = ((long)Mathf.Min(i, j) << 32) | (uint)Mathf.Max(i, j);
        if (!seen.Add(pk)) continue;
        Vector4 g = segs[i], h = segs[j];
        float rx = g.z - g.x, rz = g.w - g.y;
        float sx = h.z - h.x, sz = h.w - h.y;
        float den = rx * sz - rz * sx;
        if (Mathf.Abs(den) < 1f) continue; // parallel: merge handled
        float qx = h.x - g.x, qz = h.y - g.y;
        float t = (qx * sz - qz * sx) / den;
        float u = (qx * rz - qz * rx) / den;
        if (t < -0.02f || t > 1.02f || u < -0.02f || u > 1.02f)
          continue;
        Vector3 pt = new Vector3(g.x + rx * Mathf.Clamp01(t), 0f,
                                 g.y + rz * Mathf.Clamp01(t));
        long ck = ((long)Mathf.RoundToInt(pt.x / 30f) << 32) |
                  (uint)Mathf.RoundToInt(pt.z / 30f);
        if (crossKeys.Add(ck)) mergeCrossings.Add(pt);
      }
    }
  }
  bool NearCrossing(Vector3 p, float radius) {
    float r2 = radius * radius;
    foreach (var e in mergeCrossings) {
      float dx = e.x - p.x, dz = e.z - p.z;
      if (dx*dx + dz*dz < r2) return true;
    }
    return false;
  }
  // Measured OBJ footprints (half width/depth) so colliders match
  // the visual model exactly -- no invisible walls, no pass-through.
  static Vector2 ModelHalf(string name) {
    switch (name) {
      case "df_block_a": case "df_block_f": return new Vector2(15.3f,8.3f);
      case "df_block_b": return new Vector2(13.3f,8.3f);
      case "df_block_c": return new Vector2(16.3f,8.8f);
      case "df_block_d": return new Vector2(14.3f,8.3f);
      case "df_block_e": return new Vector2(12.3f,7.8f);
      case "df_block_g": return new Vector2(11.3f,7.8f);
      case "df_block_h": return new Vector2(17.3f,9.3f);
      case "ks_a": case "ks_b": return new Vector2(7.48f,7.48f);
      case "ks_c": case "ks_d": return new Vector2(7.04f,7.63f);
      case "ks_e": return new Vector2(7.12f,6.83f);
      case "kb_a": case "kb_c": case "kb_h": return new Vector2(4.86f,5.5f);
      case "kb_b": case "kb_g": return new Vector2(5.33f,5.2f);
      case "kb_d": return new Vector2(4.62f,4.95f);
      case "kb_e": return new Vector2(9.02f,5.54f);
      case "kb_f": return new Vector2(4.62f,5.67f);
      case "kb_i": case "kb_m": return new Vector2(6.82f,7.0f);
      case "kb_j": return new Vector2(11.32f,7.29f);
      case "kb_k": return new Vector2(11.42f,5.18f);
      case "kb_l": return new Vector2(7.54f,7.71f);
      case "kb_n": return new Vector2(12.74f,10.01f);
      case "building_gas": return new Vector2(8.0f,6.8f);
      case "building_diner": return new Vector2(3.2f,7.5f);
      case "dumpster": return new Vector2(1.44f,1.94f);
      case "cone": return new Vector2(0.44f,0.44f);
      default: return new Vector2(6f,6f);
    }
  }
  void AddSolidCircle(Vector3 center, float radius, float height = 14f) {
    // TRUE circle (was a 45-degree square whose corners stuck out
    // 41% past the pole/trunk = invisible wall, Max 2026-12-17)
    InsertSolid(new SolidBox { c = center,
      half = new Vector2(radius, radius), cos = 1f, sin = 0f,
      height = height, radius = radius, boundR = radius });
  }
  // ---- camera obstruction (black-slab screenshot fix) ----
  // True if point p is inside a solid taller than p (expanded by
  // pad) or below ground level. Solids are 2D OBBs + height.
  // next24 camera clipped building wall: wider clearance
  bool CameraObstructed(Vector3 p, float pad = 3.4f) {
    if (p.y < GroundHeightAt(p) + 0.55f) return true;
    int gx = Mathf.FloorToInt(p.x / 400f);
    int gz = Mathf.FloorToInt(p.z / 400f);
    {
      long key = ((long)gx << 32) | (uint)gz;
      List<SolidBox> list;
      if (solidGrid.TryGetValue(key, out list))
      foreach (var b in list) {
        if (p.y >= b.c.y + b.height) continue;
        Vector3 d = p - b.c; d.y = 0f;
        float rr = b.boundR + pad + 4f;
        if (d.sqrMagnitude > rr * rr) continue;
        if (b.radius > 0f) {
          if (d.magnitude <= b.radius + pad) return true;
          continue;
        }
        float lx = d.x * b.cos - d.z * b.sin;
        float lz = d.x * b.sin + d.z * b.cos;
        if (Mathf.Abs(lx) <= b.half.x + pad &&
            Mathf.Abs(lz) <= b.half.y + pad) return true;
      }
    }
    return false;
  }
  // Furthest clear point on segment head->desired (sampled), so
  // the chase camera pulls in instead of entering a building.
  // Raised variants are tried when the straight pull-in would
  // end up too close to the taxi to see it.
  Vector3 ResolveCameraPos(Vector3 head, Vector3 desired) {
    // next18 SPAWN DARK root cause: fallback sat at head+2.2,
    // inside the cab/building = giant black wall filling screen.
    // Fall back to a raised shot behind/above instead.
    Vector3 backDir = desired - head; backDir.y = 0f;
    if (backDir.sqrMagnitude < 0.01f) backDir = Vector3.back;
    backDir.Normalize();
    Vector3 best = head + backDir * 5f + Vector3.up * 8f;
    float bestDist = -1f;
    foreach (float lift in new[] { 0f, 5f, 11f, 18f }) {
      Vector3 cand = desired + Vector3.up * lift;
      float clearT = 0f;
      const int steps = 72; // next24 camera collision finer sampling
      for (int i = 1; i <= steps; i++) {
        float t = (float)i / steps;
        // ignore the first stretch: the taxi itself / its roof
        if (t > 0.18f && CameraObstructed(Vector3.Lerp(head, cand, t)))
          break;
        clearT = t;
      }
      Vector3 p = Vector3.Lerp(head, cand, clearT);
      float dist = Vector3.Distance(p, head);
      // prefer a full-length clear shot; otherwise the longest
      // clear pull-in (raised shots win only if much longer)
      float score = clearT >= 1f ? 1000f - lift : dist - lift * 0.35f;
      if (score > bestDist) { bestDist = score; best = p; }
      if (clearT >= 1f && lift == 0f) break;
    }
    // final safety: never return an obstructed point -- shrink
    // toward the taxi head and lift until clear (worst case the
    // camera sits just above/behind the cab, still seeing it)
    for (int i = 0; i < 24 && CameraObstructed(best); i++) {
      best = Vector3.Lerp(best, head + backDir * 4f + Vector3.up * 9f, 0.28f);
      best.y += 0.7f;
    }
    return best;
  }
  // Spawn corridor must be open: taxi, camera spot behind it and
  // the street ahead clear of solids (guaranteed open street view).
  bool SpawnCorridorClear(Vector3 pos, float yawDeg) {
    float r = yawDeg * Mathf.Deg2Rad;
    Vector3 fwd = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
    if (CameraObstructed(pos + Vector3.up * 1.6f, 1.6f)) return false;
    Vector3 cam = pos - fwd * 12.2f + Vector3.up * 4.4f;
    if (CameraObstructed(cam, 2.4f)) return false;
    for (float d = 8f; d <= 64f; d += 8f)
      if (CameraObstructed(pos + fwd * d + Vector3.up * 1.6f, 0.4f))
        return false;
    return true;
  }
  Vector3 ResolveTaxiCollision(Vector3 pos, Vector3 vel,
                               out Vector3 newVel, out float impact) {
    newVel = vel; impact = 0f;
    if (!taxi) return pos;
    Vector3 fwd = taxi.transform.forward; fwd.y = 0f; fwd.Normalize();
    // NO INVISIBLE WALLS (Max, 2026-12-17): guardrail/median
    // barriers do not apply at merges, intersections, on a
    // connector avenue crossing the interstate, or inside a city
    // street grid (grid streets cross the highway/avenue decks).
    // next22 invisible wall around highway junction (Max):
    // exemptions were too tight -- shallow merges are not in
    // mergeCrossings (parallel segments skipped) and the taxi
    // hit a barrier wall where avenue meets interstate.
    bool barrierExempt = NearCrossing(pos, 95f) ||
      DistToConnectors(pos) < 42f || DistToCities(pos) < 760f;
    bool medianExempt = barrierExempt || NearCrossing(pos, 80f);
    for (int iter = 0; iter < 2; iter++) {
      for (int ci = -1; ci <= 1; ci += 2) {
        Vector3 center = pos + fwd * (ci * 1.65f);
        const float R = 1.42f;
        int gx = Mathf.FloorToInt(center.x / 400f);
        int gz = Mathf.FloorToInt(center.z / 400f);
        {
          long key = ((long)gx << 32) | (uint)gz;
          List<SolidBox> list;
          if (solidGrid.TryGetValue(key, out list))
          foreach (var b in list) {
            // overhead / under-deck solids never block the taxi:
            // only objects whose top is above the taxi ground do
            if (pos.y > b.c.y + b.height - 0.4f) continue;
            Vector3 d = center - b.c; d.y = 0f;
            float rr = b.boundR + R + 2f;
            if (d.sqrMagnitude > rr * rr) continue;
            Vector3 normal; float pen;
            if (b.radius > 0f) {
              float dist = d.magnitude;
              if (dist >= b.radius + R) continue;
              normal = dist > 0.01f ? d / dist : -fwd;
              pen = b.radius + R - dist;
            } else {
            float lx = d.x * b.cos - d.z * b.sin;
            float lz = d.x * b.sin + d.z * b.cos;
            float qx = Mathf.Clamp(lx, -b.half.x, b.half.x);
            float qz = Mathf.Clamp(lz, -b.half.y, b.half.y);
            float ex = lx - qx, ez = lz - qz;
            float dist2 = ex * ex + ez * ez;
            if (dist2 > 0.0001f) {
              float dist = Mathf.Sqrt(dist2);
              if (dist >= R) continue;
              float nx = ex / dist, nz = ez / dist;
              normal = new Vector3(nx * b.cos + nz * b.sin, 0f,
                                   -nx * b.sin + nz * b.cos);
              pen = R - dist;
            } else {
              float px = b.half.x - Mathf.Abs(lx);
              float pz = b.half.y - Mathf.Abs(lz);
              float nx, nz;
              if (px < pz) { nx = lx >= 0 ? 1f : -1f; nz = 0f; pen = px + R; }
              else { nx = 0f; nz = lz >= 0 ? 1f : -1f; pen = pz + R; }
              normal = new Vector3(nx * b.cos + nz * b.sin, 0f,
                                   -nx * b.sin + nz * b.cos);
            }
            }
            pos += normal * pen; center += normal * pen;
            float vn = Vector3.Dot(newVel, normal);
            if (vn < 0f) {
              // slide along the wall: kill only the into-wall
              // component, keep tangential speed (the old 0.82x
              // total kill per substep wedged the taxi at 0 MPH)
              impact = Mathf.Max(impact,
                -vn + Mathf.Min(4f, pen * 6f));
              newVel -= normal * vn;
              newVel *= 0.985f;
            }
          }
        }
        foreach (var tc in trafficPool) {
          if (!tc.gameObject.activeSelf) continue;
          // OBB matching the visual car (halfW/halfL measured),
          // taxi circle vs box: no invisible bubble, no clip-through
          Vector3 tf = tc.transform.forward; tf.y = 0f; tf.Normalize();
          Vector3 tr = new Vector3(tf.z, 0f, -tf.x);
          Vector3 d = center - tc.transform.position; d.y = 0f;
          if (d.sqrMagnitude > 90f) continue;
          float lx = Vector3.Dot(d, tr), lz = Vector3.Dot(d, tf);
          float qx = Mathf.Clamp(lx, -tc.halfW, tc.halfW);
          float qz = Mathf.Clamp(lz, -tc.halfL, tc.halfL);
          float ex = lx - qx, ez = lz - qz;
          float dist2 = ex*ex + ez*ez;
          Vector3 normal; float pen;
          if (dist2 > 0.0001f) {
            float dist = Mathf.Sqrt(dist2);
            if (dist >= R) continue;
            normal = (tr * (ex/dist) + tf * (ez/dist)).normalized;
            pen = R - dist;
          } else {
            float px = tc.halfW - Mathf.Abs(lx);
            float pz = tc.halfL - Mathf.Abs(lz);
            if (px < pz) { normal = tr * (lx>=0?1f:-1f); pen = px + R; }
            else { normal = tf * (lz>=0?1f:-1f); pen = pz + R; }
          }
          pos += normal * pen; center += normal * pen;
          float vn = Vector3.Dot(newVel, normal);
          if (vn < 0f) {
            impact = Mathf.Max(impact, -vn);
            newVel -= normal * vn; // slide past traffic, no wedge
            newVel *= 0.985f;
          }
        }
        // next26: collide ONLY with rendered guardrail/median
        // segments (visibleBarrierSegs), never analytic lines.
        if (!barrierExempt)
        foreach (var g in visibleBarrierSegs) {
          Vector3 a = new Vector3(g.x, 0f, g.y);
          Vector3 ab = new Vector3(g.z - g.x, 0f, g.w - g.y);
          float seg2 = ab.sqrMagnitude;
          if (seg2 < 1f) continue;
          Vector3 rough = center - a; rough.y = 0f;
          if (rough.sqrMagnitude > (Mathf.Sqrt(seg2) + 40f) *
              (Mathf.Sqrt(seg2) + 40f)) continue;
          if (Mathf.Abs(Vector3.Dot(fwd, ab.normalized)) < 0.90f)
            continue; // crossing/merging: no wall
          float t = Mathf.Clamp01(Vector3.Dot(center - a, ab) / seg2);
          if (t <= 0.001f || t >= 0.999f) continue; // segment ends open (ramps)
          Vector3 closest = a + ab * t;
          Vector3 d = center - closest; d.y = 0f;
          float lat = d.magnitude;
          if (lat > 32f) continue;
          Vector3 side = lat > 0.01f ? d / lat
            : new Vector3(ab.z, 0f, -ab.x).normalized;
          float target = -1f;
          // next26 BIG highway visual: barrier half 0.57 at x0,
          // guardrail x29.5; taxi R1.42 -> centers 1.99/28.08/30.92
          if (lat < 1.99f) target = 1.99f;
          else if (lat > 28.08f && lat < 30.92f)
            target = lat < 29.5f ? 28.08f : 30.92f;
          if (target < 0f) continue;
          Vector3 normal = target > lat ? side : -side;
          float pen = Mathf.Abs(target - lat);
          pos += normal * pen; center += normal * pen;
          float vn = Vector3.Dot(newVel, normal);
          if (vn < 0f) {
            impact = Mathf.Max(impact, -vn);
            newVel -= normal * vn; newVel *= 0.99f;
          }
        }
      }
    }
    // avenue planted-median barrier (visual half-width 0.85);
    // exempt at crossings/merges/city grids (no invisible walls)
    if (!medianExempt)
    for (int ci2 = -1; ci2 <= 1; ci2 += 2) {
      Vector3 center = pos + fwd * (ci2 * 1.45f);
      foreach (var g in visibleMedianSegs) {
        Vector3 a = new Vector3(g.x, 0f, g.y);
        Vector3 ab = new Vector3(g.z - g.x, 0f, g.w - g.y);
        float seg2 = ab.sqrMagnitude;
        if (seg2 < 1f) continue;
        if (Mathf.Abs(Vector3.Dot(fwd, ab.normalized)) < 0.90f)
          continue;
        float t = Mathf.Clamp01(Vector3.Dot(center-a, ab)/seg2);
        if (t <= 0.001f || t >= 0.999f) continue;
        Vector3 d = center - (a + ab * t); d.y = 0f;
        float lat = d.magnitude;
        if (lat >= 2.6f) continue; // next26 big avenue median
        Vector3 side = lat > 0.01f ? d / lat
          : new Vector3(ab.z,0f,-ab.x).normalized;
        float pen = 2.6f - lat;
        pos += side * pen; center += side * pen;
        float vn = Vector3.Dot(newVel, side);
        if (vn < 0f) {
          impact = Mathf.Max(impact, -vn);
          newVel -= side * vn; newVel *= 0.99f;
        }
      }
    }
    // water barrier: strong pushback to nearest land + speed kill
    // (splash, no crash damage, no ding). Search rings for land.
    if (WaterBlocked(pos)) {
      Vector3 landDir = -newVel; landDir.y = 0f;
      bool found = false;
      for (float r = 5f; r <= 46f && !found; r += 5f)
        for (int k = 0; k < 16; k++) {
          float a = k * Mathf.PI / 8f;
          Vector3 cand = pos + new Vector3(Mathf.Sin(a), 0f,
                                           Mathf.Cos(a)) * r;
          if (!WaterBlocked(cand)) {
            landDir = cand - pos; landDir.y = 0f; found = true; break;
          }
        }
      if (landDir.sqrMagnitude > 0.01f) {
        landDir.Normalize();
        pos += landDir * 2.6f;
        float vn = Vector3.Dot(newVel, landDir);
        if (vn < 0f) newVel -= landDir * vn; // kill into-water speed
        newVel *= 0.45f;
      } else newVel *= 0.3f;
      if (splashCooldown <= 0f) {
        splashCooldown = 2.5f;
        PlaySfx(splashClip, 0.55f, 1f);
        ShowToast("🌊 Water! Cross on a bridge or tunnel",
                  "Turned back to shore");
      }
    }
    return pos; // y owned by TaxiController suspension
  }

  void BuildTerrain(Transform world) {
    // One America landmass model: coasts, Great Lakes, Florida,
    // biomes, farmland, mountain elevation, Canada + Mexico.
    SpawnModel(world, "terrain_america", Vector3.zero, Vector3.one,
               0f, Color.white, false);
    // sea plane under the coasts (glossy water, horizon blend)
    SpawnModel(world, "sea_plane", Vector3.zero,
               Vector3.one, 0f, Color.white, false);
    string[] rivers = { "river_hudson", "river_eastriver",
      "river_mississippi", "river_missouri",
      "river_colorado", "river_riogrande",
      "river_columbia", "river_ohio",
      "river_potomac", "river_delaware", "river_susquehanna",
      "river_tennessee", "river_arkansas", "river_red",
      "river_snake", "river_sacramento", "river_stlawrence",
      "river_detroit", "river_niagara", "river_savannah",
      "river_alabama" };
    foreach (var r in rivers)
      SpawnModel(world, r, Vector3.zero, Vector3.one, 0f, Color.white, false);
    // sky dome + sun disc models (follow the camera in Update)
    skyDome = null; // next19: dome read as dark/black wall at spawn; camera background is the sky
    sunDisc = SpawnModel(world, "sun_disc", new Vector3(0, 1800, 4200),
                         Vector3.one, 180f, Color.white, false);
    // (no floating country labels -- they read as clutter/mirrored)
    // mountain model ranges (kept clear of highways/cities)
    ScatterRange(world, 33f, 48f, -114f, -104f, 40, "mountain", 0.9f, 1.8f);
    ScatterRange(world, 34f, 44f, -84f, -74f, 24, "mountain", 0.5f, 0.95f);
    ScatterRange(world, 35f, 42f, -121.5f, -118f, 16, "mountain", 0.7f, 1.3f);
    ScatterRange(world, 42f, 48.5f, -122.5f, -121f, 14, "mountain", 0.65f, 1.2f);
  }

  // Scatter model instances in a lat/lon box, grouped into cull cells.
  void ScatterRange(Transform world, float lat0, float lat1, float lon0,
                    float lon1, int count, string model, float s0, float s1,
                    float minRoad = 320f) {
    for (int i = 0; i < count; i++) {
      Vector3 p = CityData.Proj(Random.Range(lat0, lat1), Random.Range(lon0, lon1));
      if (DistToRoads(p) < minRoad || DistToConnectors(p) < minRoad * 0.7f ||
          InsideDowntown(p, 140f)) continue;
      float sc = Random.Range(s0, s1);
      var cell = PropCell(world, p);
      p.y = TerrainY(p) - (model == "mountain" ? 7f : 0.5f);
      if (model == "mountain") {
        Vector3 mp = p + CityData.WorldOffset;
        float em = ElevMeters(mp.z / CityData.KZ + CityData.CLAT,
                              mp.x / CityData.KX + CityData.CLON);
        if (em < 850f) continue; // peaks only at real DEM height
        sc *= Mathf.Clamp(em / 2200f, 0.4f, 1.3f);
      }
      // collider = measured trunk/footprint, never canopy/bounds;
      // inserted only when the model spawns (no invisible walls)
      float shx = 0f, shz = 0f, sheight = 0f, sradius = 0f;
      if (model == "barn") { shx = 7.1f*sc; shz = 5.7f*sc; sheight = 10.6f*sc; }
      else if (model == "silo" || model == "water_tower") {
        sradius = (model == "silo" ? 3.2f : 5.6f) * sc; sheight = 22f*sc; }
      else if (model == "rock") { sradius = 2.6f*sc; sheight = 3.4f*sc; }
      else if (model == "cactus") { sradius = 0.85f*sc; sheight = 6f*sc; }
      else if (model != "mountain") { sradius = 0.36f*sc; sheight = 9f*sc; }
      QueuePropSolid(cell, model, p,
                new Vector3(sc, sc * Random.Range(0.85f, 1.25f), sc),
                Random.Range(0f, 360f), model == "mountain", 0f,
                shx, shz, 0f, sheight, sradius, 2400f);
    }
  }
  readonly Dictionary<string, Transform> propCells =
    new Dictionary<string, Transform>();
  Transform PropCell(Transform world, Vector3 p) {
    string key = Mathf.FloorToInt(p.x / 5200f) + ":" + Mathf.FloorToInt(p.z / 5200f);
    Transform cell;
    if (!propCells.TryGetValue(key, out cell)) {
      var go = new GameObject("Props" + key);
      go.transform.SetParent(world);
      Vector3 center = new Vector3(
        (Mathf.FloorToInt(p.x / 5200f) + 0.5f) * 5200f, 0f,
        (Mathf.FloorToInt(p.z / 5200f) + 0.5f) * 5200f);
      go.transform.position = center;
      cell = go.transform;
      propCells[key] = cell;
      RegisterCull(go, center, 5200f);
    }
    return cell;
  }

  void BuildScatter(Transform world) {
    // Alive America: forests east, pines west/north, cactus desert,
    // palms Florida/California, rocks, farm country, turbines.
    ScatterRange(world, 30f, 47f, -92f, -70f, 480, "tree", 1.1f, 2.0f, 95f);
    ScatterRange(world, 30f, 46f, -94f, -82f, 240, "pine", 1.2f, 2.1f, 95f);
    ScatterRange(world, 38f, 49f, -124f, -116f, 380, "pine", 1.3f, 2.3f, 95f);
    ScatterRange(world, 42f, 49f, -116f, -104f, 280, "pine", 1.2f, 2.0f, 110f);
    ScatterRange(world, 29f, 38f, -117f, -104f, 300, "cactus", 1.0f, 1.9f, 90f);
    ScatterRange(world, 29f, 42f, -118f, -104f, 240, "rock", 1.2f, 3.2f, 90f);
    ScatterRange(world, 25f, 31f, -82.5f, -79.8f, 170, "palm", 1.1f, 1.8f, 85f);
    ScatterRange(world, 32.5f, 35f, -119f, -116.8f, 130, "palm", 1.1f, 1.7f, 85f);
    ScatterRange(world, 34f, 47f, -102f, -88f, 80, "barn", 1.2f, 1.8f, 260f);
    ScatterRange(world, 34f, 47f, -102f, -88f, 64, "silo", 1.1f, 1.7f, 260f);
    ScatterRange(world, 33f, 46f, -104f, -92f, 48, "water_tower", 1.0f, 1.5f, 300f);
    // wind turbines (rotors animated in Update)
    for (int i = 0; i < 64; i++) { // next28 alive turbines
      Vector3 p = CityData.Proj(Random.Range(33f, 46f), Random.Range(-104f, -92f));
      if (DistToRoads(p) < 300f || DistToConnectors(p) < 220f ||
          InsideDowntown(p, 200f)) continue;
      p.y = TerrainY(p) - 0.5f;
      var cell = PropCell(world, p);
      float rot = Random.Range(0f, 360f);
      SpawnModel(cell, "turbine_tower", p, Vector3.one, rot, Color.white, false);
      var rotor = SpawnModel(cell, "turbine_rotor",
        p + new Vector3(Mathf.Sin(rot * Mathf.Deg2Rad) * 5.2f, 53f,
                        Mathf.Cos(rot * Mathf.Deg2Rad) * 5.2f),
        Vector3.one, rot, Color.white, false);
      if (rotor) rotors.Add(rotor.transform);
    }
    // lighthouses on the coasts
    float[,] lights = { {43.66f,-70.2f},{41.1f,-71.9f},{38.9f,-74.9f},
      {35.2f,-75.7f},{32.2f,-80.7f},{29.9f,-81.3f},{25.7f,-80.1f},
      {30.2f,-88.9f},{29.3f,-94.7f},{32.7f,-117.3f},{34.0f,-118.5f},
      {37.8f,-122.6f},{43.3f,-124.4f},{46.3f,-124.1f},{48.4f,-124.7f},
      {42.0f,-87.7f},{43.6f,-79.4f} };
    for (int i = 0; i < lights.GetLength(0); i++) {
      Vector3 p = CityData.Proj(lights[i,0], lights[i,1]);
      if (!ClearOfRoads(p, 12f)) continue;
      p.y = Mathf.Max(TerrainY(p), -0.6f) - 0.4f;
      SpawnModel(PropCell(world, p), "lighthouse", p,
                 Vector3.one * 1.15f, Random.Range(0f, 360f), Color.white);
    }
    // clouds (drift + wrap around the player in Update)
    for (int i = 0; i < 30; i++) { // next28 alive sky
      var c = SpawnModel(world, "cloud",
        new Vector3(Random.Range(-5200f, 5200f), Random.Range(300f, 520f),
                    Random.Range(-5200f, 5200f)),
        Vector3.one * Random.Range(6f, 13f), Random.Range(0f, 360f),
        Color.white, false);
      if (c) clouds.Add(c.transform);
    }
    // birds circling coasts/cities
    for (int i = 0; i < 24; i++) { // next28 alive birds
      var city = CityData.Cities[Random.Range(0, CityData.Cities.Length)];
      Vector3 center = CityData.Proj(city.lat, city.lon) +
        new Vector3(Random.Range(-500f, 500f), Random.Range(90f, 170f),
                    Random.Range(-500f, 500f));
      var b = SpawnModel(world, "bird", center, Vector3.one * 2.2f,
                         0f, Color.white, false);
      if (b) { birds.Add(b.transform); birdCenters.Add(center); }
    }
  }

  Transform worldRoot;
  void BuildCities(Transform world) {
    worldRoot = world;
    // LOAD TIME (90s live test): only build cities near spawn now;
    // far downtowns/generic grids build lazily when the player
    // approaches (cull tick), so Start() instantiates far fewer
    // model instances and Resources loads far fewer city meshes.
    Vector3 spawnApprox = cityPos[CityData.Cities[0].n];
    for (int ci = 0; ci < CityData.Cities.Length; ci++) {
      var c = CityData.Cities[ci];
      Vector3 p = cityPos[c.n];
      var city = new GameObject(c.n);
      city.transform.SetParent(world);
      city.transform.position = p;
      cityGroups.Add(city); cityGroupPos.Add(p);
      if (Vector3.Distance(p, spawnApprox) > 1800f) { // next19 load fast
        pendingCities.Add(ci);
        city.SetActive(false);
        continue;
      }
      BuildCityContent(c, p, city.transform);
    }
  }
  void BuildCityContent(CityData.City c, Vector3 p, Transform cityT) {
    RealCities.Info info;
    if (RealCities.ByCity.TryGetValue(c.n, out info)) {
      // ---- REAL downtown: OSM streets/buildings/parks/water baked
      // into one model (Tools/make_real_cities.py). Buildings were
      // validated clear of every street ribbon at bake time.
      SpawnModel(cityT, info.model, p, Vector3.one,
                 0f, Color.white, true);
      for (int i = 0; i < info.solids.GetLength(0); i++) {
        if (info.solids[i,2] <= 0f) continue;
        AddSolid(p + new Vector3(info.solids[i,0], 0f, info.solids[i,1]),
                 info.solids[i,2], info.solids[i,3], info.solids[i,4]);
      }
      // real exit signs at OSM motorway junctions (validated clear
      // of the carriageway before placement)
      for (int i = 0; i < info.junctions.GetLength(0); i++) {
        // Atlanta bake has a {{0,0}} junction placeholder with an
        // EMPTY label array -- indexing it threw in BuildCities
        // and aborted Start() before taxi/HUD (black-slab hang,
        // 2026-12-16). Guard length + null before any access.
        if (info.junctionLabels == null ||
            i >= info.junctionLabels.Length) continue;
        string lab = info.junctionLabels[i];
        if (string.IsNullOrEmpty(lab) || lab == "EXIT" ||
            !lab.EndsWith(" EXIT")) continue;
        Vector3 jp = p + new Vector3(info.junctions[i,0], 0f,
                                     info.junctions[i,1]);
        foreach (var off in new[] { new Vector3(17f,0f,17f),
                                    new Vector3(-17f,0f,17f),
                                    new Vector3(17f,0f,-17f),
                                    new Vector3(-17f,0f,-17f) }) {
          Vector3 sp = jp + off;
          if (RealStreetClearance(c.n, sp) < 7f) continue;
          // face approaching drivers (toward city center); text on
          // BOTH faces so it never reads mirrored (TIXE bug)
          float faceYaw = Mathf.Atan2(p.x - sp.x, p.z - sp.z) *
                          Mathf.Rad2Deg;
          var sign = SpawnModel(cityT, "roadsign", sp,
                                Vector3.one * 1.35f, faceYaw,
                                Color.white, false);
          if (sign) {
            SignTextBoth(sign.transform,
              "EXIT " + lab.Replace(" EXIT", ""),
              new Vector3(0, 5.3f, 0f), 0.42f, Color.white);
          }
          AddSolidCircle(sp, 0.35f);
          break;
        }
      }
      // traffic signals / stop signs / street-name blades at real
      // intersections (baked from OSM endpoint clusters), each
      // validated clear of the carriageway before placement
      if (info.signals != null) {
        int placedSig = 0;
        int step = Mathf.Max(1, info.signals.GetLength(0) / 150);
        for (int i = 0; i < info.signals.GetLength(0) && placedSig < 150;
             i += step) {
          Vector3 sp = p + new Vector3(info.signals[i,0], 0.34f,
                                       info.signals[i,1]);
          if (RealStreetClearance(c.n, sp) < 1.1f) continue;
          if (DistToConnectors(sp) < 15f) continue;
          float yaw = info.signals[i,2];
          bool isSignal = info.signals[i,3] < 0.5f;
          var sig = SpawnModel(cityT,
            isSignal ? "traffic_light" : "stop_sign", sp,
            Vector3.one * (isSignal ? 0.95f : 2.1f), yaw,
            Color.white, false);
          if (!sig) continue;
          placedSig++;
          if (!isSignal)
            SignTextBoth(sig.transform, "STOP",
                         new Vector3(0, 2.55f, 0f), 0.30f,
                         Color.white, 0.20f);
          AddSolidCircle(sp, 0.55f);
          string nm = (info.signalNames != null &&
                       i < info.signalNames.Length)
                      ? info.signalNames[i] : "";
          if (nm.Contains("|")) {
            var blade = SpawnModel(cityT, "street_name_sign",
              sp + new Vector3(2.2f, 0f, 2.2f), Vector3.one * 0.85f,
              yaw, Color.white, false);
            if (blade) {
              string[] parts = nm.Split('|');
              SignTextBoth(blade.transform, parts[0],
                           new Vector3(0, 6.35f, 0f), 0.42f,
                           Color.white, 0.14f);
              if (parts.Length > 1)
                SignTextBoth(blade.transform, parts[1],
                             new Vector3(0, 5.15f, 0f), 0.42f,
                             Color.white, 0.14f);
            }
          }
        }
      }
      BuildWelcomeSign(cityT, c, p);
      return;
    }
    // ---- generic city grid: DENSE flush lots, validated locally.
    // Streets at -60/0/60 (17 wide, sidewalk outer edge 13.4).
    // Each block face lot is exactly 30x16 centered (bx, bz+-8):
    // footprint spans bx+-15 / (bz+-8)+-8, flush to sidewalks,
    // never intersecting a street band. (Old lots centered bx+-13
    // with 30-wide blocks overlapped streets, and ClearOfRoads
    // vs connector avenues through the center rejected most lots
    // -> sparse city + building wall in the road, live next11.)
    SpawnModel(cityT, "city_grid", p, Vector3.one,
               0f, Color.white, false);
    bool big = c.pop >= 2.2f, mid = c.pop >= 0.9f;
    float[] blockC = { -90f, -30f, 30f, 90f };
    int lotIdx = 0;
    foreach (float bx in blockC)
    foreach (float bz in blockC)
    foreach (float oz in new[] { -8f, 8f }) {
      lotIdx++;
      Vector3 bp = p + new Vector3(bx, 0.26f, bz + oz);
      float faceRot = oz < 0f ? 180f : 0f; // front to nearest street
      int pick = (lotIdx * 7 + (int)(bx + bz)) % 12;
      if (pick == 4) { // parking lot, stalls + parked-life anchors
        SpawnModel(cityT, "df_parking", bp,
                   new Vector3(0.83f, 1f, 0.67f), 0f,
                   Color.white, false);
        SpawnModel(cityT, "cone", bp + new Vector3(13f, 0f, 6f),
                   Vector3.one * 1.4f, 0f, Color.white, false);
        SpawnModel(cityT, "dumpster", bp + new Vector3(-13f, 0f, -6f),
                   Vector3.one * 1.3f, 0f, Color.white, false);
        AddSolid(bp + new Vector3(-13f,0f,-6f), 1.87f, 2.52f, 0f, 2.9f);
        AddSolidCircle(bp + new Vector3(13f,0f,6f), 0.62f, 1.6f);
        continue;
      }
      if (pick % 3 == 1) { // Kenney pair, each ~15 wide, flush
        foreach (float kx in new[] { -7.5f, 7.5f }) {
          string km = big
            ? "ks_" + "abcde"[(lotIdx + (kx > 0 ? 2 : 0)) % 5]
            : "kb_" + "abcdefghijklmn"[(lotIdx * 3 + (kx > 0 ? 5 : 0)) % 14];
          float ky = big ? 0.55f : 1.0f; // ks towers are 32-60 tall
          Vector2 kh = ModelHalf(km);
          // fit inside the 15x16 half-lot: never into the street
          float ksx = Mathf.Min(0.95f, 7.3f / kh.x);
          float ksz = Mathf.Min(0.95f, 7.8f / kh.y);
          SpawnModel(cityT, km, bp + new Vector3(kx, 0f, 0f),
                     new Vector3(ksx, ky, ksz), faceRot,
                     Color.white, false);
          AddSolid(bp + new Vector3(kx, 0f, 0f),
                   kh.x * ksx, kh.y * ksz, 0f, big ? 30f : 18f);
        }
        continue;
      }
      string model = "df_block_" + "abcdefgh"[lotIdx % 8];
      float hy = big ? 1.9f : mid ? 1.35f : 1.0f;
      // df blocks are 22-34 wide x 15-18 deep: scale to exact lot
      Vector2 dh = ModelHalf(model);
      float dsx = Mathf.Min(0.92f, 14.8f / dh.x);
      float dsz = Mathf.Min(0.92f, 7.9f / dh.y);
      SpawnModel(cityT, model, bp, new Vector3(dsx, hy, dsz),
                 faceRot, Color.white, false);
      AddSolid(bp, dh.x * dsx, dh.y * dsz, 0f, 16f * hy);
    }
    // OUTER BLOCKS (next16 density): streets run to +-430 but
    // buildings only filled +-105, leaving empty neon fields
    // (Max screenshot). Fill the outer block ring with validated
    // lots: clear of highways/avenues so nothing sits on a road.
    foreach (float bx in new[] { -240f,-120f,120f,240f })
    foreach (float bz in new[] { -240f,-120f,120f,240f })
    foreach (float ox in new[] { -30f, 30f })
    foreach (float oz in new[] { -38f, 38f }) {
      lotIdx++;
      Vector3 bp = p + new Vector3(bx + ox, 0.26f, bz + oz);
      if (DistToRoads(bp) < 44f || DistToConnectors(bp) < 37f)
        continue; // avenue/highway crosses this lot: leave open
      int pick2 = lotIdx % 6;
      if (pick2 == 4) { // parking lot
        SpawnModel(cityT, "df_parking", bp,
                   new Vector3(0.83f, 1f, 0.67f), 0f,
                   Color.white, false);
        continue;
      }
      if (pick2 == 5) { // tree cluster
        foreach (float tx in new[] { -9f, 0f, 9f }) {
          Vector3 tp3 = bp + new Vector3(tx, 0f, (tx == 0f ? 4f : -3f));
          SpawnModel(cityT, "df_tree", tp3, Vector3.one * 1.3f,
                     (lotIdx * 41f + tx) % 360f, Color.white, false);
          AddSolidCircle(tp3, 0.52f, 10f);
        }
        continue;
      }
      string om = "df_block_" + "abcdefgh"[lotIdx % 8];
      float ohy = big ? 1.6f : mid ? 1.2f : 0.95f;
      Vector2 oh = ModelHalf(om);
      float osx = Mathf.Min(0.92f, 14.8f / oh.x);
      float osz = Mathf.Min(0.92f, 7.9f / oh.y);
      SpawnModel(cityT, om, bp, new Vector3(osx, ohy, osz),
                 oz < 0f ? 180f : 0f, Color.white, false);
      AddSolid(bp, oh.x * osx, oh.y * osz, 0f, 16f * ohy);
    }
    // edge trees along the city pad boundary: city never just
    // ends in empty field
    for (float t = -384f; t <= 384f; t += 64f) {
      foreach (var ep in new[] {
          p + new Vector3(t, 0.26f, -408f), p + new Vector3(t, 0.26f, 408f),
          p + new Vector3(-408f, 0.26f, t), p + new Vector3(408f, 0.26f, t) }) {
        if (DistToRoads(ep) < 24f || DistToConnectors(ep) < 21f)
          continue;
        string et = c.lat > 42f ? "pine" :
          (c.s == "FL" || c.s == "CA") ? "palm" : "df_tree";
        SpawnModel(cityT, et, ep, Vector3.one * 1.35f,
                   (t * 7f) % 360f, Color.white, false);
        AddSolidCircle(ep, 0.54f, 10f);
      }
    }
    if (!big) {
      var lots = new[] {
        (new Vector3(-90f, 0.26f, 98f), "building_gas", 1.6f, 180f),
        (new Vector3(90f, 0.26f, -98f), "building_diner", 1.7f, -90f),
        (new Vector3(-98f, 0f, -90f), "water_tower", 1.2f, 0f) };
      foreach (var lot in lots) {
        Vector3 lp = p + lot.Item1;
        SpawnModel(cityT, lot.Item2, lp,
                   Vector3.one * lot.Item3, lot.Item4, Color.white);
        // measured footprints (was a blanket 20x16 box that stuck
        // out past the diner/water-tower = invisible wall)
        if (lot.Item2 == "building_gas")
          AddSolid(lp + new Vector3(-2.2f, 0f, 0.4f),
                   12.8f, 10.9f, 180f, 18f);
        else if (lot.Item2 == "building_diner")
          AddSolid(lp, 5.4f, 12.8f, -90f, 13f);
        else
          AddSolidCircle(lp, 8.0f, 30f); // water tower legs
      }
    }
    // chunky trees in the gaps between lots, behind sidewalks
    for (int i = 0; i < 16; i++) {
      float t = -105f + i * 14f;
      foreach (float sx in new[] { -15.8f, 15.8f, -75.8f, 75.8f }) {
        if (Mathf.Abs(Mathf.Abs(t) - 60f) < 15f) continue;
        Vector3 tp2 = p + new Vector3(sx, 0.26f, t);
        float ts2 = 0.9f + (i % 3) * 0.18f;
        string tree = c.lat > 42f ? "pine" :
          (c.s == "FL" || c.s == "CA") && i % 2 == 0 ? "palm" : "df_tree";
        SpawnModel(cityT, tree, tp2, new Vector3(ts2, ts2, ts2),
                   (i * 47f) % 360f, Color.white, false);
        AddSolidCircle(tp2, 0.40f * ts2, 9f);
      }
    }
    // streetlights + signals/stop signs at intersection corners,
    // on the sidewalk corner (13.8 = just outside carriageway)
    foreach (int ix in new[] { -60, 0, 60 })
      foreach (int iz in new[] { -60, 0, 60 }) {
        Vector3 lp = p + new Vector3(ix + 13.8f, 0.41f, iz + 13.8f);
        SpawnModel(cityT, "streetlight", lp, Vector3.one * 1.15f,
                   -90f, Color.white, false);
        AddSolidCircle(lp, 0.24f, 8f);
        if (big || mid) {
          Vector3 tp = p + new Vector3(ix - 13.8f, 0.26f, iz - 13.8f);
          SpawnModel(cityT, "traffic_light", tp,
                     Vector3.one * 0.92f, 0f, Color.white, false);
          AddSolidCircle(tp, 0.30f, 8f);
        }
      }
    if (big || mid) {
      var nameBlade = SpawnModel(cityT, "street_name_sign",
        p + new Vector3(13.8f, 0.26f, -13.8f), Vector3.one * 0.9f,
        0f, Color.white, false);
      Vector3 fp = p + new Vector3(-16.2f, 0.26f, 16.2f); // lot gap
      SpawnModel(cityT, "flag", fp, Vector3.one * 1.25f, 30f,
                 Color.white, false);
    }
    BuildWelcomeSign(cityT, c, p);
    if (big || mid) {
      foreach (int ix in new[] { -60, 0, 60 })
        foreach (int iz in new[] { -60, 0, 60 }) {
          Vector3 tp = p + new Vector3(ix + 13.5f, 0.26f, iz - 13.5f);
          if (!ClearOfRoads(tp, 1.5f)) continue;
          SpawnModel(cityT, "traffic_light", tp,
                     Vector3.one * 0.92f, 0f, Color.white, false);
          AddSolidCircle(tp, 0.30f, 8f);
        }
      foreach (int ix in new[] { -60, 60 })
        foreach (int iz in new[] { -60, 60 }) {
          Vector3 tp = p + new Vector3(ix - 13.5f, 0.26f, iz + 13.5f);
          if (!ClearOfRoads(tp, 1.5f)) continue;
          var stop = SpawnModel(cityT, "stop_sign", tp,
                     Vector3.one * 2.1f, 180f, Color.white, false);
          if (stop) {
            AddSolidCircle(tp, 0.30f, 8f);
          }
        }
      var nameBlade = SpawnModel(cityT, "street_name_sign",
        p + new Vector3(13.5f, 0.26f, 13.5f), Vector3.one * 0.9f,
        0f, Color.white, false);
      if (nameBlade && ClearOfRoads(p + new Vector3(13.5f, 0f, 13.5f), 1.5f)) {
      }
      Vector3 fp = p + new Vector3(-16.2f, 0.26f, 16.2f); // lot gap
      if (ClearOfRoads(fp, 3f))
        SpawnModel(cityT, "flag", fp,
                   Vector3.one * 1.25f, 30f, Color.white, false);
    }
      // no floating city label (clean video look)
  }

  // Welcome sign where the connector avenue enters town, facing
  // incoming drivers, validated clear of the road itself.
  void BuildWelcomeSign(Transform parent, CityData.City c, Vector3 p) {
    int idx = CityIndex(c.n);
    Vector3 signPos = p + new Vector3(152f, 0f, -64f);
    float signRot = -90f;
    for (int i = 0; i < connectorLines.Count; i++) {
      if (connectorCity[i] != idx) continue;
      var line = connectorLines[i];
      // point ~55u outside the city edge along the avenue
      float want = cityRadius[c.n] + 55f;
      Vector3 pt = line[line.Count - 1];
      for (int j = 0; j + 1 < line.Count; j++) {
        if (Vector3.Distance(line[j], p) >= want) { pt = line[j]; break; }
      }
      Vector3 dir = (p - pt); dir.y = 0f; dir.Normalize();
      Vector3 side = new Vector3(dir.z, 0f, -dir.x);
      signPos = pt + side * 19f;
      signRot = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + 180f;
      break;
    }
    if (!ClearOfRoads(signPos, 8f, c.n)) {
      // fall back to a validated offset or skip rather than block a road
      bool ok = false;
      foreach (var off in new[] { new Vector3(152f,0f,-64f),
                                  new Vector3(-152f,0f,64f),
                                  new Vector3(64f,0f,152f) }) {
        signPos = p + off;
        if (ClearOfRoads(signPos, 8f, c.n)) { ok = true; break; }
      }
      if (!ok) return;
    }
    var welcome = SpawnModel(parent, "welcome_sign", signPos,
                             Vector3.one * 1.5f, signRot,
                             Color.white, false);
    // post solids only: board bottom is ~5.9u up, taxi passes
    // under it; a full board box was an invisible wall
    {
      float wr = signRot * Mathf.Deg2Rad;
      Vector3 wside = new Vector3(Mathf.Cos(wr), 0f, -Mathf.Sin(wr));
      foreach (int sgn in new[] { 1, -1 })
        AddSolidCircle(signPos + wside * sgn * 5.1f, 0.28f, 7f);
    }
  }

  int CityIndex(string name) {
    for (int i = 0; i < CityData.Cities.Length; i++)
      if (CityData.Cities[i].n == name) return i;
    return -1;
  }
  void BuildRoads(Transform world) {
    // Divided interstate network: curved polylines bypassing city
    // centres, built from highway_1000 model chunks with signs,
    // ramps, interchanges, bridges, rest stops and billboards.
    var roads = new GameObject("Highways").transform;
    roads.SetParent(world);
    string[] billTexts = { "MAX'S GAMES", "EAT", "GAS - NEXT EXIT",
      "SCALED AMERICA", "ROUTE 66", "MOTEL", "TAXI!", "USA" };
    Color[] billCols = { new Color(0.85f,0.25f,0.20f), new Color(0.15f,0.45f,0.85f),
      new Color(0.95f,0.65f,0.10f), new Color(0.20f,0.65f,0.35f),
      new Color(0.55f,0.30f,0.75f) };
    foreach (var r in CityData.Roads) {
      if (!cityPos.ContainsKey(r.a) || !cityPos.ContainsKey(r.b)) continue;
      Vector3 a = cityPos[r.a], b = cityPos[r.b];
      Vector3 dir = (b - a).normalized;
      Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
      float len = Vector3.Distance(a, b);
      // bypass offset + gentle curve so highways feel driven, not ruled
      Vector3 a2 = a + perp * 165f, b2 = b + perp * 165f;
      // real TURNS: sweeping S-curves through the terrain, not
      // straight lines. Two sine bends under a sin(pi t) envelope
      // so the route still lands on both city bypass points.
      float seed = a.x * 0.0013f + b.z * 0.0017f;
      float bend1 = Mathf.Min(430f, len * 0.055f) *
        (Mathf.Sin(seed) > 0 ? 1f : -1f);
      float bend2 = Mathf.Min(300f, len * 0.038f) *
        (Mathf.Cos(seed * 1.7f) > 0 ? 1f : -1f);
      float phase = seed * 3.1f;
      int chunks = Mathf.Max(2, Mathf.RoundToInt(len / 430f));
      var line = new List<Vector3>();
      // REAL OpenStreetMap geometry where baked (I-95 DC-Boston,
      // I-87 NYC-Albany); procedural S-curves elsewhere.
      float[,] realPts;
      bool hasReal = RealRoads.Routes.TryGetValue(r.a + "|" + r.b, out realPts);
      bool realRev = false;
      if (!hasReal) {
        hasReal = RealRoads.Routes.TryGetValue(r.b + "|" + r.a, out realPts);
        realRev = hasReal;
      }
      // CONTINUITY: every route runs city-center to city-center so
      // street -> ramp -> divided highway never ends in terrain.
      var rawLine = new List<Vector3> { a };
      if (hasReal) {
        for (int i = 0; i < realPts.GetLength(0); i++) {
          int idx = realRev ? realPts.GetLength(0) - 1 - i : i;
          rawLine.Add(CityData.Proj(realPts[idx, 0], realPts[idx, 1]));
        }
      } else {
        int steps = Mathf.Max(8, chunks * 2);
        for (int i = 0; i <= steps; i++) {
          float t = (float)i / steps;
          float env = Mathf.Sin(t * Mathf.PI);
          rawLine.Add(Vector3.Lerp(a2, b2, t) + perp *
            (env * bend1 + env * Mathf.Sin(t * Mathf.PI * 2f + phase) * bend2));
        }
      }
      rawLine.Add(b);
      float totalLen = 0f;
      for (int i = 0; i + 1 < rawLine.Count; i++)
        totalLen += Vector3.Distance(rawLine[i], rawLine[i+1]);
      chunks = Mathf.Max(2, Mathf.RoundToInt(totalLen / 240f)); // shorter chunks: no wedge gaps at bends
      for (int i = 0; i <= chunks; i++)
        line.Add(TrafficCar.PointAt(rawLine, totalLen * i / chunks));
      // graded deck: follow real DEM at 55%, blend flat at city
      // ends, smooth + grade-cap so passes climb without walls
      for (int i = 0; i < line.Count; i++) {
        Vector3 mp = line[i] + CityData.WorldOffset;
        float lon = mp.x / CityData.KX + CityData.CLON;
        float lat = mp.z / CityData.KZ + CityData.CLAT;
        float dEnd = Mathf.Min(Vector3.Distance(line[i], a),
                               Vector3.Distance(line[i], b));
        float blend = Smooth01(420f, 1900f, dEnd);
        line[i] = new Vector3(line[i].x,
          ElevHeight(ElevMeters(lat, lon)) * 0.60f * blend, line[i].z);
      }
      var rawDeck = new float[line.Count];
      for (int i = 0; i < line.Count; i++) rawDeck[i] = line[i].y;
      for (int pass = 0; pass < 1; pass++) // next25: 3 passes sank peaks
        for (int i = 1; i + 1 < line.Count; i++)
          line[i] = new Vector3(line[i].x,
            (line[i-1].y + line[i].y * 2f + line[i+1].y) / 4f,
            line[i].z);
      for (int i = 1; i < line.Count; i++) {
        float segH = Vector3.Distance(
          new Vector3(line[i].x, 0, line[i].z),
          new Vector3(line[i-1].x, 0, line[i-1].z));
        float maxDy = segH * 0.085f + 3f; // next25 gentler grade cap
        float dy = Mathf.Clamp(line[i].y - line[i-1].y, -maxDy, maxDy);
        line[i] = new Vector3(line[i].x, line[i-1].y + dy, line[i].z);
      }
      // next25 HIGHWAY IN GROUND floor: smoothing + grade cap
      // could pull the deck units below DEM deck height while
      // terrain sits at deck-0.65, burying the asphalt. Deck
      // never drops more than 0.35u under raw DEM deck; taxi
      // GroundHeightAt uses these same line Ys (+0.46).
      for (int i = 0; i < line.Count; i++)
        if (line[i].y < rawDeck[i] - 0.35f)
          line[i] = new Vector3(line[i].x, rawDeck[i] - 0.35f, line[i].z);
      roadLines.Add(line); roadNames.Add(r.hw);
      roadFrom.Add(CityIndex(r.a)); roadTo.Add(CityIndex(r.b));
      int drawn = 0;
      for (int i = 0; i < chunks; i++) {
        Vector3 p0 = line[i], p1 = line[i+1];
        // CLEAN CITY ENTRY: never draw divided-highway chunks (or
        // their guardrails/props) through the city street grid --
        // that overlap was the chaotic crisscross at NYC spawn.
        // Clip the chunk to the part outside both city pads; the
        // city grid + ramp carry the last stretch visually.
        {
          float t0 = 0f, t1 = 1f;
          foreach (var endC in new[] { (a, r.a), (b, r.b) }) {
            Vector3 cc = endC.Item1;
            float d0 = Vector3.Distance(p0, cc);
            float d1 = Vector3.Distance(p1, cc);
            // divided highway starts outside the downtown; the
            // connector avenue (below) carries traffic through it
            Vector3 clipDir = (p0 - cc); clipDir.y = 0f;
            if (clipDir.sqrMagnitude > 1f) clipDir.Normalize();
            float padR = DowntownDirRadius(endC.Item2, clipDir) - 30f;
            if (d0 < padR && d1 >= padR)
              t0 = Mathf.Max(t0, (padR - d0) / Mathf.Max(1f, d1 - d0));
            if (d1 < padR && d0 >= padR)
              t1 = Mathf.Min(t1, 1f - (padR - d1) / Mathf.Max(1f, d0 - d1));
            if (d0 < padR && d1 < padR) { t0 = 1f; t1 = 0f; }
          }
          if (t1 - t0 < 0.04f) continue;
          Vector3 q0 = Vector3.Lerp(p0, p1, t0);
          Vector3 q1 = Vector3.Lerp(p0, p1, t1);
          p0 = q0; p1 = q1;
        }
        drawn++;
        Vector3 mid = (p0 + p1) / 2f;
        float segLen = Vector3.Distance(p0, p1);
        float ang = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) * Mathf.Rad2Deg;
        var chunk = new GameObject("Highway " + r.hw + " chunk"); // next28 cull-exempt name
        chunk.transform.SetParent(roads);
        chunk.transform.position = mid;
        // 3% overlap only + alternating 0.02u height step:
        // the old 10% same-height overlap z-fought/flickered
        float pitch = -Mathf.Atan2(p1.y - p0.y,
          Mathf.Max(1f, Vector3.Distance(
            new Vector3(p0.x,0,p0.z), new Vector3(p1.x,0,p1.z)))) *
          Mathf.Rad2Deg;
        bool stripHw = ChunkCrossesRoadSeg(p0, p1, line);
        if (!stripHw) visibleBarrierSegs.Add(
          new Vector4(p0.x, p0.z, p1.x, p1.z)); // next26 visible only
        QueueProp(chunk.transform, "highway_1000",
                  mid + Vector3.up * (0.18f + (i % 2) * 0.008f),
                  new Vector3(1f, 1f, segLen / 1000f * 1.05f), ang, // next26 BIG 4-lane model
                  false, pitch, stripHw);
                  // next17: 14% overlap + wider deck seals gaps;
                  // barriers stripped where roads cross
        // joint pad at every vertex: fills the wedge gap that
        // opened on the outside of bends between straight chunks
        if (i > 0)
          QueueProp(chunk.transform, "road_joint",
                    p0 + Vector3.up * 0.012f,
                    new Vector3(2.1f, 1f, 2.1f), ang, false, pitch); // next26 big joint
        // bridge deck where the interstate crosses real water/sea
        {
          Vector3 mp2 = mid + CityData.WorldOffset;
          float mlon = mp2.x / CityData.KX + CityData.CLON;
          float mlat = mp2.z / CityData.KZ + CityData.CLAT;
          if ((PointInWaterWorld(mid) ||
               ElevMeters(mlat, mlon) < -8f) &&
              !InsideDowntown(mid, -40f)) {
            QueueProp(chunk.transform, "bridge",
                      mid + new Vector3(0f, -6.3f, 0f),
                      new Vector3(1.85f, 1f, segLen / 240f * 1.05f), ang, // next26 big bridge
                      false, pitch);
            bridgeDecks.Add(new BridgeDeck { a = p0, b = p1,
                                             half = 30f }); // next26
          }
        }
        Vector3 side = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f,
                                   -Mathf.Sin(ang * Mathf.Deg2Rad));
        // interstate shields: first drawn chunks outside each city
        // (so drivers leaving town SEE them) + every other chunk
        if (!InsideDowntown(mid, 60f) &&
            (drawn <= 2 || i >= chunks - 2 || i % 2 == 0)) { // next21 highways better: shields every ~480u
          foreach (int sgn in new[] { 1, -1 }) {
            Vector3 sp = mid + side * sgn * 34f; // next26 sp.y = mid.y;
            var shield = SpawnModel(chunk.transform, "shield", sp,
              Vector3.one * 2.7f, ang + (sgn > 0 ? 180f : 0f),
              Color.white, false);
            if (shield) SignTextBoth(shield.transform,
              r.hw.Split('·')[0], new Vector3(0, 5.05f, 0f), 0.52f,
              Color.white, 0.30f);
          }
        }
        if (!InsideDowntown(mid, 80f) &&
            (drawn == 2 || i == chunks - 2 || (i % 4 == 2 && chunks > 4))) {  // gantry next21 every ~960u
          // poles OUTSIDE the guardrail (visual x19 * 1.05 = 19.95;
          // was 0.72 scale = poles at 13.7 in the shoulder with
          // solids at 14.5 = invisible wall in the lane edge)
          var gantry = SpawnModel(chunk.transform, "sign_gantry", mid,
            new Vector3(1.65f, 0.85f, 0.85f), ang + 180f, // next26 big gantry
            Color.white, false);
          if (gantry) foreach (int sgn in new[] { 1, -1 })
            AddSolidCircle(mid + side * sgn * 31.35f, 0.5f, 9f); // next26 gantry pole visual
          if (gantry) {
            float miB = Vector3.Distance(mid, b) / 34f;
            SignTextBoth(gantry.transform, r.hw.Split('·')[0] + "  " +
              CityData.Cities[CityIndex(r.b)].n.ToUpper() + "  " +
              Mathf.RoundToInt(miB) + " MI",
              new Vector3(14f, 9.6f, 0f), 0.40f, Color.white, 0.62f);
            float miA = Vector3.Distance(mid, a) / 34f;
            SignTextBoth(gantry.transform, "EXIT  " +
              CityData.Cities[CityIndex(r.a)].n.ToUpper() + "  " +
              Mathf.RoundToInt(miA) + " MI",
              new Vector3(-14f, 9.6f, 0f), 0.40f, Color.white, 0.62f);
          }
        }
        // next21 highways better: advance exit signs + speed
        // limit signs on both shoulders, readable, poles solid
        if (!InsideDowntown(mid, 80f) && i % 4 == 0) {
          foreach (int sgn in new[] { 1, -1 }) {
            Vector3 ep = mid + side * sgn * 33.5f; // next26 ep.y = mid.y;
            var es = SpawnModel(chunk.transform, "roadsign", ep,
              Vector3.one * 1.7f, ang + (sgn > 0 ? 180f : 0f),
              Color.white, false);
            if (es) {
              SignTextBoth(es.transform, "EXIT " +
                (sgn > 0 ? CityData.Cities[CityIndex(r.b)].n
                         : CityData.Cities[CityIndex(r.a)].n).ToUpper(),
                new Vector3(0, 5.3f, 0f), 0.30f, Color.white, 0.30f);
              AddSolidCircle(ep, 0.35f, 8f);
            }
          }
        }
        if (!InsideDowntown(mid, 80f) && i % 4 == 1) {
          foreach (int sgn in new[] { 1, -1 }) {
            Vector3 sp2 = mid + side * sgn * 32.5f; // next26 sp2.y = mid.y;
            var ss = SpawnModel(chunk.transform, "roadsign", sp2,
              Vector3.one * 1.15f, ang + (sgn > 0 ? 180f : 0f),
              Color.white, false);
            if (ss) {
              SignTextBoth(ss.transform, "SPEED 65",
                new Vector3(0, 5.3f, 0f), 0.34f, Color.white, 0.30f);
              AddSolidCircle(sp2, 0.35f, 7f);
            }
          }
        }
        // next21: highway lights along both edges every chunk
        // outside downtown (was only near cities)
        if (!InsideDowntown(mid, 40f) && i % 2 == 0) {
          foreach (int sgn in new[] { 1, -1 })
            SpawnModel(chunk.transform, "streetlight",
              mid + side * sgn * 31.5f, Vector3.one * 1.6f, // next26
              ang + (sgn > 0 ? -90f : 90f), Color.white, false);
        }
        if (i % 8 == 5 && chunks > 8 && !InsideDowntown(mid, 160f)) {  // overpass next21 more frequent
          SpawnModel(chunk.transform, "overpass",
            new Vector3(mid.x, mid.y, mid.z),
            Vector3.one, ang + 90f, Color.white, false);
        }
        if (i % 7 == 4 && !InsideDowntown(mid, 160f)) {  // billboard next21
          Vector3 bp = mid + side * 50f; // next26
          var bb = SpawnModel(chunk.transform, "billboard", bp,
            Vector3.one * 1.25f, ang + 180f,
            billCols[Random.Range(0, billCols.Length)], false);
          if (bb) foreach (int sgn in new[] { 1, -1 })
            AddSolidCircle(bp + side * sgn * 5.6f, 0.55f, 12f);
          if (bb) SignTextBoth(bb.transform,
            billTexts[Random.Range(0, billTexts.Length)],
            new Vector3(0, 15.5f, 0f), 1.05f, Color.white, 0.52f);
        }
        if (i % 10 == 7 && !InsideDowntown(mid, 420f)) {  // rest stop next21
          Vector3 rp = mid - side * 68f; // next26
          SpawnModel(chunk.transform, "rest_stop", rp, Vector3.one * 1.5f,
                     ang, Color.white);
          AddSolid(rp, 25.5f, 20f, ang, 13f);
          SpawnModel(chunk.transform, "flag", rp + side * -14f,
                     Vector3.one * 1.6f, ang, Color.white, false);
          AddSolidCircle(rp + side * -14f, 0.25f, 14f);
          SpawnModel(chunk.transform, "building_gas", rp + side * 20f,
                     Vector3.one * 1.5f, ang + 180f, Color.white);
          AddSolid(rp + side * 20f, 12f, 10.2f, ang, 17f);
        }
        if (true) {  // next25 denser roadside: 2 trees/side/chunk
          foreach (int sgn in new[] { 1, -1, 2, -2 }) {
            int sgn2 = sgn > 0 ? 1 : -1;
            if (Random.value < 0.08f) continue;
            Vector3 tp2 = mid + side * sgn2 * Random.Range(42f, 72f) + // next26
              new Vector3(p1.x - p0.x, 0f, p1.z - p0.z).normalized *
              Random.Range(-140f, 140f);
            if (InsideDowntown(tp2, 80f)) continue;
            tp2.y = TerrainY(tp2) - 0.4f;
            string prop = mid.z > 6000f ? "pine" :
              (Random.value < 0.8f ? "tree" : "pine");
            SpawnModel(chunk.transform, prop, tp2,
              Vector3.one * Random.Range(1.6f, 2.6f),
              Random.Range(0f, 360f), Color.white, false);
          }
        }
        if (!InsideDowntown(mid, 40f) &&
            (drawn <= 3 || i >= chunks - 2)) {  // streetlights near cities
          foreach (int sgn in new[] { 1, -1 })
            SpawnModel(chunk.transform, "streetlight",
              mid + side * sgn * 19f, Vector3.one * 1.3f,
              ang + (sgn > 0 ? -90f : 90f), Color.white, false);
        }
        RegisterCull(chunk, mid, 8400f);
      }
      // CONNECTOR AVENUES: city center -> merge point on the
      // interstate, so streets CONNECT to highways with no gap,
      // dead-end or offroad stretch. Avenue chunks follow a smooth
      // curve whose end tangent matches the highway direction.
      foreach (var end in new[] { (a, r.a, false), (b, r.b, true) }) {
        Vector3 city = end.Item1;
        Vector3 dirOut0 = (TrafficCar.PointAt(rawLine,
          end.Item3 ? totalLen - 400f : 400f) - city);
        dirOut0.y = 0f; dirOut0.Normalize();
        float dirR = DowntownDirRadius(end.Item2, dirOut0);
        float mergeDist = Mathf.Min(totalLen * 0.42f, dirR + 330f);
        Vector3 merge = TrafficCar.PointAt(rawLine,
                          end.Item3 ? totalLen - mergeDist : mergeDist);
        Vector3 ahead = TrafficCar.PointAt(rawLine,
                          end.Item3 ? totalLen - mergeDist - 120f
                                    : mergeDist + 120f);
        Vector3 hwDir = (ahead - merge); hwDir.y = 0f;
        if (end.Item3) hwDir = -hwDir;
        hwDir.Normalize();
        Vector3 dirOut = (merge - city); dirOut.y = 0f;
        dirOut.Normalize();
        bool realCity = RealCities.ByCity.ContainsKey(end.Item2);
        // Avenue starts ON a real street: snap the desired edge
        // point to the nearest real street segment point in the
        // merge direction, so street -> avenue -> interstate is one
        // continuous drivable surface (validated in validate_world).
        Vector3 connStart = realCity
          ? city + dirOut * Mathf.Max(60f, dirR - 78f)
          : city + dirOut * 108f; // generic grid edge (streets end 120)
        if (!realCity) {
          // next23: diagonal start at 108u sits BETWEEN grid
          // streets on a grass block -- snap onto the nearest
          // grid street so street -> avenue is continuous asphalt
          float[] offs = { -300f,-180f,-60f,0f,60f,180f,300f };
          Vector3 rel = connStart - city; float bd2 = 1e18f;
          Vector3 snapped = connStart;
          foreach (float o in offs) {
            Vector3 cand = city + new Vector3(o, 0f,
              Mathf.Clamp(rel.z, -430f, 430f));
            float d = Vector3.Distance(connStart, cand);
            if (d < bd2) { bd2 = d; snapped = cand; }
            cand = city + new Vector3(
              Mathf.Clamp(rel.x, -430f, 430f), 0f, o);
            d = Vector3.Distance(connStart, cand);
            if (d < bd2) { bd2 = d; snapped = cand; }
          }
          connStart = snapped;
        }
        if (realCity) {
          var info = RealCities.ByCity[end.Item2];
          float bestD = 1e18f; Vector3 bestPt = connStart;
          for (int i = 0; i < info.segs.GetLength(0); i++) {
            Vector3 sa = city + new Vector3(info.segs[i,0], 0f,
                                            info.segs[i,1]);
            Vector3 sb = city + new Vector3(info.segs[i,2], 0f,
                                            info.segs[i,3]);
            Vector3 ab = sb - sa; ab.y = 0f;
            float t = Mathf.Clamp01(Vector3.Dot(connStart - sa, ab) /
                                    Mathf.Max(1f, ab.sqrMagnitude));
            Vector3 q = sa + ab * t;
            float d = Vector3.Distance(connStart, q);
            // prefer outer streets (avenue leaves town, not downtown)
            if (Vector3.Distance(q, city) < dirR * 0.45f) d += 400f;
            if (d < bestD) { bestD = d; bestPt = q; }
          }
          if (bestD < 520f) connStart = bestPt;
        }
        float connLen = Vector3.Distance(connStart, merge);
        // next28 GREEN VOID: straight lead-in along dirOut first
        // (the old pure bezier curved away from the street the
        // driver was on, leaving straight GAS driving on grass),
        // then bezier to the merge arriving along hwDir.
        Vector3 leadEnd = connStart + dirOut *
          Mathf.Min(connLen * 0.45f, 460f);
        float bezLen = Vector3.Distance(leadEnd, merge);
        Vector3 c1 = leadEnd + dirOut * bezLen * 0.45f;
        Vector3 c2 = merge - hwDir * bezLen * 0.38f;
        var conn = new List<Vector3>();
        int leadSteps = Mathf.Max(1, Mathf.RoundToInt(
          Vector3.Distance(connStart, leadEnd) / 58f));
        for (int k = 0; k < leadSteps; k++)
          conn.Add(Vector3.Lerp(connStart, leadEnd,
                                (float)k / leadSteps));
        int cSteps = Mathf.Max(6, Mathf.RoundToInt(bezLen / 58f));
        for (int k = 0; k <= cSteps; k++) {
          float t = (float)k / cSteps, u = 1f - t;
          Vector3 pt = u*u*u*leadEnd + 3*u*u*t*c1 + 3*u*t*t*c2 +
                   t*t*t*merge;
          // graded avenue deck: flat in town, DEM deck at merge
          Vector3 mp = pt + CityData.WorldOffset;
          float mlon = mp.x / CityData.KX + CityData.CLON;
          float mlat = mp.z / CityData.KZ + CityData.CLAT;
          pt.y = ElevHeight(ElevMeters(mlat, mlon)) * 0.60f *
                 Smooth01(0.25f, 0.95f, t);
          conn.Add(pt);
        }
        for (int k = 1; k < conn.Count; k++) {
          float segH = Vector3.Distance(
            new Vector3(conn[k].x,0,conn[k].z),
            new Vector3(conn[k-1].x,0,conn[k-1].z));
          float maxDy = segH * 0.055f + 1.5f;
          float dy = Mathf.Clamp(conn[k].y - conn[k-1].y,
                                 -maxDy, maxDy);
          conn[k] = new Vector3(conn[k].x, conn[k-1].y + dy,
                                conn[k].z);
        }
        // merge deck flush with the interstate deck (avenue DEM
        // height vs graded highway height differed by units in
        // high cities = step/gap at the merge)
        {
          float md; float mergeY = NearestLineY(roadLines, merge, out md);
          for (int k = 0; k < conn.Count; k++) {
            float t = (float)k / (conn.Count - 1);
            float w = Smooth01(0.55f, 1f, t);
            conn[k] = new Vector3(conn[k].x,
              Mathf.Lerp(conn[k].y, mergeY, w), conn[k].z);
          }
        }
        connectorLines.Add(conn);
        connectorCity.Add(CityIndex(end.Item2));
        for (int k = 0; k + 1 < conn.Count; k++) {
          Vector3 p0 = conn[k], p1 = conn[k+1];
          Vector3 mid = (p0 + p1) / 2f;
          float segLen = Vector3.Distance(p0, p1);
          float ang = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) *
                      Mathf.Rad2Deg;
          var chunk = new GameObject("Avenue " + r.hw);
          chunk.transform.SetParent(roads);
          chunk.transform.position = mid;
          float pitch = -Mathf.Atan2(p1.y - p0.y,
            Mathf.Max(1f, Vector3.Distance(
              new Vector3(p0.x,0,p0.z), new Vector3(p1.x,0,p1.z)))) *
            Mathf.Rad2Deg;
          // raised deck inside the city grid so avenue asphalt
          // never z-fights / doubles markings with grid streets
          float lift = DistToCities(mid) < 448f ? 0.24f // next24 green highway: deck clear of city pad
                       : 0.16f + (k % 2) * 0.008f; // next25 deck above ground
          bool stripAv = ChunkCrossesRoadSeg(p0, p1, conn);
          if (!stripAv) visibleMedianSegs.Add(
            new Vector4(p0.x, p0.z, p1.x, p1.z)); // next26 visible only
          QueueProp(chunk.transform, "avenue_100",
                    mid + Vector3.up * lift,
                    new Vector3(1.4f, 1f, segLen / 100f * 1.07f), ang, // next26 big avenue
                    false, pitch, stripAv);
          if (k > 0)
            QueueProp(chunk.transform, "road_joint",
                      p0 + Vector3.up * (lift + 0.01f),
                      new Vector3(1.1f, 1f, 1.1f), ang, false, pitch); // next26
          RegisterCull(chunk, mid, 8400f);
        }
        // next25 actual highway system: merge + exit ramp wedges
        // (gore asphalt + guardrail + chevrons, model file
        // ramp_wedge) and an overhead gantry AT the merge so the
        // route reads divided highway / ramps / exits / signs.
        {
          float mAng0 = Mathf.Atan2(hwDir.x, hwDir.z) * Mathf.Rad2Deg;
          Vector3 mSide0 = new Vector3(hwDir.z, 0f, -hwDir.x);
          float mergeDeckY; float md0;
          mergeDeckY = NearestLineY(roadLines, merge, out md0);
          Vector3 mergePos = merge; mergePos.y = mergeDeckY;
          // on-ramp acceleration wedge downstream of the merge
          QueueProp(roads, "ramp_wedge",
            mergePos + hwDir * 95f + mSide0 * 24f +
              Vector3.up * 0.16f,
            new Vector3(1.9f, 1f, 1.7f), mAng0, false, 0f, false); // next26 BIG ramp
          // off-ramp exit wedge upstream, mirrored
          QueueProp(roads, "ramp_wedge",
            mergePos - hwDir * 190f + mSide0 * 24f +
              Vector3.up * 0.16f,
            new Vector3(-1.9f, 1f, -1.7f), mAng0, false, 0f, false); // next26 BIG exit
          var mg = SpawnModel(roads, "sign_gantry",
            mergePos + hwDir * 40f,
            new Vector3(1.65f, 0.85f, 0.85f), mAng0 + 180f, // next26 big gantry
            Color.white, false);
          if (mg) {
            foreach (int sgn in new[] { 1, -1 })
              AddSolidCircle(mergePos + hwDir * 40f +
                mSide0 * sgn * 31.35f, 0.5f, 9f); // next26
            SignTextBoth(mg.transform, r.hw.Split('·')[0] + "  " +
              CityData.Cities[CityIndex(end.Item3 ? r.a : r.b)].n
                .ToUpper(),
              new Vector3(14f, 9.6f, 0f), 0.40f, Color.white, 0.62f);
            SignTextBoth(mg.transform, "EXIT  " +
              CityData.Cities[CityIndex(end.Item2)].n.ToUpper(),
              new Vector3(-14f, 9.6f, 0f), 0.40f, Color.white, 0.62f);
          }
        }
        AvenueRouteSigns(roads, conn, r.hw.Split('·')[0],
          CityData.Cities[CityIndex(end.Item3 ? r.a : r.b)].n);
        // (avenue gantry removed: giant sign filled the screen)
        // merge signage: shield + green guide sign at the ramp
        Vector3 mSide = new Vector3(hwDir.z, 0f, -hwDir.x);
        Vector3 signPos = merge - hwDir * 90f + mSide * 36f; // next26
        float mAng = Mathf.Atan2(hwDir.x, hwDir.z) * Mathf.Rad2Deg;
        var shield = SpawnModel(roads, "shield", signPos,
                                Vector3.one * 2.4f, mAng + 180f,
                                Color.white, false);
        if (shield) SignTextBoth(shield.transform, r.hw.Split('·')[0],
                             new Vector3(0, 5.05f, 0f), 0.52f,
                             Color.white, 0.30f);
        Vector3 guidePos = city + dirOut * (dirR + 60f) +
                           new Vector3(dirOut.z, 0f, -dirOut.x) * 21f;
        var guide = SpawnModel(roads, "roadsign", guidePos,
                               Vector3.one * 1.9f, mAng + 180f,
                               Color.white, false);
        if (guide) SignTextBoth(guide.transform,
          r.hw.Split('·')[0] + " " +
          CityData.Cities[CityIndex(end.Item3 ? r.a : r.b)].n.ToUpper(),
          new Vector3(0, 5.3f, 0f), 0.40f, Color.white);
      }
    }
    BuildExitAvenues(roads);
    foreach (var c in CityData.Cities) {
      if (c.pop < 4.5f || RealCities.ByCity.ContainsKey(c.n)) continue;
      Vector3 p = cityPos[c.n] + new Vector3(330f, 0f, 330f);
      if (DistToRoads(p) < 210f || DistToConnectors(p) < 210f ||
          InsideDowntown(p, 120f)) continue;
      var inter = SpawnModel(roads, "interchange", p,
        Vector3.one * 1.7f, 24f, Color.white, false); // next26 BIG interchange
      if (inter) RegisterCull(inter, p, 5800f);
    }
    // Bridges at real crossings, aligned ON the nearest interstate
    // centerline with the deck flush to the highway (no floating
    // decorative bridges beside the road).
  }


  // CONTINUITY (Max screenshot 2026-12-17): every city street must
  // continue avenue -> interstate in ALL directions. Existing
  // connectors only cover directions with a named route (NYC had
  // none east/south -> pale void dead-end). Add cardinal exit
  // avenues for uncovered directions, merging onto the nearest
  // interstate, with shields/guide signs, bridge decks over water
  // and roadside buildings/trees so the city never just vanishes.
  // next22 highway signs visible on route from spawn: shields +
  // green guide signs along the avenue itself, so drivers see
  // them before reaching the interstate (next21 test drive
  // found no highway furniture beyond spawn).
  void AvenueRouteSigns(Transform roads, List<Vector3> conn,
                        string hw, string dest) {
    if (conn.Count < 4) return;
    foreach (float frac in new[] { 0.12f, 0.30f, 0.62f, 0.88f }) { // next28 alive signs
      int k = Mathf.Clamp(Mathf.RoundToInt(frac * (conn.Count - 1)),
                          1, conn.Count - 2);
      Vector3 p = conn[k];
      Vector3 dir = conn[k+1] - conn[k-1]; dir.y = 0f;
      if (dir.sqrMagnitude < 1f) continue;
      dir.Normalize();
      Vector3 side = new Vector3(dir.z, 0f, -dir.x);
      float ang = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
      foreach (int sgn in new[] { 1, -1 }) {
        Vector3 sp = p + side * sgn * 26f; // next26 sp.y = p.y;
        if (DistToRoads(sp) < 31f || DistToConnectors(sp) < 20f) continue; // next26
        var shield = SpawnModel(roads, "shield", sp,
          Vector3.one * 2.7f, ang + (sgn > 0 ? 180f : 0f),
          Color.white, false);
        if (shield) {
          SignTextBoth(shield.transform, hw,
            new Vector3(0, 5.05f, 0f), 0.52f, Color.white, 0.30f);
          AddSolidCircle(sp, 0.32f, 7f);
        }
        Vector3 gp = p - side * sgn * 26f; // next26 gp.y = p.y;
        if (DistToRoads(gp) < 31f || DistToConnectors(gp) < 20f) continue; // next26
        var guide = SpawnModel(roads, "roadsign", gp,
          Vector3.one * 1.9f, ang + (sgn > 0 ? 0f : 180f),
          Color.white, false);
        if (guide) {
          SignTextBoth(guide.transform, hw + " " + dest.ToUpper(),
            new Vector3(0, 5.3f, 0f), 0.40f, Color.white);
          AddSolidCircle(gp, 0.32f, 7f);
        }
      }
    }
  }
  void BuildExitAvenues(Transform roads) {
    Vector3[] cardinals = { Vector3.right, -Vector3.right,
                            Vector3.forward, -Vector3.forward };
    string[] dirNames = { "EAST", "WEST", "NORTH", "SOUTH" };
    for (int ci = 0; ci < CityData.Cities.Length; ci++) {
      var c = CityData.Cities[ci];
      Vector3 city = cityPos[c.n];
      var covered = new List<Vector3>();
      for (int i = 0; i < connectorLines.Count; i++) {
        if (connectorCity[i] != ci) continue;
        Vector3 d = connectorLines[i][connectorLines[i].Count/2] - city;
        d.y = 0f;
        if (d.sqrMagnitude > 100f) covered.Add(d.normalized);
      }
      for (int di = 0; di < 4; di++) {
        Vector3 dir = cardinals[di];
        // ALWAYS build cardinal exits: a covered diagonal
        // connector still left the cardinal street dead-ending
        // in grass at the grid edge (road gap, Max next14)
        bool isCovered = false;
        foreach (var cd in covered)
          if (Vector3.Dot(cd, dir) > 0.97f) isCovered = true;
        if (isCovered) continue;
        // nearest interstate point in this direction
        Vector3 merge = city + dir * 760f; Vector3 hwDir = dir;
        string hwName = "INTERSTATE"; float bestScore = 1e18f;
        for (int li = 0; li < roadLines.Count; li++) {
          var line = roadLines[li];
          for (int j = 0; j + 1 < line.Count; j++) {
            Vector3 a = line[j], ab = line[j+1] - a; ab.y = 0f;
            if (ab.sqrMagnitude < 1f) continue;
            float t = Mathf.Clamp01(Vector3.Dot(city + dir*620f - a, ab)
                                    / ab.sqrMagnitude);
            Vector3 q = a + ab * t;
            Vector3 rel = q - city; rel.y = 0f;
            float dc = rel.magnitude;
            if (dc < 280f || dc > 1500f) continue;
            if (Vector3.Dot(rel / dc, dir) < 0.45f) continue; // next28 merge ahead, not sideways
            float rayDist = Vector3.Cross(rel, dir).magnitude;
            float score = rayDist * 1.6f + dc * 0.30f; // next28
            if (score < bestScore) {
              bestScore = score; merge = q;
              hwDir = ab.normalized;
              if (Vector3.Dot(hwDir, rel) < 0f) hwDir = -hwDir;
              hwName = roadNames[li].Split('·')[0];
            }
          }
        }
        if (bestScore > 1e17f) {
          // no interstate in this direction: connect to the
          // nearest highway point anyway (never end in terrain)
          float bd = 1e18f;
          for (int li = 0; li < roadLines.Count; li++)
            foreach (var q in roadLines[li]) {
              float d = Vector3.Distance(q, city);
              if (d > 200f && d < bd) {
                bd = d; merge = q; hwName = roadNames[li].Split('·')[0];
              }
            }
          Vector3 hd = merge - city; hd.y = 0f;
          if (hd.sqrMagnitude > 1f) hwDir = hd.normalized;
        }
        Vector3 start = city + dir * 84f; // ON the grid street
        float len = Vector3.Distance(start, merge);
        // next28 GREEN VOID root cause: cardinal street (z=0) ended
        // at the grid edge x=430 while the exit avenue bezier had
        // already curved away -- straight driving = flat green
        // void, pickup distance growing. Straight lead-in along
        // the cardinal street past the grid edge, THEN curve.
        Vector3 leadEnd = start + dir * Mathf.Min(len * 0.55f, 560f);
        float bezLen = Vector3.Distance(leadEnd, merge);
        Vector3 c1 = leadEnd + dir * bezLen * 0.45f;
        Vector3 c2 = merge - hwDir * bezLen * 0.38f;
        var conn = new List<Vector3>();
        int leadSteps = Mathf.Max(1, Mathf.RoundToInt(
          Vector3.Distance(start, leadEnd) / 58f));
        for (int k = 0; k < leadSteps; k++)
          conn.Add(Vector3.Lerp(start, leadEnd, (float)k / leadSteps));
        int steps = Mathf.Max(7, Mathf.RoundToInt(bezLen / 58f));
        for (int k = 0; k <= steps; k++) {
          float t = (float)k / steps, u = 1f - t;
          Vector3 pt = u*u*u*leadEnd + 3*u*u*t*c1 + 3*u*t*t*c2 +
                   t*t*t*merge;
          Vector3 mp = pt + CityData.WorldOffset;
          float mlon = mp.x / CityData.KX + CityData.CLON;
          float mlat = mp.z / CityData.KZ + CityData.CLAT;
          pt.y = ElevHeight(ElevMeters(mlat, mlon)) * 0.60f *
                 Smooth01(0.2f, 0.95f, t);
          conn.Add(pt);
        }
        for (int k = 1; k < conn.Count; k++) {
          float segH = Vector3.Distance(
            new Vector3(conn[k].x,0,conn[k].z),
            new Vector3(conn[k-1].x,0,conn[k-1].z));
          float maxDy = segH * 0.055f + 1.5f;
          float dy = Mathf.Clamp(conn[k].y - conn[k-1].y, -maxDy, maxDy);
          conn[k] = new Vector3(conn[k].x, conn[k-1].y + dy, conn[k].z);
        }
        {
          float md; float mergeY = NearestLineY(roadLines, merge, out md);
          if (md < 60f)
            for (int k = 0; k < conn.Count; k++) {
              float t = (float)k / (conn.Count - 1);
              float w = Smooth01(0.55f, 1f, t);
              conn[k] = new Vector3(conn[k].x,
                Mathf.Lerp(conn[k].y, mergeY, w), conn[k].z);
            }
        }
        connectorLines.Add(conn); connectorCity.Add(ci);
        for (int k = 0; k + 1 < conn.Count; k++) {
          Vector3 p0 = conn[k], p1 = conn[k+1];
          Vector3 mid = (p0 + p1) / 2f;
          float segLen = Vector3.Distance(p0, p1);
          float ang = Mathf.Atan2(p1.x-p0.x, p1.z-p0.z) * Mathf.Rad2Deg;
          float pitch = -Mathf.Atan2(p1.y-p0.y, Mathf.Max(1f,
            Vector3.Distance(new Vector3(p0.x,0,p0.z),
                             new Vector3(p1.x,0,p1.z)))) * Mathf.Rad2Deg;
          var chunk = new GameObject("Avenue Exit " + c.n); // next28 cull-exempt name
          chunk.transform.SetParent(roads);
          chunk.transform.position = mid;
          float lift = DistToCities(mid) < 448f ? 0.24f // next24 green highway: deck clear of city pad
                       : 0.16f + (k % 2) * 0.008f; // next25 deck above ground
          bool stripAv2 = ChunkCrossesRoadSeg(p0, p1, conn);
          if (!stripAv2) visibleMedianSegs.Add(
            new Vector4(p0.x, p0.z, p1.x, p1.z)); // next26 visible only
          QueueProp(chunk.transform, "avenue_100",
                    mid + Vector3.up * lift,
                    new Vector3(1.4f,1f,segLen/100f*1.07f), ang, false, pitch, // next26 big avenue
                    stripAv2);
          if (k > 0)
            QueueProp(chunk.transform, "road_joint",
                      p0 + Vector3.up * (lift + 0.01f),
                      new Vector3(1.4f,1f,1.4f), ang, false, pitch); // next26
          // bridge deck + rails where the avenue crosses water
          Vector3 mp2 = mid + CityData.WorldOffset;
          float mlon2 = mp2.x / CityData.KX + CityData.CLON;
          float mlat2 = mp2.z / CityData.KZ + CityData.CLAT;
          if (PointInWaterWorld(mid) || ElevMeters(mlat2, mlon2) < -8f) {
            QueueProp(chunk.transform, "bridge",
                      mid + new Vector3(0f,-6.3f,0f),
                      new Vector3(0.62f,1f,segLen/240f*1.05f), ang,
                      false, pitch);
            bridgeDecks.Add(new BridgeDeck { a=p0, b=p1, half=13f });
          }
          RegisterCull(chunk, mid, 8400f);
          // roadside density: BuildRoadsideDensity (validated
          // against ALL lines, next16)
        }
        AvenueRouteSigns(roads, conn, hwName, c.n);
        // shield + green guide sign where the street becomes avenue
        Vector3 side0 = new Vector3(dir.z, 0f, -dir.x);
        float sAng = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        Vector3 shieldPos = city + dir * 196f + side0 * 20f;
        var shield = SpawnModel(roads, "shield", shieldPos,
                                Vector3.one*2.4f, sAng+180f,
                                Color.white, false);
        if (shield) {
          SignTextBoth(shield.transform, hwName,
                       new Vector3(0,5.05f,0), 0.52f, Color.white, 0.30f);
          if (DistToConnectors(shieldPos) > 15f)
            AddSolidCircle(shieldPos, 0.32f, 7f);
        }
        Vector3 guidePos = city + dir * 150f - side0 * 20f;
        var guide = SpawnModel(roads, "roadsign", guidePos,
                               Vector3.one*1.9f, sAng+180f,
                               Color.white, false);
        if (guide) {
          SignTextBoth(guide.transform,
            hwName + " " + dirNames[di],
            new Vector3(0,5.3f,0), 0.40f, Color.white);
          if (DistToConnectors(guidePos) > 15f)
            AddSolidCircle(guidePos, 0.32f, 7f);
        }
      }
    }
  }

  // DENSITY (next16, Max screenshot: empty neon fields, roads
  // crossing, no buildings/trees/city): line every avenue and
  // highway with buildings/trees/props, validated against ALL
  // road lines + grid streets + water (nothing on a road).
  // Lazy-queued model files; solids insert only on spawn.
  void RoadsideBuilding(Transform parent, Vector3 bp, float ang,
                        int seed, float hScale) {
    string bm = "df_block_" + "abcdefgh"[seed % 8];
    Vector2 half = ModelHalf(bm);
    QueuePropSolid(parent, bm, bp, new Vector3(0.78f, hScale, 0.78f),
                   ang, false, 0f, half.x * 0.78f, half.y * 0.78f,
                   ang, 14f * hScale, 0f);
  }
  void RoadsideTree(Transform parent, Vector3 bp, int seed) {
    string tm = seed % 3 == 2 ? "tree" : "df_tree";
    QueuePropSolid(parent, tm, bp, Vector3.one * 1.35f,
                   (seed * 53f) % 360f, false, 0f,
                   0f, 0f, 0f, 10f, 0.54f);
  }
  void BuildRoadsideDensity(Transform world) {
    // avenues: buildings/trees/parking both sides, city feel
    for (int li = 0; li < connectorLines.Count; li++) {
      var line = connectorLines[li];
      for (int i = 0; i + 1 < line.Count; i++)
      for (float st = 0f; st < 1f; st += 62f / // next28 alive density
           Mathf.Max(62f, Vector3.Distance(line[i], line[i+1]))) {
        Vector3 p0 = line[i], p1 = line[i+1];
        Vector3 mid = Vector3.Lerp(p0, p1, st + 0.5f * 62f /
          Mathf.Max(62f, Vector3.Distance(p0, p1)));
        if (DistToCities(mid) > 2100f) continue; // next28 alive
        float ang = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) *
                    Mathf.Rad2Deg;
        Vector3 side = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f,
                                   -Mathf.Sin(ang * Mathf.Deg2Rad));
        foreach (int sgn in new[] { 1, -1 }) {
          Vector3 bp = mid + side * sgn * 34f; // next26 big avenue
          bp.y = mid.y + 0.1f;
          if (!RoadsideClear(bp, line, false)) continue;
          int seed = li * 31 + i * 7 + (int)(st * 97f) + (sgn > 0 ? 3 : 0);
          var cell = PropCell(world, bp);
          int pick = seed % 5;
          if (pick == 3) RoadsideTree(cell, bp, seed);
          else if (pick == 4)
            QueueProp(cell, "df_parking", bp,
                      new Vector3(0.83f, 1f, 0.67f),
                      ang + (sgn > 0 ? 180f : 0f), false);
          else
            RoadsideBuilding(cell, bp, ang + (sgn > 0 ? 180f : 0f),
                             seed, 1.25f);
        }
      }
    }
    // highways: tree rows everywhere; buildings near cities,
    // farm/gas props in the country -- no empty void
    for (int li = 0; li < roadLines.Count; li++) {
      var line = roadLines[li];
      for (int i = 0; i + 1 < line.Count; i++)
      for (float st = 0f; st < 1f; st += 48f / // next28 alive density (next23 denser interstate)
           Mathf.Max(80f, Vector3.Distance(line[i], line[i+1]))) {
        Vector3 p0 = line[i], p1 = line[i+1];
        Vector3 mid = Vector3.Lerp(p0, p1, st + 0.5f * 48f /
          Mathf.Max(48f, Vector3.Distance(p0, p1)));
        float ang = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) *
                    Mathf.Rad2Deg;
        Vector3 side = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f,
                                   -Mathf.Sin(ang * Mathf.Deg2Rad));
        Vector3 fwd = (p1 - p0); fwd.y = 0f;
        if (fwd.sqrMagnitude > 1f) fwd.Normalize();
        bool nearCity = DistToCities(mid) < 3000f; // next28 alive
        foreach (int sgn in new[] { 1, -1 }) {
          int seed = li * 17 + i * 5 + (int)(st * 89f) + (sgn > 0 ? 2 : 0);
          // tree row (staggered along the chunk)
          Vector3 tp = mid + side * sgn * 44f + // next26
                       fwd * ((seed % 3) - 1) * 55f;
          tp.y = TerrainY(tp) - 0.3f;
          if (RoadsideClear(tp, line, true))
            RoadsideTree(PropCell(world, tp), tp, seed);
          // second row / building line
          Vector3 bp = mid + side * sgn * 62f - // next26
                       fwd * ((seed % 2) * 70f - 35f);
          bp.y = mid.y + 0.1f;
          if (!RoadsideClear(bp, line, true)) continue;
          var cell = PropCell(world, bp);
          if (nearCity) {
            if (seed % 4 == 3) RoadsideTree(cell, bp, seed + 1);
            else RoadsideBuilding(cell, bp,
                   ang + (sgn > 0 ? 180f : 0f), seed, 1.1f);
          } else if (seed % 3 == 2) { // next28 country props denser
            string pm = seed % 14 == 3 ? "building_gas" : "barn";
            float psc = 1.3f;
            QueuePropSolid(cell, pm, bp, Vector3.one * psc,
              ang + (sgn > 0 ? 180f : 0f), false, 0f,
              (pm == "barn" ? 7.1f : 8.0f) * psc,
              (pm == "barn" ? 5.7f : 6.8f) * psc,
              ang, 13f, 0f);
          } else if (seed % 2 == 0) {
            RoadsideTree(cell, bp, seed + 2);
          }
        }
      }
    }
  }

  // Bridges/tunnels at REAL NYC crossings (model assets, drivable
  // decks flush with streets, rails + tower solids, name signs).
  // Water elsewhere is blocked by WaterBlocked pushback + seawalls.
  void BuildCityBridges(Transform world) {
    // name, lat, lon, deck yaw deg, model, length scale
    var crossings = new[] {
      ("George Washington Bridge", 40.851f, -73.952f, 82f, "bridge_city", 0.72f),
      ("Lincoln Tunnel", 40.760f, -74.002f, 90f, "tunnel_tube", 0.62f),
      ("Holland Tunnel", 40.727f, -74.007f, 90f, "tunnel_tube", 0.62f),
      ("Queensboro Bridge", 40.756f, -73.954f, 84f, "bridge_truss", 0.50f),
      ("Williamsburg Bridge", 40.714f, -73.972f, 128f, "bridge_truss", 0.54f),
      ("Manhattan Bridge", 40.707f, -73.990f, 132f, "bridge_city", 0.54f),
      ("Brooklyn Bridge", 40.706f, -73.997f, 126f, "bridge_city", 0.56f),
    };
    foreach (var cr in crossings) {
      Vector3 center = RealLocal("New York City", cr.Item2, cr.Item3);
      float yaw = cr.Item4, lenScale = cr.Item6;
      var go = SpawnModel(world, cr.Item5, center,
                          new Vector3(1f, 1f, lenScale), yaw, Color.white);
      if (!go) continue;
      float yr = yaw * Mathf.Deg2Rad;
      Vector3 fwd = new Vector3(Mathf.Sin(yr), 0f, Mathf.Cos(yr));
      Vector3 side = new Vector3(fwd.z, 0f, -fwd.x);
      float halfLen = 130f * lenScale;
      bridgeDecks.Add(new BridgeDeck {
        a = center - fwd * halfLen, b = center + fwd * halfLen,
        half = 9.5f });
      // rail solids along both deck edges (can't drive off into river)
      float railRot = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
      foreach (int sgn in new[] { 1, -1 })
        AddSolid(center + side * sgn * 9.4f, 0.6f, halfLen * 0.92f,
                 railRot, 2.2f);
      if (cr.Item5 == "bridge_city" || cr.Item5 == "bridge_truss")
        foreach (float tz in new[] { -72f, 72f })
          foreach (int sgn in new[] { 1, -1 })
            AddSolidCircle(center + fwd * tz * lenScale +
                           side * sgn * 9.0f, 1.7f, 46f);
      // name sign at the Manhattan-side approach, both faces
      Vector3 signPos = center - fwd * (halfLen + 14f) + side * 13f;
      var sign = SpawnModel(world, "roadsign", signPos,
                            Vector3.one * 1.7f, yaw + 180f,
                            Color.white, false);
      if (sign) {
        SignTextBoth(sign.transform, cr.Item1.ToUpper(),
                     new Vector3(0, 5.3f, 0f), 0.34f, Color.white);
      }
    }
  }

  void BuildLandmarks(Transform world) {
    // Landmarks at their REAL lat/lon through each real city's local
    // transform. No floating labels (mirrored/clutter) -- the
    // silhouettes are the point. Solids match the footprint; flags
    // only where validated clear of every road.
    void PlaceReal(string city, string model, float lat, float lon,
                   float scale, float rotY, float halfFoot) {
      // next20 SPAWN BLACK WALL root cause, definitively: real
      // lat/lon at map scale lands INSIDE the generic city grid
      // (One WTC (-6,6) dead ahead of spawn (-96,-4) facing east;
      // Empire (45,90), Chrysler (63,98), Liberty (-63,-49) all
      // in grid streets). ClearOfRoads ignored grid streets and
      // the model spawned even when its solid was rejected, so
      // SpawnCorridorClear (solids only) passed. Fix: landmarks
      // keep their real BEARING from the city center but sit on
      // a skyline ring OUTSIDE the grid (500-640u), validated
      // clear of highways/avenues/grid streets; solid always
      // matches the visual; no clear spot = no spawn.
      Vector3 center = cityPos[city];
      Vector3 lp = RealLocal(city, lat, lon);
      Vector3 rel = lp - center; rel.y = 0f;
      float foot = halfFoot * scale * 1.4f;
      bool waterOk = model == "landmark_liberty" ||
                     model == "landmark_goldengate";
      Vector3 chosen = Vector3.zero; bool found = false;
      if (rel.magnitude > 500f && ClearOfRoads(lp, foot, city) &&
          (waterOk || !PointInWaterWorld(lp))) {
        chosen = lp; found = true;
      } else {
        float baseAng = rel.sqrMagnitude > 1f
          ? Mathf.Atan2(rel.x, rel.z) : 0f;
        for (float ring = 500f; ring <= 680f && !found; ring += 45f)
          for (int k = 0; k < 24 && !found; k++) {
            float a = baseAng + (k % 2 == 0 ? 1f : -1f) *
                      (k / 2) * 0.13f;
            Vector3 cand = center + new Vector3(
              Mathf.Sin(a) * ring, 0f, Mathf.Cos(a) * ring);
            if (!ClearOfRoads(cand, foot, city)) continue;
            if (!waterOk && PointInWaterWorld(cand)) continue;
            // never in the spawn view corridor
            if (Vector3.Distance(cand, spawnApproxPos) < 420f) continue;
            chosen = cand; found = true;
          }
      }
      if (!found) return; // never a tower in the street
      lp = chosen;
      SpawnModel(world, model, lp, Vector3.one * scale * 1.4f, rotY, Color.white);
      AddSolid(lp, foot, foot, rotY, 110f);
      Vector3 fp = lp + new Vector3(halfFoot * scale + 14f, 0f, 10f);
      if (ClearOfRoads(fp, 3f, city))
        SpawnModel(world, "flag", fp, Vector3.one * 1.6f, rotY,
                   Color.white, false);
    }
    // New York City skyline
    PlaceReal("New York City", "landmark_empire", 40.7484f, -73.9857f, 1f, 29f, 10f);
    PlaceReal("New York City", "landmark_chrysler", 40.7516f, -73.9755f, 1f, 29f, 9f);
    PlaceReal("New York City", "landmark_onewtc", 40.7127f, -74.0134f, 1f, 12f, 10f);
    PlaceReal("New York City", "landmark_liberty", 40.6892f, -74.0445f, 1.15f, 35f, 24f);
    PlaceReal("Chicago", "landmark_willis", 41.8789f, -87.6359f, 1f, 0f, 10f);
    PlaceReal("San Francisco", "landmark_transamerica", 37.7952f, -122.4028f, 1f, 0f, 10f);
    PlaceReal("San Francisco", "landmark_goldengate", 37.8199f, -122.4783f, 1.05f, 96f, 30f);
    PlaceReal("Seattle", "landmark_needle", 47.6205f, -122.3493f, 1.05f, 0f, 12f);
    PlaceReal("Los Angeles", "landmark_latower", 34.0537f, -118.2423f, 1f, 0f, 10f);
    PlaceReal("Los Angeles", "landmark_hollywood", 34.1341f, -118.3215f, 1.0f, 18f, 40f);
    PlaceReal("Washington", "landmark_whitehouse", 38.8977f, -77.0365f, 0.9f, 180f, 30f);
    PlaceReal("Washington", "landmark_washmon", 38.8895f, -77.0353f, 1f, 0f, 10f);
    PlaceReal("Washington", "landmark_capitol", 38.8899f, -77.0091f, 1f, 90f, 34f);
    PlaceReal("Las Vegas", "landmark_vegas", 36.0822f, -115.1728f, 1.0f, -12f, 16f);
    PlaceReal("Las Vegas", "landmark_strat", 36.1475f, -115.1565f, 1f, 0f, 14f);
    PlaceReal("Atlanta", "landmark_boa", 33.7589f, -84.3878f, 1f, 0f, 10f);
    PlaceReal("Dallas", "landmark_reunion", 32.7763f, -96.8088f, 1f, 0f, 13f);
    PlaceReal("Boston", "landmark_hancock", 42.3467f, -71.0972f, 1f, 24f, 9f);
    PlaceReal("Miami", "landmark_miami", 25.7753f, -80.1860f, 1f, 0f, 10f);
    PlaceReal("Denver", "landmark_denver", 39.7400f, -104.9850f, 1f, 0f, 10f);
    // generic-city landmark: Gateway Arch east of downtown St. Louis,
    // validated clear of the connector avenues
    Vector3 arch = cityPos["St. Louis"] + new Vector3(190f, 0f, -40f);
    if (ClearOfRoads(arch, 46f)) {
      SpawnModel(world, "landmark_arch", arch, Vector3.one * 1.05f, 90f,
                 Color.white);
      AddSolid(arch + new Vector3(0f, 0f, -46f), 8f, 8f, 0f, 60f);
      AddSolid(arch + new Vector3(0f, 0f, 46f), 8f, 8f, 0f, 60f);
    }
  }

  // Traffic pool: cars live on highways near the player (alive),
  // both directions on the divided carriageways, respawned around
  // the taxi so the road is never empty where you drive.
  void BuildTraffic(Transform world) {
    // realistic paint palette (silver/white/black/grey heavy, like
    // real traffic) with a few colors
    Color[] cols = {
      new Color(0.82f,0.83f,0.85f), Color.white, new Color(0.08f,0.08f,0.10f),
      new Color(0.42f,0.44f,0.48f), new Color(0.62f,0.64f,0.68f),
      new Color(0.10f,0.22f,0.52f), new Color(0.62f,0.10f,0.10f),
      new Color(0.16f,0.34f,0.24f), new Color(0.85f,0.55f,0.12f),
      new Color(0.30f,0.16f,0.10f), new Color(0.55f,0.70f,0.85f),
      new Color(0.95f,0.78f,0.08f) };
    for (int i = 0; i < 52; i++) { // next28 alive highway traffic
      var car = BuildCar(cols[i % cols.Length], false, i % 7);
      car.transform.SetParent(world);
      var tc = car.GetComponent<TrafficCar>();
      tc.cruise = CityData.MphToUps(Random.Range(54f, 68f));
      trafficPool.Add(tc);
      PlaceTraffic(tc, true);
    }
    trafficCols = cols;
    // next28 ALIVE: traffic on the connector/exit avenues too, so
    // the street -> avenue -> interstate route is never empty.
    // Re-placed on the nearest avenue when far (cull tick).
    for (int i = 0; i < 18; i++) {
      var car = BuildCar(cols[(i * 5 + 2) % cols.Length], false, i % 5);
      car.transform.SetParent(world);
      var tc = car.GetComponent<TrafficCar>();
      tc.cruise = CityData.MphToUps(Random.Range(26f, 38f));
      tc.loop = true; tc.shuttle = true; tc.cityY = 0.52f;
      tc.signalPhase = i * 1.3f;
      trafficPool.Add(tc); avenueCars.Add(tc);
      PlaceAvenueTraffic(tc);
    }
    // City life lazy: NYC alive at spawn; other cities build on
    // approach (load-time fix -- hundreds of cars at Start before).
    foreach (var kv in RealCities.ByCity) {
      if (Vector3.Distance(cityPos[kv.Key], spawnApproxPos) < 3200f)
        BuildCityLife(kv.Key);
      else pendingCityLife.Add(kv.Key);
    }
    for (int ci = 0; ci < CityData.Cities.Length; ci++) {
      var c = CityData.Cities[ci];
      if (RealCities.ByCity.ContainsKey(c.n)) continue; // next28 alive: every city
      if (Vector3.Distance(cityPos[c.n], spawnApproxPos) < 3200f)
        BuildGenericLife(c);
      else pendingGenericLife.Add(ci);
    }
  }
  void BuildGenericLife(CityData.City c) {
    var cols = trafficCols;
    Vector3 cp = cityPos[c.n];
    // loop around the block ring (streets at +-60), right lane
    var loop = new List<Vector3> {
      cp + new Vector3(-60f, 0f, -60f), cp + new Vector3(60f, 0f, -60f),
      cp + new Vector3(60f, 0f, 60f), cp + new Vector3(-60f, 0f, 60f),
      cp + new Vector3(-60f, 0f, -60f) };
    for (int k = 0; k < 10; k++) { // next28 alive ring traffic
      var car = BuildCar(cols[(cityCarsBuilt + k * 4) % cols.Length],
                         false, (cityCarsBuilt + k) % 5);
      car.transform.SetParent(worldRoot);
      var tc = car.GetComponent<TrafficCar>();
      tc.cruise = CityData.MphToUps(17f + (k % 4) * 2f);
      tc.loop = true; tc.cityY = 0.34f;
      tc.signalPhase = k * 1.7f;
      tc.SetRoute(loop, k * 60f + 25f, k % 2 == 0 ? 1f : -1f, 4.2f);
      trafficPool.Add(tc);
      cityCarsBuilt++;
    }
    // SPAWN STREET (z=0, taxi at x=-34 heading east): traffic in
    // both lanes + pedestrians on both sidewalks, visible at once
    var spawnLine = new List<Vector3> {
      cp + new Vector3(-115f, 0f, 0f), cp + new Vector3(115f, 0f, 0f) };
    float[] carD = { 150f, 185f, 70f, 215f, 40f, 120f, 95f, 205f }; // next28 alive
    for (int k = 0; k < carD.Length; k++) {
      var car = BuildCar(cols[(k * 3 + 1) % cols.Length], false, k % 5);
      car.transform.SetParent(worldRoot);
      var tc = car.GetComponent<TrafficCar>();
      tc.cruise = CityData.MphToUps(15f + (k % 3) * 3f);
      tc.loop = true; tc.shuttle = true; tc.cityY = 0.34f;
      tc.signalPhase = k * 2.3f;
      tc.SetRoute(spawnLine, carD[k], k % 2 == 0 ? 1f : -1f, 4.2f);
      trafficPool.Add(tc);
    }
    // next28 ALIVE: peds on spawn street + parallel streets +
    // cross streets, both sidewalks, every generic city
    var pedLines = new List<List<Vector3>> {
      spawnLine,
      new List<Vector3> { cp + new Vector3(-115f,0f,-60f),
                          cp + new Vector3(115f,0f,-60f) },
      new List<Vector3> { cp + new Vector3(-115f,0f,60f),
                          cp + new Vector3(115f,0f,60f) },
      new List<Vector3> { cp + new Vector3(-60f,0f,-115f),
                          cp + new Vector3(-60f,0f,115f) },
      new List<Vector3> { cp + new Vector3(60f,0f,-115f),
                          cp + new Vector3(60f,0f,115f) } };
    for (int k = 0; k < 20; k++) {
      var line = pedLines[k % pedLines.Count];
      var ped = SpawnModel(worldRoot, "passenger", line[0],
                           Vector3.one * 1.05f, 0f,
                           cols[(k * 3) % cols.Length], false);
      if (!ped) continue;
      peds.Add(ped.transform); pedRoutes.Add(line);
      pedDist.Add(20f + (k * 37f) % 190f);
      pedDir.Add(k % 2 == 0 ? 1f : -1f);
      pedSide.Add(k % 2 == 0 ? 11.5f : -11.5f); // sidewalks
    }
    // parked cars at both curbs of the spawn street + ring street,
    // clear of the taxi spawn spot (x=-34) and intersections
    int placed = 0;
    for (int k = 0; k < 34 && placed < 22; k++) { // next28 alive parked
      float px = -104f + (k % 22) * 10f;
      if (Mathf.Abs(px + 34f) < 13f) continue;      // spawn spot
      if (Mathf.Abs(Mathf.Abs(px) - 60f) < 13f ||
          Mathf.Abs(px) < 13f) continue;            // intersections
      float pz = (k < 22 ? 0f : (k % 2 == 0 ? -60f : 60f)) +
                 (k % 2 == 0 ? -7.0f : 7.0f); // next28 parking lanes
      Vector3 pp = cp + new Vector3(px, 0.34f, pz);
      var parked = BuildCar(cols[(k * 4) % cols.Length], false, k % 5);
      parked.transform.SetParent(worldRoot);
      parked.transform.position = pp;
      parked.transform.rotation = Quaternion.Euler(
        0f, pz < 0f ? 90f : -90f, 0f);
      parkedSpots.Add(pp); parkedCars.Add(parked);
      AddSolid(pp, 3.0f, 1.28f, 0f, 2.6f);
      placed++;
    }
  }
  void BuildCityLife(string cityName) {
    var cols = trafficCols;
    var world = worldRoot;
    int cityCars = cityCarsBuilt;
    var kv = new KeyValuePair<string, RealCities.Info>(
      cityName, RealCities.ByCity[cityName]);
    {
      var info = kv.Value;
      Vector3 cp = cityPos[kv.Key];
      for (int r = 0; r < info.routes.Length; r++) {
        var pts = new List<Vector3>();
        for (int i = 0; i < info.routes[r].GetLength(0); i++)
          pts.Add(cp + new Vector3(info.routes[r][i,0], 0f,
                                   info.routes[r][i,1]));
        if (pts.Count < 3) continue;
        float total = 0f;
        for (int i = 0; i + 1 < pts.Count; i++)
          total += Vector3.Distance(pts[i], pts[i+1]);
        int nCars = kv.Key == "New York City" ? 7 : 4;
        for (int k = 0; k < nCars; k++) {
          var car = BuildCar(cols[(cityCars * 5 + k * 3) % cols.Length],
                             false, (cityCars + k) % 5);
          car.transform.SetParent(world);
          var tc = car.GetComponent<TrafficCar>();
          tc.cruise = CityData.MphToUps(Random.Range(17f, 25f));
          tc.loop = true; tc.shuttle = true; tc.cityY = 0.34f;
          tc.signalPhase = Random.Range(0f, 14f);
          tc.SetRoute(pts, total * (k + 0.35f) / nCars,
                      k % 2 == 0 ? 1f : -1f, 2.9f);
          trafficPool.Add(tc);
          cityCars++;
        }
        // pedestrians on sidewalks + parked cars at the curb along
        // the same real streets (alive, never in the driving lane)
        int nPeds = kv.Key == "New York City" ? 9 : 4;
        for (int k = 0; k < nPeds; k++) {
          var ped = SpawnModel(world, "passenger", pts[0],
                               Vector3.one * 1.05f, 0f,
                               cols[(k * 3 + r) % cols.Length], false);
          if (!ped) continue;
          peds.Add(ped.transform); pedRoutes.Add(pts);
          pedDist.Add(total * (k + 0.5f) / nPeds);
          pedDir.Add(k % 2 == 0 ? 1f : -1f);
          pedSide.Add(6.0f);
        }
        int nPark = kv.Key == "New York City" ? 9 : 6;
        for (int k = 0; k < nPark; k++) {
          float d0 = total * (k + 0.22f) / nPark;
          Vector3 pp = TrafficCar.PointAt(pts, d0);
          Vector3 pp2 = TrafficCar.PointAt(pts,
                        Mathf.Min(total, d0 + 6f));
          Vector3 dirv = (pp2 - pp); dirv.y = 0f;
          if (dirv.sqrMagnitude < 0.01f) continue;
          dirv.Normalize();
          Vector3 curb = pp + new Vector3(dirv.z, 0f, -dirv.x) * 7.0f;
          if (RealStreetClearance(kv.Key, curb) < 0.8f) continue;
          var parked = BuildCar(cols[(k * 4 + r * 2) % cols.Length],
                                false, (k + r) % 5);
          parked.transform.SetParent(world);
          parked.transform.position = curb + Vector3.up * 0.34f;
          parkedSpots.Add(curb); parkedCars.Add(parked);
          parked.transform.rotation = Quaternion.Euler(0f,
            Mathf.Atan2(dirv.x, dirv.z) * Mathf.Rad2Deg, 0f);
          AddSolid(curb, 1.25f, 2.9f,
                   Mathf.Atan2(dirv.x, dirv.z) * Mathf.Rad2Deg, 2.6f);
        }
      }
    }
    // SPAWN STREET life: traffic + pedestrians on the real spawn
    // street itself (42nd St NYC), so the first view is alive --
    // route-based city traffic may be streets away at spawn.
    {
      var info2 = kv.Value;
      Vector3 cp2 = cityPos[kv.Key];
      float yr = info2.spawnYaw * Mathf.Deg2Rad;
      Vector3 fwd2 = new Vector3(Mathf.Sin(yr), 0f, Mathf.Cos(yr));
      Vector3 base2 = cp2 + new Vector3(info2.spawn.x, 0f, info2.spawn.y);
      var line2 = new List<Vector3> {
        base2 - fwd2 * 260f, base2 + fwd2 * 340f };
      int nSpawn = kv.Key == "New York City" ? 6 : 3;
      for (int k = 0; k < nSpawn; k++) {
        var car2 = BuildCar(cols[(k * 3 + 1) % cols.Length], false, k % 5);
        car2.transform.SetParent(world);
        var tc2 = car2.GetComponent<TrafficCar>();
        tc2.cruise = CityData.MphToUps(Random.Range(15f, 23f));
        tc2.loop = true; tc2.shuttle = true; tc2.cityY = 0.34f;
        tc2.signalPhase = Random.Range(0f, 14f);
        // clearly visible at spawn (55/115 ahead, 70 behind...),
        // spawn spot itself (dist 260) kept clear
        float[] spawnD = { 315f, 375f, 190f, 215f, 445f, 140f };
        float d2 = spawnD[k % spawnD.Length];
        tc2.SetRoute(line2, d2, k % 2 == 0 ? 1f : -1f, 2.9f);
        trafficPool.Add(tc2);
      }
      for (int k = 0; k < (kv.Key == "New York City" ? 8 : 3); k++) {
        var ped2 = SpawnModel(world, "passenger", base2,
                             Vector3.one * 1.05f, 0f,
                             cols[(k * 4 + 2) % cols.Length], false);
        if (!ped2) continue;
        peds.Add(ped2.transform); pedRoutes.Add(line2);
        float[] pedD = { 225f, 295f, 180f, 340f, 150f, 395f, 260f, 120f };
        pedDist.Add(pedD[k % pedD.Length]);
        pedDir.Add(k % 2 == 0 ? 1f : -1f);
        pedSide.Add(2.4f); // line2 already lane-offset: total ~6.6
      }
    }
    // parked cars lining the spawn street (street-wall life)
    {
      var info3 = kv.Value;
      float yr3 = info3.spawnYaw * Mathf.Deg2Rad;
      Vector3 fwd3 = new Vector3(Mathf.Sin(yr3), 0f, Mathf.Cos(yr3));
      Vector3 right3 = new Vector3(fwd3.z, 0f, -fwd3.x);
      Vector3 center3 = cityPos[kv.Key] +
        new Vector3(info3.spawn.x, 0f, info3.spawn.y) - right3 * 4.2f;
      int placedPark = 0;
      for (int k = 0; k < 16 && placedPark < 10; k++) {
        float d3 = -95f + k * 24f;
        if (Mathf.Abs(d3) < 16f) continue;
        int sgn3 = k % 2 == 0 ? 1 : -1;
        Vector3 curb3 = center3 + fwd3 * d3 + right3 * sgn3 * 7.0f;
        if (RealStreetClearance(kv.Key, curb3) < 0.8f) continue;
        var parked3 = BuildCar(cols[(k * 5 + 2) % cols.Length],
                               false, k % 5);
        parked3.transform.SetParent(world);
        parked3.transform.position = curb3 + Vector3.up * 0.34f;
        parkedSpots.Add(curb3); parkedCars.Add(parked3);
        parked3.transform.rotation = Quaternion.Euler(0f,
          Mathf.Atan2(fwd3.x, fwd3.z) * Mathf.Rad2Deg +
          (sgn3 > 0 ? 0f : 180f), 0f);
        AddSolid(curb3, 1.25f, 2.9f,
                 Mathf.Atan2(fwd3.x, fwd3.z) * Mathf.Rad2Deg, 2.6f);
        placedPark++;
      }
    }
    cityCarsBuilt = cityCars;
  }
  bool TrafficOffRoad(TrafficCar tc) {
    // highway traffic inside a city grid drives on grass where
    // the divided deck is clipped away (next14 screenshot)
    return !tc.loop && DistToCities(tc.transform.position) < 165f;
  }
  void PlaceTraffic(TrafficCar tc, bool anywhere = false) {
    if (tc.loop) return;
    Vector3 tp = taxi ? taxi.transform.position : Vector3.zero;
    // nearest point on any highway polyline to the player, then
    // place the car a few hundred units along that route (either
    // direction/lane) so traffic is actually where you drive.
    int bestLine = 0; float bestD = 1e18f, bestDist = 0f;
    for (int i = 0; i < roadLines.Count; i++) {
      var line = roadLines[i]; float acc = 0f;
      for (int j = 0; j + 1 < line.Count; j++) {
        Vector3 a = line[j], ab = line[j+1] - a;
        float seg = ab.magnitude;
        float t = seg > 0f ? Mathf.Clamp01(Vector3.Dot(tp - a, ab) / (seg * seg)) : 0f;
        float d = Vector3.Distance(tp, a + ab * t);
        if (d < bestD) { bestD = d; bestLine = i; bestDist = acc + seg * t; }
        acc += seg;
      }
    }
    int li = Random.value < 0.88f ? bestLine : Random.Range(0, roadLines.Count);
    var pts = roadLines[li];
    float total = 0f;
    for (int i = 0; i + 1 < pts.Count; i++) total += Vector3.Distance(pts[i], pts[i+1]);
    float anchor = li == bestLine ? bestDist : Random.Range(0f, total);
    float offset = Random.Range(150f, 1250f) * (Random.value < 0.5f ? 1f : -1f); // next28 alive, closer
    float dist = anchor + offset;
    if (dist < 80f || dist > total - 80f) dist = anchor - offset;
    dist = Mathf.Clamp(dist, 80f, Mathf.Max(81f, total - 80f));
    // never place highway traffic inside a city grid (deck is
    // clipped there; car would sit on grass/streets diagonally)
    for (int tries = 0; tries < 8; tries++) {
      Vector3 cand = TrafficCar.PointAt(pts, dist);
      if (DistToCities(cand) > 185f) break;
      dist += 260f;
      if (dist > total - 80f) dist = 120f + tries * 180f;
    }
    float[] lanes26 = { 6.25f, 11.75f, 17.25f, 22.75f }; // next26 4 lanes
    tc.SetRoute(pts, dist, Random.value < 0.5f ? 1 : -1,
                lanes26[Random.Range(0, 4)]);
  }
  // next28: put an avenue car on the connector nearest the taxi
  void PlaceAvenueTraffic(TrafficCar tc) {
    if (connectorLines.Count == 0) return;
    Vector3 tp = taxi ? taxi.transform.position : Vector3.zero;
    int best = 0; float bestD = 1e18f, bestAcc = 0f;
    for (int i = 0; i < connectorLines.Count; i++) {
      var line = connectorLines[i];
      if (LineFar(line, tp, bestD)) continue;
      float acc = 0f;
      for (int j = 0; j + 1 < line.Count; j++) {
        Vector3 ab = line[j+1] - line[j];
        float seg = ab.magnitude;
        float t = seg > 0f ? Mathf.Clamp01(Vector3.Dot(
          tp - line[j], ab) / (seg * seg)) : 0f;
        float d = Vector3.Distance(tp, line[j] + ab * t);
        if (d < bestD) { bestD = d; best = i; bestAcc = acc + seg * t; }
        acc += seg;
      }
    }
    var pts = connectorLines[best];
    float total = 0f;
    for (int i = 0; i + 1 < pts.Count; i++)
      total += Vector3.Distance(pts[i], pts[i+1]);
    float dist = Mathf.Clamp(bestAcc + Random.Range(140f, 700f) *
      (Random.value < 0.5f ? 1f : -1f), 30f, Mathf.Max(31f, total - 30f));
    tc.SetRoute(pts, dist, Random.value < 0.5f ? 1f : -1f, 5.6f);
  }
  void BuildBeacon(Transform world) {
    beacon = new GameObject("FareBeacon");
    beacon.transform.SetParent(world);
    var bm = SpawnModel(beacon.transform, "beacon", Vector3.zero,
                        Vector3.one * 0.62f, 0f, Color.white, false);
    if (bm) beaconRenderer = bm.GetComponentInChildren<Renderer>();
    passenger = new GameObject("Passenger");
    passenger.transform.SetParent(world);
    SpawnModel(passenger.transform, "passenger", Vector3.zero,
               Vector3.one * 1.15f, 0f, Color.white);
    // no floating TAXI label; beacon marks the pickup
  }

  // Cars are model assets: body model + 4 wheel models the
  // controller spins/steers (WheelFL/FR/RL/RR transforms).
  GameObject BuildCar(Color body, bool isTaxi, int variant = 0) {
    var car = new GameObject(isTaxi ? "NYC Taxi" : "Traffic");
    // REALISTIC CC0 cars (3DAssets.dev GLBs, decimated): hero taxi
    // ~12k tris, traffic ~4.2k each, shared meshes/materials.
    string[] variants = { "car_sedan", "car_suv", "car_pickup",
      "car_van", "car_hatch", "car_truck", "car_bus" };
    float[,] wheelXZ = { {0.854f,1.59f}, {0.916f,1.61f}, {0.856f,1.73f},
      {0.914f,1.75f}, {0.837f,1.49f}, {1.0f,2.2f}, {1.042f,2.21f} };
    string model = isTaxi ? "taxi_body" : variants[variant % variants.Length];
    // body on its own root so physics can roll/pitch/suspend the
    // body while wheels stay planted
    var bodyRoot = new GameObject("BodyRoot");
    bodyRoot.transform.SetParent(car.transform, false);
    SpawnModel(bodyRoot.transform, model, Vector3.zero,
               Vector3.one, 0f, body);
    // real-car details: mirrors/handles/plates/grille/lights
    float[,] carDims = { {2.15f,1.55f,5.39f}, {2.31f,1.90f,5.49f},
      {2.22f,1.81f,5.79f}, {2.34f,2.41f,5.89f}, {2.19f,1.64f,4.89f},
      {2.67f,3.17f,7.60f}, {2.62f,3.05f,7.20f} };
    int vi = variant % 7;
    Vector3 dScale = isTaxi ? new Vector3(2.4f/2.2f, 1.84f/1.7f, 5.64f/5.5f)
      : new Vector3(carDims[vi,0]/2.2f, carDims[vi,1]/1.7f,
                    carDims[vi,2]/5.5f);
    SpawnModel(bodyRoot.transform, "car_detail", Vector3.zero,
               dScale, 0f, body, false);
    if (isTaxi) // bold two-row checker band, crisp from behind
      SpawnModel(bodyRoot.transform, "taxi_checker", Vector3.zero,
                 Vector3.one, 0f, Color.white);
    string[] wNames = { "WheelFL", "WheelFR", "WheelRL", "WheelRR" };
    float wx = isTaxi ? 1.03f : wheelXZ[variant % 7, 0];
    float wz = isTaxi ? 1.65f : wheelXZ[variant % 7, 1];
    float carScale = variant >= 5 && !isTaxi ? 1.22f : 1f;
    float wheelScale = isTaxi ? 1.20f : carScale;
    float wy = 0.384f * wheelScale; // wheel center = radius
    Vector3[] wPos = { new Vector3(-wx, wy, wz), new Vector3(wx, wy, wz),
                       new Vector3(-wx, wy, -wz), new Vector3(wx, wy, -wz) };
    for (int i = 0; i < 4; i++) {
      var wheel = SpawnModel(car.transform, "wheel", wPos[i],
                             Vector3.one * wheelScale, 0f, Color.white);
      if (wheel) wheel.name = wNames[i];
    }
    car.transform.localScale = Vector3.one * (isTaxi ? 1.18f : 1.12f);
    if (!isTaxi) {
      var tc0 = car.AddComponent<TrafficCar>();
      tc0.halfW = carDims[vi,0] * 0.5f * 1.12f;
      tc0.halfL = carDims[vi,2] * 0.5f * 1.12f;
    }
    if (isTaxi) {
      // TAXI letters are model geometry on both roof-sign faces
      // (TextMesh rendered huge/mirrored/duplicated — removed).
      var hl = new GameObject("HeadlightBeam");
      hl.transform.SetParent(bodyRoot.transform);
      hl.transform.localPosition = new Vector3(0f, 0.95f, 2.7f);
      hl.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
      var spot = hl.AddComponent<Light>();
      spot.type = LightType.Spot;
      spot.spotAngle = 54f; spot.range = 190f; spot.intensity = 0f;
      spot.color = new Color(1f, 0.95f, 0.8f);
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
                     Vector2.zero, size, TextAnchor.MiddleCenter,
                     label.Length == 1 ? 96 : 30, Color.white);
    t.rectTransform.anchorMin = Vector2.zero;
    t.rectTransform.anchorMax = Vector2.one;
    t.rectTransform.sizeDelta = Vector2.zero;
    t.rectTransform.anchoredPosition = Vector2.zero;
    // multi-touch safe: count pointers per button (steer + gas at
    // once, two fingers on one pedal), slide-on steering via
    // PointerEnter while a touch is down, press visual feedback,
    // and every exit/up path clears -- no stuck buttons.
    int pointers = 0;
    Color baseCol = bg;
    System.Action refresh = () => {
      onHold(pointers > 0);
      img.color = pointers > 0
        ? new Color(baseCol.r + 0.25f, baseCol.g + 0.25f,
                    baseCol.b + 0.25f, 0.92f) : baseCol;
    };
    var trigger = g.AddComponent<EventTrigger>();
    var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
    down.callback.AddListener(_ => { pointers++; refresh(); });
    trigger.triggers.Add(down);
    var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
    enter.callback.AddListener(e => {
      var pe = (UnityEngine.EventSystems.PointerEventData)e;
      if (pe.pointerId < 0 && Input.touchCount == 0) return;
      if (Input.touchCount > 0 || Input.GetMouseButton(0)) {
        pointers = Mathf.Max(pointers, 1); refresh();
      }
    });
    trigger.triggers.Add(enter);
    var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
    up.callback.AddListener(_ => {
      pointers = Mathf.Max(0, pointers - 1); refresh();
    });
    trigger.triggers.Add(up);
    var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
    exit.callback.AddListener(_ => { pointers = 0; refresh(); });
    trigger.triggers.Add(exit);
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
    ol.effectColor = new Color(1f, 0.776f, 0.102f, 0.30f); // Sites plate gold border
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

  Vector2 MapXY(Vector3 worldPos, float sx, float sy) {
    // Same lon/lat window as UsOutlineSprite (-125..-66, 24..50)
    // so outline, roads, city dots and the taxi dot all line up
    // at their real positions (Drive Forever-style map).
    Vector3 m = worldPos + CityData.WorldOffset;
    float lon = m.x / CityData.KX + CityData.CLON;
    float lat = m.z / CityData.KZ + CityData.CLAT;
    return new Vector2(
      Mathf.Clamp(((lon + 125f) / 59f) * 2f - 1f, -1f, 1f) * sx,
      Mathf.Clamp(((lat - 24f) / 26f) * 2f - 1f, -1f, 1f) * sy);
  }
  void MapLine(Transform parent, Vector2 a, Vector2 b, Color c, float w) {
    var g = new GameObject("MapLine");
    g.transform.SetParent(parent, false);
    var img = g.AddComponent<Image>();
    img.color = c; img.raycastTarget = false;
    var rt = g.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
    rt.pivot = new Vector2(0.5f, 0.5f);
    rt.anchoredPosition = (a + b) / 2f;
    rt.sizeDelta = new Vector2(Vector2.Distance(a, b), w);
    rt.localRotation = Quaternion.Euler(0f, 0f,
      Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
  }
  static Sprite usSprite;
  static Sprite UsOutlineSprite() {
    if (usSprite) return usSprite;
    // simplified CONUS border/coast (lon,lat), clockwise from Maine
    float[,] poly = {
      {-67f,47f},{-69f,44f},{-70.5f,42f},{-72f,41f},{-74f,40f},{-75.5f,38.5f},
      {-76f,37f},{-75.8f,35f},{-77f,34f},{-79f,33f},{-81f,31f},{-81.5f,28.5f},
      {-80f,26.5f},{-81f,25.5f},{-82f,28f},{-84f,30f},{-86f,30.4f},{-89f,30.2f},
      {-89.5f,29f},{-92f,29.5f},{-94f,29.7f},{-97f,26f},{-99f,27.5f},{-101f,29.8f},
      {-104.5f,29f},{-106.5f,31.8f},{-108.5f,31.8f},{-111f,31.3f},{-114.8f,32.5f},
      {-117f,32.5f},{-117.5f,34f},{-120.5f,34.6f},{-122f,37f},{-122.5f,38.5f},
      {-124f,40.5f},{-124f,43f},{-124f,46.3f},{-123f,48.4f},{-120f,49f},
      {-110f,49f},{-100f,49f},{-97f,49f},{-95f,49f},{-92f,48f},{-89f,47.5f},
      {-87f,46.8f},{-84.5f,46.5f},{-84f,45.8f},{-82.5f,43f},{-79f,43.3f},
      {-76.5f,43.6f},{-73.5f,45f},{-71f,45f},{-69f,47.3f} };
    int W = 200, H = 120;
    var tex = new Texture2D(W, H);
    for (int y = 0; y < H; y++)
      for (int x = 0; x < W; x++) {
        float lon = -125f + x / (float)W * 59f;   // -125..-66
        float lat = 24f + y / (float)H * 26f;     // 24..50
        bool inside = false;
        for (int i = 0, j = poly.GetLength(0) - 1;
             i < poly.GetLength(0); j = i++) {
          float xi = poly[i,0], yi = poly[i,1];
          float xj = poly[j,0], yj = poly[j,1];
          if ((yi > lat) != (yj > lat) &&
              lon < (xj - xi) * (lat - yi) / (yj - yi) + xi)
            inside = !inside;
        }
        tex.SetPixel(x, y, inside ? Color.white : Color.clear);
      }
    tex.Apply();
    usSprite = Sprite.Create(tex, new Rect(0, 0, W, H),
                             new Vector2(0.5f, 0.5f));
    return usSprite;
  }
  void DrawMapLand(Transform parent, float sx, float sy) {
    // stylized America landmass + interstate web on the map (UI)
    var land = new Color(0.30f, 0.58f, 0.32f, 0.95f);
    Vector2 P(float lat, float lon) {
      return MapXY(CityData.Proj(lat, lon), sx, sy);
    }
    // recognizable USA outline (simplified real border/coast points,
    // rasterized once) instead of blobby ellipses
    var outline = MakeDot(parent, land, 2f);
    outline.anchoredPosition = Vector2.zero;
    outline.sizeDelta = new Vector2(sx * 2f, sy * 2f);
    outline.GetComponent<Image>().sprite = UsOutlineSprite();
    // Great Lakes in blue at real positions
    var lakeCol = new Color(0.10f, 0.42f, 0.82f, 0.95f);
    float[,] lakes = { {47f,-88f,9f}, {44f,-87f,7f},
      {44.8f,-82.5f,7f}, {42.2f,-81f,6f}, {43.6f,-77.8f,5f} };
    for (int i = 0; i < lakes.GetLength(0); i++) {
      var lk = MakeDot(parent, lakeCol, lakes[i,2] * sx / 68f);
      lk.anchoredPosition = P(lakes[i,0], lakes[i,1]);
    }
    var roadCol = new Color(1f, 0.80f, 0.25f, 0.85f);
    foreach (var r in CityData.Roads) {
      var ca = CityData.Cities[System.Array.FindIndex(CityData.Cities,
        c => c.n == r.a)];
      var cb = CityData.Cities[System.Array.FindIndex(CityData.Cities,
        c => c.n == r.b)];
      MapLine(parent, P(ca.lat, ca.lon), P(cb.lat, cb.lon), roadCol,
              sx > 200f ? 2.2f : 1.4f);
    }
  }

  void ApplyMapTransform() {
    if (!bigMapPlate) return;
    bigMapPlate.transform.localScale =
      new Vector3(mapZoom, mapZoom, 1f);
    bigMapPlate.GetComponent<RectTransform>().anchoredPosition =
      new Vector2(mapPanX - mapFocus.x * (mapZoom - 1f),
                  36f + mapPanY - mapFocus.y * (mapZoom - 1f));
  }
  void SetMapZoom(float z) {
    mapZoom = Mathf.Clamp(z, 1f, 8f);
    if (mapZoom <= 1.01f) { mapPanX = 0f; mapPanY = 0f; }
    ApplyMapTransform();
    RefreshBigMapStreets();
  }
  void RecentreMap() {
    // RECENTRE: back to the taxi, street-level zoom (reference)
    mapFocus = MapXY(taxi ? taxi.transform.position
                           : Vector3.zero, 460f, 225f);
    mapPanX = 0f; mapPanY = 0f;
    SetMapZoom(Mathf.Max(mapZoom, 2.6f));
  }
  // Full-map gestures: drag to look around, pinch / wheel /
  // buttons to zoom (Max, 2026-12-17, like the reference)
  float pinchDist; Vector2 lastDragPos; bool draggingMap;
  void UpdateMapGestures() {
    if (!mapOverlay || !mapOverlay.activeSelf) return;
    if (Input.touchCount == 2) {
      var t0 = Input.GetTouch(0); var t1 = Input.GetTouch(1);
      float d = Vector2.Distance(t0.position, t1.position);
      if (pinchDist > 1f && d > 1f)
        SetMapZoom(mapZoom * d / pinchDist);
      pinchDist = d; draggingMap = false;
      return;
    }
    pinchDist = 0f;
    float wheel = Input.GetAxis("Mouse ScrollWheel");
    if (Mathf.Abs(wheel) > 0.01f)
      SetMapZoom(mapZoom * (wheel > 0f ? 1.18f : 0.85f));
    bool down = Input.GetMouseButton(0) || Input.touchCount == 1;
    Vector2 pos = Input.touchCount == 1
      ? Input.GetTouch(0).position
      : (Vector2)Input.mousePosition;
    // ignore drags starting on search/buttons (top + bottom bars)
    float topBar = Screen.height * 0.86f;
    float botBar = Screen.height * 0.14f;
    if (down && !draggingMap && pos.y < topBar && pos.y > botBar) {
      draggingMap = true; lastDragPos = pos;
    } else if (down && draggingMap) {
      Vector2 delta = pos - lastDragPos; lastDragPos = pos;
      float sc = Mathf.Max(0.35f, Screen.height / 1080f);
      mapPanX += delta.x / sc; mapPanY += delta.y / sc;
      float lim = 520f * mapZoom;
      mapPanX = Mathf.Clamp(mapPanX, -lim, lim);
      mapPanY = Mathf.Clamp(mapPanY, -lim * 0.7f, lim * 0.7f);
      ApplyMapTransform();
    } else if (!down) draggingMap = false;
  }
  void RefreshBigMapStreets() {
    foreach (var rt in bigStreetLines) if (rt) Destroy(rt.gameObject);
    bigStreetLines.Clear();
    if (!bigMapPlate || !taxi || mapZoom < 2.2f) return;
    Vector3 p = taxi.transform.position; int drawn = 0;
    // generic city grid streets (yellow main / white streets)
    {
      int nearI = NearestCity(p);
      Vector3 cp = cityPos[CityData.Cities[nearI].n];
      if (Vector3.Distance(p, cp) < 1400f)
        foreach (float o in new[]{-300f,-180f,-60f,0f,60f,180f,300f}) {
          foreach (var seg in new[] {
              new[]{cp+new Vector3(o,0,-430f), cp+new Vector3(o,0,430f)},
              new[]{cp+new Vector3(-430f,0,o), cp+new Vector3(430f,0,o)} }) {
            Vector2 A = MapXY(seg[0], 460f, 225f);
            Vector2 B = MapXY(seg[1], 460f, 225f);
            var g = new GameObject("BigStreet");
            g.transform.SetParent(bigMapPlate.transform, false);
            var img = g.AddComponent<Image>();
            img.color = o == 0f ? new Color(1f,0.82f,0.25f,0.95f)
                                : new Color(1f,1f,1f,0.85f);
            img.raycastTarget = false;
            var rt = g.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (A + B) * 0.5f;
            rt.sizeDelta = new Vector2(
              Mathf.Max(1.5f, Vector2.Distance(A, B)),
              1.8f / mapZoom + 0.6f);
            rt.localRotation = Quaternion.Euler(0f, 0f,
              Mathf.Atan2(B.y - A.y, B.x - A.x) * Mathf.Rad2Deg);
            bigStreetLines.Add(rt); drawn++;
          }
        }
    }
    foreach (var kv in RealCities.ByCity) {
      var info = kv.Value;
      if (Vector3.Distance(p, cityPos[kv.Key]) > info.radius + 600f)
        continue;
      for (int i = 0; i < info.segs.GetLength(0) && drawn < 260; i++) {
        Vector3 a = cityPos[kv.Key] +
          new Vector3(info.segs[i,0], 0f, info.segs[i,1]);
        Vector3 b = cityPos[kv.Key] +
          new Vector3(info.segs[i,2], 0f, info.segs[i,3]);
        if (Vector3.Distance(p, (a + b) * 0.5f) > 1100f) continue;
        Vector2 A = MapXY(a, 460f, 225f), B = MapXY(b, 460f, 225f);
        var g = new GameObject("BigStreet");
        g.transform.SetParent(bigMapPlate.transform, false);
        var img = g.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0.85f);
        img.raycastTarget = false;
        var rt = g.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = (A + B) * 0.5f;
        rt.sizeDelta = new Vector2(
          Mathf.Max(1.5f, Vector2.Distance(A, B)), 1.6f / mapZoom + 0.6f);
        rt.localRotation = Quaternion.Euler(0f, 0f,
          Mathf.Atan2(B.y - A.y, B.x - A.x) * Mathf.Rad2Deg);
        bigStreetLines.Add(rt); drawn++;
      }
    }
  }
  void SearchMapCity() {
    if (!mapSearch) return;
    string q = mapSearch.text.Trim().ToLowerInvariant();
    if (q.Length == 0) return;
    foreach (var c in CityData.Cities) {
      if (c.n.ToLowerInvariant().Contains(q)) {
        if (mapSearchDot) {
          mapSearchDot.gameObject.SetActive(true);
          mapSearchDot.anchoredPosition =
            MapXY(CityData.Proj(c.lat, c.lon), 460f, 225f);
        }
        mapFocus = MapXY(CityData.Proj(c.lat, c.lon), 460f, 225f);
        mapPanX = 0f; mapPanY = 0f;
        SetMapZoom(2.6f);
        ShowToast(c.n + ", " + c.s, "found on the map");
        return;
      }
    }
    ShowToast("City not found", "try NYC, Chicago, Miami…");
  }
  // Nearest real named street (route polyline) to the taxi:
  // name, distance in local units, direction arrow vs heading.
  bool NearestNamedStreet(out string name, out float dist,
                          out string arrow) {
    name = null; dist = 1e9f; arrow = "↑";
    Vector3 p = taxi.transform.position;
    float heading = taxi.transform.eulerAngles.y;
    foreach (var kv in RealCities.ByCity) {
      var info = kv.Value;
      if (Vector3.Distance(p, cityPos[kv.Key]) > info.radius + 500f)
        continue;
      for (int r = 0; r < info.routes.Length; r++) {
        var route = info.routes[r];
        for (int i = 0; i + 1 < route.GetLength(0); i++) {
          Vector3 a = cityPos[kv.Key] +
            new Vector3(route[i,0], 0f, route[i,1]);
          Vector3 b = cityPos[kv.Key] +
            new Vector3(route[i+1,0], 0f, route[i+1,1]);
          Vector3 ab = b - a; ab.y = 0f;
          float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(
            Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
          Vector3 q = a + ab * t;
          float d = Vector3.Distance(p, q);
          if (d < dist) {
            dist = d;
            name = r < info.routeNames.Length
              ? info.routeNames[r] : kv.Key;
            float ang = Mathf.Atan2(q.x - p.x, q.z - p.z) *
                        Mathf.Rad2Deg;
            float rel = Mathf.DeltaAngle(heading, ang);
            arrow = Mathf.Abs(rel) < 35f ? "↑" :
                    rel > 0f ? "→" : "←";
          }
        }
      }
    }
    if (name != null) return true;
    // generic cities: real grid street names (reference minimap
    // street label) + interstate name when on the highway
    int nearI = NearestCity(p);
    Vector3 cp = cityPos[CityData.Cities[nearI].n];
    float dx = p.x - cp.x, dz = p.z - cp.z;
    float bestRoad = 1e9f; string roadName = null;
    for (int i = 0; i < roadLines.Count; i++) {
      if (LineFar(roadLines[i], p, bestRoad)) continue;
      float d = DistToLines(
        new List<List<Vector3>>{roadLines[i]}, p);
      if (d < bestRoad) { bestRoad = d; roadName = roadNames[i]; }
    }
    if (bestRoad < 19f && roadName != null) {
      name = roadName.Split('·')[0]; dist = bestRoad; arrow = "↑";
      return true;
    }
    if (Mathf.Abs(dx) < 448f && Mathf.Abs(dz) < 448f) {
      float[] offs = { -300f,-180f,-60f,0f,60f,180f,300f };
      string[] aveNames = { "1st Avenue","3rd Avenue","5th Avenue",
        "7th Avenue","9th Avenue","11th Avenue","13th Avenue" };
      string[] stNames = { "West 14th St","West 23rd St",
        "West 34th St","West 42nd St","West 50th St",
        "West 59th St","West 72nd St" };
      int bi = 0; float bd = 1e9f; bool vert = true;
      for (int i = 0; i < offs.Length; i++) {
        if (Mathf.Abs(dx - offs[i]) < bd) {
          bd = Mathf.Abs(dx - offs[i]); bi = i; vert = true; }
        if (Mathf.Abs(dz - offs[i]) < bd) {
          bd = Mathf.Abs(dz - offs[i]); bi = i; vert = false; }
      }
      name = vert ? aveNames[bi] : stNames[bi];
      dist = bd;
      Vector3 q = vert ? new Vector3(cp.x + offs[bi], 0f, p.z)
                       : new Vector3(p.x, 0f, cp.z + offs[bi]);
      float ang = Mathf.Atan2(q.x - p.x, q.z - p.z) * Mathf.Rad2Deg;
      float rel = Mathf.DeltaAngle(heading, ang);
      arrow = Mathf.Abs(rel) < 35f ? "↑" : rel > 0f ? "→" : "←";
      return true;
    }
    if (DistToConnectors(p) < 15f) {
      name = "Interstate Avenue"; dist = DistToConnectors(p);
      arrow = "↑"; return true;
    }
    return false;
  }
  RectTransform PoolLocalLine() {
    if (localLineCursor < localLines.Count) {
      var rt = localLines[localLineCursor++];
      rt.gameObject.SetActive(true);
      return rt;
    }
    var g = new GameObject("LocalStreet");
    g.transform.SetParent(localMapRoot, false);
    var img = g.AddComponent<Image>(); img.raycastTarget = false;
    var rt2 = g.GetComponent<RectTransform>();
    rt2.anchorMin = rt2.anchorMax = new Vector2(0.5f, 0.5f);
    rt2.pivot = new Vector2(0.5f, 0.5f);
    localLines.Add(rt2); localLineCursor++;
    return rt2;
  }
  void DrawLocalSeg(Vector3 p, float cos, float sin, Vector3 a,
                    Vector3 b, float w, Color col) {
    Vector2 A = LocalMapPt(a - p, cos, sin);
    Vector2 B = LocalMapPt(b - p, cos, sin);
    if (A.magnitude > 190f && B.magnitude > 190f) return;
    var rt = PoolLocalLine();
    rt.GetComponent<Image>().color = col;
    rt.anchoredPosition = (A + B) * 0.5f;
    rt.sizeDelta = new Vector2(Mathf.Max(2f, Vector2.Distance(A,B)), w);
    rt.localRotation = Quaternion.Euler(0f,0f,
      Mathf.Atan2(B.y-A.y, B.x-A.x) * Mathf.Rad2Deg);
  }
  void RefreshLocalMinimap() {
    if (!localMapRoot || !taxi) return;
    // pooled lines/text, refreshed at HUD tick: smooth heading-up
    // rotation, no destroy/create churn (Max minimap pass)
    localLineCursor = 0; localTextCursor = 0;
    Vector3 p = taxi.transform.position;
    float targetHeading = taxi.transform.eulerAngles.y;
    if (!mapHeadingInit) {
      mapHeadingSmooth = targetHeading; mapHeadingInit = true;
    }
    mapHeadingSmooth = Mathf.LerpAngle(mapHeadingSmooth,
                                       targetHeading, 0.45f);
    float heading = mapHeadingSmooth * Mathf.Deg2Rad;
    float cos = Mathf.Cos(heading), sin = Mathf.Sin(heading);
    // generic city street grid (streets at -300..300) + avenues +
    // interstates near the taxi: local streets like the reference
    {
      int nearI = NearestCity(p);
      Vector3 cp = cityPos[CityData.Cities[nearI].n];
      if (Vector3.Distance(p, cp) < 900f) {
        foreach (float o in new[]{-300f,-180f,-60f,0f,60f,180f,300f}) {
          DrawLocalSeg(p, cos, sin, cp+new Vector3(o,0,-430f), cp+new Vector3(o,0,430f), o==0f?4.2f:2.8f, o==0f?new Color(1f,0.82f,0.25f,0.95f):new Color(1f,1f,1f,0.88f));
          DrawLocalSeg(p, cos, sin, cp+new Vector3(-430f,0,o), cp+new Vector3(430f,0,o), o==0f?4.2f:2.8f, o==0f?new Color(1f,0.82f,0.25f,0.95f):new Color(1f,1f,1f,0.88f));
        }
      }
      foreach (var line in connectorLines)
        for (int i=0;i+1<line.Count;i++)
          if (Vector3.Distance(p,(line[i]+line[i+1])*0.5f)<520f)
            DrawLocalSeg(p,cos,sin,line[i],line[i+1],4.6f,new Color(1f,0.90f,0.55f,0.95f));
      foreach (var line in roadLines)
        for (int i=0;i+1<line.Count;i++)
          if (Vector3.Distance(p,(line[i]+line[i+1])*0.5f)<620f)
            DrawLocalSeg(p,cos,sin,line[i],line[i+1],6f,new Color(1f,0.78f,0.15f,1f));
    }
    foreach (var kv in RealCities.ByCity) {
      var info = kv.Value;
      if (Vector3.Distance(p, cityPos[kv.Key]) > info.radius + 300f)
        continue;
      int drawn = 0;
      for (int i = 0; i < info.segs.GetLength(0) && drawn < 110;
           i++) {
        Vector3 a = cityPos[kv.Key] +
          new Vector3(info.segs[i,0], 0f, info.segs[i,1]);
        Vector3 b = cityPos[kv.Key] +
          new Vector3(info.segs[i,2], 0f, info.segs[i,3]);
        if (Vector3.Distance(p, (a + b) * 0.5f) > 240f) continue;
        Vector2 A = LocalMapPt(a - p, cos, sin);
        Vector2 B = LocalMapPt(b - p, cos, sin);
        var g = new GameObject("LocalStreet");
        g.transform.SetParent(localMapRoot, false);
        var img = g.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0.75f);
        img.raycastTarget = false;
        var rt = g.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = (A + B) * 0.5f;
        rt.sizeDelta = new Vector2(
          Mathf.Max(2f, Vector2.Distance(A, B)), 2.2f);
        rt.localRotation = Quaternion.Euler(0f, 0f,
          Mathf.Atan2(B.y - A.y, B.x - A.x) * Mathf.Rad2Deg);
        localLines.Add(rt); drawn++;
      }
    }
    // route line: taxi -> guidance aim (green, white casing)
    if (routeAimValid && gameMode != 1) {
      DrawLocalSeg(p, cos, sin, p, routeAimPos, 8f,
                   new Color(1f,1f,1f,0.9f));
      DrawLocalSeg(p, cos, sin, p, routeAimPos, 5f,
                   new Color(0.15f,0.85f,0.35f,1f));
    }
    DrawParkingIcons(p, cos, sin);
    for (int i = localLineCursor; i < localLines.Count; i++)
      if (localLines[i]) localLines[i].gameObject.SetActive(false);
    for (int i = localTextCursor; i < localTextPool.Count; i++)
      if (localTextPool[i])
        localTextPool[i].gameObject.SetActive(false);
    if (mapNorth) {
      float na = -mapHeadingSmooth * Mathf.Deg2Rad;
      mapNorth.anchoredPosition =
        new Vector2(Mathf.Sin(na), Mathf.Cos(na)) * 126f;
    }
  }
  void DrawParkingIcons(Vector3 p, float cos, float sin) {
    int n = 0;
    foreach (var s in parkedSpots) {
      if (n >= 8 || Vector3.Distance(p, s) > 300f) continue;
      Vector2 q = LocalMapPt(s - p, cos, sin);
      if (q.magnitude > 132f) continue;
      RectTransform rt;
      if (localTextCursor < localTextPool.Count) {
        rt = localTextPool[localTextCursor++];
        rt.gameObject.SetActive(true);
      } else {
        var g = new GameObject("ParkP");
        g.transform.SetParent(localMapRoot, false);
        var tx = g.AddComponent<Text>();
        tx.font = UiFont(); tx.text = "P"; tx.fontSize = 19;
        tx.fontStyle = FontStyle.Bold;
        tx.color = Color.white;
        tx.alignment = TextAnchor.MiddleCenter;
        tx.raycastTarget = false;
        var ol = g.AddComponent<Outline>();
        ol.effectColor = new Color(0.10f, 0.35f, 0.95f, 1f);
        ol.effectDistance = new Vector2(2.5f, -2.5f);
        rt = g.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(24, 24);
        localTextPool.Add(rt); localTextCursor++;
      }
      rt.anchoredPosition = q; n++;
    }
  }
  static Vector2 LocalMapPt(Vector3 d, float cos, float sin) {
    // heading-up: forward = +y on the minimap, 0.30 px per unit
    return new Vector2((d.x * cos - d.z * sin) * 0.42f,
                       (d.x * sin + d.z * cos) * 0.42f);
  }

  void BuildHud() {
    var canvasGo = new GameObject("HUD");
    var canvas = canvasGo.AddComponent<Canvas>();
    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
    canvas.sortingOrder = 100; // HUD/start always above the 3D view
    var scaler = canvasGo.AddComponent<CanvasScaler>();
    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
    scaler.referenceResolution = new Vector2(1920f, 1080f); // phone: HUD ~2/3 size, still tappable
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
                     new Vector2(12, -12), new Vector2(258, 352));
    left.transform.localScale = Vector3.one * 0.92f; // next27 Sites plate, bigger
    left.SetActive(true); // next27 Sites HUD restored
    cityText = MakeText(left.transform, "NEW YORK CITY", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -8), new Vector2(224, 30), TextAnchor.UpperLeft, 25, Color.white);
    MakeText(left.transform, "C A S H", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(14, -40), new Vector2(120, 16), TextAnchor.UpperLeft, 12, MutedText);
    cashText = MakeText(left.transform, "$" + cash, new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -56), new Vector2(118, 34), TextAnchor.UpperLeft, 30, GoldText);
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
    fuelFill = Bar(left.transform, "FUEL", "100%", new Vector2(14, -146), 244,
                   new Color(1f, 0.776f, 0.102f, 1f), out fuelPct);
    fuelPct.name = "FuelPct";
    gearText = MakeText(left.transform, "PARKED • NEW YORK CITY, NY",
                   new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -178),
                   new Vector2(244, 18), TextAnchor.UpperLeft, 11, MutedText);
    gearText.horizontalOverflow = HorizontalWrapMode.Overflow;
    gearText.resizeTextForBestFit = true;
    gearText.resizeTextMinSize = 8; gearText.resizeTextMaxSize = 11;
    Text boostRight;
    boostFill = Bar(left.transform, "TURBO", "SHIFT", new Vector2(14, -204), 244,
                    new Color(0.216f, 0.714f, 1f, 1f), out boostRight);
    Text dmgPct;
    dmgFill = Bar(left.transform, "DAMAGE", "0%", new Vector2(14, -238), 244,
                  new Color(0.89f, 0.24f, 0.18f, 1f), out dmgPct);
    dmgPct.name = "DmgPct";
    wxText = MakeText(left.transform, "☀ CLEAR", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -274), new Vector2(224, 20), TextAnchor.UpperLeft, 14,
                   new Color(0.725f, 0.796f, 0.867f, 1f));
    radioText = MakeText(left.transform, RadioNames[0], new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -298), new Vector2(224, 20), TextAnchor.UpperLeft, 14, GoldText);
    hud = MakeText(left.transform, "", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(14, -322), new Vector2(224, 20), TextAnchor.UpperLeft, 13, MutedText);
    // clock chip under the plate (Sites #p3-clock)
    var clockChip = Plate(hudRoot.transform, new Vector2(0, 0.56f), new Vector2(0, 0.5f),
                          new Vector2(12, -258), new Vector2(150, 36)); // Sites p3-clock left
    clockText = MakeText(clockChip.transform, "🕐 9:00 AM",
                   new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                   new Vector2(244, 30), TextAnchor.MiddleCenter, 17, Color.white);

    // --- top-center destination plate (Sites #dest-plate) ---
    var dest = Plate(hudRoot.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                     new Vector2(0, -12), new Vector2(560, 72)); // Sites dest centered
    dest.SetActive(true); // next27 Sites destination plate restored
    var arrowGo = MakeText(dest.transform, "▲", new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f),
                   new Vector2(30, 0), new Vector2(40, 40), TextAnchor.MiddleCenter, 30, GoldCol);
    destArrow = arrowGo.GetComponent<RectTransform>();
    destKind = MakeText(dest.transform, "PICK UP", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(58, -6), new Vector2(300, 18), TextAnchor.UpperLeft, 13, GoldText);
    destName = MakeText(dest.transform, "—", new Vector2(0, 1), new Vector2(0, 1),
                   new Vector2(58, -28), new Vector2(400, 34), TextAnchor.UpperLeft, 23, Color.white);
    destName.horizontalOverflow = HorizontalWrapMode.Overflow;
    destName.resizeTextForBestFit = true;
    destName.resizeTextMinSize = 14; destName.resizeTextMaxSize = 23;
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
           new Vector2(-12, -12), 228f, new Color(1f, 1f, 1f, 0.85f));
    var map = Circle(hudRoot.transform, new Vector2(1, 1), new Vector2(1, 1),
           new Vector2(-15, -15), 222f, new Color(0.125f, 0.141f, 0.173f, 1f)); // Sites #20242c 148px
    // local-street minimap (reference): dark disc + street lines
    // drawn by RefreshLocalMinimap; whole-USA land only on big map.

    mapTarget = MakeDot(map.transform, GoldCol, 15f);
    mapTarget.GetComponent<Image>().sprite = CircleSprite();
    // taxi arrow (heading-up: always points up on the minimap)
    var arrowTx = MakeText(map.transform, "▲",
      new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
      new Vector2(34, 34), TextAnchor.MiddleCenter, 26,
      new Color(1f, 0.85f, 0.15f));
    mapDot = arrowTx.rectTransform;
    // tap minimap -> full map pops up (reference)
    var mapBtn = map.AddComponent<Button>();
    map.GetComponent<Image>().raycastTarget = true;
    mapBtn.onClick.AddListener(() => ToggleMap());
    var street = Plate(hudRoot.transform, new Vector2(1, 1), new Vector2(1, 1),
                       new Vector2(-12, -246), new Vector2(240, 40));
    streetText = MakeText(street.transform, "New York, NY",
                   new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                   new Vector2(188, 28), TextAnchor.MiddleCenter, 16, Color.white);
    // local street lines inside the circular minimap (real segs)
    var lm = new GameObject("LocalStreets");
    lm.transform.SetParent(map.transform, false);
    var lmImg = lm.AddComponent<Image>();
    lmImg.sprite = CircleSprite(); lmImg.raycastTarget = false;
    var lmMask = lm.AddComponent<Mask>();
    lmMask.showMaskGraphic = false; // streets clip to the disc
    var lmRt = lm.GetComponent<RectTransform>();
    lmRt.anchorMin = lmRt.anchorMax = new Vector2(0.5f, 0.5f);
    lmRt.sizeDelta = new Vector2(222f, 222f);
    localMapRoot = lm.transform;
    var northTx = MakeText(map.transform, "N",
      new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
      new Vector2(0, 92), new Vector2(26, 26),
      TextAnchor.MiddleCenter, 18, Color.white);
    northTx.fontStyle = FontStyle.Bold;
    mapNorth = northTx.rectTransform;
    mapTarget.SetAsLastSibling(); mapDot.SetAsLastSibling();
    mapNorth.SetAsLastSibling();
    // green overhead direction sign (real street + distance)
    // TWO green signs top-center like the Drive Forever video:
    // left = street behind/left, right = street ahead/right
    for (int si = 0; si < 2; si++) {
      var dirSign = MakePanel(hudRoot.transform, new Vector2(0.5f, 1),
        new Vector2(0.5f, 1),
        new Vector2(si == 0 ? -178 : 178, -14), new Vector2(340, 76),
        new Color(0.03f, 0.42f, 0.22f, 0.96f));
      var dirOl = dirSign.AddComponent<Outline>();
      dirOl.effectColor = new Color(1f, 1f, 1f, 0.9f);
      dirOl.effectDistance = new Vector2(2f, -2f);
      var dt = MakeText(dirSign.transform, "—",
        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
        new Vector2(328, 58), TextAnchor.MiddleCenter, 25, Color.white);
      dt.resizeTextForBestFit = true;
      dt.resizeTextMinSize = 15; dt.resizeTextMaxSize = 25;
      if (si == 0) dirSignText2 = dt; else dirSignText = dt;
      dirSign.SetActive(false); // next27 Sites: dest plate, no DF signs
    }
    // cash top-right like the video (plate keeps the full HUD)
    cashTopText = MakeText(hudRoot.transform, "$" + cash,
      new Vector2(1, 1), new Vector2(1, 1), new Vector2(-330, -120),
      new Vector2(200, 52), TextAnchor.MiddleRight, 44, Color.white);
    cashTopText.gameObject.SetActive(false); // next27 Sites cash in plate
    // left icon column: menu / camera / reset (video)
    string[] icons = { "☰", "📷", "⟲" };
    for (int i = 0; i < 3; i++) {
      int idx = i;
      var iconBtn = MakeClickButton(hudRoot.transform, icons[i], new Vector2(0, 1),
        new Vector2(0, 1), new Vector2(16, -150 - i * 92),
        new Vector2(64, 64), 30, new Color(0f, 0f, 0f, 0.25f),
        () => { if (idx == 0) morePanel.SetActive(!morePanel.activeSelf);
                else if (idx == 1) HudButton(5);
                else MoreButton(2); });
      iconBtn.SetActive(false); // next27 Sites buttons instead
    }
    // round speedometer dial, bottom-right above the pedals
    var dialRing = Circle(hudRoot.transform, new Vector2(1, 0), new Vector2(1, 0),
           new Vector2(-18, 246), 154f, new Color(1f,1f,1f,0.9f));
    dialRing.SetActive(false); // next27 Sites speed circle in plate
    var dial = Circle(hudRoot.transform, new Vector2(1, 0),
      new Vector2(1, 0), new Vector2(-21, 249), 148f,
      new Color(0.02f, 0.04f, 0.08f, 0.94f));
    for (int i = 0; i <= 10; i++) {
      float a = Mathf.Lerp(120f, -120f, i / 10f) * Mathf.Deg2Rad;
      var tick = MakeText(dial.transform, "" + (i * 10),
        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
        new Vector2(-Mathf.Sin(a) * 56f, Mathf.Cos(a) * 56f),
        new Vector2(34, 20), TextAnchor.MiddleCenter, 13,
        new Color(0.95f, 0.45f, 0.75f, 1f));
      tick.raycastTarget = false;
    }
    var needle = MakePanel(dial.transform, new Vector2(0.5f, 0.5f),
      new Vector2(0.5f, 0f), Vector2.zero, new Vector2(5, 58),
      new Color(0.95f, 0.30f, 0.65f, 1f));
    dialNeedle = needle.GetComponent<RectTransform>();
    dialNeedle.localRotation = Quaternion.Euler(0f, 0f, 120f);
    dial.SetActive(false); // next27 Sites speed circle in plate
    dialText = MakeText(dial.transform, "0 MPH",
      new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
      new Vector2(0, -34), new Vector2(110, 28),
      TextAnchor.MiddleCenter, 21, Color.white);
    // hud buttons (Sites #hud-buttons): LOG GARAGE PHOTO RADIO / MAP CAM SOUND | |
    string[] hb = { "LOG", "GARAGE", "PHOTO", "RADIO", "MAP", "CAM", "SOUND ON", "| |" };
    for (int i = 0; i < hb.Length; i++) {
      int idx = i;
      var b = MakeClickButton(hudRoot.transform, hb[i], new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-12 - (3 - (i % 4)) * 118, -296 - (i / 4) * 62),
                    new Vector2(112, 56), 17, PlateCol, () => HudButton(idx)); // next27 below minimap
      if (i == 6) soundHudText = b.GetComponentInChildren<Text>();
    }
    // ★ MORE+ gold button under the hud buttons (Sites pack bar)
    // Sites pack4-bar: ★ MORE+ LEFT edge at top calc(44% - 52px)
    MakeClickButtonC(hudRoot.transform, "★ MORE+", new Vector2(0, 0.56f), new Vector2(0, 0.5f),
                    new Vector2(12, 78), new Vector2(128, 57), 17, PlateCol, GoldText,
                    () => morePanel.SetActive(!morePanel.activeSelf));
    // Sites pack3-bar: SEASON/STYLE/TOUR/CARGO left column top 44%
    string[] pack3 = { "SEASON", "STYLE", "TOUR", "CARGO" };
    for (int i = 0; i < pack3.Length; i++) {
      int idx = i;
      MakeClickButton(hudRoot.transform, pack3[i], new Vector2(0, 0.56f), new Vector2(0, 0.5f),
                    new Vector2(12, 12 - i * 66), new Vector2(128, 57), 16, PlateCol,
                    () => { if (idx == 0) CycleSeason();
                            else if (idx == 1) CyclePaint();
                            else if (idx == 2) NextTourStop();
                            else StartCargo(); });
    }

    // next27 Sites: LOG/GARAGE/PHOTO/RADIO/MAP/CAM/SOUND/pause + MORE+ visible
    // big white city name top-left (video), no plate
    var cityBig = MakeText(hudRoot.transform, "New York City",
      new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -18),
      new Vector2(520, 64), TextAnchor.UpperLeft, 54, Color.white);
    cityBig.fontStyle = FontStyle.BoldAndItalic;
    var cityOl = cityBig.gameObject.AddComponent<Outline>();
    cityOl.effectColor = new Color(0f, 0f, 0f, 0.45f);
    cityOl.effectDistance = new Vector2(2f, -2f);
    cityBigText = cityBig;
    cityBig.gameObject.SetActive(false); // next27 Sites city in plate
    // --- MORE+ panel (Sites .panel-card) ---
    // next29: MORE+ = entire Sites systems menu, centered panel
    morePanel = Plate(hudRoot.transform, new Vector2(0.5f, 0.5f),
                      new Vector2(0.5f, 0.5f), Vector2.zero,
                      new Vector2(620, 660));
    MakeText(morePanel.transform, "ROAD TRIP MORE+", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -10), new Vector2(560, 34), TextAnchor.MiddleCenter, 27, GoldText);
    string[] mb = { "🚶 WALK", "📦 CARGO", "🗽 TOUR", "🛣 ROUTE 66",
      "✈ PORTALS", "🌦 RADAR", "🌸 SEASON", "🚗 VEHICLE",
      "🎨 PAINT", "✨ UNDERGLOW", "🏢 EMPIRE", "📅 DAILY",
      "🛣 EZPASS", "📷 CAMERA", "🌗 DAY/NIGHT", "⟲ RESET",
      "💾 SAVE CODE", "🎓 TUTORIAL", "🔊 SOUND", "✕ CLOSE" };
    for (int i = 0; i < mb.Length; i++) {
      int idx = i;
      var b = MakeClickButton(morePanel.transform, mb[i],
                    new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(i % 2 == 0 ? -152 : 152,
                                -56 - (i / 2) * 58),
                    new Vector2(292, 50), 20,
                    new Color(1f, 1f, 1f, 0.08f),
                    () => MoreButton(idx));
      if (i == 18) soundBtnText = b.GetComponentInChildren<Text>();
    }
    morePanel.SetActive(false);

    // --- trip log panel (Sites #log-panel) ---
    logPanel = Plate(hudRoot.transform, new Vector2(0, 1), new Vector2(0, 1),
                     new Vector2(262, -12), new Vector2(330, 380)); // next27 beside Sites plate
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
             "Buy new rides with fare earnings. Each one drives differently.\nNYC Yellow Cab $0 • Police Cruiser $400 • Stretch Limo $650\nRV Camper $550 • Sports Car $900 • Monster Truck $1200",
             new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -80),
             new Vector2(520, 190), TextAnchor.MiddleCenter, 22,
             new Color(0.725f, 0.796f, 0.867f, 1f));
    garageText = MakeText(garagePanel.transform, "",
             new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -120),
             new Vector2(520, 60), TextAnchor.MiddleCenter, 21, Color.white);
    MakeClickButton(garagePanel.transform, "⚙ ENGINE $300",
      new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-170, 150),
      new Vector2(210, 58), 20, new Color(1f,1f,1f,0.14f),
      () => BuyUpgrade(0));
    MakeClickButton(garagePanel.transform, "🛞 TIRES $250",
      new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(60, 150),
      new Vector2(210, 58), 20, new Color(1f,1f,1f,0.14f),
      () => BuyUpgrade(1));
    MakeClickButton(garagePanel.transform, "🔥 TURBO $400",
      new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-55, 82),
      new Vector2(230, 58), 20, new Color(1f,1f,1f,0.14f),
      () => BuyUpgrade(2));
    MakeClickButton(garagePanel.transform, "CLOSE", new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2(0, 20), new Vector2(200, 52), 20,
                    new Color(1f, 1f, 1f, 0.12f), () => garagePanel.SetActive(false));
    garagePanel.SetActive(false);

    // --- full map overlay (Sites #map-overlay) ---
    mapOverlay = MakePanel(hudRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                           Vector2.zero, new Vector2(1280, 720),
                           new Color(0.055f, 0.165f, 0.278f, 1f)); // Sites #bigmap #0e2a47
    var big = Plate(mapOverlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0, 36), new Vector2(980, 520));
    bigMapPlate = big;
    DrawMapLand(big.transform, 460f, 225f);
    MakeText(big.transform, "SCALED AMERICA",
             new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12),
             new Vector2(700, 32), TextAnchor.MiddleCenter, 24, GoldText);
    foreach (var c in CityData.Cities) {
      var d = MakeDot(big.transform, new Color(0.62f, 0.72f, 0.82f, 0.9f), 7f);
      d.anchoredPosition = MapXY(CityData.Proj(c.lat, c.lon), 460f, 225f);
    }
    bigMapTarget = MakeDot(big.transform, GoldCol, 17f);
    bigMapDot = MakeDot(big.transform, Color.white, 15f);
    MakeText(mapOverlay.transform,
             "Gold dot = your destination • White arrow = you • Numbers = real interstates",
             new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-400, 38),
             new Vector2(400, 30), TextAnchor.MiddleCenter, 18,
             new Color(0.725f, 0.796f, 0.867f, 1f));
    MakeClickButton(mapOverlay.transform, "CLOSE MAP", new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-24, -18), new Vector2(250, 64), 24,
                    new Color(0f, 0f, 0f, 0.45f), () => mapOverlay.SetActive(false));
    // Drive Forever-style map controls: search, zoom, recentre
    var searchGo = new GameObject("MapSearch");
    searchGo.transform.SetParent(mapOverlay.transform, false);
    var searchImg = searchGo.AddComponent<Image>();
    searchImg.color = new Color(0.05f, 0.03f, 0.10f, 0.96f);
    var searchRt = searchGo.GetComponent<RectTransform>();
    searchRt.anchorMin = searchRt.anchorMax = new Vector2(0.5f, 1f);
    searchRt.pivot = new Vector2(0.5f, 1f);
    searchRt.anchoredPosition = new Vector2(-170, -18);
    searchRt.sizeDelta = new Vector2(520, 56); searchGo.SetActive(false); // Sites map: no search
    mapSearch = searchGo.AddComponent<UnityEngine.UI.InputField>();
    var searchText = MakeText(searchGo.transform, "",
      new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0),
      new Vector2(488, 44), TextAnchor.MiddleLeft, 24,
      Color.white);
    var searchPh = MakeText(searchGo.transform, "Search city…",
      new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0),
      new Vector2(488, 44), TextAnchor.MiddleLeft, 24,
      new Color(0.45f, 0.48f, 0.52f));
    mapSearch.textComponent = searchText;
    mapSearch.placeholder = searchPh;
    MakeClickButton(mapOverlay.transform, "GO", new Vector2(0.5f, 1),
      new Vector2(0.5f, 1), new Vector2(160, -18), new Vector2(110, 56),
      24, new Color(0.03f, 0.38f, 0.20f, 0.95f), SearchMapCity);
    MakeClickButton(mapOverlay.transform, "+", new Vector2(1, 0.5f),
      new Vector2(1, 0.5f), new Vector2(-24, 60), new Vector2(72, 72),
      36, PlateCol, () => SetMapZoom(mapZoom * 1.45f));
    MakeClickButton(mapOverlay.transform, "−", new Vector2(1, 0.5f),
      new Vector2(1, 0.5f), new Vector2(-24, -30), new Vector2(72, 72),
      36, PlateCol, () => SetMapZoom(mapZoom / 1.45f));
    MakeClickButton(mapOverlay.transform, "RECENTRE",
      new Vector2(0.5f, 0), new Vector2(0.5f, 0),
      new Vector2(40, 22), new Vector2(280, 64), 22,
      new Color(1f, 1f, 1f, 0.12f), () => RecentreMap());
    // Sites full map: legend + CLOSE MAP only (no search/zoom UI)
    foreach (Transform ch in mapOverlay.transform)
      if (ch.name.StartsWith("Btn:GO") || ch.name.StartsWith("Btn:+") ||
          ch.name.StartsWith("Btn:−") || ch.name.StartsWith("Btn:RECENTRE"))
        ch.gameObject.SetActive(false);
    mapSearchDot = MakeDot(big.transform, new Color(0.92f,0.18f,0.14f), 19f);
    mapSearchDot.gameObject.SetActive(false);
    mapOverlay.SetActive(false);

    // --- fare offer card (Sites #offer, bottom center) ---
    offerPanel = Plate(hudRoot.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                       new Vector2(0, 158), new Vector2(560, 168));
    offerKindText = MakeText(offerPanel.transform, "NEW FARE", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(18, -12), new Vector2(300, 22), TextAnchor.UpperLeft, 16, GoldText);
    offerRoute = MakeText(offerPanel.transform, "—", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(18, -38), new Vector2(524, 34), TextAnchor.UpperLeft, 25, Color.white);
    offerMeta = MakeText(offerPanel.transform, "—", new Vector2(0, 1), new Vector2(0, 1),
             new Vector2(18, -76), new Vector2(524, 28), TextAnchor.UpperLeft, 19,
             new Color(0.725f, 0.796f, 0.867f, 1f));
    MakeClickButtonC(offerPanel.transform, "ACCEPT FARE", new Vector2(0, 0), new Vector2(0, 0),
                    new Vector2(18, 14), new Vector2(356, 62), 24, GoldCol, InkText, AcceptFare);
    MakeClickButton(offerPanel.transform, "SKIP", new Vector2(1, 0), new Vector2(1, 0),
                    new Vector2(-18, 14), new Vector2(156, 62), 24,
                    new Color(1f, 1f, 1f, 0.12f), SkipFare);
    offerPanel.SetActive(false);

    // photo flash (Sites #photo-flash)
    photoFlash = MakePanel(hudRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                           Vector2.zero, new Vector2(1280, 720), new Color(1f, 1f, 1f, 0f));
    photoFlash.SetActive(false);

    // --- touch controls (Sites #touch-ui): steer left, pedals right ---
    // Sites .tbtn navy; gas green tint, brake red tint
    var steerCol = new Color(0.031f, 0.071f, 0.133f, 0.66f);
    var pedalCol = new Color(0.031f, 0.071f, 0.133f, 0.66f);
    var gasCol = new Color(0.078f, 0.275f, 0.118f, 0.60f);
    var brakeCol = new Color(0.314f, 0.086f, 0.071f, 0.60f);
    MakeHoldButton(hudRoot.transform, "<", false, new Vector2(14, 14),
                   new Vector2(172, 172), steerCol, v => taxi.leftHeld = v);
    MakeHoldButton(hudRoot.transform, ">", false, new Vector2(198, 14),
                   new Vector2(172, 172), steerCol, v => taxi.rightHeld = v);
    MakeHoldButton(hudRoot.transform, "DRIFT", true, new Vector2(-552, 14),
                   new Vector2(142, 142), pedalCol, v => taxi.driftHeld = v);
    MakeHoldButton(hudRoot.transform, "TURBO", true, new Vector2(-396, 14),
                   new Vector2(142, 142), pedalCol,
                   v => taxi.turboHeld = v);
    MakeHoldButton(hudRoot.transform, "BRAKE", true, new Vector2(-240, 14),
                   new Vector2(150, 176), brakeCol,
                   v => taxi.brakeHeld = v);
    MakeHoldButton(hudRoot.transform, "GAS", true, new Vector2(-14, 14),
                   new Vector2(176, 216), gasCol,
                   v => taxi.gasHeld = v);
    hudRoot.SetActive(false);

    // ============ start screen (Sites #start-overlay) ============
    startRoot = new GameObject("StartRoot");
    startRoot.transform.SetParent(root, false);
    var sRt = startRoot.AddComponent<RectTransform>();
    sRt.anchorMin = Vector2.zero; sRt.anchorMax = Vector2.one;
    sRt.sizeDelta = Vector2.zero; sRt.anchoredPosition = Vector2.zero;
    // Sites #start-overlay exact: opaque #050c18, kicker, title,
    // tagline, 4 howto boxes, ONE gold START DRIVING button, credit.
    MakePanel(startRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
              Vector2.zero, new Vector2(2560, 1440), new Color(0.020f, 0.047f, 0.094f, 1f));
    MakeText(startRoot.transform, "M A X ' S", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -36), new Vector2(600, 26), TextAnchor.MiddleCenter, 19, GoldText);
    MakeText(startRoot.transform, "SCALED AMERICA", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -66), new Vector2(1100, 76), TextAnchor.MiddleCenter, 72, Color.white);
    MakeText(startRoot.transform, "ROAD TRIP", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
             new Vector2(0, -142), new Vector2(1100, 76), TextAnchor.MiddleCenter, 72, GoldCol);
    MakeText(startRoot.transform,
             "One modeled NYC yellow cab. All of America — 100+ real cities and towns, Route 66, national parks, real interstates. Pick up fares, collect states, and drive coast to coast.",
             new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -232),
             new Vector2(980, 64), TextAnchor.MiddleCenter, 24,
             new Color(0.812f, 0.878f, 0.937f, 1f));
    MakeText(startRoot.transform,
             "ONE SCALE: the cab, lanes, trees, signs, buildings and landmarks are ALL true-size next to each other — only the distances between cities are compressed so the drive fits in minutes. Bigger Unity map: 1 minute = 1 game hour.",
             new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -300),
             new Vector2(980, 52), TextAnchor.MiddleCenter, 19,
             new Color(0.624f, 0.706f, 0.784f, 1f));
    string[,] how = {
      { "DRIVE", "WASD / arrows or touch pedals. Space = drift, Shift = turbo boost." },
      { "EARN & UPGRADE", "Fares pay for garage cars — cruiser, limo, sports car, RV, monster truck." },
      { "SURVIVE THE TRIP", "Fuel, crash damage, weather and flat tires. Gas stations fix everything." },
      { "COLLECT AMERICA", "Welcome signs + a checklist for every state, postcards at landmarks, career ranks to Coast-to-Coast Legend." } };
    for (int i = 0; i < 4; i++) {
      var box = Plate(startRoot.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                      new Vector2(-438 + i * 292, -372), new Vector2(276, 118));
      MakeText(box.transform, how[i, 0], new Vector2(0, 1), new Vector2(0, 1),
               new Vector2(14, -8), new Vector2(250, 24), TextAnchor.UpperLeft, 17, Color.white);
      MakeText(box.transform, how[i, 1], new Vector2(0, 1), new Vector2(0, 1),
               new Vector2(14, -36), new Vector2(250, 78), TextAnchor.UpperLeft, 16,
               new Color(0.725f, 0.796f, 0.867f, 1f));
    }
    MakeClickButtonC(startRoot.transform, "START DRIVING",
                    new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 120),
                    new Vector2(420, 84), 30, GoldCol, InkText,
                    () => StartDrivingMode(0));
    MakeText(startRoot.transform,
             "A modeled-cab road trip by Max Tempelman • @max_111403 • Start: New York City",
             new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 72),
             new Vector2(1100, 30), TextAnchor.MiddleCenter, 18,
             new Color(0.561f, 0.651f, 0.741f, 1f));
    MakeText(startRoot.transform,
             "Real streets, cities + interstates © OpenStreetMap contributors (ODbL) • Elevation: Terrarium DEM • Models/sounds CC0",
             new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40),
             new Vector2(1100, 28), TextAnchor.MiddleCenter, 16,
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
    else if (idx == 1) { garagePanel.SetActive(!garagePanel.activeSelf); ApplyUpgrades(); }
    else if (idx == 2) Photo();
    else if (idx == 3) CycleRadio();
    else if (idx == 4) ToggleMap();
    else if (idx == 5) chase.ToggleMode();
    else if (idx == 6) ToggleMute();
    else if (idx == 7) TogglePause();
  }

  void MoreButton(int idx) {
    // next29 Sites systems menu
    if (idx == 0) ToggleWalk();
    else if (idx == 1) StartCargo();
    else if (idx == 2) NextTourStop();
    else if (idx == 3) NextR66();
    else if (idx == 4) NextPortal();
    else if (idx == 5) WeatherRadar();
    else if (idx == 6) CycleSeason();
    else if (idx == 7) CycleVehicle();
    else if (idx == 8) CyclePaint();
    else if (idx == 9) ToggleUnderglow();
    else if (idx == 10) EmpireUpgrade();
    else if (idx == 11) DailyChallenge();
    else if (idx == 12) {
      ezPass = !ezPass; SaveSites();
      ShowToast(ezPass ? "🛣 EZPASS ON" : "🛣 EZPASS OFF");
    }
    else if (idx == 13) chase.ToggleMode();
    else if (idx == 14) ToggleDayNight();
    else if (idx == 15) ResetTaxi();
    else if (idx == 16) SaveCode();
    else if (idx == 17) Tutorial();
    else if (idx == 18) ToggleMute();
    else if (idx == 19) morePanel.SetActive(false);
    if (idx != 19 && idx != 0) morePanel.SetActive(false);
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
    SitesPhoto(); // next29 postcard album + photo rally
    ShowToast("📸 POSTCARD SNAPPED!",
              postcards.Count + " in your album");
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
      "\n\nCAREER — " + CareerRank() + SitesLogExtra() +
      "\n\nFuel  " + Mathf.RoundToInt(fuel) + "%" +
      "\nDamage  " + Mathf.RoundToInt(damage) + "%" +
      "\nClock  " + ClockText() +
      "\n\nStop in any city to refuel\nand repair for free.";
  }

  void RestartTrip() {
    if (paused) TogglePause();
    Vector3 pos; float yaw;
    CitySpawn(0, out pos, out yaw);
    taxi.ResetTo(pos, yaw);
    chase.SnapBehind();
    fuel = 100f; damage = 0f; boost = 100f;
    NewFare(); UpdateBeacon();
    ShowToast("Back in New York City!");
  }

  void ApplyUpgrades() {
    if (!taxi) return;
    taxi.accelMul = 1f + engineLvl * 0.18f;
    taxi.gripMul = 1f + gripLvl * 0.15f;
    taxi.turboMph = 98f + turboLvl * 7f;
    taxi.cruiseMph = 72f + engineLvl * 3f;
    if (garageText) garageText.text =
      VehNames[vehicleIdx] + "  •  Engine Lv" + engineLvl + "  •  Tires Lv" + gripLvl +
      "  •  Turbo Lv" + turboLvl + "\nCash $" + cash;
  }
  void BuyUpgrade(int kind) {
    int cost = kind == 0 ? 300 : kind == 1 ? 250 : 400;
    int lvl = kind == 0 ? engineLvl : kind == 1 ? gripLvl : turboLvl;
    if (lvl >= 5) { ShowToast("Max level!"); return; }
    if (cash < cost) { ShowToast("Need $" + cost, "finish fares first"); return; }
    cash -= cost;
    if (kind == 0) engineLvl++; else if (kind == 1) gripLvl++;
    else turboLvl++;
    PlayerPrefs.SetInt("sart_cash", cash);
    PlayerPrefs.SetInt("sart_engine", engineLvl);
    PlayerPrefs.SetInt("sart_grip", gripLvl);
    PlayerPrefs.SetInt("sart_turbo", turboLvl);
    PlayerPrefs.Save(); ApplyUpgrades();
    ShowToast("Upgrade installed!");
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

  void StartDriving() { StartDrivingMode(0); }
  void StartDrivingMode(int mode) {
    // spawn in daylight (next15 dark/black spawn regression):
    // a fresh start never begins at night
    float startHour = clockMinutes / 60f;
    if (startHour < 7f || startHour > 17f) clockMinutes = 9f * 60f;
    gameMode = mode;
    ApplyUpgrades();
    InitAudio(); // user gesture: safe to start WebGL audio now
    PlayClick();
    started = true;
    startRoot.SetActive(false);
    hudRoot.SetActive(true);
    taxi.canDrive = true;
    if (mode == 1) { // free roam: no fares, no beacon, just drive
      offerPending = false;
      if (offerPanel) offerPanel.SetActive(false);
      if (beacon) beacon.SetActive(false);
      if (passenger) passenger.SetActive(false);
      ShowToast("Free roam — all of America is yours!",
                "Follow the interstates anywhere");
    } else if (mode == 2) { // coast to coast: NYC -> Los Angeles
      fareFrom = 0;
      fareTo = CityIndex("Los Angeles");
      fareMiles = CityData.MilesBetween(cityGroupPos[fareFrom],
                                        cityGroupPos[fareTo]);
      farePay = Mathf.RoundToInt(25f + fareMiles * 2.2f);
      farePar = fareMiles / 55f * 60f + 20f;
      fareTimer = 0f; hasPassenger = true; offerPending = false;
      if (offerPanel) offerPanel.SetActive(false);
      UpdateBeacon();
      ShowToast("Coast to coast: New York → Los Angeles!",
                Mathf.RoundToInt(fareMiles) + " mi — beat the clock");
    } else {
      if (offerPending && offerPanel) offerPanel.SetActive(true);
      ShowToast("WELCOME TO AMERICA", "Your first fare is waiting — accept it below"); // Sites exact
    }
  }

  void ClearHeld() {
    if (!taxi) return;
    taxi.gasHeld = taxi.brakeHeld = taxi.leftHeld = taxi.rightHeld =
      taxi.turboHeld = taxi.driftHeld = false;
  }
  void OnApplicationFocus(bool focus) { if (!focus) ClearHeld(); }
  void TogglePause() {
    ClearHeld();
    if (!started) return;
    paused = !paused;
    Time.timeScale = paused ? 0f : 1f;
    if (engineSrc) { if (paused) engineSrc.Pause(); else engineSrc.UnPause(); }
    if (pauseStats) pauseStats.text = "Cash $" + cash + " • " + trips +
      " fares • " + CareerRank(); // Sites pause-stats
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
    if (DistToRoads(p) < 18.5f) return true;      // divided highway
    if (DistToConnectors(p) < 13.5f) return true; // connector avenue
    int near = NearestCity(p);
    var c = CityData.Cities[near];
    float dCity = Vector3.Distance(p, cityPos[c.n]);
    if (RealCities.ByCity.ContainsKey(c.n)) {
      if (dCity < cityRadius[c.n] + 90f &&
          RealStreetClearance(c.n, p) < 4.5f) return true;
      return false;
    }
    Vector3 d = p - cityPos[c.n]; d.y = 0f;
    if (Mathf.Abs(d.x) > 432f || Mathf.Abs(d.z) > 432f) return false;
    // next23: whole pad counted as road, so grass blocks drove
    // like asphalt (Max screenshot). Only street bands are road.
    float[] offs = { -300f,-180f,-60f,0f,60f,180f,300f };
    foreach (float o in offs)
      if (Mathf.Abs(d.x - o) < 15f || Mathf.Abs(d.z - o) < 15f)
        return true;
    return false;
  }

  void ResetTaxi() {
    int near = NearestCity(taxi.transform.position);
    Vector3 pos; float yaw;
    CitySpawn(near, out pos, out yaw);
    taxi.ResetTo(pos, yaw);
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
    if (gameMode == 1) { offerPending = false; return; }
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
    farePay = Mathf.RoundToInt((14f + fareMiles * 0.16f) * (gameMode == 3 ? 1.5f : 1f) * (RushHour() ? 1.5f : 1f)); // Sites fare=14+miles*0.16
    // par time at a 55 MPH average, in real seconds (55 game-miles
    // per game-hour = 55 miles per real minute)
    farePar = fareMiles / 55f * 60f + 20f;
    fareTimer = 0f;
    hasPassenger = false;
    offerPending = true;
    if (offerRoute) {
      offerRoute.text = CityData.Cities[fareFrom].n + ", " + CityData.Cities[fareFrom].s +
        "  →  " + CityData.Cities[fareTo].n + ", " + CityData.Cities[fareTo].s;
      string[] paxNames = { "Maria G.","Jake P.","Priya S.","Tom W.","Aisha K.","Diego R.","Emily C.","Marcus B.","Sofia L.","Kenji T.","Grace H.","Omar F.","Lily Z.","Noah D.","Ruby M.","Sam O.","Ines V.","Cole B.","Nina A.","Hugo P." }; // Sites NAMES
      if (offerKindText) offerKindText.text = "NEW FARE — " +
        paxNames[Random.Range(0, paxNames.Length)].ToUpper();
      offerMeta.text = "Fare $" + farePay + " + tip for a fast run • " +
        Mathf.RoundToInt(fareMiles) + " real miles • passenger waits in " +
        CityData.Cities[fareFrom].n; // Sites offer-meta exact
    }
    if (started && offerPanel) offerPanel.SetActive(true);
  }

  Vector3 BeaconPoint(int cityIdx) {
    var c = CityData.Cities[cityIdx];
    RealCities.Info info;
    if (RealCities.ByCity.TryGetValue(c.n, out info))
      return cityPos[c.n] + new Vector3(info.beacon.x, 0.34f, info.beacon.y);
    return cityPos[c.n] + new Vector3(60f, 0.34f, -4.2f);
  }

  void UpdateBeacon() {
    if (beacon) beacon.SetActive(true); // visible while offer is up too
    if (passenger) passenger.SetActive(true);
    int target = hasPassenger ? fareTo : fareFrom;
    beaconPos = BeaconPoint(target);
    beacon.transform.position = beaconPos;
    var c = hasPassenger ? new Color(1f, 0.78f, 0.25f)
                         : new Color(0.55f, 0.88f, 0.62f);
    if (beaconRenderer) beaconRenderer.sharedMaterial = Mat(c, true);
    foreach (var r in beacon.GetComponentsInChildren<Renderer>())
      r.sharedMaterial = Mat(c, true); // next18: .material cloned/leaked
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

  // BFS over the 69-road interstate graph: next city toward target
  int NextHop(int from, int target) {
    if (from == target) return target;
    var prev = new Dictionary<int, int>();
    var queue = new Queue<int>();
    prev[from] = from; queue.Enqueue(from);
    while (queue.Count > 0) {
      int cur = queue.Dequeue();
      if (cur == target) break;
      for (int i = 0; i < roadFrom.Count; i++) {
        int nxt = roadFrom[i] == cur ? roadTo[i]
                : roadTo[i] == cur ? roadFrom[i] : -1;
        if (nxt >= 0 && !prev.ContainsKey(nxt)) {
          prev[nxt] = cur; queue.Enqueue(nxt);
        }
      }
    }
    if (!prev.ContainsKey(target)) return target;
    int hop = target;
    while (prev[hop] != from) hop = prev[hop];
    return hop;
  }

  // Scale the fixed 1280x720 map overlay to fit the actual canvas
  // in portrait AND landscape (RECENTRE was clipped on phones).
  void FitMapOverlay() {
    if (!mapOverlay || !hudRoot) return;
    var rt = mapOverlay.GetComponent<RectTransform>();
    var canvasRt = hudRoot.GetComponent<RectTransform>();
    if (!rt || !canvasRt) return;
    float cw = canvasRt.rect.width, ch = canvasRt.rect.height;
    if (cw < 10f || ch < 10f) return;
    float sc = Mathf.Min(1f, Mathf.Min(cw / 1340f, ch / 780f));
    rt.localScale = new Vector3(sc, sc, 1f);
  }
  void ToggleMap() {
    if (!mapOverlay) return;
    mapOverlay.SetActive(!mapOverlay.activeSelf);
    if (mapOverlay.activeSelf) {
      FitMapOverlay();
      mapFocus = MapXY(taxi ? taxi.transform.position
                             : Vector3.zero, 460f, 225f);
      ApplyMapTransform();
    }
  }
  void Update() {
    if (!taxi) return;
    if (mapOverlay && mapOverlay.activeSelf) {
      FitMapOverlay(); UpdateMapGestures();
    }
    // HUD/start visibility safety: exactly one must always show
    if (!started && startRoot && !startRoot.activeSelf)
      startRoot.SetActive(true);
    if (started && hudRoot && !hudRoot.activeSelf)
      hudRoot.SetActive(true);
    if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)) TogglePause();
    if (started && Input.GetKeyDown(KeyCode.R)) ResetTaxi();
    if (started && Input.GetKeyDown(KeyCode.C)) chase.ToggleMode();
    if (started && Input.GetKeyDown(KeyCode.M) && mapOverlay)
      ToggleMap();
    if (started && Input.GetKeyDown(KeyCode.L) && logPanel) {
      logPanel.SetActive(!logPanel.activeSelf); RefreshLog();
    }
    if (started && Input.GetKeyDown(KeyCode.G) && garagePanel)
      garagePanel.SetActive(!garagePanel.activeSelf);
    if (started && Input.GetKeyDown(KeyCode.F)) Photo();
    if (started && Input.GetKeyDown(KeyCode.N)) CycleRadio();
    if (started && Input.GetKeyDown(KeyCode.H)) PlaySfx(hornClip, 0.9f);
    if (!started && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
      StartDriving();
    if (gameCam) {
      Vector3 cp = gameCam.transform.position;
      for (int i = 0; i < billboardTexts.Count; i++) {
        var bt = billboardTexts[i]; if (!bt) continue;
        Vector3 d = cp - bt.position; d.y = 0f;
        // next23 floating I-95 labels: show only close (170u)
        // AND roughly facing the sign board, so text never
        // floats beside/behind its board at an angle
        Vector3 boardFwd = bt.parent ? bt.parent.forward : Vector3.forward;
        boardFwd.y = 0f;
        bool facing = boardFwd.sqrMagnitude < 0.01f ||
          Mathf.Abs(Vector3.Dot(boardFwd.normalized,
                                d.normalized)) > 0.55f;
        bool near = d.sqrMagnitude < 14400f && facing && // next24 floating signs: 120u max
          bt.parent && bt.parent.gameObject.activeInHierarchy;
        if (bt.gameObject.activeSelf != near)
          bt.gameObject.SetActive(near);
        if (!near) continue;
        bt.rotation = Quaternion.LookRotation(-d.normalized); // TextMesh readable face toward camera
      }
    }
    if (paused) return;

    // game clock: 1 game minute per real second (1 real minute =
    // 1 game hour), full day = 24 real minutes. Runs after START.
    if (started) clockMinutes = (clockMinutes + Time.deltaTime) % 1440f;
    float hour = clockMinutes / 60f;
    float sunA = (hour - 6f) * 15f; // 6 AM horizon, noon overhead, 6 PM set
    sun.transform.rotation = Quaternion.Euler(sunA, -30f, 0f);
    float daylight = Mathf.Clamp01(Mathf.Sin((hour - 6f) / 12f * Mathf.PI) * 1.6f + 0.22f);
    daylight = Mathf.Max(daylight, 0.62f); // next17: never black void
    if (windowMat) windowMat.color = Color.Lerp(
      new Color(1f, 0.78f, 0.35f), new Color(0.16f, 0.30f, 0.48f), daylight);
    sun.intensity = 0.85f + daylight * 0.95f;
    RenderSettings.ambientSkyColor = Color.Lerp(
      new Color(0.38f, 0.46f, 0.66f), new Color(0.58f, 0.70f, 0.92f), daylight);
    RenderSettings.ambientIntensity = 1.12f;
    RenderSettings.ambientEquatorColor = Color.Lerp(
      new Color(0.14f, 0.16f, 0.26f), new Color(0.46f, 0.50f, 0.42f), daylight);
    RenderSettings.ambientGroundColor = Color.Lerp(
      new Color(0.10f, 0.10f, 0.14f), new Color(0.30f, 0.28f, 0.20f), daylight);
    // Sites exact sky: day #8fc3e8 night #0a1226 dusk #e8935c,
    // fog day #9cc4e2 (updateSky lerp)
    var sky = Color.Lerp(new Color(0.039f, 0.071f, 0.149f),
                         new Color(0.561f, 0.765f, 0.910f), daylight);
    if (gameCam) gameCam.backgroundColor = sky;
    RenderSettings.fogColor = Color.Lerp(
      new Color(0.039f, 0.071f, 0.149f),
      new Color(0.612f, 0.769f, 0.886f), daylight);
    if (taxi.headlight) taxi.headlight.intensity = daylight < 0.45f ? 2.4f : 0f;

    // distance-cull city/highway/prop detail for WebGL perf; fog
    // (950-6400) hides the pop-in edge
    cullT -= Time.deltaTime;
    if (cullT <= 0f) {
      cullT = 0.6f;
      Vector3 tp = taxi.transform.position;
      for (int i = 0; i < cityGroups.Count; i++) {
        float cullR = cityRadius[CityData.Cities[i].n] + 3300f;
        bool show = (tp - cityGroupPos[i]).sqrMagnitude <
          Mathf.Max(cullR, 1500f) * Mathf.Max(cullR, 1500f);
        if (cityGroups[i].activeSelf != show) cityGroups[i].SetActive(show);
      }
      for (int i = 0; i < cullGroups.Count; i++) {
        // next27 CONTINUITY: highways/avenues stay visible far
        bool roadChunk = cullGroups[i] &&
          (cullGroups[i].name.Contains("Highway") ||
           cullGroups[i].name.Contains("Avenue")); // next28
        float cr = roadChunk ? 1000000f // next30 roads never culled (green void)
          : Mathf.Min(cullRadii[i], 4200f); // next18 cull cap
        bool show = (tp - cullCenters[i]).sqrMagnitude < cr * cr;
        if (cullGroups[i] && cullGroups[i].activeSelf != show)
          cullGroups[i].SetActive(show);
      }
      splashCooldown = Mathf.Max(0f, splashCooldown - 0.6f);
      // next28 alive: avenue traffic follows the player; parked
      // cars + peds only render near (draw-call budget)
      foreach (var ac in avenueCars)
        if ((ac.transform.position - tp).sqrMagnitude > 2600f * 2600f)
          PlaceAvenueTraffic(ac);
      foreach (var pc in parkedCars) {
        if (!pc) continue;
        bool showPc = (pc.transform.position - tp).sqrMagnitude <
                      2700f * 2700f;
        if (pc.activeSelf != showPc) pc.SetActive(showPc);
      }
      foreach (var pd in peds) {
        if (!pd) continue;
        bool showPd = (pd.position - tp).sqrMagnitude < 1600f * 1600f;
        if (pd.gameObject.activeSelf != showPd)
          pd.gameObject.SetActive(showPd);
      }
      ProcessPendingProps(tp, 700); // next28 decks bulk ahead, road never vanishes
      // lazy-build far cities as the player approaches (1 per tick)
      for (int i = pendingCities.Count - 1; i >= 0; i--) {
        int ci = pendingCities[i];
        float buildR = cityRadius[CityData.Cities[ci].n] + 3300f;
        if ((tp - cityGroupPos[ci]).sqrMagnitude < buildR * buildR) {
          pendingCities.RemoveAt(i);
          SafeBuild("BuildCity " + CityData.Cities[ci].n, () =>
            BuildCityContent(CityData.Cities[ci], cityGroupPos[ci],
                             cityGroups[ci].transform));
          cityGroups[ci].SetActive(true);
          break;
        }
      }
      for (int i = pendingCityLife.Count - 1; i >= 0; i--) {
        string cn = pendingCityLife[i];
        if (Vector3.Distance(tp, cityPos[cn]) <
            cityRadius[cn] + 2900f) {
          pendingCityLife.RemoveAt(i);
          SafeBuild("CityLife " + cn, () => BuildCityLife(cn));
          break;
        }
      }
      for (int i = pendingGenericLife.Count - 1; i >= 0; i--) {
        var c = CityData.Cities[pendingGenericLife[i]];
        if (Vector3.Distance(tp, cityPos[c.n]) < 3600f) {
          pendingGenericLife.RemoveAt(i);
          SafeBuild("GenericLife " + c.n, () => BuildGenericLife(c));
          break;
        }
      }
    }
    // alive world: sky/sun follow, clouds drift+wrap, birds circle,
    // turbine rotors spin, traffic respawns around the player
    Vector3 camPos = gameCam ? gameCam.transform.position : taxi.transform.position;
    if (skyDome) skyDome.transform.position = camPos;
    if (sunDisc) {
      float sa = (hour - 6f) / 12f * Mathf.PI;
      sunDisc.transform.position = camPos + new Vector3(
        -Mathf.Cos(sa) * 4300f, Mathf.Sin(sa) * 3300f - 500f, 2600f);
      sunDisc.transform.LookAt(camPos);
      sunDisc.SetActive(daylight > 0.06f);
    }
    foreach (var c in clouds) {
      c.position += Vector3.right * Time.deltaTime * 14f;
      Vector3 rel = c.position - taxi.transform.position;
      if (rel.x > 5600f) c.position -= Vector3.right * 11200f;
      if (rel.x < -5600f) c.position += Vector3.right * 11200f;
      if (rel.z > 5600f) c.position -= Vector3.forward * 11200f;
      if (rel.z < -5600f) c.position += Vector3.forward * 11200f;
    }
    for (int i = 0; i < birds.Count; i++) {
      float t = Time.time * 0.14f + i * 1.7f;
      Vector3 c = birdCenters[i];
      Vector3 pos = c + new Vector3(Mathf.Cos(t) * 260f,
        Mathf.Sin(Time.time * 0.9f + i) * 14f, Mathf.Sin(t) * 260f);
      birds[i].position = pos;
      birds[i].rotation = Quaternion.LookRotation(
        new Vector3(-Mathf.Sin(t), 0f, Mathf.Cos(t)));
    }
    for (int i = 0; i < peds.Count; i++) {
      if ((peds[i].position - taxi.transform.position).sqrMagnitude >
          1100f * 1100f) continue; // next18: far peds cost nothing
      var route = pedRoutes[i];
      float tot = 0f;
      for (int j = 0; j + 1 < route.Count; j++)
        tot += Vector3.Distance(route[j], route[j+1]);
      pedDist[i] += pedDir[i] * 2.1f * Time.deltaTime;
      if (pedDist[i] > tot - 4f) { pedDist[i] = tot - 4f; pedDir[i] = -1f; }
      if (pedDist[i] < 4f) { pedDist[i] = 4f; pedDir[i] = 1f; }
      Vector3 pp = TrafficCar.PointAt(route, pedDist[i]);
      Vector3 pp2 = TrafficCar.PointAt(route,
                    Mathf.Clamp(pedDist[i] + pedDir[i] * 6f, 0f, tot));
      Vector3 dirv = pp2 - pp; dirv.y = 0f;
      if (dirv.sqrMagnitude > 0.01f) {
        dirv.Normalize();
        Vector3 side = new Vector3(dirv.z, 0f, -dirv.x);
        peds[i].position = pp + side * (i < pedSide.Count ? pedSide[i] : 6.0f) + Vector3.up *
          (0.34f + Mathf.Abs(Mathf.Sin(Time.time * 6f + i)) * 0.07f);
        peds[i].rotation = Quaternion.Euler(0f,
          Mathf.Atan2(dirv.x, dirv.z) * Mathf.Rad2Deg, 0f);
      }
    }
    foreach (var r in rotors)
      if (r && r.gameObject.activeInHierarchy)
        r.Rotate(0f, 0f, Time.deltaTime * 55f, Space.Self);
    trafficT -= Time.deltaTime;
    if (trafficT <= 0f) {
      trafficT = 1.4f;
      foreach (var tc in trafficPool) {
        if (tc.NeedsRespawn(taxi.transform.position) ||
            TrafficOffRoad(tc)) PlaceTraffic(tc);
        // far traffic costs draw calls; only render the near field
        bool near = Vector3.Distance(tc.transform.position,
                      taxi.transform.position) < 2700f;
        if (tc.gameObject.activeSelf != near) tc.gameObject.SetActive(near);
      }
    }

    if (!started) return;
    SitesTick(Time.deltaTime); // next29 Sites systems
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
    // Damage scaled by impact speed with a cooldown: lastImpact is
    // units/sec (72 MPH = 40.8), and wedged contact re-reported it
    // every frame -- one traffic hit read 100% (live defect).
    // Now: <8 MPH scrape ~0-1%, 25 MPH ~4%, 50 MPH ~10%, capped
    // 14% per hit, at most one damage event per 1.4s.
    damageCooldown -= Time.deltaTime;
    if (taxi.bumpedFlag) {
      taxi.bumpedFlag = false;
      if (damageCooldown <= 0f) {
        damage = Mathf.Min(100f, damage + 1.5f);
        damageCooldown = 1.4f;
      }
    }
    bumpSfxCooldown -= Time.deltaTime;
    if (taxi.lastImpact > 0.35f) {
      float impactMph = CityData.UpsToMph(taxi.lastImpact);
      float add = Mathf.Clamp((impactMph - 6f) * 0.20f, 0f, 14f);
      if (add > 0.4f && damageCooldown <= 0f) {
        damage = Mathf.Min(100f, damage + add);
        damageCooldown = 1.4f;
        ShowToast("💥 CRASH!", "Damage " +
          Mathf.RoundToInt(damage) + "% — stop in a city to repair");
        if (chase) chase.Shake(Mathf.Clamp01(add / 14f));
        if (bumpSfxCooldown <= 0f) {
          PlayThud(Mathf.Clamp01(add / 16f)); bumpSfxCooldown = 0.35f;
        }
      }
    }
    taxi.lastImpact = 0f;
    int nearCityIdx = NearestCity(taxi.transform.position);
    bool inCity = Vector3.Distance(taxi.transform.position,
                    cityGroupPos[nearCityIdx]) <
                  cityRadius[CityData.Cities[nearCityIdx].n] * 0.9f;
    stoppedT = (inCity && taxi.Mph < 3f) ? stoppedT + Time.deltaTime : 0f;
    if (stoppedT > 4f && (fuel < 100f || damage > 0f)) {
      fuel = Mathf.Min(100f, fuel + 22f * Time.deltaTime);
      damage = Mathf.Max(0f, damage - 5f * Time.deltaTime);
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
      passenger.transform.position = beaconPos + new Vector3(6f, 0f + Mathf.Abs(Mathf.Sin(Time.time * 4f)) * 0.35f, 0f);

    // fare state machine: pickup -> dropoff -> pay (+speed tip) -> next fare
    fareTimer += Time.deltaTime;
    float dist = Vector3.Distance(taxi.transform.position, beaconPos);
    if (gameMode != 1 && !offerPending && dist < 26f && taxi.Mph < (hasPassenger ? 14f : 26f)) {
      if (!hasPassenger) {
        hasPassenger = true;
        fareTimer = 0f;
        PlaySfx(doorClip, 0.8f, 1f); // door close thump
        ShowToast("Passenger in! → " + CityData.Cities[fareTo].n + ", " + CityData.Cities[fareTo].s,
        PassengerLines[Random.Range(0, PassengerLines.Length)]); // next29 personalities
        UpdateBeacon();
      } else {
        int tip = fareTimer < farePar
          ? Mathf.RoundToInt(farePay * 0.5f * (1f - fareTimer / farePar)) : 0;
        cash += farePay + tip;
        trips++;
        PlayerPrefs.SetInt("sart_cash", cash);
        PlayerPrefs.SetInt("sart_trips", trips);
        PlayerPrefs.Save();
        PlaySfx(softClip, 0.9f, 1.25f);
        ShowToast("Delivered! +$" + farePay, tip > 0 ? "+ $" + tip + " speed tip 🎉" : "");
        if (gameMode == 2 && coastStartT > 0f) {
          float elapsed = Time.time - coastStartT;
          if (ghostBest <= 0f || elapsed < ghostBest) {
            ghostBest = elapsed; SaveSites();
            ShowToast("👻 NEW GHOST BEST!",
              Mathf.FloorToInt(elapsed / 60f) + "m " +
              Mathf.FloorToInt(elapsed % 60f) + "s NYC→LA");
          }
          coastStartT = -1f;
        }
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
      hudT = 0.2f; // next18: fewer HUD string rebuilds
      int nearIdx = NearestCity(taxi.transform.position);
      var nearCity = CityData.Cities[nearIdx];
      if (cityText) { cityText.text = nearCity.n.ToUpper(); if (cityBigText) cityBigText.text = nearCity.n; }
      if (cashText) cashText.text = "$" + cash;
      if (speedText) speedText.text = "" + Mathf.RoundToInt(taxi.Mph);
      if (gearText) gearText.text = (taxi.Mph < 1f ? "PARKED" :
        (taxi.SignedMph < 0f ? "REVERSE" : "DRIVING")) + " • " +
        nearCity.n.ToUpper() + ", " + nearCity.s + (taxi.offroad ? "  ⚠ OFFROAD" : "");
      SetBar(fuelFill, fuel / 100f, 244f);
      SetBar(boostFill, boost / 100f, 244f);
      SetBar(dmgFill, damage / 100f, 244f);
      if (wxText) wxText.text = hour <= 6f || hour >= 18f ? "🌙 NIGHT" :
        nearCity.lon < -104f && nearCity.lat < 40f ? "☀ DESERT SUN" :
        nearCity.lon > -82f ? "☀ CLEAR • COAST" : "☀ CLEAR";
      if (clockText) clockText.text = "🕐 " + ClockText() + "  (1 min = 1 hr)";
      string streetName; float streetDist; string streetArrow;
      bool onNamed = NearestNamedStreet(out streetName,
                                        out streetDist,
                                        out streetArrow);
      if (streetText) streetText.text = onNamed && streetDist < 14f
        ? streetName : nearCity.n + ", " + nearCity.s;
      if (cashTopText) cashTopText.text = "$" + cash.ToString("N0");
      if (dirSignText2)
        dirSignText2.text = onNamed
          ? "← " + streetName : "← " + nearCity.n;
      if (dirSignText) {
        if (!string.IsNullOrEmpty(guidanceText) && dist > 420f) {
          dirSignText.text = guidanceText;
        } else if (onNamed) {
          int feet = Mathf.Max(0, Mathf.RoundToInt(
            streetDist * 33.8f / 50f) * 50);
          dirSignText.text = streetName + "  " +
            (feet < 1000 ? feet + " ft" :
             (feet / 5280f).ToString("0.0") + " mi") +
            "  " + streetArrow;
        } else {
          dirSignText.text = nearCity.n + ", " + nearCity.s +
            "  ↑";
        }
      }
      if (dialNeedle)
        dialNeedle.localRotation = Quaternion.Euler(0f, 0f,
          Mathf.Lerp(120f, -120f,
                     Mathf.Clamp01(taxi.Mph / 100f)));
      if (dialText)
        dialText.text = Mathf.RoundToInt(taxi.Mph) + " MPH";
      RefreshLocalMinimap(); // every HUD tick: smooth
      if (hud) hud.text = "🚕 " + trips + " trips • " + CareerRank();
      Vector3 to = beaconPos - taxi.transform.position;
      int target = hasPassenger ? fareTo : fareFrom;
      float milesLeft = dist / CityData.UnitsPerMile;
      if (destKind) destKind.text = gameMode == 1 ? "FREE ROAM" :
        offerPending ? "NEW FARE — ACCEPT BELOW" :
        (hasPassenger ? "DROP OFF" : "PICK UP");
      if (destName) destName.text = gameMode == 1
        ? nearCity.n + ", " + nearCity.s + " · drive anywhere"
        : CityData.Cities[target].n + ", " +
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
        guidanceText = null;
        Vector3 aim = to;
        // next28 GREEN VOID: guidance used to engage only beyond
        // 420u, so after passing the pickup (156u east of spawn)
        // the arrow aimed straight at the beacon across grass
        // while the street ended at the grid edge. Engage from
        // 120u, and for a same-city target aim along the street
        // grid (intersection waypoint), never across blocks.
        if (dist > 120f && NearestCity(taxi.transform.position) == target &&
            !RealCities.ByCity.ContainsKey(CityData.Cities[target].n)) {
          Vector3 cp = cityGroupPos[target];
          Vector3 relT = taxi.transform.position - cp;
          Vector3 relB = beaconPos - cp;
          float[] offs28 = { -300f,-180f,-60f,0f,60f,180f,300f };
          float snapX = 0f, snapZ = 0f, bd28 = 1e18f;
          foreach (float o in offs28) {
            if (Mathf.Abs(relB.x - o) < bd28) {
              bd28 = Mathf.Abs(relB.x - o); snapX = o; }
          }
          bd28 = 1e18f;
          foreach (float o in offs28) {
            if (Mathf.Abs(relB.z - o) < bd28) {
              bd28 = Mathf.Abs(relB.z - o); snapZ = o; }
          }
          // waypoint: turn at the intersection of the street we
          // are on and the beacon's street, then along it
          Vector3 wp;
          if (Mathf.Abs(relT.z - snapZ) > 16f &&
              Mathf.Abs(relT.x - snapX) > 16f)
            wp = cp + new Vector3(snapX, 0f, relT.z);
          else if (Mathf.Abs(relT.z - snapZ) > 16f)
            wp = cp + new Vector3(relT.x, 0f, snapZ);
          else
            wp = beaconPos;
          if (Vector3.Distance(taxi.transform.position, wp) > 18f)
            aim = wp - taxi.transform.position;
          guidanceText = "TO " +
            CityData.Cities[target].n.ToUpper() + "  ↑";
        } else if (dist > 120f) {
          int fromCity = NearestCity(taxi.transform.position);
          int hop = NextHop(fromCity, target);
          // 1) if a connector avenue from here leads toward the hop
          //    city, aim along it (street -> avenue -> interstate)
          bool aimed = false;
          float bestConnScore = 1e18f; int bestConn = -1;
          for (int i = 0; i < connectorLines.Count; i++) {
            if (connectorCity[i] != fromCity) continue;
            var cc2 = connectorLines[i];
            Vector3 end2 = cc2[cc2.Count-1];
            float gain = Vector3.Distance(taxi.transform.position,
                           cityGroupPos[hop]) -
                         Vector3.Distance(end2, cityGroupPos[hop]);
            float dStart = DistToLines(
              new List<List<Vector3>>{cc2}, taxi.transform.position);
            float score2 = dStart - gain * 0.6f;
            if (gain > -400f && score2 < bestConnScore) { // next19 route never water/void
              bestConnScore = score2; bestConn = i;
            }
          }
          for (int i = 0; i < connectorLines.Count && !aimed; i++) {
            if (bestConn >= 0 && i != bestConn) continue;
            if (connectorCity[i] != fromCity) continue;
            var conn = connectorLines[i];
            Vector3 endPt = conn[conn.Count - 1];
            // connector is useful if its merge point is closer to
            // the hop city than we are
            if (Vector3.Distance(endPt, cityGroupPos[hop]) <
                Vector3.Distance(taxi.transform.position,
                                 cityGroupPos[hop]) + 400f) { // next28 no start gate
              float acc = 0f, bestAcc = 0f, bestD = 1e18f, total = 0f;
              for (int j = 0; j + 1 < conn.Count; j++) {
                Vector3 ab = conn[j+1] - conn[j];
                float seg = ab.magnitude;
                float t = seg > 0f ? Mathf.Clamp01(Vector3.Dot(
                  taxi.transform.position - conn[j], ab) / (seg*seg)) : 0f;
                float d = Vector3.Distance(taxi.transform.position,
                                           conn[j] + ab * t);
                if (d < bestD) { bestD = d; bestAcc = acc + seg * t; }
                acc += seg; total = acc;
              }
              // next23 ROUTE ALWAYS ON ASPHALT (Max screenshot:
              // taxi on empty grass, I-95 250 ft): if not ON the
              // avenue, aim at its nearest ENTRY point first --
              // aiming 320u ahead cut straight across the grass.
              float aimAcc = bestD > 20f ? bestAcc
                : Mathf.Clamp(bestAcc + 320f, 0f, total);
              aim = TrafficCar.PointAt(conn, aimAcc) -
                    taxi.transform.position;
              aimed = true;
              guidanceText = "TO " +
                CityData.Cities[hop].n.ToUpper() + "  ↑";
            }
          }
          // 2) on/near the interstate toward the hop city: aim along it
          if (!aimed) {
            float bestLineD = 1e18f; Vector3 bestAim = Vector3.zero;
            bool foundLine = false;
            for (int i = 0; i < roadLines.Count; i++) {
              if (!((roadFrom[i] == fromCity && roadTo[i] == hop) ||
                    (roadTo[i] == fromCity && roadFrom[i] == hop) ||
                    roadFrom[i] == target || roadTo[i] == target))
                continue;
              var line = roadLines[i];
              float acc = 0f, bestAcc = 0f, bestD = 1e18f, total = 0f;
              for (int j = 0; j + 1 < line.Count; j++) {
                Vector3 ab = line[j+1] - line[j];
                float seg = ab.magnitude;
                float t = seg > 0f ? Mathf.Clamp01(Vector3.Dot(
                  taxi.transform.position - line[j], ab) / (seg*seg)) : 0f;
                float d = Vector3.Distance(taxi.transform.position,
                                           line[j] + ab * t);
                if (d < bestD) { bestD = d; bestAcc = acc + seg * t; }
                acc += seg; total = acc;
              }
              if (bestD < 1100f && bestD < bestLineD) {
                float toward = roadTo[i] == hop || roadTo[i] == target
                  ? 1f : -1f;
                // off the interstate: aim at nearest entry point,
                // not 700u ahead across grass (next23)
                float aimDist = bestD > 24f ? bestAcc
                  : Mathf.Clamp(bestAcc + toward * 700f, 0f, total);
                bestAim = TrafficCar.PointAt(line, aimDist) -
                      taxi.transform.position;
                bestLineD = bestD; foundLine = true;
              }
            }
            if (foundLine) { aim = bestAim; aimed = true; }
          }
          // 3) fallback: never aim straight across grass/water --
          // aim at the nearest point on ANY connector/interstate
          if (!aimed) {
            float fbD = 1e18f; Vector3 fbPt = Vector3.zero;
            foreach (var lines in new[] { connectorLines, roadLines })
              foreach (var line in lines) {
                if (LineFar(line, taxi.transform.position, 2600f))
                  continue;
                for (int j = 0; j + 1 < line.Count; j++) {
                  Vector3 ab = line[j+1] - line[j]; ab.y = 0f;
                  float seg2 = ab.sqrMagnitude;
                  if (seg2 < 1f) continue;
                  float t = Mathf.Clamp01(Vector3.Dot(
                    taxi.transform.position - line[j], ab) / seg2);
                  Vector3 q = line[j] + ab * t;
                  float d = Vector3.Distance(
                    taxi.transform.position, q);
                  if (d < fbD) { fbD = d; fbPt = q; }
                }
              }
            if (fbD < 1e17f && fbD > 24f)
              aim = fbPt - taxi.transform.position;
            else if (fbD < 1e17f) {
              // next28: on asphalt already -- aim along the road
              // toward the beacon side, never straight off-road
              Vector3 along = beaconPos - fbPt; along.y = 0f;
              if (along.sqrMagnitude > 1f)
                aim = fbPt + along.normalized * 320f -
                      taxi.transform.position;
            }
          }
        }
        float ang = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
        float rel = Mathf.DeltaAngle(taxi.transform.eulerAngles.y, ang);
        destArrow.localRotation = Quaternion.Euler(0f, 0f, -rel);
        routeAimPos = taxi.transform.position + aim;
        routeAimValid = true;
      }
      mapDot.anchoredPosition = Vector2.zero; // heading-up local map
      { Vector3 td = beaconPos - taxi.transform.position; td.y = 0f;
        float hd = taxi.transform.eulerAngles.y * Mathf.Deg2Rad;
        Vector2 tp = LocalMapPt(td, Mathf.Cos(hd), Mathf.Sin(hd));
        if (tp.magnitude > 128f) tp = tp.normalized * 128f;
        mapTarget.anchoredPosition = tp; }
      mapTarget.GetComponent<Image>().color =
        hasPassenger ? new Color(1f, 0.78f, 0.25f)
                   : new Color(0.55f, 0.88f, 0.62f);
      if (bigMapDot) {
        bigMapDot.anchoredPosition =
          MapXY(taxi.transform.position, 460f, 225f);
        bigMapTarget.anchoredPosition = MapXY(beaconPos, 460f, 225f);
      }
    }
  }  // ---------------- REAL recorded sound ----------------
  // Max: "Like real sounds / Not coded" (2026-12-17). All primary
  // clips are real recordings (CC0, Freesound) in
  // Assets/Resources/Audio -- see README credits. NO ding/chime,
  // NO static. Synth generators below remain ONLY as a load-failure
  // fallback so the game is never silent if a clip fails to import.
  AudioSource tireSrc, citySrc, natureSrc, coastSrc, nightSrc, roadSrc, windSrc;
  int lastGear;
  AudioClip passClip, doorClip; float passCooldown;
  AudioClip thudClip, softClip, hornClip, sirenClip, splashClip, gearClip;
  static AudioClip LoadClip(string name, System.Func<AudioClip> fallback) {
    var c = Resources.Load<AudioClip>("Audio/" + name);
    return c ? c : fallback();
  }
  float ambEventT = 14f;
  void InitAudio() {
    if (audioReady) return;
    audioReady = true;
    if (!FindObjectOfType<AudioListener>())
      Camera.main.gameObject.AddComponent<AudioListener>();
    AudioListener.volume = muted ? 0f : 1f;
    engineSrc = gameObject.AddComponent<AudioSource>();
    engineSrc.clip = LoadClip("engine", MakeEngineClip);
    engineSrc.loop = true; engineSrc.spatialBlend = 0f;
    engineSrc.volume = 0.05f; engineSrc.Play();
    tireSrc = gameObject.AddComponent<AudioSource>();
    tireSrc.clip = LoadClip("skid", MakeScreechClip);
    tireSrc.loop = true; tireSrc.spatialBlend = 0f;
    tireSrc.volume = 0f; tireSrc.Play();
    citySrc = AmbienceSource(LoadClip("city", MakeCityClip));
    natureSrc = AmbienceSource(LoadClip("nature", MakeNatureClip));
    coastSrc = AmbienceSource(LoadClip("coast", MakeCoastClip));
    nightSrc = AmbienceSource(LoadClip("night", MakeNightClip));
    sfxSrc = gameObject.AddComponent<AudioSource>();
    sfxSrc.spatialBlend = 0f;
    roadSrc = AmbienceSource(LoadClip("road", MakeRoadClip));
    windSrc = AmbienceSource(LoadClip("wind", MakeWindClip));
    thudClip = LoadClip("crash", MakeThudClip);
    passClip = LoadClip("passby", MakePassClip);
    doorClip = LoadClip("door", MakeDoorClip);
    softClip = LoadClip("door", MakeSoftClip);
    hornClip = LoadClip("horn", MakeHornClip);
    splashClip = LoadClip("splash", MakeSplashClip);
    sirenClip = LoadClip("siren", MakeSirenClip);
    gearClip = LoadClip("gear", MakeSoftClip);
  }

  void PlayClick() { /* ding removed -- buttons are silent */ }
  void PlaySfx(AudioClip clip, float vol = 0.7f, float pitch = 1f) {
    if (audioReady && sfxSrc && clip) {
      sfxSrc.pitch = pitch;
      sfxSrc.PlayOneShot(clip, vol);
    }
  }
  void PlayThud(float impact01) {
    PlaySfx(thudClip, 0.45f + impact01 * 0.65f,
            1.15f - impact01 * 0.45f);
  }

  void UpdateEngineAudio() {
    if (!audioReady || !engineSrc) return;
    float mph = taxi.Mph;
    bool gassing = taxi.gasHeld || Input.GetKey(KeyCode.W) ||
                   Input.GetKey(KeyCode.UpArrow);
    // RPM/load with real gear steps: revs climb in each gear and
    // drop on the shift (18 MPH bands), load adds volume/growl
    float gearF = Mathf.Clamp(mph / 18f, 0f, 5.4f);
    float inGear = gearF - Mathf.Floor(gearF);
    float rpm = mph < 1f ? 0.10f + (gassing ? 0.10f : 0f)
      : 0.34f + inGear * 0.58f + (gassing ? 0.08f : 0f);
    float load01 = taxi.rpm01;
    float targetPitch = 0.72f + rpm * 1.55f + load01 * 0.12f;
    engineSrc.pitch = Mathf.Lerp(engineSrc.pitch, targetPitch,
      1f - Mathf.Exp(-9f * Time.deltaTime));
    float targetVol = 0.16f + rpm * 0.30f + load01 * 0.12f;
    engineSrc.volume = Mathf.Lerp(engineSrc.volume, targetVol,
      1f - Mathf.Exp(-7f * Time.deltaTime));
    int gear = Mathf.FloorToInt(gearF);
    if (gear != lastGear && mph > 6f && gassing)
      PlaySfx(gearClip, 0.35f, 1f); // real gear-shift recording
    lastGear = gear;
    if (windSrc) { // highway wind rush (tonal, no static)
      windSrc.volume = Mathf.Clamp01((mph - 28f) / 60f) * 0.22f;
      windSrc.pitch = 0.8f + Mathf.Clamp01(mph / 98f) * 0.7f;
    }
    // road-surface loop: pitch/volume with speed, quieter offroad
    if (roadSrc) {
      roadSrc.volume = taxi.offroad ? Mathf.Clamp01(mph/40f)*0.08f
        : Mathf.Clamp01(mph / 65f) * 0.24f;
      roadSrc.pitch = 0.7f + Mathf.Clamp01(mph / 80f) * 0.9f;
    }
    // traffic pass-by whoosh (tonal sweep, no noise/static)
    passCooldown -= Time.deltaTime;
    if (passCooldown <= 0f && mph > 12f) {
      foreach (var tc in trafficPool) {
        if (!tc.gameObject.activeSelf) continue;
        float d = Vector3.Distance(tc.transform.position,
                                   taxi.transform.position);
        if (d > 9f && d < 26f) {
          PlaySfx(passClip, 0.34f, 0.95f + mph / 300f);
          passCooldown = 2.6f;
          break;
        }
      }
    }
    UpdateAmbience(mph);
    if (tireSrc) {
      float rumble = taxi.offroad
        ? Mathf.Clamp01(mph / 30f) * 0.10f : 0f;
      bool braking = (taxi.brakeHeld ||
        Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
        && mph > 14f;
      tireSrc.volume = Mathf.Max(taxi.drift01 * 0.42f,
        Mathf.Max(rumble * 2.2f, braking ? 0.20f : 0f));
      tireSrc.pitch = taxi.offroad ? 0.42f
        : braking ? 1.35f : 0.9f + taxi.drift01 * 0.35f;
    }
  }
  AudioSource AmbienceSource(AudioClip clip) {
    var src = gameObject.AddComponent<AudioSource>();
    src.clip = clip; src.loop = true; src.spatialBlend = 0f;
    src.volume = 0f; src.Play();
    return src;
  }
  void FadeTo(AudioSource src, float target) {
    if (src) src.volume = Mathf.Lerp(src.volume, target,
                                      1f - Mathf.Exp(-0.8f * Time.deltaTime));
  }
  void UpdateAmbience(float mph) {
    Vector3 p = taxi.transform.position;
    float dCity = DistToCities(p);
    float city01 = Mathf.Clamp01(1f - (dCity - 500f) / 1400f);
    Vector3 m = p + CityData.WorldOffset;
    float lon = m.x / CityData.KX + CityData.CLON;
    float lat = m.z / CityData.KZ + CityData.CLAT;
    bool desert = lon < -104f && lat < 42f;
    bool coast = lon > -76.5f || lon < -122f ||
                 (lat < 30.5f && lon > -98f && lon < -80f);
    float hour = clockMinutes / 60f;
    float night01 = (hour < 5.5f || hour > 19.5f) ? 1f :
                    (hour < 7f || hour > 18f) ? 0.4f : 0f;
    float speed01 = Mathf.Clamp01(mph / 70f);
    // city: traffic hum + murmur; highway adds hum with speed
    FadeTo(citySrc, (city01 * 0.34f + speed01 * 0.10f) *
                    (1f - night01 * 0.45f));
    // countryside birds (not desert/city/night), soft at speed
    FadeTo(natureSrc, (1f - city01) * (desert ? 0.25f : 1f) *
                      (1f - night01) * 0.24f * (1f - speed01 * 0.6f));
    // waves audible on the coast even inside NYC/LA/Miami
    FadeTo(coastSrc, coast ? (city01 < 0.7f ? 0.28f : 0.13f) : 0f);
    FadeTo(nightSrc, night01 * (1f - city01 * 0.55f) * 0.20f);
    // distant city events: far horn or siren, never loud/static
    ambEventT -= Time.deltaTime;
    if (ambEventT <= 0f) {
      ambEventT = Random.Range(16f, 42f);
      if (city01 > 0.55f && started && !paused) {
        if (Random.value < 0.55f)
          PlaySfx(hornClip, 0.28f, Random.Range(0.82f, 1.05f));
        else
          PlaySfx(sirenClip, 0.16f, Random.Range(0.92f, 1.05f));
      }
    }
  }

  AudioClip MakeEngineClip() {
    int rate = 22050, len = rate; // 1s loop, 55 exact cycles
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float v = 0.50f * Mathf.Sin(2f * Mathf.PI * 55f * t)
              + 0.36f * Mathf.Sin(2f * Mathf.PI * 110f * t + 0.4f)
              + 0.24f * Mathf.Sin(2f * Mathf.PI * 165f * t + 0.2f)
              + 0.15f * Mathf.Sin(2f * Mathf.PI * 220f * t)
              + 0.10f * Mathf.Sin(2f * Mathf.PI * 275f * t + 0.9f)
              + 0.07f * Mathf.Sin(2f * Mathf.PI * 330f * t + 0.3f)
              + 0.05f * Mathf.Sin(2f * Mathf.PI * 440f * t)
              + 0.03f * Mathf.Sin(2f * Mathf.PI * 550f * t + 1.2f);
      // exhaust pulse train (4 cyl firing) over the harmonics
      float pulse = Mathf.Pow(Mathf.Max(0f,
        Mathf.Sin(2f * Mathf.PI * 110f * t)), 3f);
      float wob = 0.86f + 0.14f * Mathf.Sin(2f * Mathf.PI * 27.5f * t);
      data[i] = (v + 0.38f * pulse *
        Mathf.Sin(2f * Mathf.PI * 110f * t + 0.4f)) * wob * 0.66f;
    }
    var clip = AudioClip.Create("Engine", len, 1, rate, false);
    clip.SetData(data, 0);
    return clip;
  }

  // --- ambience loops: pure sine synthesis, zero static/hiss ---
  AudioClip MakeCityClip() { // traffic hum + crowd murmur formants
    int rate = 22050, len = rate * 4;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float hum = 0.20f * Mathf.Sin(2f*Mathf.PI*58f*t)
                + 0.13f * Mathf.Sin(2f*Mathf.PI*87f*t + 1.3f)
                + 0.08f * Mathf.Sin(2f*Mathf.PI*116f*t);
      float murmur = 0f;
      for (int k = 0; k < 5; k++) {
        float f = 320f + k * 137f;
        float am = 0.5f + 0.5f * Mathf.Sin(
          2f*Mathf.PI*(0.7f + k*0.43f)*t + k*2.1f);
        murmur += 0.045f * am * Mathf.Sin(2f*Mathf.PI*f*t + k);
      }
      float swell = 0.8f + 0.2f * Mathf.Sin(2f*Mathf.PI*0.25f*t);
      data[i] = (hum + murmur) * swell * 0.8f;
    }
    var clip = AudioClip.Create("CityAmb", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }
  AudioClip MakeNatureClip() { // birdsong chirps + soft tonal breeze
    int rate = 22050, len = rate * 6;
    var data = new float[len];
    float[,] chirps = { {0.4f,2400f},{1.1f,3100f},{1.9f,2100f},
      {2.7f,2800f},{3.4f,3400f},{4.2f,2300f},{5.0f,3000f},{5.6f,2600f} };
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float v = 0.05f * Mathf.Sin(2f*Mathf.PI*196f*t) *
                (0.5f + 0.5f*Mathf.Sin(2f*Mathf.PI*0.17f*t));
      for (int k = 0; k < chirps.GetLength(0); k++) {
        float dt = t - chirps[k,0];
        if (dt < 0f || dt > 0.34f) continue;
        float env = Mathf.Sin(Mathf.PI * dt / 0.34f);
        float f = chirps[k,1] * (1f + 0.22f*Mathf.Sin(2f*Mathf.PI*9f*dt));
        v += 0.16f * env * env * Mathf.Sin(2f*Mathf.PI*f*dt);
      }
      data[i] = v;
    }
    var clip = AudioClip.Create("NatureAmb", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }
  AudioClip MakeCoastClip() { // wave swells: slow tonal surges
    int rate = 22050, len = rate * 8;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float swell = Mathf.Pow(0.5f + 0.5f *
        Mathf.Sin(2f*Mathf.PI*0.125f*t - 1.2f), 2.2f);
      float v = (0.30f*Mathf.Sin(2f*Mathf.PI*73f*t)
               + 0.18f*Mathf.Sin(2f*Mathf.PI*110f*t + 0.7f)
               + 0.09f*Mathf.Sin(2f*Mathf.PI*220f*t)) * swell;
      data[i] = v * 0.85f;
    }
    var clip = AudioClip.Create("CoastAmb", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }
  AudioClip MakeNightClip() { // crickets: pulsed high tones
    int rate = 22050, len = rate * 4;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float v = 0f;
      for (int k = 0; k < 3; k++) {
        float pulse = Mathf.Pow(Mathf.Max(0f,
          Mathf.Sin(2f*Mathf.PI*(13f+k*2.7f)*t + k*1.9f)), 6f);
        float gate = 0.5f + 0.5f*Mathf.Sin(
          2f*Mathf.PI*(0.31f+k*0.13f)*t + k);
        v += 0.10f * pulse * gate *
             Mathf.Sin(2f*Mathf.PI*(4200f+k*480f)*t);
      }
      data[i] = v;
    }
    var clip = AudioClip.Create("NightAmb", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }
  AudioClip MakeSirenClip() { // distant two-tone, soft
    int rate = 22050, len = rate * 3;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float f = 720f + 260f * Mathf.Sin(2f*Mathf.PI*0.45f*t);
      float env = Mathf.Sin(Mathf.PI * t / 3f);
      data[i] = 0.30f * env * env * Mathf.Sin(2f*Mathf.PI*f*t);
    }
    var clip = AudioClip.Create("Siren", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }

  AudioClip MakeWindClip() { // tonal wind rush, zero static
    int rate = 22050, len = rate * 3;
    var data = new float[len];
    float phase = 0f;
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float f = 240f + 90f * Mathf.Sin(2f*Mathf.PI*0.33f*t)
                     + 40f * Mathf.Sin(2f*Mathf.PI*0.91f*t + 1f);
      phase += 2f * Mathf.PI * f / rate;
      float swell = 0.75f + 0.25f * Mathf.Sin(2f*Mathf.PI*0.5f*t);
      data[i] = (0.30f * Mathf.Sin(phase)
               + 0.16f * Mathf.Sin(phase * 1.5f + 0.6f)
               + 0.08f * Mathf.Sin(phase * 2.25f)) * swell;
    }
    var clip = AudioClip.Create("Wind", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }
  AudioClip MakeScreechClip() {
    int rate = 22050, len = rate;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float tone = Mathf.Sin(2f * Mathf.PI *
        (880f + 90f * Mathf.Sin(2f * Mathf.PI * 6f * t)) * t);
      float harm = Mathf.Sin(2f * Mathf.PI * 1760f * t);
      data[i] = (tone * 0.20f + harm * 0.05f) *
                (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 3f * t));
    }
    var clip = AudioClip.Create("Tire", len, 1, rate, false);
    clip.SetData(data, 0);
    return clip;
  }

  AudioClip MakeThudClip() {
    int rate = 22050, len = rate / 2;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float env = Mathf.Exp(-t * 16f);
      float crunch = Mathf.Exp(-t * 42f) *
        (0.30f * Mathf.Sin(2f * Mathf.PI * 620f * t) +
         0.20f * Mathf.Sin(2f * Mathf.PI * 930f * t + 1.1f) +
         0.12f * Mathf.Sin(2f * Mathf.PI * 1480f * t));
      data[i] = env * (0.85f * Mathf.Sin(2f * Mathf.PI *
                  (72f - 30f * t) * t)
                + 0.30f * Mathf.Sin(2f * Mathf.PI * 144f * t))
                + crunch;
    }
    var clip = AudioClip.Create("Thud", len, 1, rate, false);
    clip.SetData(data, 0);
    return clip;
  }

  AudioClip MakeSoftClip() { // pickup/dropoff: soft low thump, no ding
    int rate = 22050, len = rate / 3;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      data[i] = Mathf.Exp(-t * 11f) * 0.5f *
                Mathf.Sin(2f * Mathf.PI * 132f * t);
    }
    var clip = AudioClip.Create("Soft", len, 1, rate, false);
    clip.SetData(data, 0);
    return clip;
  }

  AudioClip MakeRoadClip() { // tire-on-asphalt tonal rumble
    int rate = 22050, len = rate * 2;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float v = 0.34f*Mathf.Sin(2f*Mathf.PI*82f*t)
              + 0.22f*Mathf.Sin(2f*Mathf.PI*123f*t + 0.5f)
              + 0.13f*Mathf.Sin(2f*Mathf.PI*164f*t)
              + 0.07f*Mathf.Sin(2f*Mathf.PI*246f*t + 1.1f);
      data[i] = v * (0.88f + 0.12f*Mathf.Sin(2f*Mathf.PI*0.5f*t)) * 0.8f;
    }
    var clip = AudioClip.Create("Road", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }
  AudioClip MakePassClip() { // pass-by: doppler-ish tonal sweep
    int rate = 22050, len = rate * 3 / 4;
    var data = new float[len];
    float phase = 0f;
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float f = 520f - 300f * (t / 0.75f);
      phase += 2f * Mathf.PI * f / rate;
      float env = Mathf.Sin(Mathf.PI * t / 0.75f);
      data[i] = 0.32f * env * env * Mathf.Sin(phase)
              + 0.10f * env * Mathf.Sin(phase * 2f);
    }
    var clip = AudioClip.Create("PassBy", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }
  AudioClip MakeDoorClip() { // door close: two soft thumps
    int rate = 22050, len = rate / 2;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float v = Mathf.Exp(-t * 22f) * 0.7f *
                Mathf.Sin(2f*Mathf.PI*96f*t);
      if (t > 0.14f)
        v += Mathf.Exp(-(t-0.14f) * 26f) * 0.45f *
             Mathf.Sin(2f*Mathf.PI*78f*(t-0.14f));
      data[i] = v;
    }
    var clip = AudioClip.Create("Door", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }
  AudioClip MakeSplashClip() { // water entry: tonal surge, no static
    int rate = 22050, len = rate * 2 / 3;
    var data = new float[len]; float phase = 0f;
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float f = 420f - 260f * (t / 0.66f);
      phase += 2f * Mathf.PI * f / rate;
      float env = Mathf.Sin(Mathf.PI * t / 0.66f);
      data[i] = env * (0.34f * Mathf.Sin(phase) +
                       0.16f * Mathf.Sin(phase * 1.5f + 0.7f) +
                       0.08f * Mathf.Sin(phase * 2.3f));
    }
    var clip = AudioClip.Create("Splash", len, 1, rate, false);
    clip.SetData(data, 0); return clip;
  }
  AudioClip MakeHornClip() {
    int rate = 22050, len = rate / 2;
    var data = new float[len];
    for (int i = 0; i < len; i++) {
      float t = (float)i / rate;
      float env = Mathf.Min(1f, i / 600f) *
                  Mathf.Exp(-Mathf.Max(0f, t - 0.30f) * 9f);
      data[i] = env * 0.24f * (Mathf.Sin(2f * Mathf.PI * 370f * t) +
                               Mathf.Sin(2f * Mathf.PI * 440f * t) +
                               0.5f * Mathf.Sin(2f * Mathf.PI * 740f * t) +
                               0.4f * Mathf.Sin(2f * Mathf.PI * 880f * t));
    }
    var clip = AudioClip.Create("Horn", len, 1, rate, false);
    clip.SetData(data, 0);
    return clip;
  }
}

public class Billboard : MonoBehaviour {
  // TextMesh reads from its -Z side; copying the camera rotation
  // verbatim showed labels mirrored. Face the camera properly.
  void LateUpdate() {
    if (Camera.main)
      transform.rotation = Camera.main.transform.rotation *
        Quaternion.Euler(0f, 180f, 0f);
  }
}
