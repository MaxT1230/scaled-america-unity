using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// next29 IMPORT ENTIRE GOOGLE SITES VERSION (Max): all UI/features/
// world/systems from scaled-america-road-trip-sites.html, bigger
// (34u/mile, 1min=1hr, BIG highways, models, real sounds).
// Systems: states/cities collected, career goals, postcards,
// passenger personalities + chat, road-trip events, regional
// weather + storms/radar, seasons, rush surge, tolls/EZPass,
// style (paint/underglow/horn), garage vehicles buy/switch,
// cargo, landmark tour, ghost race best, walk mode, island
// portals, Canada/Mexico passport, delivery empire, Route 66,
// famous drives, photo rally, daily challenge, dispatch,
// construction cones, gas prices, save code, tutorial.
// Standing: no cockpit/crash cam/MAX+/near-miss/ding/static,
// police OFF (cruiser is just a buyable car, like Sites).
public partial class GameBootstrap {
  // --- persistent collection state ---
  readonly HashSet<string> statesGot = new HashSet<string>();
  readonly HashSet<string> citiesVisited = new HashSet<string>();
  readonly List<string> postcards = new List<string>();
  readonly HashSet<string> photoRally = new HashSet<string>();
  int passportStamps, empireLevel;
  float empireAcc, sitesTickT, eventT = 45f, stormT;
  string weatherNow = "☀ CLEAR";
  int seasonIdx; // 0 spring 1 summer 2 fall 3 winter
  static readonly string[] SeasonNames =
    { "🌸 SPRING", "☀ SUMMER", "🍂 FALL", "❄ WINTER" };
  bool ezPass;
  int paintIdx, vehicleIdx;
  readonly HashSet<int> vehiclesOwned = new HashSet<int> { 0 };
  GameObject underglow;
  // vehicle table mirrors Sites VEHICLES
  static readonly string[] VehNames = { "NYC Yellow Cab",
    "Police Cruiser", "Stretch Limo", "RV Camper", "Sports Car",
    "Monster Truck" };
  static readonly int[] VehPrice = { 0, 400, 650, 550, 900, 1200 };
  static readonly float[] VehMax = { 1f, 1.14f, 0.97f, 0.86f, 1.32f, 1.06f };
  static readonly float[] VehAccel = { 1f, 1.12f, 0.82f, 0.78f, 1.38f, 1.02f };
  static readonly string[] VehModel = { "taxi_body", "car_sedan",
    "car_sedan", "car_van", "car_hatch", "car_pickup" };
  static readonly Color[] PaintCols = {
    new Color(1f, 0.78f, 0.05f), new Color(0.85f, 0.12f, 0.12f),
    new Color(0.10f, 0.30f, 0.85f), new Color(0.10f, 0.65f, 0.35f),
    new Color(0.95f, 0.45f, 0.75f), new Color(0.08f, 0.08f, 0.10f),
    Color.white, new Color(0.55f, 0.25f, 0.85f) };
  static readonly string[] PassengerLines = {
    "“Airport run? No — just drive, I love this city.”",
    "“You know a shortcut? Everyone says that.”",
    "“I moved here for the pizza. Worth it.”",
    "“Slow down near the bridge, I want a photo!”",
    "“My grandma drove a cab in the 70s.”",
    "“Wake me when we cross a state line.”",
    "“Best cab in America, calling it now.”",
    "“I tip extra for smooth turns.”" };
  static readonly string[] EventLines = {
    "🎉 Street festival ahead — crowds on the sidewalks!",
    "🚧 Construction zone reported on the interstate.",
    "⚾ Ballgame letting out — expect traffic!",
    "🌈 Rainbow over the highway. Postcard moment!",
    "🦅 Bald eagle spotted by the river!",
    "🎆 Fireworks tonight over the city!",
    "🚂 Train crossing ahead — watch the signals.",
    "🏁 Car meet at the rest stop!" };
  int tourIdx, r66Idx, dailyCity = -1;
  float ghostBest, coastStartT = -1f;
  bool walkMode;
  GameObject walker;
  float walkYaw;
  bool inCanada, inMexico;
  float tollCooldown;
  readonly List<Vector3> tollPoints = new List<Vector3>();

