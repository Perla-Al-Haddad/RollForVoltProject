using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody), typeof(Animator), typeof(Collider))]
public class Player : MonoBehaviour
{
    [Header("References")]
    static public int factor = 4;
    public Transform mainJoint;
    public Transform cameraTransform;

    [Header("Life Force")]
    [Min(1f)] public float maxLifeForce = 100f;
    public float lifeForce = 100f;
    [Tooltip("Energy drained per second while moving")]
    [Min(0f)] public float drainPerSecond = 1f;
    [Tooltip("Move drain multiplier in ball mode")]
    [Min(0f)] public float rollDrainMultiplier = 2f;
    [Tooltip("Energy cost for a full charge")]
    [Min(0f)] public float maxChargeCost = 25f;

    [Header("Spawn")]
    public bool startInBallMode = false;

    [Header("Audio")]
    public AudioClip deathSound;
    public AudioClip respawnSound;
    public AudioClip walkStepSound;
    public AudioClip rollLoopSound;
    public AudioClip chargeLoopSound;
    [Range(0f, 1f)] public float sfxVolume = 1f;
    [Range(0f, 1f)] public float walkVolume = 0.7f;
    public float stepInterval = 0.36f;
    [Range(0f, 1f)] public float rollMaxVolume = 0.85f;
    public float rollMinPitch = 0.75f;
    public float rollMaxPitch = 1.45f;
    [Range(0f, 1f)] public float chargeVolume = 0.85f;
    public float chargeMinPitch = 0.85f;
    public float chargeMaxPitch = 1.6f;

    AudioSource walkSource;
    AudioSource rollSource;
    AudioSource chargeSource;

    float stepTimer;

    public bool showDeathPrompt = true;

    InputAction restartAction;
    GUIStyle deathPromptStyle;

    static readonly string PipeTag = "Pipe";
    static readonly float PipeContactGrace = 0.1f * factor;

    // walk
    static readonly float WalkSpeed = 1.0f * factor;
    static readonly float WalkSmoothTime = 0.08f * factor;
    static readonly float WalkFaceTurnSpeed = 540f;     // Turn speed (deg/s)

    // Ball
    static readonly float RollMaxSpeed = 4f * factor;
    static readonly float RollAcceleration = 1f * factor;
    static readonly float RollBrake = 2.5f * factor;           // Braking decel
    static readonly float RollCoastDeceleration = 0.8f * factor; // Coasting decel
    static readonly float RollSteering = 300f;          // Steer speed (deg/s)
    static readonly float RollFaceTurnSpeed = 720f;     // Turn speed (deg/s)
    static readonly float RollFaceMinSpeed = 0.1f * factor;
    static readonly float AirControl = 0.3f * factor;
    static readonly float SpinDegreesPerUnit = 500f;  // Visual spin rate
    static readonly float MaxSpinSpeed = 1200f;        // Max visual spin (deg/s)
    static readonly float SpinAcceleration = 2000f;

    // slopes
    static readonly float RollDownhillBoost = 2.5f * factor;     // Downhill accel
    static readonly float RollDownhillMaxSpeed = 10f * factor;   // Downhill speed cap
    static readonly float RollUphillResistance = 3f * factor;    // Uphill drag
    static readonly float RollUphillInputPenalty = 1.5f;         // Uphill input loss

    // charge dash
    static readonly float ChargeTimeToMax = 1.2f;                // Seconds to full charge
    static readonly float ChargeBrake = 6f * factor;             // Stop speed while charging
    static readonly float ChargeAimTurnSpeed = 360f;             // Aim speed (deg/s)
    static readonly float ChargeMinSpin = 200f;                  // Start reverse spin (deg/s)
    static readonly float ChargeMaxSpin = 1800f;                 // Max reverse spin (deg/s)
    static readonly float ChargeSpinAcceleration = 4000f;        // Spin ramp rate
    static readonly float DashMinSpeed = 2f * factor;           // Min launch speed
    static readonly float DashMaxSpeed = 5f * factor;           // Max launch speed
    static readonly float DashDuration = 0.6f;                   // Dash length (s)
    static readonly float DashSteering = 30f;                    // Dash turn rate (deg/s)
    static readonly float DashHitImpulse = 4f;                   // Impact push force

