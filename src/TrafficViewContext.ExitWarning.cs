using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed partial class TrafficViewContext
    {
        private const string ExitWarningFileName = "TrafficView.exitwarnung.txt";

        private static string GetExitWarningFilePath()
        {
            string directoryPath = AppStorage.GetSettingsDirectoryPath();
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                directoryPath = AppStorage.BaseDirectory;
            }

            return Path.Combine(directoryPath, ExitWarningFileName);
        }

        /// <summary>
        /// Legt eine Warnung fuer den naechsten Start ab. Ein Balloon beim Beenden wird
        /// vom sofortigen Ausblenden des Infobereichssymbols verschluckt; der Hinweis
        /// erreicht den Nutzer daher beim naechsten Start.
        /// </summary>
        private void WriteExitWarning(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            try
            {
                string path = GetExitWarningFilePath();
                string directoryPath = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                File.WriteAllText(
                    path,
                    DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture) + "\r\n" + message,
                    new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "trafficview-exit-warning-write-failed",
                    "Der Hinweis auf nicht gespeicherte Daten konnte nicht fuer den naechsten Start abgelegt werden.",
                    ex);
            }
        }

        private void ShowPendingExitWarningIfNeeded()
        {
            try
            {
                string path = GetExitWarningFilePath();
                if (!File.Exists(path))
                {
                    return;
                }

                string[] lines = File.ReadAllLines(path, new UTF8Encoding(false));
                File.Delete(path);

                string message = lines.Length > 1 ? lines[1] : string.Empty;
                if (string.IsNullOrWhiteSpace(message))
                {
                    return;
                }

                this.notifyIcon.BalloonTipTitle = "TrafficView";
                this.notifyIcon.BalloonTipText = message;
                this.notifyIcon.BalloonTipIcon = ToolTipIcon.Warning;
                this.notifyIcon.ShowBalloonTip(10000);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "trafficview-exit-warning-show-failed",
                    "Der Hinweis auf nicht gespeicherte Daten aus dem letzten Lauf konnte nicht angezeigt werden.",
                    ex);
            }
        }
    }
}
