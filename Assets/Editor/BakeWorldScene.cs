using UnityEditor;
using UnityEngine;
// Max: "Stop coding everything" -- everything visual is a model
// asset (Assets/Resources/Models/*.obj, baked by Tools/*.py or
// imported CC0). Runtime code only places model assets + runs
// gameplay/UI/physics/traffic. This editor tool bakes the world
// into the open scene so it is VISIBLE IN THE EDITOR without
// pressing Play: terrain, rivers, real downtowns and landmarks
// as instances of the same model assets the game loads.
// Menu: Scaled America > Bake World Into Scene (editor only,
// never shipped in the player; delete the "BakedWorld" root
// before building if you do not want it saved in the scene --
// the runtime builds its own copy either way).
public static class BakeWorldScene {
  [MenuItem("Scaled America/Bake World Into Scene")]
  public static void Bake() {
    var old = GameObject.Find("BakedWorld");
    if (old) Object.DestroyImmediate(old);
    var root = new GameObject("BakedWorld");
    Place(root.transform, "terrain_america", Vector3.zero, 1f, 0f);
    Place(root.transform, "sea_plane",
          new Vector3(-CityData.WorldOffset.x, 0f,
                      -CityData.WorldOffset.z - 6000f), 1f, 0f);
    foreach (var r in new[] { "river_mississippi", "river_missouri",
        "river_colorado", "river_riogrande", "river_hudson",
        "river_eastriver", "river_columbia", "river_ohio",
        "river_potomac", "river_delaware", "river_tennessee",
        "river_arkansas", "river_snake", "river_sacramento" })
      Place(root.transform, r, Vector3.zero, 1f, 0f);
    foreach (var c in CityData.Cities) {
      Vector3 p = CityData.Proj(c.lat, c.lon);
      RealCities.Info info;
      if (RealCities.ByCity.TryGetValue(c.n, out info))
        Place(root.transform, info.model, p, 1f, 0f);
      else if (c.pop >= 0.9f)
        Place(root.transform, "city_grid", p, 1f, 0f);
    }
    // hero taxi at the NYC spawn so the editor view starts there
    RealCities.Info nyc = RealCities.ByCity["New York City"];
    Vector3 spawn = CityData.Proj(40.71f, -74.01f) +
      new Vector3(nyc.spawn.x, 0.34f, nyc.spawn.y);
    Place(root.transform, "taxi_body", spawn, 1f, nyc.spawnYaw);
    Place(root.transform, "taxi_checker", spawn, 1f, nyc.spawnYaw);
    Selection.activeGameObject = root;
    Debug.Log("BakedWorld: model assets placed (terrain, rivers, " +
              "downtowns, taxi). Runtime code only places these " +
              "same assets + gameplay; no procedural geometry.");
  }
  static void Place(Transform parent, string model, Vector3 pos,
                    float scale, float rotY) {
    var tpl = Resources.Load<GameObject>("Models/" + model);
    if (!tpl) { Debug.LogWarning("missing model " + model); return; }
    var go = (GameObject)PrefabUtility.InstantiatePrefab(tpl);
    go.name = model;
    go.transform.SetParent(parent, false);
    go.transform.position = pos;
    go.transform.localScale = Vector3.one * scale;
    go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
  }
}
