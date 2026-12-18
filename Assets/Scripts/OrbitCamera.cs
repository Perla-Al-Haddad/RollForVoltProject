using UnityEngine;
using UnityEngine.InputSystem;

public class OrbitCamera : MonoBehaviour
{
    [Tooltip("The robot")]
    public Transform target;

    static readonly float MouseSensitivity = 0.2f;
    static readonly float StickSensitivity = 100f;
    static readonly bool InvertY = false;
    static readonly float MinPitch = -10f;
    static readonly float MaxPitch = 70f;
    static readonly float Distance = 8.8f;
    static readonly int CollisionMask = ~0;
    static readonly float MinDistanceFraction = 0.4f;
    static readonly float MinObstacleSize = 0.15f;
    static readonly float PullInSpeed = 8f;
    static readonly float PushOutSpeed = 2f;
    static readonly float PivotLift = 1.5f;

    InputAction lookAction;
    float yaw, pitch;
    float distance, currentDistance;
    float pivotHeight;

    void Start()
    {
        lookAction = InputSystem.actions.FindAction("Player/Look", throwIfNotFound: true);

        if (target == null)
        {
            Player p = FindFirstObjectByType<Player>();
            if (p != null) target = p.transform;
        }
        if (target == null)
        {
            Debug.LogError("[OrbitCamera] No target.");
            enabled = false;
            return;
        }

        Collider col = target.GetComponent<Collider>();
        pivotHeight = col != null ? col.bounds.center.y - target.position.y : 0.05f;
        pivotHeight += PivotLift;

        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Vector3 offset = transform.position - pivot;
        distance = Distance;
        currentDistance = distance;

        Vector3 f = -offset.normalized;
        yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        pitch = -Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void LateUpdate()
    {
        if (target == null) return;
        float dt = Time.deltaTime;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Cursor.lockState != CursorLockMode.Locked &&
                 Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        Vector2 look = lookAction.ReadValue<Vector2>();
        bool isMouse = lookAction.activeControl?.device is Mouse;

        float lookX = 0f, lookY = 0f;
        if (isMouse)
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                lookX = look.x * MouseSensitivity;
                lookY = look.y * MouseSensitivity;
            }
        }
        else
        {
            lookX = look.x * StickSensitivity * dt;
            lookY = look.y * StickSensitivity * dt;
        }

        yaw += lookX;
        pitch += InvertY ? lookY : -lookY;
        pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Vector3 back = rot * Vector3.back;

        float allowed = distance;
        float radius = Mathf.Max(0.005f, distance * 0.04f);
        RaycastHit[] hits = Physics.SphereCastAll(pivot, radius, back, distance, CollisionMask,
                                                  QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            if (h.distance <= 0f) continue;
            if (h.collider.transform.IsChildOf(target)) continue;
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;
            if (h.collider.bounds.size.magnitude < MinObstacleSize) continue;
            if (h.distance < allowed) allowed = h.distance;
        }

        allowed = Mathf.Max(allowed, distance * MinDistanceFraction);

        float rate = allowed < currentDistance ? PullInSpeed : PushOutSpeed;
        currentDistance = Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-rate * dt));

        transform.SetPositionAndRotation(pivot + back * currentDistance, rot);
    }
}