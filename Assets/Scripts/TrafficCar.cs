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
  Transform[] wheels;

  public void SetRoute(List<Vector3> points, float startDist,
                       float direction, float laneOffset) {
    pts = points; dist = startDist; dir = direction; lane = laneOffset;
    cum = new float[pts.Count]; total = 0f;
    for (int i = 1; i < pts.Count; i++) {
      total += Vector3.Distance(pts[i-1], pts[i]);
      cum[i] = total;
    }
    speedNow = cruise;
    Place(0f);
  }

  public bool NeedsRespawn(Vector3 playerPos) {
    if (loop) return false;
    if (pts == null) return true;
    if (dist < 60f || dist > total - 60f) return true;
    return Vector3.Distance(transform.position, playerPos) > 3400f;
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

  Vector3 PosAt(float d, out Vector3 fwd) {
    d = Mathf.Clamp(d, 0f, total);
    int i = 1;
    while (i < cum.Length - 1 && cum[i] < d) i++;
    float seg = cum[i] - cum[i-1];
    float t = seg > 0f ? (d - cum[i-1]) / seg : 0f;
    Vector3 pos = Vector3.Lerp(pts[i-1], pts[i], t);
    fwd = (pts[i] - pts[i-1]).normalized * dir;
    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
    return pos + right * lane + Vector3.up * cityY;
  }

  void Place(float dt) {
    Vector3 fwd;
    transform.position = PosAt(dist, out fwd);
    if (fwd.sqrMagnitude > 0.01f) {
      Quaternion want = Quaternion.LookRotation(fwd);
      transform.rotation = dt > 0f
        ? Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-4f * dt))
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
    if (player && !playerTaxi) playerTaxi = player.GetComponent<TaxiController>();
    Vector3 fwd;
    Vector3 myPos = PosAt(dist, out fwd);
    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
    float want = cruise;
    if (player) {
      Vector3 toPlayer = player.position - myPos; toPlayer.y = 0f;
      float d = toPlayer.magnitude;
      if (d < 150f) {
        float ahead = Vector3.Dot(toPlayer.normalized, fwd);
        float lateral = Mathf.Abs(Vector3.Dot(toPlayer, right));
        if (ahead > 0.6f && lateral < 4.6f)
          want = d < 46f ? 0f : cruise * Mathf.Clamp01((d - 46f) / 80f);
        // contact resolved by taxi OBB collision (no shove)
      }
    }
    // follow braking: don't rear-end the car ahead in my lane
    foreach (var other in All) {
      if (other == this || !other.gameObject.activeSelf) continue;
      Vector3 to = other.transform.position - myPos; to.y = 0f;
      float d = to.magnitude;
      if (d < 30f && d > 0.1f &&
          Vector3.Dot(to.normalized, fwd) > 0.82f &&
          Mathf.Abs(Vector3.Dot(to, right)) < 3.4f)
        want = Mathf.Min(want, d < 11f ? 0f
          : cruise * Mathf.Clamp01((d - 11f) / 19f));
    }
    // city signals: stop at the next junction on red (14s cycle)
    if (loop && !shuttle || shuttle) {
      float cyc = (Time.time + signalPhase) % 14f;
      if (cyc > 9.5f) {
        // distance to next route vertex (junction) ahead
        float ahead = dir > 0 ? NextVertexDist() : PrevVertexDist();
        if (ahead > 6f && ahead < 42f)
          want = Mathf.Min(want, cruise *
            Mathf.Clamp01((ahead - 7f) / 30f));
      }
    }
    speedNow = Mathf.MoveTowards(speedNow, want,
      CityData.MphToUps(want < speedNow ? 30f : 9f) * Time.deltaTime);
    dist += dir * speedNow * Time.deltaTime;
    if (shuttle) {
      if (dist > total - 30f) { dist = total - 30f; dir = -1f; }
      if (dist < 30f) { dist = 30f; dir = 1f; }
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