    static readonly float TransformDeceleration = 3f * factor;

    static readonly float MaxWalkSlope = 50f * factor;
    static readonly bool TiltToSlope = true;
    static readonly float TiltSpeed = 12f;
    static readonly float GroundStick = 0.1f * factor;

    static readonly float ExtraGravityMultiplier = 2f * factor;
    static readonly int GroundMask = ~0;
    static readonly float GroundCheckDistance = 0.03f * factor;

    const string StateRollLoop = "closed_Roll_Loop";
    const string StateGoToRoll = "anim_open_GoToRoll";
    const string StateStopRoll = "anim_closed_StopRoll";
    const string StateOpen = "anim_open";
    const string StateClose = "anim_close";

    Animator anim;
    Rigidbody rb;
    Collider col;

    InputAction moveAction;
    InputAction rollAction;
    InputAction openCloseAction;
    InputAction chargeAction;

    float inputH, inputV;
    bool rollMode;

    float forwardSpeed;
    bool grounded;
    bool anchored;
    float pipeContactTimer;
    bool wasOnPipe;
    Quaternion pipeLockRotation;
    Vector3 groundNormal = Vector3.up;

    bool charging;
    float chargeAmount;
    bool launchRequested;
    float launchPower;
    float dashTimer;
    float dashSpeed;
    float dashPower;
    Vector3 dashDir;

    bool dead;
    bool closedByDeath;
    bool closed;
    bool closeAnimSeen;

    public float LifeForce => lifeForce;
    public bool IsDead => dead;

    public float PendingChargeCost => charging ? chargeAmount * maxChargeCost : 0f;


    float currentRollAngle = 0f;
    float currentSpinSpeed = 0f;

    void Awake()
    {
        anim = GetComponent<Animator>();
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();

        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        rollAction = InputSystem.actions.FindAction("Player/Roll", throwIfNotFound: true);
        openCloseAction = InputSystem.actions.FindAction("Player/OpenClose", throwIfNotFound: true);
        chargeAction = InputSystem.actions.FindAction("Player/Charge", throwIfNotFound: true);
        restartAction = InputSystem.actions.FindAction("Player/Restart");

        lifeForce = Mathf.Clamp(lifeForce, 0f, maxLifeForce);

        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearDamping = 0f;
        rb.sleepThreshold = 0f;

        col.sharedMaterial = new PhysicsMaterial("RobotNoFriction")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };

        if (cameraTransform == null && UnityEngine.Camera.main != null)
            cameraTransform = UnityEngine.Camera.main.transform;

        if (rollLoopSound != null)
        {
            rollSource = gameObject.AddComponent<AudioSource>();
            rollSource.clip = rollLoopSound;
            rollSource.loop = true;
            rollSource.playOnAwake = false;
            rollSource.volume = 0f;
            rollSource.outputAudioMixerGroup = SoundFX.GetSfxGroup();
        }

