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
        MeshRenderer[] allRenderers = GetComponentsInChildren<MeshRenderer>();
        if (allRenderers.Length == 0)
        {
            _visualCenterLocal = Vector3.zero;
            return;
        }

        Bounds combinedBounds = allRenderers[0].bounds;
        for (int i = 1; i < allRenderers.Length; i++)
            combinedBounds.Encapsulate(allRenderers[i].bounds);

        _visualCenterLocal = transform.InverseTransformPoint(combinedBounds.center);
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

        Vector3 targetPos = holdParent.position + holdParent.rotation * holdLocalPosition;
        Quaternion targetRot = holdParent.rotation * Quaternion.Euler(holdEulerAngles);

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

        _originalPosition = transform.position;
        _originalRotation = transform.rotation;
        _originalScale = transform.localScale;

        if (iksuUI != null)
            iksuUI.SetActive(true);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        foreach (Collider c in _allColliders)
            c.enabled = false;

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

        foreach (Collider c in _allColliders)
            c.enabled = true;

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
