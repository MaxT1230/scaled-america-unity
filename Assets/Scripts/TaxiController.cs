using UnityEngine;
// Arcade taxi at Max's scale (34 units = 1 mile, 1 real minute =
// 1 game hour). WASD/arrows + big touch buttons (hold flags set by HUD).
// Explicit key checks only - no InputManager axis dependency.
// Velocity-vector model: steering rotates the heading, grip pulls the
// velocity back in line; handbrake drops grip so the taxi drifts.
// No input = drag to a full stop. Never auto-reverses.
public class TaxiController : MonoBehaviour {
  public float speed;                 // forward speed, units/sec (signed)
  public float cruiseMph = 72f;       // normal top speed; 65 MPH cruise
  public float turboMph = 98f;        // Shift turbo top speed
  public bool canDrive;               // false until START tapped
  public bool gasHeld, brakeHeld, leftHeld, rightHeld; // touch buttons
  public bool turboHeld, driftHeld; // Sites DRIFT / TURBO pedals
  public bool boostOn, fuelEmpty, bumpedFlag; // set by GameBootstrap
  public bool offroad;                // set by GameBootstrap each frame
  public Light headlight;
  // Solid-world collision: GameBootstrap resolves the taxi's two
  // body circles against buildings/props/traffic/barriers and
  // returns corrected position + slid velocity + impact speed.
  public delegate Vector3 CollideFn(Vector3 pos, Vector3 vel,
                                    out Vector3 newVel, out float impact);
  public CollideFn collideFn;
  public float lastImpact;
  Vector3 vel;
  float bumpCooldown;
  Transform[] wheels; Transform wheelFL, wheelFR;
  float wheelSpin;
  public float Mph { get { return Mathf.Abs(CityData.UpsToMph(speed)); } }
  public float SignedMph { get { return CityData.UpsToMph(speed); } }

  void Start() {
    wheels = new Transform[4];
    string[] names = { "WheelFL", "WheelFR", "WheelRL", "WheelRR" };
    for (int i = 0; i < 4; i++) wheels[i] = transform.Find(names[i]);
    wheelFL = wheels[0]; wheelFR = wheels[1];
  }

  public void Bump(Vector3 awayDir) {
    awayDir.y = 0f;
    if (awayDir.sqrMagnitude > 0.001f)
      transform.position += awayDir.normalized * 26f * Time.deltaTime;
    if (bumpCooldown <= 0f) {         // gentle: one speed cut per bump
      vel *= 0.55f;
      bumpCooldown = 0.5f;
      bumpedFlag = true;
    }
  }

  public void ResetTo(Vector3 pos, float yawDeg) {
    transform.position = pos;
    transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
    vel = Vector3.zero;
    speed = 0f;
  }