  void InitSitesSystems() {
    foreach (var s in PlayerPrefs.GetString("sart_states", "")
             .Split(',')) if (s.Length > 0) statesGot.Add(s);
    foreach (var s in PlayerPrefs.GetString("sart_cities", "")
             .Split(',')) if (s.Length > 0) citiesVisited.Add(s);
    foreach (var s in PlayerPrefs.GetString("sart_postcards", "")
             .Split('|')) if (s.Length > 0) postcards.Add(s);
    foreach (var s in PlayerPrefs.GetString("sart_rally", "")
             .Split(',')) if (s.Length > 0) photoRally.Add(s);
    passportStamps = PlayerPrefs.GetInt("sart_passport", 0);
    empireLevel = PlayerPrefs.GetInt("sart_empire", 0);
    seasonIdx = PlayerPrefs.GetInt("sart_season", 1);
    ezPass = PlayerPrefs.GetInt("sart_ezpass", 0) == 1;
    paintIdx = PlayerPrefs.GetInt("sart_paint", 0);
    vehicleIdx = PlayerPrefs.GetInt("sart_vehicle", 0);
    foreach (var s in PlayerPrefs.GetString("sart_owned", "0")
             .Split(',')) {
      int v; if (int.TryParse(s, out v)) vehiclesOwned.Add(v);
    }
    ghostBest = PlayerPrefs.GetFloat("sart_ghost_best", 0f);
    // toll gantries at real NYC-area crossings (Sites pack-3)
    foreach (var ll in new[] {
        new Vector2(40.851f, -73.952f), new Vector2(40.606f, -74.045f),
        new Vector2(40.760f, -74.002f), new Vector2(37.8199f, -122.4783f) })
      tollPoints.Add(CityData.Proj(ll.x, ll.y));
    // daily challenge: date-seeded destination city
    var today = System.DateTime.Now;
    dailyCity = (today.Year * 372 + today.Month * 31 + today.Day) %
                CityData.Cities.Length;
    ApplyVehicleStats();
  }

  void SaveSites() {
    PlayerPrefs.SetString("sart_states",
      string.Join(",", new List<string>(statesGot).ToArray()));
    PlayerPrefs.SetString("sart_cities",
      string.Join(",", new List<string>(citiesVisited).ToArray()));
    PlayerPrefs.SetString("sart_postcards",
      string.Join("|", postcards.ToArray()));
    PlayerPrefs.SetString("sart_rally",
      string.Join(",", new List<string>(photoRally).ToArray()));
    PlayerPrefs.SetInt("sart_passport", passportStamps);
    PlayerPrefs.SetInt("sart_empire", empireLevel);
    PlayerPrefs.SetInt("sart_season", seasonIdx);
    PlayerPrefs.SetInt("sart_ezpass", ezPass ? 1 : 0);
    PlayerPrefs.SetInt("sart_paint", paintIdx);
    PlayerPrefs.SetInt("sart_vehicle", vehicleIdx);
    var owned = new List<string>();
    foreach (var v in vehiclesOwned) owned.Add("" + v);
    PlayerPrefs.SetString("sart_owned", string.Join(",", owned.ToArray()));
    PlayerPrefs.SetFloat("sart_ghost_best", ghostBest);
    PlayerPrefs.Save();
  }

  bool RushHour() {
    float h = clockMinutes / 60f;
    return (h > 7f && h < 9.5f) || (h > 16f && h < 18.5f);
  }

  void ApplyVehicleStats() {
    if (!taxi) return;
    taxi.cruiseMph = (72f + engineLvl * 3f) * VehMax[vehicleIdx];
    taxi.accelMul = (1f + engineLvl * 0.18f) * VehAccel[vehicleIdx];
  }

