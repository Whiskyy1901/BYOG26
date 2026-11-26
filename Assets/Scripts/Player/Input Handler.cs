using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class InputHandler : MonoBehaviour
{
    [HideInInspector] public bool takingInput =true; // To disable input for stun or an enemy attack
    
    private InputAction _moveAction;
    private Vector2 _moveVector;
    private InputAction _dashAction;
    private InputAction _sprintAction;
    private bool _isSprinting;
    private InputAction _switchAction;

    public Vector2 MoveVector => _moveVector;
    public InputAction DashAction => _dashAction;
    public bool IsSprinting => _isSprinting;
    public InputAction SwitchAction => _switchAction;


    private void Awake()
    {
        takingInput = true;
        _moveAction = InputSystem.actions.FindAction("Move");
        _dashAction = InputSystem.actions.FindAction("Dash");
        _sprintAction = InputSystem.actions.FindAction("Sprint");
        _switchAction = InputSystem.actions.FindAction("Switch");
    }
    private void OnEnable()
    {
        _moveAction?.Enable();
        _dashAction?.Enable();
        _sprintAction?.Enable();
        _switchAction?.Enable();
    }

    private void Update()
    {
        if (!takingInput)
        {
            _moveVector = Vector2.zero;
            _isSprinting = false;
            return;
        }
        _moveVector = _moveAction.ReadValue<Vector2>();
        _isSprinting = _sprintAction.IsInProgress();
        
        if(Application.isEditor)
            if (Keyboard.current.rKey.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
