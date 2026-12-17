using UnityEngine;
// Chase + top-down only. No cockpit/hood view (standing decision).
// CAMERA COLLISION (Max screenshot 2026-12-16: huge black slab =
// camera inside/behind a building with no obstruction handling):
// the desired chase position is resolved against the solid world
// every frame -- pull in toward the taxi and/or raise until the
// segment taxi->camera is clear, and never go below ground+1.1.
// The camera must never clip inside a building or under terrain.
public class ChaseCamera : MonoBehaviour {
  public Transform target;
  public int mode; // 0 chase, 1 top (C key)
  // GameBootstrap resolves a desired camera position against
  // building/prop solids: returns the furthest clear point on the
  // segment head->desired (raised variants tried there too).
  public delegate Vector3 ResolveFn(Vector3 head, Vector3 desired);
  public ResolveFn resolveFn;
  public delegate float GroundFn(Vector3 pos);
  public GroundFn groundFn;
  Camera cam; TaxiController taxiCache;
  float shakeT, shakeAmt;
  public void Shake(float amt) { shakeAmt = Mathf.Max(shakeAmt, amt); shakeT = 0.35f; }

  void Start() { cam = GetComponent<Camera>(); }

  public void ToggleMode() { mode = (mode + 1) % 2; }

  Vector3 Head() { return target.position + Vector3.up * 2.0f; }

  Vector3 Safe(Vector3 desired) {
    Vector3 p = desired;
    if (resolveFn != null) p = resolveFn(Head(), desired);
    // hard ground clamp: never under terrain / urban slab
    float gy = groundFn != null ? groundFn(p) : 0.34f;
    if (float.IsNaN(gy) || float.IsInfinity(gy)) gy = 0.34f;
    if (p.y < gy + 1.1f) p.y = gy + 1.1f;
    if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z))
      p = Head() - target.forward * 8f + Vector3.up * 4f;
    return p;
  }

  public void SnapBehind() {
    if (!target) return;
    transform.position = Safe(
      target.position - target.forward * 11f + target.right * 4.2f + Vector3.up * 3.8f); // next42 offset shoulder cam
    transform.LookAt(target.position + Vector3.up * 1.6f);
  }

  void LateUpdate() {
    if (!target) return;
    if (Input.GetKeyDown(KeyCode.C)) ToggleMode();
    Vector3 want; Quaternion look;
    if (mode == 1) {
      want = target.position + Vector3.up * 300f; // top view sees the whole city pad
      look = Quaternion.Euler(90f, target.eulerAngles.y, 0f);
    } else {
      want = target.position - target.forward * 11f + target.right * 4.2f + Vector3.up * 3.8f; // next42 offset shoulder cam
      want = Safe(want);
      look = Quaternion.LookRotation(target.position + target.forward * 24f + Vector3.up * 1.2f - want);
    }
    float dt39 = Mathf.Min(Time.deltaTime, 0.05f); // next39 no spike
    float k = 1f - Mathf.Exp(-5.5f * dt39);
    Vector3 next = Vector3.Lerp(transform.position, want, k);
    // never lerp THROUGH a building on the way to a clear spot:
    // resolve the in-between position against the solids too
    if (mode == 0 || next.y < 45f) next = Safe(next);
    transform.position = next;
    if (shakeT > 0f) {
      shakeT -= Time.deltaTime;
      float a = shakeAmt * 0.55f * Mathf.Clamp01(shakeT / 0.35f);
      transform.position += new Vector3(
        Random.Range(-a, a), Random.Range(-a, a) * 0.7f, 0f);
      if (shakeT <= 0f) shakeAmt = 0f;
      transform.position = Safe(transform.position);
    }
    transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-7f * dt39));
    if (cam) {
      if (!taxiCache) taxiCache = target.GetComponent<TaxiController>();
      var taxi = taxiCache; // next18: cached, no per-frame GetComponent
      float targetFov = 72f + (taxi ? Mathf.Clamp01(taxi.Mph / 98f) * 10f : 0f); // Sites fov 60
      cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, dt39 * 2f);
      cam.nearClipPlane = 0.15f; // next24 camera clipped building wall
    }
  }
}
