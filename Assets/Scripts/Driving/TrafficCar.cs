using System.Collections.Generic;
using UnityEngine;
// Highway traffic on the divided interstate polylines: right-hand
// carriageway lanes, both directions, real world speed. Brakes for
// the player taxi ahead; soft-bumps instead of clipping through.
// GameBootstrap keeps a pool of these respawned around the player
// so highways always feel alive where you drive.
public class TrafficCar : MonoBehaviour {
  public float cruise = 34f; // world units/sec (~60 MPH)
  public bool loop;           // city traffic (never respawns)
  public bool shuttle;        // ping-pong a real named street
  public float signalPhase;   // traffic-light cycle offset (city)
  public float cityY = 0.46f;
  public float halfW = 1.25f, halfL = 3.0f; // measured visual OBB // deck height: city street 0.34, highway 0.46
  public static readonly System.Collections.Generic.List<TrafficCar> All =
    new System.Collections.Generic.List<TrafficCar>();
  Transform bodyRoot;
  float lean;
  public static Transform player;
  static TaxiController playerTaxi;
  List<Vector3> pts;
  float[] cum;
  float total, dist, dir = 1f, lane = 6.7f, speedNow, wheelSpin;
  float laneShift, blockedT, yieldT, stuckT; // anti-deadlock (next15/next18)
  float baseShift; // next17: lane-side ease after shuttle U-turn
  bool placedOnce;
  Transform[] wheels;

  public void SetRoute(List<Vector3> points, float startDist,
                       float direction, float laneOffset) {
    pts = points; dist = startDist; dir = direction; lane = laneOffset;
    cum = new float[pts.Count]; total = 0f;
    for (int i = 1; i < pts.Count; i++) {
      total += Vector3.Distance(pts[i-1], pts[i]);
      cum[i] = total;
    }
    speedNow = cruise; laneShift = 0f; baseShift = 0f; blockedT = 0f; yieldT = 0f;
    placedOnce = false;
    Place(0f);
  }

  public bool NeedsRespawn(Vector3 playerPos) {
    if (loop) return false;
    if (pts == null) return true;
    if (dist < 60f || dist > total - 60f) return true;
    return Vector3.Distance(transform.position, playerPos) > 2600f; // next28 alive: respawn closer
  }

  public static Vector3 PointAt(List<Vector3> points, float d) {
    float acc = 0f;
    for (int i = 1; i < points.Count; i++) {
      float seg = Vector3.Distance(points[i-1], points[i]);
      if (d <= acc + seg || i == points.Count - 1) {
        float t = seg > 0f ? Mathf.Clamp01((d - acc) / seg) : 0f;
        return Vector3.Lerp(points[i-1], points[i], t);
      }
      acc += seg;
    }
    return points[points.Count - 1];
  }

  void Start() {
    All.Add(this);
    bodyRoot = transform.Find("BodyRoot");
    if (player && !playerTaxi) playerTaxi = player.GetComponent<TaxiController>();
    wheels = new Transform[4];
    string[] names = { "WheelFL", "WheelFR", "WheelRL", "WheelRR" };
    for (int i = 0; i < 4; i++) wheels[i] = transform.Find(names[i]);
  }

  Vector3 RawAt(float d) {
    d = Mathf.Clamp(d, 0f, total);
    int i = 1;
    while (i < cum.Length - 1 && cum[i] < d) i++;
    float seg = cum[i] - cum[i-1];
    float t = seg > 0f ? (d - cum[i-1]) / seg : 0f;
    return Vector3.Lerp(pts[i-1], pts[i], t);
  }
  Vector3 PosAt(float d, out Vector3 fwd) {
    // next17 SMOOTH HEADING: average direction over +-14u so
    // corners/vertices turn gradually -- instant 90/180deg fwd
    // flips left cars sideways across lanes blocking the taxi.
    Vector3 pos = RawAt(d);
    Vector3 ahead = RawAt(d + dir * 14f), behind = RawAt(d - dir * 14f);
    fwd = ahead - behind; fwd.y = 0f;
    if (fwd.sqrMagnitude < 0.01f) fwd = transform.forward;
    fwd.Normalize();
    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
    return pos + right * (lane + laneShift + baseShift) +
           Vector3.up * cityY;
  }

