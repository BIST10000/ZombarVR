using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Zombar
{
    // Gameplay uses physical hands; this component only supplies a desktop rehearsal mode.
    public sealed class BarPlayerInput : MonoBehaviour
    {
        private Camera view;
        private float pitch;
        private bool alignHeadOnSpawn;
        private float desktopHeight = 1.64f;
        private float seatedOffset;
        private CharacterController walker;
        public static XRNode DesktopHand { get; private set; } = XRNode.RightHand;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDesktopHand() { DesktopHand = XRNode.RightHand; }
        private void Awake() { view = GetComponentInChildren<Camera>(); pitch = view != null ? view.transform.localEulerAngles.x : 0; }
        public void PlaceAtBar()
        {
            var capsule = GetComponent<CharacterController>();
            if (capsule) capsule.enabled = false;
            transform.SetPositionAndRotation(new Vector3(0,.035f,-1.45f), Quaternion.identity);
            seatedOffset = 0;
            alignHeadOnSpawn = true;
            desktopHeight = 1.64f;
            pitch = 0;
            if (view && view.transform != transform)
            {
                if (XRSettings.isDeviceActive)
                {
                    var origin = GetComponent<Unity.XR.CoreUtils.XROrigin>();
                    if (origin)
                    {
                        origin.CameraYOffset = desktopHeight;
                        origin.RequestedTrackingOriginMode = Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.Floor;
                    }
                }
                else
                {
                    view.transform.localRotation = Quaternion.identity;
                    view.transform.position = transform.position + Vector3.up * desktopHeight;
                }
            }
            if (capsule) capsule.enabled = true;
            Physics.SyncTransforms();
        }
        private void Update()
        {
            if (view == null || ZombieBarGame.Instance?.MenuOpen == true) return;
            if (XRSettings.isDeviceActive)
            {
                var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                if (alignHeadOnSpawn && head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out Vector3 pose))
                {
                    var eye = view.transform.position;
                    transform.position += new Vector3(-eye.x, 0, -1.45f-eye.z);
                    if (eye.y < .22f && pose.y < .22f && view.transform.parent != transform)
                        view.transform.parent.position += Vector3.up * (1.675f-eye.y);
                    alignHeadOnSpawn = false;
                }
                var controller = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                bool crouch = controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out bool click) && click;
                float nextOffset = Mathf.MoveTowards(seatedOffset, crouch ? -.75f : 0f, Time.unscaledDeltaTime * 2f);
                transform.position += Vector3.up * (nextOffset - seatedOffset);
                seatedOffset = nextOffset;
                return;
            }
            transform.position -= Vector3.up * seatedOffset;
            seatedOffset = 0;
            var keyboard = Keyboard.current;
            bool lowered = keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed);
            desktopHeight = Mathf.MoveTowards(desktopHeight, lowered ? .60f : 1.64f, Time.deltaTime * 3f);
            if (walker != null)
            {
                walker.height = desktopHeight;
                walker.center = Vector3.up * (desktopHeight * .5f + .03f);
            }
            if (view.transform.parent != null && view.transform.parent != transform)
            {
                var offset = view.transform.parent;
                offset.position += Vector3.up * (transform.position.y + desktopHeight - view.transform.position.y);
            }
            else if (view.transform != transform)
                view.transform.position += Vector3.up * (transform.position.y + desktopHeight - view.transform.position.y);
            if (Keyboard.current == null) return;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys.tabKey.wasPressedThisFrame)
                DesktopHand = DesktopHand == XRNode.RightHand ? XRNode.LeftHand : XRNode.RightHand;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 look = mouse.delta.ReadValue();
                transform.Rotate(0, look.x * 0.12f, 0);
                pitch = Mathf.Clamp(pitch - look.y * 0.12f, -80, 80);
                view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            Vector3 direction = Vector3.zero;
            if (keys.wKey.isPressed) direction += view.transform.forward;
            if (keys.sKey.isPressed) direction -= view.transform.forward;
            if (keys.dKey.isPressed) direction += view.transform.right;
            if (keys.aKey.isPressed) direction -= view.transform.right;
            direction.y = 0;
            if (direction.sqrMagnitude > 0)
            {
                if (walker == null)
                {
                    walker = GetComponent<CharacterController>() ?? gameObject.AddComponent<CharacterController>();
                    walker.height = desktopHeight;
                    walker.radius = .11f;
                    walker.center = Vector3.up * (desktopHeight * .5f + .03f);
                    walker.skinWidth = .012f;
                    walker.stepOffset = .04f;
                }
                walker.Move(direction.normalized * (Time.deltaTime * 1.4f));
            }
            var game = ZombieBarGame.Instance;
            if (game != null && game.Hud != null && Time.timeSinceLevelLoad < 12f)
                game.Hud.SetHint((DesktopHand == XRNode.RightHand ? "Правая рука" : "Левая рука") +
                    "  |  ЛКМ взять  ·  F наклон  ·  Ctrl присесть  ·  Tab сменить руку");
        }
    }
}




