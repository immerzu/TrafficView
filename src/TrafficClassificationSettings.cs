using System;
using System.Collections.Generic;
using System.IO;

namespace TrafficView
{
    /// <summary>
    /// Kleine, separate Einstellung fuer die optionale klassifizierte Messung.
    /// Bewusst nicht in TrafficView.settings.ini, damit das bestehende Format
    /// unveraendert bleibt.
    /// </summary>
    internal static class TrafficClassificationSettings
    {
        internal const string FileName = "TrafficView.capture.ini";

        internal static string GetFilePath()
        {
            return Path.Combine(AppStorage.GetSettingsDirectoryPath(), FileName);
        }

        internal static bool LoadEnabled()
        {
            try
            {
                string path = GetFilePath();
                if (!File.Exists(path))
                {
                    return false;
                }

                foreach (string line in File.ReadAllLines(path))
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0 || trimmed.StartsWith(";", StringComparison.Ordinal) || trimmed.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int separator = trimmed.IndexOf('=');
                    if (separator <= 0)
                    {
                        continue;
                    }

                    string key = trimmed.Substring(0, separator).Trim();
                    string value = trimmed.Substring(separator + 1).Trim();
                    if (string.Equals(key, "Enabled", StringComparison.OrdinalIgnoreCase))
                    {
                        return string.Equals(value, "1", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch (Exception)
            {
            }

            return false;
        }

        internal static void SaveEnabled(bool enabled)
        {
            try
            {
                List<string> lines = new List<string>();
                lines.Add("; TrafficView - klassifizierte Messung (Intranet/Internet)");
                lines.Add("Enabled=" + (enabled ? "1" : "0"));
                AtomicFile.WriteAllLinesAtomic(GetFilePath(), lines, false, true, "capture-settings");
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce("capture-settings-save", "Klassifizierte Messung: Einstellung konnte nicht gespeichert werden: " + ex.Message);
            }
        }
    }
}
