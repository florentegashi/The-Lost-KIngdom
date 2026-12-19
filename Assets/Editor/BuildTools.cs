using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    /// <summary>One-click builds into the Builds folder (ignored by git). Also callable through Tools/unity-batch.ps1.</summary>
    public static class BuildTools
    {
        static string[] Scenes => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        [MenuItem("The Lost Kingdom/Build/Windows")]
        public static void BuildWindows()
        {
            if (Build(BuildTarget.StandaloneWindows64, "Builds/Windows/The Lost Kingdom.exe")) Zip("Builds/Windows", "Builds/TheLostKingdom-Windows.zip", false);
        }

        [MenuItem("The Lost Kingdom/Build/Web (itch.io)")]
        public static void BuildWeb()
        {
            if (Build(BuildTarget.WebGL, "Builds/Web")) Zip("Builds/Web", "Builds/TheLostKingdom-itch-web.zip", true);
        }

        /// <summary>Zips a build with its files at the top of the archive and checks the limits of itch.io for browser games.</summary>
        static void Zip(string folder, string zip, bool browser)
        {
            string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
            // Unity writes folders named "...DoNotShip" or "...DontShip" next to a build for debugging only.
            var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(Path.GetFullPath)
                .Where(f => !f.Contains("DontShip") && !f.Contains("DoNotShip")).ToArray();
            if (browser)
            {
                const long MB = 1048576;
                var problems = new System.Collections.Generic.List<string>();
                if (!File.Exists(root + "index.html")) problems.Add("index.html is missing");
                if (files.Length > 1000) problems.Add(files.Length + " files, at most 1000 are allowed");
                if (files.Sum(f => new FileInfo(f).Length) > 500 * MB) problems.Add("more than 500 MB in total");
                foreach (var f in files.Where(f => new FileInfo(f).Length > 200 * MB)) problems.Add(Path.GetFileName(f) + " is larger than 200 MB");
                if (files.Any(f => f.Length - root.Length > 240)) problems.Add("a path is longer than 240 characters");
                if (problems.Count > 0) { Debug.LogError("LKTEST itch.io would refuse this build: " + string.Join("; ", problems)); if (Application.isBatchMode) EditorApplication.Exit(6); return; }
            }
            File.Delete(zip);
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
                foreach (var f in files) archive.CreateEntryFromFile(f, f.Substring(root.Length).Replace('\\', '/'));
            Debug.Log("LKTEST zip " + zip + ": " + files.Length + " files, " + new FileInfo(zip).Length / 1048576 + " MB");
        }

        /// <summary>Test builds that run the account test by themselves against the local emulators. Never publish them.</summary>
        public static void BuildOnlineTestWindows() => BuildOnlineTest(BuildTarget.StandaloneWindows64, "Builds/OnlineTestWindows/OnlineTest.exe");
        public static void BuildOnlineTestWeb() => BuildOnlineTest(BuildTarget.WebGL, "Builds/OnlineTestWeb");

        static void BuildOnlineTest(BuildTarget target, string path)
        {
            var http = PlayerSettings.insecureHttpOption;
            try
            {
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed; // The emulators speak plain HTTP on this computer.
                Build(target, path, "LK_ONLINE_TEST"); // Otherwise identical to the release build.
            }
            finally { PlayerSettings.insecureHttpOption = http; AssetDatabase.SaveAssets(); }
        }

        static bool Build(BuildTarget target, string path, params string[] defines)
        {
            if (target == BuildTarget.WebGL)
            {
                PlayerSettings.WebGL.template = "PROJECT:LostKingdom"; // Fills the frame of itch.io.
                // Gzip with the fallback loader works on any host, also when the server does not announce the compression.
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
            }
            if (!Resources.Load<TextAsset>("Firebase/firebase-config.production"))
                Debug.LogWarning("There is no production Firebase configuration yet. Create it with The Lost Kingdom/Online/Firebase settings, otherwise players cannot log in.");
            // The render pipeline chooses the shaders from the active platform. Building for the browser while Windows is active
            // leaves out the browser's quality level, and solid objects are then invisible.
            if (EditorUserBuildSettings.activeBuildTarget != target)
            {
                if (Application.isBatchMode) { Debug.LogError("LKTEST build " + target + ": start Unity with -buildTarget for this platform (unity-batch.ps1 -BuildTarget)."); EditorApplication.Exit(5); return false; }
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(target), target)) { Debug.LogError("Unity could not switch to " + target + ". Is its Build Support installed?"); return false; }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = Scenes, locationPathName = path, target = target, options = BuildOptions.None, extraScriptingDefines = defines });
            Debug.Log("LKTEST build " + target + ": " + report.summary.result + ", " + report.summary.totalErrors + " errors, " + report.summary.totalSize / 1048576 + " MB in " + report.summary.totalTime);
            bool ok = report.summary.result == BuildResult.Succeeded;
            if (!ok && Application.isBatchMode) EditorApplication.Exit(4);
            return ok;
        }
    }
}
