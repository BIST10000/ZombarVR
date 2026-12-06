using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.Management;

namespace ZombarEditor
{
    public static class DesktopBuild
    {
        [MenuItem("НЕКРО-ПАБ/Собрать Windows для проверки без шлема")]
        public static void BuildWindows()
        {
            BuildPlayer(false);
        }

        [MenuItem("НЕКРО-ПАБ/Собрать Windows OpenXR")]
        public static void BuildWindowsOpenXR()
        {
            BuildPlayer(true);
        }

        private static void BuildPlayer(bool openXR)
        {
            QuestBuild.PrepareScene();
            var output = openXR ? "Builds/WindowsOpenXR" : "Builds/Desktop";
            Directory.CreateDirectory(output);
            var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            bool startXR = xr != null && xr.InitManagerOnStart;
            var loaders=xr!=null&&xr.Manager!=null?xr.Manager.activeLoaders.ToList():null;
            if (openXR && (loaders == null || !loaders.Any(loader => loader is UnityEngine.XR.OpenXR.OpenXRLoader)))
                throw new BuildFailedException("Enable the Standalone OpenXR loader in XR Plug-in Management.");
            var backend=PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            try
            {
                if (xr != null) { xr.InitManagerOnStart = openXR; EditorUtility.SetDirty(xr); }
                if(!openXR && loaders!=null) { xr.Manager.TrySetLoaders(new List<XRLoader>());EditorUtility.SetDirty(xr.Manager); }
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
                AssetDatabase.SaveAssets();
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/ZombieBar.unity", "Assets/Scenes/Death.unity" },
                    locationPathName = output + "/NecroPub.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.Development
                });
                File.WriteAllText(output + "/build-result.txt", report.summary.result+"\n"+
                    report.summary.totalErrors+" errors\n"+report.summary.totalSize+" bytes");
                if(report.summary.result!=BuildResult.Succeeded) throw new BuildFailedException("Desktop build failed");
                File.Copy("Assets/Zombar/Art/External/Environment/PROVENANCE.md",output + "/ASSET-CREDITS.md",true);
                Debug.Log("Windows build ready: " + output + "/NecroPub.exe");
            }
            finally
            {
                if(loaders!=null) { xr.Manager.TrySetLoaders(loaders);EditorUtility.SetDirty(xr.Manager); }
                if(xr!=null) { xr.InitManagerOnStart=startXR;EditorUtility.SetDirty(xr);AssetDatabase.SaveAssets(); }
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,backend);
            }
        }
    }
}
