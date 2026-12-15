using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Kamera orbit Third-Person bergaya Action RPG / RDR2 dengan anti-tembus dinding (SphereCast),
/// transisi jarak & FOV dinamis saat naik kuda/gallop, smooth damping, dan micro camera shake.
/// </summary>
public class ThirdPersonCamera : MonoBehaviour
{
    public static ThirdPersonCamera Instance { get; private set; }

    public Transform target;
    public Vector3 targetOffset = new Vector3(0f, 1.55f, 0f);
    public Vector3 mountedTargetOffset = new Vector3(0f, 2.08f, 0f);
    public float distance = 4.6f;
    public float mountedDistance = 6.0f;
    public float minDistance = 1.6f;
    public float maxDistance = 8.5f;
    public float sensitivity = 0.20f;
    public float keyOrbitSpeed = 110f;
    public float minPitch = -25f;
    public float maxPitch = 65f;

    [Header("RDR2 Feel: FOV & Shake")]
    public float baseFov = 60f;
    public float gallopFov = 67f;
    public float pivotSmoothSpeed = 16f;

    private Camera _cam;
    private float _yaw;
    private float _pitch = 15f;
    private float _currentDistance = 4.6f;
    private Vector3 _currentOffset = new Vector3(0f, 1.55f, 0f);
    private Vector3 _smoothedPivot;
    private bool _hasPivot;
    private float _shakeTrauma;
    private float _shakeSeed;
    private bool _freeCursorMode;
    private Vector2 _lastMousePos;
    private bool _hasLastMousePos;
    private int _skipDeltaFrames;

    public float Yaw => _yaw;
    public bool IsFreeCursorMode => _freeCursorMode || GameUIManager.IsPaused;

