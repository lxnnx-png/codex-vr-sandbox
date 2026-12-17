using UnityEngine;
using UnityEngine.XR.Management;
using System.Collections;

public class VRStartup : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-spatialVR")>=0)
            new GameObject("PCVR").AddComponent<VRStartup>();
    }
    IEnumerator Start()
    {
        var manager=XRGeneralSettings.Instance.Manager;
        yield return manager.InitializeLoader();
        if (manager.activeLoader) manager.StartSubsystems();
        else Debug.LogError("OpenXR nicht verfügbar. SteamVR prüfen.");
    }
}
