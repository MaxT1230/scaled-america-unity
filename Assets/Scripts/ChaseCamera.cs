using UnityEngine;
// Chase + top-down only. No cockpit/hood view (standing decision).
public class ChaseCamera : MonoBehaviour {
  public Transform target;
  public int mode; // 0 chase, 1 top (C key / MORE+ button)
  Camera cam;
  float shakeT, shakeAmt;
  public void Shake(float amt) { shakeAmt = Mathf.Max(shakeAmt, amt); shakeT = 0.35f; }

  void Start() { cam = GetComponent<Camera>(); }

  public void ToggleMode() { mode = (mode + 1) % 2; }

  public void SnapBehind() {
    if (!target) return;
    transform.position = target.position - target.forward * 12.2f + Vector3.up * 4.4f;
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
      want = target.position - target.forward * 12.2f + Vector3.up * 4.4f;
      look = Quaternion.LookRotation(target.position + target.forward * 17f + Vector3.up * 1.5f - want);
    }
    float k = 1f - Mathf.Exp(-5.5f * Time.deltaTime);
    transform.position = Vector3.Lerp(transform.position, want, k);
    if (shakeT > 0f) {
      shakeT -= Time.deltaTime;
      float a = shakeAmt * 0.55f * Mathf.Clamp01(shakeT / 0.35f);
      transform.position += new Vector3(
        Random.Range(-a, a), Random.Range(-a, a) * 0.7f, 0f);
      if (shakeT <= 0f) shakeAmt = 0f;
    }
    transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-7f * Time.deltaTime));
    if (cam) {
      var taxi = target.GetComponent<TaxiController>();
      float targetFov = 60f + (taxi ? Mathf.Clamp01(taxi.Mph / 98f) * 10f : 0f);
      cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * 2f);
    }
  }
}
