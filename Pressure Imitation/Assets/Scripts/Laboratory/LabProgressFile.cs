namespace Laboratory
{
    using System;
    using System.IO;
    using IKCSU260.Menu;
    using UnityEngine;

    [Serializable]
    public sealed class LabProgressFile
    {
        public int Version = 1;
        public LabSessionSnapshot Session;
        public MenuSystem.CalibrationData Calibration;
        public MenuSystem.DeviceSettings Settings;
        public long ClockTicks;
        public string MeasurementUnit;
        public bool Configured, Powered, SensorBackward, HasManualReading, Vacuum;
        public int DeviceMode;
        public float PressureMpa, ValveOpening, ReliefOpening, ManualReading;
        public float[] BranchPressures;

        public static void Save(string path, LabProgressFile data)
        {
            string temp = path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }

        public static LabProgressFile Load(string path)
        {
            if (!File.Exists(path)) return null;
            if (new FileInfo(path).Length > 2000000) throw new InvalidDataException("Слишком большой файл сеанса");
            var data = JsonUtility.FromJson<LabProgressFile>(File.ReadAllText(path));
            if (data == null || data.Version != 1 || data.Calibration == null ||
                !LabDefinition.Finite(data.PressureMpa) || !LabDefinition.Finite(data.ValveOpening) ||
                !LabDefinition.Finite(data.ReliefOpening)) throw new InvalidDataException("Повреждён файл сеанса");
            if (data.BranchPressures == null || data.BranchPressures.Length != 5 || data.ValveOpening < 0 || data.ValveOpening > 1 ||
                data.ReliefOpening < 0 || data.ReliefOpening > 1 || !LabDefinition.Finite(data.ManualReading)) throw new InvalidDataException("Повреждены соединения");
            foreach (float value in data.BranchPressures) if (!LabDefinition.Finite(value)) throw new InvalidDataException("Повреждено давление ветви");
            LabSession.Restore(data.Session);
            return data;
        }
    }
}
