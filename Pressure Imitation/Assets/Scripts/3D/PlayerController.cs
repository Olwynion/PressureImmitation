using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float runSpeed = 8f;
    [SerializeField] private float gravity = -9.81f;
    [SerializeField] private float jumpHeight = 2f;
    
    [Header("Mouse Look Settings")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maxLookAngle = 80f;
    [SerializeField] private bool invertY = false;
    
    [Header("Camera")]
    [SerializeField] private Transform playerCamera; // Ссылка на камеру
    [SerializeField] private Vector3 cameraOffset = new Vector3(0, 0.8f, 0); // Смещение камеры
    
    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundDistance = 0.2f;
    [SerializeField] private LayerMask groundMask;
    
    // Components
    private Rigidbody rb;
    private bool isGrounded;
    
    // Mouse look
    private float xRotation = 0f;
    private float yRotation = 0f;
    
    // Input
    private float xInput;
    private float zInput;
    private bool isRunning;
    private bool jumpPressed;
    
    void Start()
    {
        // Get or add Rigidbody
        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        
        // Configure Rigidbody
        rb.freezeRotation = true;
        rb.mass = 1f;
        rb.drag = 1f;
        
        // Lock cursor
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        
        // Если камера не назначена, ищем основную камеру
        if (playerCamera == null)
        {
            playerCamera = Camera.main.transform;
        }
        
        // Убеждаемся, что камера является дочерним объектом игрока
        if (playerCamera.parent != transform)
        {
            playerCamera.SetParent(transform);
            playerCamera.localPosition = cameraOffset;
        }
    }
    
    void Update()
    {
        HandleInput();
        HandleMouseLook();
        HandleGroundCheck();
    }
    
    void FixedUpdate()
    {
        HandleMovement();
        HandleGravityAndJump();
        ApplyFriction();
    }
    
    private void HandleInput()
    {
        xInput = Input.GetAxis("Horizontal");
        zInput = Input.GetAxis("Vertical");
        isRunning = Input.GetKey(KeyCode.LeftShift);
        jumpPressed = Input.GetButtonDown("Jump");
        
        // Toggle cursor lock
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
    
    private void HandleMouseLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        
        // Горизонтальное вращение (поворот персонажа влево-вправо)
        yRotation += mouseX;
        transform.rotation = Quaternion.Euler(0f, yRotation, 0f);
        
        // Вертикальное вращение (поворот камеры вверх-вниз)
        if (invertY)
            xRotation += mouseY;
        else
            xRotation -= mouseY;
        
        // Ограничиваем угол обзора
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);
        
        // Применяем поворот только для камеры
        if (playerCamera != null)
        {
            playerCamera.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
            // Убеждаемся, что камера находится в правильной позиции
            playerCamera.localPosition = cameraOffset;
        }
    }
    
    private void HandleMovement()
    {
        // Получаем направление движения относительно поворота персонажа
        Vector3 move = transform.right * xInput + transform.forward * zInput;
        
        if (move.magnitude > 1f)
            move.Normalize();
        
        float currentSpeed = isRunning ? runSpeed : walkSpeed;
        Vector3 targetVelocity = move * currentSpeed;
        
        // Сохраняем вертикальную скорость
        targetVelocity.y = rb.velocity.y;
        
        // Применяем скорость
        rb.velocity = targetVelocity;
    }
    
    private void HandleGroundCheck()
    {
        if (groundCheck != null)
        {
            isGrounded = Physics.CheckSphere(groundCheck.position, groundDistance, groundMask);
        }
        
        // Визуализация для отладки
        if (groundCheck != null)
        {
            Debug.DrawRay(groundCheck.position, Vector3.down * groundDistance, isGrounded ? Color.green : Color.red);
        }
    }
    
    private void HandleGravityAndJump()
    {
        if (!isGrounded)
        {
            rb.velocity += Vector3.up * gravity * Time.fixedDeltaTime;
        }
        else
        {
            if (rb.velocity.y < 0)
            {
                rb.velocity = new Vector3(rb.velocity.x, 0, rb.velocity.z);
            }
            
            if (jumpPressed)
            {
                rb.velocity = new Vector3(rb.velocity.x, Mathf.Sqrt(jumpHeight * -2f * gravity), rb.velocity.z);
                isGrounded = false;
            }
        }
    }
    
    private void ApplyFriction()
    {
        // Добавляем трение когда не двигаемся
        if (xInput == 0 && zInput == 0 && isGrounded)
        {
            Vector3 horizontalVelocity = rb.velocity;
            horizontalVelocity.y = 0;
            rb.velocity = Vector3.Lerp(horizontalVelocity, Vector3.zero, Time.fixedDeltaTime * 5f);
        }
    }
    
    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(groundCheck.position, groundDistance);
        }
        
        // Визуализируем позицию камеры
        if (playerCamera != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(playerCamera.position, 0.1f);
        }
    }
}