using System.Collections;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

public class VRStartup : MonoBehaviour
{
    public static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-spatialVR") >= 0;
    public static XRInputSubsystem Input => XRGeneralSettings.Instance.Manager.activeLoader?.GetLoadedSubsystem<XRInputSubsystem>();
    public static bool Failed { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        Failed = false;
        if (Requested) new GameObject("PCVR").AddComponent<VRStartup>();
    }

    IEnumerator Start()
    {
        var manager = XRGeneralSettings.Instance.Manager;
        yield return manager.InitializeLoader();
        if (!manager.activeLoader) {
            Failed = true;
            Debug.LogError("Spatial: OpenXR-Loader konnte nicht gestartet werden.");
            yield break;
        }
        XRSettings.eyeTextureResolutionScale = .85f;
        manager.StartSubsystems();
        // StartSubsystems returns before SteamVR signals XrReady. Input starts
        // asynchronously and can stop and restart when the headset sleeps.
        var retry = new WaitForSecondsRealtime(.1f);
        while (true) {
            Debug.Log("Spatial XR: waiting for OpenXR input");
            while (Input == null || !Input.running) yield return null;
            var input = Input;
            for (int attempt = 0; attempt < 30 && input.running; attempt++) {
                if (input.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor ||
                    input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor)) break;
                yield return retry;
            }
            if (input.running) Debug.Log("Spatial XR origin: " + input.GetTrackingOriginMode());
            while (input.running && Input == input) yield return retry;
        }
    }
}
