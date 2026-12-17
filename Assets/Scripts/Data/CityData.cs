using UnityEngine;
// Real city/road data extracted from the HTML game (122 cities, lat/lon).
public static class CityData {
 public struct City{public string n,s;public float lat,lon,pop;public City(string n,string s,float la,float lo,float p){this.n=n;this.s=s;lat=la;lon=lo;pop=p;}}
 public struct Road{public string a,b,hw;public Road(string a,string b,string h){this.a=a;this.b=b;hw=h;}}
 // ---- Max's scale: 1 real minute = 1 game hour ----
 // 34 world units = 1 real mile. At a 65 MPH cruise the taxi covers
 // 65 game-miles per game-hour = 65 miles per real minute, so a
 // 300-mile / 5-game-hour trip takes ~4.6 real minutes and NYC->LA
 // (~2,800 road miles) takes ~43 real minutes at cruise.
 // Speed conversion: u/s = MPH * UnitsPerMile / 60, because one
 // game hour passes in 60 real seconds.
 public const float UnitsPerMile=34f;
 public const float MilesPerDegreeLat=69f;
 public const float CLON=-98.5f,CLAT=38.8f;
 // longitude degrees shrink with latitude; bake cos(38.8) in so
 // east-west and north-south miles use the same units-per-mile.
 public const float KX=UnitsPerMile*MilesPerDegreeLat*0.7799f; // ~1830 u/deg lon
 public const float KZ=UnitsPerMile*MilesPerDegreeLat;         // 2346 u/deg lat
 // World is recentered so New York City (spawn) sits at the origin
 // instead of x~+44,800: keeps float precision and camera math sane
 // in WebGL shaders. All relative geography/scale is unchanged.
 public static readonly Vector3 WorldOffset=new Vector3((-74.01f-CLON)*KX,0f,(40.71f-CLAT)*KZ);
 public static Vector3 Proj(float lat,float lon){return new Vector3((lon-CLON)*KX,0f,(lat-CLAT)*KZ)-WorldOffset;}
 public static float MphToUps(float mph){return mph*UnitsPerMile/60f;}
 public static float UpsToMph(float ups){return ups*60f/UnitsPerMile;}
 public static float MilesBetween(Vector3 a,Vector3 b){return Vector3.Distance(a,b)/UnitsPerMile;}
 public static readonly City[] Cities={
  new City("New York City","NY",40.71f,-74.01f,19.5f),
  new City("Boston","MA",42.36f,-71.06f,4.9f),
  new City("Philadelphia","PA",39.95f,-75.17f,6.2f),
  new City("Washington","DC",38.90f,-77.04f,6.4f),
  new City("Charlotte","NC",35.23f,-80.84f,2.9f),
  new City("Atlanta","GA",33.75f,-84.39f,6.1f),
  new City("Jacksonville","FL",30.33f,-81.66f,1.7f),
  new City("Orlando","FL",28.54f,-81.38f,2.9f),
  new City("Miami","FL",25.76f,-80.19f,6.2f),
  new City("Nashville","TN",36.16f,-86.78f,2.0f),
  new City("Memphis","TN",35.15f,-90.05f,1.3f),
  new City("New Orleans","LA",29.95f,-90.07f,1.3f),
  new City("Houston","TX",29.76f,-95.37f,7.3f),
  new City("Dallas","TX",32.78f,-96.80f,7.6f),
  new City("Austin","TX",30.27f,-97.74f,2.4f),
  new City("Oklahoma City","OK",35.47f,-97.52f,1.4f),
  new City("Kansas City","MO",39.10f,-94.58f,2.2f),
  new City("St. Louis","MO",38.63f,-90.20f,2.8f),
  new City("Chicago","IL",41.88f,-87.63f,9.5f),
  new City("Detroit","MI",42.33f,-83.05f,4.3f),
  new City("Minneapolis","MN",44.98f,-93.27f,3.7f),
  new City("Denver","CO",39.74f,-104.99f,3.0f),
  new City("Salt Lake City","UT",40.76f,-111.89f,2.7f),
  new City("Phoenix","AZ",33.45f,-112.07f,5.1f),
  new City("Las Vegas","NV",36.17f,-115.14f,2.3f),
  new City("Los Angeles","CA",34.05f,-118.24f,13.2f),
  new City("San Diego","CA",32.72f,-117.16f,3.3f),
  new City("San Francisco","CA",37.77f,-122.42f,4.7f),
  new City("Sacramento","CA",38.58f,-121.49f,2.4f),
  new City("Portland","OR",45.52f,-122.68f,2.5f),
  new City("Seattle","WA",47.61f,-122.33f,4.1f),
  new City("Albuquerque","NM",35.08f,-106.65f,0.9f),
  new City("El Paso","TX",31.76f,-106.49f,0.9f),
  new City("Flagstaff","AZ",35.20f,-111.65f,0.2f),
  new City("Rapid City","SD",44.08f,-103.23f,0.2f),
  new City("Omaha","NE",41.26f,-95.93f,1.0f),
  new City("Cleveland","OH",41.50f,-81.69f,2.1f),
  new City("Albany","NY",42.65f,-73.76f,0.9f),
  new City("Portland (Maine)","ME",43.66f,-70.26f,0.5f),
  new City("Bangor","ME",44.80f,-68.77f,0.2f),
  new City("Concord","NH",43.21f,-71.54f,0.2f),
  new City("Burlington","VT",44.48f,-73.21f,0.2f),
  new City("Providence","RI",41.82f,-71.41f,1.6f),
  new City("Hartford","CT",41.76f,-72.67f,1.2f),
  new City("Buffalo","NY",42.89f,-78.88f,1.1f),
  new City("Syracuse","NY",43.05f,-76.15f,0.7f),
  new City("Atlantic City","NJ",39.36f,-74.42f,0.3f),
  new City("Harrisburg","PA",40.27f,-76.88f,0.6f),
  new City("Pittsburgh","PA",40.44f,-79.99f,2.4f),
  new City("Richmond","VA",37.54f,-77.44f,1.3f),
  new City("Virginia Beach","VA",36.85f,-75.98f,1.5f),
  new City("Asheville","NC",35.60f,-82.32f,0.5f),
  new City("Myrtle Beach","SC",33.69f,-78.88f,0.5f),
  new City("Charleston","SC",32.78f,-79.93f,0.8f),
  new City("Columbia","SC",34.00f,-81.03f,0.8f),
  new City("Savannah","GA",32.08f,-81.09f,0.4f),
  new City("Augusta","GA",33.47f,-81.97f,0.6f),
  new City("Tallahassee","FL",30.44f,-84.28f,0.4f),
  new City("Pensacola","FL",30.42f,-87.22f,0.5f),
  new City("Tampa","FL",27.95f,-82.46f,3.2f),
  new City("Fort Myers","FL",26.64f,-81.87f,0.8f),
  new City("Key West","FL",24.56f,-81.78f,0.1f),
  new City("Mobile","AL",30.69f,-88.04f,0.4f),
  new City("Birmingham","AL",33.52f,-86.80f,1.1f),
  new City("Montgomery","AL",32.38f,-86.30f,0.4f),
  new City("Baton Rouge","LA",30.45f,-91.15f,0.9f),
  new City("Shreveport","LA",32.53f,-93.75f,0.4f),
  new City("Jackson","MS",32.30f,-90.18f,0.6f),
  new City("Little Rock","AR",34.75f,-92.29f,0.7f),
  new City("Fort Smith","AR",35.39f,-94.40f,0.3f),
  new City("Knoxville","TN",35.96f,-83.92f,0.9f),
  new City("Louisville","KY",38.25f,-85.76f,1.4f),
  new City("Cincinnati","OH",39.10f,-84.51f,2.3f),
  new City("Columbus","OH",39.96f,-83.00f,2.1f),
  new City("Indianapolis","IN",39.77f,-86.16f,2.1f),
  new City("Milwaukee","WI",43.04f,-87.91f,1.6f),
  new City("Green Bay","WI",44.51f,-88.02f,0.3f),
  new City("Duluth","MN",46.79f,-92.10f,0.3f),
  new City("Des Moines","IA",41.59f,-93.62f,0.7f),
  new City("Springfield","MO",37.21f,-93.29f,0.5f),
  new City("Wichita","KS",37.69f,-97.34f,0.6f),
  new City("Topeka","KS",39.05f,-95.68f,0.2f),
  new City("Lincoln","NE",40.81f,-96.70f,0.3f),
  new City("Tulsa","OK",36.15f,-95.99f,1.0f),
  new City("San Antonio","TX",29.42f,-98.49f,2.6f),
  new City("Corpus Christi","TX",27.80f,-97.40f,0.4f),
  new City("Laredo","TX",27.51f,-99.51f,0.3f),
  new City("Waco","TX",31.55f,-97.15f,0.3f),
  new City("Midland","TX",32.00f,-102.08f,0.3f),
  new City("Amarillo","TX",35.22f,-101.83f,0.3f),
  new City("Lubbock","TX",33.58f,-101.85f,0.3f),
  new City("Santa Fe","NM",35.69f,-105.94f,0.2f),
  new City("Tucson","AZ",32.22f,-110.97f,1.0f),
  new City("Yuma","AZ",32.69f,-114.62f,0.2f),
  new City("Colorado Springs","CO",38.83f,-104.82f,0.8f),
  new City("Pueblo","CO",38.27f,-104.61f,0.2f),
  new City("Grand Junction","CO",39.06f,-108.55f,0.2f),
  new City("Cheyenne","WY",41.14f,-104.82f,0.1f),
  new City("Casper","WY",42.85f,-106.33f,0.1f),
  new City("Jackson Hole","WY",43.48f,-110.76f,0.1f),
  new City("Bozeman","MT",45.68f,-111.04f,0.1f),
  new City("Billings","MT",45.78f,-108.50f,0.2f),
  new City("Great Falls","MT",47.51f,-111.28f,0.1f),
  new City("Missoula","MT",46.87f,-113.99f,0.1f),
  new City("Helena","MT",46.59f,-112.04f,0.1f),
  new City("Bismarck","ND",46.81f,-100.78f,0.1f),
  new City("Fargo","ND",46.88f,-96.79f,0.3f),
  new City("Sioux Falls","SD",43.55f,-96.73f,0.3f),
  new City("Boise","ID",43.62f,-116.20f,0.8f),
  new City("Twin Falls","ID",42.56f,-114.46f,0.1f),
  new City("Reno","NV",39.53f,-119.81f,0.5f),
  new City("Elko","NV",40.83f,-115.76f,0.1f),
  new City("St. George","UT",37.10f,-113.58f,0.2f),
  new City("Fresno","CA",36.74f,-119.79f,1.0f),
  new City("Redding","CA",40.59f,-122.39f,0.2f),
  new City("Eugene","OR",44.05f,-123.09f,0.4f),
  new City("Medford","OR",42.33f,-122.87f,0.2f),
  new City("Bend","OR",44.06f,-121.31f,0.2f),
  new City("Spokane","WA",47.66f,-117.43f,0.6f),
  new City("Yakima","WA",46.60f,-120.51f,0.3f),
  new City("Olympia","WA",47.04f,-122.90f,0.3f),
  new City("Bellingham","WA",48.75f,-122.48f,0.2f),
 };
 public static readonly Road[] Roads={
  new Road("Miami","Orlando","FL TPK"),
  new Road("Orlando","Jacksonville","I-95"),
  new Road("Jacksonville","Charlotte","I-95·I-77"),
  new Road("Charlotte","Washington","I-85·I-95"),
  new Road("Washington","Philadelphia","I-95"),
  new Road("Philadelphia","New York City","I-95"),
  new Road("New York City","Boston","I-95"),
  new Road("New York City","Albany","I-87"),
  new Road("Albany","Boston","I-90"),
  new Road("Albany","Cleveland","I-90"),
  new Road("Cleveland","Chicago","I-90"),
  new Road("Chicago","Detroit","I-94"),
  new Road("Detroit","Cleveland","I-90"),
  new Road("Minneapolis","Chicago","I-94"),
  new Road("Seattle","Rapid City","I-90"),
  new Road("Rapid City","Minneapolis","I-90"),
  new Road("San Francisco","Sacramento","I-80"),
  new Road("Sacramento","Salt Lake City","I-80"),
  new Road("Salt Lake City","Omaha","I-80"),
  new Road("Omaha","Chicago","I-80"),
  new Road("Denver","Omaha","I-76·I-80"),
  new Road("Salt Lake City","Denver","I-70"),
  new Road("Denver","Kansas City","I-70"),
  new Road("Kansas City","St. Louis","I-70"),
  new Road("St. Louis","Washington","I-70·I-270"),
  new Road("Los Angeles","Flagstaff","I-40"),
  new Road("Flagstaff","Albuquerque","I-40"),
  new Road("Albuquerque","Oklahoma City","I-40"),
  new Road("Oklahoma City","Memphis","I-40"),
  new Road("Memphis","Nashville","I-40"),
  new Road("Nashville","Charlotte","I-40"),
  new Road("Los Angeles","Phoenix","I-10"),
  new Road("Phoenix","El Paso","I-10"),
  new Road("El Paso","Houston","I-10"),
  new Road("Houston","New Orleans","I-10"),
  new Road("New Orleans","Jacksonville","I-10"),
  new Road("Seattle","Portland","I-5"),
  new Road("Portland","Sacramento","I-5"),
  new Road("Sacramento","Los Angeles","I-5"),
  new Road("Los Angeles","San Diego","I-5"),
  new Road("Minneapolis","Kansas City","I-35"),
  new Road("Kansas City","Oklahoma City","I-35"),
  new Road("Oklahoma City","Dallas","I-35"),
  new Road("Dallas","Austin","I-35"),
  new Road("Dallas","Houston","I-45"),
  new Road("Detroit","Atlanta","I-75"),
  new Road("Atlanta","Orlando","I-75·I-4"),
  new Road("Atlanta","Charlotte","I-85"),
  new Road("Salt Lake City","Las Vegas","I-15"),
  new Road("Las Vegas","Los Angeles","I-15"),
  new Road("Denver","Albuquerque","I-25"),
  new Road("Albuquerque","El Paso","I-25"),
  new Road("Chicago","St. Louis","US-66"),
  new Road("St. Louis","Oklahoma City","US-66"),
  new Road("Memphis","St. Louis","I-55"),
  new Road("New Orleans","Memphis","I-55"),
  new Road("Nashville","Atlanta","I-24"),
  new Road("New Orleans","Atlanta","I-59"),
  new Road("Flagstaff","Phoenix","I-17"),
  new Road("Las Vegas","Phoenix","US-93"),
  new Road("Flagstaff","Las Vegas","US-93"),
  new Road("Portland","Salt Lake City","I-84"),
  new Road("Omaha","Kansas City","I-29"),
  new Road("El Paso","Dallas","I-10·I-20"),
  new Road("Dallas","Memphis","I-30"),
  new Road("Phoenix","San Diego","I-8"),
  new Road("Las Vegas","Salt Lake City","I-15"),
  new Road("Houston","Austin","US-290"),
  new Road("San Diego","Phoenix","I-8"),
  // CONNECT ALL CITIES (Max, 2026-12-17): every one of the 122
  // cities joins the interstate network (nearest-neighbour links
  // with their real interstate/US-highway numbers), no isolated
  // cities. Validated as one connected graph in validate_world.py.
  new Road("Boston","Providence","I-95"), // connect-all
  new Road("Seattle","Olympia","I-5"), // connect-all
  new Road("Omaha","Lincoln","I-80"), // connect-all
  new Road("Albuquerque","Santa Fe","I-25"), // connect-all
  new Road("Philadelphia","Atlantic City","US-40"), // connect-all
  new Road("Kansas City","Topeka","I-70"), // connect-all
  new Road("Denver","Colorado Springs","I-25"), // connect-all
  new Road("Colorado Springs","Pueblo","I-25"), // connect-all
  new Road("Boston","Concord","I-93"), // connect-all
  new Road("New Orleans","Baton Rouge","I-10"), // connect-all
  new Road("Providence","Hartford","I-91"), // connect-all
  new Road("Orlando","Tampa","I-4"), // connect-all
  new Road("Austin","San Antonio","I-35"), // connect-all
  new Road("Concord","Portland (Maine)","I-95"), // connect-all
  new Road("Seattle","Bellingham","I-5"), // connect-all
  new Road("Chicago","Milwaukee","I-94"), // connect-all
  new Road("Charlotte","Asheville","I-26"), // connect-all
  new Road("Charlotte","Columbia","I-26"), // connect-all
  new Road("Columbia","Augusta","I-20"), // connect-all
  new Road("Dallas","Waco","I-35"), // connect-all
  new Road("Asheville","Knoxville","I-40"), // connect-all
  new Road("Philadelphia","Harrisburg","I-81"), // connect-all
  new Road("Oklahoma City","Tulsa","I-44"), // connect-all
  new Road("Tampa","Fort Myers","I-75"), // connect-all
  new Road("Washington","Richmond","I-95"), // connect-all
  new Road("Richmond","Virginia Beach","I-64"), // connect-all
  new Road("Denver","Cheyenne","I-25"), // connect-all
  new Road("Tulsa","Fort Smith","I-40"), // connect-all
  new Road("Milwaukee","Green Bay","I-43"), // connect-all
  new Road("Columbia","Charleston","I-26"), // connect-all
  new Road("Charleston","Savannah","I-95"), // connect-all
  new Road("Charleston","Myrtle Beach","US-501"), // connect-all
  new Road("Phoenix","Tucson","I-10"), // connect-all
  new Road("Portland","Eugene","I-5"), // connect-all
  new Road("Eugene","Bend","US-97"), // connect-all
  new Road("Las Vegas","St. George","I-15"), // connect-all
  new Road("Sacramento","Reno","I-80"), // connect-all
  new Road("Portland (Maine)","Bangor","I-95"), // connect-all
  new Road("Cleveland","Pittsburgh","I-76"), // connect-all
  new Road("Miami","Key West","US-1"), // connect-all
  new Road("Eugene","Medford","I-5"), // connect-all
  new Road("Seattle","Yakima","I-82"), // connect-all
  new Road("New Orleans","Mobile","I-10"), // connect-all
  new Road("Mobile","Pensacola","I-10"), // connect-all
  new Road("Fort Smith","Little Rock","I-40"), // connect-all
  new Road("Medford","Redding","I-5"), // connect-all
  new Road("Concord","Burlington","I-89"), // connect-all
  new Road("San Antonio","Corpus Christi","I-37"), // connect-all
  new Road("Corpus Christi","Laredo","I-35"), // connect-all
  new Road("Omaha","Des Moines","I-80"), // connect-all
  new Road("Cleveland","Columbus","I-70"), // connect-all
  new Road("Columbus","Cincinnati","I-71"), // connect-all
  new Road("Cincinnati","Louisville","I-71"), // connect-all
  new Road("Cincinnati","Indianapolis","I-70"), // connect-all
  new Road("Tulsa","Wichita","I-35"), // connect-all
  new Road("Atlanta","Birmingham","I-65"), // connect-all
  new Road("Birmingham","Montgomery","I-65"), // connect-all
  new Road("Albany","Syracuse","I-90"), // connect-all
  new Road("San Diego","Yuma","I-8"), // connect-all
  new Road("Baton Rouge","Jackson","I-55"), // connect-all
  new Road("Fort Smith","Springfield","I-44"), // connect-all
  new Road("Minneapolis","Duluth","I-35"), // connect-all
  new Road("Jacksonville","Tallahassee","I-10"), // connect-all
  new Road("Cheyenne","Casper","I-25"), // connect-all
  new Road("Syracuse","Buffalo","I-90"), // connect-all
  new Road("Sacramento","Fresno","CA-99"), // connect-all
  new Road("Omaha","Sioux Falls","I-90"), // connect-all
  new Road("Dallas","Shreveport","I-20"), // connect-all
  new Road("Yakima","Spokane","I-90"), // connect-all
  new Road("Salt Lake City","Twin Falls","I-84"), // connect-all
  new Road("Twin Falls","Boise","I-84"), // connect-all
  new Road("Twin Falls","Elko","I-80"), // connect-all
  new Road("Spokane","Missoula","I-90"), // connect-all
  new Road("Missoula","Helena","I-15"), // connect-all
  new Road("Helena","Great Falls","I-15"), // connect-all
  new Road("Helena","Bozeman","I-90"), // connect-all
  new Road("Bozeman","Billings","I-90"), // connect-all
  new Road("Bozeman","Jackson Hole","US-191"), // connect-all
  new Road("Denver","Grand Junction","I-70"), // connect-all
  new Road("Santa Fe","Amarillo","I-40"), // connect-all
  new Road("Amarillo","Lubbock","I-27"), // connect-all
  new Road("Lubbock","Midland","I-20"), // connect-all
  new Road("Sioux Falls","Fargo","I-29"), // connect-all
  new Road("Fargo","Bismarck","I-94"), // connect-all
 };
}