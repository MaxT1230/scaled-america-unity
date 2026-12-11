using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Scaled America Road Trip - Unity version by Max Tempelman (@max_111403)
// Put this on ONE empty GameObject in an empty scene and press Play.
// Everything (world, cities, roads, taxi, HUD) is built from code at runtime.
public class GameBootstrap : MonoBehaviour {
  readonly Dictionary<string,Vector3> cityPos=new Dictionary<string,Vector3>();
  TaxiController taxi; Light sun; Text hud, fareText; RectTransform mapDot, mapTarget;
  int cash=100, fareFrom=-1, fareTo=-1; bool hasPassenger; float dayT=0.35f;
  static Material Mat(Color c){ var m=new Material(Shader.Find("Standard")); m.color=c; return m; }
  static GameObject Box(Transform parent,string name,Vector3 pos,Vector3 scale,Color c,float rotY=0f){
    var g=GameObject.CreatePrimitive(PrimitiveType.Cube); g.name=name; g.transform.SetParent(parent);
    g.transform.position=pos; g.transform.localScale=scale; g.transform.rotation=Quaternion.Euler(0f,rotY,0f);
    g.GetComponent<Renderer>().material=Mat(c); return g;
  }
  void Start(){
    Random.InitState(111403);
    // --- light / sky ---
    sun=new GameObject("Sun").AddComponent<Light>(); sun.type=LightType.Directional; sun.intensity=1.15f;
    RenderSettings.ambientLight=new Color(0.55f,0.6f,0.7f);
    Camera.main.backgroundColor=new Color(0.45f,0.7f,0.95f); Camera.main.farClipPlane=2500f;
    // --- ground: ocean + scaled USA landmass (big rounded slab; cities sit at real lat/lon) ---
    var world=new GameObject("World").transform;
    Box(world,"Ocean",new Vector3(0,-1.2f,0),new Vector3(2400,1,1500),new Color(0.1f,0.35f,0.65f));
    Box(world,"USA",new Vector3(-40,-0.55f,10),new Vector3(1850,1,980),new Color(0.35f,0.62f,0.32f));
    Box(world,"DesertWest",new Vector3(-620,-0.45f,-60),new Vector3(520,1,520),new Color(0.85f,0.72f,0.45f));
    Box(world,"Florida",new Vector3(560,-0.45f,-330),new Vector3(90,1,300),new Color(0.4f,0.7f,0.35f),-12f);
    // --- cities: skyline blocks scaled by population + name label ---
    foreach(var c in CityData.Cities){
      Vector3 p=CityData.Proj(c.lat,c.lon); cityPos[c.n]=p;
      var city=new GameObject(c.n); city.transform.SetParent(world); city.transform.position=p;
      Box(city.transform,"Pad",p+Vector3.up*0.06f,new Vector3(26,0.12f,26),new Color(0.55f,0.55f,0.58f));
      int blocks=Mathf.Clamp(Mathf.RoundToInt(4+c.pop*2.2f),4,42);
      for(int i=0;i<blocks;i++){
        float h=Random.Range(3f,6f+c.pop*2.4f);
        Vector3 bp=p+new Vector3(Random.Range(-10f,10f),h/2f,Random.Range(-10f,10f));
        float shade=Random.Range(0.45f,0.9f);
        Box(city.transform,"Building",bp,new Vector3(Random.Range(2f,4f),h,Random.Range(2f,4f)),
            new Color(shade,shade*Random.Range(0.85f,1f),shade*Random.Range(0.9f,1.1f)));
      }
      var label=new GameObject("Label"); label.transform.SetParent(city.transform);
      label.transform.position=p+Vector3.up*(14f+c.pop);
      var tm=label.AddComponent<TextMesh>(); tm.text=c.n; tm.fontSize=48; tm.characterSize=0.55f;
      tm.anchor=TextAnchor.MiddleCenter; tm.color=Color.white;
      label.AddComponent<Billboard>();
    }
    // --- roads: asphalt strips between real interstate city pairs ---
    var roads=new GameObject("Roads").transform; roads.SetParent(world);
    foreach(var r in CityData.Roads){
      if(!cityPos.ContainsKey(r.a)||!cityPos.ContainsKey(r.b)) continue;
      Vector3 a=cityPos[r.a], b=cityPos[r.b]; Vector3 mid=(a+b)/2f; float len=Vector3.Distance(a,b);
      float ang=Mathf.Atan2(b.x-a.x,b.z-a.z)*Mathf.Rad2Deg;
      Box(roads,r.hw+" "+r.a+"-"+r.b,mid+Vector3.up*0.09f,new Vector3(7f,0.18f,len),new Color(0.16f,0.16f,0.18f),ang);
      Box(roads,"CenterLine",mid+Vector3.up*0.2f,new Vector3(0.35f,0.05f,len),new Color(1f,0.85f,0.2f),ang);
    }
    // --- traffic ---
    Color[] carCols={Color.red,Color.blue,Color.white,Color.black,new Color(0.2f,0.8f,0.3f),new Color(0.9f,0.5f,0.1f)};
    for(int i=0;i<60;i++){
      var r=CityData.Roads[Random.Range(0,CityData.Roads.Length)];
      if(!cityPos.ContainsKey(r.a)||!cityPos.ContainsKey(r.b)) continue;
      var car=BuildCar(carCols[i%carCols.Length],false);
      var tc=car.AddComponent<TrafficCar>(); tc.a=cityPos[r.a]; tc.b=cityPos[r.b];
      tc.t=Random.value; tc.speed=Random.Range(0.006f,0.016f);
    }
    // --- player NYC taxi, start in New York City facing west ---
    var taxiGo=BuildCar(new Color(1f,0.78f,0.05f),true);
    taxiGo.transform.position=cityPos["New York City"]+new Vector3(0,0.55f,-16f);
    taxiGo.transform.rotation=Quaternion.Euler(0f,-90f,0f);
    taxi=taxiGo.AddComponent<TaxiController>();
    var chase=Camera.main.gameObject.AddComponent<ChaseCamera>(); chase.target=taxiGo.transform;
    BuildHud(); NewFare();
  }
  GameObject BuildCar(Color body,bool isTaxi){
    var car=new GameObject(isTaxi?"NYC Taxi":"Traffic");
    Box(car.transform,"Body",new Vector3(0,0.45f,0),new Vector3(1.9f,0.75f,4.4f),body);
    Box(car.transform,"Cabin",new Vector3(0,1.1f,-0.2f),new Vector3(1.7f,0.7f,2.2f),new Color(0.08f,0.12f,0.18f));
    foreach(var w in new[]{new Vector3(-0.95f,0.35f,1.45f),new Vector3(0.95f,0.35f,1.45f),
                           new Vector3(-0.95f,0.35f,-1.45f),new Vector3(0.95f,0.35f,-1.45f)}){
      var wheel=GameObject.CreatePrimitive(PrimitiveType.Cylinder); wheel.transform.SetParent(car.transform);
      wheel.transform.localPosition=w; wheel.transform.localScale=new Vector3(0.7f,0.25f,0.7f);
      wheel.transform.rotation=Quaternion.Euler(0f,0f,90f);
      wheel.GetComponent<Renderer>().material=Mat(Color.black);
    }
    if(isTaxi){
      Box(car.transform,"RoofSign",new Vector3(0,1.75f,-0.2f),new Vector3(1.1f,0.4f,0.5f),Color.white);
      for(int i=0;i<8;i++){ // checker stripe
        Color cc=i%2==0?Color.black:Color.white;
        Box(car.transform,"Checker",new Vector3(-0.97f,0.45f,-1.75f+i*0.5f),new Vector3(0.04f,0.35f,0.5f),cc);
        Box(car.transform,"Checker",new Vector3(0.97f,0.45f,-1.75f+i*0.5f),new Vector3(0.04f,0.35f,0.5f),cc);
      }
      var sign=new GameObject("TaxiText"); sign.transform.SetParent(car.transform);
      sign.transform.localPosition=new Vector3(0,1.75f,0.08f);
      var tm=sign.AddComponent<TextMesh>(); tm.text="TAXI"; tm.fontSize=32; tm.characterSize=0.22f;
      tm.anchor=TextAnchor.MiddleCenter; tm.color=Color.black;
    }
    return car;
  }
  void BuildHud(){
    var canvas=new GameObject("HUD").AddComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay;
    canvas.gameObject.AddComponent<CanvasScaler>(); canvas.gameObject.AddComponent<GraphicRaycaster>();
    if(!UnityEngine.EventSystems.EventSystem.current){ var es=new GameObject("EventSystem"); es.AddComponent<UnityEngine.EventSystems.EventSystem>(); es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>(); }
    hud=MakeText(canvas.transform,"",new Vector2(16,-16),TextAnchor.UpperLeft,26);
    fareText=MakeText(canvas.transform,"",new Vector2(0,-16),TextAnchor.UpperCenter,24);
    // minimap: dark panel top-right, yellow dot = you, green dot = fare target
    var map=new GameObject("Minimap"); map.transform.SetParent(canvas.transform);
    var img=map.AddComponent<Image>(); img.color=new Color(0f,0f,0f,0.55f);
    var rt=map.GetComponent<RectTransform>(); rt.anchorMin=rt.anchorMax=new Vector2(1,1);
    rt.pivot=new Vector2(1,1); rt.anchoredPosition=new Vector2(-16,-16); rt.sizeDelta=new Vector2(260,170);
    mapTarget=MakeDot(map.transform,Color.green); mapDot=MakeDot(map.transform,Color.yellow);
    // touch buttons (work with mouse too): GAS/BRAKE right, steer left
    MakeButton(canvas.transform,"◀",new Vector2(30,110),v=>taxi.touchSteer=v?-1f:0f);
    MakeButton(canvas.transform,"▶",new Vector2(150,110),v=>taxi.touchSteer=v?1f:0f);
    MakeButton(canvas.transform,"BRAKE",new Vector2(-170,110),v=>taxi.touchGas=v?-1f:0f,true);
    MakeButton(canvas.transform,"GAS",new Vector2(-30,110),v=>taxi.touchGas=v?1f:0f,true);
  }
  Text MakeText(Transform parent,string s,Vector2 pos,TextAnchor anchor,int size){
    var g=new GameObject("Text"); g.transform.SetParent(parent);
    var t=g.AddComponent<Text>(); t.text=s; t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if(!t.font) t.font=Resources.GetBuiltinResource<Font>("Arial.ttf");
    t.fontSize=size; t.color=Color.white; t.alignment=anchor;
    var rt=g.GetComponent<RectTransform>();
    rt.anchorMin=rt.anchorMax=new Vector2(anchor==TextAnchor.UpperCenter?0.5f:0f,1f);
    rt.pivot=new Vector2(anchor==TextAnchor.UpperCenter?0.5f:0f,1f);
    rt.anchoredPosition=pos; rt.sizeDelta=new Vector2(700,90); return t;
  }
  RectTransform MakeDot(Transform parent,Color c){
    var g=new GameObject("Dot"); g.transform.SetParent(parent);
    g.AddComponent<Image>().color=c;
    var rt=g.GetComponent<RectTransform>(); rt.sizeDelta=new Vector2(9,9); return rt;
  }
  void MakeButton(Transform parent,string label,Vector2 pos,System.Action<bool> onHold,bool right=false){
    var g=new GameObject(label); g.transform.SetParent(parent);
    g.AddComponent<Image>().color=new Color(0f,0f,0f,0.45f);
    var btn=g.AddComponent<Button>();
    var rt=g.GetComponent<RectTransform>();
    rt.anchorMin=rt.anchorMax=new Vector2(right?1f:0f,0f); rt.pivot=new Vector2(right?1f:0f,0f);
    rt.anchoredPosition=pos; rt.sizeDelta=new Vector2(110,90);
    var t=MakeText(g.transform,label,Vector2.zero,TextAnchor.MiddleCenter,24);
    t.rectTransform.anchorMin=Vector2.zero; t.rectTransform.anchorMax=Vector2.one; t.rectTransform.sizeDelta=Vector2.zero;
    var trigger=g.AddComponent<UnityEngine.EventSystems.EventTrigger>();
    var down=new UnityEngine.EventSystems.EventTrigger.Entry{eventID=UnityEngine.EventSystems.EventTriggerType.PointerDown};
    down.callback.AddListener(_=>onHold(true)); trigger.triggers.Add(down);
    var up=new UnityEngine.EventSystems.EventTrigger.Entry{eventID=UnityEngine.EventSystems.EventTriggerType.PointerUp};
    up.callback.AddListener(_=>onHold(false)); trigger.triggers.Add(up);
  }
  void NewFare(){
    fareFrom=NearestCity(taxi.transform.position);
    do{ fareTo=Random.Range(0,CityData.Cities.Length); }while(fareTo==fareFrom);
    hasPassenger=false;
  }
  int NearestCity(Vector3 p){ int best=0; float bd=1e9f;
    for(int i=0;i<CityData.Cities.Length;i++){ float d=Vector3.Distance(p,CityData.Proj(CityData.Cities[i].lat,CityData.Cities[i].lon));
      if(d<bd){bd=d;best=i;} } return best; }
  void Update(){
    if(!taxi) return;
    // day/night cycle (~4 min)
    dayT=(dayT+Time.deltaTime/240f)%1f;
    float sunA=dayT*360f-90f;
    sun.transform.rotation=Quaternion.Euler(sunA,-30f,0f);
    float daylight=Mathf.Clamp01(Mathf.Sin(dayT*Mathf.PI*2f)*1.6f+0.25f);
    sun.intensity=0.15f+daylight; RenderSettings.ambientLight=Color.Lerp(new Color(0.12f,0.14f,0.25f),new Color(0.55f,0.6f,0.7f),daylight);
    Camera.main.backgroundColor=Color.Lerp(new Color(0.03f,0.05f,0.14f),new Color(0.45f,0.7f,0.95f),daylight);
    // fare logic: drive to pickup city, then to destination
    int target=hasPassenger?fareTo:fareFrom;
    Vector3 tp=CityData.Proj(CityData.Cities[target].lat,CityData.Cities[target].lon);
    float dist=Vector3.Distance(taxi.transform.position,tp);
    if(dist<18f && taxi.Mph<6f){
      if(!hasPassenger){ hasPassenger=true; }
      else { int pay=Mathf.RoundToInt(40+Vector3.Distance(CityData.Proj(CityData.Cities[fareFrom].lat,CityData.Cities[fareFrom].lon),tp)*0.6f);
             cash+=pay; NewFare(); }
    }
    string near=CityData.Cities[NearestCity(taxi.transform.position)].n;
    hud.text="$"+cash+"   "+Mathf.RoundToInt(taxi.Mph)+" MPH\n"+near+"\nWASD drive · Shift turbo · Space brake · C camera";
    fareText.text=hasPassenger?("Take passenger to "+CityData.Cities[fareTo].n+", "+CityData.Cities[fareTo].s+"  ("+Mathf.RoundToInt(dist)+" mi)")
                              :("Pick up fare in "+CityData.Cities[fareFrom].n+", "+CityData.Cities[fareFrom].s+"  ("+Mathf.RoundToInt(dist)+" mi)");
    // minimap dots (world x -950..950, z -600..600 -> panel 260x170)
    mapDot.anchoredPosition=new Vector2((taxi.transform.position.x/950f*0.5f+0.5f)*260f-130f,(taxi.transform.position.z/600f*0.5f+0.5f)*170f-85f);
    mapTarget.anchoredPosition=new Vector2((tp.x/950f*0.5f+0.5f)*260f-130f,(tp.z/600f*0.5f+0.5f)*170f-85f);
  }
}
public class Billboard : MonoBehaviour {
  void LateUpdate(){ if(Camera.main) transform.rotation=Camera.main.transform.rotation; }
}
