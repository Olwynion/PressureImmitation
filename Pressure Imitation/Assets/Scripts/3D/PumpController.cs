using UnityEngine;
using System.Collections;
using TMPro;

public class PumpController : MonoBehaviour, IInteractable
{
    [System.Serializable]
    public class LegData
    {
        public Transform leg;
        public Transform[] linkedObjects;
        public float[] linkedMoveFactors;
        public Vector3 pressedLocalPosition;
        public Quaternion pressedLocalRotation;
    }

    [System.Serializable]
    public class SpringData
    {
        public Transform[] objects;
        public Vector3[] pressedLocalPositions;
    }

    [Header("Pump Settings")]
    [SerializeField] private float pumpSpeed = 1f;
    [SerializeField] private KeyCode pumpKey = KeyCode.Space;

    [Header("Interaction Settings")]
    [SerializeField] private KeyCode interactionKey = KeyCode.E;
    [SerializeField] private string interactionPrompt = "использовать помпу";
    [SerializeField] private bool blocksOtherInteraction = false;

    [Header("Required References")]
    [SerializeField] private PressureController pressureController;

    [Header("Grab")]
    [SerializeField] private Transform holdParent;
    [SerializeField] private Vector3 holdLocalPosition = new Vector3(-0.73f, -1.8f, 4.43f);
    [SerializeField] private Vector3 holdEulerAngles = new Vector3(17.29f, 249.46f, 54.29f);
    [SerializeField] private Vector3 holdScale = new Vector3(1f, 1.567f, 1f);
    [SerializeField] private float grabLerpSpeed = 12f;

    [Header("Legs")]
    [SerializeField] private LegData[] legs;

    [Header("Spring")]
    [SerializeField] private SpringData spring;

    [Header("Visual Feedback")]
    [SerializeField] private Renderer pumpRenderer;
    [SerializeField] private Color hoverColor = Color.yellow;
    [SerializeField] private Color activeColor = Color.green;
    [SerializeField] private Color pumpingColor = Color.red;

    [Header("Audio")]
    [SerializeField] private AudioClip pumpSound;
    [SerializeField] private float pumpSoundVolume = 0.7f;

    [Header("Current State")]
    [SerializeField] private bool isInteracting = false;
    [SerializeField] private bool isPumping = false;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI positionText;

    private MaterialPropertyBlock _pumpPropBlock;
    private Color _pumpDefaultColor;
    private bool isHovered = false;
    private bool isSelected = false;
    private InteractionSystem interactionSystem;
    private AudioSource audioSource;
    private Coroutine pumpCoroutine;

    private Vector3 _originalPosition;
    private Quaternion _originalRotation;
    private Vector3 _originalScale;

    private Vector3[] _legOriginalPositions;
    private Quaternion[] _legOriginalRotations;
    private Vector3[][] _linkedOriginalPositions;
    private Quaternion[][] _linkedOriginalRotations;
    private Vector3[] _springOriginalPositions;

    private Vector3 _visualCenterLocal;

    public static bool IsPumpingAnimation { get; private set; }

    public bool IsInteracting => isInteracting;
    public bool IsActive => isInteracting;