  // Rebuild the cab body as the selected Sites vehicle (model
  // files only; checker + TAXI sign only on the yellow cab).
  void ApplyVehicleBody() {
    if (!taxi) return;
    var bodyRoot = taxi.transform.Find("BodyRoot");
    if (!bodyRoot) return;
    for (int i = bodyRoot.childCount - 1; i >= 0; i--) {
      var ch = bodyRoot.GetChild(i);
      if (ch.name == "HeadlightBeam") continue;
      Destroy(ch.gameObject);
    }
    SpawnModel(bodyRoot, VehModel[vehicleIdx], Vector3.zero,
               Vector3.one, 0f, PaintCols[paintIdx]);
    SpawnModel(bodyRoot, "car_detail", Vector3.zero,
               new Vector3(2.4f/2.2f, 1.84f/1.7f, 5.64f/5.5f),
               0f, PaintCols[paintIdx], false);
    if (vehicleIdx == 0)
      SpawnModel(bodyRoot, "taxi_checker", Vector3.zero,
                 Vector3.one, 0f, Color.white);
    taxi.transform.localScale = Vector3.one *
      (vehicleIdx == 5 ? 1.45f : vehicleIdx == 2 ? 1.30f : 1.18f);
    ApplyVehicleStats();
  }

  void CycleVehicle() {
    int next = (vehicleIdx + 1) % VehNames.Length;
    if (!vehiclesOwned.Contains(next)) {
      if (cash < VehPrice[next]) {
        ShowToast("🚗 " + VehNames[next] + " — $" + VehPrice[next],
                  "Cash $" + cash + " — finish fares first");
        return;
      }
      cash -= VehPrice[next];
      vehiclesOwned.Add(next);
      ShowToast("🚗 BOUGHT: " + VehNames[next] + "!");
    } else {
      ShowToast("🚗 " + VehNames[next]);
    }
    vehicleIdx = next;
    ApplyVehicleBody();
    SaveSites();
    if (garageText) ApplyUpgrades();
  }

  void CyclePaint() {
    paintIdx = (paintIdx + 1) % PaintCols.Length;
    ApplyVehicleBody();
    ShowToast("🎨 PAINT " + (paintIdx + 1) + "/" + PaintCols.Length);
    SaveSites();
  }

  void ToggleUnderglow() {
    if (underglow) {
      Destroy(underglow); underglow = null;
      ShowToast("✨ UNDERGLOW OFF");
      return;
    }
    underglow = new GameObject("Underglow");
    underglow.transform.SetParent(taxi.transform, false);
    underglow.transform.localPosition = new Vector3(0f, 0.35f, 0f);
    var l = underglow.AddComponent<Light>();
    l.type = LightType.Point;
    l.color = new Color(0.3f, 0.7f, 1f);
    l.range = 9f; l.intensity = 2.2f;
    ShowToast("✨ UNDERGLOW ON");
  }

  void CycleSeason() {
    seasonIdx = (seasonIdx + 1) % 4;
    ShowToast(SeasonNames[seasonIdx],
              seasonIdx == 3 ? "Snow cover + holiday lights"
              : seasonIdx == 0 ? "Blossom season"
              : seasonIdx == 2 ? "Fall colors" : "Summer driving");
    SaveSites();
  }

  string RegionalWeather(Vector3 p) {
    Vector3 m = p + CityData.WorldOffset;
    float lon = m.x / CityData.KX + CityData.CLON;
    float lat = m.z / CityData.KZ + CityData.CLAT;
    if (seasonIdx == 3 && lat > 40f) return "❄ SNOW";
    if (lon < -104f && lat < 42f) return "☀ DESERT SUN";
    if (lon > -82f && lat < 33f) return "🌦 COAST SHOWERS";
    if (lon > -100f && lon < -85f && lat > 35f && lat < 45f)
      return "⛈ STORM CELLS";
    if (lon < -116f && lat > 42f) return "🌧 PACIFIC RAIN";
    if (lat > 44f) return "🌤 NORTHERN CLEAR";
    return "☀ CLEAR";
  }

  void WeatherRadar() {
    var near = CityData.Cities[NearestCity(taxi.transform.position)];
    ShowToast("🌦 WEATHER RADAR — " + weatherNow,
              "Storm cells: Midwest • " + SeasonNames[seasonIdx] +
              " • " + near.n + ", " + near.s);
  }

  void StartCargo() {
    gameMode = 3;
    hasPassenger = false;
    NewFare();
    if (offerPanel) offerPanel.SetActive(true);
    UpdateBeacon();
    ShowToast("📦 CARGO HAUL", "Deliveries pay x1.5");
  }

