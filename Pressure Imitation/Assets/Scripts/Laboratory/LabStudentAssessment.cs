namespace Laboratory
{
    using System;
    using System.Text;

    public static class LabStudentAssessment
    {
        public static int Score(LabSession s)
        {
            int forward = 0, backward = 0;
            foreach (var row in s.Rows) { if (row.ForwardDone) forward++; if (row.BackwardDone) backward++; }
            int score = (s.AssemblyVerified ? 15 : 0) + (s.ConfigurationVerified ? 15 : 0) +
                15 * forward / s.Rows.Count + 15 * backward / s.Rows.Count +
                (s.HoldElapsed >= s.Definition.HoldSeconds ? 10 : 0) + (s.ShutdownCompleted ? 15 : 0) +
                (s.ShutdownCompleted && s.StudentConclusion == s.Verdict && s.Complete ? 10 : 0) +
                (!string.IsNullOrWhiteSpace(s.StudentName) && !string.IsNullOrWhiteSpace(s.StudentGroup) ? 5 : 0);
            return Math.Max(0, score - Math.Min(20, s.RejectedActions * 2));
        }

        public static string Summary(LabSession s)
        {
            string Check(bool ok) => ok ? "[+] " : "[ ] ";
            var text = new StringBuilder();
            text.AppendLine("Действия студента: " + Score(s) + "/100" + (!s.ShutdownCompleted ? " · предварительно" : ""));
            text.AppendLine(Check(s.AssemblyVerified) + "Схема проверена опробованием · 15 баллов");
            text.AppendLine(Check(s.ConfigurationVerified) + "Настройка ИКСУ подтверждена · 15 баллов");
            text.AppendLine("Прямой / обратный ход · до 15 + 15 баллов");
            text.AppendLine(Check(s.HoldElapsed >= s.Definition.HoldSeconds) + "Выдержка · 10 баллов");
            text.AppendLine(Check(s.ShutdownCompleted) + "Безопасное завершение · 15 баллов");
            text.AppendLine(Check(s.Complete && s.StudentConclusion == s.Verdict) + "Заключение по датчику · 10 баллов");
            text.AppendLine("Данные студента · 5 баллов; отклонённое действие −2, максимум −20.");
            text.Append("Оценка действий не зависит от того, исправен ли выданный датчик.");
            return text.ToString();
        }
    }
}
