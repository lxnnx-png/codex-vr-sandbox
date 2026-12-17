using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using Controller = UnityEngine.InputSystem.XR.XRController;

public partial class SpatialClient
{
    bool vr, firstPose, menuHeld, jumpHeld, talkHeld, triggerHeld, gripHeld;
    bool useLeft, floorMode, jumpArmed;
    bool trackingVisible;
    int worldLayers;
    float heightAdjustment, walkSpeed = 1.8f;
    Transform tracking;
    QuestHand leftHand, rightHand;
    QuestHand Pointer => useLeft ? leftHand : rightHand;
    Vector3 heading = Vector3.forward;
    const int WorldMask = Physics.DefaultRaycastLayers;

    static InputActionProperty HeadAction(string path)
    {
        return new InputActionProperty(new InputAction(path, InputActionType.PassThrough, "<XRHMD>/" + path));
    }

    void StartRig()
    {
        vr = VRStartup.Requested;
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
        body.minMoveDistance = 0;
        body.skinWidth = .025f;
        body.stepOffset = .18f;
        eye.allowHDR = false;
        smooth = PlayerPrefs.GetInt("smoothTurn", 0) == 1;
        walkSpeed = PlayerPrefs.GetFloat("walkSpeed", 1.8f);
        if (!vr) return;

        menu = false;
        worldLayers = eye.cullingMask;
        eye.clearFlags = CameraClearFlags.SolidColor;
        eye.backgroundColor = Color.black;
        eye.cullingMask = 0;
        QualitySettings.vSyncCount = 0;
        tracking = new GameObject("Tracking origin").transform;
        tracking.SetParent(transform, false);
        eye.transform.SetParent(tracking, false);
        eye.transform.localRotation = Quaternion.identity;
        eye.gameObject.SetActive(false);
        var pose = eye.gameObject.AddComponent<TrackedPoseDriver>();
        pose.positionInput = HeadAction("centerEyePosition");
        pose.rotationInput = HeadAction("centerEyeRotation");
        pose.trackingStateInput = HeadAction("trackingState");
        pose.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        eye.gameObject.SetActive(true);
        leftHand = new QuestHand(tracking, true);
        rightHand = new QuestHand(tracking, false);
        Application.onBeforeRender += LateHands;
    }

    void LateHands()
    {
        if (!trackingVisible) return;
        leftHand.UpdatePose();
        rightHand.UpdatePose();
    }

    void SetHeight(float adjustment)
    {
        heightAdjustment = adjustment;
        tracking.localPosition = Vector3.up * ((floorMode ? 0f : 1.65f) + adjustment);
        if (menu) menuCenter.y=eye.transform.position.y-menuWidth*.09f;
    }

    bool ReadTracking()
    {
        var xr = VRStartup.Input;
        var hmd = InputSystem.GetDevice<XRHMD>();
        // Do not display a fixed room while the headset is still connecting.
        bool valid = hmd != null && (hmd.trackingState.ReadValue() & 3) == 3 &&
                     (xr == null || xr.running);
        if (!valid) {
            if (trackingVisible) {
                trackingVisible = false;
                eye.cullingMask = 0;
                jumpArmed = false;
                Debug.Log("Spatial XR: tracking paused");
            }
            return false;
        }
        var origin = xr?.GetTrackingOriginMode() ?? TrackingOriginModeFlags.Unknown;
        // Keep the last reference space during a transient runtime recenter.
        bool floor = origin == TrackingOriginModeFlags.Unknown
            ? firstPose ? floorMode : eye.transform.localPosition.y > 1f
            : (origin & TrackingOriginModeFlags.Floor) != 0;
        if (!firstPose || floor != floorMode) {
            floorMode = floor;
            SetHeight(0);
            Debug.Log($"Spatial HMD {hmd.layout} · {origin} · {eye.transform.localPosition.y:F2} m");
        }
        leftHand.Read(Controller.leftHand);
        rightHand.Read(Controller.rightHand);
        if (!trackingVisible) {
            trackingVisible = true;
            eye.cullingMask = worldLayers;
            Debug.Log("Spatial XR: head tracking active");
            if (menu) SetMenu(true);
            firstPose = true;
        }
        return true;
    }

    public static Vector3 LookHeading(Vector3 forward, Vector3 fallback)
    {
        var flat = Vector3.ProjectOnPlane(forward, Vector3.up);
        return flat.sqrMagnitude > .001f ? flat.normalized : fallback;
    }

