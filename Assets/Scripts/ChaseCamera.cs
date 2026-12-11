using UnityEngine;
public class ChaseCamera : MonoBehaviour {
  public Transform target; public int mode; // 0 chase 1 hood 2 top (C key)
  void LateUpdate(){
    if(!target) return;
    if(Input.GetKeyDown(KeyCode.C)) mode=(mode+1)%3;
    Vector3 want; Quaternion look;
    if(mode==1){ want=target.position+target.forward*1.2f+Vector3.up*1.4f; look=target.rotation; }
    else if(mode==2){ want=target.position+Vector3.up*90f; look=Quaternion.Euler(90f,target.eulerAngles.y,0f); }
    else { want=target.position-target.forward*13f+Vector3.up*6f; look=Quaternion.LookRotation(target.position+Vector3.up*1.5f-want); }
    transform.position=Vector3.Lerp(transform.position,want,1f-Mathf.Exp(-6f*Time.deltaTime));
    transform.rotation=Quaternion.Slerp(transform.rotation,look,1f-Mathf.Exp(-8f*Time.deltaTime));
  }
}
