using UnityEngine;
// Simple arcade car: WASD/arrows + touch buttons (set by HUD). No physics wheels needed.
public class TaxiController : MonoBehaviour {
  public float speed, maxSpeed=55f, accel=28f, turn=85f;
  public float touchGas, touchSteer; // -1..1 from HUD buttons
  public float Mph { get { return Mathf.Abs(speed)*2.2f; } }
  void Update(){
    float gas = Input.GetAxisRaw("Vertical") + touchGas;
    float steer = Input.GetAxisRaw("Horizontal") + touchSteer;
    if(Input.GetKey(KeyCode.Space)) speed = Mathf.MoveTowards(speed,0f,60f*Time.deltaTime);
    else speed += Mathf.Clamp(gas,-1f,1f)*accel*Time.deltaTime;
    speed -= speed*0.35f*Time.deltaTime; // drag
    speed = Mathf.Clamp(speed,-14f,maxSpeed*(Input.GetKey(KeyCode.LeftShift)?1.5f:1f));
    float grip = Mathf.Clamp01(Mathf.Abs(speed)/8f);
    transform.Rotate(0f, steer*turn*grip*Mathf.Sign(speed==0?1:speed)*Time.deltaTime, 0f);
    transform.position += transform.forward*speed*Time.deltaTime;
    var p=transform.position; p.y=0.55f; p.x=Mathf.Clamp(p.x,-1050f,1050f); p.z=Mathf.Clamp(p.z,-650f,650f); transform.position=p;
  }
}
