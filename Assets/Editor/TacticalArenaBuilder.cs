using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TacticalArena
{
    public class TacticalArenaPreprocessBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            TacticalArenaBuilder.EnsureResourcesMaterials();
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

        [MenuItem("TacticalArena/2. Oyunu Derle (C:\\TacticalArena + Masaustu Kisayol)")]
        public static void BuildCleanWindowsGame()
        {
            EnsureResourcesMaterials();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(EditorTools.ArenaSceneBuilder.ScenePath))
            {
                EditorUtility.DisplayDialog("Arena sahnesi yok",
                    "Önce 'TacticalArena/1. Arena Sahnesini Kur' menüsünü çalıştır.", "Tamam");
                return;
            }

            string outDir = @"C:\TacticalArena";
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "TacticalArena.exe");

            string[] scenes = { EditorTools.ArenaSceneBuilder.ScenePath };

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
