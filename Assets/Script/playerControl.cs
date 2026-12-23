using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Hareket Hızları")]
    public float walkSpeed = 3.0f;
    public float runSpeed = 5.4f;
    public float crouchSpeed = 1.7f;

    [Header("Dönüş Yumuşatma Ayarı")]
    public float characterTurnSpeed = 10f;

    [Header("Eğilme (Gizlilik) Ayarları")]
    public KeyCode crouchKey = KeyCode.LeftControl;
    public bool isCrouching;
    [Range(0.45f, 0.85f)] public float crouchHeightRatio = 0.6f;
    public float crouchTransitionSpeed = 14f;

    [Header("Zıplama ve Hava Kontrolü")]
    public bool canJump = true;
    public float jumpForce = 3.2f;
    public float fallMultiplier = 2.2f;
    [Range(0.2f, 1f)] public float airMoveMultiplier = 0.55f;
    public float groundCheckDistance = 0.22f;
    public LayerMask groundLayer = ~0;

    [Header("Animasyon Ayarları")]
    public Animator animator;
    public float animDampTime = 0.08f;

    public bool IsRunningNow => isRunning && moveInput.sqrMagnitude > 0.01f;

    private Rigidbody rb;
    private CapsuleCollider capsuleCol;
    private ResourceManager playerResources;
    private Transform camTransform;
    private Vector3 moveInput;
    private bool isRunning;
    private bool jumpRequested;
    private bool isJumping;
    private float jumpGraceTimer;
    private bool grounded;
    private bool wasGrounded = true;
    private float lastAirVy = 0f;
    private Vector3 groundNormal = Vector3.up;
    private float stepTimer;

    private float standingHeight;
    private Vector3 standingCenter;

    private string speedParam;
    private string crouchParam;
    private string runParam;
    private string walkParam;
    private string groundedParam;
    private string jumpTriggerParam;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        playerResources = GetComponent<ResourceManager>();
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        capsuleCol = GetComponent<CapsuleCollider>();
        if (capsuleCol != null)
        {
            standingHeight = capsuleCol.height;
            standingCenter = capsuleCol.center;
        }

        if (Camera.main != null)
            camTransform = Camera.main.transform;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        CacheAnimatorParameters();
    }

    void Update()
    {
        if (Time.timeScale == 0f || (GameStateManager.Instance != null && !GameStateManager.Instance.IsPlaying))
        {
            moveInput = Vector3.zero;
            isRunning = false;
            UpdateAnimations(false, 0f, grounded);
            return;
        }

        if (camTransform == null && Camera.main != null)
            camTransform = Camera.main.transform;

        grounded = IsGrounded(out groundNormal);
        if (!wasGrounded && grounded && lastAirVy < -1.8f)
            AudioDirector.Instance?.PlayLand(-lastAirVy);
        if (grounded)
            lastAirVy = 0f;
        else if (rb != null)
            lastAirVy = Mathf.Min(lastAirVy, rb.linearVelocity.y);
        wasGrounded = grounded;

        if (jumpGraceTimer > 0f)
            jumpGraceTimer -= Time.deltaTime;
        else if (grounded && rb != null && rb.linearVelocity.y <= 0.1f)
        {
            isJumping = false;
            if (animator != null && !string.IsNullOrEmpty(jumpTriggerParam))
                animator.ResetTrigger(jumpTriggerParam);
        }

        if (Input.GetKeyDown(crouchKey) && grounded)
        {
            if (!isCrouching)
            {
                isCrouching = true;
                AudioDirector.Instance?.PlayCrouchToggle(true);
            }
            else if (CanStandUp())
            {
                isCrouching = false;
                AudioDirector.Instance?.PlayCrouchToggle(false);
            }
        }

        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        Vector3 forward = camTransform != null ? camTransform.forward : transform.forward;
        Vector3 right = camTransform != null ? camTransform.right : transform.right;
        forward.y = 0f;
        right.y = 0f;

        Vector3 rawDir = forward.normalized * v + right.normalized * h;
        moveInput = rawDir.sqrMagnitude > 1f ? rawDir.normalized : rawDir;

        bool hasMovement = moveInput.sqrMagnitude > 0.01f;
        bool canSprint = playerResources == null || !playerResources.IsOutOfOxygen;

        if (hasMovement && canSprint && Input.GetKey(KeyCode.LeftShift) && (!isCrouching || CanStandUp()))
        {
            isCrouching = false;
            isRunning = true;
        }
        else
        {
            isRunning = false;
        }

        if (canJump && !isCrouching && Input.GetKeyDown(KeyCode.Space) && grounded)
        {
            jumpRequested = true;
            if (animator != null && !string.IsNullOrEmpty(jumpTriggerParam))
                animator.SetTrigger(jumpTriggerParam);
        }

        float currentTargetSpeed = hasMovement
            ? (isCrouching ? crouchSpeed : (isRunning ? runSpeed : walkSpeed))
            : 0f;

        UpdateFootsteps(hasMovement);
        UpdateColliderHeight();
        UpdateAnimations(hasMovement, currentTargetSpeed, grounded);
    }

    private void UpdateFootsteps(bool hasMovement)
    {
        if (!hasMovement || !grounded)
        {
            stepTimer = 0.08f;
            return;
        }

        stepTimer -= Time.deltaTime;
        if (stepTimer <= 0f)
        {
            AudioDirector.Instance?.PlayFootstep(isCrouching, isRunning);
            stepTimer = isRunning ? 0.30f : (isCrouching ? 0.62f : 0.45f);
        }
    }

    void FixedUpdate()
    {
        if (Time.timeScale == 0f || (GameStateManager.Instance != null && !GameStateManager.Instance.IsPlaying))
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            return;
        }

        rb.angularVelocity = Vector3.zero;

        if (camTransform != null)
        {
            Quaternion targetRotation = Quaternion.Euler(0f, camTransform.eulerAngles.y, 0f);
            Quaternion nextRotation = Quaternion.Slerp(rb.rotation, targetRotation, characterTurnSpeed * Time.fixedDeltaTime);
            rb.MoveRotation(nextRotation);
        }

        if (jumpRequested)
        {
            jumpRequested = false;
            isJumping = true;
            jumpGraceTimer = 0.22f;
            AudioDirector.Instance?.PlayJump();
            Vector3 vel = moveInput * (isRunning ? runSpeed : walkSpeed);
            vel.y = 0f;
            rb.linearVelocity = vel;
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            return;
        }

        float baseSpeed = isCrouching ? crouchSpeed : (isRunning ? runSpeed : walkSpeed);
        float effectiveSpeed = grounded ? baseSpeed : baseSpeed * airMoveMultiplier;

        if (grounded && !isJumping)
        {
            if (moveInput.sqrMagnitude > 0.001f)
            {
                Vector3 slopeDir = Vector3.ProjectOnPlane(moveInput, groundNormal).normalized;
                Vector3 targetVel = slopeDir * effectiveSpeed;
                if (groundNormal.y > 0.99f && targetVel.y > 0f)
                    targetVel.y = 0f;
                rb.linearVelocity = targetVel;
            }
            else
            {
                // Hold steady on slopes/stairs instead of sliding down or bouncing
                rb.linearVelocity = new Vector3(0f, Mathf.Min(0f, rb.linearVelocity.y * 0.25f), 0f);
                rb.AddForce(-Physics.gravity, ForceMode.Acceleration);
            }
        }
        else
        {
            Vector3 velocity = moveInput * effectiveSpeed;
            float vy = rb.linearVelocity.y;
            if (!isJumping && vy > 0.25f)
                vy = 0.25f;
            velocity.y = vy;
            rb.linearVelocity = velocity;
        }

        if (!grounded && rb.linearVelocity.y < 0f)
        {
            rb.AddForce(Vector3.up * Physics.gravity.y * (fallMultiplier - 1f), ForceMode.Acceleration);
        }
    }

    private void UpdateColliderHeight()
    {
        if (capsuleCol == null) return;

        float bottomY = standingCenter.y - (standingHeight * 0.5f);
        float minValidHeight = capsuleCol.radius * 2f;
        float desiredHeight = isCrouching ? standingHeight * crouchHeightRatio : standingHeight;
        float targetHeight = Mathf.Max(minValidHeight, desiredHeight);

        capsuleCol.height = Mathf.Lerp(capsuleCol.height, targetHeight, crouchTransitionSpeed * Time.deltaTime);
        capsuleCol.center = new Vector3(standingCenter.x, bottomY + (capsuleCol.height * 0.5f), standingCenter.z);
    }

    private bool CanStandUp()
    {
        if (capsuleCol == null) return true;

        float checkDistance = standingHeight - capsuleCol.height;
        if (checkDistance <= 0.02f) return true;

        Vector3 origin = transform.position + Vector3.up * (capsuleCol.height * 0.5f);
        return !Physics.SphereCast(origin, capsuleCol.radius * 0.9f, Vector3.up, out _, checkDistance, groundLayer, QueryTriggerInteraction.Ignore);
    }

    private void UpdateAnimations(bool hasMovement, float currentSpeed, bool isOnGround)
    {
        if (animator == null) return;

        if (!string.IsNullOrEmpty(speedParam))
            animator.SetFloat(speedParam, currentSpeed, animDampTime, Time.deltaTime);
        if (!string.IsNullOrEmpty(crouchParam))
            animator.SetBool(crouchParam, isCrouching);
        if (!string.IsNullOrEmpty(runParam))
            animator.SetBool(runParam, hasMovement && isRunning);
        if (!string.IsNullOrEmpty(walkParam))
            animator.SetBool(walkParam, hasMovement && !isRunning && !isCrouching);
        if (!string.IsNullOrEmpty(groundedParam))
            animator.SetBool(groundedParam, isOnGround);
    }

    private bool IsGrounded(out Vector3 normal)
    {
        Vector3 rayOrigin = transform.position + Vector3.up * 0.42f;
        if (Physics.SphereCast(rayOrigin, 0.30f, Vector3.down, out RaycastHit hit, groundCheckDistance + 0.22f, groundLayer, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y >= 0.55f)
            {
                normal = hit.normal;
                return true;
            }
        }
        normal = Vector3.up;
        return false;
    }

    private void CacheAnimatorParameters()
    {
        if (animator == null) return;

        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.type == AnimatorControllerParameterType.Float &&
                string.Equals(param.name, "Speed", StringComparison.OrdinalIgnoreCase))
                speedParam = param.name;
            else if (param.type == AnimatorControllerParameterType.Bool &&
                     string.Equals(param.name, "IsCrouching", StringComparison.OrdinalIgnoreCase))
                crouchParam = param.name;
            else if (param.type == AnimatorControllerParameterType.Bool &&
                     string.Equals(param.name, "isRunning", StringComparison.OrdinalIgnoreCase))
                runParam = param.name;
            else if (param.type == AnimatorControllerParameterType.Bool &&
                     string.Equals(param.name, "isWalking", StringComparison.OrdinalIgnoreCase))
                walkParam = param.name;
            else if (param.type == AnimatorControllerParameterType.Bool &&
                     string.Equals(param.name, "isGrounded", StringComparison.OrdinalIgnoreCase))
                groundedParam = param.name;
            else if (param.type == AnimatorControllerParameterType.Trigger &&
                     string.Equals(param.name, "Jump", StringComparison.OrdinalIgnoreCase))
                jumpTriggerParam = param.name;
        }
    }
}
