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
  public float accelMul = 1f, gripMul = 1f; // garage upgrades
  public bool canDrive;               // false until START tapped
  public bool gasHeld, brakeHeld, leftHeld, rightHeld; // touch buttons
  public bool turboHeld, driftHeld; // Sites DRIFT / TURBO pedals
  public bool boostOn, fuelEmpty, bumpedFlag; // set by GameBootstrap
  public bool offroad;                // set by GameBootstrap each frame
  public float laneAssistDegPerSec;   // next34 lane-keep, no-steer only
  public Light headlight;
  // Solid-world collision: GameBootstrap resolves the taxi's two
  // body circles against buildings/props/traffic/barriers and
  // returns corrected position + slid velocity + impact speed.
  public delegate Vector3 CollideFn(Vector3 pos, Vector3 vel,
                                    out Vector3 newVel, out float impact);
  public CollideFn collideFn;
  public delegate float GroundFn(Vector3 pos);
  public GroundFn groundFn; // deck/terrain height (suspension)
  public float lastImpact;
  public float rpm01;       // engine load 0..1 (sound)
  public float drift01;     // tire screech amount (sound)
  public float steerVis;    // smoothed steering -1..1
  Transform bodyRoot;
  float roll, pitch, suspY, prevSpeed, groundY = 0.34f;
  float throttle; // smoothed gas/brake -1..1
  Vector3 vel;
  float bumpCooldown;
  Transform[] wheels; Transform wheelFL, wheelFR;
  float wheelSpin;
  public float Mph { get { return Mathf.Abs(CityData.UpsToMph(speed)); } }
  public float SignedMph { get { return CityData.UpsToMph(speed); } }

  void Start() {
    bodyRoot = transform.Find("BodyRoot");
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
    roll = pitch = steerVis = 0f;
    groundY = pos.y;
    if (bodyRoot) bodyRoot.localRotation = Quaternion.identity;
  }

  void Update() {
    float dt = Mathf.Min(Time.deltaTime, 0.05f); // next39 dt clamp: no frame-spike jump
    if (bumpCooldown > 0f) bumpCooldown -= dt;
    float gas = 0f, steerIn = 0f;
    bool handbrake = false;
    if (canDrive) {
      if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) || gasHeld) gas += 1f;
      if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || brakeHeld) gas -= 1f;
      if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) || leftHeld) steerIn -= 1f;
      if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) || rightHeld) steerIn += 1f;
      handbrake = Input.GetKey(KeyCode.Space) || driftHeld;
      // gamepad: left stick steer, triggers/stick gas-brake,
      // A/X handbrake (analog where the pad provides it)
      try {
        float padSteer = Input.GetAxisRaw("Horizontal");
        if (Mathf.Abs(padSteer) > 0.14f && steerIn == 0f)
          steerIn = Mathf.Clamp(padSteer, -1f, 1f);
        float padGas = Input.GetAxisRaw("Vertical");
        if (Mathf.Abs(padGas) > 0.14f && gas == 0f)
          gas = Mathf.Clamp(padGas, -1f, 1f);
        if (Input.GetKey(KeyCode.JoystickButton0) ||
            Input.GetKey(KeyCode.JoystickButton2)) handbrake = true;
        if (Input.GetKey(KeyCode.JoystickButton5)) boostOn = true;
      } catch (System.Exception) { /* no pad axes: keys/touch only */ }
    }
    // smooth throttle: ramp in/out instead of digital steps
    throttle = Mathf.MoveTowards(throttle, gas,
      (gas != 0f ? 7f : 9f) * dt); // next39 responsive pedals
    gas = throttle;
    // steering rack: quick to apply, self-centers when released
    float steerRate = steerIn != 0f ? 9.5f : 11f; // next39 quick rack
    steerVis = Mathf.MoveTowards(steerVis, steerIn, steerRate * dt);
    float steer = steerVis;
    bool turbo = canDrive && boostOn;
    float capMph = fuelEmpty ? 18f : (offroad ? 30f : (turbo ? turboMph : cruiseMph));
    float cap = CityData.MphToUps(capMph);
    Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
    speed = Vector3.Dot(vel, fwd);
    // real grade physics: sample deck height ahead/behind; climbs
    // bleed speed + need more throttle, descents roll the car.
    float grade = 0f;
    if (groundFn != null) {
      Vector3 pp = transform.position;
      grade = Mathf.Clamp((groundFn(pp + fwd * 16f) -
                           groundFn(pp - fwd * 16f)) / 32f,
                          -0.12f, 0.12f);
      if (canDrive && !handbrake)
        vel -= fwd * grade * CityData.MphToUps(26f) * dt;
    }

    if (handbrake) {
      // handbrake: shed forward speed, keep sliding (drift)
      float shed = CityData.MphToUps(19f) * dt; // next39 drift bite
      vel -= fwd * Mathf.Clamp(speed, -shed, shed);
    } else if (gas > 0f) {
      // acceleration curve: strong launch, tapers near top speed.
      // 0-60 MPH in roughly 4 seconds, then a long pull to cruise.
      float headroom = Mathf.Clamp01(1f - Mathf.Max(0f, speed) / (cap * 1.08f));
      // torque curve: strong launch, midrange pull, top-end taper;
      // slight gear-step feel without a gearbox sim
      float gear = 1f - 0.10f * Mathf.Abs(Mathf.Sin(
        Mathf.Max(0f, CityData.UpsToMph(speed)) / 17f * Mathf.PI));
      float accelMph = (6.5f + 14.5f * headroom) * gear * Mathf.Abs(gas) *
                       (turbo ? 1.32f : 1f) * accelMul *
                       Mathf.Clamp(1f - grade * 2.4f, 0.5f, 1.3f);
      if (speed < cap) vel += fwd * CityData.MphToUps(accelMph) * dt;
    } else if (gas < 0f) {
      // brake hard while rolling forward, then reverse slowly (max 14 MPH)
      if (speed > CityData.MphToUps(1f))
        vel -= fwd * CityData.MphToUps(38f) * dt; // next39 firm brakes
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
      float turnRate = Mathf.Lerp(88f, 34f, Mathf.Clamp01(mphAbs / 75f)); // next39
      if (handbrake) turnRate *= 1.75f;
      // low-speed steering authority: a wedged taxi must be able
      // to turn out (was gripIn=0 at 0 MPH = stuck forever)
      float gripIn = Mathf.Max(
        (gas != 0f || handbrake) ? 0.38f : 0.12f,
        Mathf.Clamp01(mphAbs / 6f));
      transform.Rotate(0f, steer * turnRate * gripIn * Mathf.Sign(speed) * dt, 0f);
      fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
    }

    // next34 LANE-KEEP: no steer input + GAS on a highway deck
    // (GameBootstrap sets the rate) eases heading to the lane
    // point ahead; any steer input overrides instantly.
    if (steer == 0f && gas > 0f && mphAbs > 15f &&
        laneAssistDegPerSec != 0f) {
      transform.Rotate(0f, laneAssistDegPerSec *
        Mathf.Sign(speed) * dt, 0f);
      fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
    }

    // grip: kill sideways velocity. Normal grip is high (planted),
    // handbrake grip is low (drift), offroad is loose.
    Vector3 lateral = vel - fwd * Vector3.Dot(vel, fwd);
    float grip = (handbrake ? 1.1f : (offroad ? 3.2f : 8.5f)) * gripMul; // next39 planted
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
    // suspension: follow deck/terrain height with spring smoothing;
    // offroad bumps scale with speed
    float targetGround = groundFn != null ? groundFn(p) : 0.34f;
    if (float.IsNaN(targetGround) || float.IsInfinity(targetGround))
      targetGround = 0.34f;
    targetGround = Mathf.Max(targetGround, -1.5f); // never under the world
    // Anti-clip: rise INSTANTLY with a rising deck (ramps/bridges)
    // so the body never sinks through road geometry; descend fast
    // but smoothly. groundY is clamped to the deck every frame.
    if (targetGround > groundY) groundY = targetGround;
    else groundY = Mathf.Max(targetGround,
      Mathf.Lerp(groundY, targetGround, 1f - Mathf.Exp(-14f * dt)));
    float bump = offroad
      ? Mathf.Sin(Time.time * 17f) * 0.045f *
        Mathf.Clamp01(Mathf.Abs(CityData.UpsToMph(speed)) / 30f)
      : 0f;
    suspY = Mathf.Lerp(suspY, bump, 1f - Mathf.Exp(-10f * dt));
    if (float.IsNaN(groundY)) groundY = 0.34f;
    p.y = Mathf.Max(groundY + suspY, -1.5f);
    p.x = Mathf.Clamp(p.x, -520000f, 520000f); // next29 portals (Guam/Saipan)
    p.z = Mathf.Clamp(p.z, -220000f, 220000f); // next29 portals
    transform.position = p;

    // body dynamics: roll from lateral load, pitch from
    // accel/braking (weight transfer), smoothed like suspension
    float mphNow = CityData.UpsToMph(speed);
    float latLoad = steerVis * Mathf.Clamp01(Mathf.Abs(mphNow) / 55f);
    float targetRoll = -latLoad * (handbrake ? 4.6f : 3.4f) *
                       Mathf.Sign(speed == 0f ? 1f : speed);
    float accel = (speed - prevSpeed) / Mathf.Max(dt, 0.001f);
    prevSpeed = speed;
    float targetPitch = Mathf.Clamp(-accel * 0.055f, -2.6f, 2.6f) - grade * 31f;
    roll = Mathf.Lerp(roll, targetRoll, 1f - Mathf.Exp(-6f * dt));
    pitch = Mathf.Lerp(pitch, targetPitch, 1f - Mathf.Exp(-5f * dt));
    if (bodyRoot)
      bodyRoot.localRotation = Quaternion.Euler(pitch, 0f, roll);
    // sound state: RPM from speed+load, screech from drift slip
    rpm01 = Mathf.Clamp01(0.16f + Mathf.Abs(mphNow) / 105f +
            (gas > 0f ? 0.20f : 0f) + (turbo ? 0.10f : 0f) +
            Mathf.Max(0f, grade) * 1.6f); // engine works harder uphill
    Vector3 latVel = vel - fwd * Vector3.Dot(vel, fwd);
    drift01 = Mathf.Clamp01((latVel.magnitude - 2.2f) / 9f) *
              Mathf.Clamp01(Mathf.Abs(mphNow) / 22f);
    // wheel spin + front-wheel steer visual. Wheel models are built
    // with their axle along local X, so spin is rotation about X and
    // steering yaws about Y on top of the accumulated spin.
    if (wheels != null) {
      wheelSpin += speed * dt * 160f;
      float steerAngle = steerVis * 28f;
      for (int i = 0; i < wheels.Length; i++) {
        if (!wheels[i]) continue;
        float yaw = i < 2 ? steerAngle : 0f;
        wheels[i].localRotation =
          Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(wheelSpin, 0f, 0f);
      }
    }
  }
}
