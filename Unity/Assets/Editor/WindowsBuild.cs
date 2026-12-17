using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEditor.Build.Reporting;

public static class WindowsBuild
{
    [MenuItem("Spatial/Build Windows")]
    public static void Run()
    {
        if (!System.IO.File.Exists("Assets/Studio.unity")) StudioSetup.Create();
        // Keep the runtime-created Lit materials and both emission variants in the player.
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets","Resources");
        foreach (var name in new[]{"StudioLit","StudioGlow"}) {
            var path="Assets/Resources/"+name+".mat";
            var existing=AssetDatabase.LoadAssetAtPath<Material>(path);
            var material=existing ? existing : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (name=="StudioGlow") {
                material.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive; material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor",Color.white);
            }
            if (!existing) AssetDatabase.CreateAsset(material,path); else EditorUtility.SetDirty(material);
        }
        if(!AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/TVSurface.mat"))
            AssetDatabase.CreateAsset(new Material(Shader.Find("Universal Render Pipeline/Unlit")),"Assets/Resources/TVSurface.mat");
        foreach(var prompt in new[]{"Spiegle meinen PC-Bildschirm auf dem Fernseher","Zeig meinen Desktop an der Decke","Baue einen Spotify-Schalter für Windows","Erstelle eine Kugel","Spiel: Öffne Spotify"})
            if(CodexRoute.NeedsComputer(prompt)) throw new System.Exception("Falsches PC-Ziel: "+prompt);
        foreach(var prompt in new[]{"Öffne Spotify","Starte Chrome und spiegle den Bildschirm","Suche eine Datei","PC: Öffne YouTube"})
            if(!CodexRoute.NeedsComputer(prompt)) throw new System.Exception("Falsches Spiel-Ziel: "+prompt);
        Debug.Log("Spatial routing OK");
        DesktopSource.CheckBitmap();
        var group=BuildTargetGroup.Standalone;
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey,out XRGeneralSettingsPerBuildTarget settings))
        {
            settings=ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(settings,"Assets/SpatialXR.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey,settings,true);
        }
        if (!settings.HasManagerSettingsForBuildTarget(group)) settings.CreateDefaultManagerSettingsForBuildTarget(group);
        var general=settings.SettingsForBuildTarget(group);
        general.InitManagerOnStart=false;
        var manager=settings.ManagerSettingsForBuildTarget(group);
        if (manager.activeLoaders.Count==0 && !XRPackageMetadataStore.AssignLoader(manager,"UnityEngine.XR.OpenXR.OpenXRLoader",group))
            throw new System.Exception("OpenXR Loader fehlt");
        var type=typeof(FeatureHelpers).Assembly.GetType("UnityEditor.XR.OpenXR.OpenXRPackageSettings");
        type?.GetMethod("GetOrCreateInstance")?.Invoke(null,null);
        FeatureHelpers.RefreshFeatures(group);
        var profile=FeatureHelpers.GetFeatureWithIdForBuildTarget(group,OculusTouchControllerProfile.featureId);
        if (!profile) throw new System.Exception("Touch-Profil fehlt");
        profile.enabled=true;
        EditorUtility.SetDirty(profile); EditorUtility.SetDirty(general); EditorUtility.SetDirty(manager);
        EditorUtility.SetDirty(settings);
        PlayerSettings.productName="Spatial";
        PlayerSettings.companyName="SpatialLocal";
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth=1280; PlayerSettings.defaultScreenHeight=800;
        PlayerSettings.runInBackground=true;
        AssetDatabase.SaveAssets();
        var report=BuildPipeline.BuildPlayer(new[]{"Assets/Studio.unity"},"../WindowsLive/Spatial.exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
        if (report.summary.result!=BuildResult.Succeeded) throw new System.Exception("Windows-Build fehlgeschlagen");
    }
}

