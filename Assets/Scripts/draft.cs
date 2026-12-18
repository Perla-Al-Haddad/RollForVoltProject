using Unity.Mathematics;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Playables;
using UnityEngine.UIElements;

public class NewMonoBehaviourScript : MonoBehaviour
{
    InputAction _moveAction;
    [SerializeField] GameObject bullet;
    Vector2 _moveInput;
    float _moveSpeed = 4f;

    Rigidbody _rigidbody;

    InputAction _jumpAction;
    InputAction _attackAction;
    bool _jumpInput;

    Animator _animatorController;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        _attackAction = InputSystem.actions.FindAction("attack");
        _attackAction.performed += ctx => Fire();

        _moveAction = InputSystem.actions.FindAction("move");
        _moveAction.performed += ctx => _moveInput = ctx.ReadValue<Vector2>();
        _moveAction.canceled += ctx => _moveInput = Vector2.zero;

        _jumpAction = InputSystem.actions.FindAction("jump");
        /*        
                _jumpAction.performed += ctx => _jumpInput = true;
                _jumpAction.canceled += ctx => _jumpInput = false;*/
        _jumpAction.performed += ctx => Jump();

        _rigidbody = GetComponent<Rigidbody>();
        _animatorController = GetComponent<Animator>();
        _animatorController.SetBool("enable", false);
    }

    void Fire()
    {
        GameObject bulletInst = Instantiate(bullet, transform.position, transform.rotation);
        bulletInst.transform.Translate(0, 1, 1);
        Rigidbody projectileRb = bulletInst.GetComponent<Rigidbody>();
        projectileRb.linearVelocity = new Vector3(0,0,30);
        Debug.Log("Shooting");
        Destroy(bulletInst, 15f);
    }

    void Jump()
    {
        _rigidbody.linearVelocity = new Vector3(_rigidbody.linearVelocity.x, 5f, _rigidbody.linearVelocity.z);
        _animatorController.SetTrigger("jump");
        //_rigidbody.AddForce(new Vector3(0, 5f, 0), ForceMode.Impulse);
    }

    // Update is called once per frame
    void Update()
    {
        if(_moveAction != null)
        {
            Vector3 move = new Vector3(_moveInput.x, 0, _moveInput.y);
            //this.transform.Translate(move * _moveSpeed * Time.deltaTime);
            _rigidbody.linearVelocity = new Vector3(move.x * _moveSpeed, _rigidbody.linearVelocity.y, move.z * _moveSpeed);
            _animatorController.SetBool("enable", true);
        }
        if (_moveInput == Vector2.zero)
        {
            _animatorController.SetBool("enable", false);
        }
        // no bueno, no need to check each frame. Use an event listener instead
        /*        if (_jumpAction != null && _jumpInput && _rigidbody.position.y <= 1)
                {
                    _rigidbody.linearVelocity = new Vector3(_rigidbody.linearVelocity.x, 5f, _rigidbody.linearVelocity.z);
                }*/
    }
}
