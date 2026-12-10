using UnityEngine;
using UnityEngine.EventSystems;

public class IKSU_260 : MonoBehaviour, IInteractable
{
    [Header("IKSU-260 Settings")]
    [SerializeField] private GameObject iksuUI;
    [SerializeField] private GameObject iksuMesh;
    [SerializeField] private string interactionPrompt = "взять ИКСУ-260";

    [Header("Outline")]
    [SerializeField] private Outline outline;

    [Header("Interaction Behavior")]
    [SerializeField] private bool blocksOtherInteraction = false;

    [Header("Grab Settings")]
    [SerializeField] private Transform holdParent;
    [SerializeField] private Vector3 holdLocalPosition = new Vector3(-2.47f, -2.59f, 3.55f);
    [SerializeField] private Vector3 holdEulerAngles = new Vector3(0f, 0f, 270f);
    [SerializeField] private Vector3 holdScale = new Vector3(0.1333f, 0.0507f, 0.1333f);
    [SerializeField] private float grabLerpSpeed = 12f;

    private bool isActive = false;
    private InteractionSystem interactionSystem;
    private PlayerController playerController;

    private Vector3 _originalPosition;
    private Quaternion _originalRotation;
    private Vector3 _originalScale;
    private Vector3 _visualCenterLocal;
    private Collider[] _allColliders;
    private bool[] _colliderStates;
    private Bounds _visualBounds;
    private Camera _holdCamera;
    // Смещение центра в долях полуширины и полувысоты кадра.
    [SerializeField] private Vector2 holdViewportOffset = new Vector2(-0.32f, 0f);
    [SerializeField, Range(0.75f, 0.95f)] private float holdViewportFill = 0.94f;

    public bool IsActive => isActive;

    void Start()
    {
        interactionSystem = FindObjectOfType<InteractionSystem>();
        playerController = FindObjectOfType<PlayerController>();

        if (outline == null)
            outline = GetComponent<Outline>();

        if (outline == null)
            outline = gameObject.AddComponent<Outline>();

        if (iksuUI != null)
            iksuUI.SetActive(false);

        Collider col = GetComponent<Collider>();
        if (col == null)
        {
            Debug.LogWarning($"На объекте {gameObject.name} НЕТ КОЛЛАЙДЕРА!");
        }

        _allColliders = GetComponentsInChildren<Collider>(true);
        CacheVisualCenter();
    }

    private void CacheVisualCenter()
    {
        _holdCamera = holdParent != null ? holdParent.GetComponent<Camera>() : null;
        bool found = false;
        foreach (var filter in GetComponentsInChildren<MeshFilter>())
        {
            var renderer = filter.GetComponent<Renderer>();
            if (filter.sharedMesh == null || renderer == null || !renderer.enabled) continue;
            var bounds = filter.sharedMesh.bounds;
            var matrix = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                var p = bounds.center + Vector3.Scale(bounds.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                p = matrix.MultiplyPoint3x4(p);
                if (!found) { _visualBounds = new Bounds(p, Vector3.zero); found = true; }
                else _visualBounds.Encapsulate(p);
            }
        }
        _visualCenterLocal = found ? _visualBounds.center : Vector3.zero;
    }

    // Расстояние обеспечивает поля вокруг всего корпуса, включая нижний ряд кнопок.
    public static float RequiredHoldDistance(Bounds bounds, Vector3 scale, Quaternion orientation, float verticalFov, float aspect, float fill = 0.84f, Vector2 viewportOffset = default)
    {
        float tangent = Mathf.Tan(Mathf.Clamp(verticalFov, 1f, 179f) * Mathf.Deg2Rad * 0.5f);
        float horizontal = tangent * Mathf.Max(0.1f, aspect);
        float usable = Mathf.Clamp(fill, 0.1f, 0.95f);
        float x = Mathf.Clamp(viewportOffset.x, -usable + 0.05f, usable - 0.05f);
        float y = Mathf.Clamp(viewportOffset.y, -usable + 0.05f, usable - 0.05f);
        float distance = 0.2f;
        for (int corner = 0; corner < 8; corner++)
        {
            var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
            var point = orientation * Vector3.Scale(Vector3.Scale(bounds.extents, sign), scale);
            distance = Mathf.Max(distance, (point.x / horizontal - usable * point.z) / (usable - x));
            distance = Mathf.Max(distance, (-point.x / horizontal - usable * point.z) / (usable + x));
            distance = Mathf.Max(distance, (point.y / tangent - usable * point.z) / (usable - y));
            distance = Mathf.Max(distance, (-point.y / tangent - usable * point.z) / (usable + y));
            distance = Mathf.Max(distance, 0.2f - point.z);
        }
        return distance;
    }
    void LateUpdate()
    {
        if (!isActive)
            return;

        FollowTarget();
    }