  static readonly string[] TourCities = { "New York City",
    "Washington", "Chicago", "St. Louis", "Denver", "Las Vegas",
    "Los Angeles", "San Francisco", "Seattle" };
  void NextTourStop() {
    string name = TourCities[tourIdx % TourCities.Length];
    tourIdx++;
    int idx = CityIndex(name);
    fareFrom = NearestCity(taxi.transform.position);
    fareTo = idx; hasPassenger = true; offerPending = false;
    fareMiles = CityData.MilesBetween(
      cityGroupPos[fareFrom], cityGroupPos[fareTo]);
    farePay = Mathf.RoundToInt(25f + fareMiles * 2.2f);
    farePar = fareMiles / 55f * 60f + 20f; fareTimer = 0f;
    if (offerPanel) offerPanel.SetActive(false);
    UpdateBeacon();
    ShowToast("🗽 LANDMARK TOUR → " + name,
              "Stop " + tourIdx + " of " + TourCities.Length);
  }

  static readonly string[] R66Cities = { "Chicago", "St. Louis",
    "Oklahoma City", "Amarillo", "Albuquerque", "Flagstaff",
    "Los Angeles" };
  void NextR66() {
    string name = R66Cities[r66Idx % R66Cities.Length];
    r66Idx++;
    fareFrom = NearestCity(taxi.transform.position);
    fareTo = CityIndex(name); hasPassenger = true;
    offerPending = false;
    fareMiles = CityData.MilesBetween(
      cityGroupPos[fareFrom], cityGroupPos[fareTo]);
    farePay = Mathf.RoundToInt(25f + fareMiles * 2.2f);
    farePar = fareMiles / 55f * 60f + 20f; fareTimer = 0f;
    if (offerPanel) offerPanel.SetActive(false);
    UpdateBeacon();
    ShowToast("🛣 ROUTE 66 → " + name,
              "Chapter " + r66Idx + " of " + R66Cities.Length);
  }

  void DailyChallenge() {
    fareFrom = NearestCity(taxi.transform.position);
    fareTo = dailyCity; hasPassenger = true; offerPending = false;
    fareMiles = CityData.MilesBetween(
      cityGroupPos[fareFrom], cityGroupPos[fareTo]);
    farePay = Mathf.RoundToInt((25f + fareMiles * 2.2f) * 2f);
    farePar = fareMiles / 55f * 60f + 20f; fareTimer = 0f;
    if (offerPanel) offerPanel.SetActive(false);
    UpdateBeacon();
    ShowToast("📅 DAILY CHALLENGE → " +
              CityData.Cities[dailyCity].n,
              "Double pay today!");
  }

  // Island/territory portals (Sites pack-4): teleport pads with a
  // city-grid island + buildings on the sea at real lat/lon.
  static readonly string[] PortalNames = { "Anchorage, AK",
    "Honolulu, HI", "San Juan, PR", "Hagatna, GU", "Pago Pago, AS",
    "Saipan, MP", "St. Thomas, VI", "Back to New York City" };
  static readonly float[,] PortalLL = {
    { 61.22f, -149.90f }, { 21.31f, -157.86f }, { 18.47f, -66.11f },
    { 13.44f, 144.79f }, { -14.28f, -170.70f }, { 15.18f, 145.75f },
    { 18.34f, -64.93f }, { 40.71f, -74.01f } };
  int portalIdx;
  readonly List<Vector3> portalCenters = new List<Vector3>();
  bool OnPortalIsland(Vector3 p) {
    foreach (var c in portalCenters)
      if (Mathf.Abs(p.x - c.x) < 432f && Mathf.Abs(p.z - c.z) < 432f)
        return true;
    return false;
  }
  readonly HashSet<int> portalBuilt = new HashSet<int>();
  void NextPortal() {
    int i = portalIdx % PortalNames.Length;
    portalIdx++;
    Vector3 dest = CityData.Proj(PortalLL[i, 0], PortalLL[i, 1]);
    if (i < 7 && !portalBuilt.Contains(i)) {
      portalBuilt.Add(i); portalCenters.Add(dest);
      var island = new GameObject("Island " + PortalNames[i]);
      island.transform.SetParent(worldRoot);
      SpawnModel(island.transform, "city_grid", dest,
                 Vector3.one, 0f, Color.white, false);
      for (int k = 0; k < 14; k++) {
        float bx = -90f + (k % 4) * 60f;
        float bz = -90f + (k / 4) * 60f;
        if (Mathf.Abs(bx) < 20f || Mathf.Abs(bz) < 20f) continue;
        SpawnModel(island.transform,
          "df_block_" + "abcdefgh"[k % 8],
          dest + new Vector3(bx, 0.26f, bz),
          Vector3.one * 0.9f, 0f, Color.white, false);
        SpawnModel(island.transform, "palm",
          dest + new Vector3(bx + 18f, 0.26f, bz + 12f),
          Vector3.one * 1.4f, k * 40f, Color.white, false);
      }
    }
    Vector3 pos = dest + new Vector3(-60f, 0.34f, -4.2f);
    taxi.ResetTo(pos, 90f);
    chase.SnapBehind();
    string st = PortalNames[i].Split(',')[1].Trim();
    if (st.Length == 2 && statesGot.Add(st)) SaveSites();
    ShowToast("✈ ARRIVED — " + PortalNames[i].ToUpper(),
              "Portal hop complete. Hop again any time.");
  }

