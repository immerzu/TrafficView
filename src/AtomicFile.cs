using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TrafficView
{
    /// <summary>
    /// Gemeinsame Bausteine fuer sichere Dateischreibvorgaenge (DUP-002/027/028).
    /// Die Transaktionslogik der Rettungsdateien bleibt bewusst in TrafficUsageLog:
    /// hier stehen nur Temp-Datei, atomares Ersetzen, Elternverzeichnis und Loeschen.
    /// </summary>
    internal static class AtomicFile
    {
        internal static void EnsureParentDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            string directoryPath = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }
        }

        /// <summary>
        /// Schreibt die Zeilen in eine Temp-Datei und ersetzt das Ziel erst danach.
        /// </summary>
        internal static void WriteAllLinesAtomic(
            string path,
            IEnumerable<string> lines,
            bool emitByteOrderMark,
            bool allowCopyFallback,
            string label)
        {
            if (string.IsNullOrWhiteSpace(path) || lines == null)
            {
                return;
            }

            // Die Portable-Grenze prueft der Aufrufer: Exportziele duerfen ausserhalb liegen.
            EnsureParentDirectory(path);

            string tempPath = string.Format(
                CultureInfo.InvariantCulture,
                "{0}.{1}.tmp",
                path,
                Guid.NewGuid().ToString("N"));

            try
            {
                FileRetry.Execute("atomic-write-temp", delegate
                {
                    using (FileStream fileStream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (StreamWriter writer = new StreamWriter(fileStream, new UTF8Encoding(emitByteOrderMark)))
                    {
                        foreach (string line in lines)
                        {
                            writer.WriteLine(line ?? string.Empty);
                        }
                    }
                });

                ReplaceFile(tempPath, path, allowCopyFallback);
            }
            finally
            {
                DeleteQuiet(tempPath);
            }
        }

        /// <summary>
        /// Ersetzt das Ziel atomar. Der Copy-Fallback ist nur fuer Dateisysteme ohne
        /// <see cref="File.Replace(string, string, string)"/> gedacht.
        /// </summary>
        internal static void ReplaceFile(string tempPath, string targetPath, bool allowCopyFallback)
        {
            if (string.IsNullOrWhiteSpace(tempPath) || string.IsNullOrWhiteSpace(targetPath))
            {
                return;
            }

            FileRetry.Execute("atomic-replace", delegate
            {
                if (!File.Exists(targetPath))
                {
                    File.Move(tempPath, targetPath);
                    return;
                }

                try
                {
                    File.Replace(tempPath, targetPath, null, true);
                }
                catch (PlatformNotSupportedException)
                {
                    if (!allowCopyFallback)
                    {
                        throw;
                    }

                    File.Copy(tempPath, targetPath, true);
                }
                catch (IOException)
                {
                    if (!allowCopyFallback)
                    {
                        throw;
                    }

                    File.Copy(tempPath, targetPath, true);
                    TryDelete(tempPath, "Temporaere Datei");
                }
            });
        }

        /// <summary>
        /// Loescht eine Datei und meldet, ob sie danach wirklich fehlt. Fehler werden
        /// protokolliert, aber nicht geworfen.
        /// </summary>
        internal static bool TryDelete(string path, string label)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return true;
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return !File.Exists(path);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "atomic-delete-failed-" + (label ?? string.Empty),
                    string.Format("Datei konnte nicht geloescht werden ({0}): '{1}'.", label ?? "Datei", path),
                    ex);
                return false;
            }
        }

        /// <summary>
        /// Loescht eine Hilfsdatei ohne Rueckmeldung an den Aufrufer.
        /// </summary>
        internal static void DeleteQuiet(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "atomic-delete-quiet-failed-" + path.GetHashCode().ToString(CultureInfo.InvariantCulture),
                    string.Format("Temporaere Datei konnte nicht geloescht werden: '{0}'.", path),
                    ex);
            }
        }
    }
}
