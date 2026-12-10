using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public sealed class IndicatorVisual : MonoBehaviour
{
    private const float StickThreshold = 0.25f;
    private const float StickChangeThreshold = 0.05f;

    [SerializeField] private GameObject pcIcon;
    [SerializeField] private GameObject controllerIcon;
    [SerializeField] private bool faceCamera = true;

    private static bool usingController;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeInputTracking()
    {
        usingController = Keyboard.current == null && Mouse.current == null && Gamepad.all.Count > 0;
        InputSystem.onEvent -= OnInputEvent;
        InputSystem.onEvent += OnInputEvent;
        InputSystem.onDeviceChange -= OnDeviceChange;
        InputSystem.onDeviceChange += OnDeviceChange;
    }

    private void Awake()
    {
        if (pcIcon == null)
            pcIcon = transform.Find("PC Icon")?.gameObject;
        if (controllerIcon == null)
            controllerIcon = transform.Find("Controller Icon")?.gameObject;
    }

    private void OnEnable() => UpdateVisual();

    private void LateUpdate() => UpdateVisual();

    private void UpdateVisual()
    {
        if (faceCamera && Camera.main is Camera camera)
            transform.rotation = camera.transform.rotation;

        bool showController = usingController && Gamepad.all.Count > 0;
        if (pcIcon != null && pcIcon.activeSelf == showController)
            pcIcon.SetActive(!showController);
        if (controllerIcon != null && controllerIcon.activeSelf != showController)
            controllerIcon.SetActive(showController);
    }

    private static void OnInputEvent(InputEventPtr inputEvent, InputDevice device)
    {
        if (!inputEvent.IsA<StateEvent>() && !inputEvent.IsA<DeltaStateEvent>())
            return;

        switch (device)
        {
            case Gamepad gamepad:
                if (HasButtonPress(inputEvent, gamepad)
                    || HasDpadPress(inputEvent, gamepad.dpad)
                    || HasStickMovement(inputEvent, gamepad.leftStick)
                    || HasStickMovement(inputEvent, gamepad.rightStick))
                    usingController = true;
                break;
            case Keyboard keyboard:
                if (HasButtonPress(inputEvent, keyboard))
                    usingController = false;
                break;
            case Mouse mouse:
                if (HasButtonPress(inputEvent, mouse)
                    || mouse.delta.ReadValueFromEvent(inputEvent).sqrMagnitude >= 1f
                    || (mouse.position.ReadValueFromEvent(inputEvent, out Vector2 position)
                        && (position - mouse.position.ReadValue()).sqrMagnitude >= 1f)
                    || mouse.scroll.ReadValueFromEvent(inputEvent) != Vector2.zero)
                    usingController = false;
                break;
        }
    }

    private static bool HasButtonPress(InputEventPtr inputEvent, InputDevice device)
    {
        foreach (InputControl control in inputEvent.EnumerateChangedControls(device))
        {
            if (control is ButtonControl button && !button.isPressed
                && button.ReadValueFromEvent(inputEvent, out float value) && value >= button.pressPointOrDefault)
                return true;
        }
        return false;
    }

    private static bool HasStickMovement(InputEventPtr inputEvent, StickControl stick)
    {
        if (!stick.ReadValueFromEvent(inputEvent, out Vector2 value)
            || value.sqrMagnitude < StickThreshold * StickThreshold)
            return false;

        Vector2 previous = stick.ReadValue();
        return previous.sqrMagnitude < StickThreshold * StickThreshold
            || (value - previous).sqrMagnitude >= StickChangeThreshold * StickChangeThreshold;
    }

    private static bool HasDpadPress(InputEventPtr inputEvent, DpadControl dpad)
    {
        if (!dpad.ReadValueFromEvent(inputEvent, out Vector2 direction))
            return false;

        Vector2 previous = dpad.ReadValue();
        return (direction.x != 0f && direction.x * previous.x <= 0f)
            || (direction.y != 0f && direction.y * previous.y <= 0f);
    }

    private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (device is Gamepad && change is InputDeviceChange.Removed or InputDeviceChange.Disconnected
            && Gamepad.all.Count == 0)
            usingController = false;
    }
}
