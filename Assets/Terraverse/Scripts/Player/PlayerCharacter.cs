using System;
using Terraverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Terraverse.Player
{
    /// <summary>
    /// Third-person player: camera-relative movement, sprint on a stamina
    /// budget, and a short interaction probe out of the camera.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerCharacter : MonoBehaviour
    {
        [Header("Input")]
        [Tooltip("Assign Assets/Terraverse/Input/Terraverse.inputactions here.")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Camera")]
        [Tooltip("Leave empty to use Camera.main.")]
        [SerializeField] private Transform cameraTransform;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float sprintSpeed = 7.8f;
        [SerializeField] private float acceleration = 12f;
        [SerializeField] private float turnSmoothTime = 0.1f;
        [SerializeField] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -19.62f;

        [Header("Stamina")]
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float staminaDrainPerSecond = 18f;
        [SerializeField] private float staminaRegenPerSecond = 22f;
        [Tooltip("Seconds after sprinting stops before stamina starts returning.")]
        [SerializeField] private float staminaRegenDelay = 1f;

        [Header("Interaction")]
        [Tooltip("Height above the player's feet the probe starts from -- roughly chest height.")]
        [SerializeField] private float interactionHeight = 1.5f;
        [Tooltip("Reach, measured from the player. Not from the camera.")]
        [SerializeField] private float interactionRange = 3.5f;
        [SerializeField] private float interactionRadius = 0.4f;
        [Tooltip("How often the interaction probe runs. Every frame is wasteful.")]
        [SerializeField] private float interactionScanInterval = 0.1f;
        [SerializeField] private LayerMask interactionMask = ~0;

        [Tooltip("Layers counted as ground when a loaded save has to be put back on the surface.")]
        [SerializeField] private LayerMask groundMask = ~0;

        public event Action<float, float> StaminaChanged;
        public event Action<IInteractable> FocusChanged;

        public float Stamina { get; private set; }
        public float MaxStamina => maxStamina;
        public bool IsSprinting { get; private set; }
        public IInteractable Focus { get; private set; }

        private CharacterController _controller;
        private InputAction _moveAction;
        private InputAction _jumpAction;
        private InputAction _sprintAction;
        private InputAction _interactAction;

        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _turnSmoothVelocity;
        private float _timeSinceSprintEnded;
        private float _timeSinceScan;

        // Reused so the interaction probe allocates nothing per scan.
        private readonly RaycastHit[] _interactionHits = new RaycastHit[8];
        private readonly RaycastHit[] _groundHits = new RaycastHit[8];

        // Tall enough to clear the terrain's 60m range from below.
        private const float GroundProbeHeight = 250f;
        private const float GroundClearance = 0.1f;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            Stamina = maxStamina;

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            if (inputActions == null)
            {
                Debug.LogError($"[Terraverse] {name} has no InputActionAsset assigned -- " +
                               "the player cannot move. Assign " +
                               "Assets/Terraverse/Input/Terraverse.inputactions to its Input Actions " +
                               "field, or rebuild the scene with Terraverse > Build Playground Scene.", this);
                enabled = false;
                return;
            }

            var map = inputActions.FindActionMap("Player", throwIfNotFound: false);
            if (map == null)
            {
                Debug.LogError(
                    $"[Terraverse] '{inputActions.name}' has no 'Player' action map. " +
                    "If that is Unity's template InputSystem_Actions, assign " +
                    "Assets/Terraverse/Input/Terraverse.inputactions instead.", this);
                enabled = false;
                return;
            }

            _moveAction = map.FindAction("Move");
            _jumpAction = map.FindAction("Jump");
            _sprintAction = map.FindAction("Sprint");
            _interactAction = map.FindAction("Interact");
        }

        private void OnEnable()
        {
            inputActions?.FindActionMap("Player", throwIfNotFound: false)?.Enable();

            if (_interactAction != null)
            {
                _interactAction.performed += OnInteractPerformed;
            }
        }

        private void OnDisable()
        {
            if (_interactAction != null)
            {
                _interactAction.performed -= OnInteractPerformed;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            UpdateStamina(dt);
            UpdateMovement(dt);

            _timeSinceScan += dt;
            if (_timeSinceScan >= interactionScanInterval)
            {
                _timeSinceScan = 0f;
                ScanForInteractable();
            }
        }

        // -------------------------------------------------------------------
        // Movement
        // -------------------------------------------------------------------

        private void UpdateMovement(float dt)
        {
            Vector2 input = _moveAction?.ReadValue<Vector2>() ?? Vector2.zero;

            // Move relative to where the camera is looking, flattened to the
            // ground plane so looking up a cliff does not slow the player down.
            Vector3 forward = cameraTransform != null
                ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized
                : Vector3.forward;
            Vector3 right = cameraTransform != null
                ? Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized
                : Vector3.right;

            Vector3 desiredDirection = (forward * input.y + right * input.x);
            if (desiredDirection.sqrMagnitude > 1f)
            {
                desiredDirection.Normalize();
            }

            float targetSpeed = IsSprinting ? sprintSpeed : walkSpeed;
            Vector3 targetVelocity = desiredDirection * targetSpeed;

            // Smooth rather than snap, so direction changes read as momentum.
            _horizontalVelocity = Vector3.MoveTowards(
                _horizontalVelocity, targetVelocity, acceleration * dt);

            // Face the direction of travel.
            if (desiredDirection.sqrMagnitude > 0.001f)
            {
                float targetYaw = Mathf.Atan2(desiredDirection.x, desiredDirection.z) * Mathf.Rad2Deg;
                float yaw = Mathf.SmoothDampAngle(
                    transform.eulerAngles.y, targetYaw, ref _turnSmoothVelocity, turnSmoothTime);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            // Gravity. A small downward bias while grounded keeps the controller
            // pinned to slopes instead of skipping down them.
            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            if (_jumpAction != null && _jumpAction.WasPressedThisFrame() && _controller.isGrounded)
            {
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            _verticalVelocity += gravity * dt;

            Vector3 motion = _horizontalVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(motion * dt);
        }

        // -------------------------------------------------------------------
        // Stamina
        // -------------------------------------------------------------------

        private void UpdateStamina(float dt)
        {
            float previous = Stamina;

            bool wantsToSprint = _sprintAction != null && _sprintAction.IsPressed();

            // Sprinting needs intent, stamina, and actually moving on the
            // ground -- holding sprint while standing still should not drain.
            bool movingOnGround = _controller.isGrounded
                                  && _horizontalVelocity.sqrMagnitude > 0.1f;

            bool canSprint = wantsToSprint && movingOnGround && Stamina > 0f;

            if (canSprint)
            {
                Stamina = Mathf.Max(0f, Stamina - staminaDrainPerSecond * dt);
                _timeSinceSprintEnded = 0f;
            }
            else
            {
                _timeSinceSprintEnded += dt;
                if (_timeSinceSprintEnded >= staminaRegenDelay)
                {
                    Stamina = Mathf.Min(maxStamina, Stamina + staminaRegenPerSecond * dt);
                }
            }

            IsSprinting = canSprint;

            if (!Mathf.Approximately(previous, Stamina))
            {
                StaminaChanged?.Invoke(Stamina, maxStamina);
            }
        }

        // -------------------------------------------------------------------
        // Interaction
        // -------------------------------------------------------------------

        private void ScanForInteractable()
        {
            if (cameraTransform == null)
            {
                SetFocus(null);
                return;
            }

            // Aim along the camera, but measure from the PLAYER.
            //
            // Casting from the camera reads as correct until you do the
            // arithmetic. The camera orbits `distance` units back -- 4.5 by
            // default -- so a 3.5-unit range is spent a metre SHORT of the
            // player and never reaches the world in front of them. The probe
            // could only ever find things between the camera and the player's
            // back, which is nothing worth interacting with.
            //
            // Measuring from the player also makes the Inspector value mean
            // what it says: how far away you can interact with something,
            // independent of how the camera happens to be tuned.
            Vector3 origin = transform.position + Vector3.up * interactionHeight;

            // A sphere cast rather than a ray: a ray makes small pickups
            // frustrating to target with a stick, where fine aim is expensive.
            //
            // NonAlloc, and filtered, because the origin now sits inside the
            // player's own capsule. Plain SphereCast returns only the first
            // hit, which would be the player -- carrying no IInteractable, so
            // Focus would be null forever and Interact would never fire.
            int count = Physics.SphereCastNonAlloc(
                origin,
                interactionRadius,
                cameraTransform.forward,
                _interactionHits,
                interactionRange,
                interactionMask,
                QueryTriggerInteraction.Ignore);

            IInteractable best = null;
            float bestDistance = float.MaxValue;

            // Results come back unsorted, so find the nearest valid one.
            for (int i = 0; i < count; i++)
            {
                RaycastHit hitInfo = _interactionHits[i];

                if (hitInfo.collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (hitInfo.distance >= bestDistance)
                {
                    continue;
                }

                var candidate = hitInfo.collider.GetComponentInParent<IInteractable>();
                if (candidate == null || !candidate.CanInteract(this))
                {
                    continue;
                }

                best = candidate;
                bestDistance = hitInfo.distance;
            }

            SetFocus(best);
        }

        private void SetFocus(IInteractable next)
        {
            if (ReferenceEquals(Focus, next))
            {
                return;
            }

            Focus = next;
            FocusChanged?.Invoke(next);
        }

        private void OnInteractPerformed(InputAction.CallbackContext _)
        {
            if (Focus != null && Focus.CanInteract(this))
            {
                Focus.Interact(this);
            }
        }

        // -------------------------------------------------------------------
        // Save support
        // -------------------------------------------------------------------

#if UNITY_EDITOR
        // Draws the interaction probe, so a reach problem is visible in the
        // Scene view instead of being inferred from nothing happening.
        private void OnDrawGizmosSelected()
        {
            Transform aim = cameraTransform != null ? cameraTransform : Camera.main != null ? Camera.main.transform : null;
            if (aim == null)
            {
                return;
            }

            Vector3 origin = transform.position + Vector3.up * interactionHeight;
            Vector3 end = origin + aim.forward * interactionRange;

            Gizmos.color = new Color(1f, 0.85f, 0.4f, 0.9f);
            Gizmos.DrawLine(origin, end);
            Gizmos.DrawWireSphere(end, interactionRadius);
        }
#endif

        /// <summary>
        /// Moves the player without the CharacterController fighting it.
        /// Setting transform.position directly while the controller is enabled
        /// gets silently overridden on the next Move call.
        /// </summary>
        public void Teleport(Vector3 position, float yaw)
        {
            position = LiftOutOfGround(position);

            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _controller.enabled = true;

            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
        }

        /// <summary>Raises a position to the surface if the world has risen above it.</summary>
        /// <remarks>
        /// A saved position outlives the ground it was recorded on. Replacing
        /// the flat plane with terrain moved the surface about seven metres up,
        /// which left every existing save underneath the world: the controller
        /// either ejects the player or they drop straight through, with nothing
        /// logged to explain it. Sculpting terrain later would do the same.
        ///
        /// Putting them back on the surface is better than invalidating the
        /// save -- the save is still perfectly good, it is the world that moved.
        ///
        /// Only ever raises, never lowers. A save made mid-jump, or on top of
        /// something, is a position worth restoring as it is.
        ///
        /// Triggers are ignored deliberately: a point of interest's discovery
        /// sphere is fifteen metres across, and a probe that collides with one
        /// would strand the player in the air above the landmark.
        /// </remarks>
        private Vector3 LiftOutOfGround(Vector3 position)
        {
            Vector3 origin = position + Vector3.up * GroundProbeHeight;

            int count = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                _groundHits,
                GroundProbeHeight,
                groundMask,
                QueryTriggerInteraction.Ignore);

            // The lowest surface that is still ABOVE the saved position is the
            // one trapping the player. Anything below them is ground they could
            // legitimately be standing over.
            float surface = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                // Same reason as every other probe here: the player's own
                // colliders are in the way and are not ground.
                if (_groundHits[i].collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                float y = _groundHits[i].point.y;
                if (y > position.y && y < surface)
                {
                    surface = y;
                }
            }

            if (float.IsPositiveInfinity(surface))
            {
                return position;
            }

            Debug.Log(
                $"[Terraverse] Saved position was {surface - position.y:F1}m below the ground " +
                "-- the world has changed since it was written. Put back on the surface.");

            return new Vector3(position.x, surface + GroundClearance, position.z);
        }
    }
}
