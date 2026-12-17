using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// MAX ROAD TRIP USA (next42) -- visually different neon-coast edition.
// Max deleted the old itch game: everything completely different,
// fresh design, world and UI, not the old game. New loop: a
// postcard stamp tour. Drive city to city across a bigger America
// (34 units = 1 real mile, 1 real minute = 1 game hour), collect
// a stamp at every tour stop, earn stars for clean fast legs.
// No fares, no MORE+, no old HUD, no old start screen.
// Neon-coast look: indigo, cyan, magenta and lime; red roadster. Everything visual
// is a model file in Assets/Resources/Models; code only places
// models and runs driving, traffic and UI. Signs only roadside
// or overhead gantry, never in the road. Collision only where
// something renders: no invisible walls. Real recorded CC0
// sounds. No ding, no static, no near-miss, no cockpit, no
// crash cam.
public class GameBootstrap : MonoBehaviour {
  MeshFilter keepMeshFilter; MeshRenderer keepMeshRenderer;
  BoxCollider keepBoxCollider; SphereCollider keepSphereCollider;
  CapsuleCollider keepCapsuleCollider; TextMesh keepTextMesh;
  static readonly Color Cream = new Color(1f, 1f, 1f);
  static readonly Color Teal = new Color(0.10f, 0.08f, 0.38f);
  static readonly Color Coral = new Color(0.96f, 0.10f, 0.55f);
  static readonly Color Ink = new Color(0.05f, 0.10f, 0.28f);
  readonly Dictionary<string, Vector3> cityPos =
    new Dictionary<string, Vector3>();
  readonly List<List<Vector3>> roads = new List<List<Vector3>>();
  readonly List<string> roadNames = new List<string>();
  readonly List<GameObject> cityGroups = new List<GameObject>();
  readonly List<bool> cityBuilt = new List<bool>();
  Transform worldRoot;
  TaxiController taxi; ChaseCamera chase; Camera cam; Light sun;
  GameObject taxiGo, beacon;
  bool started, paused, muted, mapOpen;
  float clockMin = 10f * 60f + 30f;
  int stamps, stars, legIndex;
  float legTime, toastT, hudT, cullT, trafficT, damage, crashCooldown;
  string[] tour = { "Philadelphia", "Washington", "Charlotte",
    "Atlanta", "Nashville", "St. Louis", "Kansas City", "Denver",
    "Salt Lake City", "Las Vegas", "Los Angeles", "San Francisco",
    "Seattle", "Chicago", "Boston", "New York City" };
  Text destText, stampText, speedText, toastText, clockText;
  RectTransform arrowRt, mapPlayer;
  GameObject startRoot, hudRoot, mapRoot, pauseRoot;
  AudioSource engineSrc, ambSrc, sfxSrc;
  AudioClip clipEngine, clipRoad, clipCrash, clipHorn, clipDoor;
  readonly List<TrafficCar> traffic = new List<TrafficCar>();
  readonly List<Transform> peds = new List<Transform>();
  readonly List<Vector3> pedHome = new List<Vector3>();
  readonly List<Transform> clouds = new List<Transform>();
  struct Solid { public Vector3 c; public float r; }
  readonly List<Solid> solids = new List<Solid>();