    void QuestInput(out Vector2 move, out bool jump, out bool grip, out bool click)
    {
        bool toggle = leftHand.Secondary || leftHand.Menu || rightHand.Secondary;
        if (toggle && !menuHeld) SetMenu(!menu);
        menuHeld = toggle;
        bool talk = leftHand.Primary && rightHand.Primary;
        if (talk && !talkHeld) BeginVoice();
        if (!talk && talkHeld) EndVoice();
        talkHeld = talk;
        if (rightHand.Primary && !jumpHeld) jumpArmed = !menu;
        if (talk || menu || recording) jumpArmed = false;
        jump = jumpArmed && jumpHeld && !rightHand.Primary && rightHand.Tracked;
        jumpHeld = rightHand.Primary;
        move = menu ? Vector2.zero : leftHand.Stick;

        // A held object always follows the controller that picked it up.
        if (!held) {
            if (leftHand.Tracked && (leftHand.Trigger || leftHand.Grip || !rightHand.Tracked)) useLeft = true;
            else if (rightHand.Tracked && (rightHand.Trigger || rightHand.Grip || !leftHand.Tracked)) useLeft = false;
        }
        grip = !menu && Pointer.Tracked && Pointer.Grip;
        click = Pointer.Tracked && Pointer.Trigger && !triggerHeld;
        triggerHeld = leftHand.Trigger || rightHand.Trigger;
        float turn = menu || keysOpen ? 0 : rightHand.Stick.x;
        float angle = 0;
        if (smooth && Mathf.Abs(turn) > .14f) angle = turn * 75 * Mathf.Min(.05f,Time.deltaTime);
        else if (!smooth && !turning && Mathf.Abs(turn) > .68f) angle = Mathf.Sign(turn) * 30;
        turning = Mathf.Abs(turn) > .4f;
        if (angle != 0) transform.RotateAround(eye.transform.position, Vector3.up, angle);

        var local = transform.InverseTransformPoint(eye.transform.position);
        float height = Mathf.Clamp(local.y + .12f, .56f, 2.45f);
        if (Mathf.Abs(body.height - height) > .008f) body.height = height;
        var center = new Vector3(local.x, body.height * .5f + .005f, local.z);
        if ((body.center - center).sqrMagnitude > .000025f) body.center = center;
        heading = LookHeading(eye.transform.forward, heading);
    }

    void MovePlayer(Vector2 axis, bool jump)
    {
        var forward = vr ? heading : transform.forward;
        var direction = forward * axis.y + Vector3.Cross(Vector3.up, forward) * axis.x;
        if (body.isGrounded) vertical = jump ? 5 : -1;
        float dt = Mathf.Min(.05f, Time.deltaTime);
        vertical -= 9.81f * dt;
        var motion = Vector3.ClampMagnitude(direction, 1) * (vr ? walkSpeed : 3.5f);
        body.Move((motion + Vector3.up * vertical) * dt);
        if (transform.position.y < -15) {
            body.enabled = false;
            transform.position = new Vector3(0, .05f, -3);
            body.enabled = true;
            vertical = 0;
        }
    }
}

sealed class QuestHand
{
    Controller device;
    readonly Transform palm;
    readonly LineRenderer line;
    readonly Transform cursor;
    Quaternion aim;
    Vector3 origin;
    public Vector2 Stick { get; private set; }
    public bool Grip, Trigger, Primary, Secondary, Menu, Tracked;
    public Transform Palm => palm;
    public Ray Ray => new Ray(palm.parent.TransformPoint(origin), palm.parent.rotation * aim * Vector3.forward);

    static Transform Marker(Transform parent, string name, float diameter, Material material)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        part.name = name;
        part.GetComponent<Collider>().enabled = false;
        Object.Destroy(part.GetComponent<Collider>());
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        part.transform.SetParent(parent, false);
        part.transform.localScale = Vector3.one * diameter;
        return part.transform;
    }

    public QuestHand(Transform parent, bool left)
    {
        palm = new GameObject(left ? "Linke Hand" : "Rechte Hand").transform;
        palm.SetParent(parent, false);
        var accent = new Material(Resources.Load<Material>("TVSurface")) { color = Color.white };
        Marker(palm, "Controller", .044f, accent);
        line = palm.gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = accent;
        line.positionCount = 2;
        line.startWidth = .002f;
        line.endWidth = .001f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cursor = Marker(parent,"Zielpunkt",.013f,accent);
        ShowRay(false,0);
        palm.gameObject.SetActive(false);
    }

    float Axis(string name) => device?.TryGetChildControl<AxisControl>(name)?.ReadValue() ?? 0;
    public void Read(Controller controller)
    {
        if (device != controller && controller != null) Debug.Log("Spatial Touch: " + controller.layout);
        device = controller;
        UpdatePose();
        Stick = device?.TryGetChildControl<Vector2Control>("thumbstick")?.ReadValue() ?? Vector2.zero;
        if (device == null || !device.enabled || Stick.sqrMagnitude < .018f) Stick = Vector2.zero;
        float squeeze = Axis("grip"), trigger = Axis("trigger");
        Grip = squeeze > (Grip ? .35f : .62f) || Axis("gripPressed") > .5f;
        Trigger = trigger > (Trigger ? .35f : .65f) || Axis("triggerPressed") > .5f;
        Primary = Axis("primaryButton") > .5f;
        Secondary = Axis("secondaryButton") > .5f;
        Menu = Axis("menu") > .5f;
    }

    public void UpdatePose()
    {
        Tracked = device != null && device.added && (device.trackingState.ReadValue() & 3) == 3;
        palm.gameObject.SetActive(Tracked);
        if (!Tracked) { cursor.gameObject.SetActive(false); return; }
        palm.SetLocalPositionAndRotation(device.devicePosition.ReadValue(), device.deviceRotation.ReadValue());
        var pointer = device.TryGetChildControl<QuaternionControl>("pointerRotation");
        var position = device.TryGetChildControl<Vector3Control>("pointerPosition");
        aim = pointer?.ReadValue() ?? palm.localRotation;
        origin = position?.ReadValue() ?? palm.localPosition;
        if (Quaternion.Dot(aim,aim) < .5f) { aim = palm.localRotation; origin = palm.localPosition; }
    }

    public void ShowRay(bool visible, float depth)
    {
        line.enabled = visible;
        cursor.gameObject.SetActive(visible);
        if (!visible) return;
        var ray = Ray;
        line.SetPosition(0,palm.position);
        line.SetPosition(1,ray.GetPoint(depth));
        cursor.position = ray.GetPoint(Mathf.Max(.01f,depth-.008f));
        cursor.localScale = Vector3.one * Mathf.Clamp(depth*.009f,.006f,.035f);
    }
}