  void ToggleWalk() {
    walkMode = !walkMode;
    if (walkMode) {
      if (!walker) {
        walker = SpawnModel(worldRoot, "passenger",
          taxi.transform.position, Vector3.one * 1.1f, 0f,
          Color.white, false);
      }
      walker.SetActive(true);
      walker.transform.position = taxi.transform.position +
        taxi.transform.right * 4f;
      walkYaw = taxi.transform.eulerAngles.y;
      taxi.canDrive = false;
      chase.target = walker.transform;
      ShowToast("🚶 WALK MODE", "Steer + GAS to walk. Tap WALK to drive.");
    } else {
      if (walker) walker.SetActive(false);
      taxi.canDrive = started;
      chase.target = taxi.transform;
      chase.SnapBehind();
      ShowToast("🚕 BACK IN THE CAB");
    }
  }

  void EmpireUpgrade() {
    int cost = 500 + empireLevel * 500;
    if (cash < cost) {
      ShowToast("🏢 DELIVERY EMPIRE Lv" + empireLevel,
                "Next depot $" + cost + " — passive income/min");
      return;
    }
    cash -= cost; empireLevel++;
    ShowToast("🏢 EMPIRE Lv" + empireLevel + "!",
              "Passive income $" + (empireLevel * 12) + "/min");
    SaveSites();
  }

  void SaveCode() {
    string raw = cash + ":" + trips + ":" + statesGot.Count + ":" +
                 empireLevel;
    string code = System.Convert.ToBase64String(
      System.Text.Encoding.UTF8.GetBytes(raw));
    ShowToast("💾 SAVE CODE", code);
  }

  void Tutorial() {
    ShowToast("🎓 HOW TO PLAY",
      "Accept a fare, follow the arrow to the beacon, " +
      "pick up, deliver, earn. MORE+ has everything else.");
  }

