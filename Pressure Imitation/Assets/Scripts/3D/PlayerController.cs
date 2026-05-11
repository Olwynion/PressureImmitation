using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float runSpeed = 8f;
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = -9.81f;
    
    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maxLookAngle = 80f;
    [SerializeField] private bool invertY = false;
    
    [Header("Ground Check")]
    [SerializeField] private LayerMask groundMask = -1;
    [SerializeField] private float groundCheckDistance = 0.2f;
    
    [Header("References")]
    [SerializeField] private Camera playerCam;
    
    private CharacterController controller;
    private Vector3 velocity;
    private bool isGrounded;
    private float xRotation = 0f;
    private float currentSpeed;
    
    private float horizontalInput;
    private float verticalInput;
    private bool isRunning;
    private bool jumpPressed;
    
    void Start()
    {
        controller = GetComponent<CharacterController>();
        
        if (playerCam == null)
        {
            playerCam = GameObject.Find("PlayerCam")?.GetComponent<Camera>();
            if (playerCam == null)
                playerCam = GetComponentInChildren<Camera>();
        }
        
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
    
    void Update()
    {
        // ПРОВЕРКА: если действие активно - не обрабатываем управление
        InteractionSystem interactionSystem = FindObjectOfType<InteractionSystem>();
        if (interactionSystem != null && interactionSystem.IsActionActive())
        {
            // Если действие активно, но курсор должен быть видимым
            if (Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            return; // Выходим, не обрабатываем движение
        }
        
        HandleInput();
        HandleMouseLook();
        HandleMovement();
        HandleGravity();
        ApplyMovement();
    }
    
    private void HandleInput()
    {
        horizontalInput = Input.GetAxis("Horizontal");
        verticalInput = Input.GetAxis("Vertical");
        isRunning = Input.GetKey(KeyCode.LeftShift);
        jumpPressed = Input.GetButtonDown("Jump");
    }
    
    private void HandleMouseLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        
        transform.Rotate(Vector3.up * mouseX);
        
        float verticalRotation = invertY ? mouseY : -mouseY;
        xRotation += verticalRotation;
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);
        
        if (playerCam != null)
        {
            playerCam.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        }
    }
    
    private void HandleMovement()
    {
        currentSpeed = isRunning ? runSpeed : walkSpeed;
        
        Vector3 move = transform.right * horizontalInput + transform.forward * verticalInput;
        move.Normalize();
        
        velocity.x = move.x * currentSpeed;
        velocity.z = move.z * currentSpeed;
    }
    
    private void HandleGravity()
    {
        Vector3 spherePosition = transform.position + Vector3.down * 1f;
        isGrounded = Physics.CheckSphere(spherePosition, groundCheckDistance, groundMask);
        
        if (isGrounded && velocity.y < 0)
        {
            velocity.y = -2f;
        }
        
        if (isGrounded && jumpPressed)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        
        velocity.y += gravity * Time.deltaTime;
    }
    
    private void ApplyMovement()
    {
        controller.Move(velocity * Time.deltaTime);
    }
}