  static Material litTpl, unlitTpl;
  static readonly Dictionary<Color, Material> matCache =
    new Dictionary<Color, Material>();
  static Material Template(bool unlit) {
    var t = unlit ? unlitTpl : litTpl;
    if (t) return t;
    t = Resources.Load<Material>(unlit ? "UnlitTemplate" : "LitTemplate");
    if (unlit) unlitTpl = t; else litTpl = t;
    return t;
  }
  static Material Mat(Color c, bool unlit = false, int gloss = 0) {
    var key = new Color(c.r, c.g, c.b, unlit ? 0.5f : gloss * 0.25f);
    Material m;
    if (matCache.TryGetValue(key, out m)) return m;
    m = new Material(Template(unlit));
    m.color = c;
    if (m.HasProperty("_Glossiness"))
      m.SetFloat("_Glossiness", gloss == 1 ? 0.85f : 0.08f);
    if (m.HasProperty("_Metallic"))
      m.SetFloat("_Metallic", gloss == 1 ? 0.3f : 0f);
    if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 0f);
    if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
    m.DisableKeyword("_ALPHABLEND_ON");
    m.renderQueue = 2000;
    matCache[key] = m;
    return m;
  }
  static Material PaletteMat(string rawKey, Color paint) {
    string key = (rawKey ?? "").Trim().ToLowerInvariant()
      .Replace(" (instance)", "");
    if (key.Length == 8 && key.StartsWith("k_")) {
      int r = System.Convert.ToInt32(key.Substring(2, 2), 16);
      int g = System.Convert.ToInt32(key.Substring(4, 2), 16);
      int b = System.Convert.ToInt32(key.Substring(6, 2), 16);
      return Mat(new Color(b / 255f, r / 255f, Mathf.Min(1f, g / 255f + 0.18f))); // next42 hue-rotated buildings
    }
    if (key == "paint") return Mat(paint, false, 1);
    if (key == "wall") return Mat(paint);
    if (key == "asphalt" || key == "asphalt2") {
      var a = Mat(key == "asphalt" ? new Color(0.42f, 0.46f, 0.60f)
                                   : new Color(0.55f, 0.58f, 0.72f));
      if (a.HasProperty("_Cull")) a.SetFloat("_Cull", 0f);
      if (a.HasProperty("_Glossiness")) a.SetFloat("_Glossiness", 0f);
      a.SetFloat("_OffsetFactor", 1f); a.SetFloat("_OffsetUnits", 1f);
      return a;
    }
    if (key == "lane" || key == "lance") {
      var l = Mat(key == "lane" ? new Color(0.10f, 0.95f, 1f)
                                 : new Color(1f, 0.85f, 0.05f), true);
      l.SetFloat("_OffsetFactor", -2f); l.SetFloat("_OffsetUnits", -2f);
      return l;
    }
    if (key == "water") {
      var w = Mat(new Color(0.02f, 0.75f, 0.95f), false, 1);
      if (w.HasProperty("_Cull")) w.SetFloat("_Cull", 0f);
      return w;
    }
    if (key == "glass" || key == "window" || key == "df_win" ||
        key == "storeglass")
      return Mat(new Color(0.35f, 0.20f, 0.95f), false, 1);
    if (key == "sign" || key == "headlight" || key == "lamp")
      return Mat(new Color(1f, 0.92f, 0.72f), true);
    if (key == "taillight") return Mat(new Color(0.9f, 0.16f, 0.14f), true);
    if (key == "beacon" || key == "gold")
      return Mat(new Color(1f, 0.72f, 0.30f), true);
    if (key.StartsWith("sky_") || key == "cloud" || key == "cloudshade")
      return Mat(new Color(1f, 1f, 1f), true);
    if (key == "leaves" || key == "leaves2" || key == "pine" ||
        key == "palm" || key == "cactus")
      return Mat(new Color(0.02f, 0.72f, 0.58f));
    if (key == "forest" || key == "forest2")
      return Mat(new Color(0.25f, 0.85f, 0.45f));
    if (key == "meadow" || key == "plains" || key == "farm1" ||
        key == "canada" || key == "median")
      return Mat(new Color(0.62f, 0.92f, 0.28f));
    if (key == "desert" || key == "sand" || key == "mexico" ||
        key == "scrub" || key == "farm2")
      return Mat(new Color(1f, 0.62f, 0.42f));
    if (key == "urbanground") return Mat(new Color(0.55f, 0.50f, 0.85f));
    if (key == "sidewalk" || key == "plaza" || key == "concrete")
      return Mat(new Color(0.82f, 0.78f, 1f));
    if (key == "signboard") return Mat(Teal);
    if (key == "shieldblue") return Mat(new Color(0.55f, 0.05f, 0.85f));
    if (key == "shieldred" || key == "red" || key == "orange" ||
        key == "barn") return Mat(Coral);
    if (key == "cream" || key == "df_cream" || key == "df_white" ||
        key == "white" || key == "whitewall" || key == "trim")
      return Mat(Cream);
    if (key == "teal" || key == "copper") return Mat(Teal);
    if (key == "df_tan" || key == "df_orange")
      return Mat(new Color(1f, 0.55f, 0.85f));
    if (key == "df_brick" || key == "brick")
      return Mat(new Color(0.45f, 0.25f, 0.95f));
    if (key == "df_grey" || key == "rock" || key == "roof" ||
        key == "df_roof") return Mat(new Color(0.30f, 0.85f, 0.95f));
    if (key == "chrome" || key == "hub" || key == "guardrail" ||
        key == "steel") return Mat(new Color(0.78f, 0.80f, 0.82f), false, 1);
    if (key == "tire" || key == "black" || key == "checker")
      return Mat(new Color(0.06f, 0.06f, 0.07f));
    if (key == "trunk" || key == "door" || key == "dirt")
      return Mat(new Color(0.48f, 0.34f, 0.22f));
    if (key == "snow") return Mat(new Color(0.97f, 0.97f, 0.99f));
    if (key == "skin") return Mat(new Color(0.96f, 0.76f, 0.60f));
    if (key == "shirt") return Mat(Coral);
    if (key == "pants") return Mat(Teal);
    if (key == "hair") return Mat(new Color(0.16f, 0.10f, 0.06f));
    if (key == "suitcase") return Mat(new Color(0.72f, 0.42f, 0.20f));
    if (key == "blue") return Mat(new Color(0.20f, 0.45f, 0.78f));
    if (key == "green" || key == "bikelane")
      return Mat(new Color(0.28f, 0.58f, 0.34f));
    if (key == "pink") return Mat(new Color(0.92f, 0.58f, 0.62f));
    if (key == "grille") return Mat(new Color(0.16f, 0.18f, 0.20f));
    return Mat(new Color(0.72f, 0.70f, 0.66f));
  }
  static readonly Dictionary<string, GameObject> modelCache =
    new Dictionary<string, GameObject>();
  static GameObject SpawnModel(Transform parent, string name, Vector3 pos,
      Vector3 scale, float rotY, Color paint, bool shadow = false) {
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
      var mats = r.sharedMaterials;
      if (mats != null && mats.Length > 0 && mats[0]) {
        var assigned = new Material[mats.Length];
        for (int i = 0; i < mats.Length; i++)
          assigned[i] = PaletteMat(mats[i] ? mats[i].name : "", paint);
        r.sharedMaterials = assigned;
      } else {
        string n = r.gameObject.name;
        int cut = n.LastIndexOf('_');
        r.sharedMaterial = PaletteMat(
          cut >= 0 ? n.Substring(cut + 1) : "", paint);
      }
      r.enabled = true;
      r.allowOcclusionWhenDynamic = false;
      r.shadowCastingMode = shadow
        ? UnityEngine.Rendering.ShadowCastingMode.On
        : UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    return go;
  }
  static void StripBarriers(GameObject go) {
    if (!go) return;
    foreach (var r in go.GetComponentsInChildren<Renderer>(true)) {
      string n = r.gameObject.name.ToLowerInvariant();
      if (n.Contains("guardrail") || n.Contains("barrier") ||
          n.Contains("median") || n.Contains("posts") ||
          n.Contains("reflectors") || n.Contains("apron") ||
          n.Contains("embankment")) r.enabled = false;
    }
  }

  static float Smooth01(float a, float b, float x) {
    float t = Mathf.Clamp01((x - a) / (b - a));
    return t * t * (3f - 2f * t);
  }
  float ElevMeters(float lat, float lon) {
    float x = Mathf.Clamp((lon + 126f) / 0.5f, 0f, 121.999f);
    float z = Mathf.Clamp((lat - 16.8f) / 0.5f, 0f, 75.999f);
    int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z);
    float fx = x - i, fz = z - j;
    float a = ElevationData.Grid[j, i], b = ElevationData.Grid[j, i + 1];
    float c = ElevationData.Grid[j + 1, i], d = ElevationData.Grid[j + 1, i + 1];
    return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
  }
  static float ElevHeight(float meters) {
    return 20f * Mathf.Log(1f + Mathf.Max(0f, meters) / 220f);
  }
  float DeckYAt(Vector3 p, Vector3 cityA, Vector3 cityB) {
    Vector3 m = p + CityData.WorldOffset;
    float lon = m.x / CityData.KX + CityData.CLON;
    float lat = m.z / CityData.KZ + CityData.CLAT;
    float dEnd = Mathf.Min(Vector3.Distance(p, cityA),
                           Vector3.Distance(p, cityB));
    return ElevHeight(ElevMeters(lat, lon)) * 0.60f *
           Smooth01(420f, 1900f, dEnd);
  }
  static float SegDist(Vector3 p, Vector3 a, Vector3 b, out float t,
      out Vector3 near) {
    Vector3 ab = b - a; ab.y = 0f;
    Vector3 ap = p - a; ap.y = 0f;
    t = ab.sqrMagnitude > 1f
      ? Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
    near = a + ab * t;
    Vector3 d = p - near; d.y = 0f;
    return d.magnitude;
  }
  float DistToRoads(Vector3 p) {
    float best = 1e9f;
    foreach (var line in roads)
      for (int i = 0; i + 1 < line.Count; i++) {
        float t; Vector3 near;
        float d = SegDist(p, line[i], line[i + 1], out t, out near);
        if (d < best) best = d;
        if (best < 20f) return best;
      }
    return best;
  }
  float DistToCities(Vector3 p) {
    float best = 1e9f;
    foreach (var kv in cityPos) {
      Vector3 d = p - kv.Value; d.y = 0f;
      best = Mathf.Min(best, d.magnitude);
    }
    return best;
  }
  bool SignClear(Vector3 p) {
    // next41 signs roadside only: at least 34u from every deck
    return DistToRoads(p) >= 34f;
  }
  float GroundHeightAt(Vector3 p) {
    float best = -1e9f;
    foreach (var line in roads)
      for (int i = 0; i + 1 < line.Count; i++) {
        float t; Vector3 near;
        float d = SegDist(p, line[i], line[i + 1], out t, out near);
        if (d < 31f)
          best = Mathf.Max(best,
            Mathf.Lerp(line[i].y, line[i + 1].y, t) + 0.46f);
      }
    if (best > -1e8f) return best;
    if (DistToCities(p) < 450f) return 0.34f;
    Vector3 m = p + CityData.WorldOffset;
    float lon = m.x / CityData.KX + CityData.CLON;
    float lat = m.z / CityData.KZ + CityData.CLAT;
    float h = ElevHeight(ElevMeters(lat, lon));
    float y = -0.65f + h * 0.60f +
      (h - h * 0.60f) * Smooth01(900f, 2600f, DistToRoads(p));
    return y * Smooth01(260f, 1300f, DistToCities(p)) + 0.34f;
  }
  Vector3 ResolveCollision(Vector3 pos, Vector3 vel,
      out Vector3 newVel, out float impact) {
    newVel = vel; impact = 0f;
    foreach (var s in solids) {
      Vector3 d = pos - s.c; d.y = 0f;
      float rr = s.r + 1.5f;
      if (d.sqrMagnitude > rr * rr || d.sqrMagnitude < 0.001f) continue;
      Vector3 n = d.normalized;
      pos = s.c + n * rr + Vector3.up * pos.y;
      float into = Vector3.Dot(newVel, n);
      if (into < 0f) {
        impact = Mathf.Max(impact, -into);
        newVel -= n * into;
        newVel *= 0.82f;
      }
    }
    // visible guardrail/median only, away from city junctions
    if (DistToCities(pos) > 460f) {
      foreach (var line in roads)
        for (int i = 0; i + 1 < line.Count; i++) {
          float t; Vector3 near;
          float d = SegDist(pos, line[i], line[i + 1], out t, out near);
          if (d < 2.2f || (d > 27.5f && d < 31f)) {
            Vector3 n = pos - near; n.y = 0f;
            if (n.sqrMagnitude < 0.01f) continue;
            n.Normalize();
            float target = d < 2.2f ? 2.2f : (d < 29.2f ? 27.5f : 31f);
            pos = near + n * target + Vector3.up * pos.y;
            float into = Vector3.Dot(newVel, n);
            if ((d < 29.2f && into > 0f) || (d >= 29.2f && into < 0f))
              newVel -= n * into;
          }
        }
    }
    return pos;
  }
  Vector3 ResolveCamera(Vector3 head, Vector3 desired) {
    for (float f = 1f; f >= 0.25f; f -= 0.15f) {
      Vector3 p = Vector3.Lerp(head, desired, f);
      bool blocked = false;
      foreach (var s in solids) {
        Vector3 d = p - s.c; d.y = 0f;
        if (d.sqrMagnitude < (s.r + 1.2f) * (s.r + 1.2f) &&
            p.y < s.c.y + 26f) { blocked = true; break; }
      }
      if (!blocked) return p;
    }
    return head + Vector3.up * 5f;
  }
  void AddSolid(Vector3 c, float r) {
    solids.Add(new Solid { c = c, r = r });
  }
  void SignText(Transform parent, string text, Vector3 localPos,
      float size) {
    var g = new GameObject("SignText");
    g.transform.SetParent(parent, false);
    g.transform.localPosition = localPos;
    var tm = g.AddComponent<TextMesh>();
    var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    if (font) {
      tm.font = font;
      var lr = g.GetComponent<MeshRenderer>();
      if (lr && font.material) lr.material = font.material;
    }
    tm.text = text; tm.fontSize = 64; tm.characterSize = size;
    tm.anchor = TextAnchor.MiddleCenter;
    tm.alignment = TextAlignment.Center;
    tm.color = Cream;
    g.AddComponent<Billboard>();
  }

  void BuildWorld() {
    worldRoot = new GameObject("PostcardAmerica").transform;
    SpawnModel(worldRoot, "terrain_america", Vector3.zero,
      Vector3.one, 0f, Color.white);
    SpawnModel(worldRoot, "sea_plane", new Vector3(0f, -2.8f, 0f),
      Vector3.one, 0f, Color.white);
    foreach (var r in new[] { "river_mississippi", "river_missouri",
        "river_colorado", "river_riogrande", "river_hudson",
        "river_eastriver", "river_columbia", "river_ohio",
        "river_potomac", "river_delaware", "river_tennessee",
        "river_arkansas", "river_snake", "river_sacramento",
        "river_alabama", "river_savannah", "river_susquehanna" })
      SpawnModel(worldRoot, r, Vector3.zero, Vector3.one, 0f, Color.white);
    BuildRoads();
    BuildCityShells();
    BuildLandmarks();
    BuildScatter();
    BuildBeacon();
  }
  void BuildRoads() {
    var root = new GameObject("Highways").transform;
    root.SetParent(worldRoot, false);
    foreach (var r in CityData.Roads) {
      if (!cityPos.ContainsKey(r.a) || !cityPos.ContainsKey(r.b)) continue;
      Vector3 a = cityPos[r.a], b = cityPos[r.b];
      float len = Vector3.Distance(a, b);
      int chunks = Mathf.Max(2, Mathf.RoundToInt(len / 240f));
      var line = new List<Vector3>();
      for (int i = 0; i <= chunks; i++) {
        Vector3 p = Vector3.Lerp(a, b, (float)i / chunks);
        p.y = DeckYAt(p, a, b);
        line.Add(p);
      }
      for (int i = 1; i < line.Count; i++) {
        float segH = Vector3.Distance(
          new Vector3(line[i].x, 0f, line[i].z),
          new Vector3(line[i - 1].x, 0f, line[i - 1].z));
        float maxDy = segH * 0.085f + 3f;
        float dy = Mathf.Clamp(line[i].y - line[i - 1].y, -maxDy, maxDy);
        line[i] = new Vector3(line[i].x, line[i - 1].y + dy, line[i].z);
      }
      roads.Add(line); roadNames.Add(r.hw);
    }
    for (int ri = 0; ri < roads.Count; ri++) {
      var line = roads[ri];
      for (int i = 0; i + 1 < line.Count; i++) {
        Vector3 p0 = line[i], p1 = line[i + 1];
        Vector3 mid = (p0 + p1) / 2f;
        float segLen = Vector3.Distance(p0, p1);
        float ang = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(p1.y - p0.y,
          Mathf.Max(1f, Vector3.Distance(
            new Vector3(p0.x, 0f, p0.z),
            new Vector3(p1.x, 0f, p1.z)))) * Mathf.Rad2Deg;
        var chunk = SpawnModel(root, "highway_1000",
          mid + Vector3.up * (0.50f + (i % 2) * 0.015f),
          new Vector3(1f, 1f, segLen / 1000f * 1.02f), ang, Color.white);
        if (chunk) {
          chunk.transform.rotation = Quaternion.Euler(pitch, ang, 0f);
          if (DistToCities(mid) < 460f) StripBarriers(chunk);
        }
        if (i > 0) {
          var joint = SpawnModel(root, "road_joint",
            p0 + Vector3.up * 0.52f, new Vector3(2.1f, 1f, 2.1f),
            ang, Color.white);
          if (joint) joint.transform.rotation =
            Quaternion.Euler(pitch, ang, 0f);
        }
        Vector3 side = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f,
                                   -Mathf.Sin(ang * Mathf.Deg2Rad));
        if (DistToCities(mid) > 520f && i % 4 == 2) {
          foreach (int sgn in new[] { 1, -1 }) {
            Vector3 sp = mid + side * sgn * 36.5f;
            sp.y = mid.y;
            if (!SignClear(sp)) continue;
            var shield = SpawnModel(root, "shield", sp,
              Vector3.one * 2.7f, ang + (sgn > 0 ? 180f : 0f),
              Color.white);
            if (shield) {
              SignText(shield.transform, roadNames[ri].Split('·')[0],
                new Vector3(0f, 5.05f, 0f), 0.30f);
              AddSolid(sp, 0.5f);
            }
          }
        }
        if (DistToCities(mid) > 700f && i % 8 == 4) {
          var gantry = SpawnModel(root, "sign_gantry", mid,
            new Vector3(1.85f, 0.85f, 0.85f), ang + 180f, Color.white);
          if (gantry) {
            SignText(gantry.transform, roadNames[ri].Split('·')[0],
              new Vector3(0f, 9.6f, 0f), 0.55f);
            AddSolid(mid + side * 35.15f, 0.5f);
            AddSolid(mid - side * 35.15f, 0.5f);
          }
        }
        if (DistToCities(mid) > 560f && i % 3 == 1) {
          int h = (ri * 37 + i * 17) % 5;
          int sgn = (ri + i) % 2 == 0 ? 1 : -1;
          Vector3 pp = mid + side * sgn * (52f + h * 7f);
          pp.y = GroundHeightAt(pp);
          if (DistToRoads(pp) < 42f) continue;
          string model = h == 0 ? "building_gas" :
            h == 1 ? "building_diner" : h == 2 ? "df_tree" :
            h == 3 ? "billboard" : "rest_stop";
          float sc = model == "df_tree" ? 1.6f : 1.15f;
          var prop = SpawnModel(root, model, pp,
            Vector3.one * sc, ang + (sgn > 0 ? 180f : 0f), Color.white);
          if (prop && model != "df_tree") AddSolid(pp, 7f);
          if (prop && model == "df_tree") AddSolid(pp, 1.2f);
        }
      }
    }
  }
  void BuildCityShells() {
    for (int ci = 0; ci < CityData.Cities.Length; ci++) {
      var c = CityData.Cities[ci];
      var g = new GameObject(c.n);
      g.transform.SetParent(worldRoot, false);
      g.transform.position = cityPos[c.n];
      cityGroups.Add(g); cityBuilt.Add(false);
      if (Vector3.Distance(cityPos[c.n], cityPos["New York City"]) < 2600f)
        BuildCity(ci);
    }
  }
  void BuildCity(int ci) {
    if (cityBuilt[ci]) return;
    cityBuilt[ci] = true;
    var c = CityData.Cities[ci];
    Vector3 p = cityPos[c.n];
    Transform t = cityGroups[ci].transform;
    SpawnModel(t, "city_grid", p, Vector3.one, 0f, Color.white);
    float[] blocks = { -90f, -30f, 30f, 90f };
    int lot = 0;
    foreach (float bx in blocks)
    foreach (float bz in blocks)
    foreach (float oz in new[] { -8f, 8f }) {
      lot++;
      Vector3 bp = p + new Vector3(bx, 0.26f, bz + oz);
      if (DistToRoads(bp) < 48f) continue;
      int pick = (lot * 7 + ci * 3) % 10;
      if (pick == 4) {
        SpawnModel(t, "df_parking", bp, new Vector3(0.83f, 1f, 0.67f),
          0f, Color.white);
        var parked = BuildCar(new Color(0.25f, 0.55f, 0.75f), false, lot % 7);
        parked.transform.SetParent(t, false);
        parked.transform.position = bp + new Vector3(-6f, 0.34f, 0f);
        parked.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        AddSolid(parked.transform.position, 2.6f);
        continue;
      }
      string model = pick % 3 == 1
        ? "kb_" + "abcdefghijklmn"[(lot * 3 + ci) % 14]
        : "df_block_" + "abcdefgh"[lot % 8];
      float hy = c.pop >= 2.2f ? 1.8f : c.pop >= 0.9f ? 1.3f : 1f;
      var b = SpawnModel(t, model, bp, new Vector3(0.82f, hy, 0.82f),
        oz < 0f ? 180f : 0f, Color.white, true);
      if (b) AddSolid(bp, 11f);
    }
    for (int i = 0; i < 10; i++) {
      float ang = i * 36f + ci * 11f;
      Vector3 tp = p + new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * 150f,
        0.3f, Mathf.Cos(ang * Mathf.Deg2Rad) * 150f);
      if (DistToRoads(tp) < 42f) continue;
      var tree = SpawnModel(t, i % 3 == 0 ? "pine" : "df_tree", tp,
        Vector3.one * 1.5f, ang, Color.white);
      if (tree) AddSolid(tp, 1.2f);
    }
    for (int i = 0; i < 6; i++) {
      Vector3 home = p + new Vector3(-75f + i * 30f, 0.34f,
                                     i % 2 == 0 ? 14f : -14f);
      if (DistToRoads(home) < 36f) continue;
      var ped = SpawnModel(t, "passenger", home, Vector3.one * 1.15f,
        i * 60f, Color.white);
      if (ped) { peds.Add(ped.transform); pedHome.Add(home); }
    }
    var flag = SpawnModel(t, "flag", p + new Vector3(132f, 0.3f, 132f),
      Vector3.one * 1.4f, 0f, Color.white);
    if (flag && DistToRoads(flag.transform.position) >= 36f)
      AddSolid(flag.transform.position, 0.8f);
  }
  void BuildLandmarks() {
    var spots = new Dictionary<string, string> {
      { "New York City", "landmark_liberty" },
      { "Chicago", "landmark_willis" },
      { "Los Angeles", "landmark_hollywood" },
      { "San Francisco", "landmark_goldengate" },
      { "Seattle", "landmark_needle" },
      { "Las Vegas", "landmark_strat" },
      { "Washington", "landmark_washmon" },
      { "St. Louis", "landmark_arch" },
      { "Dallas", "landmark_reunion" },
      { "Denver", "landmark_denver" },
      { "Miami", "landmark_miami" },
      { "Atlanta", "landmark_boa" },
    };
    foreach (var kv in spots) {
      if (!cityPos.ContainsKey(kv.Key)) continue;
      Vector3 p = cityPos[kv.Key] + new Vector3(260f, 0f, 260f);
      if (DistToRoads(p) < 60f) p = cityPos[kv.Key] +
        new Vector3(-260f, 0f, 260f);
      var lm = SpawnModel(worldRoot, kv.Value, p,
        Vector3.one * 1.25f, 0f, Color.white, true);
      if (lm) AddSolid(p, 14f);
    }
  }
  void BuildScatter() {
    for (int i = 0; i < 26; i++) {
      Vector3 p = cityPos["New York City"] + new Vector3(
        -2600f + i * 210f, 260f + (i % 5) * 45f, -1800f + (i % 7) * 520f);
      var cloud = SpawnModel(worldRoot, "cloud", p,
        Vector3.one * (2.2f + (i % 4) * 0.5f), i * 23f, Color.white);
      if (cloud) clouds.Add(cloud.transform);
    }
  }
  void BuildBeacon() {
    beacon = SpawnModel(worldRoot, "beacon", Vector3.zero,
      new Vector3(1.6f, 3.2f, 1.6f), 0f, Color.white);
    UpdateBeacon();
  }
  void UpdateBeacon() {
    if (!beacon) return;
    Vector3 p = cityPos[tour[Mathf.Min(legIndex, tour.Length - 1)]];
    beacon.transform.position = p + Vector3.up * 2f;
  }

  GameObject BuildCar(Color body, bool isTaxi, int variant = 0) {
    var car = new GameObject(isTaxi ? "Max Roadster" : "Traffic");
    string[] variants = { "car_sedan", "car_suv", "car_pickup",
      "car_van", "car_hatch", "car_truck", "car_bus" };
    float[,] wheelXZ = { {0.854f,1.59f}, {0.916f,1.61f}, {0.856f,1.73f},
      {0.914f,1.75f}, {0.837f,1.49f}, {1.0f,2.2f}, {1.042f,2.21f} };
    int vi = ((variant % 7) + 7) % 7;
    var bodyRoot = new GameObject("BodyRoot");
    bodyRoot.transform.SetParent(car.transform, false);
    SpawnModel(bodyRoot.transform,
      isTaxi ? "car_hatch" : variants[vi], Vector3.zero,
      Vector3.one, 0f, body, true);
    SpawnModel(bodyRoot.transform, "car_detail", Vector3.zero,
      Vector3.one, 0f, body);
    if (isTaxi) bodyRoot.transform.localScale =
      new Vector3(1.28f, 0.80f, 1.18f); // next42 low wide roadster
    float wx = isTaxi ? 1.08f : wheelXZ[vi, 0];
    float wz = isTaxi ? 1.76f : wheelXZ[vi, 1];
    float ws = isTaxi ? 1.20f : (vi >= 5 ? 1.22f : 1f);
    string[] names = { "WheelFL", "WheelFR", "WheelRL", "WheelRR" };
    Vector3[] pos = { new Vector3(-wx, 0.384f * ws, wz),
      new Vector3(wx, 0.384f * ws, wz),
      new Vector3(-wx, 0.384f * ws, -wz),
      new Vector3(wx, 0.384f * ws, -wz) };
    for (int i = 0; i < 4; i++) {
      var wheel = SpawnModel(car.transform, "wheel", pos[i],
        Vector3.one * ws, 0f, Color.white);
      if (wheel) wheel.name = names[i];
    }
    car.transform.localScale = Vector3.one * (isTaxi ? 1.18f : 1.12f);
    if (!isTaxi) car.AddComponent<TrafficCar>();
    if (isTaxi) {
      var hl = new GameObject("HeadlightBeam");
      hl.transform.SetParent(bodyRoot.transform, false);
      hl.transform.localPosition = new Vector3(0f, 0.95f, 2.7f);
      hl.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
      var spot = hl.AddComponent<Light>();
      spot.type = LightType.Spot; spot.spotAngle = 54f;
      spot.range = 190f; spot.intensity = 0f;
      spot.color = new Color(1f, 0.95f, 0.8f);
    }
    return car;
  }
  void BuildTraffic() {
    Color[] cols = { new Color(0.05f,0.85f,1f), new Color(0.62f,0.15f,1f), new Color(1f,0.85f,0.05f),
      Cream, new Color(0.45f, 0.75f, 0.45f),
      new Color(0.85f, 0.65f, 0.25f), new Color(0.65f, 0.45f, 0.80f) };
    for (int i = 0; i < 38; i++) {
      var car = BuildCar(cols[i % cols.Length], false, i % 7);
      car.transform.SetParent(worldRoot, false);
      var tc = car.GetComponent<TrafficCar>();
      tc.cruise = CityData.MphToUps(52f + (i % 5) * 4f);
      tc.cityY = 0.46f;
      traffic.Add(tc);
      PlaceTraffic(tc, true);
    }
  }
  void PlaceTraffic(TrafficCar tc, bool first = false) {
    Vector3 player = taxiGo ? taxiGo.transform.position
                            : cityPos["New York City"];
    int bestRoad = 0; float bestDist = 1e9f, bestAlong = 0f;
    for (int ri = 0; ri < roads.Count; ri++) {
      var line = roads[ri];
      float along = 0f;
      for (int i = 0; i + 1 < line.Count; i++) {
        float t; Vector3 near;
        float d = SegDist(player, line[i], line[i + 1], out t, out near);
        float seg = Vector3.Distance(line[i], line[i + 1]);
        if (d < bestDist && Random.value < 0.7f) {
          bestDist = d; bestRoad = ri; bestAlong = along + seg * t;
        }
        along += seg;
      }
    }
    var chosen = roads[bestRoad];
    float total = 0f;
    for (int i = 0; i + 1 < chosen.Count; i++)
      total += Vector3.Distance(chosen[i], chosen[i + 1]);
    float start = Mathf.Clamp(bestAlong +
      Random.Range(first ? -900f : 500f, 1500f) *
      (Random.value < 0.5f ? -1f : 1f), 80f, Mathf.Max(90f, total - 80f));
    float dir = Random.value < 0.5f ? 1f : -1f;
    float[] lanes = { 6.25f, 11.75f, 17.25f, 22.75f };
    tc.SetRoute(chosen, start, dir, lanes[Random.Range(0, lanes.Length)]);
  }
  void BuildAudio() {
    clipEngine = Resources.Load<AudioClip>("Audio/engine");
    clipRoad = Resources.Load<AudioClip>("Audio/road");
    clipCrash = Resources.Load<AudioClip>("Audio/crash");
    clipHorn = Resources.Load<AudioClip>("Audio/horn");
    clipDoor = Resources.Load<AudioClip>("Audio/door");
    engineSrc = gameObject.AddComponent<AudioSource>();
    engineSrc.clip = clipEngine; engineSrc.loop = true;
    engineSrc.volume = 0f; engineSrc.playOnAwake = false;
    ambSrc = gameObject.AddComponent<AudioSource>();
    ambSrc.clip = Resources.Load<AudioClip>("Audio/city");
    ambSrc.loop = true; ambSrc.volume = 0.16f;
    ambSrc.playOnAwake = false;
    sfxSrc = gameObject.AddComponent<AudioSource>();
    sfxSrc.playOnAwake = false;
  }
  void PlaySfx(AudioClip clip, float vol) {
    if (!muted && clip && sfxSrc) sfxSrc.PlayOneShot(clip, vol);
  }
  Camera MakeFreshCamera() {
    var old = Camera.main;
    var go = new GameObject("FreshMainCamera");
    go.tag = "MainCamera";
    cam = go.AddComponent<Camera>();
    go.AddComponent<AudioListener>();
    cam.backgroundColor = new Color(0.25f, 0.80f, 1f);
    cam.clearFlags = CameraClearFlags.SolidColor;
    cam.nearClipPlane = 0.15f; cam.farClipPlane = 7000f;
    cam.fieldOfView = 72f; cam.cullingMask = ~0;
    cam.useOcclusionCulling = false;
    cam.renderingPath = RenderingPath.Forward;
    cam.allowHDR = false; cam.allowMSAA = false;
    cam.enabled = true;
    if (old && old != cam) {
      old.enabled = false; old.gameObject.tag = "Untagged";
      Destroy(old.gameObject);
    }
    return cam;
  }
  void Start() {
    var preview = GameObject.Find("EditorPreview");
    if (preview) Destroy(preview);
    Random.InitState(111403);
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
    foreach (var c in CityData.Cities)
      cityPos[c.n] = CityData.Proj(c.lat, c.lon);
    sun = new GameObject("SunsetSun").AddComponent<Light>();
    sun.type = LightType.Directional;
    sun.intensity = 1.65f;
    sun.color = new Color(1f, 0.98f, 0.92f);
    sun.transform.rotation = Quaternion.Euler(34f, -52f, 0f);
    sun.shadows = LightShadows.Hard;
    sun.shadowStrength = 0.22f;
    RenderSettings.ambientMode =
      UnityEngine.Rendering.AmbientMode.Trilight;
    RenderSettings.ambientSkyColor = new Color(0.45f, 0.85f, 1f);
    RenderSettings.ambientEquatorColor = new Color(0.75f, 0.55f, 1f);
    RenderSettings.ambientGroundColor = new Color(0.35f, 0.85f, 0.45f);
    RenderSettings.ambientIntensity = 1.05f;
    RenderSettings.fog = true;
    RenderSettings.fogMode = FogMode.Linear;
    RenderSettings.fogStartDistance = 2800f;
    RenderSettings.fogEndDistance = 6500f;
    RenderSettings.fogColor = new Color(0.55f, 0.88f, 1f);
    MakeFreshCamera();
    BuildWorld();
    taxiGo = BuildCar(new Color(0.96f, 0.06f, 0.32f), true); // next42 magenta-red
    Vector3 nyc = cityPos["New York City"];
    Vector3 philly = cityPos["Philadelphia"];
    Vector3 dir = (philly - nyc); dir.y = 0f; dir.Normalize();
    Vector3 right = new Vector3(dir.z, 0f, -dir.x);
    taxiGo.transform.position = nyc + dir * 170f + right * 14.5f +
      Vector3.up * 0.46f;
    taxiGo.transform.rotation = Quaternion.Euler(0f,
      Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
    taxi = taxiGo.AddComponent<TaxiController>();
    taxi.collideFn = ResolveCollision;
    taxi.groundFn = GroundHeightAt;
    taxi.headlight = taxiGo.GetComponentInChildren<Light>();
    taxi.canDrive = false;
    TrafficCar.player = taxiGo.transform;
    chase = cam.gameObject.AddComponent<ChaseCamera>();
    chase.target = taxiGo.transform;
    chase.resolveFn = ResolveCamera;
    chase.groundFn = GroundHeightAt;
    chase.SnapBehind();
    BuildTraffic();
    BuildAudio();
    BuildUi();
    ShowToast("First stamp: Philadelphia");
  }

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
    rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot;
    rt.anchoredPosition = pos; rt.sizeDelta = size;
    return t;
  }
  GameObject MakePanel(Transform parent, Vector2 anchor, Vector2 pivot,
      Vector2 pos, Vector2 size, Color color) {
    var g = new GameObject("Panel");
    g.transform.SetParent(parent, false);
    var img = g.AddComponent<Image>();
    img.color = color; img.raycastTarget = false;
    var rt = g.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot;
    rt.anchoredPosition = pos; rt.sizeDelta = size;
    return g;
  }
  GameObject MakeButton(Transform parent, string label, Vector2 anchor,
      Vector2 pivot, Vector2 pos, Vector2 size, Color bg, Color fg,
      System.Action onClick, int fontSize = 34) {
    var g = new GameObject("Button " + label);
    g.transform.SetParent(parent, false);
    var img = g.AddComponent<Image>(); img.color = bg;
    var btn = g.AddComponent<Button>();
    btn.targetGraphic = img;
    if (onClick != null) btn.onClick.AddListener(() => onClick());
    var rt = g.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot;
    rt.anchoredPosition = pos; rt.sizeDelta = size;
    MakeText(g.transform, label, new Vector2(0.5f, 0.5f),
      new Vector2(0.5f, 0.5f), Vector2.zero, size,
      TextAnchor.MiddleCenter, fontSize, fg);
    return g;
  }
  void MakeHold(Transform parent, string label, Vector2 anchor,
      Vector2 pivot, Vector2 pos, Vector2 size, Color bg,
      System.Action<bool> set) {
    var g = MakeButton(parent, label, anchor, pivot, pos, size, bg,
      Cream, null, 38);
    var hold = g.AddComponent<HoldButton>();
    hold.onHold = set;
  }
  void BuildUi() {
    if (!FindObjectOfType<EventSystem>()) {
      var es = new GameObject("EventSystem");
      es.AddComponent<EventSystem>();
      es.AddComponent<StandaloneInputModule>();
    }
    var canvasGo = new GameObject("Canvas");
    var canvas = canvasGo.AddComponent<Canvas>();
    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
    var scaler = canvasGo.AddComponent<CanvasScaler>();
    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
    scaler.referenceResolution = new Vector2(1920f, 1080f);
    scaler.matchWidthOrHeight = 0.5f;
    canvasGo.AddComponent<GraphicRaycaster>();
    Transform root = canvasGo.transform;

    hudRoot = new GameObject("Hud");
    hudRoot.transform.SetParent(root, false);
    var hudRt = hudRoot.AddComponent<RectTransform>();
    hudRt.anchorMin = Vector2.zero; hudRt.anchorMax = Vector2.one;
    hudRt.offsetMin = hudRt.offsetMax = Vector2.zero;
    MakePanel(hudRoot.transform, new Vector2(0f, 1f),
      new Vector2(0f, 1f), new Vector2(24f, -24f),
      new Vector2(680f, 104f), new Color(0.08f, 0.06f, 0.38f, 0.94f)); // next42 HUD
    arrowRt = MakeText(hudRoot.transform, "➤", new Vector2(0.5f, 1f),
      new Vector2(0.5f, 0.5f), new Vector2(76f, -76f),
      new Vector2(70f, 70f), TextAnchor.MiddleCenter, 52, Coral)
      .GetComponent<RectTransform>();
    destText = MakeText(hudRoot.transform, "Philadelphia",
      new Vector2(0f, 1f), new Vector2(0f, 0.5f),
      new Vector2(130f, -76f), new Vector2(560f, 84f),
      TextAnchor.MiddleLeft, 42, Cream);
    MakePanel(hudRoot.transform, new Vector2(1f, 1f),
      new Vector2(1f, 1f), new Vector2(-24f, -140f),
      new Vector2(360f, 92f), Coral);
    stampText = MakeText(hudRoot.transform, "ROUTE STAMPS 0/16  ★ 0",
      new Vector2(1f, 1f), new Vector2(1f, 0.5f),
      new Vector2(-44f, -186f), new Vector2(330f, 84f),
      TextAnchor.MiddleRight, 32, Cream);
    clockText = MakeText(hudRoot.transform, "5:20 PM",
      new Vector2(0f, 1f), new Vector2(0f, 0.5f),
      new Vector2(44f, -168f), new Vector2(220f, 54f),
      TextAnchor.MiddleLeft, 30, Ink);
    MakeButton(hudRoot.transform, "MAP", new Vector2(1f, 1f),
      new Vector2(1f, 1f), new Vector2(-24f, -24f),
      new Vector2(150f, 84f), Coral, Cream, ToggleMap, 34);
    MakeButton(hudRoot.transform, "II", new Vector2(1f, 1f),
      new Vector2(1f, 1f), new Vector2(-190f, -24f),
      new Vector2(90f, 84f), Teal, Cream, TogglePause, 34);
    MakeButton(hudRoot.transform, "SOUND", new Vector2(1f, 1f),
      new Vector2(1f, 1f), new Vector2(-296f, -24f),
      new Vector2(150f, 84f), Teal, Cream, ToggleMute, 28);
    MakePanel(hudRoot.transform, new Vector2(0.5f, 1f),
      new Vector2(0.5f, 1f), new Vector2(0f, -24f),
      new Vector2(300f, 104f), new Color(0.08f, 0.06f, 0.38f, 0.92f));
    speedText = MakeText(hudRoot.transform, "0 MPH",
      new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
      new Vector2(0f, -76f), new Vector2(300f, 80f),
      TextAnchor.MiddleCenter, 54, Cream);
    toastText = MakeText(hudRoot.transform, "",
      new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f),
      Vector2.zero, new Vector2(1100f, 90f),
      TextAnchor.MiddleCenter, 48, Cream);
    MakeHold(hudRoot.transform, "◀", new Vector2(0f, 0f),
      new Vector2(0f, 0f), new Vector2(28f, 28f),
      new Vector2(190f, 190f), new Color(0.08f, 0.06f, 0.38f, 0.92f),
      v => taxi.leftHeld = v);
    MakeHold(hudRoot.transform, "▶", new Vector2(0f, 0f),
      new Vector2(0f, 0f), new Vector2(238f, 28f),
      new Vector2(190f, 190f), new Color(0.08f, 0.06f, 0.38f, 0.92f),
      v => taxi.rightHeld = v);
    MakeHold(hudRoot.transform, "GAS", new Vector2(1f, 0f),
      new Vector2(1f, 0f), new Vector2(-28f, 28f),
      new Vector2(210f, 250f), new Color(0.96f, 0.10f, 0.55f, 0.95f),
      v => taxi.gasHeld = v);
    MakeHold(hudRoot.transform, "BRAKE", new Vector2(1f, 0f),
      new Vector2(1f, 0f), new Vector2(-258f, 28f),
      new Vector2(190f, 190f), new Color(0.10f, 0.16f, 0.20f, 0.92f),
      v => taxi.brakeHeld = v);
    MakeHold(hudRoot.transform, "BOOST", new Vector2(1f, 0f),
      new Vector2(1f, 0f), new Vector2(-258f, 238f),
      new Vector2(190f, 120f), new Color(0.05f, 0.85f, 1f, 0.95f),
      v => taxi.boostOn = v);
    MakeHold(hudRoot.transform, "DRIFT", new Vector2(0f, 0f),
      new Vector2(0f, 0f), new Vector2(28f, 238f),
      new Vector2(190f, 120f), new Color(0.10f, 0.16f, 0.20f, 0.88f),
      v => taxi.driftHeld = v);
    hudRoot.SetActive(false);

    BuildMap(root);
    BuildPause(root);
    BuildStart(root);
  }
  void BuildStart(Transform root) {
    startRoot = new GameObject("Start");
    startRoot.transform.SetParent(root, false);
    var rt = startRoot.AddComponent<RectTransform>();
    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
    rt.offsetMin = rt.offsetMax = Vector2.zero;
    MakePanel(startRoot.transform, new Vector2(0.5f, 0.5f),
      new Vector2(0.5f, 0.5f), Vector2.zero,
      new Vector2(1920f, 1080f), new Color(0.05f, 0.04f, 0.30f, 0.97f)); // next42 start
    MakeText(startRoot.transform, "MAX ★ NEON COAST", new Vector2(0.28f, 0.82f),
      new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 90f),
      TextAnchor.MiddleLeft, 44, new Color(0.05f,0.90f,1f));
    MakeText(startRoot.transform, "ROAD TRIP\nUSA",
      new Vector2(0.28f, 0.64f), new Vector2(0.5f, 0.5f), Vector2.zero,
      new Vector2(900f, 260f), TextAnchor.MiddleLeft, 118, Cream);
    MakeText(startRoot.transform,
      "Collect a postcard stamp in every tour city.\n" +
      "New York → Philadelphia → Washington → … → Los Angeles → home.",
      new Vector2(0.28f, 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero,
      new Vector2(850f, 150f), TextAnchor.MiddleLeft, 38, Cream);
    MakeButton(startRoot.transform, "START ENGINE", new Vector2(0.20f, 0.28f),
      new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(430f, 130f),
      Coral, Cream, StartDriving, 56);
    MakeText(startRoot.transform,
      "WASD / arrows or big touch pedals  •  Shift boost  •  Space drift  •  M map",
      new Vector2(0.28f, 0.16f), new Vector2(0.5f, 0.5f), Vector2.zero,
      new Vector2(1400f, 70f), TextAnchor.MiddleLeft, 30, Cream);
    MakeText(startRoot.transform, "by Max Tempelman @max_111403",
      new Vector2(0.28f, 0.08f), new Vector2(0.5f, 0.5f), Vector2.zero,
      new Vector2(900f, 60f), TextAnchor.MiddleLeft, 28, new Color(0.05f,0.90f,1f));
  }
  void BuildPause(Transform root) {
    pauseRoot = new GameObject("Pause");
    pauseRoot.transform.SetParent(root, false);
    var rt = pauseRoot.AddComponent<RectTransform>();
    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
    rt.offsetMin = rt.offsetMax = Vector2.zero;
    MakePanel(pauseRoot.transform, new Vector2(0.5f, 0.5f),
      new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 560f),
      Teal);
    MakeText(pauseRoot.transform, "PIT STOP", new Vector2(0.5f, 0.68f),
      new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 90f),
      TextAnchor.MiddleCenter, 58, Cream);
    MakeButton(pauseRoot.transform, "KEEP DRIVING",
      new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero,
      new Vector2(460f, 110f), Coral, Cream, TogglePause, 38);
    MakeButton(pauseRoot.transform, "BACK TO ROAD",
      new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.5f), Vector2.zero,
      new Vector2(460f, 110f), Teal, Cream, ResetToRoad, 38);
    pauseRoot.SetActive(false);
  }
  Vector2 MapPoint(Vector3 p) {
    return new Vector2(p.x * 0.011f, p.z * 0.011f);
  }
  void BuildMap(Transform root) {
    mapRoot = new GameObject("Map");
    mapRoot.transform.SetParent(root, false);
    var rt = mapRoot.AddComponent<RectTransform>();
    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
    rt.offsetMin = rt.offsetMax = Vector2.zero;
    MakePanel(mapRoot.transform, new Vector2(0.5f, 0.5f),
      new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 900f),
      new Color(0.05f, 0.04f, 0.30f, 0.98f));
    MakeText(mapRoot.transform, "NEON ATLAS",
      new Vector2(0.5f, 0.92f), new Vector2(0.5f, 0.5f), Vector2.zero,
      new Vector2(800f, 80f), TextAnchor.MiddleCenter, 52, Cream);
    foreach (var r in CityData.Roads) {
      if (!cityPos.ContainsKey(r.a) || !cityPos.ContainsKey(r.b)) continue;
      Vector2 a = MapPoint(cityPos[r.a]), b = MapPoint(cityPos[r.b]);
      Vector2 mid = (a + b) / 2f;
      float len = Vector2.Distance(a, b);
      var line = MakePanel(mapRoot.transform, new Vector2(0.5f, 0.5f),
        new Vector2(0.5f, 0.5f), mid, new Vector2(len, 4f),
        new Color(0.05f, 0.90f, 1f, 0.95f));
      line.GetComponent<RectTransform>().localRotation =
        Quaternion.Euler(0f, 0f,
          Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
    }
    foreach (var c in CityData.Cities) {
      if (c.pop < 0.9f) continue;
      MakePanel(mapRoot.transform, new Vector2(0.5f, 0.5f),
        new Vector2(0.5f, 0.5f), MapPoint(cityPos[c.n]),
        new Vector2(15f, 15f), Coral);
      MakeText(mapRoot.transform, c.n, new Vector2(0.5f, 0.5f),
        new Vector2(0.5f, 0.5f), MapPoint(cityPos[c.n]) +
        new Vector2(0f, 24f), new Vector2(220f, 36f),
        TextAnchor.MiddleCenter, 22, Cream);
    }
    mapPlayer = MakePanel(mapRoot.transform, new Vector2(0.5f, 0.5f),
      new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f),
      Coral).GetComponent<RectTransform>();
    MakeButton(mapRoot.transform, "CLOSE", new Vector2(0.5f, 0.08f),
      new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(340f, 100f),
      Coral, Cream, ToggleMap, 40);
    mapRoot.SetActive(false);
  }

  void StartDriving() {
    started = true;
    startRoot.SetActive(false);
    hudRoot.SetActive(true);
    taxi.canDrive = true;
    PlaySfx(clipDoor, 0.7f);
    if (!muted) {
      if (clipEngine && !engineSrc.isPlaying) engineSrc.Play();
      if (ambSrc.clip && !ambSrc.isPlaying) ambSrc.Play();
    }
    ShowToast("First stamp: Philadelphia");
  }
  void TogglePause() {
    if (!started) return;
    paused = !paused;
    pauseRoot.SetActive(paused);
    taxi.canDrive = !paused && !mapOpen;
    Time.timeScale = paused ? 0f : 1f;
  }
  void ToggleMap() {
    if (!started) return;
    mapOpen = !mapOpen;
    mapRoot.SetActive(mapOpen);
    taxi.canDrive = !mapOpen && !paused;
  }
  void ToggleMute() {
    muted = !muted;
    AudioListener.volume = muted ? 0f : 1f;
    ShowToast(muted ? "Sound off" : "Sound on");
  }
  void ResetToRoad() {
    float best = 1e9f; Vector3 bestPos = taxiGo.transform.position;
    float bestYaw = taxiGo.transform.eulerAngles.y;
    foreach (var line in roads)
      for (int i = 0; i + 1 < line.Count; i++) {
        float t; Vector3 near;
        float d = SegDist(taxiGo.transform.position, line[i],
          line[i + 1], out t, out near);
        if (d < best) {
          best = d;
          Vector3 dir = line[i + 1] - line[i]; dir.y = 0f;
          dir.Normalize();
          Vector3 right = new Vector3(dir.z, 0f, -dir.x);
          bestPos = near + right * 14.5f + Vector3.up * 0.46f;
          bestYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }
      }
    taxi.ResetTo(bestPos, bestYaw);
    if (paused) TogglePause();
    ShowToast("Back on the highway");
  }
  void ShowToast(string s) {
    if (toastText) toastText.text = s;
    toastT = 3.2f;
  }
  void Update() {
    float dt = Mathf.Min(Time.deltaTime, 0.05f);
    if (Input.GetKeyDown(KeyCode.M)) ToggleMap();
    if (Input.GetKeyDown(KeyCode.Escape) ||
        Input.GetKeyDown(KeyCode.P)) TogglePause();
    if (Input.GetKeyDown(KeyCode.R) && started) ResetToRoad();
    if (Input.GetKeyDown(KeyCode.H)) PlaySfx(clipHorn, 0.8f);
    if (!started || paused) return;
    clockMin = (clockMin + dt) % 1440f; // 1 real sec = 1 game min
    legTime += dt;
    if (toastT > 0f) {
      toastT -= dt;
      if (toastT <= 0f && toastText) toastText.text = "";
    }
    UpdateSky();
    UpdateTaxiState(dt);
    UpdateTour();
    trafficT -= dt;
    if (trafficT <= 0f) {
      trafficT = 0.7f;
      foreach (var tc in traffic)
        if (tc.NeedsRespawn(taxiGo.transform.position)) PlaceTraffic(tc);
    }
    for (int i = 0; i < peds.Count; i++) {
      if (!peds[i]) continue;
      float ph = Time.time * 0.55f + i * 1.7f;
      peds[i].position = pedHome[i] +
        new Vector3(Mathf.Sin(ph) * 18f, 0f, Mathf.Cos(ph * 0.7f) * 3f);
      peds[i].rotation = Quaternion.Euler(0f,
        Mathf.Cos(ph) >= 0f ? 90f : -90f, 0f);
    }
    foreach (var cloud in clouds) {
      if (!cloud) continue;
      cloud.position += Vector3.right * dt * 3f;
      if (cloud.position.x > cityPos["New York City"].x + 3200f)
        cloud.position -= Vector3.right * 6400f;
    }
    if (beacon) {
      beacon.transform.Rotate(0f, 55f * dt, 0f);
      float s = 1.6f + Mathf.Sin(Time.time * 3f) * 0.18f;
      beacon.transform.localScale = new Vector3(s, 3.2f, s);
    }
    cullT -= dt;
    if (cullT <= 0f) {
      cullT = 0.8f;
      Vector3 p = taxiGo.transform.position;
      for (int i = 0; i < CityData.Cities.Length; i++) {
        float d = Vector3.Distance(p, cityPos[CityData.Cities[i].n]);
        if (d < 3200f) BuildCity(i);
        cityGroups[i].SetActive(d < 5200f);
      }
    }
    hudT -= dt;
    if (hudT <= 0f) { hudT = 0.12f; UpdateHud(); }
    UpdateAudio();
  }
  void UpdateSky() {
    float h = clockMin / 60f;
    float day = Smooth01(5.5f, 8f, h) * (1f - Smooth01(18.5f, 21f, h));
    float dusk = Mathf.Clamp01(1f - Mathf.Abs(h - 18f) / 2.2f);
    sun.intensity = 0.35f + day * 1.15f;
    sun.color = Color.Lerp(new Color(1f, 0.62f, 0.42f),
      new Color(1f, 0.90f, 0.76f), day);
    sun.transform.rotation = Quaternion.Euler(
      Mathf.Lerp(8f, 52f, day), -52f + h * 2f, 0f);
    cam.backgroundColor = Color.Lerp(new Color(0.08f, 0.14f, 0.30f),
      Color.Lerp(new Color(0.20f, 0.78f, 1f),
        new Color(1f, 0.35f, 0.85f), dusk),
      Mathf.Max(day, 0.25f));
    RenderSettings.fogColor = cam.backgroundColor;
    if (taxi && taxi.headlight)
      taxi.headlight.intensity = day < 0.45f ? 1.6f : 0f;
  }
  void UpdateTaxiState(float dt) {
    Vector3 p = taxiGo.transform.position;
    float rd = DistToRoads(p);
    taxi.offroad = rd > 31f && DistToCities(p) > 450f;
    taxi.boostOn = taxi.boostOn ||
      Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    // lane keep on the divided deck, steer input overrides
    taxi.laneAssistDegPerSec = 0f;
    if (rd < 30f && DistToCities(p) > 300f) {
      float best = 1e9f; Vector3 aim = p;
      foreach (var line in roads)
        for (int i = 0; i + 1 < line.Count; i++) {
          float t; Vector3 near;
          float d = SegDist(p, line[i], line[i + 1], out t, out near);
          if (d >= best) continue;
          Vector3 dir = line[i + 1] - line[i]; dir.y = 0f;
          if (dir.sqrMagnitude < 1f) continue;
          dir.Normalize();
          if (Vector3.Dot(dir, taxiGo.transform.forward) < 0f) dir = -dir;
          Vector3 right = new Vector3(dir.z, 0f, -dir.x);
          best = d;
          aim = near + dir * 240f + right * 14.5f;
        }
      Vector3 to = aim - p; to.y = 0f;
      if (to.sqrMagnitude > 1f) {
        float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float diff = Mathf.DeltaAngle(
          taxiGo.transform.eulerAngles.y, want);
        taxi.laneAssistDegPerSec = Mathf.Clamp(diff * 1.4f, -22f, 22f);
      }
    }
    crashCooldown -= dt;
    if (taxi.lastImpact > 8f && crashCooldown <= 0f) {
      crashCooldown = 1.2f;
      damage = Mathf.Min(100f, damage +
        Mathf.Clamp(taxi.lastImpact * 0.35f, 1f, 12f));
      PlaySfx(clipCrash, 0.8f);
      if (chase) chase.Shake(0.35f);
      ShowToast("Careful! Damage " + Mathf.RoundToInt(damage) + "%");
    }
    taxi.lastImpact = 0f;
  }
  void UpdateTour() {
    if (legIndex >= tour.Length) return;
    Vector3 target = cityPos[tour[legIndex]];
    Vector3 d = taxiGo.transform.position - target; d.y = 0f;
    if (d.magnitude > 240f) return;
    stamps++;
    int legStars = damage < 8f && legTime < 210f ? 3 :
      damage < 25f ? 2 : 1;
    stars += legStars;
    PlaySfx(clipDoor, 0.9f);
    legIndex++;
    legTime = 0f; damage = 0f;
    if (legIndex >= tour.Length) {
      ShowToast("TOUR COMPLETE! " + stamps + " stamps, " +
        stars + " stars");
      legIndex = 0; stamps = 0;
    } else {
      ShowToast("Stamp collected: " + tour[legIndex - 1] +
        "  +" + legStars + " stars");
    }
    UpdateBeacon();
    UpdateHud();
  }
  void UpdateHud() {
    if (!destText) return;
    string target = tour[Mathf.Min(legIndex, tour.Length - 1)];
    Vector3 to = cityPos[target] - taxiGo.transform.position;
    to.y = 0f;
    float miles = to.magnitude / CityData.UnitsPerMile;
    destText.text = target + "  •  " + Mathf.RoundToInt(miles) + " mi";
    stampText.text = "STAMPS " + stamps + "/" + tour.Length +
      "  ★ " + stars;
    speedText.text = Mathf.RoundToInt(taxi.Mph) + " MPH";
    int hh = Mathf.FloorToInt(clockMin / 60f);
    int mm = Mathf.FloorToInt(clockMin % 60f);
    string ap = hh >= 12 ? "PM" : "AM";
    int h12 = hh % 12; if (h12 == 0) h12 = 12;
    clockText.text = h12 + ":" + mm.ToString("00") + " " + ap;
    float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
    float diff = Mathf.DeltaAngle(taxiGo.transform.eulerAngles.y, want);
    if (arrowRt) arrowRt.localRotation =
      Quaternion.Euler(0f, 0f, -diff - 90f);
    if (mapPlayer) mapPlayer.anchoredPosition =
      MapPoint(taxiGo.transform.position);
  }
  void UpdateAudio() {
    if (muted) return;
    if (engineSrc && clipEngine) {
      engineSrc.pitch = 0.75f + taxi.rpm01 * 0.9f;
      engineSrc.volume = started ? 0.10f + taxi.rpm01 * 0.16f : 0f;
    }
    if (ambSrc && ambSrc.clip)
      ambSrc.volume = taxi.Mph > 45f ? 0.05f : 0.15f;
  }
}
public class HoldButton : MonoBehaviour, IPointerDownHandler,
    IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler {
  public System.Action<bool> onHold;
  readonly System.Collections.Generic.HashSet<int> pointers =
    new System.Collections.Generic.HashSet<int>();
  void Set(bool v) { if (onHold != null) onHold(v); }
  public void OnPointerDown(PointerEventData e) {
    pointers.Add(e.pointerId); Set(true);
  }
  public void OnPointerUp(PointerEventData e) {
    pointers.Remove(e.pointerId);
    if (pointers.Count == 0) Set(false);
  }
  public void OnPointerEnter(PointerEventData e) {
    if (e.pointerId < 0) return;
    if (Input.GetMouseButton(0) || e.pointerId >= 0) {
      // slide-on presses only while a finger is already down;
      // pointer enter alone from hover must not drive the car
      if (pointers.Count > 0) { pointers.Add(e.pointerId); Set(true); }
    }
  }
  public void OnPointerExit(PointerEventData e) {
    pointers.Remove(e.pointerId);
    if (pointers.Count == 0) Set(false);
  }
  void OnDisable() { pointers.Clear(); Set(false); }
}
public class Billboard : MonoBehaviour {
  void LateUpdate() {
    var c = Camera.main;
    if (!c) return;
    Vector3 d = transform.position - c.transform.position;
    if (d.sqrMagnitude < 0.01f) return;
    transform.rotation = Quaternion.LookRotation(d);
  }
}
