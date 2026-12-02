namespace Laboratory
{
    using System.Collections.Generic;
    using System.Globalization;
    using IKCSU260.MainController;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    public sealed partial class LabWorkbench
    {
        private GameObject _manometerCard;
        private TextMeshProUGUI _manometerValue, _manometerCaption;
        private TMP_InputField _quickReading;
        private Button _quickRecord;
        private TextMeshProUGUI _manometerTitle;
        private Camera _readingCamera;
        private bool _readingEditing;
        public static int LastReadingExitFrame { get; private set; } = -1;
        private CursorLockMode _readingCursorLock;
        private bool _readingCursorVisible;
        private readonly List<Behaviour> _readingSuspended = new List<Behaviour>();
        private bool ReadingEntryActive => _readingEditing || (_quickReading != null && _quickReading.isFocused);
        private bool CanEnterManometer => Session.Definition.Mechanical && !Session.ShutdownCompleted &&
            (Session.Phase == LabPhase.Forward || Session.Phase == LabPhase.Backward || Session.CanFinish && !Session.ZeroChecked);

        private void BuildManometerUi(Transform parent)
        {
            _manometerCard = new GameObject("Manometer quick reading", typeof(RectTransform), typeof(Image));
            _manometerCard.transform.SetParent(parent, false);
            _manometerCard.GetComponent<Image>().color = new Color32(20, 29, 38, 242);
            _manometerCard.GetComponent<Image>().raycastTarget = false;
            _readingCamera = Camera.main;
            _manometerTitle = Text(_manometerCard.transform, "Title", 20, new Vector2(.04f, .78f), new Vector2(.96f, .98f));
            _manometerValue = Text(_manometerCard.transform, "Needle reading", 30, new Vector2(.04f, .53f), new Vector2(.96f, .80f));
            var go = new GameObject("Quick manometer entry", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            go.transform.SetParent(_manometerCard.transform, false);
            Anchor(go.GetComponent<RectTransform>(), new Vector2(.04f, .27f), new Vector2(.64f, .51f));
            go.GetComponent<Image>().color = new Color32(46, 63, 77, 255);
            var value = Text(go.transform, "Typed reading", 24, new Vector2(.04f, 0), new Vector2(.96f, 1));
            var placeholder = Text(go.transform, "Placeholder", 18, new Vector2(.04f, 0), new Vector2(.96f, 1));
            placeholder.text = "Введите отсчёт [F4]"; placeholder.color = new Color32(170, 187, 200, 255);
            _quickReading = go.GetComponent<TMP_InputField>(); _quickReading.textViewport = go.GetComponent<RectTransform>();
            _quickReading.textComponent = value; _quickReading.placeholder = placeholder; _quickReading.characterLimit = 12;
            _quickReading.onValueChanged.AddListener(SetManualReadingText);
            _quickReading.onSelect.AddListener(_ => BeginManometerEntry());
            _quickReading.onEndEdit.AddListener(_ => EndManometerEntry());
            _quickReading.onSubmit.AddListener(_ => SubmitManometerReading());
            _quickRecord = ButtonAt(_manometerCard.transform, "REC", new Vector2(.68f, .27f), new Vector2(.96f, .51f), SubmitManometerReading);
            _manometerValue.enableAutoSizing = true; _manometerValue.fontSizeMin = 23; _manometerValue.fontSizeMax = 30;
            _manometerCaption = Text(_manometerCard.transform, "Entry instruction", 18, new Vector2(.04f, .02f), new Vector2(.96f, .25f));
            _manometerCaption.enableAutoSizing = true; _manometerCaption.fontSizeMin = 14; _manometerCaption.fontSizeMax = 18;
            _manometerCard.SetActive(false);
        }

        private void SetManualReadingText(string value)
        {
            HasManualReading = float.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float result) && LabDefinition.Finite(result);
            ManualReading = result;
            if (_manual != null && _manual.text != value) _manual.SetTextWithoutNotify(value);
            if (_quickReading != null && _quickReading.text != value) _quickReading.SetTextWithoutNotify(value);
        }

        private void RefreshManometerUi()
        {
            if (_manometerCard == null) return;
            bool looking = _gauge != null && ThreeD.ManometerGaze.IsLookingAtDial(_readingCamera, _gauge.transform);
            bool visible = Session.Definition.Mechanical && !IsJournalOpen && Time.timeScale > 0 && (looking || CanEnterManometer);
            _manometerCard.SetActive(visible);
            if (!visible) { EndManometerEntry(); return; }
            float reading = _gauge == null ? 0 : Mathf.Round(_gauge.DisplayedPressure * 100f) / 100f;
            _manometerValue.text = _gauge == null ? "Нет связи с манометром" : reading.ToString("0.00", CultureInfo.InvariantCulture) + " кгс/см²";
            _manometerValue.gameObject.SetActive(looking);
            _manometerTitle.text = looking ? "МАНОМЕТР · отсчёт стрелки" : "ВВОД ОТСЧЁТА МАНОМЕТРА";
            _quickReading.gameObject.SetActive(CanEnterManometer); _quickRecord.gameObject.SetActive(CanEnterManometer);
            _quickRecord.GetComponentInChildren<TextMeshProUGUI>().text = Session.CanFinish && !Session.ZeroChecked ? "Ноль" : "REC";
            _manometerCaption.text = CanEnterManometer ?
                (Session.CanFinish ? "Введите отсчёт нуля · Enter — проверить" : "F4 — ввод · Enter/REC — запись") + "\nEsc — выйти из ввода" :
                "Отсчёт стрелки · эталон на ИКСУ";
            if (!looking && CanEnterManometer)
                _manometerCaption.text = "F4 — ввод · Enter/REC — запись\nДля подсказки посмотрите на манометр";
            Anchor(_quickReading.GetComponent<RectTransform>(), new Vector2(.04f, looking ? .27f : .38f), new Vector2(.64f, looking ? .51f : .72f));
            Anchor((RectTransform)_quickRecord.transform, new Vector2(.68f, looking ? .27f : .38f), new Vector2(.96f, looking ? .51f : .72f));
            Anchor(_manometerCaption.rectTransform, new Vector2(.04f, .02f), new Vector2(.96f, looking ? .25f : .36f));
            var size = ((RectTransform)_canvas.transform).rect.size;
            var rect = (RectTransform)_manometerCard.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            var guide = (RectTransform)_learningCard.transform;
            float top = _learningCard.activeSelf ? -guide.anchoredPosition.y + guide.sizeDelta.y + 15 : ((RectTransform)_statusPanel.transform).sizeDelta.y + 40;
            rect.anchoredPosition = new Vector2(-size.x * .015f, -top);
            rect.sizeDelta = new Vector2(Mathf.Min(420, size.x * (size.y > size.x ? .39f : .27f)), looking && CanEnterManometer ? 240 : 180);
        }

        private void TickManometerUi()
        {
            if (Time.timeScale <= 0) return;
            if (_readingEditing && Input.GetKeyDown(KeyCode.Escape))
            { _quickReading.DeactivateInputField(); EndManometerEntry(); return; }
            if (!IsJournalOpen && CanEnterManometer && Input.GetKeyDown(KeyCode.F4)) FocusManometerReading();
        }

        public void FocusManometerReading()
        {
            if (!CanEnterManometer || IsJournalOpen) return;
            RefreshManometerUi(); BeginManometerEntry();
            _quickReading.Select(); _quickReading.ActivateInputField();
        }

        private void BeginManometerEntry()
        {
            if (_readingEditing || IsJournalOpen || !CanEnterManometer) return;
            _readingEditing = true; _readingCursorLock = Cursor.lockState; _readingCursorVisible = Cursor.visible;
            foreach (var behaviour in FindObjectsOfType<MonoBehaviour>())
            {
                if (!behaviour.enabled) continue;
                if (behaviour is PlayerController || behaviour is FirstPersonCameraController || behaviour is InteractionSystem ||
                    behaviour is PauseMenu || behaviour is PumpController || behaviour is ValveController || behaviour is ThreeD.PumpReliefControl)
                { _readingSuspended.Add(behaviour); behaviour.enabled = false; }
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        private void EndManometerEntry()
        {
            if (!_readingEditing) return;
            if (Input.GetKeyDown(KeyCode.Escape)) LastReadingExitFrame = Time.frameCount;
            _readingEditing = false;
            foreach (var behaviour in _readingSuspended) if (behaviour != null) behaviour.enabled = true;
            _readingSuspended.Clear(); Cursor.lockState = _readingCursorLock; Cursor.visible = _readingCursorVisible;
        }

        public void SubmitManometerReading()
        {
            SetManualReadingText(_quickReading.text);
            if (!HasManualReading) { _notice = "Введите числовое показание манометра"; RefreshUi(); return; }
            if (Session.CanFinish && !Session.ZeroChecked)
            {
                if (CheckFinalZero(_quickReading.text)) { EndManometerEntry(); RefreshUi(); }
                return;
            }
            if (!IsIksuPowered || _main.GetCurrentState() != MainController.AppState.CalibrationProcess)
            { _notice = "Для записи вернитесь на ИКСУ в «Поверка ПД»"; RefreshUi(); return; }
            _main.RecordLaboratoryPoint();
        }

        private void ClearQuickReading()
        {
            if (_quickReading != null) { _quickReading.SetTextWithoutNotify(""); _quickReading.DeactivateInputField(); }
            EndManometerEntry();
        }
    }
}
