namespace Laboratory
{
    using System;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    public sealed class LabCompletionPanel : MonoBehaviour
    {
        private LabWorkbench _workbench;
        private GameObject _root;
        private TMP_FontAsset _font;
        private TMP_InputField _name, _group, _instructor, _zero;
        private TextMeshProUGUI _status;
        private GameObject _zeroLabel;
        private Button _check, _finish;
        private LabSession _displayedSession;
        private bool _showReasons;
        private bool _showScore;
        private GameObject _scoreView;
        private TextMeshProUGUI _scoreText;
        public bool IsEditing => _root != null && _root.activeSelf && (_name.isFocused || _group.isFocused || _instructor.isFocused || _zero.isFocused);

        public void Initialize(LabWorkbench workbench, Transform sheet, TMP_FontAsset font)
        {
            _workbench = workbench; _font = font;
            _root = new GameObject("Completion and student", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(sheet, false);
            Anchor(_root.GetComponent<RectTransform>(), new Vector2(0.01f, 0.015f), new Vector2(0.99f, 0.915f));
            _root.GetComponent<Image>().color = new Color32(24, 35, 45, 255);
            Text("Title", "Завершение работы и протокол", new Vector2(0.04f, 0.92f), new Vector2(0.65f, 0.98f), 27);
            Button("Обоснование", new Vector2(.67f, .92f), new Vector2(.84f, .98f), () => { _showScore = false; _showReasons = !_showReasons; Refresh(); });
            Button("Баллы", new Vector2(.86f, .92f), new Vector2(.96f, .98f), () => { _showScore = !_showScore; Refresh(); });
            _name = Field("ФИО студента *", 0.84f, "Введите ФИО");
            _group = Field("Группа *", 0.76f, "Введите группу");
            _instructor = Field("Преподаватель", 0.68f, "Необязательно");
            _zero = Field("Стрелка при нуле", 0.60f, "Показание манометра, кгс/см²");
            _zero.characterLimit = 14;
            _zeroLabel = _root.transform.Find("Стрелка при нуле label").gameObject;
            _name.onValueChanged.AddListener(_ => CopyStudent()); _group.onValueChanged.AddListener(_ => CopyStudent());
            _instructor.onValueChanged.AddListener(_ => CopyStudent());
            _check = Button("Проверить ноль", new Vector2(0.04f, 0.49f), new Vector2(0.49f, 0.56f), () => _workbench.CheckFinalZero(_zero.text));
            _finish = Button("Завершить работу", new Vector2(0.51f, 0.49f), new Vector2(0.96f, 0.56f), () => _workbench.FinishWork());
            Button("Печатный протокол", new Vector2(0.04f, 0.40f), new Vector2(0.49f, 0.47f), () => _workbench.SavePrintableProtocol());
            Button("Вернуться к стенду", new Vector2(0.51f, 0.40f), new Vector2(0.96f, 0.47f), () => { _root.SetActive(false); _workbench.SetJournalOpen(false); });
            Button("Вывод: ГОДЕН", new Vector2(.04f, .32f), new Vector2(.49f, .38f), () => _workbench.Session.SetStudentConclusion("ГОДЕН"));
            Button("Вывод: НЕ ГОДЕН", new Vector2(.51f, .32f), new Vector2(.96f, .38f), () => _workbench.Session.SetStudentConclusion("НЕ ГОДЕН"));
            _status = Text("Completion status", "", new Vector2(0.04f, 0.035f), new Vector2(0.96f, 0.30f), 21);
            _status.enableAutoSizing = true; _status.fontSizeMin = 15; _status.fontSizeMax = 21;
            _scoreView = new GameObject("Score criteria", typeof(RectTransform), typeof(Image));
            _scoreView.transform.SetParent(_root.transform, false);
            Anchor(_scoreView.GetComponent<RectTransform>(), new Vector2(.02f, .02f), new Vector2(.98f, .90f));
            _scoreView.GetComponent<Image>().color = new Color32(24, 35, 45, 255);
            _scoreText = TextChild(_scoreView.transform, "Score breakdown", "", new Vector2(.025f, .025f), new Vector2(.975f, .975f), 24);
            _scoreView.SetActive(false);
            _root.SetActive(false);
        }

        public void CopyStudent()
        {
            if (_workbench.Session != null) _workbench.Session.SetStudentInfo(_name.text, _group.text, _instructor.text);
        }

        public void SyncStudentFromSession()
        {
            _name.SetTextWithoutNotify(_workbench.Session.StudentName);
            _group.SetTextWithoutNotify(_workbench.Session.StudentGroup);
            _instructor.SetTextWithoutNotify(_workbench.Session.Instructor);
        }

        public void Open()
        {
            _workbench.SetJournalOpen(true); _root.SetActive(true); _root.transform.SetAsLastSibling();
            CopyStudent(); Refresh();
        }

        public void ResetForSession()
        {
            _zero.SetTextWithoutNotify(""); _displayedSession = null; _showReasons = _showScore = false; _scoreView.SetActive(false); _root.SetActive(false);
        }

        public void RefreshLayout(bool portrait)
        {
            Anchor(_root.GetComponent<RectTransform>(), new Vector2(0.01f, 0.015f), new Vector2(0.99f, portrait ? 0.95f : 0.915f));
        }

        public void Refresh()
        {
            if (_root == null || !_root.activeSelf || _workbench.Session == null) return;
            var s = _workbench.Session;
            if (_displayedSession != s) { _zero.SetTextWithoutNotify(""); _displayedSession = s; }
            _name.interactable = _group.interactable = _instructor.interactable = !s.ShutdownCompleted;
            _zero.gameObject.SetActive(s.Definition.Mechanical); _zeroLabel.SetActive(s.Definition.Mechanical);
            _zero.interactable = !s.ShutdownCompleted;
            _check.interactable = s.CanFinish && !s.ShutdownCompleted;
            _finish.interactable = s.CanFinish && !s.ShutdownCompleted;
            string Mark(bool complete) => complete ? "[+]" : "[ ]";
            _status.text = "ЛР " + s.Definition.Number + " · результат прибора: " + (s.Mode == LabMode.Assessment && !s.FinalConclusionReady ? "предварительное заключение; вывод студента — " + s.StudentConclusion : s.Verdict) + "\n" +
                Mark(s.Complete) + " Измерения завершены" + (s.Phase == LabPhase.Cancelled ? " (цикл прерван)" : "") + "\n" +
                Mark(_workbench.CanDisconnectPressureLine) + " Давление и разрежение сброшены в коллекторе и приборе\n" +
                Mark(s.ZeroChecked) + " Ноль проверен" + (s.ZeroChecked ? ": " + s.ZeroReading.ToString("0.###") + " " + s.Definition.Unit + (s.ZeroWithinTolerance ? " — в допуске" : " — вне допуска, записано") : "") + "\n" +
                Mark(!s.PneumaticConnected && !s.ReferenceConnected && !s.SignalConnected && !s.ValveOpen && !_workbench.IsIksuPowered) + " Вентиль закрыт, шланг и кабели сняты, ИКСУ выключен\n" +
                Mark(s.ShutdownCompleted) + " Завершение подтверждено\n\n" + s.Message + "\n" + _workbench.CompletionNotice + "\nЗаключение: " + s.StudentConclusion + " · Учебные баллы: " + LabStudentAssessment.Score(s) + "/100";
            if (s.Mode == LabMode.Learning && !s.ShutdownCompleted)
                _status.text += "\nДалее: " + _workbench.LearningNextAction;
            if (_showReasons)
                _status.text = (s.FinalConclusionReady ? "Итоговое заключение: " + s.Verdict : "Предварительное заключение; проверки ещё не завершены") + "\n\n" + s.VerdictExplanation;
            _scoreView.SetActive(_showScore);
            if (_showScore) _scoreText.text = LabStudentAssessment.Summary(s);
        }

        private TMP_InputField Field(string label, float bottom, string placeholder)
        {
            Text(label + " label", label, new Vector2(0.04f, bottom), new Vector2(0.29f, bottom + 0.055f), 21);
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            go.transform.SetParent(_root.transform, false); Anchor(go.GetComponent<RectTransform>(), new Vector2(0.30f, bottom), new Vector2(0.96f, bottom + 0.055f));
            go.GetComponent<Image>().color = new Color32(46, 63, 77, 255);
            go.AddComponent<RectMask2D>();
            var text = TextChild(go.transform, label + " text", "", new Vector2(0.025f, 0), new Vector2(0.975f, 1), 21);
            var hint = TextChild(go.transform, label + " placeholder", placeholder, new Vector2(0.025f, 0), new Vector2(0.975f, 1), 19);
            hint.color = new Color32(170, 187, 200, 255);
            var input = go.GetComponent<TMP_InputField>(); input.textViewport = go.GetComponent<RectTransform>();
            input.textComponent = text; input.placeholder = hint; input.characterLimit = 120;
            return input;
        }

        private Button Button(string label, Vector2 min, Vector2 max, Action action)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_root.transform, false); Anchor(go.GetComponent<RectTransform>(), min, max);
            go.GetComponent<Image>().color = new Color32(52, 103, 134, 255);
            var text = TextChild(go.transform, "Label", label, Vector2.zero, Vector2.one, 22); text.alignment = TextAlignmentOptions.Center;
            var button = go.GetComponent<Button>(); button.targetGraphic = go.GetComponent<Image>();
            button.onClick.AddListener(() => { action(); Refresh(); }); return button;
        }

        private TextMeshProUGUI Text(string name, string value, Vector2 min, Vector2 max, int size)
        {
            return TextChild(_root.transform, name, value, min, max, size);
        }

        private TextMeshProUGUI TextChild(Transform parent, string name, string value, Vector2 min, Vector2 max, int size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
            Anchor(go.GetComponent<RectTransform>(), min, max);
            var text = go.GetComponent<TextMeshProUGUI>(); text.font = _font; text.text = value; text.fontSize = size;
            text.color = new Color32(231, 237, 241, 255); text.raycastTarget = false;
            text.enableAutoSizing = true; text.fontSizeMin = 14; text.fontSizeMax = size;
            text.richText = false;
            return text;
        }

        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
