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
    transform.position = target.position - target.forward * 15.5f + Vector3.up * 6.4f;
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
      want = target.position - target.forward * 15.5f + Vector3.up * 6.4f;
      look = Quaternion.LookRotation(target.position + target.forward * 14f + Vector3.up * 1.8f - want);
    }
    float k = 1f - Mathf.Exp(-5.5f * Time.deltaTime);
    transform.position = Vector3.Lerp(transform.position, want, k);
    transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-7f * Time.deltaTime));
    if (cam) {
      var taxi = target.GetComponent<TaxiController>();
      float targetFov = 62f + (taxi ? Mathf.Clamp01(taxi.Mph / 98f) * 10f : 0f);
      cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * 2f);
    }
  }
}
