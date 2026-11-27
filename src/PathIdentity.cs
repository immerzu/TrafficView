using System;
using System.IO;

namespace TrafficView
{
    /// <summary>
    /// Einheitliche Pfadidentitaet fuer Schutzpruefungen (DUP-003/012/014).
    /// Vergleicht vollstaendige Pfade ohne abschliessendes Trennzeichen und
    /// entscheidet, ob ein Pfad innerhalb des Portable-Basisordners liegt.
    /// </summary>
    internal static class PathIdentity
    {
        /// <summary>
        /// Liefert den vollstaendigen Pfad ohne abschliessendes Trennzeichen oder null,
        /// wenn der Pfad leer oder ungueltig ist.
        /// </summary>
        internal static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            try
            {
                return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (NotSupportedException)
            {
                return null;
            }
            catch (PathTooLongException)
            {
                return null;
            }
        }

        /// <summary>
        /// Vergleicht zwei Pfade ohne Beachtung der Gross-/Kleinschreibung. Ungueltige
        /// Pfade werden als Zeichenketten verglichen, damit ein Aufrufer nicht versehentlich
        /// zwei verschiedene ungueltige Pfade als gleich behandelt.
        /// </summary>
        internal static bool AreSame(string left, string right)
        {
            string normalizedLeft = Normalize(left);
            string normalizedRight = Normalize(right);

            if (normalizedLeft == null || normalizedRight == null)
            {
                return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Prueft, ob <paramref name="path"/> innerhalb von <paramref name="directoryPath"/> liegt.
        /// Beide Pfade werden vorher normalisiert (DUP-014).
        /// </summary>
        internal static bool IsWithin(string path, string directoryPath)
        {
            string normalizedPath = Normalize(path);
            string normalizedDirectory = Normalize(directoryPath);

            if (normalizedPath == null || normalizedDirectory == null)
            {
                return false;
            }

            if (string.Equals(normalizedPath, normalizedDirectory, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return normalizedPath.StartsWith(
                normalizedDirectory + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Wirft, wenn der Pfad im Portable-Modus ausserhalb des Basisordners liegt.
        /// Im nicht-portablen Modus ist jeder Pfad zulaessig.
        /// </summary>
        internal static void EnsureWithinPortableBase(string path, string label)
        {
            if (!AppStorage.IsPortableMode)
            {
                return;
            }

            if (AppStorage.IsPathWithinBaseDirectory(path))
            {
                return;
            }

            throw new InvalidOperationException(
                string.Format(
                    "{0} liegt ausserhalb des Portable-Verzeichnisses: '{1}'.",
                    string.IsNullOrWhiteSpace(label) ? "Pfad" : label,
                    path ?? string.Empty));
        }
    }
}
