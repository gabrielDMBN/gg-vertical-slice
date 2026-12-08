using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float moveSpeed = 5f;
    [SerializeField] private bool hurt;
    [SerializeField, Min(0.1f)] private float hurtMoveSpeed = 1.5f;
    [SerializeField, Min(0.01f)] private float accelerationTime = 0.10f;
    [SerializeField, Min(0.01f)] private float decelerationTime = 0.06f;

    private CharacterController controller;
    private InputAction moveAction;
    private Vector3 moveDirection;
    private float currentSpeed;
    private float verticalSpeed;
    private bool dialogueMovementBlocked;
    private bool missionMovementBlocked;
    private bool lassoThrowMovementBlocked;
    private bool tutorialMovementBlocked;
    private Vector3? tutorialDestination;
    public bool IsHurt => hurt;
    public float MaxMoveSpeed => hurt ? Mathf.Min(moveSpeed, hurtMoveSpeed) : moveSpeed;
    public bool HasMovementInput { get; private set; }
    public bool IsInspectingItem { get; private set; }
    public bool IsInteractionBlockingMovement => dialogueMovementBlocked || missionMovementBlocked || IsInspectingItem;
    internal bool IsTutorialWalking => tutorialDestination.HasValue;

    internal void SetTutorialHurt(bool value) => hurt = value;

    internal void SetTutorialMovementBlocked(bool blocked)
    {
        tutorialMovementBlocked = blocked;
        tutorialDestination = null;
        ResetHorizontalMovementIfBlocked(true);
    }

    internal void WalkForTutorial(Transform destination)
    {
        SetTutorialMovementBlocked(true);
        tutorialDestination = destination.position;
    }

    internal void Teleport(Transform point) => Teleport(point.position, point.rotation);

    internal void Teleport(Vector3 position, Quaternion rotation)
    {
        bool wasEnabled = controller.enabled;
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        currentSpeed = 0f;
        verticalSpeed = 0f;
        moveDirection = Vector3.zero;
        controller.enabled = wasEnabled;
    }

    public void SetLassoThrowMovementBlocked(bool blocked)
    {
        lassoThrowMovementBlocked = blocked;
        ResetHorizontalMovementIfBlocked(blocked);
    }

    public void SetItemInspectionBlocked(bool blocked)
    {
        IsInspectingItem = blocked;
        ResetHorizontalMovementIfBlocked(blocked);
    }

    public void SetDialogueMovementBlocked(bool blocked)
    {
        dialogueMovementBlocked = blocked;
        ResetHorizontalMovementIfBlocked(blocked);
    }

    public void SetMissionMovementBlocked(bool blocked)
    {
        missionMovementBlocked = blocked;
        ResetHorizontalMovementIfBlocked(blocked);
    }

    private void ResetHorizontalMovementIfBlocked(bool blocked)
    {
        if (blocked)
        {
            currentSpeed = 0f;
            moveDirection = Vector3.zero;
        }
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        moveAction = InputSystem.actions?.FindAction("Player/Move");
        if (moveAction == null)
        {
            Debug.LogError("PlayerMovement requires the project-wide Player/Move input action.", this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        HasMovementInput = false;
        currentSpeed = 0f;
        verticalSpeed = 0f;
        moveDirection = Vector3.zero;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f || GameMenuController.BlocksGameplay)
            return;

        Vector2 input = IsInteractionBlockingMovement || lassoThrowMovementBlocked || tutorialMovementBlocked
            ? Vector2.zero : Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        HasMovementInput = input.sqrMagnitude > 0f;
        if (HasMovementInput)
        {
            Vector3 forward = Vector3.forward;
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                Transform cameraTransform = mainCamera.transform;
                forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.0001f)
                    forward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
                forward.Normalize();
            }

            Vector3 right = Vector3.Cross(Vector3.up, forward);
            moveDirection = (right * input.x + forward * input.y).normalized;
        }

        float distanceToDestination = float.PositiveInfinity;
        if (tutorialDestination is Vector3 destination)
        {
            Vector3 offset = Vector3.ProjectOnPlane(destination - transform.position, Vector3.up);
            distanceToDestination = offset.magnitude;
            if (distanceToDestination <= 0.05f)
            {
                tutorialDestination = null;
                currentSpeed = 0f;
            }
            else
            {
                moveDirection = offset / distanceToDestination;
                input = Vector2.up;
                HasMovementInput = true;
            }
        }

        float targetSpeed = MaxMoveSpeed * input.magnitude;
        float rampTime = targetSpeed > currentSpeed ? accelerationTime : decelerationTime;
        float speedChangeRate = moveSpeed / rampTime;
        float nextSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, speedChangeRate * deltaTime);
        float timeChangingSpeed = Mathf.Abs(nextSpeed - currentSpeed) / speedChangeRate;
        // Integrate the ramp, including frames where the target speed is reached early.
        float distance = (currentSpeed + nextSpeed) * 0.5f * timeChangingSpeed
            + nextSpeed * (deltaTime - timeChangingSpeed);
        currentSpeed = nextSpeed;

        verticalSpeed = controller.isGrounded ? -2f : verticalSpeed + Physics.gravity.y * deltaTime;
        Vector3 displacement = moveDirection * Mathf.Min(distance, distanceToDestination) +
            Vector3.up * (verticalSpeed * deltaTime);
        controller.Move(displacement);
    }
}
