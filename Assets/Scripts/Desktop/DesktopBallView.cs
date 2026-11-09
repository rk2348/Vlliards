using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace Vlliards.Desktop
{
    public sealed partial class DesktopGame
    {
        [SerializeField, Range(.02f, .5f)] private float mouseSensitivity = .12f;
        private float lookYaw, lookPitch = 6;
        private float shotViewBlend;
        private Vector2 cueContactPoint;
        private Renderer[] playerViewRenderers;

        private void SetMouseCapture(bool captured)
        {
            if (Application.isBatchMode || Application.isMobilePlatform || Touchscreen.current != null) return;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        private void ReadBallViewInput()
        {
            if (Application.isMobilePlatform || Touchscreen.current != null)
            {
                Vector2 touchLook = MobileControlPad.LookDelta;
                MobileControlPad.LookDelta = Vector2.zero;
                lookYaw += touchLook.x * mouseSensitivity * 1600f / Mathf.Max(1, Screen.width);
                lookPitch = Mathf.Clamp(lookPitch - touchLook.y * mouseSensitivity * 1600f / Mathf.Max(1, Screen.width) * (appliedPreferences != null && appliedPreferences.invertY ? -1 : 1), -50, 50);
                aim = Quaternion.Euler(0, lookYaw, 0) * Vector3.forward;
                cueContactPoint = MobileControlPad.Spin;
                if (MobileControlPad.ShotPressed && player.CanLaunch) { charging = true; charge = 0; }
                if (player.Frozen) { charging = false; charge = 0; }
                if (charging) charge = Mathf.Clamp01(charge + Time.deltaTime / 1.2f);
                if (MobileControlPad.ShotReleased && charging) Launch(Mathf.Lerp(5, 17, charge));
                MobileControlPad.ShotPressed = MobileControlPad.ShotReleased = false;
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null) return;
            var keys = Keyboard.current;
            if (keys != null)
            {
                Vector2 adjustment = new Vector2((keys.rightArrowKey.isPressed ? 1 : 0) - (keys.leftArrowKey.isPressed ? 1 : 0),
                    (keys.upArrowKey.isPressed ? 1 : 0) - (keys.downArrowKey.isPressed ? 1 : 0));
                cueContactPoint = Vector2.ClampMagnitude(cueContactPoint + adjustment * Time.deltaTime * .6f, .7f);
                if (keys.backspaceKey.wasPressedThisFrame) cueContactPoint = Vector2.zero;
            }
            if (!Application.isBatchMode && Cursor.lockState != CursorLockMode.Locked)
            {
                if (mouse.leftButton.wasPressedThisFrame) SetMouseCapture(true);
                return;
            }
            Vector2 delta = mouse.delta.ReadValue();
            lookYaw += delta.x * mouseSensitivity;
            lookPitch = Mathf.Clamp(lookPitch - delta.y * mouseSensitivity * (appliedPreferences != null && appliedPreferences.invertY ? -1 : 1), -50, 50);
            aim = Quaternion.Euler(0, lookYaw, 0) * Vector3.forward;
            if (mouse.leftButton.wasPressedThisFrame && player.CanLaunch) { charging = true; charge = 0; }
            if (player.Frozen) { charging = false; charge = 0; }
            if (charging) charge = Mathf.Clamp01(charge + Time.deltaTime / 1.2f);
            if (mouse.leftButton.wasReleasedThisFrame && charging)
            {
                Launch(Mathf.Lerp(5, 17, charge));
                charging = false;
            }
        }

        private Vector3 ViewRelativeMovement(Vector2 input)
        {
            return Quaternion.Euler(0, lookYaw, 0) * new Vector3(input.x, 0, input.y);
        }

        private void LateUpdate()
        {
            if (view == null || player == null) return;
            if (titleCamera) { RenderTitleCamera(); return; }
            UpdateBallView();
            UpdateShotMotion();
        }

        private void UpdateBallView()
        {
            bool shooting = !titleCamera && !finished && charging;
            float viewTarget = shooting && !(appliedPreferences?.reduceMotion ?? false) ? 1 : 0;
            shotViewBlend = Mathf.MoveTowards(shotViewBlend, viewTarget, Time.deltaTime * (shooting ? 4 : 6));
            Vector3 origin = player.transform.position;
            Vector3 forward = Quaternion.Euler(0, lookYaw, 0) * Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 close = origin + Vector3.up * .12f;
            Vector3 pulledBack = origin - forward * 2.6f + Vector3.up * 1.25f + right * .32f;
            Quaternion closeRotation = Quaternion.Euler(lookPitch, lookYaw, 0);
            Quaternion shotRotation = Quaternion.LookRotation(origin + forward * 1.3f - pulledBack, Vector3.up);
            view.transform.SetPositionAndRotation(Vector3.Lerp(close, pulledBack, shotViewBlend),
                Quaternion.Slerp(closeRotation, shotRotation, shotViewBlend));
            view.fieldOfView = Mathf.Lerp(appliedPreferences?.fieldOfView ?? 80, 60, shotViewBlend);
            if (playerViewRenderers == null) playerViewRenderers = player.GetComponentsInChildren<Renderer>();
            foreach (var renderer in playerViewRenderers)
                renderer.shadowCastingMode = shotViewBlend > .12f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }

    }

    public sealed class MobileControlPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public enum PadKind { Look, Move, Shoot, Spin }
        public PadKind kind;
        public static Vector2 Movement, LookDelta, Spin;
        public static bool ShotPressed, ShotReleased;
        private int? pointer;
        private Vector2 start;
        public static void ResetInput()
        {
            Movement = LookDelta = Vector2.zero;
            ShotPressed = ShotReleased = false;
        }
        public void OnPointerDown(PointerEventData data)
        {
            if (pointer.HasValue) return;
            pointer = data.pointerId; start = data.position;
            if (kind == PadKind.Shoot) ShotPressed = true;
            if (kind == PadKind.Spin) UpdateSpin(data);
        }
        public void OnDrag(PointerEventData data)
        {
            if (pointer != data.pointerId) return;
            if (kind == PadKind.Look) LookDelta += data.delta;
            if (kind == PadKind.Move) Movement = Vector2.ClampMagnitude((data.position-start) / (70 * Screen.width / 1600f), 1);
            if (kind == PadKind.Spin) UpdateSpin(data);
        }
        private void UpdateSpin(PointerEventData data)
        {
            var rect = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera, out var local);
            local -= rect.rect.center;
            Spin = Vector2.ClampMagnitude(new Vector2(local.x/rect.rect.width,local.y/rect.rect.height)*1.4f,.7f);
        }
        public void OnPointerUp(PointerEventData data)
        {
            if (pointer != data.pointerId) return;
            pointer = null;
            if (kind == PadKind.Shoot) ShotReleased = true;
            if (kind == PadKind.Move) Movement = Vector2.zero;
        }
        private void OnDisable() { pointer = null; ResetInput(); }
    }
}