    private void Start()
    {
        if (pumpRenderer == null)
            pumpRenderer = GetComponent<MeshRenderer>();

        if (pumpRenderer != null)
        {
            _pumpPropBlock = new MaterialPropertyBlock();
            pumpRenderer.GetPropertyBlock(_pumpPropBlock);
            _pumpDefaultColor = pumpRenderer.sharedMaterial.color;
        }

        interactionSystem = FindObjectOfType<InteractionSystem>();

        if (pressureController == null)
        {
            pressureController = FindObjectOfType<PressureController>();
            Debug.Log($"PressureController найден: {(pressureController != null ? "ДА" : "НЕТ")}");
        }

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        CacheVisualCenter();
        CacheOriginalTransforms();
        CacheSpringPositions();

        if (positionText != null)
            positionText.gameObject.SetActive(false);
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

    private void LateUpdate()
    {
        if (!isInteracting || isPumping)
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

    private void CacheSpringPositions()
    {
        if (spring == null || spring.objects == null || spring.objects.Length == 0) return;

        _springOriginalPositions = new Vector3[spring.objects.Length];

        for (int i = 0; i < spring.objects.Length; i++)
        {
            if (spring.objects[i] != null)
                _springOriginalPositions[i] = spring.objects[i].localPosition;
        }
    }

    private void CacheOriginalTransforms()
    {
        if (legs == null) return;

        _legOriginalPositions = new Vector3[legs.Length];
        _legOriginalRotations = new Quaternion[legs.Length];
        _linkedOriginalPositions = new Vector3[legs.Length][];
        _linkedOriginalRotations = new Quaternion[legs.Length][];

        for (int i = 0; i < legs.Length; i++)
        {
            if (legs[i].leg != null)
            {
                _legOriginalPositions[i] = legs[i].leg.localPosition;
                _legOriginalRotations[i] = legs[i].leg.localRotation;
            }

            if (legs[i].linkedObjects != null)
            {
                _linkedOriginalPositions[i] = new Vector3[legs[i].linkedObjects.Length];
                _linkedOriginalRotations[i] = new Quaternion[legs[i].linkedObjects.Length];

                for (int j = 0; j < legs[i].linkedObjects.Length; j++)
                {
                    if (legs[i].linkedObjects[j] != null)
                    {
                        _linkedOriginalPositions[i][j] = legs[i].linkedObjects[j].localPosition;
                        _linkedOriginalRotations[i][j] = legs[i].linkedObjects[j].localRotation;
                    }
                }
            }
        }
    }

    private void Update()
    {
        if (isInteracting && !isPumping)
            HandlePumpInput();

        UpdateVisuals();
    }

    private void HandlePumpInput()
    {
        if (Input.GetKeyDown(pumpKey))
        {
            Debug.Log($"Нажата клавиша {pumpKey} для качания");
            StartPumping();
        }
    }

    private void StartPumping()
    {
        if (isPumping) return;
        if (legs == null || legs.Length == 0) return;

        if (pumpCoroutine != null)
            StopCoroutine(pumpCoroutine);

        pumpCoroutine = StartCoroutine(PumpAllLegs());
    }

    private IEnumerator PumpAllLegs()
    {
        isPumping = true;
        IsPumpingAnimation = true;
        UpdateVisualFeedback(true);

        float elapsed = 0f;
        while (elapsed < pumpSpeed / 2)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / (pumpSpeed / 2);

            for (int i = 0; i < legs.Length; i++)
                SetLegLerp(i, t);

            SetSpringLerp(t);

            yield return null;
        }

        for (int i = 0; i < legs.Length; i++)
            SetLegTarget(i);

        SetSpringCompressed();

        IncreasePressure();

        if (pumpSound != null)
            audioSource.PlayOneShot(pumpSound, pumpSoundVolume);

        elapsed = 0f;
        while (elapsed < pumpSpeed / 2)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / (pumpSpeed / 2);

            for (int i = 0; i < legs.Length; i++)
                SetLegLerp(i, 1f - t);

            SetSpringLerp(1f - t);

            yield return null;
        }

        for (int i = 0; i < legs.Length; i++)
            RestoreLeg(i);

        RestoreSpring();

        isPumping = false;
        IsPumpingAnimation = false;
        UpdateVisualFeedback(false);
        pumpCoroutine = null;
    }

    private void SetLegLerp(int index, float t)
    {
        if (legs[index].leg == null) return;

        Vector3 targetPos = legs[index].pressedLocalPosition;
        Quaternion targetRot = legs[index].pressedLocalRotation;

        legs[index].leg.localPosition = Vector3.Lerp(_legOriginalPositions[index], targetPos, t);
        legs[index].leg.localRotation = Quaternion.Slerp(_legOriginalRotations[index], targetRot, t);

        if (legs[index].linkedObjects == null) return;

        Vector3 fullDelta = targetPos - _legOriginalPositions[index];
        Quaternion fullRotOffset = targetRot * Quaternion.Inverse(_legOriginalRotations[index]);

        for (int j = 0; j < legs[index].linkedObjects.Length; j++)
        {
            if (legs[index].linkedObjects[j] == null) continue;

            float factor = GetLinkedFactor(index, j);
            Vector3 delta = fullDelta * factor;
            Quaternion rotOffset = Quaternion.Slerp(Quaternion.identity, fullRotOffset, factor);

            legs[index].linkedObjects[j].localPosition = Vector3.Lerp(
                _linkedOriginalPositions[index][j],
                _linkedOriginalPositions[index][j] + delta, t);

            legs[index].linkedObjects[j].localRotation = Quaternion.Slerp(
                _linkedOriginalRotations[index][j],
                rotOffset * _linkedOriginalRotations[index][j], t);
        }
    }

    private void SetLegTarget(int index)
    {
        if (legs[index].leg == null) return;

        legs[index].leg.localPosition = legs[index].pressedLocalPosition;
        legs[index].leg.localRotation = legs[index].pressedLocalRotation;

        if (legs[index].linkedObjects == null) return;

        Vector3 fullDelta = legs[index].pressedLocalPosition - _legOriginalPositions[index];
        Quaternion fullRotOffset = legs[index].pressedLocalRotation * Quaternion.Inverse(_legOriginalRotations[index]);

        for (int j = 0; j < legs[index].linkedObjects.Length; j++)
        {
            if (legs[index].linkedObjects[j] == null) continue;

            float factor = GetLinkedFactor(index, j);
            Vector3 delta = fullDelta * factor;
            Quaternion rotOffset = Quaternion.Slerp(Quaternion.identity, fullRotOffset, factor);

            legs[index].linkedObjects[j].localPosition = _linkedOriginalPositions[index][j] + delta;
            legs[index].linkedObjects[j].localRotation = rotOffset * _linkedOriginalRotations[index][j];
        }
    }

    private float GetLinkedFactor(int legIndex, int objIndex)
    {
        if (legs[legIndex].linkedMoveFactors == null) return 1f;
        if (objIndex >= legs[legIndex].linkedMoveFactors.Length) return 1f;
        return legs[legIndex].linkedMoveFactors[objIndex];
    }

