using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
public static class BuildWebGL {
  [MenuItem("Build/WebGL (itch.io)")]
  public static void Build() {
    PlayerSettings.companyName = "Max Tempelman";
    PlayerSettings.productName = "Scaled America Road Trip";
    PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // itch.io friendly, no server headers needed
    PlayerSettings.WebGL.template = "APPLICATION:Default";
    PlayerSettings.defaultScreenWidth = 1280;
    PlayerSettings.defaultScreenHeight = 720;
    PlayerSettings.runInBackground = true;
    var opts = new BuildPlayerOptions {
      scenes = new[]{"Assets/Scenes/Main.unity"},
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
