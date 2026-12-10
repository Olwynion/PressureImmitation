namespace Laboratory
{
    using System;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    public sealed partial class LabWorkbench
    {
        private GameObject _statusPanel, _decision, _toastBox;
        private bool _statusExpanded;
        private Button _completionAction;
        private TextMeshProUGUI _toast;
        private string _lastNotice;
        private float _noticeUntil;

        private void BuildStatusPanel(Transform parent)
        {
            _statusExpanded = PlayerPrefs.GetInt("Laboratory.StatusExpanded", 0) != 0;
            _statusPanel = new GameObject("Compact laboratory status", typeof(RectTransform), typeof(Image));
            _statusPanel.transform.SetParent(parent, false);
            _statusPanel.GetComponent<Image>().color = new Color32(20, 29, 38, 235);
            _statusPanel.GetComponent<Image>().raycastTarget = false;
            _toastBox = new GameObject("Action feedback background", typeof(RectTransform), typeof(Image));
            _toastBox.transform.SetParent(parent, false);
            Anchor(_toastBox.GetComponent<RectTransform>(), new Vector2(.3f, .015f), new Vector2(.97f, .10f));
            _toastBox.GetComponent<Image>().color = new Color32(20, 29, 38, 238); _toastBox.GetComponent<Image>().raycastTarget = false;
            _toast = Text(_toastBox.transform, "Action feedback", 21, new Vector2(.025f, .1f), new Vector2(.975f, .9f));
            _toast.alignment = TextAlignmentOptions.Center; _toast.color = new Color32(255, 222, 157, 255); _toast.raycastTarget = false;
            _hud.transform.SetParent(_statusPanel.transform, false);
            Anchor(_hud.rectTransform, new Vector2(.04f, .12f), new Vector2(.86f, .88f));
            ButtonAt(_statusPanel.transform, "↕", new Vector2(.87f, .1f), new Vector2(.99f, .9f), ToggleStatus);
        }

        private void ToggleStatus()
        {
            _statusExpanded = !_statusExpanded;
            PlayerPrefs.SetInt("Laboratory.StatusExpanded", _statusExpanded ? 1 : 0);
            RefreshStatusPanel();
        }

        private void RefreshStatusPanel()
        {
            if (_statusPanel == null) return;
            _statusPanel.SetActive(Time.timeScale > 0 && !IsJournalOpen);
            if (_lastNotice != _notice)
            {
                _lastNotice = _notice; _noticeUntil = Time.unscaledTime + 7;
                if (!string.IsNullOrWhiteSpace(_notice)) Session.LogAction(_notice);
            }
            _toast.text = _notice;
            _toast.enabled = (Ports == null || Ports.Pending == null) && !IsJournalOpen && !IsInspectingInstrument && Time.timeScale > 0 && Time.unscaledTime < _noticeUntil && !string.IsNullOrWhiteSpace(_notice);
            _toastBox.SetActive(_toast.enabled);
            var size = ((RectTransform)_canvas.transform).rect.size;
            var rect = (RectTransform)_statusPanel.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-20, -20);
            float width = Mathf.Min(size.x * .44f, _statusExpanded ? 540 : 385);
            _hud.text = "ЛР " + Session.Definition.Number + " · " + PhaseText() +
                (_statusExpanded ? "\n" + Session.Definition.Title + "\n" + LabGuidance.ModeTitle(Session.Mode) + " · [J] журнал · [F8] свернуть" : "\n[F8] подробнее · [J] журнал");
            rect.sizeDelta = new Vector2(width, Mathf.Max(70, _hud.GetPreferredValues(_hud.text, width * .82f, 500).y + 24));
        }

        private void BuildCompletionAction()
        {
            _completionAction = ButtonAt(_learningCard.transform, "Действие [F6]", new Vector2(.04f, .02f), new Vector2(.96f, .18f), RunCompletionAction);
            Anchor(_learningText.rectTransform, new Vector2(.04f, .21f), new Vector2(.96f, .96f));
        }

        private bool ReadyForZero => Session.CanFinish && !Session.ZeroChecked && CanDisconnectPressureLine &&
            Session.ConnectionsReady && IsIksuPowered;

        private void RefreshCompletionAction()
        {
            _completionAction.gameObject.SetActive(Session.CanFinish);
            _completionAction.GetComponentInChildren<TextMeshProUGUI>().text =
                ReadyForZero ? "Проверить ноль [F6]" : "Завершение и протокол [F6]";
            Anchor(_learningText.rectTransform, new Vector2(.04f, Session.CanFinish ? .21f : .04f), new Vector2(.96f, .96f));
        }

        private void RunCompletionAction()
        {
            if (!Session.CanFinish) return;
            if (ReadyForZero && !Session.Definition.Mechanical) CheckFinalZero();
            else if (ReadyForZero && Session.Definition.Mechanical) FocusManometerReading();
            else _completion.Open();
        }

        private void TickGuidedUi()
        {
            if (Time.timeScale <= 0 || IsJournalOpen) return;
            if (Input.GetKeyDown(KeyCode.F8)) ToggleStatus();
            if (Input.GetKeyDown(KeyCode.F6)) RunCompletionAction();
        }

        public void AskDecision(string message, Action confirm)
        {
            SetJournalOpen(true);
            if (_decision != null) Destroy(_decision);
            _decision = new GameObject("Confirm laboratory action", typeof(RectTransform), typeof(Image));
            _decision.transform.SetParent(_sheet.transform, false);
            Anchor(_decision.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            _decision.GetComponent<Image>().color = new Color32(20, 29, 38, 255);
            Text(_decision.transform, "Explanation", 26, new Vector2(.08f, .4f), new Vector2(.92f, .85f)).text = message;
            ButtonAt(_decision.transform, "Подтвердить", new Vector2(.08f, .2f), new Vector2(.48f, .33f),
                () => { _decision.SetActive(false); confirm(); });
            ButtonAt(_decision.transform, "Продолжить работу", new Vector2(.52f, .2f), new Vector2(.92f, .33f),
                () => { _decision.SetActive(false); SetJournalOpen(false); });
        }
    }
}
