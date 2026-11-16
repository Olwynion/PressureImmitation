namespace Laboratory
{
    using System;
    using System.Globalization;
    using System.Net;
    using System.Text;

    public static class LabProtocolPrint
    {
        public static string Render(LabSession session)
        {
            var d = session.Definition;
            string H(string value) => WebUtility.HtmlEncode(value ?? "");
            string F(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
            string Entry(string value) => string.IsNullOrWhiteSpace(value) ? "Не указано" : H(value);
            var html = new StringBuilder();
            html.Append("<!doctype html><html lang='ru'><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>Протокол ЛР ")
                .Append(H(d.Number)).Append("</title><style>");
            html.Append(@"
@page{size:A4 landscape;margin:12mm}*{box-sizing:border-box}body{margin:0;color:#172129;background:#e8edf0;font:10pt Arial,sans-serif;line-height:1.18}
.page{max-width:273mm;margin:20px auto;padding:12mm;background:white}h1{font-size:16pt;margin:0 0 2mm}h2{font-size:11pt;margin:0 0 3mm}.status{padding:1.5mm 3mm;border:1px solid #657580;margin:2mm 0;font-weight:bold}
.draft{border:2px solid #8b3636;color:#842b2b}.meta{display:grid;grid-template-columns:1fr 1fr;gap:1mm 7mm;margin-bottom:2mm}.meta div{overflow-wrap:anywhere}table{width:100%;border-collapse:collapse;font-size:9.5pt;font-variant-numeric:tabular-nums}th,td{border:1px solid #8e9aa2;padding:1.1mm 1mm;text-align:right}th{background:#edf1f3;text-align:center}thead{display:table-header-group}tr{break-inside:avoid}p{margin:1.2mm 0}.summary{margin-top:2mm;border-top:1px solid #657580;padding-top:1.5mm;break-inside:avoid}.small{font-size:9pt;color:#394750}.signatures{display:flex;gap:14mm;margin-top:3mm}.signatures div{flex:1}.toolbar{max-width:273mm;margin:15px auto;font-size:14px}.toolbar button{font-size:14px;padding:8px 18px;cursor:pointer}
@media print{body{background:white}.page{max-width:none;margin:0;padding:0}.toolbar{display:none}a{color:inherit;text-decoration:none}}
</style><div class='toolbar'><button onclick='window.print()'>Печать / сохранить в PDF</button> Формат A4, альбомная ориентация. Данные учебного тренажёра.</div><main class='page'>");
            html.Append("<h1>Протокол лабораторной работы ").Append(H(d.Number)).Append("</h1><h2>").Append(H(d.Title)).Append("</h2>");
            html.Append(session.WorkCompleted ? "<div class='status'>РАБОТА ЗАВЕРШЕНА</div>" : "<div class='status draft'>ЧЕРНОВИК — РАБОТА НЕ ЗАВЕРШЕНА</div>");
            html.Append("<div class='meta'><div><b>Студент:</b> ").Append(Entry(session.StudentName)).Append("</div><div><b>Группа:</b> ").Append(Entry(session.StudentGroup))
                .Append("</div><div><b>Преподаватель:</b> ").Append(Entry(session.Instructor)).Append("</div><div><b>Режим:</b> ").Append(H(LabGuidance.ModeTitle(session.Mode)))
                .Append("</div><div><b>Начало (UTC):</b> ").Append(session.StartedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
                .Append("</div><div><b>Окончание (UTC):</b> ").Append(session.FinishedUtc.HasValue ? session.FinishedUtc.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : "—")
                .Append("</div><div><b>Прибор:</b> ").Append(H(d.Instrument)).Append("; ").Append(F(d.Lower)).Append("…").Append(F(d.Upper)).Append(' ').Append(H(d.Unit))
                .Append("</div><div><b>Эталон:</b> ").Append(H(d.Reference)).Append("</div><div><b>Учебное состояние:</b> ").Append(H(session.Mode == LabMode.Assessment && !session.ShutdownCompleted ? "Скрыто до завершения" : LabFaultModel.Title(session.Fault)))
                .Append("</div><div><b>Допуск:</b> ").Append(F(d.Accuracy)).Append(" % диапазона</div></div>");
            html.Append("<p><b>Настройка ИКСУ при запуске:</b> ").Append(H(session.IksuConfiguration)).Append("</p>");
            html.Append("<table><thead><tr><th rowspan='2'>Точка<br>").Append(H(d.Unit)).Append("</th><th colspan='3'>Прямой ход, ").Append(H(d.Unit))
                .Append("</th><th colspan='3'>Обратный ход, ").Append(H(d.Unit)).Append("</th><th rowspan='2'>Вариация<br>βприв, %</th><th rowspan='2'>Погрешность<br>γ, %</th></tr><tr><th>Эталон</th><th>Прибор</th><th>Δ↑</th><th>Эталон</th><th>Прибор</th><th>Δ↓</th></tr></thead><tbody>");
            foreach (var row in session.Rows)
            {
                html.Append("<tr><td>").Append(F(row.Target)).Append("</td>");
                void Cell(bool exists, float value) => html.Append("<td>").Append(exists ? F(value) : "—").Append("</td>");
                Cell(row.ForwardDone, row.ReferenceForward); Cell(row.ForwardDone, row.ReadingForward); Cell(row.ForwardDone, row.ErrorForward);
                Cell(row.BackwardDone, row.ReferenceBackward); Cell(row.BackwardDone, row.ReadingBackward); Cell(row.BackwardDone, row.ErrorBackward);
                Cell(row.ForwardDone && row.BackwardDone, row.Variation(d.Span)); Cell(row.ForwardDone || row.BackwardDone, row.Gamma(d.Span));
                html.Append("</tr>");
            }
            html.Append("</tbody></table><div class='summary'><p><b>Учебная оценка датчика: ").Append(H(session.Mode == LabMode.Assessment && !session.ShutdownCompleted ? "Ожидает заключения студента" : session.Verdict))
                .Append(".</b> γmax = ").Append(F(session.MaximumGamma)).Append(" %; βприв max = ").Append(F(session.MaximumVariation)).Append(" %.</p>");
            html.Append("<p><b>Завершение:</b> измерения — ").Append(session.Complete ? "завершены" : "не завершены")
                .Append("; оборудование — ").Append(session.ShutdownCompleted ? "отключено, давление сброшено" : "завершение не подтверждено").Append(".</p>");
            html.Append("<p><b>Проверка нуля:</b> ");
            if (session.ZeroChecked)
            {
                html.Append("эталон ").Append(F(LabDefinition.Convert(session.ZeroReferenceMpa, "МПа", d.Unit))).Append(' ').Append(H(d.Unit))
                    .Append("; прибор ").Append(F(session.ZeroReading)).Append(' ').Append(H(d.Unit)).Append("; ")
                    .Append(session.ZeroWithinTolerance ? "в допуске" : "вне допуска — отклонение зафиксировано")
                    .Append("; ").Append(session.ZeroCheckedUtc.Value.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture));
            }
            else html.Append("не выполнена");
            html.Append(".</p><p>Выдержка: ").Append(F(session.HoldElapsed)).Append("/300 с; учебный масштаб времени ×").Append(F(session.TimeScale))
                .Append("; длительность сеанса: ").Append(session.Elapsed.ToString("0", CultureInfo.InvariantCulture)).Append(" с учебного времени; отклонённых действий: ").Append(session.RejectedActions).Append(".</p>");
            html.Append("<p class='small'>Δ = эталон − показание; γ = max(|Δ↑|, |Δ↓|) / диапазон × 100 %; βприв = |Δ↑ − Δ↓| / диапазон × 100 %. При разных фактических давлениях это учебная оценка различия характеристик ходов относительно эталона, а не нормативное определение вариации. Для нормативной вариации нужны одинаковые нагрузки. Диапазон: ")
                .Append(F(d.Span)).Append(' ').Append(H(d.Unit)).Append(". Источник: Маршалов, 2023, с. ").Append(H(d.SourcePages)).Append(". Учебный протокол тренажёра.</p>");
            if (d.Mechanical) html.Append("<p class='small'>ЛР 7.5: контрольные точки 0…4 кгс/см²; паспортный диапазон и давление выдержки — 0…6 кгс/см².</p>");
            html.Append("<p><b>Действия студента:</b> ").Append(LabStudentAssessment.Score(session)).Append("/100; заключение студента: ")
                .Append(Entry(session.StudentConclusion)).Append(". Оценка действий отделена от состояния датчика.</p>");
            html.Append("<div class='signatures'><div>Подпись студента: ____________________</div><div>Подпись преподавателя: ____________________</div></div></div></main></html>");
            return html.ToString();
        }
    }
}
