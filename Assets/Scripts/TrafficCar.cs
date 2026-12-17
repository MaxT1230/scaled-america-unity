using UnityEngine;
// Drives back and forth along one road segment, offset to the right lane.
public class TrafficCar : MonoBehaviour {
  public Vector3 a,b; public float t,speed=0.012f; int dir=1;
  void Update(){
    t+=speed*dir*Time.deltaTime*10f;
    if(t>1f){t=1f;dir=-1;} if(t<0f){t=0f;dir=1;}
    Vector3 pos=Vector3.Lerp(a,b,t);
    Vector3 fwd=(b-a).normalized*dir;
    Vector3 right=new Vector3(fwd.z,0f,-fwd.x);
    transform.position=pos+right*2.2f+Vector3.up*0.55f;
    if(fwd.sqrMagnitude>0.01f) transform.rotation=Quaternion.LookRotation(fwd);
  }
}
