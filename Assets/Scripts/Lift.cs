using UnityEngine;

public class Lift : MonoBehaviour
{
    [Header("References")]
    public LiftGenerator generator;
    [Tooltip("Moving platform transform")]
    public Transform platform;

    [Header("Movement")]
    [Tooltip("Distance the platform rises")]
    public float travelHeight = 1f;
    [Tooltip("Seconds per trip")]
    public float travelTime = 4f;
    public float pauseAtBottom = 1.5f;
    public float pauseAtTop = 1.5f;
    public AnimationCurve easing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    enum Phase { Stopped, WaitBottom, Up, WaitTop, Down }

    Phase phase = Phase.Stopped;
    float phaseTimer;
    float progress;

    Rigidbody body;
    MovingPlatform mover;
    Vector3 startPosition;
    Vector3 axis;

    public bool IsMoving => phase == Phase.Up || phase == Phase.Down;

    void Awake()
    {
        if (platform == null)
        {
            enabled = false;
            return;
        }

        if (!platform.TryGetComponent(out body))
            body = platform.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        if (!platform.TryGetComponent(out mover))
            mover = platform.gameObject.AddComponent<MovingPlatform>();

        startPosition = platform.position;
        axis = transform.up;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        bool powered = generator != null && generator.IsOn;
        float trip = Mathf.Max(travelTime, 0.01f);

        phaseTimer += dt;

        switch (phase)
        {
            case Phase.Stopped:
                progress = 0f;
                if (powered) SetPhase(Phase.WaitBottom);
                break;

            case Phase.WaitBottom:
                progress = 0f;
                if (phaseTimer >= pauseAtBottom)
                    SetPhase(powered ? Phase.Up : Phase.Stopped);
                break;

            case Phase.Up:
                progress = easing.Evaluate(Mathf.Clamp01(phaseTimer / trip));
                if (phaseTimer >= trip) SetPhase(Phase.WaitTop);
                break;

            case Phase.WaitTop:
                progress = 1f;
                if (phaseTimer >= pauseAtTop) SetPhase(Phase.Down);
                break;

            case Phase.Down:
                progress = 1f - easing.Evaluate(Mathf.Clamp01(phaseTimer / trip));
                if (phaseTimer >= trip) SetPhase(Phase.WaitBottom);
                break;
        }

        Vector3 target = startPosition + axis * (travelHeight * progress);
        mover.Velocity = (target - body.position) / dt;
        body.MovePosition(target);
    }

    void SetPhase(Phase next)
    {
        phase = next;
        phaseTimer = 0f;
    }

    void OnDrawGizmosSelected()
    {
        if (platform == null) return;

        Vector3 bottom = Application.isPlaying ? startPosition : platform.position;
        Vector3 top = bottom + transform.up * travelHeight;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(bottom, top);

        Renderer[] rends = platform.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return;

        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++)
            b.Encapsulate(rends[i].bounds);

        Gizmos.DrawWireCube(b.center + (top - platform.position), b.size);
    }
}