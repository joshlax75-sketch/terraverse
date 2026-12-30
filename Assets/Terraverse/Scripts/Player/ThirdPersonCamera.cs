using Terraverse.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Terraverse.Player
{
    /// <summary>
    /// Orbiting third-person camera with device-correct look handling.
    /// </summary>
    /// <remarks>
    /// The important part of this class is <see cref="ApplyLook"/>.
    ///
    /// A mouse reports a per-frame DELTA -- how far it moved since the last
    /// frame. That is already frame-rate independent, so multiplying it by
    /// Time.deltaTime makes the mouse feel slower at high framerates, which is
    /// backwards.
    ///
    /// A stick reports a sustained POSITION -- how far it is pushed, every
    /// frame it is held. That is a rate, so it MUST be multiplied by
    /// Time.deltaTime or aiming behaves differently at 30fps and 60fps.
    ///
    /// Treating both the same way is the single most common reason a
    /// mouse-tuned camera feels wrong on a controller.
    ///
    /// Worth knowing: Cinemachine (free, via Package Manager) does all of this
    /// and far more, and is what most Unity projects end up using. This class
    /// is deliberately dependency-free so the project runs the moment you open
    /// it. Swapping to Cinemachine later is a contained change.
    /// </remarks>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Target")]
        [SerializeField] private Transform target;
        [Tooltip("Offset from the target's origin to the look-at pivot, roughly head height.")]
        [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);
        [SerializeField] private Vector3 shoulderOffset = new Vector3(0.6f, 0f, 0f);

        [Header("Distance")]
        [SerializeField] private float distance = 4.5f;
        [SerializeField] private float minDistance = 0.8f;
        [Tooltip("Radius of the probe that pulls the camera in through geometry.")]
        [SerializeField] private float collisionRadius = 0.25f;
        [SerializeField] private LayerMask collisionMask = ~0;

        [Header("Look")]
        [Tooltip("Degrees per unit of mouse delta, before the player's sensitivity setting.")]
        [SerializeField] private float mouseDegreesPerUnit = 0.08f;
        [Tooltip("Degrees per second at full stick deflection, before the player's sensitivity setting.")]
        [SerializeField] private float gamepadDegreesPerSecond = 180f;
        [Tooltip("Stick response curve. 1 is linear; higher keeps small movements precise.")]
        [Range(1f, 4f)]
        [SerializeField] private float gamepadResponseExponent = 2f;
        [SerializeField] private float minPitch = -40f;
        [SerializeField] private float maxPitch = 70f;

        private InputAction _lookAction;
        private float _yaw;
        private float _pitch;

        // Reused so the per-frame collision probe allocates nothing. Eight is
        // ample: we only need the nearest few hits between pivot and camera.
        private readonly RaycastHit[] _collisionHits = new RaycastHit[8];

        private void Awake()
        {
            // Two different failures with two different fixes, so they get two
            // different messages. "Could not find the Look action" sent someone
            // hunting through the input asset when the field was simply empty.
            if (inputActions == null)
            {
                Debug.LogError(
                    $"[Terraverse] {name} has no InputActionAsset assigned -- the camera cannot look. " +
                    "Assign Assets/Terraverse/Input/Terraverse.inputactions to its Input Actions field, " +
                    "or rebuild the scene with Terraverse > Build Playground Scene.", this);
            }
            else
            {
                _lookAction = inputActions.FindActionMap("Player", throwIfNotFound: false)?.FindAction("Look");

                if (_lookAction == null)
                {
                    Debug.LogError(
                        $"[Terraverse] '{inputActions.name}' has no Player/Look action. " +
                        "If that is Unity's template InputSystem_Actions, assign " +
                        "Assets/Terraverse/Input/Terraverse.inputactions instead.", this);
                }
            }

            if (target == null)
            {
                var player = FindFirstObjectByType<PlayerCharacter>();
                if (player != null)
                {
                    target = player.transform;
                }
            }

            Vector3 angles = transform.eulerAngles;
            _yaw = angles.y;
            _pitch = angles.x;
        }

        private void OnEnable()
        {
            // Enable() is idempotent, and both this and PlayerCharacter read
            // from the Player map -- neither should depend on the other's
            // enable order.
            inputActions?.FindActionMap("Player", throwIfNotFound: false)?.Enable();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // LateUpdate, not Update: the camera must read the player's position
        // AFTER the player has moved this frame, or it lags one frame behind
        // and the whole game feels slightly loose.
        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            ApplyLook();
            ApplyPosition();
        }

        private void ApplyLook()
        {
            Vector2 look = _lookAction?.ReadValue<Vector2>() ?? Vector2.zero;
            if (look.sqrMagnitude < 0.0001f)
            {
                return;
            }

            // Ask the action which physical device produced this value, rather
            // than checking the platform. A PC player can pick up a pad at any
            // moment and the camera should adapt immediately.
            bool fromGamepad = _lookAction?.activeControl?.device is Gamepad;

            float yawDelta;
            float pitchDelta;

            if (fromGamepad)
            {
                // Rate: integrate over time, and shape the response so small
                // stick movements stay precise while full deflection whips.
                float sensitivity = GameSettings.GamepadSensitivity;
                Vector2 shaped = new Vector2(
                    ApplyResponseCurve(look.x),
                    ApplyResponseCurve(look.y));

                float scale = gamepadDegreesPerSecond * sensitivity * Time.deltaTime;
                yawDelta = shaped.x * scale;
                pitchDelta = shaped.y * scale;
            }
            else
            {
                // Delta: consume raw. No Time.deltaTime here, deliberately.
                float sensitivity = GameSettings.MouseSensitivity;
                yawDelta = look.x * mouseDegreesPerUnit * sensitivity;
                pitchDelta = look.y * mouseDegreesPerUnit * sensitivity;
            }

            if (GameSettings.InvertLookY)
            {
                pitchDelta = -pitchDelta;
            }

            _yaw += yawDelta;
            // Screen-up should tilt the camera up, which is negative pitch in
            // Unity's left-handed rotation.
            _pitch = Mathf.Clamp(_pitch - pitchDelta, minPitch, maxPitch);
        }

        private float ApplyResponseCurve(float axis)
        {
            return Mathf.Sign(axis) * Mathf.Pow(Mathf.Abs(axis), gamepadResponseExponent);
        }

        private void ApplyPosition()
        {
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 pivot = target.position + pivotOffset + rotation * shoulderOffset;
            Vector3 back = -(rotation * Vector3.forward);

            // Pull the camera in rather than letting it clip through walls.
            //
            // The probe must skip the player's own colliders. The pivot sits at
            // head height INSIDE the CharacterController capsule, so an
            // unfiltered cast reports the player at distance ~0 and pins the
            // camera to minDistance forever -- the classic "camera stuck in the
            // character's back" bug.
            //
            // SphereCastNonAlloc rather than SphereCast because SphereCast
            // returns only the first hit, which here is the player. The results
            // are NOT sorted by distance, so we pick the nearest ourselves.
            float finalDistance = distance;

            int count = Physics.SphereCastNonAlloc(
                pivot,
                collisionRadius,
                back,
                _collisionHits,
                distance,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _collisionHits[i];

                // IsChildOf is true for the transform itself as well as its
                // children, which is exactly the "belongs to the player" test.
                if (hit.collider.transform.IsChildOf(target))
                {
                    continue;
                }

                if (hit.distance < finalDistance)
                {
                    finalDistance = hit.distance;
                }
            }

            finalDistance = Mathf.Max(minDistance, finalDistance);

            transform.SetPositionAndRotation(pivot + back * finalDistance, rotation);
        }
    }
}
