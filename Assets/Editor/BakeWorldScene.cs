using UnityEditor;
using UnityEngine;

// Scaled America editor tools (next40 from-scratch structure).
// World built at runtime from Assets/Resources/Models (exact
// Google Sites game, bigger: 34 units = 1 real mile,
// 1 real minute = 1 game hour). Menus:
//   Scaled America > Bake World Into Scene
//     Terrain/rivers/city grids/taxi under "EditorPreview" so
//     you can SEE and move things without Play. GameBootstrap
//     destroys EditorPreview in Start(), so preview objects
//     never duplicate in the game. Safe to save in the scene.
//   Scaled America > Create Prefabs From Models
//     Real .prefab assets in Assets/Prefabs from hero models.
//   Scaled America > Clear Editor Preview
public static class BakeWorldScene {
  [MenuItem("Scaled America/Bake World Into Scene")]
  public static void Bake() {
    var old = GameObject.Find("EditorPreview");
    if (old) Object.DestroyImmediate(old);
    var root = new GameObject("EditorPreview");
    Place(root.transform, "terrain_america", Vector3.zero);
    Place(root.transform, "sea_plane", new Vector3(0f, -2.8f, 0f));
    foreach (var r in new[] { "river_mississippi", "river_missouri",
        "river_colorado", "river_riogrande", "river_hudson",
        "river_eastriver", "river_columbia", "river_ohio",
        "river_potomac", "river_delaware", "river_tennessee",
        "river_arkansas", "river_snake", "river_sacramento" })
      Place(root.transform, r, Vector3.zero);
    foreach (var c in CityData.Cities) {
      if (c.pop < 0.9f) continue;
      Place(root.transform, "city_grid", CityData.Proj(c.lat, c.lon));
    }
    Vector3 nyc = CityData.Proj(40.71f, -74.01f);
    Place(root.transform, "taxi_body", nyc + new Vector3(0f, 0.5f, 0f));
    Place(root.transform, "taxi_checker", nyc + new Vector3(0f, 0.5f, 0f));
    Selection.activeGameObject = root;
    Debug.Log("EditorPreview baked. Destroyed automatically on Play.");
  }

  [MenuItem("Scaled America/Create Prefabs From Models")]
  public static void CreatePrefabs() {
    if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
      AssetDatabase.CreateFolder("Assets", "Prefabs");
    foreach (var model in new[] { "taxi_body", "taxi_checker", "wheel",
        "highway_1000", "city_grid", "df_tree", "roadsign",
        "terrain_america" }) {
      var tpl = Resources.Load<GameObject>("Models/" + model);
      if (!tpl) { Debug.LogWarning("missing model " + model); continue; }
      var go = (GameObject)PrefabUtility.InstantiatePrefab(tpl);
      go.name = model;
      PrefabUtility.SaveAsPrefabAsset(go,
        "Assets/Prefabs/" + model + ".prefab");
      Object.DestroyImmediate(go);
    }
    AssetDatabase.Refresh();
    Debug.Log("Prefabs created in Assets/Prefabs.");
  }

  [MenuItem("Scaled America/Clear Editor Preview")]
  public static void Clear() {
    var old = GameObject.Find("EditorPreview");
    if (old) Object.DestroyImmediate(old);
  }

  static void Place(Transform parent, string model, Vector3 pos) {
    var tpl = Resources.Load<GameObject>("Models/" + model);
    if (!tpl) { Debug.LogWarning("missing model " + model); return; }
    var go = (GameObject)PrefabUtility.InstantiatePrefab(tpl);
    go.name = model;
    go.transform.SetParent(parent, false);
    go.transform.position = pos;
  }
}