        if (chargeLoopSound != null)
        {
            chargeSource = gameObject.AddComponent<AudioSource>();
            chargeSource.clip = chargeLoopSound;
            chargeSource.loop = true;
            chargeSource.playOnAwake = false;
            chargeSource.volume = 0f;
            chargeSource.outputAudioMixerGroup = SoundFX.GetSfxGroup();
        }
    }
    void Start()
    {
        if (startInBallMode)
        {
            rollMode = true;
            anim.SetBool("Roll_Anim", true);
            anim.Play(StateRollLoop, 0, 0f);
        }
    }

    void OnAnimatorMove() { }

    void OnCollisionEnter(Collision c)
    {
        CheckPipe(c);
        ShoveHitBody(c);
    }

    void OnCollisionStay(Collision c) { CheckPipe(c); }

    void OnValidate()
    {
        maxLifeForce = Mathf.Max(1f, maxLifeForce);
        lifeForce = Mathf.Clamp(lifeForce, 0f, maxLifeForce);
    }

    void OnTriggerEnter(Collider other)
    {
        EnergyCell cell = other.GetComponentInParent<EnergyCell>();
        if (cell == null) return;

        float percent = cell.Collect();
        if (percent <= 0f) return;

        AddLifeForce(maxLifeForce * percent / 100f);
    }

    public void AddLifeForce(float amount)
    {
        lifeForce = Mathf.Clamp(lifeForce + amount, 0f, maxLifeForce);

        if (dead && lifeForce > 0f)
            Revive();
    }

    public bool CanAffordPercent(float percent, bool requireRemainder = true)
    {
        if (dead) return false;
        float cost = maxLifeForce * percent / 100f;
        return requireRemainder ? lifeForce > cost : lifeForce >= cost;
    }

    public bool TrySpendLifeForcePercent(float percent, bool requireRemainder = true)
    {
        if (!CanAffordPercent(percent, requireRemainder)) return false;
        float cost = maxLifeForce * percent / 100f;
        AddLifeForce(-cost);
        return true;
    }

    void Revive()
    {
        dead = false;
        PromptHUD.Instance?.SetDeathPromptVisible(false);

        SoundFX.Play(respawnSound, sfxVolume);

        if (closedByDeath)
        {
            closedByDeath = false;
            closed = false;
            anim.SetBool("Open_Anim", true);
        }
    }

    void UpdateLifeForce()
    {
        if (dead) return;

        AnimatorStateInfo s = anim.GetCurrentAnimatorStateInfo(0);
        bool transforming = IsTransformState(s);

        bool moving = new Vector2(inputH, inputV).sqrMagnitude > 0.001f
                   && !closed
                   && !charging
                   && !transforming;

        if (!moving) return;

        float drain = drainPerSecond * (rollMode ? rollDrainMultiplier : 1f) * Time.deltaTime;
        lifeForce = Mathf.Max(0f, lifeForce - drain);

        if (lifeForce <= 0f) Die();
    }

    void Die()
    {
        dead = true;
        lifeForce = 0f;

        charging = false;
        chargeAmount = 0f;
        launchRequested = false;

        if (showDeathPrompt)
            PromptHUD.Instance?.SetDeathPromptVisible(true);

        SoundFX.Play(deathSound, sfxVolume);

        anim.SetBool("Walk_Anim", false);
        if (!rollMode)
        {
            anim.SetBool("Open_Anim", false);
            closed = true;
            closedByDeath = true;
        }
    }

    void CheckPipe(Collision c)
    {
        if (HasTagInParents(c.collider.transform, PipeTag))
            pipeContactTimer = PipeContactGrace;
    }

    void ShoveHitBody(Collision c)
    {
        if (dashTimer <= 0f || c.rigidbody == null || c.rigidbody.isKinematic) return;

        Vector3 dir = Vector3.ProjectOnPlane(c.transform.position - transform.position, Vector3.up);
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : dashDir;
        dir = (dir + Vector3.up * 0.15f).normalized;

        c.rigidbody.AddForce(dir * DashHitImpulse * dashPower, ForceMode.Impulse);
    }

    static bool HasTagInParents(Transform t, string tag)
    {
        while (t != null)
        {
            if (t.CompareTag(tag)) return true;
            t = t.parent;
        }
        return false;
    }
    public void RestartLevel()
    {
        SoundFX.PlayPersistent(respawnSound, sfxVolume);
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void DrainLifeForce(float percentAmount)
    {
        if (IsDead || percentAmount <= 0f) return;

        float drainAmount = (percentAmount / 100f) * maxLifeForce;
        lifeForce = Mathf.Max(0f, lifeForce - drainAmount);

        if (lifeForce <= 0f)
        {
            Die();
        }
    }

    void Update()
    {
        UpdateLifeForce();

        if (dead)
        {
            inputH = 0f;
            inputV = 0f;

            if (restartAction != null && restartAction.WasPressedThisFrame())
                RestartLevel();

            return;
        }

        Vector2 move = moveAction.ReadValue<Vector2>();
        inputH = move.x;
        inputV = move.y;

        if (rollAction.WasPressedThisFrame())
        {
            rollMode = !rollMode;
            anim.SetBool("Roll_Anim", rollMode);
        }

        if (openCloseAction.WasPressedThisFrame())
        {
            bool open = !anim.GetBool("Open_Anim");
            anim.SetBool("Open_Anim", open);
            closed = !open;
        }

        bool moveInput = move.sqrMagnitude > 0.001f;
        anim.SetBool("Walk_Anim", moveInput && !rollMode && !closed);

        UpdateCharge();

        HandleMovementAudio();
    }

    void UpdateCharge()
    {
        bool inRollLoop = rollMode && anim.GetCurrentAnimatorStateInfo(0).IsName(StateRollLoop);

        if (charging && !inRollLoop)
        {
            charging = false;
            chargeAmount = 0f;
            return;
        }

        if (!charging)
        {
            if (inRollLoop && chargeAction.WasPressedThisFrame())
            {
                charging = true;
                chargeAmount = 0f;
            }
            return;
        }

        float affordable = maxChargeCost > 0.0001f ? Mathf.Clamp01(lifeForce / maxChargeCost) : 1f;
        chargeAmount = Mathf.Min(chargeAmount + Time.deltaTime / ChargeTimeToMax, affordable);

        if (chargeAction.WasReleasedThisFrame())
        {
            charging = false;
            launchRequested = true;
            launchPower = chargeAmount;

            lifeForce = Mathf.Max(0f, lifeForce - chargeAmount * maxChargeCost);
            chargeAmount = 0f;
        }
    }

    void LateUpdate()
    {
        AnimatorStateInfo s = anim.GetCurrentAnimatorStateInfo(0);
        bool ballSpin = rollMode && s.IsName(StateRollLoop);

        if (!closed) closeAnimSeen = false;
        else if (s.IsName(StateClose)) closeAnimSeen = true;

        bool closedSpin = !rollMode && closed && closeAnimSeen && !anim.IsInTransition(0) &&
                          (!IsTransformState(s) || s.normalizedTime >= 1f);

        if ((ballSpin || closedSpin) && mainJoint != null)
        {
            float targetSpin;
            float spinAccel = SpinAcceleration;

            if (charging)
            {
                targetSpin = -Mathf.Lerp(ChargeMinSpin, ChargeMaxSpin, chargeAmount);
                spinAccel = ChargeSpinAcceleration;
            }
            else
            {
                targetSpin = Mathf.Clamp(forwardSpeed * SpinDegreesPerUnit, -MaxSpinSpeed, MaxSpinSpeed);
                if (dashTimer > 0f) spinAccel = ChargeSpinAcceleration;
            }

            currentSpinSpeed = Mathf.MoveTowards(currentSpinSpeed, targetSpin, spinAccel * Time.deltaTime);
            currentRollAngle = Mathf.Repeat(currentRollAngle + currentSpinSpeed * Time.deltaTime, 360f);
            mainJoint.localRotation = Quaternion.Euler(0, -90, 57.623f - currentRollAngle);
        }
        else
        {
            currentRollAngle = 0f;
            currentSpinSpeed = 0f;
        }
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        UpdateGround();

        AnimatorStateInfo s = anim.GetCurrentAnimatorStateInfo(0);
        bool transforming = IsTransformState(s);
        bool rolling = s.IsName(StateRollLoop);

        if (!rolling || transforming || dead)
        {
            dashTimer = 0f;
            launchRequested = false;
        }

        bool walkableGround = grounded && Vector3.Angle(groundNormal, Vector3.up) <= MaxWalkSlope;

        bool noControl = dead || (closed && !rolling);
        bool rollPhysics = rolling || noControl;

        anchored = walkableGround && !rollPhysics;
        rb.useGravity = !anchored;

        bool onPipe = pipeContactTimer > 0f;
        pipeContactTimer -= dt;

        Vector3 wish = (transforming || noControl) ? Vector3.zero : GetWishDirection();
        Vector3 vel = rb.linearVelocity;

        Quaternion rot = rb.rotation;
        if (onPipe && wasOnPipe) rot = pipeLockRotation;

        if (!transforming || noControl)
        {
            if (rolling && charging)
            {
                if (wish.sqrMagnitude > 0.0025f)
                    rot = TurnToward(rot, wish, ChargeAimTurnSpeed, dt);
            }
            else if (rolling && dashTimer > 0f)
            {
                rot = TurnToward(rot, dashDir, RollFaceTurnSpeed, dt);
            }
            else if (rollPhysics)
            {
                Vector3 moveDir = Vector3.ProjectOnPlane(vel, rot * Vector3.up);
                if (moveDir.magnitude > RollFaceMinSpeed)
                    rot = TurnToward(rot, moveDir, RollFaceTurnSpeed, dt);
            }
            else if (wish.sqrMagnitude > 0.0025f)
            {
                rot = TurnToward(rot, wish, WalkFaceTurnSpeed, dt);
            }
        }

        if (onPipe)
        {
            pipeLockRotation = rot;
        }
        else if (TiltToSlope)
        {
            Vector3 targetUp = (walkableGround && !rolling) ? groundNormal : Vector3.up;
            Quaternion aligned = Quaternion.FromToRotation(rot * Vector3.up, targetUp) * rot;
            rot = Quaternion.Slerp(rot, aligned, 1f - Mathf.Exp(-TiltSpeed * dt));
        }

        wasOnPipe = onPipe;
        rb.MoveRotation(rot);

        if (launchRequested)
        {
            launchRequested = false;
            if (rolling && !transforming)
                StartDash(rot, launchPower);
        }

        if (transforming && !noControl)
        {
            if (anchored)
            {
                vel = AnchoredVelocity(vel, Vector3.zero, TransformDeceleration, dt);
            }
            else
            {
                Vector3 flat = new Vector3(vel.x, 0f, vel.z);
                flat = Vector3.MoveTowards(flat, Vector3.zero, TransformDeceleration * dt);
                vel = new Vector3(flat.x, vel.y, flat.z);
            }
        }
        else if (rollPhysics)
        {
            if (charging)
                vel = ChargeVelocity(vel, dt);
            else if (dashTimer > 0f)
                vel = DashVelocity(vel, wish, dt);
            else
                vel = RollVelocity(vel, wish, dt);
        }
        else
        {
            vel = WalkVelocity(vel, wish, dt);
        }

        rb.linearVelocity = vel;

        if (!grounded && ExtraGravityMultiplier > 1f)
            rb.AddForce(Physics.gravity * (ExtraGravityMultiplier - 1f), ForceMode.Acceleration);

        forwardSpeed = Vector3.Dot(vel, rot * Vector3.forward);
    }

    void HandleMovementAudio()
    {
        float speed = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude;

        if (!dead && !rollMode && grounded && speed > 0.25f && walkStepSound != null)
        {
            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0f)
            {
                float pitch = Random.Range(0.93f, 1.07f);
                SoundFX.Play(walkStepSound, walkVolume * sfxVolume, pitch);
                stepTimer = stepInterval * Mathf.Clamp(WalkSpeed / speed, 0.7f, 1.4f);
            }
        }
        else
        {
            stepTimer = 0.08f;
        }

        if (rollSource != null)
        {
            float speedRatio = Mathf.Clamp01(speed / RollMaxSpeed);
            float targetVolume = (!dead && rollMode && grounded && speed > 0.25f)
                ? speedRatio * rollMaxVolume * sfxVolume
                : 0f;

            rollSource.volume = Mathf.MoveTowards(rollSource.volume, targetVolume, Time.deltaTime * 8f);

            if (rollSource.volume > 0.005f)
            {
                if (!rollSource.isPlaying)
                    rollSource.Play();
                rollSource.pitch = Mathf.Lerp(rollMinPitch, rollMaxPitch, speedRatio);
            }
            else if (rollSource.isPlaying)
            {
                rollSource.Stop();
            }
        }

        if (chargeSource != null)
        {
            if (!dead && charging)
            {
                if (!chargeSource.isPlaying)
                    chargeSource.Play();

                chargeSource.volume = chargeVolume * sfxVolume;
                chargeSource.pitch = Mathf.Lerp(chargeMinPitch, chargeMaxPitch, chargeAmount);
            }
            else if (chargeSource.isPlaying)
            {
                chargeSource.Stop();
            }
        }
    }


    Vector3 GetWishDirection()
    {
        Vector3 f = Vector3.forward;
        Vector3 r = Vector3.right;

        if (cameraTransform != null)
        {
            f = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            r = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up);
            if (f.sqrMagnitude < 0.0001f)
                f = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
            f.Normalize();
            r.Normalize();
        }

        return Vector3.ClampMagnitude(f * inputV + r * inputH, 1f);
    }

    static Quaternion TurnToward(Quaternion rot, Vector3 dir, float degreesPerSecond, float dt)
    {
        Vector3 up = rot * Vector3.up;
        Vector3 flat = Vector3.ProjectOnPlane(dir, up);
        if (flat.sqrMagnitude < 0.000001f) return rot;

        Quaternion target = Quaternion.LookRotation(flat.normalized, up);
        return Quaternion.RotateTowards(rot, target, degreesPerSecond * dt);
    }

    static Vector3 AlongSurface(Vector3 dir, Vector3 normal)
    {
        float m = dir.magnitude;
        if (m < 0.0001f) return Vector3.zero;

        Vector3 p = Vector3.ProjectOnPlane(dir, normal);
        return p.sqrMagnitude < 0.00000001f ? Vector3.zero : p.normalized * m;
    }

    Vector3 WalkVelocity(Vector3 vel, Vector3 wish, float dt)
    {
        float accel = WalkSpeed / Mathf.Max(WalkSmoothTime, 0.01f);

        if (anchored)
        {
            Vector3 target = AlongSurface(wish, groundNormal) * WalkSpeed;
            return AnchoredVelocity(vel, target, accel, dt);
        }

        Vector3 flatVel = new Vector3(vel.x, 0f, vel.z);
        flatVel = Vector3.MoveTowards(flatVel, wish * WalkSpeed, accel * (grounded ? 1f : AirControl) * dt);

        return new Vector3(flatVel.x, vel.y, flatVel.z);
    }

    Vector3 AnchoredVelocity(Vector3 vel, Vector3 targetAlongSurface, float accel, float dt)
    {
        Vector3 current = Vector3.ProjectOnPlane(vel, groundNormal);
        current = Vector3.MoveTowards(current, targetAlongSurface, accel * dt);
        return current - groundNormal * GroundStick;
    }

    Vector3 RollVelocity(Vector3 vel, Vector3 wish, float dt)
    {
        Vector3 n = grounded ? groundNormal : Vector3.up;
        Vector3 v = grounded ? Vector3.ProjectOnPlane(vel, n) : new Vector3(vel.x, 0f, vel.z);
        Vector3 downhill = grounded ? Vector3.ProjectOnPlane(Vector3.down, n) : Vector3.zero;

        float control = grounded ? 1f : AirControl;
        Vector3 wishG = AlongSurface(wish, n);
        float wishMag = wishG.magnitude;
        float speed = v.magnitude;

        if (wishMag > 0.05f)
        {
            Vector3 wishDir = wishG / wishMag;

            if (speed > 0.05f)
            {
                Vector3 dir = v / speed;

                float maxRadians = RollSteering * Mathf.Deg2Rad * control * dt;
                v = Vector3.RotateTowards(dir, wishDir, maxRadians, 0f) * speed;

                float dot = Vector3.Dot(dir, wishDir);
                if (dot < 0f)
                    v = Vector3.MoveTowards(v, Vector3.zero, RollBrake * -dot * wishMag * control * dt);
            }

            float along = Vector3.Dot(v, wishDir);
            float targetSpeed = RollMaxSpeed * wishMag;
            if (along < targetSpeed)
            {
                float t = Mathf.Clamp01(along / RollMaxSpeed);
                float a = RollAcceleration * Mathf.Lerp(1f, 0.4f, t) * control;

                float uphillness = Mathf.Max(0f, -Vector3.Dot(wishDir, downhill));
                a *= Mathf.Clamp01(1f - uphillness * RollUphillInputPenalty);

                v += wishDir * Mathf.Min(a * dt, targetSpeed - along);
            }
        }
        else if (grounded)
        {
            v = Vector3.MoveTowards(v, Vector3.zero, RollCoastDeceleration * dt);
        }

        if (grounded && downhill.sqrMagnitude > 0.0001f)
        {
            bool movingDownhill = Vector3.Dot(v, downhill) >= 0f;

            if (movingDownhill)
            {
                if (v.magnitude < RollDownhillMaxSpeed)
                    v += downhill * RollDownhillBoost * dt;
            }
            else
            {
                v += downhill * RollUphillResistance * dt;
            }
        }

        return grounded ? v : new Vector3(v.x, vel.y, v.z);
    }

    Vector3 ChargeVelocity(Vector3 vel, float dt)
    {
        Vector3 n = grounded ? groundNormal : Vector3.up;
        Vector3 v = grounded ? Vector3.ProjectOnPlane(vel, n) : new Vector3(vel.x, 0f, vel.z);

        v = Vector3.MoveTowards(v, Vector3.zero, ChargeBrake * dt);

        return grounded ? v : new Vector3(v.x, vel.y, v.z);
    }

    void StartDash(Quaternion rot, float power)
    {
        Vector3 n = grounded ? groundNormal : Vector3.up;
        Vector3 dir = Vector3.ProjectOnPlane(rot * Vector3.forward, n);
        if (dir.sqrMagnitude < 0.0001f) dir = rot * Vector3.forward;

        dashDir = dir.normalized;
        dashPower = power;
        dashSpeed = Mathf.Lerp(DashMinSpeed, DashMaxSpeed, power);
        dashTimer = DashDuration;
    }

    Vector3 DashVelocity(Vector3 vel, Vector3 wish, float dt)
    {
        Vector3 n = grounded ? groundNormal : Vector3.up;

        Vector3 wishG = AlongSurface(wish, n);
        if (wishG.magnitude > 0.05f)
            dashDir = Vector3.RotateTowards(dashDir, wishG.normalized, DashSteering * Mathf.Deg2Rad * dt, 0f);
        dashDir = Vector3.ProjectOnPlane(dashDir, n).normalized;

        dashTimer -= dt;
        float t = 1f - Mathf.Clamp01(dashTimer / DashDuration);
        float speed = Mathf.Lerp(dashSpeed, RollMaxSpeed, t * t);

        Vector3 v = dashDir * speed;
        return grounded ? v : new Vector3(v.x, vel.y, v.z);
    }

    bool IsTransformState(AnimatorStateInfo s)
    {
        return s.IsName(StateOpen) || s.IsName(StateClose) ||
               s.IsName(StateGoToRoll) || s.IsName(StateStopRoll);
    }

    void UpdateGround()
    {
        Bounds b = col.bounds;
        float radius = Mathf.Min(b.extents.x, b.extents.z) * 0.9f;
        float distance = b.extents.y - radius + GroundCheckDistance;

        grounded = Physics.SphereCast(b.center, radius, Vector3.down, out RaycastHit hit, distance,
                                      GroundMask, QueryTriggerInteraction.Ignore);
        groundNormal = grounded ? hit.normal : Vector3.up;
    }

}