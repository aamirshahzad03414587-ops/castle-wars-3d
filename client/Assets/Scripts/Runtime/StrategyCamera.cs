using CastleWars.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace CastleWars.Client
{
    /// <summary>
    /// Strategy camera. One finger or left mouse pans, the wheel or a pinch zooms,
    /// two fingers or the right mouse button rotate, and a vertical two-finger drag tilts.
    /// Distances map to four bands defined in ZoomBands. The world band is only an altitude.
    /// </summary>
    public sealed class StrategyCamera : MonoBehaviour
    {
        public float Distance = ZoomBands.CityDefault;
        public float Yaw = 35f;
        public float Pitch = 52f;
        public Vector3 Focus = new Vector3(24f, 0f, 24f);
        public float MinDistance = 8f;
        public float MaxDistance = 420f;
        public float MinPitch = 22f;
        public float MaxPitch = 78f;
        public LayerMask CollisionMask;
        public Vector2 PanMin = new Vector2(-10f, -10f);
        public Vector2 PanMax = new Vector2(70f, 70f);
        public bool InputEnabled = true;
        public System.Action<ZoomBand> BandChanged;

        private float _distance;
        private float _yaw;
        private float _pitch;
        private Vector3 _focus;
        private float _distanceVelocity;
        private float _yawVelocity;
        private float _pitchVelocity;
        private Vector3 _focusVelocity;
        private ZoomBand _band = (ZoomBand)(-1);
        private Vector2 _pressStart;
        private bool _pressed;
        private bool _dragged;

        private void Awake()
        {
            EnhancedTouchSupport.Enable();
            _distance = Distance;
            _yaw = Yaw;
            _pitch = Pitch;
            _focus = Focus;
        }

        private void OnEnable()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        }

        public void FocusOn(Vector3 worldPoint)
        {
            Focus = worldPoint;
            Distance = ZoomBands.DefaultDistance(ZoomBand.CloseUp);
        }

        /// <summary>Jumps to the target view without smoothing. Used by scene changes and screenshot capture.</summary>
        public void Snap()
        {
            _distance = Distance;
            _yaw = Yaw;
            _pitch = Pitch;
            _focus = Focus;
            _distanceVelocity = 0f;
            _yawVelocity = 0f;
            _pitchVelocity = 0f;
            _focusVelocity = Vector3.zero;
            Update();
        }

        public void FocusOn(Vector3 worldPoint, float distance)
        {
            Focus = worldPoint;
            Distance = distance;
        }

        public void SetBand(ZoomBand band)
        {
            Distance = ZoomBands.DefaultDistance(band);
        }

        private void Update()
        {
            if (InputEnabled && !PointerOverUi())
            {
                ReadTouch();
                ReadMouse();
                ReadKeyboard();
            }
            Distance = Mathf.Clamp(Distance, MinDistance, MaxDistance);
            Pitch = Mathf.Clamp(Pitch, MinPitch, MaxPitch);
            // t83u: every focus change (gestures, code, FocusOn) stays inside the pan box, so the view never leaves the land
            Focus.x = Mathf.Clamp(Focus.x, PanMin.x, PanMax.x);
            Focus.z = Mathf.Clamp(Focus.z, PanMin.y, PanMax.y);
            _distance = Mathf.SmoothDamp(_distance, Distance, ref _distanceVelocity, 0.18f);
            _yaw = Mathf.SmoothDampAngle(_yaw, Yaw, ref _yawVelocity, 0.12f);
            _pitch = Mathf.SmoothDampAngle(_pitch, Pitch, ref _pitchVelocity, 0.12f);
            _focus = Vector3.SmoothDamp(_focus, Focus, ref _focusVelocity, 0.12f);

            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            var offset = rotation * new Vector3(0f, 0f, -_distance);
            var desired = _focus + offset;
            if (CollisionMask.value != 0 && Physics.Raycast(_focus + Vector3.up * 2f, desired - _focus, out var hit, _distance, CollisionMask, QueryTriggerInteraction.Ignore))
            {
                desired = hit.point + hit.normal * 0.8f;
            }
            transform.position = desired;
            transform.rotation = Quaternion.LookRotation(_focus - desired, Vector3.up);

            var band = ZoomBands.FromDistance(_distance);
            if (band != _band)
            {
                _band = band;
                if (BandChanged != null) BandChanged(band);
            }
        }

        private void ReadTouch()
        {
            var touches = Touch.activeTouches;
            if (touches.Count >= 2)
            {
                var a = touches[0];
                var b = touches[1];
                var prevA = a.screenPosition - a.delta;
                var prevB = b.screenPosition - b.delta;
                var prevDist = Vector2.Distance(prevA, prevB);
                var dist = Vector2.Distance(a.screenPosition, b.screenPosition);
                if (prevDist > 12f && dist > 12f)
                {
                    Distance *= prevDist / dist;
                }
                var prevAngle = Mathf.Atan2(prevB.y - prevA.y, prevB.x - prevA.x) * Mathf.Rad2Deg;
                var angle = Mathf.Atan2(b.screenPosition.y - a.screenPosition.y, b.screenPosition.x - a.screenPosition.x) * Mathf.Rad2Deg;
                Yaw += Mathf.DeltaAngle(prevAngle, angle);
                var midDelta = (a.delta.y + b.delta.y) * 0.5f;
                Pitch -= midDelta * 0.08f;
                _pressed = false;
            }
            else if (touches.Count == 1)
            {
                var touch = touches[0];
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    _pressStart = touch.screenPosition;
                    _pressed = true;
                    _dragged = false;
                }
                else if (touch.phase == UnityEngine.InputSystem.TouchPhase.Moved)
                {
                    if ((touch.screenPosition - _pressStart).sqrMagnitude > 36f) _dragged = true;
                    Pan(touch.delta);
                }
                else if (touch.phase == UnityEngine.InputSystem.TouchPhase.Ended && _pressed && !_dragged)
                {
                    Click(touch.screenPosition);
                    _pressed = false;
                }
            }
        }

        private void ReadMouse()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            var scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                Distance *= 1f - Mathf.Clamp(scroll, -4f, 4f) * 0.08f;
            }
            if (mouse.rightButton.isPressed || mouse.middleButton.isPressed)
            {
                var delta = mouse.delta.ReadValue();
                Yaw += delta.x * 0.15f;
                Pitch -= delta.y * 0.12f;
            }
            else if (mouse.leftButton.wasPressedThisFrame)
            {
                _pressStart = mouse.position.ReadValue();
                _pressed = true;
                _dragged = false;
            }
            else if (mouse.leftButton.isPressed && _pressed)
            {
                var delta = mouse.delta.ReadValue();
                if ((mouse.position.ReadValue() - _pressStart).sqrMagnitude > 36f) _dragged = true;
                if (_dragged) Pan(delta);
            }
            else if (mouse.leftButton.wasReleasedThisFrame && _pressed)
            {
                if (!_dragged) Click(mouse.position.ReadValue());
                _pressed = false;
            }
        }

        private void ReadKeyboard()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;
            var move = Vector2.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
            if (move.sqrMagnitude > 0f) Pan(move * 12f);
            if (keyboard.qKey.isPressed) Yaw -= 70f * Time.deltaTime;
            if (keyboard.eKey.isPressed) Yaw += 70f * Time.deltaTime;
            if (keyboard.rKey.isPressed) Pitch = Mathf.Min(MaxPitch, Pitch + 40f * Time.deltaTime);
            if (keyboard.fKey.isPressed) Pitch = Mathf.Max(MinPitch, Pitch - 40f * Time.deltaTime);
            if (keyboard.equalsKey.isPressed || keyboard.numpadPlusKey.isPressed) Distance *= 1f - 0.8f * Time.deltaTime;
            if (keyboard.minusKey.isPressed || keyboard.numpadMinusKey.isPressed) Distance *= 1f + 0.8f * Time.deltaTime;
        }

        private void Pan(Vector2 screenDelta)
        {
            var right = transform.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
            var forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();
            var scale = Distance * 0.0022f;
            Focus -= right * screenDelta.x * scale;
            Focus -= forward * screenDelta.y * scale;
            Focus.x = Mathf.Clamp(Focus.x, PanMin.x, PanMax.x);
            Focus.z = Mathf.Clamp(Focus.z, PanMin.y, PanMax.y);
        }

        private void Click(Vector2 screen)
        {
            var ray = GetComponent<Camera>().ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out var hit, 800f, ~0, QueryTriggerInteraction.Ignore))
            {
                var view = hit.collider.GetComponentInParent<BuildingView>();
                if (view != null)
                {
                    if (Clicked != null) Clicked(view, -1, -1);
                    return;
                }
                var grid = hit.collider.GetComponent<PlacementGrid>();
                if (grid != null && grid.TryCell(hit.point, out var x, out var y))
                {
                    if (Clicked != null) Clicked(null, x, y);
                }
            }
        }

        public event System.Action<BuildingView, int, int> Clicked;

        private static bool PointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