    private void FollowTarget()
    {
        if (holdParent == null)
            return;

        Quaternion targetRot = holdParent.rotation * Quaternion.Euler(holdEulerAngles);
        float distance = Mathf.Max(0.75f, holdLocalPosition.z);
        if (_holdCamera != null)
            distance = Mathf.Max(distance, RequiredHoldDistance(_visualBounds, holdScale, Quaternion.Inverse(_holdCamera.transform.rotation) * targetRot, _holdCamera.fieldOfView, _holdCamera.aspect, holdViewportFill, holdViewportOffset));
        Vector3 targetPos = holdParent.position + holdParent.forward * distance;
        if (_holdCamera != null)
        {
            float halfHeight = distance * Mathf.Tan(_holdCamera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            targetPos += _holdCamera.transform.right * (holdViewportOffset.x * halfHeight * _holdCamera.aspect)
                + _holdCamera.transform.up * (holdViewportOffset.y * halfHeight);
        }

        Vector3 adjustedPos = targetPos - targetRot * Vector3.Scale(holdScale, _visualCenterLocal);

        transform.position = Vector3.Lerp(transform.position, adjustedPos, Time.deltaTime * grabLerpSpeed);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * grabLerpSpeed);
        transform.localScale = Vector3.Lerp(transform.localScale, holdScale, Time.deltaTime * grabLerpSpeed);
    }

    public void Interact(Transform interactor)
    {
        if (!isActive)
        {
            ActivateIKSU();
        }
    }

    public void StopInteraction()
    {
        if (isActive)
            DeactivateIKSU();
    }

    public KeyCode GetInteractionKey()
    {
        return SettingsManager.iksuKey;
    }

    public bool BlocksOtherInteraction()
    {
        return blocksOtherInteraction;
    }

    private void ActivateIKSU()
    {
        isActive = true;
        if (outline != null) outline.enabled = false;

        _originalPosition = transform.position;
        _originalRotation = transform.rotation;
        _originalScale = transform.localScale;

        if (iksuUI != null)
            iksuUI.SetActive(true);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        // Разъёмы добавляются при загрузке; сохраняем только актуальные коллайдеры и их состояния.
        _allColliders = GetComponentsInChildren<Collider>(true);
        _colliderStates = new bool[_allColliders.Length];
        for (int i = 0; i < _allColliders.Length; i++)
        {
            var collider = _allColliders[i];
            if (collider == null) continue;
            _colliderStates[i] = collider.enabled;
            if (!collider.TryGetComponent<Laboratory.LabConnectionPort>(out _)) collider.enabled = false;
        }

        if (interactionSystem != null)
            interactionSystem.StartCurrentAction(this);

        if (playerController != null)
        {
            playerController.ForceCursorLock(false);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void DeactivateIKSU()
    {
        isActive = false;

        if (iksuUI != null)
            iksuUI.SetActive(false);

        for (int i = 0; i < _allColliders.Length; i++)
        {
            if (_allColliders[i] != null) _allColliders[i].enabled = _colliderStates[i];
        }

        transform.position = _originalPosition;
        transform.rotation = _originalRotation;
        transform.localScale = _originalScale;

        if (playerController != null)
        {
            playerController.ForceCursorLock(true);
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (interactionSystem != null)
        {
            interactionSystem.EndAction(this);
        }
    }

    public void OnHoverEnter()
    {
        if (isActive) return;

        if (outline != null)
        {
            outline.enabled = true;
            outline.OutlineColor = Color.green;
            outline.OutlineWidth = 5f;
        }
    }

    public void OnHoverExit()
    {
        if (outline != null)
            outline.enabled = false;
    }

    public string GetInteractionPrompt()
    {
        if (isActive)
            return $"убрать ИКСУ-260 ({SettingsManager.iksuKey})";
        return $"{interactionPrompt} ({SettingsManager.iksuKey})";
    }
}



