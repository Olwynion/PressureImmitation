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
            var text = new StringBuilder();
            int forward = 0, backward = 0;
            foreach (var row in s.Rows) { if (row.ForwardDone) forward++; if (row.BackwardDone) backward++; }
            text.AppendLine("Учебная оценка процедуры: " + Score(s) + "/100 баллов" + (!s.ShutdownCompleted ? " · предварительно" : ""));
            text.AppendLine("Готовность ЛР: " + (s.WorkCompleted ? "завершена" : "не завершена") + ".\n");
            text.AppendLine("Баллы учитывают выполненные этапы и соблюдение условий. Это не процент готовности и не оценка точности прибора.\n");
            text.AppendLine("Сборка схемы: " + (s.AssemblyVerified ? 15 : 0) + "/15");
            text.AppendLine("Настройка ИКСУ: " + (s.ConfigurationVerified ? 15 : 0) + "/15");
            text.AppendLine("Прямой ход: " + (15 * forward / s.Rows.Count) + "/15 · записано " + forward + "/" + s.Rows.Count + " точек");
            text.AppendLine("Обратный ход: " + (15 * backward / s.Rows.Count) + "/15 · записано " + backward + "/" + s.Rows.Count + " точек");
            text.AppendLine("Выдержка: " + (s.HoldElapsed >= s.Definition.HoldSeconds ? 10 : 0) + "/10");
            text.AppendLine("Безопасное завершение: " + (s.ShutdownCompleted ? 15 : 0) + "/15");
            text.AppendLine("Вывод соответствует данным протокола: " + (s.FinalConclusionReady && s.StudentConclusion == s.Verdict ? 10 : 0) + "/10");
            text.AppendLine("ФИО и группа: " + (!string.IsNullOrWhiteSpace(s.StudentName) && !string.IsNullOrWhiteSpace(s.StudentGroup) ? 5 : 0) + "/5\n");
            text.AppendLine(s.Mode == LabMode.Assessment ? "Штраф за отклонённые действия: −" + Math.Min(20, s.RejectedActions * 2) + " (по 2 балла, максимум 20)." : "В обучении ошибки не штрафуются; в проверке отклонённые действия снижают оценку.");
            text.Append("Неисправный прибор можно правильно поверить и получить полную оценку.");
            return text.ToString();
        }
    }
}