  void Update() {
    float dt = Time.deltaTime;
    if (bumpCooldown > 0f) bumpCooldown -= dt;
    float gas = 0f, steer = 0f;
    bool handbrake = false;
    if (canDrive) {
      if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) || gasHeld) gas += 1f;
      if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || brakeHeld) gas -= 1f;
      if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) || leftHeld) steer -= 1f;
      if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) || rightHeld) steer += 1f;
      handbrake = Input.GetKey(KeyCode.Space) || driftHeld;
    }
    bool turbo = canDrive && boostOn;
    float capMph = fuelEmpty ? 18f : (offroad ? 30f : (turbo ? turboMph : cruiseMph));
    float cap = CityData.MphToUps(capMph);
    Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
    speed = Vector3.Dot(vel, fwd);

    if (handbrake) {
      // handbrake: shed forward speed, keep sliding (drift)
      float shed = CityData.MphToUps(16f) * dt;
      vel -= fwd * Mathf.Clamp(speed, -shed, shed);
    } else if (gas > 0f) {
      // acceleration curve: strong launch, tapers near top speed.
      // 0-60 MPH in roughly 4 seconds, then a long pull to cruise.
      float headroom = Mathf.Clamp01(1f - Mathf.Max(0f, speed) / (cap * 1.08f));
      float accelMph = (7f + 13f * headroom) * (turbo ? 1.3f : 1f);
      if (speed < cap) vel += fwd * CityData.MphToUps(accelMph) * dt;
    } else if (gas < 0f) {
      // brake hard while rolling forward, then reverse slowly (max 14 MPH)
      if (speed > CityData.MphToUps(1f))
        vel -= fwd * CityData.MphToUps(30f) * dt;
      else if (speed > -CityData.MphToUps(14f))
        vel -= fwd * CityData.MphToUps(9f) * dt;
    } else {
      // no input: coast to a complete stop, no creep, no auto-reverse
      float drag = 0.35f + vel.magnitude * 0.012f;
      vel *= Mathf.Exp(-drag * dt);
      if (vel.magnitude < CityData.MphToUps(0.7f)) vel = Vector3.zero;
    }
    if (offroad && !handbrake)
      vel *= Mathf.Exp(-0.55f * dt); // grass/desert drag off the highway

    // steering: quick in town, calmer at highway speed; handbrake
    // turns sharper and lets the tail slide.
    speed = Vector3.Dot(vel, fwd);
    float mphAbs = Mathf.Abs(CityData.UpsToMph(speed));
    if (mphAbs > 0.5f && steer != 0f) {
      float turnRate = Mathf.Lerp(82f, 30f, Mathf.Clamp01(mphAbs / 75f));
      if (handbrake) turnRate *= 1.75f;
      float gripIn = Mathf.Clamp01(mphAbs / 6f); // no spin in place
      transform.Rotate(0f, steer * turnRate * gripIn * Mathf.Sign(speed) * dt, 0f);
      fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
    }

    // grip: kill sideways velocity. Normal grip is high (planted),
    // handbrake grip is low (drift), offroad is loose.
    Vector3 lateral = vel - fwd * Vector3.Dot(vel, fwd);
    float grip = handbrake ? 1.1f : (offroad ? 3.2f : 7.5f);
    vel -= lateral * (1f - Mathf.Exp(-grip * dt));

    // hard caps (forward cap keeps turbo/offroad honest; total cap
    // stops drift velocity from exceeding turbo speed)
    speed = Vector3.Dot(vel, fwd);
    if (speed > cap) // ease down to the cap (turbo release, offroad entry)
      vel -= fwd * Mathf.Min(speed - cap, CityData.MphToUps(22f) * dt);
    float totalCap = CityData.MphToUps(turboMph + 6f);
    if (vel.magnitude > totalCap) vel = vel.normalized * totalCap;
    speed = Vector3.Dot(vel, fwd);

    // substep so turbo speed can never tunnel through a wall,
    // guardrail or traffic car between frames
    int steps = Mathf.Max(1, Mathf.CeilToInt(vel.magnitude * dt / 0.75f));
    for (int st = 0; st < steps; st++) {
      transform.position += vel * (dt / steps);
      if (collideFn != null) {
        Vector3 nv; float impact;
        transform.position = collideFn(transform.position, vel,
                                       out nv, out impact);
        vel = nv;
        if (impact > lastImpact) lastImpact = impact;
      }
    }
    var p = transform.position;
    p.y = 0.34f; // wheel bottoms on street/highway deck top
    p.x = Mathf.Clamp(p.x, -56000f - CityData.WorldOffset.x, 56000f - CityData.WorldOffset.x);
    p.z = Mathf.Clamp(p.z, -38000f - CityData.WorldOffset.z, 30000f - CityData.WorldOffset.z);
    transform.position = p;

    // wheel spin + front-wheel steer visual. Wheel models are built
    // with their axle along local X, so spin is rotation about X and
    // steering yaws about Y on top of the accumulated spin.
    if (wheels != null) {
      wheelSpin += speed * dt * 160f;
      float steerVis = steer * 28f;
      for (int i = 0; i < wheels.Length; i++) {
        if (!wheels[i]) continue;
        float yaw = i < 2 ? steerVis : 0f;
        wheels[i].localRotation =
          Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(wheelSpin, 0f, 0f);
      }
    }
  }
}
