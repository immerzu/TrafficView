using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace TrafficView
{
    internal static class PanelSkinCatalog
    {
        public const string DefaultSkinId = "08";
        private const string SkinSettingsFileName = "skin.ini";
        private const string DeleteStagingDirectoryName = ".delete";
        private static readonly Size DefaultClientSize = new Size(102, 56);
        private static readonly object SyncRoot = new object();
        private static readonly string[] SupportedSurfaceEffects = new string[]
        {
            "none",
            "glass",
            "glass-readable"
        };
        private static PanelSkinDefinition[] cachedDefinitions;

        public static string GetSkinsDirectoryPath()
        {
            return AppStorage.GetSkinsDirectoryPath();
        }

        public static PanelSkinDefinition[] GetAvailableSkins()
        {
            lock (SyncRoot)
            {
                if (cachedDefinitions == null)
                {
                    cachedDefinitions = LoadDefinitions();
                }

                PanelSkinDefinition[] clone = new PanelSkinDefinition[cachedDefinitions.Length];
                Array.Copy(cachedDefinitions, clone, cachedDefinitions.Length);
                return clone;
            }
        }

        public static void Reload()
        {
            lock (SyncRoot)
            {
                cachedDefinitions = null;
            }
        }

        public static string[] GetSupportedSkinIds()
        {
            PanelSkinDefinition[] definitions = GetAvailableSkins();
            string[] ids = new string[definitions.Length];

            for (int i = 0; i < definitions.Length; i++)
            {
                ids[i] = definitions[i].Id;
            }

            return ids;
        }

        public static PanelSkinDefinition GetSkinById(string panelSkinId)
        {
            PanelSkinDefinition[] definitions = GetAvailableSkins();
            string normalizedId = NormalizeSkinId(panelSkinId);

            for (int i = 0; i < definitions.Length; i++)
            {
                if (string.Equals(definitions[i].Id, normalizedId, StringComparison.OrdinalIgnoreCase))
                {
                    return definitions[i];
                }
            }

            return definitions.Length > 0 ? definitions[0] : null;
        }

        public static string NormalizeSkinId(string panelSkinId)
        {
            string candidate = (panelSkinId ?? string.Empty).Trim();
            PanelSkinDefinition[] definitions = GetAvailableSkins();

            if (string.IsNullOrEmpty(candidate))
            {
                return GetDefaultOrFirstSkinId(definitions);
            }

            for (int i = 0; i < definitions.Length; i++)
            {
                if (string.Equals(definitions[i].Id, candidate, StringComparison.OrdinalIgnoreCase))
                {
                    return definitions[i].Id;
                }
            }

            return GetDefaultOrFirstSkinId(definitions);
        }

        public static string GetDefaultOrFirstSkinId()
        {
            return GetDefaultOrFirstSkinId(GetAvailableSkins());
        }

        private static string GetDefaultOrFirstSkinId(PanelSkinDefinition[] definitions)
        {
            for (int i = 0; i < definitions.Length; i++)
            {
                if (string.Equals(definitions[i].Id, DefaultSkinId, StringComparison.OrdinalIgnoreCase))
                {
                    return definitions[i].Id;
                }
            }

            return definitions.Length > 0 ? definitions[0].Id : DefaultSkinId;
        }

        public static bool IsProtectedSkinId(string panelSkinId)
        {
            // Nur der echte Standardskin ist geschuetzt. Existiert er nicht, ist der
            // erste Skin der Anzeige-Fallback, aber nicht automatisch unloeschbar;
            // "mindestens einer bleibt" deckt TryDeleteSkin bereits ab.
            string normalizedId = NormalizeSkinId(panelSkinId);
            PanelSkinDefinition[] definitions = GetAvailableSkins();
            for (int i = 0; i < definitions.Length; i++)
            {
                if (string.Equals(definitions[i].Id, normalizedId, StringComparison.OrdinalIgnoreCase))
                {
                    return string.Equals(definitions[i].Id, DefaultSkinId, StringComparison.OrdinalIgnoreCase);
                }
            }

            return false;
        }

        public static bool TryDeleteSkin(string panelSkinId, out string errorMessage)
        {
            errorMessage = string.Empty;
            string normalizedId = NormalizeSkinId(panelSkinId);
            PanelSkinDefinition definition = GetSkinById(normalizedId);

            if (definition == null || string.IsNullOrWhiteSpace(definition.DirectoryPath))
            {
                errorMessage = UiLanguage.Get("Skin.Error.NotFound", "Der ausgewaehlte Skin konnte nicht gefunden werden.");
                return false;
            }

            PanelSkinDefinition[] definitions = GetAvailableSkins();
            if (definitions.Length <= 1)
            {
                errorMessage = UiLanguage.Get("Skin.Error.LastSkin", "Mindestens ein Skin muss erhalten bleiben.");
                return false;
            }

            if (IsProtectedSkinId(normalizedId))
            {
                errorMessage = UiLanguage.Get("Skin.Error.DefaultProtected", "Der Standardskin kann nicht geloescht werden.");
                return false;
            }

            try
            {
                List<SkinDeleteTarget> deleteTargets = GetDeleteTargets(normalizedId, definition);
                if (deleteTargets == null)
                {
                    errorMessage = UiLanguage.Get("Skin.Error.PathUnresolved", "Der Skin-Pfad konnte nicht aufgeloest werden.");
                    return false;
                }

                if (deleteTargets.Count == 0)
                {
                    errorMessage = UiLanguage.Get("Skin.Error.FolderMissing", "Der Skin-Ordner ist nicht mehr vorhanden.");
                    return false;
                }

                List<SkinDeleteTarget> movedTargets = new List<SkinDeleteTarget>();

                try
                {
                    for (int i = 0; i < deleteTargets.Count; i++)
                    {
                        SkinDeleteTarget target = deleteTargets[i];
                        Directory.CreateDirectory(target.DeleteStagingDirectoryPath);
                        Directory.Move(target.FullSkinDirectoryPath, target.StagedSkinDirectoryPath);
                        movedTargets.Add(target);
                    }

                    for (int i = 0; i < movedTargets.Count; i++)
                    {
                        Directory.Delete(movedTargets[i].StagedSkinDirectoryPath, true);
                    }
                }
                catch
                {
                    for (int i = movedTargets.Count - 1; i >= 0; i--)
                    {
                        SkinDeleteTarget target = movedTargets[i];

                        try
                        {
                            if (!Directory.Exists(target.FullSkinDirectoryPath) &&
                                Directory.Exists(target.StagedSkinDirectoryPath))
                            {
                                Directory.Move(target.StagedSkinDirectoryPath, target.FullSkinDirectoryPath);
                            }
                        }
                        catch (Exception rollbackEx)
                        {
                            AppLog.WarnOnce(
                                "skin-delete-rollback-failed-" + normalizedId + "-" + i.ToString(),
                                string.Format("Rollback fuer Skin '{0}' ist fehlgeschlagen.", normalizedId),
                                rollbackEx);
                        }
                    }

                    throw;
                }

                Reload();
                return true;
            }
            catch (Exception ex)
            {
                try
                {
                    Reload();
                }
                catch (Exception reloadEx)
                {
                    AppLog.WarnOnce(
                        "skin-delete-reload-failed-" + normalizedId,
                        string.Format("Skin-Katalog konnte nach fehlgeschlagenem Loeschen von Skin '{0}' nicht neu geladen werden.", normalizedId),
                        reloadEx);
                }

                AppLog.WarnOnce(
                    "skin-delete-failed-" + normalizedId,
                    string.Format("Skin '{0}' konnte nicht geloescht werden.", normalizedId),
                    ex);
                errorMessage = UiLanguage.Get("Skin.Error.DeleteIncomplete", "Der Skin konnte nicht vollstaendig geloescht werden.");
                return false;
            }
        }


        public static bool TryValidateSkinDirectory(string skinDirectoryPath, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (string.IsNullOrWhiteSpace(skinDirectoryPath))
            {
                errorMessage = UiLanguage.Get("Skin.Error.FolderEmpty", "Der Skin-Ordner ist leer oder ungueltig.");
                return false;
            }

            try
            {
                SkinPathPolicy.EnsurePortableSkinPathAllowed(skinDirectoryPath, "Skin-Verzeichnis");
            }
            catch (InvalidOperationException ex)
            {
                errorMessage = ex.Message;
                return false;
            }

            if (!Directory.Exists(skinDirectoryPath))
            {
                errorMessage = UiLanguage.Get("Skin.Error.FolderNotFound", "Der Skin-Ordner wurde nicht gefunden.");
                return false;
            }

            string settingsPath = Path.Combine(skinDirectoryPath, SkinSettingsFileName);
            if (!File.Exists(settingsPath))
            {
                errorMessage = UiLanguage.Get("Skin.Error.IniMissing", "Die skin.ini fehlt.");
                return false;
            }

            Size? clientSizeOverride;
            string clientSizeErrorMessage;
            if (!TryReadClientSizeOverride(settingsPath, out clientSizeOverride, out clientSizeErrorMessage))
            {
                errorMessage = clientSizeErrorMessage;
                return false;
            }

            KeyValuePair<string, Size>[] expectedAssetDefinitions = GetExpectedAssetDefinitions(clientSizeOverride);

            for (int i = 0; i < expectedAssetDefinitions.Length; i++)
            {
                string fileName = expectedAssetDefinitions[i].Key;
                Size expectedSize = expectedAssetDefinitions[i].Value;
                string assetPath = Path.Combine(skinDirectoryPath, fileName);

                if (!File.Exists(assetPath))
                {
                    errorMessage = string.Format("Die Skin-Datei '{0}' fehlt.", fileName);
                    return false;
                }

                const long MaxPngFileBytes = 2L * 1024L * 1024L;
                const int MaxBitmapDimension = 4096;

                FileInfo pngFileInfo = new FileInfo(assetPath);
                if (pngFileInfo.Length > MaxPngFileBytes)
                {
                    errorMessage = string.Format(
                        "Die Skin-Datei '{0}' ist zu gross ({1:N0} Bytes, Maximum {2:N0} Bytes).",
                        fileName,
                        pngFileInfo.Length,
                        MaxPngFileBytes);
                    return false;
                }

                if (!HasPngSignature(assetPath))
                {
                    errorMessage = string.Format(
                        "Die Skin-Datei '{0}' ist keine gueltige PNG-Datei.",
                        fileName);
                    return false;
                }

                // Abmessungen aus dem IHDR-Header lesen, bevor dekodiert wird: ein
                // praepariertes PNG mit extremen Massen wuerde sonst den Speicher fuellen.
                int headerWidth;
                int headerHeight;
                if (!TryReadPngDimensions(assetPath, out headerWidth, out headerHeight))
                {
                    errorMessage = string.Format(
                        "Die Skin-Datei '{0}' hat keinen lesbaren PNG-Header.",
                        fileName);
                    return false;
                }

                if (headerWidth > MaxBitmapDimension || headerHeight > MaxBitmapDimension)
                {
                    errorMessage = string.Format(
                        "Die Skin-Datei '{0}' hat zu grosse Abmessungen ({1}x{2}, Maximum {3}x{3}).",
                        fileName,
                        headerWidth,
                        headerHeight,
                        MaxBitmapDimension);
                    return false;
                }

                if (headerWidth != expectedSize.Width || headerHeight != expectedSize.Height)
                {
                    errorMessage = string.Format(
                        "Die Skin-Datei '{0}' hat die falsche Groesse ({1}x{2} statt {3}x{4}).",
                        fileName,
                        headerWidth,
                        headerHeight,
                        expectedSize.Width,
                        expectedSize.Height);
                    return false;
                }

                try
                {
                    using (Bitmap bitmap = new Bitmap(assetPath))
                    {
                        if (bitmap.Width != headerWidth || bitmap.Height != headerHeight)
                        {
                            errorMessage = string.Format(
                                "Die Skin-Datei '{0}' hat widerspruechliche Abmessungen.",
                                fileName);
                            return false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLog.WarnOnce(
                        "skin-asset-validate-failed-" + assetPath,
                        string.Format("Skin-Datei '{0}' konnte nicht gelesen werden.", assetPath),
                        ex);
                    errorMessage = string.Format("Die Skin-Datei '{0}' ist beschaedigt oder nicht lesbar.", fileName);
                    return false;
                }
            }

            return true;
        }

        private static readonly byte[] PngSignature = new byte[]
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A
        };

        internal static bool TryReadPngDimensions(string filePath, out int width, out int height)
        {
            width = 0;
            height = 0;

            try
            {
                using (System.IO.FileStream stream = new System.IO.FileStream(
                    filePath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read))
                using (System.IO.BinaryReader reader = new System.IO.BinaryReader(stream))
                {
                    byte[] signature = reader.ReadBytes(PngSignature.Length);
                    if (signature.Length < PngSignature.Length)
                    {
                        return false;
                    }

                    for (int i = 0; i < PngSignature.Length; i++)
                    {
                        if (signature[i] != PngSignature[i])
                        {
                            return false;
                        }
                    }

                    uint chunkLength = ReadBigEndianUInt32(reader);
                    if (chunkLength < 13U)
                    {
                        return false;
                    }

                    byte[] chunkType = reader.ReadBytes(4);
                    if (chunkType.Length != 4 ||
                        chunkType[0] != (byte)'I' ||
                        chunkType[1] != (byte)'H' ||
                        chunkType[2] != (byte)'D' ||
                        chunkType[3] != (byte)'R')
                    {
                        return false;
                    }

                    uint parsedWidth = ReadBigEndianUInt32(reader);
                    uint parsedHeight = ReadBigEndianUInt32(reader);
                    if (parsedWidth == 0U || parsedHeight == 0U ||
                        parsedWidth > int.MaxValue || parsedHeight > int.MaxValue)
                    {
                        return false;
                    }

                    width = (int)parsedWidth;
                    height = (int)parsedHeight;
                    return true;
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "skin-png-header-read-failed-" + filePath,
                    string.Format("PNG-Header konnte nicht gelesen werden: '{0}'.", filePath),
                    ex);
                return false;
            }
        }

        private static uint ReadBigEndianUInt32(System.IO.BinaryReader reader)
        {
            byte[] bytes = reader.ReadBytes(4);
            if (bytes.Length < 4)
            {
                return 0U;
            }

            return ((uint)bytes[0] << 24) |
                ((uint)bytes[1] << 16) |
                ((uint)bytes[2] << 8) |
                bytes[3];
        }

        private static bool HasPngSignature(string filePath)
        {
            try
            {
                byte[] header = new byte[PngSignature.Length];
                using (System.IO.FileStream stream = new System.IO.FileStream(
                    filePath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read))
                {
                    int bytesRead = stream.Read(header, 0, header.Length);
                    if (bytesRead < PngSignature.Length)
                    {
                        return false;
                    }
                }

                for (int i = 0; i < PngSignature.Length; i++)
                {
                    if (header[i] != PngSignature[i])
                    {
                        return false;
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine(
                    string.Format("[TrafficView] PNG-Signaturprüfung fehlgeschlagen: {0}", ex.Message));
                return false;
            }
        }

        private static KeyValuePair<string, Size>[] GetExpectedAssetDefinitions(Size? clientSizeOverride)
        {
            Size baseClientSize = clientSizeOverride ?? DefaultClientSize;
            return new KeyValuePair<string, Size>[]
            {
                new KeyValuePair<string, Size>("TrafficView.panel.90.png", ScaleAssetSize(baseClientSize, 90)),
                new KeyValuePair<string, Size>("TrafficView.panel.png", baseClientSize),
                new KeyValuePair<string, Size>("TrafficView.panel.110.png", ScaleAssetSize(baseClientSize, 110)),
                new KeyValuePair<string, Size>("TrafficView.panel.125.png", ScaleAssetSize(baseClientSize, 125)),
                new KeyValuePair<string, Size>("TrafficView.panel.150.png", ScaleAssetSize(baseClientSize, 150))
            };
        }

        private static Size ScaleAssetSize(Size baseClientSize, int percentage)
        {
            return new Size(
                ScaleDimension(baseClientSize.Width, percentage),
                ScaleDimension(baseClientSize.Height, percentage));
        }

        private static int ScaleDimension(int value, int percentage)
        {
            return (int)Math.Floor(((value * percentage) / 100.0) + 0.5);
        }

        private static bool IsValidSkinId(string skinId)
        {
            if (string.IsNullOrWhiteSpace(skinId) || skinId.Length > 64)
            {
                return false;
            }

            for (int i = 0; i < skinId.Length; i++)
            {
                char character = skinId[i];
                bool isSafe =
                    (character >= 'a' && character <= 'z') ||
                    (character >= 'A' && character <= 'Z') ||
                    (character >= '0' && character <= '9') ||
                    character == '_' ||
                    character == '-';
                if (!isSafe)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryReadClientSizeOverride(string settingsPath, out Size? clientSize, out string errorMessage)
        {
            clientSize = null;
            errorMessage = string.Empty;

            const long MaxSkinIniBytes = 64L * 1024L;

            try
            {
                FileInfo iniFileInfo = new FileInfo(settingsPath);
                if (iniFileInfo.Length > MaxSkinIniBytes)
                {
                    errorMessage = string.Format(
                        "Die skin.ini ist zu gross ({0:N0} Bytes, Maximum {1:N0} Bytes).",
                        iniFileInfo.Length,
                        MaxSkinIniBytes);
                    return false;
                }

                string[] lines = File.ReadAllLines(settingsPath);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        continue;
                    }

                    string trimmedLine = line.Trim();
                    if (trimmedLine.StartsWith("#", StringComparison.Ordinal) ||
                        trimmedLine.StartsWith(";", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int equalsIndex = trimmedLine.IndexOf('=');
                    if (equalsIndex <= 0)
                    {
                        continue;
                    }

                    string key = trimmedLine.Substring(0, equalsIndex).Trim();
                    string value = trimmedLine.Substring(equalsIndex + 1).Trim();
                    if (!string.Equals(key, "ClientSize", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!TryParseSize(value, out clientSize))
                    {
                        errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "ClientSize");
                        return false;
                    }

                    // Weiterlesen statt return: Bei doppeltem Schluessel gilt wie im
                    // Definitionsparser der letzte Wert.
                    continue;
                }

                return true;
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "skin-clientsize-read-failed-" + settingsPath,
                    string.Format("ClientSize konnte nicht aus '{0}' gelesen werden.", settingsPath),
                    ex);
                errorMessage = UiLanguage.Get("Skin.Error.IniUnreadable", "skin.ini konnte nicht gelesen werden.");
                return false;
            }
        }

        private static PanelSkinDefinition[] LoadDefinitions()
        {
            string skinsDirectoryPath = GetSkinsDirectoryPath();
            List<PanelSkinDefinition> definitions = new List<PanelSkinDefinition>();

            SkinPathPolicy.EnsurePortableSkinPathAllowed(skinsDirectoryPath, "Skin-Basisverzeichnis");

            if (Directory.Exists(skinsDirectoryPath))
            {
                string[] skinDirectoryPaths;
                try
                {
                    CleanupDeleteStagingDirectory(skinsDirectoryPath);
                    skinDirectoryPaths = Directory.GetDirectories(skinsDirectoryPath);
                }
                catch (Exception ex)
                {
                    AppLog.WarnOnce(
                        "skin-directory-enumeration-failed-" + skinsDirectoryPath,
                        string.Format(
                            "Skin-Verzeichnis '{0}' konnte nicht gelesen werden. Es werden keine Laufzeit-Skins geladen.",
                            skinsDirectoryPath),
                        ex);
                    return definitions.ToArray();
                }

                Array.Sort(skinDirectoryPaths, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < skinDirectoryPaths.Length; i++)
                {
                    if (ShouldIgnoreSkinDirectory(skinDirectoryPaths[i]))
                    {
                        continue;
                    }

                    PanelSkinDefinition definition;
                    try
                    {
                        definition = TryLoadDefinition(skinDirectoryPaths[i]);
                    }
                    catch (Exception ex)
                    {
                        AppLog.WarnOnce(
                            "skin-definition-unexpected-load-failure-" + skinDirectoryPaths[i],
                            string.Format(
                                "Skin-Ordner '{0}' wurde wegen eines unerwarteten Fehlers uebersprungen.",
                                skinDirectoryPaths[i]),
                            ex);
                        continue;
                    }

                    if (definition == null)
                    {
                        continue;
                    }

                    bool alreadyAdded = false;
                    for (int j = 0; j < definitions.Count; j++)
                    {
                        if (string.Equals(definitions[j].Id, definition.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            AppLog.WarnOnce(
                                "skin-definition-duplicate-id-" + definition.Id,
                                string.Format(
                                    "Skin-Ordner '{0}' wurde uebersprungen, weil die Skin-ID '{1}' bereits durch '{2}' belegt ist.",
                                    skinDirectoryPaths[i],
                                    definition.Id,
                                    definitions[j].DirectoryPath));
                            alreadyAdded = true;
                            break;
                        }
                    }

                    if (!alreadyAdded)
                    {
                        definitions.Add(definition);
                    }
                }
            }
            definitions.Sort(
                delegate(PanelSkinDefinition left, PanelSkinDefinition right)
                {
                    return string.Compare(left.Id, right.Id, StringComparison.OrdinalIgnoreCase);
                });

            return definitions.ToArray();
        }

        private static bool ShouldIgnoreSkinDirectory(string skinDirectoryPath)
        {
            if (string.IsNullOrWhiteSpace(skinDirectoryPath))
            {
                return true;
            }

            string directoryName = Path.GetFileName(
                skinDirectoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return string.Equals(
                directoryName,
                DeleteStagingDirectoryName,
                StringComparison.OrdinalIgnoreCase);
        }

        private static void CleanupDeleteStagingDirectory(string skinsDirectoryPath)
        {
            if (string.IsNullOrWhiteSpace(skinsDirectoryPath))
            {
                return;
            }

            SkinPathPolicy.EnsurePortableSkinPathAllowed(skinsDirectoryPath, "Skin-Verzeichnis");

            string deleteStagingDirectoryPath = Path.Combine(skinsDirectoryPath, DeleteStagingDirectoryName);
            if (!Directory.Exists(deleteStagingDirectoryPath))
            {
                return;
            }

            string[] stagedDirectoryPaths;
            try
            {
                stagedDirectoryPaths = Directory.GetDirectories(deleteStagingDirectoryPath);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "skin-delete-staging-enumeration-failed",
                    string.Format(
                        "Temporäre Skin-Löschreste unter '{0}' konnten nicht geprüft werden.",
                        deleteStagingDirectoryPath),
                    ex);
                return;
            }

            for (int i = 0; i < stagedDirectoryPaths.Length; i++)
            {
                string stagedDirectoryPath = stagedDirectoryPaths[i];

                try
                {
                    SkinPathPolicy.EnsurePortableSkinPathAllowed(stagedDirectoryPath, "temporärer Skin-Löschrest");

                    if (Directory.Exists(stagedDirectoryPath))
                    {
                        Directory.Delete(stagedDirectoryPath, true);
                    }
                }
                catch (Exception ex)
                {
                    AppLog.WarnOnce(
                        "skin-delete-staging-cleanup-failed-" + stagedDirectoryPath,
                        string.Format(
                            "Ein temporärer Skin-Löschrest unter '{0}' konnte nicht entfernt werden.",
                            stagedDirectoryPath),
                        ex);
                }
            }

            try
            {
                if (Directory.Exists(deleteStagingDirectoryPath) &&
                    Directory.GetFileSystemEntries(deleteStagingDirectoryPath).Length == 0)
                {
                    Directory.Delete(deleteStagingDirectoryPath, false);
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "skin-delete-staging-root-cleanup-failed",
                    string.Format(
                        "Das temporäre Skin-Löschverzeichnis '{0}' konnte nicht bereinigt werden.",
                        deleteStagingDirectoryPath),
                    ex);
            }
        }

        private static PanelSkinDefinition TryLoadDefinition(string skinDirectoryPath)
        {
            if (string.IsNullOrWhiteSpace(skinDirectoryPath))
            {
                return null;
            }

            SkinPathPolicy.EnsurePortableSkinPathAllowed(skinDirectoryPath, "Skin-Verzeichnis");

            string validationError;
            if (!TryValidateSkinDirectory(skinDirectoryPath, out validationError))
            {
                AppLog.WarnOnce(
                    "skin-definition-validation-failed-" + skinDirectoryPath,
                    string.Format(
                        "Skin-Ordner '{0}' wurde uebersprungen: {1}",
                        skinDirectoryPath,
                        string.IsNullOrWhiteSpace(validationError) ? "ungueltige Skin-Dateien" : validationError));
                return null;
            }

            string settingsPath = Path.Combine(skinDirectoryPath, SkinSettingsFileName);
            string id;
            string displayNameKey;
            string displayNameFallback;
            string surfaceEffect;
            Size? clientSize;
            Rectangle? downloadCaptionBounds;
            Rectangle? downloadValueBounds;
            Rectangle? uploadCaptionBounds;
            Rectangle? uploadValueBounds;
            Rectangle? meterBounds;
            Rectangle? sparklineBounds;
            bool drawDynamicRing;
            bool drawCenterArrows;
            bool drawSparkline;
            bool drawMeterValueSupport;
            string parseErrorMessage;
            if (!TryParseSkinDefinition(
                skinDirectoryPath,
                settingsPath,
                out id,
                out displayNameKey,
                out displayNameFallback,
                out surfaceEffect,
                out clientSize,
                out downloadCaptionBounds,
                out downloadValueBounds,
                out uploadCaptionBounds,
                out uploadValueBounds,
                out meterBounds,
                out sparklineBounds,
                out drawDynamicRing,
                out drawCenterArrows,
                out drawSparkline,
                out drawMeterValueSupport,
                out parseErrorMessage))
            {
                AppLog.WarnOnce(
                    "skin-definition-load-failed-" + skinDirectoryPath,
                    string.Format(
                        "Skin-Definition konnte nicht aus '{0}' geladen werden: {1}",
                        settingsPath,
                        string.IsNullOrWhiteSpace(parseErrorMessage) ? "ungueltige skin.ini" : parseErrorMessage));
                return null;
            }

            return new PanelSkinDefinition(
                id,
                displayNameKey,
                displayNameFallback,
                surfaceEffect,
                skinDirectoryPath,
                clientSize,
                downloadCaptionBounds,
                downloadValueBounds,
                uploadCaptionBounds,
                uploadValueBounds,
                meterBounds,
                sparklineBounds,
                drawDynamicRing,
                drawCenterArrows,
                drawSparkline,
                drawMeterValueSupport);
        }

        private static bool TryParseSkinDefinition(
            string skinDirectoryPath,
            string settingsPath,
            out string id,
            out string displayNameKey,
            out string displayNameFallback,
            out string surfaceEffect,
            out Size? clientSize,
            out Rectangle? downloadCaptionBounds,
            out Rectangle? downloadValueBounds,
            out Rectangle? uploadCaptionBounds,
            out Rectangle? uploadValueBounds,
            out Rectangle? meterBounds,
            out Rectangle? sparklineBounds,
            out bool drawDynamicRing,
            out bool drawCenterArrows,
            out bool drawSparkline,
            out bool drawMeterValueSupport,
            out string errorMessage)
        {
            string directoryName = Path.GetFileName(
                skinDirectoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            id = directoryName;
            displayNameKey = string.Empty;
            displayNameFallback = directoryName;
            surfaceEffect = "none";
            clientSize = null;
            downloadCaptionBounds = null;
            downloadValueBounds = null;
            uploadCaptionBounds = null;
            uploadValueBounds = null;
            meterBounds = null;
            sparklineBounds = null;
            drawDynamicRing = true;
            drawCenterArrows = true;
            drawSparkline = true;
            drawMeterValueSupport = true;
            errorMessage = string.Empty;

            const long MaxSkinIniBytes = 64L * 1024L;

            try
            {
                FileInfo iniFileInfo = new FileInfo(settingsPath);
                if (iniFileInfo.Length > MaxSkinIniBytes)
                {
                    errorMessage = string.Format(
                        "Die skin.ini ist zu gross ({0:N0} Bytes, Maximum {1:N0} Bytes).",
                        iniFileInfo.Length,
                        MaxSkinIniBytes);
                    return false;
                }

                string[] lines = File.ReadAllLines(settingsPath);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        continue;
                    }

                    string trimmedLine = line.Trim();
                    if (trimmedLine.StartsWith("#", StringComparison.Ordinal) ||
                        trimmedLine.StartsWith(";", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int equalsIndex = trimmedLine.IndexOf('=');
                    if (equalsIndex <= 0)
                    {
                        continue;
                    }

                    string key = trimmedLine.Substring(0, equalsIndex).Trim();
                    string value = trimmedLine.Substring(equalsIndex + 1).Trim();

                    if (string.Equals(key, "Id", StringComparison.OrdinalIgnoreCase))
                    {
                        // Die Id wird fuer Datei-/Ordnernamen verwendet. Nur harmlose
                        // Zeichen zulassen, sonst bleibt der Ordnername maßgeblich.
                        if (IsValidSkinId(value))
                        {
                            id = value.Trim();
                        }

                        continue;
                    }

                    if (string.Equals(key, "DisplayNameKey", StringComparison.OrdinalIgnoreCase))
                    {
                        displayNameKey = value;
                        continue;
                    }

                    if (string.Equals(key, "DisplayNameFallback", StringComparison.OrdinalIgnoreCase))
                    {
                        displayNameFallback = value;
                        continue;
                    }

                    if (string.Equals(key, "SurfaceEffect", StringComparison.OrdinalIgnoreCase))
                    {
                        surfaceEffect = value;
                        continue;
                    }

                    if (string.Equals(key, "ClientSize", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseSize(value, out clientSize))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "ClientSize");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "DownloadCaptionBounds", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseRectangle(value, out downloadCaptionBounds))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "DownloadCaptionBounds");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "DownloadValueBounds", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseRectangle(value, out downloadValueBounds))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "DownloadValueBounds");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "UploadCaptionBounds", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseRectangle(value, out uploadCaptionBounds))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "UploadCaptionBounds");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "UploadValueBounds", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseRectangle(value, out uploadValueBounds))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "UploadValueBounds");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "MeterBounds", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseRectangle(value, out meterBounds))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "MeterBounds");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "SparklineBounds", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseRectangle(value, out sparklineBounds))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "SparklineBounds");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "DrawDynamicRing", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseBoolean(value, out drawDynamicRing))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "DrawDynamicRing");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "DrawCenterArrows", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseBoolean(value, out drawCenterArrows))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "DrawCenterArrows");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "DrawSparkline", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseBoolean(value, out drawSparkline))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "DrawSparkline");
                            return false;
                        }

                        continue;
                    }

                    if (string.Equals(key, "DrawMeterValueSupport", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseBoolean(value, out drawMeterValueSupport))
                        {
                            errorMessage = UiLanguage.Format("Skin.Error.InvalidValue", "Der Wert fuer {0} ist ungueltig.", "DrawMeterValueSupport");
                            return false;
                        }

                        continue;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "skin-definition-read-failed-" + skinDirectoryPath,
                    string.Format("Skin-Definition konnte nicht aus '{0}' gelesen werden.", settingsPath),
                    ex);
                errorMessage = UiLanguage.Get("Skin.Error.IniUnreadable", "skin.ini konnte nicht gelesen werden.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(id))
            {
                errorMessage = UiLanguage.Get("Skin.Error.IdEmpty", "Die Skin-ID in der skin.ini ist leer.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(displayNameFallback))
            {
                displayNameFallback = id;
            }

            if (!string.Equals(displayNameFallback, directoryName, StringComparison.OrdinalIgnoreCase))
            {
                errorMessage = string.Format(
                    "Der Skin-Ordnername '{0}' stimmt nicht mit DisplayNameFallback '{1}' ueberein.",
                    directoryName,
                    displayNameFallback);
                return false;
            }

            if (!IsSupportedSurfaceEffect(surfaceEffect))
            {
                errorMessage = string.Format(
                    "Der SurfaceEffect '{0}' wird nicht unterstuetzt.",
                    surfaceEffect);
                return false;
            }

            return true;
        }

        private static bool TryParseRectangle(string value, out Rectangle? rectangle)
        {
            rectangle = null;
            if (string.IsNullOrWhiteSpace(value))
            {
                return true;
            }

            string[] parts = value.Split(',');
            if (parts.Length != 4)
            {
                return false;
            }

            int x;
            int y;
            int width;
            int height;
            if (!int.TryParse(parts[0].Trim(), out x) ||
                !int.TryParse(parts[1].Trim(), out y) ||
                !int.TryParse(parts[2].Trim(), out width) ||
                !int.TryParse(parts[3].Trim(), out height))
            {
                return false;
            }

            if (width <= 0 || height <= 0)
            {
                return false;
            }

            rectangle = new Rectangle(x, y, width, height);
            return true;
        }

        private static bool TryParseSize(string value, out Size? size)
        {
            size = null;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string[] parts = value.Split(',');
            if (parts.Length != 2)
            {
                return false;
            }

            int width;
            int height;
            if (!int.TryParse(parts[0].Trim(), out width) ||
                !int.TryParse(parts[1].Trim(), out height) ||
                width <= 0 ||
                height <= 0)
            {
                return false;
            }

            size = new Size(width, height);
            return true;
        }

        private static bool TryParseBoolean(string value, out bool result)
        {
            result = false;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string normalized = value.Trim();
            if (string.Equals(normalized, "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "yes", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "1", StringComparison.OrdinalIgnoreCase))
            {
                result = true;
                return true;
            }

            if (string.Equals(normalized, "false", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "no", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "0", StringComparison.OrdinalIgnoreCase))
            {
                result = false;
                return true;
            }

            return false;
        }

        private static bool IsSupportedSurfaceEffect(string surfaceEffect)
        {
            string normalizedSurfaceEffect = string.IsNullOrWhiteSpace(surfaceEffect)
                ? "none"
                : surfaceEffect.Trim();

            for (int i = 0; i < SupportedSurfaceEffects.Length; i++)
            {
                if (string.Equals(
                    SupportedSurfaceEffects[i],
                    normalizedSurfaceEffect,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static List<SkinDeleteTarget> GetDeleteTargets(string normalizedId, PanelSkinDefinition definition)
        {
            List<SkinDeleteTarget> targets = new List<SkinDeleteTarget>();

            try
            {
                string runtimeSkinsDirectoryPath = Path.GetFullPath(GetSkinsDirectoryPath())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string runtimeSkinDirectoryPath = Path.GetFullPath(definition.DirectoryPath)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                if (Directory.Exists(runtimeSkinDirectoryPath))
                {
                    targets.Add(CreateDeleteTarget(runtimeSkinsDirectoryPath, runtimeSkinDirectoryPath, normalizedId));
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "skin-delete-path-normalize-failed-" + normalizedId,
                    string.Format("Skin-Pfad konnte nicht normalisiert werden: '{0}'.", definition.DirectoryPath),
                    ex);
                return null;
            }

            return targets;
        }

        private static SkinDeleteTarget CreateDeleteTarget(string skinsDirectoryPath, string skinDirectoryPath, string normalizedId)
        {
            string fullSkinsDirectoryPath = Path.GetFullPath(skinsDirectoryPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullSkinDirectoryPath = Path.GetFullPath(skinDirectoryPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string comparisonPrefix = fullSkinsDirectoryPath + Path.DirectorySeparatorChar;

            SkinPathPolicy.EnsurePortableSkinPathAllowed(fullSkinsDirectoryPath, "Skin-Basisverzeichnis");
            SkinPathPolicy.EnsurePortableSkinPathAllowed(fullSkinDirectoryPath, "Skin-Verzeichnis");

            if (!fullSkinDirectoryPath.StartsWith(comparisonPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Der Skin liegt ausserhalb des erwarteten Skin-Ordners.");
            }

            string deleteStagingDirectoryPath = Path.Combine(fullSkinsDirectoryPath, DeleteStagingDirectoryName);
            string stagedSkinDirectoryPath = Path.Combine(
                deleteStagingDirectoryPath,
                string.Format(
                    "{0}-{1}",
                    normalizedId,
                    Guid.NewGuid().ToString("N")));

            SkinPathPolicy.EnsurePortableSkinPathAllowed(deleteStagingDirectoryPath, "Skin-Staging-Verzeichnis");
            SkinPathPolicy.EnsurePortableSkinPathAllowed(stagedSkinDirectoryPath, "temporäres Skin-Staging-Verzeichnis");

            if (!Path.GetFullPath(deleteStagingDirectoryPath)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .StartsWith(comparisonPrefix, StringComparison.OrdinalIgnoreCase) ||
                !Path.GetFullPath(stagedSkinDirectoryPath)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .StartsWith(comparisonPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Der Staging-Pfad des Skins liegt ausserhalb des Skin-Ordners.");
            }

            return new SkinDeleteTarget(
                fullSkinsDirectoryPath,
                fullSkinDirectoryPath,
                deleteStagingDirectoryPath,
                stagedSkinDirectoryPath);
        }

        private struct SkinDeleteTarget
        {
            public SkinDeleteTarget(
                string fullSkinsDirectoryPath,
                string fullSkinDirectoryPath,
                string deleteStagingDirectoryPath,
                string stagedSkinDirectoryPath)
            {
                this.FullSkinsDirectoryPath = fullSkinsDirectoryPath;
                this.FullSkinDirectoryPath = fullSkinDirectoryPath;
                this.DeleteStagingDirectoryPath = deleteStagingDirectoryPath;
                this.StagedSkinDirectoryPath = stagedSkinDirectoryPath;
            }

            public readonly string FullSkinsDirectoryPath;
            public readonly string FullSkinDirectoryPath;
            public readonly string DeleteStagingDirectoryPath;
            public readonly string StagedSkinDirectoryPath;
        }
    }
}
