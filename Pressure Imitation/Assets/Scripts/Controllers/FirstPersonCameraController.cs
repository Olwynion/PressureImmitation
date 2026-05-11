using UnityEngine;

public class FirstPersonCameraController : MonoBehaviour
{
    [Header("Движение")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float runMultiplier = 2f;
    [SerializeField] private float jumpForce = 5f;
    [SerializeField] private float gravity = -9.81f;
    
    [Header("Поворот мышью")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maxLookUpAngle = 90f;
    [SerializeField] private float maxLookDownAngle = 90f;
    
    [Header("Настройки роста (рост человека ~1.75м)")]
    [SerializeField] private float eyeHeight = 1.6f;    // Высота глаз от пола
    [SerializeField] private float characterHeight = 1.8f; // Общий рост
    [SerializeField] private float characterRadius = 0.35f;
    
    [Header("Привязки")]
    [SerializeField] private KeyCode runKey = KeyCode.LeftShift;
    [SerializeField] private KeyCode jumpKey = KeyCode.Space;
    
    private CharacterController characterController;
    private Camera playerCamera;
    private float xRotation = 0f;
    private float yRotation = 0f;
    private Vector3 moveDirection;
    private float verticalVelocity;
    private GameObject cameraHolder; // Вспомогательный объект для камеры
    
    void Start()
    {
        characterController = GetComponent<CharacterController>();
        playerCamera = GetComponent<Camera>();
        
        if (characterController == null)
        {
            characterController = gameObject.AddComponent<CharacterController>();
        }
        
        // ВАЖНО: сначала настраиваем CharacterController
        characterController.height = characterHeight;
        characterController.center = new Vector3(0, characterHeight / 2f, 0);
        characterController.radius = characterRadius;
        
        // Обновляем позицию контроллера, чтобы он стоял на земле
        if (characterController.isGrounded == false)
        {
            // Принудительно ставим на землю с помощью Raycast
            RaycastHit hit;
            if (Physics.Raycast(transform.position + Vector3.up * 2f, Vector3.down, out hit, 5f))
            {
                Vector3 newPos = transform.position;
                newPos.y = hit.point.y;
                transform.position = newPos;
            }
        }
        
        // Теперь настраиваем камеру КАК ДОЧЕРНИЙ объект к контроллеру (если нужно)
        // ИЛИ просто устанавливаем позицию камеры над контроллером
        if (playerCamera != null)
        {
            // Сохраняем локальную позицию камеры относительно персонажа
            playerCamera.transform.localPosition = new Vector3(0, eyeHeight, 0);
        }
        
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
    
    void Update()
    {
        HandleMouseLook();
        HandleMovement();
        HandleJumpAndGravity();
        
        // Двигаем контроллер, камера будет двигаться вместе с ним (если дочерняя)
        characterController.Move(moveDirection * Time.deltaTime);
    }
    
    void LateUpdate()
    {
        // Если камера НЕ дочерняя - синхронизируем её позицию с контроллером
        if (playerCamera != null && playerCamera.transform.parent != transform)
        {
            Vector3 targetPos = transform.position;
            targetPos.y = transform.position.y + eyeHeight;
            playerCamera.transform.position = targetPos;
        }
    }
    
    void HandleMouseLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        
        yRotation += mouseX;
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -maxLookDownAngle, maxLookUpAngle);
        
        // Вращаем ВЕСЬ объект с контроллером по горизонтали
        transform.rotation = Quaternion.Euler(0, yRotation, 0);
        
        // Вращаем камеру отдельно по вертикали (если камера дочерняя)
        if (playerCamera != null)
        {
            playerCamera.transform.localRotation = Quaternion.Euler(xRotation, 0, 0);
        }
        else
        {
            // Если камера не дочерняя - вращаем её полностью
            transform.rotation = Quaternion.Euler(xRotation, yRotation, 0);
        }
    }
    
    void HandleMovement()
    {
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        
        Vector3 forward = transform.forward;
        Vector3 right = transform.right;
        
        forward.y = 0f;
        forward.Normalize();
        right.y = 0f;
        right.Normalize();
        
        Vector3 desiredMove = (forward * vertical + right * horizontal).normalized;
        
        float currentSpeed = walkSpeed;
        if (Input.GetKey(runKey))
            currentSpeed *= runMultiplier;
        
        moveDirection.x = desiredMove.x * currentSpeed;
        moveDirection.z = desiredMove.z * currentSpeed;
    }
    
    void HandleJumpAndGravity()
    {
        if (characterController.isGrounded && verticalVelocity < 0)
        {
            verticalVelocity = -2f;
            if (Input.GetKeyDown(jumpKey))
                verticalVelocity = Mathf.Sqrt(jumpForce * -2f * gravity);
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }
        
        moveDirection.y = verticalVelocity;
    }
}