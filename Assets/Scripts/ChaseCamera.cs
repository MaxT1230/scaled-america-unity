using UnityEngine;
// Chase + top-down only. No cockpit/hood view (standing decision).
public class ChaseCamera : MonoBehaviour {
  public Transform target;
  public int mode; // 0 chase, 1 top (C key / MORE+ button)
  Camera cam;

  void Start() { cam = GetComponent<Camera>(); }

  public void ToggleMode() { mode = (mode + 1) % 2; }

  public void SnapBehind() {
    if (!target) return;
    transform.position = target.position - target.forward * 14f + Vector3.up * 6.5f;
    transform.LookAt(target.position + Vector3.up * 1.6f);
  }

  void LateUpdate() {
    if (!target) return;
    if (Input.GetKeyDown(KeyCode.C)) ToggleMode();
    Vector3 want; Quaternion look;
    if (mode == 1) {
      want = target.position + Vector3.up * 95f;
      look = Quaternion.Euler(90f, target.eulerAngles.y, 0f);
    } else {
      want = target.position - target.forward * 14f + Vector3.up * 6.5f;
      look = Quaternion.LookRotation(target.position + target.forward * 6f + Vector3.up * 1.6f - want);
    }
    float k = 1f - Mathf.Exp(-5.5f * Time.deltaTime);
    transform.position = Vector3.Lerp(transform.position, want, k);
    transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-7f * Time.deltaTime));
    if (cam) {
      var taxi = target.GetComponent<TaxiController>();
      float targetFov = 60f + (taxi ? Mathf.Clamp01(Mathf.Abs(taxi.speed) / 80f) * 9f : 0f);
      cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * 2f);
    }
  }
}
