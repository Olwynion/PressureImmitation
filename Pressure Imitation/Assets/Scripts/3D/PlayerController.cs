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
    
    [Header("Crosshair Settings")]
    [SerializeField] private Sprite crosshairSprite;
    [SerializeField] private float crosshairSize = 24f;
    [SerializeField] private Color crosshairColor = Color.white;
    
    [Header("Cursor Settings")]
    [SerializeField] private KeyCode toggleCursorKey = KeyCode.BackQuote;
    [SerializeField] private bool startWithCursorLocked = true;
    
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
    
    private Texture2D crosshairTexture;
    private bool isCursorLocked = true;
    
    void Start()
    {
        controller = GetComponent<CharacterController>();
        
        if (playerCam == null)
        {
            playerCam = GameObject.Find("PlayerCam")?.GetComponent<Camera>();
            if (playerCam == null)
                playerCam = GetComponentInChildren<Camera>();
        }
        
        CreateCrosshairTexture();
        
        if (startWithCursorLocked)
            LockCursor();
        else
            UnlockCursor();
    }
    
    void CreateCrosshairTexture()
    {
        if (crosshairSprite != null)
        {
            crosshairTexture = SpriteToTexture(crosshairSprite);
        }
        else
        {
            crosshairTexture = new Texture2D(32, 32);
            Color[] colors = new Color[32 * 32];
            
            for (int i = 0; i < colors.Length; i++)
                colors[i] = Color.clear;
            
            for (int i = -4; i <= 4; i++)
            {
                if (i != 0)
                {
                    colors[16 * 32 + (16 + i)] = Color.white;
                    colors[(16 + i) * 32 + 16] = Color.white;
                }
            }
            
            crosshairTexture.SetPixels(colors);
            crosshairTexture.Apply();
        }
    }
    
    private Texture2D SpriteToTexture(Sprite sprite)
    {
        if (sprite == null) return null;
        
        Texture2D originalTexture = sprite.texture;
        Rect rect = sprite.textureRect;
        Texture2D newTexture = new Texture2D((int)rect.width, (int)rect.height);
        Color[] pixels = originalTexture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
        newTexture.SetPixels(pixels);
        newTexture.Apply();
        
        return newTexture;
    }
    
    void OnGUI()
    {
        // Рисуем прицел только если курсор заблокирован (игровой режим)
        if (!isCursorLocked) return;
        
        InteractionSystem interactionSystem = FindObjectOfType<InteractionSystem>();
        if (interactionSystem != null && interactionSystem.IsActionActive()) return;
        
        if (crosshairTexture == null) return;
        
        float centerX = Screen.width / 2f;
        float centerY = Screen.height / 2f;
        
        Rect crosshairRect = new Rect(
            centerX - crosshairSize / 2,
            centerY - crosshairSize / 2,
            crosshairSize,
            crosshairSize
        );
        
        Color originalColor = GUI.color;
        GUI.color = crosshairColor;
        GUI.DrawTexture(crosshairRect, crosshairTexture);
        GUI.color = originalColor;
    }
    
    void Update()
    {
        // Обработка переключения курсора - в САМОМ НАЧАЛЕ Update
        if (Input.GetKeyDown(toggleCursorKey))
        {
            Debug.Log($"[PlayerController] Нажата клавиша {toggleCursorKey}, текущее состояние isCursorLocked={isCursorLocked}");
            ToggleCursor();
        }
        
        // Проверяем блокировку движения
        InteractionSystem interactionSystem = FindObjectOfType<InteractionSystem>();
        bool isMovementBlocked = interactionSystem != null && interactionSystem.IsMovementBlocked();
        
        if (isMovementBlocked)
        {
            // Движение заблокировано, но курсор всё ещё может быть разблокирован
            return;
        }
        
        // Если курсор разблокирован - движение есть, но камера не вращается
        if (!isCursorLocked)
        {
            HandleInput();
            HandleMovement();
            HandleGravity();
            ApplyMovement();
            return;
        }
        
        // Нормальный режим с заблокированным курсором
        HandleInput();
        HandleMouseLook();
        HandleMovement();
        HandleGravity();
        ApplyMovement();
    }
    
    private void ToggleCursor()
    {
        if (isCursorLocked)
        {
            UnlockCursor();
            Debug.Log("[PlayerController] Курсор разблокирован (режим UI)");
        }
        else
        {
            LockCursor();
            Debug.Log("[PlayerController] Курсор заблокирован (игровой режим)");
        }
    }
    
    private void LockCursor()
    {
        isCursorLocked = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Debug.Log("[PlayerController] LockCursor: lockState=Locked, visible=false");
    }
    
    private void UnlockCursor()
    {
        isCursorLocked = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Debug.Log("[PlayerController] UnlockCursor: lockState=None, visible=true");
    }
    
    public bool IsCursorLocked()
    {
        return isCursorLocked;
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
        if (!isCursorLocked) return;
        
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
            velocity.y = -2f;
        
        if (isGrounded && jumpPressed)
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        
        velocity.y += gravity * Time.deltaTime;
    }
    
    private void ApplyMovement()
    {
        controller.Move(velocity * Time.deltaTime);
    }
}