    public void SetOrbitAngles(float yaw, float pitch)
    {
        _yaw = yaw;
        _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    public void AddShake(float trauma)
    {
        _shakeTrauma = Mathf.Clamp01(_shakeTrauma + trauma);
    }

    public void SnapPivotToTarget()
    {
        if (target == null) return;
        bool mounted = ThirdPersonPlayerController.Instance != null && ThirdPersonPlayerController.Instance.IsMounted;
        _currentOffset = mounted ? mountedTargetOffset : targetOffset;
        _smoothedPivot = target.position + _currentOffset;
        _hasPivot = true;
    }

    private void Awake()
    {
        Instance = this;
        _cam = GetComponent<Camera>();
        _shakeSeed = Random.Range(0f, 100f);
    }

    private void Start()
    {
        if (target == null)
        {
            GameObject p = GameObject.Find("Player");
            if (p != null) target = p.transform;
        }
        if (target != null)
        {
            _yaw = target.eulerAngles.y;
        }
        _currentDistance = distance;
        _currentOffset = targetOffset;
        SnapPivotToTarget();
        SetCursorLock(true);
        _skipDeltaFrames = 2;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        _hasLastMousePos = false;
        _skipDeltaFrames = 2;
        if (hasFocus && !_freeCursorMode && !GameUIManager.IsPaused)
        {
            SetCursorLock(true);
        }
    }

    private void Update()
    {
        if (GameUIManager.IsPaused)
        {
            SetCursorLock(false);
            _skipDeltaFrames = 2;
            return;
        }

        bool toggleFree = false;
        bool holdAlt = false;
        bool mouseClick = false;
        bool mouseDragHeld = false;
        Vector2 rawDelta = Vector2.zero;
        Vector2 mousePos = Vector2.zero;
        bool hasMousePos = false;
        Vector2 keyOrbit = Vector2.zero;
        float scroll = 0f;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current ?? InputSystem.GetDevice<Keyboard>();
        if (kb != null)
        {
            if (!kb.enabled) InputSystem.EnableDevice(kb);
            if (kb.tabKey.wasPressedThisFrame) toggleFree = true;
            holdAlt |= kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;

            if (kb.leftArrowKey.isPressed) keyOrbit.x -= 1f;
            if (kb.rightArrowKey.isPressed) keyOrbit.x += 1f;
            if (kb.upArrowKey.isPressed) keyOrbit.y += 1f;
            if (kb.downArrowKey.isPressed) keyOrbit.y -= 1f;
        }

        var mouse = Mouse.current ?? InputSystem.GetDevice<Mouse>();
        if (mouse != null)
        {
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            mouseClick |= mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
            mouseDragHeld |= mouse.rightButton.isPressed || mouse.middleButton.isPressed;
            rawDelta = mouse.delta.ReadValue();
            mousePos = mouse.position.ReadValue();
            hasMousePos = true;
            scroll = mouse.scroll.ReadValue().y * 0.01f;
        }

        if (rawDelta.sqrMagnitude < 0.0001f && Pointer.current != null)
        {
            rawDelta = Pointer.current.delta.ReadValue();
            if (!hasMousePos)
            {
                mousePos = Pointer.current.position.ReadValue();
                hasMousePos = true;
            }
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Tab)) toggleFree = true;
        holdAlt |= Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

        if (keyOrbit.sqrMagnitude < 0.001f)
        {
            if (Input.GetKey(KeyCode.LeftArrow)) keyOrbit.x -= 1f;
            if (Input.GetKey(KeyCode.RightArrow)) keyOrbit.x += 1f;
            if (Input.GetKey(KeyCode.UpArrow)) keyOrbit.y += 1f;
            if (Input.GetKey(KeyCode.DownArrow)) keyOrbit.y -= 1f;
        }

        mouseClick |= Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
        mouseDragHeld |= Input.GetMouseButton(1) || Input.GetMouseButton(2);
        if (rawDelta.sqrMagnitude < 0.0001f)
        {
            rawDelta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        }
        if (!hasMousePos)
        {
            mousePos = Input.mousePosition;
            hasMousePos = true;
        }
        if (Mathf.Abs(scroll) < 0.001f)
        {
            scroll = Input.GetAxis("Mouse ScrollWheel") * 5f;
        }
#endif

        bool insideGameView = !hasMousePos ||
                              (mousePos.x >= 0f && mousePos.x <= Screen.width &&
                               mousePos.y >= 0f && mousePos.y <= Screen.height);

        if (rawDelta.sqrMagnitude < 0.0001f && hasMousePos && Cursor.lockState != CursorLockMode.Locked)
        {
            if (_hasLastMousePos)
            {
                rawDelta = mousePos - _lastMousePos;
            }
        }
        if (hasMousePos)
        {
            _lastMousePos = mousePos;
            _hasLastMousePos = true;
        }

        if (toggleFree)
        {
            _freeCursorMode = !_freeCursorMode;
            SetCursorLock(!_freeCursorMode);
            _skipDeltaFrames = 2;
        }
        else if (holdAlt)
        {
            SetCursorLock(false);
        }
        else
        {
            if (mouseClick && insideGameView)
            {
                if (_freeCursorMode || Cursor.lockState != CursorLockMode.Locked)
                {
                    _freeCursorMode = false;
                    SetCursorLock(true);
                    _skipDeltaFrames = 2;
                }
            }
            else if (_freeCursorMode)
            {
                SetCursorLock(false);
            }
            else if (Cursor.lockState != CursorLockMode.Locked && Application.isFocused && !Application.isEditor)
            {
                SetCursorLock(true);
            }
        }

        if (_skipDeltaFrames > 0)
        {
            _skipDeltaFrames--;
            rawDelta = Vector2.zero;
        }

        bool canOrbitWithMouse =
            (!_freeCursorMode && !holdAlt && (Cursor.lockState == CursorLockMode.Locked || insideGameView)) ||
            mouseDragHeld;

        if (canOrbitWithMouse && rawDelta.sqrMagnitude > 0.00001f)
        {
            Vector2 clamped = Vector2.ClampMagnitude(rawDelta, 120f);
            _yaw += clamped.x * sensitivity;
            _pitch = Mathf.Clamp(_pitch - clamped.y * sensitivity, minPitch, maxPitch);
        }

        if (keyOrbit.sqrMagnitude > 0.01f)
        {
            _yaw += keyOrbit.x * keyOrbitSpeed * Time.deltaTime;
            _pitch = Mathf.Clamp(_pitch - keyOrbit.y * keyOrbitSpeed * Time.deltaTime, minPitch, maxPitch);
        }

        if (Mathf.Abs(scroll) > 0.001f)
        {
            distance = Mathf.Clamp(distance - scroll * 0.5f, minDistance, maxDistance);
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        ThirdPersonPlayerController pc = ThirdPersonPlayerController.Instance;
        bool mounted = pc != null && pc.IsMounted;
        bool galloping = mounted && pc.IsSprinting && pc.CurrentPlanarSpeed > 9f;
        float desiredDist = mounted ? Mathf.Max(distance + 1.3f, mountedDistance) : distance;
        Vector3 desiredTargetOffset = mounted ? mountedTargetOffset : targetOffset;

        float dt = Time.unscaledDeltaTime > 0f ? Mathf.Min(0.05f, Time.unscaledDeltaTime) : 0.016f;
        _currentDistance = Mathf.Lerp(_currentDistance, desiredDist, 7f * dt);
        _currentOffset = Vector3.Lerp(_currentOffset, desiredTargetOffset, 7f * dt);

        Vector3 rawPivot = target.position + _currentOffset;
        if (!_hasPivot || (rawPivot - _smoothedPivot).sqrMagnitude > 25f)
        {
            _smoothedPivot = rawPivot;
            _hasPivot = true;
        }
        else
        {
            float followT = 1f - Mathf.Exp(-pivotSmoothSpeed * dt);
            _smoothedPivot = Vector3.Lerp(_smoothedPivot, rawPivot, followT);
        }

        if (_cam != null)
        {
            float targetFov = galloping ? gallopFov : baseFov;
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 6f * dt);
        }

        // Micro camera shake decay
        Vector3 shakeOffset = Vector3.zero;
        if (_shakeTrauma > 0.001f)
        {
            float shake = _shakeTrauma * _shakeTrauma * 0.22f;
            float t = Time.unscaledTime * 28f + _shakeSeed;
            shakeOffset = new Vector3((Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f, (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f, 0f) * shake;
            _shakeTrauma = Mathf.Max(0f, _shakeTrauma - 2.6f * dt);
        }

        Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 desiredOffset = rot * new Vector3(0f, 0f, -_currentDistance);

        float actualDist = desiredOffset.magnitude;
        Vector3 dir = desiredOffset.normalized;

        int mask = ~LayerMask.GetMask("Ignore Raycast");
        if (Physics.SphereCast(_smoothedPivot, 0.25f, dir, out RaycastHit hit, actualDist, mask, QueryTriggerInteraction.Ignore))
        {
            Transform ht = hit.transform;
            HorseMountController horse = pc != null ? pc.ActiveHorse : null;
            bool isPlayerOrHorse = ht == target || ht.IsChildOf(target) ||
                                   (horse != null && (ht == horse.transform || ht.IsChildOf(horse.transform)));
            if (!isPlayerOrHorse)
            {
                actualDist = Mathf.Max(0.75f, hit.distance - 0.15f);
            }
        }

        Vector3 lookPivot = _smoothedPivot + shakeOffset;
        transform.position = lookPivot + dir * actualDist;
        transform.LookAt(lookPivot);
    }

    public void SetCursorLock(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
