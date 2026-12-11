using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TacticalArena
{
    public class TacticalArenaPreprocessBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            TacticalArenaBuilder.EnsureResourcesMaterials();
            TacticalArenaBuilder.CleanSceneForBuild();
        }
    }

    public static class TacticalArenaBuilder
    {
        public static void EnsureResourcesMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");

            SaveMatIfMissing("Assets/Resources/TacticalLitMat.mat", "Universal Render Pipeline/Lit");
            SaveMatIfMissing("Assets/Resources/TacticalUnlitMat.mat", "Universal Render Pipeline/Unlit");
            SaveMatIfMissing("Assets/Resources/TacticalSkyMat.mat", "Skybox/Procedural");
            AssetDatabase.SaveAssets();
        }

        private static void SaveMatIfMissing(string assetPath, string shaderName)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null) return;
            Shader s = Shader.Find(shaderName);
            if (s == null) return;
            Material m = new Material(s);
            AssetDatabase.CreateAsset(m, assetPath);
        }

        public static void CleanSceneForBuild()
        {
            // Remove inline-serialized procedural ArenaRoot from SampleScene so level0 never corrupts;
            // GameManager.Start() builds the full URP arena cleanly at runtime!
            GameObject oldArena = GameObject.Find("ArenaRoot");
            if (oldArena != null)
            {
                UnityEngine.Object.DestroyImmediate(oldArena);
            }

            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/TacticalSkyMat.mat");
            if (skyMat != null)
            {
                RenderSettings.skybox = skyMat;
            }

            if (UnityEngine.Object.FindAnyObjectByType<GameManager>() == null)
            {
                GameObject gm = new GameObject("GameManager");
                gm.AddComponent<GameManager>();
            }

            Scene active = EditorSceneManager.GetActiveScene();
            if (active.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active);
            }
        }

        [MenuItem("TacticalArena/1. Sahneyi Onizle (Edit Mode)")]
        public static void BuildScenePreview()
        {
            EnsureResourcesMaterials();
            ArenaMapBuilder.BuildArena();

            if (UnityEngine.Object.FindAnyObjectByType<GameManager>() == null)
            {
                GameObject gm = new GameObject("GameManager");
                gm.AddComponent<GameManager>();
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[TacticalArena] Onizleme kuruldu. Build alirken sahne otomatik temizlenir.");
        }

        [MenuItem("TacticalArena/2. Oyunu Derle (C:\\TacticalArena + Masaustu Kisayol)")]
        public static void BuildCleanWindowsGame()
        {
            EnsureResourcesMaterials();
            CleanSceneForBuild();

            string outDir = @"C:\TacticalArena";
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "TacticalArena.exe");

            Scene active = EditorSceneManager.GetActiveScene();
            string[] scenes = { active.path };

            BuildPlayerOptions opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == BuildResult.Succeeded)
            {
                CreateDesktopShortcut(exePath, outDir);
                Debug.Log("[TacticalArena] Build BASARILI! Masaustune 'Tactical Arena' kisayolu eklendi: " + exePath);
                EditorUtility.DisplayDialog("Build Tamamlandi!", "Oyun basariyla derlendi:\n" + exePath + "\n\nMasaustundeki 'Tactical Arena' kisayolundan acabilirsin!", "Tamam");
            }
            else
            {
                Debug.LogError("[TacticalArena] Build hatasi: " + report.summary.result);
            }
        }

        private static void CreateDesktopShortcut(string exePath, string workDir)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnk = Path.Combine(desktop, "Tactical Arena.lnk");
                string ps = $"$ws = New-Object -ComObject WScript.Shell; $s = $ws.CreateShortcut('{lnk}'); $s.TargetPath = '{exePath}'; $s.WorkingDirectory = '{workDir}'; $s.Save()";
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Kisayol olusturulamadi: " + ex.Message);
            }
        }
    }
}
