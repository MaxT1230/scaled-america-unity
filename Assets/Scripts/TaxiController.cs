using UnityEngine;
// Arcade taxi: WASD/arrows + big touch buttons (hold flags set by HUD).
// Explicit key checks only - no InputManager axis dependency.
// No input = drag to a full stop. Never auto-reverses.
public class TaxiController : MonoBehaviour {
  public float speed, maxSpeed = 55f, accel = 30f, turn = 88f;
  public bool canDrive;                       // false until START tapped
  public bool gasHeld, brakeHeld, leftHeld, rightHeld; // touch buttons
  public Light headlight;
  Transform[] wheels; Transform wheelFL, wheelFR;
  public float Mph { get { return Mathf.Abs(speed) * 1.7f; } }

  void Start() {
    wheels = new Transform[4];
    string[] names = { "WheelFL", "WheelFR", "WheelRL", "WheelRR" };
    for (int i = 0; i < 4; i++) wheels[i] = transform.Find(names[i]);
    wheelFL = wheels[0]; wheelFR = wheels[1];
  }

  public void Bump(Vector3 awayDir) {
    awayDir.y = 0f;
    if (awayDir.sqrMagnitude > 0.001f)
      transform.position += awayDir.normalized * 22f * Time.deltaTime;
    speed *= 0.55f;
  }

  public void ResetTo(Vector3 pos, float yawDeg) {
    transform.position = pos;
    transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
    speed = 0f;
  }

  void Update() {
    float gas = 0f, steer = 0f;
    if (canDrive) {
      if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) || gasHeld) gas += 1f;
      if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || brakeHeld) gas -= 1f;
      if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) || leftHeld) steer -= 1f;
      if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) || rightHeld) steer += 1f;
    }
    bool turbo = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    float cap = maxSpeed * (turbo ? 1.45f : 1f);

    if (canDrive && Input.GetKey(KeyCode.Space)) {
      speed = Mathf.MoveTowards(speed, 0f, 70f * Time.deltaTime); // handbrake
    } else if (gas > 0f) {
      speed += accel * (turbo ? 1.35f : 1f) * Time.deltaTime;
    } else if (gas < 0f) {
      // brake hard while rolling forward, then reverse slowly
      speed -= (speed > 0.5f ? 55f : accel * 0.7f) * Time.deltaTime;
    } else {
      // no input: coast to a complete stop, no creep, no auto-reverse
      speed = Mathf.MoveTowards(speed, 0f, (6f + Mathf.Abs(speed) * 0.55f) * Time.deltaTime);
      if (Mathf.Abs(speed) < 0.4f) speed = 0f;
    }
    speed = Mathf.Clamp(speed, -15f, cap);

    float grip = Mathf.Clamp01(Mathf.Abs(speed) / 9f);
    if (speed != 0f)
      transform.Rotate(0f, steer * turn * grip * Mathf.Sign(speed) * Time.deltaTime, 0f);
    transform.position += transform.forward * speed * Time.deltaTime;

    var p = transform.position;
    p.y = 0.18f; // wheel bottoms exactly on road top
    p.x = Mathf.Clamp(p.x, -1080f, 1080f);
    p.z = Mathf.Clamp(p.z, -700f, 700f);
    transform.position = p;

    // wheel spin + front-wheel steer visual
    if (wheels != null) {
      float spin = speed * Time.deltaTime * 160f;
      foreach (var w in wheels) if (w) w.Rotate(spin, 0f, 0f, Space.Self);
      float steerVis = steer * 28f;
      if (wheelFL) wheelFL.localRotation = Quaternion.Euler(wheelFL.localEulerAngles.x, steerVis, 90f);
      if (wheelFR) wheelFR.localRotation = Quaternion.Euler(wheelFR.localEulerAngles.x, steerVis, 90f);
    }
  }
}