    private void RestoreLeg(int index)
    {
        if (legs[index].leg == null) return;

        legs[index].leg.localPosition = _legOriginalPositions[index];
        legs[index].leg.localRotation = _legOriginalRotations[index];

        if (legs[index].linkedObjects == null) return;

        for (int j = 0; j < legs[index].linkedObjects.Length; j++)
        {
            if (legs[index].linkedObjects[j] == null) continue;
            legs[index].linkedObjects[j].localPosition = _linkedOriginalPositions[index][j];
            legs[index].linkedObjects[j].localRotation = _linkedOriginalRotations[index][j];
        }
    }

    private void SetSpringLerp(float t)
    {
        if (spring == null || spring.pressedLocalPositions == null || _springOriginalPositions == null)
            return;

        for (int i = 0; i < spring.objects.Length && i < spring.pressedLocalPositions.Length; i++)
        {
            if (spring.objects[i] == null) continue;

            spring.objects[i].localPosition = Vector3.Lerp(
                _springOriginalPositions[i], spring.pressedLocalPositions[i], t);
        }
    }

    private void SetSpringCompressed()
    {
        if (spring == null || spring.pressedLocalPositions == null || _springOriginalPositions == null)
            return;

        for (int i = 0; i < spring.objects.Length && i < spring.pressedLocalPositions.Length; i++)
        {
            if (spring.objects[i] == null) continue;

            spring.objects[i].localPosition = spring.pressedLocalPositions[i];
        }
    }

    private void RestoreSpring()
    {
        if (spring == null || _springOriginalPositions == null) return;

        for (int i = 0; i < spring.objects.Length; i++)
        {
            if (spring.objects[i] == null) continue;

            spring.objects[i].localPosition = _springOriginalPositions[i];
        }
    }

    private void IncreasePressure()
    {
        if (pressureController == null)
        {
            Debug.LogError("PressureController не найден!");
            return;
        }

        pressureController.IncreasePressureOnce();
    }

    private void UpdateVisuals()
    {
        if (positionText != null)
            positionText.gameObject.SetActive(isHovered || isInteracting || isSelected);
    }

    private void UpdateVisualFeedback(bool isPumpingNow = false)
    {
        if (pumpRenderer == null || _pumpPropBlock == null) return;

        Color targetColor = _pumpDefaultColor;
        if (isPumpingNow)
            targetColor = pumpingColor;
        else if (isInteracting)
            targetColor = activeColor;
        else if (isSelected)
            targetColor = Color.cyan;
        else if (isHovered)
            targetColor = hoverColor;

        _pumpPropBlock.SetColor("_Color", targetColor);
        pumpRenderer.SetPropertyBlock(_pumpPropBlock);
    }

    public void Interact(Transform interactor)
    {
        Debug.Log($"Pump Interact вызван, isInteracting={isInteracting}");

        if (!isInteracting)
            EnterInteractionMode();
        else
            ExitInteractionMode();
    }

    public void StopInteraction()
    {
        if (isInteracting)
            ExitInteractionMode();
    }

    public KeyCode GetInteractionKey()
    {
        return interactionKey;
    }

    public bool BlocksOtherInteraction()
    {
        return blocksOtherInteraction;
    }

    private void EnterInteractionMode()
    {
        Debug.Log($"Помпа {gameObject.name}: ВЗЯТЬ в руки");
        isInteracting = true;

        _originalPosition = transform.position;
        _originalRotation = transform.rotation;
        _originalScale = transform.localScale;

        if (positionText != null)
            positionText.gameObject.SetActive(true);

        UpdateVisualFeedback(false);
    }

    private void ExitInteractionMode()
    {
        Debug.Log($"Помпа {gameObject.name}: ПОЛОЖИТЬ");
        isInteracting = false;

        if (pumpCoroutine != null)
        {
            StopCoroutine(pumpCoroutine);
            pumpCoroutine = null;
            isPumping = false;

            for (int i = 0; i < legs.Length; i++)
                RestoreLeg(i);

            RestoreSpring();
        }

        transform.position = _originalPosition;
        transform.rotation = _originalRotation;
        transform.localScale = _originalScale;

        if (positionText != null)
            positionText.gameObject.SetActive(isHovered || isSelected);

        UpdateVisualFeedback(false);
    }

    public void OnHoverEnter()
    {
        if (isInteracting) return;
        isHovered = true;
        UpdateVisualFeedback(false);

        if (positionText != null && !isInteracting)
            positionText.gameObject.SetActive(true);
    }

    public void OnHoverExit()
    {
        if (isInteracting) return;
        isHovered = false;
        UpdateVisualFeedback(false);

        if (positionText != null && !isInteracting && !isSelected)
            positionText.gameObject.SetActive(false);
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;
        UpdateVisualFeedback(false);
    }

    public string GetInteractionPrompt()
    {
        return $"{interactionPrompt} ({interactionKey}) - качает давление";
    }
}
