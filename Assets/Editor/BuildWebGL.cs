using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Applies player settings whenever the editor opens the project, so the
// GameCI cloud build (which never calls the menu item below) still ships
// with the right product name and 1280x720 default size instead of the
// generated defaults ("workspace", 960x600).
[InitializeOnLoad]
public static class PlayerSettingsSetup {
  static PlayerSettingsSetup() {
    PlayerSettings.companyName = "Max Tempelman";
    PlayerSettings.productName = "Scaled America Road Trip";
    PlayerSettings.defaultScreenWidth = 1280;
    PlayerSettings.defaultScreenHeight = 720;
    PlayerSettings.runInBackground = true;
    // Gzip + Unity decompression fallback works on itch.io and keeps the
    // download ~4 MB. Do not switch to Disabled without a size check.
    PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli; // next24 load faster: ~21% smaller download than gzip (measured on next23 wasm+data)
    PlayerSettings.WebGL.template = "APPLICATION:Default";
    // CRITICAL (blue-screen root cause): the whole world is built
    // from runtime primitives, but the scene references no mesh
    // classes, so engine-code stripping removed MeshFilter /
    // BoxCollider / SphereCollider and primitives rendered nothing.
    // Keep all engine code; the size cost is acceptable.
    PlayerSettings.stripEngineCode = false;
    PlayerSettings.SetManagedStrippingLevel(
      BuildTargetGroup.WebGL, ManagedStrippingLevel.Disabled);
    // DIAG round 3: pin the basics the generated defaults left
    // implicit (no ProjectSettings.asset in repo).
    PlayerSettings.colorSpace = ColorSpace.Gamma;
    PlayerSettings.SetScriptingBackend(
      BuildTargetGroup.WebGL, ScriptingImplementation.IL2CPP);
    PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL,
      new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
    PlayerSettings.WebGL.threadsSupport = false;
  }
}

public static class BuildWebGL {
  [MenuItem("Build/WebGL (itch.io)")]
  public static void Build() {
    var opts = new BuildPlayerOptions {
      scenes = new[] { "Assets/Scenes/Main.unity" },
      locationPathName = "Builds/WebGL",
      target = BuildTarget.WebGL,
      options = BuildOptions.None
    };
    var report = BuildPipeline.BuildPlayer(opts);
    Debug.Log(report.summary.result == BuildResult.Succeeded
      ? "WEBGL BUILD OK -> Builds/WebGL  (zip the CONTENTS of that folder, index.html at zip root, upload to itch.io)"
      : "WEBGL BUILD FAILED - check Console errors above");
  }
}