  void Place(float dt) {
    Vector3 fwd;
    Vector3 target = PosAt(dist, out fwd);
    // Smooth the lane-offset jump at route corners / shuttle
    // turnarounds: the raw offset flips side instantly (6-8u
    // teleport onto the taxi = wedged/invisible wall, next14).
    // Chase the target at a capped rate so corners are rounded.
    if (dt > 0f && placedOnce &&
        Vector3.Distance(transform.position, target) < 7f)
      transform.position = Vector3.MoveTowards(
        transform.position, target,
        (speedNow + 34f) * dt + 0.35f);
    else transform.position = target;
    placedOnce = true;
    if (fwd.sqrMagnitude > 0.01f) {
      Quaternion want = Quaternion.LookRotation(fwd);
      transform.rotation = dt > 0f
        ? Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-8f * dt))
        : want;
    }
  }

  float NextVertexDist() {
    for (int i = 1; i < cum.Length; i++)
      if (cum[i] > dist + 4f) return cum[i] - dist;
    return 1e9f;
  }
  float PrevVertexDist() {
    for (int i = cum.Length - 2; i >= 0; i--)
      if (cum[i] < dist - 4f) return dist - cum[i];
    return 1e9f;
  }
  void Update() {
    if (pts == null || total < 10f) return;
    // next18 STABILITY: far traffic advances cheaply without
    // placement/neighbor scans (All grows with every city built;
    // O(n^2) scans = phone jank/refresh). Snaps back on approach.
    if (player && (transform.position - player.position).sqrMagnitude >
        2400f * 2400f) {
      speedNow = cruise;
      dist += dir * speedNow * Time.deltaTime;
      if (shuttle) {
        if (dist > total - 9f && dir > 0) { dist = total - 9f; dir = -1f; baseShift = -2f * lane; }
        if (dist < 9f && dir < 0) { dist = 9f; dir = 1f; baseShift = -2f * lane; }
      } else if (loop && dist > total) dist -= total;
      placedOnce = false;
      return;
    }
    if (player && !playerTaxi) playerTaxi = player.GetComponent<TaxiController>();
    Vector3 fwd;
    Vector3 myPos = PosAt(dist, out fwd);
    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
    float want = cruise;
    bool blockedByPlayer = false;
    if (yieldT > 0f) yieldT -= Time.deltaTime;
    if (player && yieldT <= 0f) {
      Vector3 toPlayer = player.position - myPos; toPlayer.y = 0f;
      float d = toPlayer.magnitude;
      if (d < 150f) {
        float ahead = Vector3.Dot(toPlayer.normalized, fwd);
        float lateral = Mathf.Abs(Vector3.Dot(toPlayer, right));
        if (ahead > 0.30f && lateral < 6.0f) {
          // yield to taxi ahead OR crossing in front (junction)
          want = d < 26f ? 0f
            : cruise * Mathf.Clamp01((d - 26f) / 64f);
          blockedByPlayer = d < 30f && ahead > 0.6f;
        }
        // contact resolved by taxi OBB collision (no shove)
      }
    }
    // ANTI-DEADLOCK: a car stopped nose-to-nose with the taxi in
    // an intersection must not wedge it at 0 MPH forever. Shift
    // toward the curb, then creep past / clear the junction.
    float wantShift = 0f;
    if (blockedByPlayer && speedNow < 2.5f) {
      blockedT += Time.deltaTime;
      wantShift = 3.4f; // pull right, open a passing gap
      if (blockedT > 3.5f) {
        // next17: NEVER creep into the taxi (that wedged it).
        // Clear the junction entirely: jump well ahead on route.
        blockedT = 0f; yieldT = 3f;
        dist = Mathf.Clamp(dist + dir * 170f, 40f,
                           Mathf.Max(41f, total - 40f));
        placedOnce = false; speedNow = cruise * 0.6f;
      }
    } else blockedT = Mathf.Max(0f, blockedT - Time.deltaTime * 2f);
    // next33 ANTI-WEDGE: taxi behind me = pull right AND keep
    // rolling (never signal-stop with the taxi trapped behind);
    // stopped near the taxi >2.2s clears ahead. Was 4s + signal
    // stops wedged the taxi at 0 MPH behind a van (next32).
    if (player) {
      Vector3 tp2 = player.position - myPos; tp2.y = 0f;
      float pd = tp2.magnitude;
      if (pd < 24f && pd > 0.1f &&
          Vector3.Dot(tp2.normalized, fwd) < -0.55f &&
          Mathf.Abs(Vector3.Dot(tp2, right)) < 5.5f)
        wantShift = 3.6f;
      if (speedNow < 1.5f && pd < 45f && yieldT <= 0f) {
        stuckT += Time.deltaTime;
        if (stuckT > 2.2f) {
          stuckT = 0f; yieldT = 3f;
          dist = Mathf.Clamp(dist + dir * 170f, 40f,
                             Mathf.Max(41f, total - 40f));
          placedOnce = false; speedNow = cruise * 0.6f;
        }
      } else stuckT = 0f;
    }
    laneShift = Mathf.MoveTowards(laneShift, wantShift,
                                  (wantShift > 0f ? 5.5f : 3.4f) *
                                  Time.deltaTime); // next33 pull right fast
    baseShift = Mathf.MoveTowards(baseShift, 0f, 1.6f * Time.deltaTime);
    // next17 JUNCTION YIELD: brake for cross traffic in front,
    // not only same-lane cars -- crossing cars stopped sideways
    // in the junction wedged the taxi at 0 MPH (Max screenshot).
    foreach (var other in All) {
      if (other == this || !other.gameObject.activeSelf) continue;
      Vector3 to = other.transform.position - myPos; to.y = 0f;
      float d = to.magnitude;
      if (d < 30f && d > 0.1f &&
          Vector3.Dot(to.normalized, fwd) > 0.35f &&
          Mathf.Abs(Vector3.Dot(to, right)) < 5.6f)
        want = Mathf.Min(want, d < 11f ? 0f
          : cruise * Mathf.Clamp01((d - 11f) / 19f));
      // follow braking merged into this single neighbor scan
      if (d < 30f && d > 0.1f &&
          Vector3.Dot(to.normalized, fwd) > 0.82f &&
          Mathf.Abs(Vector3.Dot(to, right)) < 3.4f)
        want = Mathf.Min(want, d < 9f ? 0f
          : cruise * Mathf.Clamp01((d - 9f) / 21f));
    }
    // turn speed cap: slow for sharp route bends (no sideways slide)
    {
      Vector3 f2; PosAt(dist + dir * 34f, out f2);
      float bend = Vector3.Dot(fwd, f2);
      if (bend < 0.92f)
        want = Mathf.Min(want, cruise * Mathf.Clamp01((bend - 0.2f) / 0.72f) + 3f);
    }
    // city signals: stop at the next junction on red (14s cycle)
    // next33: never signal-stop with the taxi right behind me
    bool taxiBehind = false;
    if (player) {
      Vector3 tb = player.position - myPos; tb.y = 0f;
      taxiBehind = tb.magnitude < 30f && tb.magnitude > 0.1f &&
        Vector3.Dot(tb.normalized, fwd) < -0.55f &&
        Mathf.Abs(Vector3.Dot(tb, right)) < 6f;
      if (taxiBehind) want = Mathf.Max(want, cruise * 0.55f);
    }
    if ((loop && !shuttle || shuttle) && !taxiBehind) {
      float cyc = (Time.time + signalPhase) % 14f;
      if (cyc > 9.5f && yieldT <= 0f) {
        // distance to next route vertex (junction) ahead: stop
        // BEFORE it, never inside it blocking cross traffic
        float ahead = dir > 0 ? NextVertexDist() : PrevVertexDist();
        if (ahead > 14f && ahead < 46f)
          want = Mathf.Min(want, cruise *
            Mathf.Clamp01((ahead - 14f) / 28f));
      }
    }
    if (shuttle) {
      float remain0 = dir > 0 ? total - dist : dist;
      if (remain0 < 42f)
        want = Mathf.Min(want, cruise * Mathf.Clamp01((remain0 - 8f) / 34f));
    }
    speedNow = Mathf.MoveTowards(speedNow, want,
      CityData.MphToUps(want < speedNow ? 30f : 9f) * Time.deltaTime);
    dist += dir * speedNow * Time.deltaTime;
    if (shuttle) {
      // next17 U-TURN: slow to a stop at the end, flip, and ease
      // across to the new right lane (baseShift) -- instant dir
      // flip teleported the lane offset across the street while
      // the body slerped 180deg = sideways wall of car.
      float remain = dir > 0 ? total - dist : dist;
      if (remain < 42f)
        want = Mathf.Min(want, cruise * Mathf.Clamp01((remain - 8f) / 34f));
      if (dist > total - 9f && dir > 0) {
        dist = total - 9f; dir = -1f; baseShift = -2f * lane;
        speedNow = Mathf.Min(speedNow, 2f);
      }
      if (dist < 9f && dir < 0) {
        dist = 9f; dir = 1f; baseShift = -2f * lane;
        speedNow = Mathf.Min(speedNow, 2f);
      }
    } else if (loop && dist > total) dist -= total;
    Place(Time.deltaTime);
    // gentle body lean in turns / pitch under braking
    if (bodyRoot) {
      float targetLean = Mathf.Clamp(
        Vector3.Dot(transform.right, fwd) * speedNow * 0.012f, -2.2f, 2.2f);
      lean = Mathf.Lerp(lean, targetLean, Time.deltaTime * 4f);
      bodyRoot.localRotation = Quaternion.Euler(
        Mathf.Clamp((want - speedNow) * 0.05f, -1.6f, 1.6f), 0f, lean);
    }
    if (wheels != null) {
      wheelSpin += speedNow * Time.deltaTime * 150f;
      foreach (var w in wheels)
        if (w) w.localRotation = Quaternion.Euler(wheelSpin, 0f, 0f);
    }
  }
}