  // per-second systems tick (called from Update)
  void SitesTick(float dt) {
    if (!started || !taxi) return;
    if (walkMode && walker) {
      float steer = (taxi.leftHeld ? -1f : 0f) +
                    (taxi.rightHeld ? 1f : 0f);
      walkYaw += steer * 120f * dt;
      float move = (taxi.gasHeld ? 1f : 0f) -
                   (taxi.brakeHeld ? 1f : 0f);
      Vector3 fwd = new Vector3(Mathf.Sin(walkYaw * Mathf.Deg2Rad),
                                0f,
                                Mathf.Cos(walkYaw * Mathf.Deg2Rad));
      Vector3 np = walker.transform.position + fwd * move * 9f * dt;
      np.y = GroundHeightAt(np);
      walker.transform.position = np;
      walker.transform.rotation = Quaternion.Euler(0f, walkYaw, 0f);
    }
    sitesTickT -= dt;
    if (sitesTickT > 0f) return;
    sitesTickT = 1f;
    Vector3 p = taxi.transform.position;
    int nearI = NearestCity(p);
    var near = CityData.Cities[nearI];
    float dCity = Vector3.Distance(p, cityGroupPos[nearI]);
    if (dCity < 460f) {
      if (citiesVisited.Add(near.n)) {
        ShowToast("📍 " + near.n + ", " + near.s,
                  citiesVisited.Count + " / 122 cities visited");
        SaveSites();
      }
      if (statesGot.Add(near.s)) {
        ShowToast("🗺 STATE COLLECTED: " + near.s,
                  statesGot.Count + " states & territories");
        SaveSites();
      }
    }
    // Canada / Mexico passport (Sites pack-5)
    Vector3 m = p + CityData.WorldOffset;
    float lat = m.z / CityData.KZ + CityData.CLAT;
    bool ca = lat > 49f, mx = lat < 32.4f &&
      m.x / CityData.KX + CityData.CLON > -117f &&
      m.x / CityData.KX + CityData.CLON < -97f && dCity > 900f;
    if (ca && !inCanada) {
      passportStamps++;
      ShowToast("🍁 CANADA — PASSPORT STAMPED",
                passportStamps + " stamps");
      SaveSites();
    }
    if (mx && !inMexico) {
      passportStamps++;
      ShowToast("🌵 MEXICO — PASSPORT STAMPED",
                passportStamps + " stamps");
      SaveSites();
    }
    inCanada = ca; inMexico = mx;
    weatherNow = RegionalWeather(p);
    if (wxText) wxText.text = weatherNow +
      (RushHour() ? " • RUSH x1.5" : "");
    // delivery empire passive income
    if (empireLevel > 0) {
      empireAcc += empireLevel * 12f / 60f;
      if (empireAcc >= 1f) {
        int add = Mathf.FloorToInt(empireAcc);
        empireAcc -= add; cash += add;
      }
    }
    // tolls
    tollCooldown -= 1f;
    if (tollCooldown <= 0f) {
      foreach (var tp in tollPoints) {
        if (Vector3.Distance(p, tp) < 90f) {
          tollCooldown = 60f;
          if (ezPass) ShowToast("🛣 TOLL — EZPASS", "No charge");
          else {
            cash = Mathf.Max(0, cash - 6);
            ShowToast("🛣 TOLL -$6", "MORE+ EZPASS stops charges");
          }
          break;
        }
      }
    }
    // road-trip events + dispatch chatter
    eventT -= 1f;
    if (eventT <= 0f) {
      eventT = Random.Range(70f, 150f);
      ShowToast(EventLines[Random.Range(0, EventLines.Length)]);
    }
    // Sites ghost: NYC -> LA fare timer
    if (hasPassenger && fareFrom == 0 && coastStartT < 0f &&
        fareTo == CityIndex("Los Angeles")) coastStartT = Time.time;
  }

  void SitesPhoto() {
    var near = CityData.Cities[NearestCity(taxi.transform.position)];
    string card = near.n + ", " + near.s + " — " + ClockText();
    postcards.Add(card);
    if (photoRally.Add(near.n))
      ShowToast("📸 PHOTO RALLY: " + near.n,
                photoRally.Count + " landmark cities snapped");
    SaveSites();
  }

  string SitesLogExtra() {
    return "\n\n🗺 States: " + statesGot.Count +
      "  Cities: " + citiesVisited.Count + "/122" +
      "\n📸 Postcards: " + postcards.Count +
      (postcards.Count > 0
        ? "\nLatest: " + postcards[postcards.Count - 1] : "") +
      "\n🏢 Empire Lv" + empireLevel +
      "  🛂 Stamps: " + passportStamps +
      "\n" + SeasonNames[seasonIdx] + "  " + weatherNow +
      "\n🚗 " + VehNames[vehicleIdx] +
      (ghostBest > 0f
        ? "\n👻 Ghost best NYC→LA: " +
          Mathf.FloorToInt(ghostBest / 60f) + "m " +
          Mathf.FloorToInt(ghostBest % 60f) + "s" : "") +
      "\n🎯 Goals: 5 fares • 12 fares • 25 fares • " +
      "10 states • 50 cities • coast to coast";
  }
}
