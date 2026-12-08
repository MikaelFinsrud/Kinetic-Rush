using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputManager : MonoBehaviour
{
    public static InputManager Instance { get; private set; }

    public event Action OnJumpActionPerformed;
    public event Action OnSlideActionStarted;
    public event Action OnSlideActionStopped;

    private PlayerInputActions _playerInputActions;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("InputManager already exists!.");
            Destroy(this.gameObject);
            return;
        }
        Instance = this;

        _playerInputActions = new PlayerInputActions();
        _playerInputActions.Player.Enable();

        _playerInputActions.Player.Jump.performed += JumpPerformed;
        _playerInputActions.Player.Slide.performed += SlidePerformed;
        _playerInputActions.Player.Slide.canceled += SlideCanceled;
    }

    private void JumpPerformed(InputAction.CallbackContext context)
    {
        OnJumpActionPerformed?.Invoke();
    }

    private void OnDestroy()
    {
        if (_playerInputActions != null)
        {
            _playerInputActions.Player.Jump.performed -= JumpPerformed;
            _playerInputActions.Player.Slide.performed -= SlidePerformed;
            _playerInputActions.Player.Slide.canceled -= SlideCanceled;
            _playerInputActions.Player.Disable();
            _playerInputActions.Dispose();
        }

        if (Instance == this)
            Instance = null;
    }

    private void SlidePerformed(InputAction.CallbackContext context)
    {
        OnSlideActionStarted?.Invoke();
    }

    private void SlideCanceled(InputAction.CallbackContext context)
    {
        OnSlideActionStopped?.Invoke();
    }

    public Vector2 GetMovementVectorNormalized()
    {
        return _playerInputActions.Player.Movement.ReadValue<Vector2>().normalized;
    }

    public Vector2 GetLookInputVector()
    {
        return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
    }

    public bool IsSlidingHeld()
    {
        return _playerInputActions.Player.Slide.IsPressed();
    }
}
