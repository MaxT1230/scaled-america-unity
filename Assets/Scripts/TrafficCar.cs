using UnityEngine;
// Drives back and forth along one road segment at a real world speed
// (units/sec, independent of segment length), in the right-hand lane.
// At Max's scale cruise is ~52-63 MPH (29-36 u/s). Brakes for the
// player taxi ahead; soft-bumps the taxi on overlap instead of
// clipping through it.
public class TrafficCar : MonoBehaviour {
  public Vector3 a, b;
  public float t, cruise = 32f; // cruise = world units per second
  public static Transform player;
  static TaxiController playerTaxi;
  int dir = 1;
  float speedNow;

  void Start() {
    if (player && !playerTaxi) playerTaxi = player.GetComponent<TaxiController>();
    speedNow = cruise;
  }

  void Update() {
    float len = Vector3.Distance(a, b);
    if (len < 1f) return;
    Vector3 fwd = (b - a).normalized * dir;
    Vector3 pos = Vector3.Lerp(a, b, t);
    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
    Vector3 myPos = pos + right * 2.5f + Vector3.up * 0.18f;

    float want = cruise;
    if (player) {
      Vector3 toPlayer = player.position - myPos; toPlayer.y = 0f;
      float dist = toPlayer.magnitude;
      if (dist < 130f) {
        float ahead = Vector3.Dot(toPlayer.normalized, fwd);
        float lateral = Mathf.Abs(Vector3.Dot(toPlayer, right));
        // player in my lane ahead: brake to a stop well before impact
        if (ahead > 0.65f && lateral < 4.2f)
          want = dist < 42f ? 0f : cruise * Mathf.Clamp01((dist - 42f) / 70f);
        if (dist < 3.6f && playerTaxi) playerTaxi.Bump(toPlayer); // no clip-through
      }
    }
    speedNow = Mathf.MoveTowards(speedNow, want,
      CityData.MphToUps(want < speedNow ? 34f : 9f) * Time.deltaTime);

    t += dir * speedNow * Time.deltaTime / len;
    if (t > 1f) { t = 1f; dir = -1; }
    if (t < 0f) { t = 0f; dir = 1; }

    pos = Vector3.Lerp(a, b, t);
    fwd = (b - a).normalized * dir;
    right = new Vector3(fwd.z, 0f, -fwd.x);
    transform.position = pos + right * 2.5f + Vector3.up * 0.18f;
    if (fwd.sqrMagnitude > 0.01f)
      transform.rotation = Quaternion.Slerp(transform.rotation,
        Quaternion.LookRotation(fwd), 1f - Mathf.Exp(-4f * Time.deltaTime));
  }
}
