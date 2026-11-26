# Vollaudit TrafficView — TV-AUDIT-001

| Feld | Wert |
|---|---|
| Auftrag | TV-AUDIT-001 — Vollständiges Programmaudit |
| Datum | 2026-11-25 |
| Repository | `F:\001_Coding_Projekte\TrafficView_Moi\TrafficView` (Remote `https://github.com/immerzu/TrafficView.git`) |
| Branch | `main` |
| Ausgangscommit (verifiziert) | `e25673fce75dabaf57a1e18f33deae0a3d7cb6ee` („fix: close MiniSoft/Simple ring segment gaps", 2026-09-07 13:40:13 +0200) |
| Version | 1.4.40 (`src\AssemblyInfo.cs`, `README.md`, `README_EN.md`, `Manual.txt`) |
| Arbeitsbaum vor Audit | sauber (`git status --porcelain` leer), 149 Commits, Tag `v1.4.40` vorhanden |
| Arbeitsbaum nach Audit | sauber; nur dieser Bericht ist neu |
| Methode | 6 parallele, ausschließlich lesende Subagenten mit überschneidungsfreien Bereichen + eigene Nachprüfung + isolierte Laufzeittests gegen `dist\TrafficView.exe` |
| Regelverstoß | keiner: kein Produktcode, keine UI, keine Version, kein Push/Tag/Release verändert |

Marker in diesem Bericht:

- **[V]** = vom Audit-Agenten selbst am Code nachgeprüft (Datei/Zeile gelesen).
- **[M]** = in der isolierten Testumgebung gemessen (Messwert im Bericht).
- **[S]** = Beleg stammt aus einem Subagenten-Bericht, nicht selbst Zeile für Zeile gegengelesen.
- **[Vermutung]** = ausdrücklich nicht belegt.

---

## 1. Ausgangszustand, Struktur und Dateiumfang

### 1.1 Git und Versionskonsistenz

| Prüfpunkt | Ergebnis | Beleg |
|---|---|---|
| HEAD = Vorgabe | ja | `git rev-parse HEAD` → `e25673f…` |
| Branch/Upstream | `main` → `origin/main`, gleicher Commit | `git branch -vv` |
| Arbeitsbaum | sauber, keine untracked Dateien | `git status --porcelain` |
| Tags | `v1.4.40` (und v1.4.33–v1.4.39) vorhanden | `git tag` |
| `AssemblyVersion` / `FileVersion` | `1.4.40.0` | `src\AssemblyInfo.cs:8-9` |
| README-H1 (DE/EN) | `TrafficView 1.4.40` | `README.md:1`, `README_EN.md:1` |
| Manual-Kopf | `TrafficView 1.4.40` | `Manual.txt:1` |
| `csproj` | keine Versionsangabe (nur `TargetFrameworkVersion v4.8.1`) | `TrafficView.csproj:12` |
| Widerspruch | keiner; die inline genannten Beispielversionen (`TrafficView_Portable_1.4.40.zip`, `-Version 1.4.40`) sind ebenfalls aktuell | `README.md:56,59,86,140` |

> Hinweis: Die Versionskonsistenz ist **heute** korrekt, aber nicht **erzwungen** — siehe M-18 (Bump-Version aktualisiert `Manual.txt` und die Inline-Beispiele nicht).

### 1.2 Geprüfter Dateiumfang

| Bereich | Dateien | Zeilen |
|---|---|---|
| `src\*.cs` (vollständig, alle 94 in `csproj` eingetragen) | 94 | 20 085 |
| PowerShell-Skripte (Build, Release, Backup, Bump, Import, Assets) | 8 | 2 433 |
| Tests (`tests\*`) | 5 | 1 413 |
| Konfiguration/Doku (`languages.ini`, `manifest`, `csproj`, `ci.yml`, `Manual.txt`, beide README) | 7 | 923 |
| **Summe gelesen** | **114** | **24 854** |

Nicht vollständig zeilenweise gelesen, aber systematisch per Grep/Struktur geprüft: `dist\`, `DisplayModeAssets\`, `DisplayModeAssetSources\`, `Skins\` (leer), `.github\`, `docs\`.

### 1.3 Projektstruktur (Ist-Zustand)

- `TrafficPopupForm` ist auf 51 Partial-Dateien aufgeteilt, `TrafficViewContext` auf 8. Beide Klassen zusammen halten den Löwenanteil der Logik.
- Größte Einheiten: `MonitorSettings.cs` (73 KB), `CalibrationForm.cs` (65 KB), `TrafficUsageLog.cs` (53 KB), `UsageSummaryForm.cs` (47 KB), `PanelSkinCatalog.cs` (47 KB).
- 6 Timer (`RefreshTimer`, `AnimationTimer`, `TopMostGuardTimer`, `TaskbarMonitorTimer`, `ManualDragMoveTimer`, `CalibrationTimer`) und 1 `NotifyIcon`.
- Kein Netzwerkzugriff nach außen: Grep nach `HttpClient|WebClient|WebRequest|Socket(|TcpClient|Dns.` in `src\*.cs` → **0 Treffer**. Keine Telemetrie.

---

## 2. Prüfmatrix (alle 14 Prüfbereiche)

| # | Prüfbereich | Status | Kernaussage |
|---|---|---|---|
| 1 | Git-Zustand, Struktur, Version, Doku | **vollständig geprüft** | Commit/Version konsistent, Doku vollständig, `Skins\` leer |
| 2 | Architektur, Verantwortlichkeiten, Abhängigkeiten, Duplikate, Altlasten | **vollständig geprüft** | sehr feine Partials; messbare Duplikate: zwei CSV-Escapes, zwei `skin.ini`-Parser, toter Code in 7 Bereichen |
| 3 | Netzwerkdatenerfassung, Überläufe, Adapterwechsel, Messgenauigkeit, Kalibrierung | **vollständig geprüft** | Überlauf/Division abgesichert; Quellen-Mix und Hysterese-Lücke offen |
| 4 | Verbrauchserfassung, Integrität, Archivierung, Schreibfehler, Doppelbuchungen, CSV | **vollständig geprüft + Laufzeittest** | Roundtrip/Rotation/Kompression/Sättigung korrekt; Flush nicht idempotent, Puffer unbegrenzt (gemessen) |
| 5 | Einstellungen, Speicherung, Wiederherstellung, Portable-Modus | **vollständig geprüft + Laufzeittest** | atomar gespeichert; Clamp-Lücke beim Laden und 0→10-Transparenz (gemessen) |
| 6 | UI, Rendering, Animation, Skalierung, DPI, Mehrmonitor | **vollständig geprüft** | DPI-Kette sauber, aber Layout wird bei Skin-/Moduswechsel nicht neu berechnet; einige Per-Frame-Allokationen |
| 7 | Taskleiste, Win32-Interop, Positionierung, Fokus, Z-Order | **vollständig geprüft** | Interop-Strukturen korrekt, Handle-Paarung sauber; Drag-Commit unerreichbar, Abtastung primärscreen-fixiert |
| 8 | Timer, Nebenläufigkeit, Fehlerbehandlung, Ressourcen, Lecks | **vollständig geprüft** | Timer-Dispose-Matrix vollständig, Thread-Affinität korrekt; `lastMaintenanceUtc` ohne Lock |
| 9 | CPU-, RAM-, GDI-, Datenträgerlast, Langzeitstabilität | **strukturell geprüft, nicht langzeitgemessen** | Lastpfade identifiziert; GDI-Leak-Verdacht **widerlegt** (gemessen); 15-s-Maintenance als Hauptlastrisiko |
| 10 | Sicherheit, Datenschutz, Pfade, Eingabevalidierung, Abhängigkeiten | **vollständig geprüft** | keine Netzwerk-/Geheimnisprobleme; Skin-`Id`-Traversal (non-portable), Zip-/Restore-Risiken, CSV-Injection |
| 11 | Mehrsprachigkeit, Bedienbarkeit, Barrierefreiheit | **vollständig geprüft + Laufzeittest** | 2 Schlüssel fehlen, Skin-Fehlertexte hart deutsch, INI-Parser bricht bei Section-Kommentar (gemessen), 0 Accessibility-Attribute |
| 12 | Build-, Backup-, Restore-, Release-Skripte, GitHub-CI | **vollständig geprüft** | Build-Backup-Kaskade und Release-ohne-Exitcode-Prüfung sind die zwei harten Punkte; CI läuft, prüft aber wenig |
| 13 | Testabdeckung, fehlende Regressionstests, Aussagekraft | **vollständig geprüft** | 21 Smoke-Tests mit echten Assertions; UI/Taskbar/Netzwerk/i18n ungetestet; ein Test dupliziert Build-Logik |
| 14 | 14 dokumentierte Altbefunde erneut prüfen | **vollständig geprüft** | 2 behoben, 1 teilweise, 11 offen (Tabelle in §5) |

Nicht prüfbar bzw. nicht geprüft (Begründung in §9): echte Mehrmonitor-/Autohide-Hardwarekonstellationen, Langzeitlast über Stunden, Verhalten bei Netzlaufwerk/Cloud-Sync, visuelle Abnahme auf 125/150/200 %, GitHub-Actions-Lauf (lokal kein Runner).

---

## 3. Befunde

Legende Schweregrad: **Hoch** = Funktion für alle Nutzer defekt / Datenverlust mit realistischer Vorbedingung / App praktisch unbedienbar. **Mittel** = Funktion unter Bedingungen defekt, Datenintegrität oder Sicherheit gefährdet, deutliche Ressourcenlast. **Niedrig** = kosmetisch, latent, toter Code, kleine Ineffizienz.

### 3.1 Kritisch

**Keine.** Kein Befund erfüllt die Kritisch-Kriterien (Ausfall oder Datenverlust ohne Vorbedingung, ausnutzbare Codeausführung, kompromittierbare Geheimnisse). Die schwersten Punkte sind Funktionsausfälle und Datenverlust **nach** einer Fehlerbedingung (fehlgeschlagener Build, gesperrte Datei) und stehen deshalb unter „Hoch".

---

### 3.2 Hoch

#### H-01 — Ziehen des Overlays committet die Position nicht; zwei dokumentierte Funktionen sind tot
**Datei:** `src\TrafficPopupForm.InputDrag.cs:144-183`, `:203-213` **[V]**

```csharp
            if (e.Button == GetOverlayMenuMouseButton())        // 146
            {
                bool shouldShowMenu = !this.dragMoved && ...;
                this.ResetOverlayDragState();
                if (shouldShowMenu) { this.OnOverlayMenuRequested(); }
                return;                                          // 156
            }

            if (e.Button == GetOverlayDragMouseButton())         // 159
            {
                ...
                this.TryToggleTaskbarSectionModeFromLeftDrag();  // 169
                ...
                this.OnOverlayLocationCommitted();               // 180
            }
```
```csharp
        private static MouseButtons GetOverlayMenuMouseButton()
        {
            return SystemInformation.MouseButtonsSwapped ? MouseButtons.Right : MouseButtons.Left;  // 205-207
        }

        private static MouseButtons GetOverlayDragMouseButton()
        {
            return MouseButtons.Left;                                                               // 212
        }
```
- **Ursache:** Bei Rechtshänder-Einstellung sind „Menü-Taste" und „Zieh-Taste" beide `Left`. Das linke `MouseUp` läuft immer in den Menü-Zweig, der mit `return` endet. Der Commit-Zweig ist nur bei gespiegelten Maustasten (`MouseButtonsSwapped == true`) erreichbar.
- **Auswirkung:** (a) `PopupForm_OverlayLocationCommitted` wird nach einem Ziehen nicht ausgelöst → sofortiges Speichern der Position und `TryGetAutomaticTaskbarIntegrationStateChange` (automatische Taskleisten-Integration beim Ablegen auf der Taskleiste) entfallen; (b) `TryToggleTaskbarSectionModeFromLeftDrag` (`TaskbarRefreshState.cs:84-152`) hat damit **keinen** erreichbaren Aufrufer mehr — die in `README.md` beschriebene Funktion „weiteres Ziehen nach links wechselt zwischen beide Teile / nur rechts" ist wirkungslos. Die Position geht beim normalen Beenden nicht verloren, weil `PersistSettingsOnExit` sie nachzieht (`TrafficViewContext.cs:252-258`).
- **Nachweis:** Kontrollfluss oben; `grep OnOverlayLocationCommitted` → nur `InputDrag.cs:180` aus der Mauslogik; `grep TryToggleTaskbarSectionModeFromLeftDrag` → nur `InputDrag.cs:169`.
- **Status 2026-11-25:** **behoben** durch TV-FIX-005 (siehe §19) — die Entscheidung liegt jetzt in `OverlayMouseUpPolicy`: Klick → Menü, abgeschlossenes Ziehen → Commit, unabhängig von der Maustastenbelegung.
- **Vorschlag:** Reihenfolge umdrehen (zuerst `leftMousePressed`/`dragMoved` prüfen, Menü nur wenn nicht gezogen) oder die Menü-Taste auf `Right` festlegen. Regressionstest über eine extrahierte Zustandslogik.

#### H-02 — Fehlgeschlagener Build kann Nutzereinstellungen und Verbrauchsdaten dauerhaft zerstören
**Datei:** `build.ps1:648-659`, `:671-699`, `:814-826` **[V]**

```powershell
foreach ($target in $buildBackupTargets) {
    $backupPath = $target + ".build_backup"
    if (Test-Path $backupPath) {
        if (Test-Path $target) {
            Write-Host "[Warnung] Backup und Original existieren: $target"      # 652
        }
        else { Copy-Item -LiteralPath $backupPath -Destination $target -Force } # 656
    }
}
...
Copy-Item -LiteralPath $settingsOutputFile -Destination ($settingsOutputFile + ".build_backup") -Force  # 672
Remove-Item -LiteralPath $settingsOutputFile -Force                                                    # 673
...
Restore-TextFileIfAvailable -Path $settingsOutputFile ...        # 814  (nur bei Erfolg erreicht)
Remove-Item -LiteralPath ($settingsOutputFile + ".build_backup") -Force -ErrorAction SilentlyContinue    # 821
```
- **Ursache:** Die Dateien werden **vor** dem Kompilieren weggeschoben (671-699) und erst **nach** allen Kopierschritten zurückgeschrieben (814-819). Bricht der Build vorher ab (Compile-Fehler wirft bei `:785`), bleiben nur die `.build_backup`-Kopien. Wird die App danach gestartet, entsteht eine neue, leere `TrafficView.settings.ini`; der nächste Build trifft „Backup + Original", warnt nur — und überschreibt in `:672` das **alte** Backup mit der neuen Datei.
- **Auswirkung:** Nach zwei fehlgeschlagenen Builds sind Einstellungen und Verbrauchsdaten unwiederbringlich ersetzt. Der Pfad ist auf dieser Maschine bereits eingetreten: der Testlauf protokollierte `[Wiederherstellung] … TrafficView.settings.ini aus .build_backup` **und** `[Warnung] Backup und Original existieren`.
- **Nachweis:** Codepfad 671 → 785 → 814; Aufräumen der Backups ausschließlich in 821-826 (Erfolgsfall).
- **Vorschlag:** `try/finally` um den gesamten Build, Restore im `finally`; vorhandenes Backup niemals mit `-Force` überschreiben, solange das Original fehlt.
- **Status 2026-11-25:** **behoben** durch TV-FIX-001 (siehe §12) — der Build fasst Nutzerdaten überhaupt nicht mehr an; der Fehlerpfad ist damit konstruktiv beseitigt statt nur abgesichert.

#### H-03 — Bei Schreibfehlern blockiert der Verbrauchs-Flush jede Sekunde ~0,5 s auf dem UI-Thread und der Puffer wächst unbegrenzt
**Datei:** `src\TrafficUsageLog.cs:108-152`, `src\FileRetry.cs:9-14,57`, `src\TrafficViewContext.Popup.cs:116-124` **[V][M]**

```csharp
        public bool FlushPending()
        {
            this.RunMaintenanceIfNeeded();
            ...
                linesToWrite = new List<string>(this.pendingLines);
                this.pendingLines.Clear();
            ...
            catch (Exception ex)
            {
                lock (this.syncRoot) { this.pendingLines.InsertRange(0, linesToWrite); }   // 141-144
```
```csharp
        private static readonly int[] DelaysMilliseconds = new int[] { 50, 150, 300 };    // 9-14
                    Thread.Sleep(DelaysMilliseconds[attempt]);                            // 57
```
- **Ursache:** `lastTrafficUsageFlushUtc` wird nur bei Erfolg gesetzt; bei dauerhaftem Schreibfehler bleibt „Pending ≥ 8 oder 15 s überschritten" wahr → Flush-Versuch bei **jedem** 1-s-Tick. Jeder Versuch durchläuft `FileRetry` mit 50+150+300 ms `Thread.Sleep` (synchron, UI-Thread). `pendingLines` hat keine Obergrenze.
- **Auswirkung:** Bei gesperrtem/vollem Datenträger ist die App ~0,5 s pro Sekunde blockiert (praktisch unbedienbar), der Puffer wächst mit jeder Messung weiter (1 Hz ⇒ ~86 400 Zeilen/Tag, ~55-90 B/Zeile ⇒ mehrere MB/Tag).
- **Messung [M]:** `Verbrauch.txt` exklusiv gesperrt, 5 Sätze im Puffer → `FlushPending()` = **False nach 543 ms**, Pending danach **5**. Zweiter Lauf mit 2 000 Sätzen: **526 ms**, Pending **2 000**.
- **Vorschlag:** Schreibversuche aus dem UI-Thread nehmen (Worker + Queue), Backoff statt 1-s-Retry, Pufferobergrenze mit Sampling/Aggregation.
- **Status 2026-11-25:** **behoben** durch TV-FIX-003 (siehe §14) — Speicherung läuft in einem einzelnen Hintergrundauftrag, der Messpfad enthält keinen Dateizugriff mehr; Wiederholungen sind zeitlich begrenzt (5-60 s Backoff), ausstehende Zeilen bleiben erhalten.

#### H-04 — Maintenance liest ab 2 MB Dateigröße alle 15 s die komplette Verbrauchsdatei auf dem UI-Thread
**Datei:** `src\TrafficUsageLog.cs:61`, `:131-136`, `:442-448`, `:477-490`, `:893-897` **[V]**

```csharp
        private const long MaxActiveUsageFileBytes = 2L * 1024L * 1024L;   // 61
...
                if (IsActiveUsageFileTooLarge(path)) { this.ForceMaintenanceSoon(); }   // 131-134
...
            if (this.lastMaintenanceUtc != DateTime.MinValue &&
                (nowUtc - this.lastMaintenanceUtc).TotalHours < 12D) { return; }        // 480-484
...
            DateTime currentMonthStart = new DateTime(nowLocal.Year, nowLocal.Month, 1);
            return currentMonthStart.AddDays(-7);                                       // 895-896
```
- **Ursache:** Nach jedem Append wird die Größe geprüft; >2 MB setzt `lastMaintenanceUtc = MinValue` und hebelt damit das 12-h-Gate aus. Rotation kann die Datei aber nicht verkleinern, solange alle Zeilen innerhalb der Retention (Monatsanfang − 7 Tage) liegen. Ergebnis: vollständiges `File.ReadLines` + `TryParseRecord` **jeder** Zeile im 15-s-Flush-Takt.
- **Auswirkung:** Bei Dauerlast entsteht die 2-MB-Grenze nach wenigen Stunden; danach steigt der UI-Thread-Aufwand mit der Dateigröße (bei 50 MB ~alle 15 s ein vollständiger Parse). Zusätzlich wächst `GetSummaries` (Verbrauchsfenster) linear mit allen Archiven.
- **Nachweis:** Codepfad oben; `ForceMaintenanceSoon` (`:442-448`) setzt das Gate zurück; Retention erklärt, warum keine Archivierung stattfindet.
- **Vorschlag:** Tagesaggregat statt Sekundenzeilen (oder Aggregation beim Flush), Rotation nach Größe unabhängig von der Retention, Maintenance in den Hintergrund.
- **Status 2026-11-25:** **behoben** — TV-FIX-003 hat die Maintenance in den Hintergrundauftrag verlagert, TV-FIX-004 hat den vollständigen Datei-Parse alle 15 s beseitigt (siehe §18): Wartungsbedarf wird jetzt über eine Zustandsprüfung der ersten Zeile und die Dateigröße erkannt, vollständige Analysen laufen nur noch bei tatsächlichem Bedarf im 12-h-Takt.

#### H-05 — Release-Skript ignoriert den Exit-Code von Build und Asset-Erzeugung
**Datei:** `Create-PortableRelease.ps1:391-393` **[V]**

```powershell
    & powershell -NoProfile -ExecutionPolicy Bypass -File $buildAssetsScript
    & powershell -NoProfile -ExecutionPolicy Bypass -File $buildScript
```
- **Ursache:** `$LASTEXITCODE` wird im gesamten Skript nur einmal ausgewertet (`:154`, `git`). `$ErrorActionPreference = "Stop"` greift bei Kindprozessen nicht.
- **Auswirkung:** Schlägt der Build fehl, läuft das Release mit dem **alten** `dist\TrafficView.exe` weiter. `Assert-ReleaseExeVersion` (`:446`) fängt das nur, wenn die Version erhöht wurde — bei gleicher Version entsteht ein „aktuelles" ZIP mit altem Code, ohne dass Tests liefen.
- **Nachweis:** `grep LASTEXITCODE` → nur `Create-PortableRelease.ps1:154`, `portable-release.ps1:125`, `build.ps1:785`.
- **Vorschlag:** Nach beiden Aufrufen `if ($LASTEXITCODE -ne 0) { throw … }`; zusätzlich `Assert-ReleaseExeVersion` immer gegen den Build-Zeitstempel prüfen.
- **Status 2026-11-25:** **behoben** durch TV-FIX-002 (siehe §13) — beide Aufrufe laufen jetzt über `Invoke-RequiredBuildStep`, das den Exit-Code unmittelbar prüft und den Lauf vor jeder Änderung am Ausgabeordner abbricht.

---

### 3.3 Mittel

#### M-01 — Transparenz 0 % wird als 10 % gespeichert
**Datei:** `src\MonitorSettings.cs:1541` (Vergleich `:1571-1574`, Slider `DialogForms.cs:286-291`) **[V][M]**
```csharp
                ClampInt(this.TransparencyPercent, 10, 100),      // 1541
...
            return Math.Max(0, Math.Min(100, transparencyPercent));   // 1573
```
Slider und Konstruktor erlauben 0–100, der Speicherpfad klemmt auf 10–100. **Messung:** Einstellung 0 → `Save()` → INI `TransparencyPercent=10` → `Load()` = 10. Auswirkung: voll deckende Anzeige ist nicht dauerhaft einstellbar; nach Neustart 10 % durchsichtig. Vorschlag: Untergrenze auf 0.
**Status 2026-11-25:** **behoben** durch TV-GROSS-001/C — `CreateNormalizedForSave` nutzt `ClampTransparencyPercent` (0–100). Nachweis: `TestMonitorSettingsSaveReportsFailureAndKeepsZeroTransparency` (0 % über Save/Load).

#### M-02 — Transparenz-Dialog speichert sofort; „Abbrechen" ist wirkungslos
**Datei:** `src\DialogForms.cs:388-392`, `:403-410`, `src\TrafficViewContext.Settings.cs:39-45` **[V]**
Der Vorschau-Callback ist `ApplyTransparencySetting`, der `settings.Save()` aufruft; er wird bereits im Konstruktor und bei jeder Reglerbewegung ausgelöst. `CancelButton` (`:382`) stellt nichts wieder her. Auswirkung: Abbruch ändert nichts, jede Reglerbewegung schreibt `TrafficView.settings.ini` **und** `…ini_` (2 Dateien pro Tick), Öffnen ohne Änderung schreibt ebenfalls. Vorschlag: Vorschau nur im Speicher, Persistenz erst bei „Speichern".
**Status 2026-11-25:** **behoben** durch TV-GROSS-001/C — der Dialog bekommt `PreviewTransparencySetting` (nur im Speicher); erst `DialogResult.OK` ruft `ApplyTransparencySetting` mit Persistenz, Abbrechen stellt den Ausgangswert wieder her.

#### M-03 — Kalibrierung meldet Erfolg, obwohl das Speichern fehlgeschlagen ist
**Datei:** `src\CalibrationForm.cs:617-631`, `src\MonitorSettings.cs:513-534` **[V]**
`MonitorSettings.Save()` fängt alle Schreibfehler und kehrt normal zurück; der `catch` im Dialog ist damit unerreichbar. Bei schreibgeschütztem Ordner erscheint „Internetverbindung gespeichert: …" und der Dialog schließt. Auswirkung: stiller Verlust der Kalibrierung. Vorschlag: `bool Save()` zurückgeben und auswerten.
**Status 2026-11-25:** **behoben** durch TV-GROSS-001/E — `Save()` liefert `bool`; `SaveAdapterButton_Click` wirft bei `false` in den vorhandenen Fehlerpfad.

#### M-04 — Kalibrierungsdialog fixiert seine Größe an vier Beispieltexten; längere Statusmeldungen laufen heraus
**Datei:** `src\CalibrationForm.cs:1169-1189`, `:494-506`, `:342-344`, `:944-946` **[S]**
Bemessen wird gegen vier Beispieltexte, danach `MaximumSize = fixedSize`, `AutoScroll = false`. `Calibration.CloseHint*` und `Calibration.CompletedWithoutUsefulTrafficStatus` (länger, fehlt zudem in der INI, siehe M-10) sind nicht enthalten. Auswirkung: umgebrochener, abgeschnittener Statustext ohne Scrollmöglichkeit. Vorschlag: alle realen Texte bemessen oder Statuslabel mehrzeilig mit fester Höhenreserve.
**Status 2026-11-25:** **behoben** durch TV-GROSS-001/E — die Bemessung nimmt zusätzlich `CompletedWithoutUsefulTrafficStatus`, beide `CloseHint`-Texte und `SaveAdapterFailed` auf; der Statuslabel bleibt mehrzeilig (`MaximumSize` = Umbruchbreite).

#### M-05 — Skin-Fehlermeldungen sind hart deutsch (alle Sprachen betroffen)
**Datei:** `src\PanelSkinCatalog.cs:133-148, 231-265, 861-1012, 1172`; Anzeige `TrafficViewContext.Skins.cs:134-141` **[S]**
Meldungen wie „Der Standardskin kann nicht geloescht werden." gehen ohne `UiLanguage` in eine MessageBox. Auswirkung: EN/RU/ZH-Nutzer sehen deutsche Texte mit „ae/oe/ue". Vorschlag: Sprachschlüssel ergänzen.

#### M-06 — Zählerquellen-Mix (GetIfEntry2 ↔ IPv4-Fallback) kann eine dauerhafte Überzählung buchen
**Datei:** `src\NetworkSnapshot.cs:591-607` **[V]**
```csharp
            if (TryReadInterfaceOctetStatistics(networkInterface, out bytesReceived, out bytesSent)) { return true; }
...
                IPv4InterfaceStatistics statistics = networkInterface.GetIPv4Statistics();
                bytesReceived = statistics.BytesReceived;
```
Primärquelle (alle Protokolle) und Fallback (nur IPv4) sind nicht gleichwertig; im Snapshot steht kein Quellenmarker. Fällt die Primärquelle für ein Sample aus, entsteht beim nächsten Primär-Sample ein Sprung in Höhe des Quellenversatzes — die Rate wird als echte Rate behandelt und **gebucht**. Auswirkung: dauerhafte Überzählung im Verbrauch, einmalige Riesen-Spitze in der Anzeige. Vorschlag: Quellenwechsel als Baseline-Reset behandeln (Marker im Snapshot).

#### M-07 — Adapterwechsel-Erkennung der Baseline-Policy nutzt den Anzeigenamen
**Datei:** `src\TrafficPopupForm.Monitoring.cs:243-246` **[V]**
```csharp
        private static string CreateTrafficSnapshotAdapterKey(NetworkSnapshot snapshot)
        {
            return snapshot.DisplayName ?? string.Empty;
        }
```
Der Verbrauchs-Log nutzt dagegen die stabile `NetworkInterface.Id` (`NetworkSnapshot.ResolveAdapterKey`, `:244-267`; im Test als GUID bestätigt **[M]**). Windows vergibt freigewordene Verbindungsnamen erneut. Auswirkung: Adapterwechsel bleibt unerkannt → Fehlspitze oder stiller Reset. Vorschlag: `Id`/LUID auch hier verwenden.

#### M-08 — Hysterese-Lücke: fällt der bestätigte Adapter für ein Sample heraus, wird sofort gewechselt
**Datei:** `src\NetworkSnapshot.cs:451-487` **[V]**
Das 3-Sample-Bestätigungsfenster gilt nur, solange der bestätigte Adapter noch Kandidat ist; andernfalls greift direkt `confirmedAutomaticAdapterKey = selectedKey` (`:485`). Auswirkung: WLAN-Roaming/Reconnect pendelt ohne Bestätigung, jeder Wechsel setzt die Baseline zurück (Intervall-Bytes gehen verloren). Vorschlag: Bestätigungsfenster auch für den „Verschwinde"-Fall.

#### M-09 — Verbrauchsfenster-Export ist nicht atomar und kann die aktive Verbrauchsdatei überschreiben
**Datei:** `src\TrafficViewContext.Usage.cs:86-93` **[V][M]**
```csharp
                Directory.CreateDirectory(directoryPath);
                using (StreamWriter writer = new StreamWriter(targetPath, false, new System.Text.UTF8Encoding(true)))
```
Kein Temp+Replace, kein `FileRetry`, keine Kollisionsprüfung — obwohl `TrafficUsageLog.ExportCsv` genau diese Prüfungen enthält (`:292-302`), aber **nur von Tests** aufgerufen wird. Auswirkung: (a) Abbruch hinterlässt eine abgeschnittene CSV; (b) Ziel `Verbrauch.txt` (Dialog startet im Datenordner) überschreibt den laufenden Monat. Vorschlag: den abgesicherten Export verdrahten.
**Status 2026-11-25:** **behoben** durch TV-GROSS-001/C — der Fenster-Export prüft `TrafficUsageLog.IsInternalUsagePath` und schreibt über `TrafficUsageLog.WriteLinesAtomically` (Temp + Replace). Nachweis: `TestTrafficUsageExportTargetProtectionAndAtomicWrite`.

#### M-10 — Zwei verwendete Sprachschlüssel fehlen in allen vier Abschnitten
**Datei:** `src\CalibrationForm.cs:944-946` (`Calibration.CompletedWithoutUsefulTrafficStatus`), `src\TrafficViewContext.Popup.cs:440` (`Menu.About`) **[V][M]**
`grep` in `TrafficView.languages.ini` → **0 Treffer** für beide. Auswirkung: EN/RU/ZH sehen an diesen Stellen deutschen Text. Vorschlag: Schlüssel ergänzen (4 Sprachen).

#### M-11 — UI-Thread-Dauerlast durch Taskleisten-Abtastung (2 × Bildschirmabgriff + Pixel-Scan alle 350 ms)
**Datei:** `src\TrafficPopupForm.TaskbarVisualOccupancy.cs:47-68`, `:102-120`; `src\TrafficPopupForm.Constants.cs:41` **[V][S]**
`TaskbarMonitorIntervalMs = 350`; pro Snapshot ein `CopyFromScreen` der Taskleiste und ein `GetPixel`-Scan über die mittleren 5/7 der Höhe (bei 1920×48 ≈ 69 000 Aufrufe), zusätzlich `EnumWindows`/`EnumChildWindows`. Auswirkung: dauerhafte Last auf dem UI-Thread auch im Leerlauf; Ruckeln bei der 140-ms-Animation. **Die Größenordnung ist eine Schätzung [S], nicht gemessen.** Vorschlag: `LockBits`, Scanrate senken, bei stabilem Zustand aussetzen.

#### M-12 — Taskleisten-Abtastung ist auf den Primärbildschirm festgelegt
**Datei:** `src\TrafficPopupForm.TaskbarVisualOccupancy.cs:47`, `src\TrafficPopupForm.TaskbarEnvironmentTheme.cs:29` **[V]**
```csharp
            Rectangle sampleBounds = Rectangle.Intersect(taskbarBounds, Screen.PrimaryScreen.Bounds);
```
Der Aufrufer kennt den echten Taskleisten-Monitor, übergibt ihn aber nicht. Auswirkung: Taskleiste auf einem Zweitmonitor ⇒ Schnitt leer ⇒ Farbsampling fällt auf die DWM-Akzentfarbe zurück, visuelle Belegungserkennung ist aus. Vorschlag: `snapshot.ScreenBounds` durchreichen.

#### M-13 — Unterbrochener Maus-Capture friert die Anzeige dauerhaft ein
**Datei:** `src\TrafficPopupForm.InputDrag.cs:185-201` **[V][S]**
`leftMousePressed` wird ausschließlich in `Control_MouseUp` zurückgesetzt; es gibt keinen `MouseCaptureChanged`/`WM_CANCELMODE`-Handler. Escape während des Ziehens, Alt-Tab oder Fokusverlust verhindern das MouseUp → `IsOverlayDragInProgress()` bleibt wahr (`TaskbarFocus.cs:152`), Refresh-, Animations- und Taskbar-Timer kehren sofort zurück (`Monitoring.cs:17-20,32-35`, `Taskbar.cs:43-46`). Auswirkung: Anzeige steht still, bis der Nutzer erneut klickt. Vorschlag: Capture-Verlust behandeln.
**Status 2026-11-25:** **behoben** durch TV-FIX-005 (§19): `MouseCaptureChanged` schließt einen unterbrochenen Ziehvorgang ab (Position übernehmen, kein Menü) und setzt den Zustand zurück.

#### M-14 — Modaler „Kein Platz"-Dialog im automatischen Timer-Pfad, Text hart deutsch
**Datei:** `src\TrafficPopupForm.TaskbarWindowState.cs:111-145`, Cooldown `Constants.cs:55` **[V]**
```csharp
                MessageBox.Show("Kein Platz auf der Taskleiste", "TrafficView", ...);   // 130-134
```
Aufruf aus dem 350-ms-Monitor (`Taskbar.cs:224`) und dem Fokus-Refresh (`TaskbarFocus.cs:133`), ohne Owner. Cooldown 1800 ms, `taskbarNoSpaceMessageShown` wird bei jedem erfolgreichen Platzieren zurückgesetzt (`Taskbar.cs:229`). Auswirkung: wiederkehrender, blockierender Dialog ohne Nutzeraktion; nicht lokalisiert. Vorschlag: Balloon/NotifyIcon-Hinweis statt MessageBox, Sprachschlüssel.

#### M-15 — Maximierte Fenster werden als Vollbild gewertet, das Taskleisten-Overlay verschwindet
**Datei:** `src\TrafficPopupForm.TaskbarEnvironment.cs:29-38` **[S]**
`GetWindowRect` eines maximierten Fensters deckt den Bildschirm inkl. Taskleistenbereich ab; die Toleranz beträgt 2 px. Auswirkung: Sobald ein maximiertes Fenster vorn ist, blendet sich das integrierte Overlay aus, obwohl die Taskleiste sichtbar bleibt. Vorschlag: `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` oder Vergleich mit `MonitorFromWindow`+Vollbild-Style.

#### M-16 — Skin-`Id` wird nicht validiert → Pfad-Traversal beim Löschen (nur Nicht-Portable-Modus)
**Datei:** `src\PanelSkinCatalog.cs:829-836`, `:1175-1184`, `src\SkinPathPolicy.cs:9-12` **[S]**
`Id` aus `skin.ini` wird ungefiltert in `Path.Combine` verwendet; die Pfadprüfung kehrt im Nicht-Portable-Modus sofort zurück. Auswirkung: Ein Skin mit `Id=..\..\x` verschiebt/löscht Ordner außerhalb von `Skins\`. Vorbedingung: Schreibzugriff auf `Skins\` und eine dort platzierte `skin.ini`. Vorschlag: `Id` auf `[A-Za-z0-9_-]` beschränken, Pfadprüfung immer aktiv.

#### M-17 — Skin-PNGs werden vollständig dekodiert, bevor die Abmessungen geprüft werden
**Datei:** `src\PanelSkinCatalog.cs:313-328` **[S]**
`new Bitmap(assetPath)` vor der Dimensionsprüfung; Dateigröße ist auf 2 MiB begrenzt. Auswirkung: Ein präpariertes PNG mit extremen Abmessungen erzeugt einen RAM-Peak >1 GB, bevor die Prüfung greift (Hänger/`OutOfMemoryException` beim Katalog-Laden). Vorschlag: Header lesen (PNG-IHDR) und vor dem Dekodieren prüfen.

#### M-18 — `Bump-Version` lässt `Manual.txt` und die Inline-Versionsbeispiele zurück
**Datei:** `Bump-Version.ps1:15-17`, `:50-64`; betroffen `Manual.txt:1`, `README.md:56,59,86,140`, `README_EN.md:74,77,84` **[V]**
Aktualisiert werden nur die H1-Zeilen beider READMEs und `AssemblyInfo.cs`. Auswirkung: Nach dem nächsten Bump liefert das Release ein Handbuch und Anleitungen mit alter Version; `Assert-ReleaseVersionMatchesAssembly` prüft nur README↔Assembly und bleibt grün. Vorschlag: Manual-Kopf und Inline-Beispiele mit ersetzen (oder aus einer Quelle generieren).
**Status 2026-11-25:** **behoben** durch TV-P-02 — `Bump-Version.ps1` liest die aktuelle Version aus `AssemblyInfo.cs` und aktualisiert README/README_EN (H1, `TrafficView_Portable_*`, `-Version *`), `Manual.txt`, `AssemblyInfo.cs` sowie die Verteilkopien in `dist`, schreibt UTF-8 ohne BOM-Verlust und ist transaktional (Rollback bei Fehler).

#### M-19 — Einstellungen werden ohne jede Rückmeldung nicht gespeichert
**Datei:** `src\MonitorSettings.cs:513-534`; Aufrufer `TrafficViewContext.Settings.cs:42,79,106,128,137,184,207,238,254` **[S]**
`Save()` ist `void` und schluckt Fehler. Auswirkung: Bei schreibgeschütztem Ordner/vollem Datenträger ändert sich die UI sichtbar, nach Neustart ist alles zurück — nur die Logdatei weiß davon. Vorschlag: Ergebnis zurückgeben, einmalig sichtbar warnen.
**Status 2026-11-25:** **behoben** durch TV-GROSS-001/C — `Save()` liefert `bool`; `TrafficViewContext.PersistSettings()` ersetzt alle Aufrufe und zeigt beim ersten Fehler einen einmaligen Hinweis. Nachweis: Test mit gesperrter Einstellungsdatei.

#### M-20 — Diagnose-ZIP kann beliebige Zieldateien ersetzen (auch Verbrauch/Einstellungen)
**Datei:** `src\DiagnosticsExport.cs:60-66` **[S]**
Kein `EnsurePortablePathAllowed`, keine Kollisionsprüfung; `File.Replace` ersetzt hart. Auswirkung: Ziel `Verbrauch.txt` oder `TrafficView.settings.ini` → Datei ist danach ein ZIP. Vorschlag: gleiche Schutzprüfung wie im Verbrauchs-Export.
**Status 2026-11-25:** **behoben** durch TV-GROSS-001/D — `DiagnosticsExport.IsProtectedTargetPath` prüft Verbrauch, Rettungsdateien, komprimierte Archive und Einstellungen samt Sicherung; `WriteZip` wirft, der Dialog blockiert beide Zielzweige. Nachweis: `TestDiagnosticsExportProtectsInternalFiles`.

#### M-21 — Release-Pfad kann private `.build_backup`-Kopien in das Portable-ZIP packen
**Datei:** `portable-release.ps1:213-238`; Erzeugung `build.ps1:649` **[S]**
Die Ausschlussmuster (`*.backup`, `*.bak`) treffen `*.build_backup` nicht; `Test-PortableStage` prüft nur exakte Dateinamen. Auswirkung: Nach einem abgebrochenen Build landen Kopien von Einstellungen/Verbrauchsdaten im Release — Verstoß gegen die Projektvorgabe. Vorschlag: Muster `*.build_backup` ergänzen und ZIP-Inhalt nachprüfen.
**Status 2026-11-25:** **behoben** durch TV-P-01/TV-P-02 — der Build erzeugt keine `.build_backup`-Dateien mehr; zusätzlich filtern beide Release-Skripte `*.build_backup`, `*.meta` und `Verbrauch.notgespeichert*` und prüfen den ZIP-Inhalt.

#### M-22 — Restore überschreibt Nutzerdaten ohne Sicherung des Vorzustands
**Datei:** `Backup-UserData.ps1:231-265` **[S]**
Die aktuelle Datei wird nur als temporäre `.restore.bak` weggelegt und bei Erfolg im `finally` gelöscht; keine Rückfrage. Auswirkung: Ein versehentlich gewähltes altes Backup vernichtet die aktuellen Verbrauchsdaten endgültig. Vorschlag: Vorher Sicherung anlegen, Restore bestätigen lassen.
**Status 2026-11-25:** **behoben** durch TV-P-01 — vor jeder Wiederherstellung wird der komplette vorherige Stand als eigene Sicherung (`*_vor-restore`) mit Manifest angelegt; ein Abbruch rollt bereits ersetzte Dateien daraus zurück.

#### M-23 — Code-Backup-Restore löscht das Zielverzeichnis rekursiv nach einer einzigen Bestätigung
**Datei:** `Backup-CodeRepository.ps1:325-339` **[S]**
`Remove-Item -Recurse -Force` auf einen frei eingegebenen Pfad, ohne Umbenennen/Sicherung. Auswirkung: Ein Tippfehler im Zielpfad löscht fremde Verzeichnisse unwiederbringlich. Vorschlag: vorhandenes Ziel umbenennen statt löschen, Pfad gegen Allowlist prüfen.
**Status 2026-11-25:** **behoben** durch TV-P-01 — der vorhandene Ordner wird nach `<ziel>.vor-restore-<zeitstempel>` umbenannt; kein rekursives Löschen mehr.

#### M-24 — Verbrauchsdatei: Löschen meldet Erfolg, obwohl Dateien übrig bleiben
**Datei:** `src\TrafficUsageLog.cs:183-191`, `:1257-1317` **[S]**
`DeleteDeleteBackups` nutzt `DeleteIfExists`, das alle Exceptions schluckt; der `catch` mit Rollback ist unerreichbar. Auswirkung: Eine gesperrte `.gz`-Datei bleibt liegen, der Nutzer bekommt „gelöscht" und sieht die Restsummen wieder. Vorschlag: Fehler propagieren, Ergebnis prüfen.
**Status 2026-11-25:** **behoben** durch TV-GROSS-001/B — `DeleteDeleteBackups` nutzt `File.Delete` und lässt Fehler bis zum Rollback durch; `ClearAll` meldet dann `false`. Nachweis: `TestTrafficUsageClearAllReportsLockedFile` (gesperrte Datei → `false`, Datei und Inhalt unverändert).

#### M-25 — Encoding-Flip: Build schreibt Nutzerdateien mit BOM zurück
**Datei:** `build.ps1:126`, `:664-669` **[S][M]**
`Get-Content` ohne `-Encoding` (PS 5.1 = ANSI ohne BOM) + `Set-Content -Encoding UTF8` (mit BOM). **Messung:** `dist\TrafficView.settings.ini` beginnt mit `EF BB BF`, `dist\Verbrauch.txt` ebenfalls; die app-eigene Datei im Repo-Root beginnt mit `41 64 61` (kein BOM). Auswirkung: Bei Nicht-ASCII-Inhalten (AdapterName mit Umlauten) entsteht Mojibake, die zurückgeschrieben wird. Vorschlag: `-Encoding UTF8NoBOM` (PS 7) bzw. `[IO.File]::WriteAllLines` mit `UTF8Encoding(false)`.

#### M-26 — CSV-Formel-Injektion im Verbrauchsfenster-Export nicht entschärft
**Datei:** `src\TrafficUsageFormatter.cs:55-64` vs. `src\TrafficUsageLog.cs:876-891` **[V][M]**
Zwei Implementierungen; nur die ungenutzte neutralisiert `= + - @`. **Messung:** `EscapeCsvValue("=cmd|' /C calc'!A0")` → unverändert; `a;b` → korrekt gequotet; `a"b` → `"a""b"`; Zeilenumbruch → gequotet. Datenquelle ist der lokale Adaptername, daher geringe Ausnutzbarkeit. Vorschlag: eine Implementierung, Formelpräfix mit `'`.
**Status 2026-11-25:** **behoben** durch TV-GROSS-001/C — `TrafficUsageFormatter.EscapeCsvValue` neutralisiert `= + - @`, `TrafficUsageLog.EscapeCsvValue` delegiert dorthin. Nachweis: `TestTrafficUsageFormatterCsvSafety`.

---

### 3.4 Niedrig

| ID | Befund | Datei:Zeile | Beleg/Kurzfassung |
|---|---|---|---|
| N-01 | `AdapterId` mit `\|` macht jede Log-Zeile ungültig (4-Feld-Format, kein Escaping) | `TrafficUsageLog.cs:91-98`, `:384-388` | [S] Datensätze werden still verworfen; `AdapterId` ist aus der INI editierbar — **behoben (TV-GROSS-001/B)**: Trennzeichen wird beim Schreiben und Lesen ersetzt
| N-02 | Popup-Koordinaten werden beim **Laden** nicht geklemmt (nur beim Speichern) | `MonitorSettings.cs:837-856` vs. `1544-1545` | [V][M] INI `PopupLocationX=999999` → `Load()` liefert 999999; Fenster kann außerhalb liegen — **behoben (TV-GROSS-001/D)**: Konstruktor klemmt auf ±32000 |
| N-03 | Font-Objekte in `UsageSummaryForm` (6 pro Öffnung) und Branding (1–2) werden nie disposed | `UsageSummaryForm.cs:139-144`, `TrafficViewContext.Branding.cs:129-133,245-249` | [V][M] Code bestätigt; **GDI-Leak widerlegt**: `Font` hat einen eigenen Finalizer, GDI-Zähler blieb bei 600 gezeichneten Fonts konstant bei 3 |
| N-04 | Trim-Logo-Klon wird nie freigegeben; Trimmen läuft pixelweise über 1024×1024 | `TrafficViewContext.Branding.cs:304-317`, `:347` | [V] 1 048 576 `GetPixel` im Konstruktor; `Clone()` ohne Dispose, kein `Disposed`-Handler |
| N-05 | AnimationTimer stoppt korrekt bei `!Visible` — **Altbefund behoben** | `TrafficPopupForm.MonitoringAnimations.cs:187-202` | [V] `shouldAnimate = this.Visible && …` |
| N-06 | `imageState` wird im `catch` von `DrawMeterCenterDepth` nicht restauriert | `TrafficPopupForm.VisualEffects.cs:104-127` | [V] durch äußeres `finally` (`:150-153`) neutralisiert ⇒ kein messbarer Effekt |
| N-07 | Unterbrochener Statement-Reset: 1 s Nutzlast geht beim Baseline-Reset verloren, Anzeige bleibt stehen | `TrafficPopupForm.Monitoring.cs:196-208` | [S] Reset-Zweig ruft weder `OnRatesUpdated` noch `OnTrafficUsageMeasured` |
| N-08 | Rate wird bei Intervall ≤ 100 ms verworfen, Bytes werden trotzdem gebucht | `TrafficPopupForm.Monitoring.cs:86-91` | [S] kurzer 0-B/s-Einbruch nach schnellen Settings-Wechseln |
| N-09 | `GetLastWin32Error()` statt Rückgabewert im GetIfEntry2-Fehlerlog | `NetworkSnapshot.cs:647-658` | [S] Diagnosezeile nennt falschen Win32-Code |
| N-10 | Einheitenwechsel erst nach Rundung („1024 B/s" statt „1.0 KB/s"); NaN ungefiltert | `TrafficRateFormatter.cs:10-24` | [S] latent, aus heutiger Pipeline nicht erreichbar |
| N-11 | Wochenstart aus `CurrentCulture` → Wochensumme verschiebt sich bei Regionswechsel | `TrafficUsageLog.cs:1424-1428`, `TrafficUsageFormatter.cs:66-71` | [S] CSV-„Beginn" und Summen können abweichen — **behoben (TV-GROSS-001/B)**: Wochenstart fest Montag |
| N-12 | `FormatAmount` nutzt `CurrentCulture` → Dezimalkomma im CSV | `TrafficUsageFormatter.cs:19-25` | [V][M] `1536` → `1,5 KB` unter de-DE — **behoben (TV-GROSS-001/C)**: Export nutzt InvariantCulture, Anzeige bleibt lokal |
| N-13 | Lesefehler beim Archiv-Enumeration setzt alle Summen auf 0 | `TrafficUsageLog.cs:222-244` | [S] wirkt wie Datenverlust, nur Logzeile — **behoben (TV-GROSS-001/B)**: pro Quelle getrennt gelesen, `IsIncomplete` in Fenster und Diagnose
| N-14 | Ungültige Zeilen werden nie entfernt (bleiben dauerhaft im Bestand) | `TrafficUsageLog.cs:505-511`, `:592-598` | [S] vergrößern die Datei und halten H-04 am Leben — **behoben (TV-GROSS-001/B)**: wandern beim Rotieren ins Archiv
| N-15 | Pfad-Enthaltensein bricht bei Installation im Laufwerkswurzelverzeichnis (`F:\` → `F:`) | `AppStorage.cs:230-246` | [S] `EnsurePortablePathAllowed` wird wirkungslos — **widerlegt (TV-GROSS-001/D)**: `TrimEnd` erzeugt `F:`, `StartsWith("F:" + "\")` bleibt korrekt (nachgemessen) |
| N-16 | Kalibrierungs-Timer wird nie disposed | `CalibrationForm.cs:324-326`, `:364-380` | [S] Stop nur in `OnFormClosing` — **behoben (TV-GROSS-001/E)**: `Dispose` stoppt, entkoppelt und disposed den Timer |
| N-17 | `SelectedSettings` wird ohne „Speichern" gesetzt (Bestätigung nach 30 s) | `CalibrationForm.cs:912-956` | [S] bei Nicht-Nutzer-Schließen werden Messwerte bestätigt — **behoben (TV-GROSS-001/E)**: `calibratedSettings` wird erst mit „Speichern" zu `SelectedSettings` |
| N-18 | „Verbrauchsdaten löschen" ohne Rückfrage | `UsageSummaryForm.cs:430-443` | [S] ein Klick löscht aktive Datei, Archiv und alle `.gz` — **behoben (TV-GROSS-001/E)**: Rückfrage (Ja/Nein, Vorgabe Nein) |
| N-19 | Dialoge sind `TopMost` und teils ohne Owner modal | `DialogForms.cs:22-24`, `CalibrationForm.cs:92-95` | [S] widerspricht der Design-Entscheidung „lokale Z-Order" | — **behoben (TV-GROSS-001/E)**: `TopMost = false`, Owner gesetzt |
| N-20 | Keine Barrierefreiheits-Attribute (`AccessibleName`/`Role`/`TabIndex`) in `src\` | `grep` → 0 Treffer | [S] Screenreader erhalten nur Typ + Text — **behoben (TV-GROSS-001/E)**: `AccessibleName`/`AccessibleRole` in den Dialogen |
| N-21 | Gemischte `AutoScaleMode` ohne `AutoScaleDimensions` (Font vs. Dpi) | `CalibrationForm.cs:93`, `UsageSummaryForm.cs:151` | [S][Vermutung] doppelte DPI-Skalierung bei 125/150 % — **nicht bestätigt (TV-GROSS-001/E)**: keine Änderung ohne Messung; Restrisiko bleibt |
| N-22 | Branding-Kopfzeile mit festen Pixelmaßen (286/72/82) neben fontabhängigen Elementen | `TrafficViewContext.Branding.cs:88-114` | [S] abgeschnittene Kopfzeile bei höherer DPI — **behoben (TV-GROSS-001/E)**: Maße folgen der Menüschrift |
| N-23 | Layout/Fonts werden bei Skin- oder Anzeigemoduswechsel nicht neu berechnet | `TrafficPopupForm.Settings.cs:93-95` | [V] `ApplyDpiLayout` nur bei Skalierung/Sektion/Taskbar; Skin-`ClientSize` und `SimpleValueFontSize` bleiben alt (Modusgröße selbst ist ein No-op, `Layout.cs:160-163`) — **behoben (TV-GROSS-001/E)**: Skin- und Moduswechsel lösen `ApplyDpiLayout` aus |
| N-24 | `ScaleValue` erzwingt Minimum 1 → Nullkoordinaten verschieben sich um 1 px | `TrafficPopupForm.LayoutHelpers.cs:9-16` | [S] 1-px-Versätze bei 125/150 % |
| N-25 | Z-Order-Reparatur bleibt dauerhaft „pending", wenn kein Vorgängerfenster existiert | `TrafficPopupForm.TaskbarZOrder.cs:59-63`, `:76-84` | [S] sinnlose Aufrufe alle 350 ms, kein Erfolgsnachweis |
| N-26 | `manualDragMoveTimer` wird nie gestartet (15-ms-Drosselung wirkungslos) | `TrafficPopupForm.cs:92-95`, `InputDrag.cs:96-97` | [V] `grep .Start` → 0; jede `MouseMove` ruft direkt `SetWindowPos` |
| N-27 | P/Invoke `SHAppBarMessage` als 32-Bit-Rückgabe deklariert (nativ `UINT_PTR`) | `TrafficPopupForm.Native.cs:123-124` | [S] heute folgenlos |
| N-28 | Tote Pfade: Passiv-Overlay (`return false`), `HTTRANSPARENT`, Nicht-Vertikal-Platzierung, ungenutzte P/Invokes | `LifecycleWindowMode.cs:22-31`, `TaskbarPlacement.cs:129-132`, `Native.cs:48-106` | [S] Wartungsrisiko |
| N-29 | Vorzeitige `return`s überspringen die Pending-Refresh-Abarbeitung | `TrafficPopupForm.Taskbar.cs:138-144` vs. `:265-284` | [S] Flags können über Zyklen „kleben" |
| N-30 | Kein lokales `try/catch` in `WndProc` (nur globaler Handler) | `TrafficPopupForm.LifecycleMessages.cs:24-43`, `Program.cs:83-96` | [S] Exception wird geloggt, Nachricht bleibt unbearbeitet |
| N-31 | Single-Instance-Mutex nur sitzungslokal (`Local\`) | `Program.cs:8` | [S] zwei Windows-Sitzungen schreiben in dieselben Dateien — **behoben (TV-GROSS-001/D)**: `Global\`-Mutex mit `Local\`-Rückfall |
| N-32 | `.gitignore` deckt `dist/Verbrauch.archiv.txt`, `dist/*.txt_`, `dist/*.build_backup` nicht ab | `.gitignore:15-16` | [S][V] aktuell keine privaten Dateien getrackt; Schutz hängt an den Mustern |
| N-33 | „Geschützter Skin" = Default-oder-erster Skin → falsche Sperre ohne Standardskin | `PanelSkinCatalog.cs:106-125` | [S] im Auslieferungsstand (kein `Skins\`) immer wahr |
| N-34 | `Skins\` ist leer, `dist\` enthält kein `Skins\` → Skin-Menü ohne Einträge | Verzeichnisprüfung | [V] Skin-Auswahl/Löschung im ausgelieferten Stand funktionslos |
| N-35 | Zwei getrennte Parser für `skin.ini` (erster vs. letzter `ClientSize`) | `PanelSkinCatalog.cs:466-472` vs. `:857-866` | [S] widersprüchliche Größen bei doppeltem Schlüssel |
| N-36 | `-TargetSkinId` ist deklariert, aber unbenutzt | `Import-Skin.ps1:6` | [S] stiller Fehlschlag der Nutzererwartung |
| N-37 | `Import-Skin` löscht den vorhandenen Skin vor dem Kopieren | `Import-Skin.ps1:277-286` | [S] Kopierfehler ⇒ alter Skin weg |
| N-38 | `Backup-CodeRepository`-Restore nutzt `-LiteralPath` mit Wildcard (funktioniert nie) | `Backup-CodeRepository.ps1:385-389` | [S] `ItemNotFoundException`, Restore bricht ab — **behoben (TV-P-01)**: `-Path` mit `Join-Path` |
| N-39 | Backup ohne Manifest wird ohne Warnung zurückgespielt | `Backup-UserData.ps1:155-158` | [S] unvollständiges Backup überschreibt Daten — **behoben (TV-P-01)**: Manifest ist Pflicht, `-AllowMissingManifest` nur mit Warnung |
| N-40 | Release löscht Vorversion vor dem Kopieren; ZIP wird nicht atomar geschrieben | `Create-PortableRelease.ps1:414-420`, `:448` | [S] Fehler hinterlässt kein vollständiges Release — **behoben (TV-P-02)**: Staging + Beiseitelegen + Rollback |
| N-41 | Zwei Release-Skripte mit unterschiedlichen Default-Zielen (`01_Ausgabe` vs. `Ausgabe`) | `Create-PortableRelease.ps1:18-20`, `portable-release.ps1:17-19` | [S] `Ausgabe` existiert nicht, `01_Ausgabe` schon — **behoben (TV-P-02)**: beide `01_Ausgabe` |
| N-42 | Test dupliziert die Build-Backup-Logik statt `build.ps1` aufzurufen | `tests\Run-ToolingScriptTests.ps1:243-255` vs. `build.ps1:648-659` | [S] erkennt H-02/M-25 nicht — **behoben (TV-GROSS-001/A)**: Duplikat entfernt, echte Build-Szenarien in `Run-BuildUserDataTests` |
| N-43 | Kein Funktionstest für `Backup-CodeRepository.ps1`; `Bump-Version` nur Syntax | `tests\Run-ToolingScriptTests.ps1:296-306` | [S] N-38/M-18 bleiben unentdeckt — **teilweise behoben (TV-GROSS-001/A)**: `Bump-Version` hat einen Funktionstest, Code-Restore nur Quelltextprüfung (Restrisiko dokumentiert) |
| N-44 | Release-Pipeline führt die Tests nicht aus | `Create-PortableRelease.ps1:382-393` | [S] Release mit roten Tests möglich — **behoben (TV-GROSS-001/A)**: Testlauf ist Pflicht, `-SkipTests` nur für Tests, Rekursion ausgeschlossen |
| N-45 | CI ist minimal (kein Cache, kein Artefakt, kein Timeout, kein `permissions`) | `.github\workflows\ci.yml:1-16` | [V] Tests laufen und Exit-Code wird propagiert; Framework-Bindung nur implizit — **behoben (TV-GROSS-001/A)**: `permissions`, Timeout, Concurrency, Umgebungsausgabe, Artefakt-Upload |
| N-46 | Smoke-Test baut `NetworkSnapshot.ResolveAdapterKey` als Double nach | `tests\TrafficView.SmokeTests.cs:12-28` | [S] Änderungen an der Produktionsfunktion sind ungetestet — **behoben (TV-GROSS-001/A)**: echte `NetworkSnapshot.cs` kompiliert |
| N-47 | 33 Sprachschlüssel in 4 Sprachen werden nirgends verwendet | `TrafficView.languages.ini` | [S] Pflegeaufwand ohne Wirkung |
| N-48 | INI-Parser: Section-Zeile mit Kommentar verwirft den Abschnitt; doppelte Schlüssel gewinnen still; Wert wird nicht getrimmt | `UiLanguage.cs:206-231` | [V][M] `[en] ; Kommentar` → alle Sprachen zeigen den EN-Text im DE-Abschnitt; `Key = Wert` → führendes Leerzeichen bleibt |
| N-49 | Deutscher Wert eines Schlüssels ist englisch (`Monitoring.AdapterAutomatic=Automatic`) | `TrafficView.languages.ini:31` | [S] deutsche UI zeigt „Automatic" |
| N-50 | Deutscher Erklärtext ist nur das Titelwort (`Transparency.Info=Transparenz`) | `TrafficView.languages.ini:123` vs. `:250` | [S] Nullinformation im Dialog |
| N-51 | Toter Code mit Produktiv-Semantik (u. a. `ExportCsv`, `GetSummary`, `MatchesPeriod`) | `TrafficUsageLog.cs:268-358`, `:420-426` | [S] zwei divergierende CSV-Pfade, irreführende Testabdeckung |
| N-52 | `InflateRectangle` klemmt die Größe, nicht den Ursprung | `TrafficPopupForm.RenderingHelpers.cs:156-163` | [S] versetzter Innenring bei sehr kleinen Größen |
| N-53 | Arrow-Bob-Animation an der Wanduhr (`TimeOfDay`) statt an der Animationszeit | `TrafficPopupForm.Arrows.cs:18` | [S] Phasensprung um Mitternacht/nach Pause |
| N-54 | NaN in der Füllrate wird nicht abgefangen (`Math.Max/Min` mit NaN) | `TrafficPopupForm.RingSegments.cs:68-71` | [S] still leere Ringe, kein Absturz |
| N-55 | `ClientSize` wird gesetzt, während noch das alte `MaximumSize` gilt | `TrafficPopupForm.Layout.cs:42-45` | [S][Vermutung] Klemmen bei größeren Skin-Größen — **behoben (TV-GROSS-001/E)**: Grenzen werden vor `ClientSize` aufgehoben |
| N-56 | `OnPaintBackground` rendert die komplette Oberfläche in einen bei `WS_EX_LAYERED` verworfenen Fenster-DC | `TrafficPopupForm.Rendering.cs:10-13`, `LifecycleWindowMode.cs:12` | [V] kein `Control.Invalidate`/`Control.Refresh` im Projekt (einziger Treffer: `Process.Refresh()` in `RuntimeDiagnostics.cs:30`); Last nur bei `WM_PAINT` |
| N-57 | Asset-Cache versucht ein fehlgeschlagenes Laden nie erneut | `TrafficPopupForm.AssetsPanelBackground.cs:30-35` | [S] nachträglich erzeugte Panels werden bis Neustart ignoriert |
| N-58 | Statischer Bitmap-Cache wird beim Pfadwechsel disposed, während Aufrufer zeichnen kann | `TrafficPopupForm.Assets.cs:98-107` | [S][Vermutung] nur bei zwei Popup-Instanzen |
| N-59 | Per-Frame-Allokationen: Font-Fitting-Schleife (bis ~32 Fonts/Frame), 70-100 Ringsegmente mit 3-5 Pens, 6-8 Skin-Lookups, HBITMAP pro Präsentation, 7× `DrawString` je Label | `TextPanelFormatting.cs:137-142`, `RingSegmentDrawing.cs:87-94`, `Appearance.cs:8-12`, `SurfacePresentation.cs:94-105`, `TextPanelTextRendering.cs:61-67` | [S] hohe Allokationsrate, kein Leak; Pens/Pfade korrekt disposed |
| N-60 | Panelhintergrund wird per `GetPixel`/`SetPixel` eingefärbt | `TrafficPopupForm.RenderingHelpers.cs:194-205` | [S] ~10 ms bei 100 %, ~40-90 ms bei 200 % blockierend |
| N-61 | `Save`/`Restore` und Font-Dispose in zwei Zeichenroutinen ohne `try/finally` | `TrafficPopupForm.Arrows.cs:114-121`, `TextPanelTextRendering.cs:19,75` | [S] bei GDI+-Exception bleiben Zustand/Handle offen |
| N-62 | `AnimationTimer`-Intervall beeinflusst die Ring-Einschwinggeschwindigkeit (doppelte Glättung pro Sekunde) | `MonitoringRates.cs:58-61`, `MonitoringAnimations.cs:83` | [S] sichtbares Mikro-Zucken |
| N-63 | `elapsedSeconds` der Rotationen ist unbegrenzt (Sprung nach Hide/Sleep) | `MonitoringAnimations.cs:78-81`, `:103-112` | [S] erster Frame nach Einblenden springt |
| N-64 | Zwei `EscapeCsvValue`-Varianten (siehe M-26) | `TrafficUsageFormatter.cs:55-64` | [V] Duplikat mit unterschiedlicher Sicherheit — **behoben (TV-GROSS-001/C)**: eine Implementierung mit Formelschutz |

---

## 4. Trennung der Befundarten

### 4.1 Bestätigte Fehler (Code tut nicht, was er soll)
H-01, H-02, H-03, H-04, H-05, M-01, M-02, M-03, M-06, M-07, M-08, M-18, M-24, N-05 (behoben), N-06, N-09, N-10, N-23, N-24, N-33, N-35, N-36, N-38, N-48, N-49, N-50.

### 4.2 Risiken (Verhalten korrekt, aber unter Bedingungen schädlich)
M-04, M-05, M-09, M-10, M-11, M-12, M-13, M-14, M-15, M-16, M-17, M-19, M-20, M-21, M-22, M-23, M-25, N-01, N-02, N-07, N-08, N-11, N-13, N-14, N-15, N-16, N-17, N-18, N-19, N-20, N-21, N-25, N-27, N-29, N-30, N-31, N-32, N-34, N-37, N-39, N-40, N-52, N-53, N-54, N-55, N-57, N-58, N-61, N-63.

### 4.3 Verbesserungspotenzial (kein Fehler, Aufwand/Nutzen)
M-26, N-03, N-04, N-12, N-22, N-26, N-28, N-41, N-42, N-43, N-44, N-45, N-46, N-47, N-51, N-56, N-59, N-60, N-62, N-64.

### 4.4 Ausdrücklich widerlegte oder überholte Annahmen
| Annahme | Ergebnis | Beleg |
|---|---|---|
| „6 Fonts pro Dialog sind ein GDI-Handle-Leak bis zur 10 000er-Grenze" (Altbefund 11, Subagent S19) | **widerlegt**: `System.Drawing.Font` hat einen eigenen Finalizer; GDI-Zähler blieb bei 1 200 erzeugten und 600 gezeichneten Fonts konstant bei 3 | **[M]** |
| „Adapter-Schlüssel im Verbrauchslog ist der Anzeigename" (Altbefund 5, erste Hälfte) | **überholt**: der Log schreibt die stabile `NetworkInterface.Id` (`{D4F3643D-…}`) | **[M]** `Verbrauch.txt`-Zeile aus dem Test |
| „AnimationTimer läuft bei verstecktem Popup weiter" (Altbefund 13) | **behoben** | **[V]** `MonitoringAnimations.cs:187-202` |
| „`Manual.txt` ist durch Mojibake zerstört" (eigener Verdacht beim Lesen) | **widerlegt**: 1 428 kyrillische Zeichen intakt, nur Konsolenausgabe | **[V]** Zeichenzählung |
| „Zählerüberlauf / Division durch 0 in der Ratenberechnung" | **nicht vorhanden**: `elapsedSeconds > 0.1`, `totalWeight > 0`, `peak <= 0`-Guards, `ConvertUnsignedCounter` klemmt, `SafeAdd` sättigt | **[V][M]** 3 × `long.MaxValue` → Summe bleibt `long.MaxValue` |
| „Verbrauchs-Rotation/Kompression ist defekt" | **widerlegt**: 2020-Datensatz wird archiviert, als `Verbrauch.archiv.2020-01.txt.gz` komprimiert, aktive Datei geleert | **[M]** |

---

## 5. Erneute Prüfung der 14 dokumentierten Altbefunde

Quelle: `memory\HANDOVER_20260906_hardening.md:22-40`.

| # | Altbefund | Status 2026-11-25 | Beleg |
|---|---|---|---|
| 1 | Modal-Dialog alle ~2 s im Timer-Pfad | **offen** | `TaskbarWindowState.cs:111-145`, Cooldown 1800 ms (`Constants.cs:55`); zusätzlich hart deutsch (M-14) |
| 2 | Voll-Refresh pro Taskbar-Tick | **überwiegend behoben** | No-Op-Short-Circuit `Taskbar.cs:233-247`; Z-Order-Reparatur ebenfalls kurzgeschlossen (`TaskbarZOrder.cs:51-57`). Rest: unbedingtes `RefreshVisualSurface()` (`TaskbarWindowState.cs:69`), wenn der Desktop-Shell nicht im Vordergrund ist |
| 3 | Hysterese-Lücke beim Auto-Adapterwechsel | **offen** | `NetworkSnapshot.cs:451-487` (M-08) |
| 4 | Quellenwechsel GetIfEntry2 ↔ IPv4-Fallback | **offen** | `NetworkSnapshot.cs:591-607` (M-06) |
| 5 | Adapter-Schlüssel = Anzeigename statt `Id` | **teilweise behoben** | Verbrauchslog nutzt jetzt `Id` (**[M]**); Baseline-Policy weiterhin `DisplayName` (`Monitoring.cs:243-246`, M-07) |
| 6 | Flush-Duplikat bei Teil-Erfolg | **offen** | `TrafficUsageLog.cs:139-146` (Re-Insert des gesamten Batches) |
| 7 | `lastMaintenanceUtc` ohne Lock | **behoben** (TV-FIX-003) | Maintenance/Status laufen jetzt unter dem Vorgangs-Lock (`operationGate`) |
| 8 | UI-Blockade/Retry + unbegrenzter Puffer | **behoben** (TV-FIX-003) | **[M]** Messpfad ohne Dateizugriff, Hintergrundauftrag mit begrenztem Backoff (H-03) |
| 9 | `PopupLocationX/Y` ohne Clamp beim Laden | **offen** | **[M]** 999999 wird übernommen (N-02) |
| 10 | CSV-Export nicht atomar | **offen** | `TrafficViewContext.Usage.cs:86-93` (M-09) |
| 11 | Fonts nie disposed | **im Code offen, Auswirkung widerlegt** | **[M]** Finalizer vorhanden, kein GDI-Wachstum (N-03) |
| 12 | Trim-Logo-Clone nie disposed | **offen** | `TrafficViewContext.Branding.cs:347` (N-04) |
| 13 | AnimationTimer stoppt bei `!Visible` nicht | **behoben** | `MonitoringAnimations.cs:187-202` |
| 14 | `DrawMeterCenterDepth`: `imageState` im `catch` nicht restauriert | **im Code offen, Wirkung neutralisiert** | äußeres `finally` `VisualEffects.cs:150-153` (N-06) |

**Bilanz:** 2 behoben (#13, #2 überwiegend), 1 teilweise (#5), 11 offen — davon 2 mit widerlegter bzw. neutralisierter Auswirkung (#11, #14).

---

## 6. Testlauf (vorgegebener Ablauf)

```powershell
cd F:\001_Coding_Projekte\TrafficView_Moi\TrafficView
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\Run-AllTests.ps1
```

| Schritt | Ergebnis | Dauer |
|---|---|---|
| Build (`build.ps1`, csc.exe) | `Fertig: …\dist\TrafficView.exe` | — |
| Smoke tests (21 Methoden) | `Smoke tests passed.` | — |
| Tooling script tests | `Tooling script tests passed.` (Backup/Restore, SHA-256-Release, Build-Backup) | — |
| Release script tests | `Release script tests passed.` (Assets, Portable-ZIP, Legacy-Pfad) | — |
| **Gesamt** | **`All tests passed.`** | **15 s** |
| **Exit-Code** | **0** | — |

Nebenbefund des Laufs: die Meldungen `[Wiederherstellung] … aus .build_backup` und `[Warnung] Backup und Original existieren` belegen, dass der Build-Backup-Pfad (H-02) in der Praxis greift.

Arbeitsbaum nach dem Testlauf: **sauber** (`git status --porcelain` leer) — Build-Artefakte sind über `.gitignore` abgedeckt.

---

## 7. Isolierte Grenz- und Fehlerfalltests

Umgebung: `C:\Users\lolo\AppData\Local\Temp\tv_audit_20261125` (Kopie von `dist\TrafficView.exe`, `TrafficView.portable`, `TrafficView.languages.ini`; Harness per `csc.exe` gegen die interne Assembly, ausschließlich lesend auf Produktionscode). Produktive Nutzerdaten wurden nicht berührt.

| Test | Vorgehen | Ergebnis |
|---|---|---|
| **T1 GDI/Font** | 1 200 `Font`-Objekte erzeugen, 600 davon zeichnen, GC erzwingen | GDI-Handles 0 → 3 → 3; `Font` deklariert eigenen Finalizer ⇒ **kein Leak** |
| **T2 Settings-Grenzwerte** | INI mit `PopupLocationX=999999`, `Y=-999999`, `PopupScalePercent=9999`, `TransparencyPercent=9999`, unbekannte Sprache/Skin/Modus | X/Y **unverändert übernommen**, Skalierung 150, Transparenz 100, Sprache `de`, Skin `08`, Modus `Standard` (nur X/Y ohne Clamp) |
| **T3 Settings-Roundtrip** | `Transparency=0`, X=900000 erzeugen, `Save()`, `Load()` | gespeichert `TransparencyPercent=10`, `X=32000`; zweiter Zyklus idempotent; Datei **ohne BOM** |
| **T4 Verbrauchslog** | 1 Satz schreiben, Summen lesen, Müllzeilen/5-Feld-Zeile/Leerzeile anhängen | Roundtrip exakt (1234/567); defekte Zeilen werden ignoriert, Summen bleiben korrekt |
| **T5 Rotation** | 2020-Datensatz, frische Instanz, `GetSummaries` | `Verbrauch.txt` geleert, `Verbrauch.archiv.2020-01.txt.gz` erzeugt (86 B) |
| **T6 Überlauf** | drei Sätze mit `long.MaxValue` | Tagessumme bleibt `long.MaxValue` (Sättigung, kein Wrap) |
| **T7 gesperrte Datei** | `Verbrauch.txt` mit `FileShare.None` sperren, `FlushPending()` | **False, 543 ms Blockade**, Pending unverändert; zweiter Lauf 526 ms bei 2 000 Sätzen |
| **T8 CSV-Escaping** | `;`, `"`, CRLF, `=cmd|…`, `+1+1`, `@SUM`, Komma, führendes Leerzeichen | Quoting korrekt; **Formelpräfixe bleiben unverändert** (M-26) |
| **T9 Sprachdatei** | 4 Varianten der INI, `Initialize("de")` | normal: DE/EN/RU korrekt; `[en] ; Kommentar` → **alle Sprachen zeigen EN-Text**; doppelter Schlüssel → letzter gewinnt; `Key = Wert` → führendes Leerzeichen bleibt |

Alle Harness-Quellen und -Programme liegen ausschließlich im Temp-Verzeichnis; der Produktcode ist unverändert.

---

## 8. Nicht geprüfte bzw. nicht prüfbare Bereiche

| Bereich | Grund |
|---|---|
| Visuelle Abnahme (DPI 125/150/200 %, Skinwechsel, Mehrmonitor, Autohide) | erfordert interaktive Sitzung; GUI-Start war nicht Teil des Auftrags (nur Audit/Test) |
| Langzeitstabilität über Stunden (RAM/GDI/CPU-Verlauf) | kein Langzeitmessplatz; nur strukturelle Lastanalyse und Einzelmessungen |
| Verhalten auf Netzlaufwerk/OneDrive/vollem Datenträger | nur gesperrte Datei simuliert (T7); Quota/Cloud-Placeholder nicht erzeugbar |
| GitHub-Actions-Lauf | kein Runner lokal; CI-Datei statisch geprüft |
| `ComfyUI`-/Skin-Generierungspfad (`Tooling\Graphics\ComfyUI`) | nicht Teil des Repos, nicht im Auftragsfokus |
| Reparse-Point-Verhalten von `Directory.Delete(…, true)` | [Vermutung], nicht durch Laufzeittest belegt (Read-only-Audit) |
| Windows-Versionen außer Windows 10/11, 32-Bit-Betrieb | nicht verfügbar |

---

## 9. Priorisierte Maßnahmenliste

### Sofort (vor der nächsten Veröffentlichung)
1. **H-02** Build-Backup in `try/finally`, kein Überschreiben vorhandener Backups. *(Datenverlust)*
2. **H-05** Exit-Codes von `build.ps1` und Asset-Build in `Create-PortableRelease.ps1` prüfen. *(falsches Release)*
3. **H-01** MouseUp-Reihenfolge korrigieren; `TryToggleTaskbarSectionModeFromLeftDrag` wieder erreichbar machen. *(dokumentierte Funktion defekt)*
4. **H-03** Verbrauchs-Flush aus dem UI-Thread, Backoff, Pufferobergrenze. *(App unbedienbar bei Schreibfehler)*

### Kurzfristig (nächste Wartungsrunde)
5. **H-04** Aggregation/Rotation nach Größe; Maintenance nicht im 15-s-Takt. *(Dauerlast)*
6. **M-01/M-02** Transparenz: 0 % zulassen, Vorschau ohne Persistenz. *(falscher Wert, Cancel wirkungslos)*
7. **M-03/M-19** `Save()` mit Rückgabewert; sichtbare Warnung bei Schreibfehler. *(stiller Datenverlust)*
8. **M-09/M-20** Atomarer Export + Kollisionsschutz für Verbrauch, Diagnose und CSV.
9. **M-06/M-07/M-08** Adapter-Identität auf `Id`/LUID, Quellenwechsel als Reset, Hysterese für den Wegfall-Fall.
10. **M-10/M-05/M-14/N-49/N-50** i18n-Lücken schließen, Skin-/Taskbar-Texte lokalisieren.
11. **M-11/M-12** Taskleisten-Abtastung: `LockBits`, richtiger Monitor, Scanrate.
12. **M-13** Capture-Verlust behandeln (`MouseCaptureChanged`).

### Mittelfristig
13. **M-16/M-17** Skin-`Id`-Validierung, PNG-Header vor dem Dekodieren, Pfadprüfung immer aktiv.
14. **M-21/M-22/M-23/M-24** Release-/Restore-Härtung, ZIP-Inhalt prüfen, Löschfehler propagieren.
15. **M-25** Encoding im Build auf UTF-8 ohne BOM vereinheitlichen.
16. **M-18** `Bump-Version` um `Manual.txt` und Inline-Beispiele erweitern.
17. **M-26/N-64** Eine CSV-Implementierung mit Formel-Schutz.
18. **N-23** Layout bei Skin-/Moduswechsel neu berechnen (`NeedsCurrentDpiLayout` auch im Desktop-Pfad).
19. **N-20** `AccessibleName`/`AccessibleRole` für Dialoge und TrackBar.
20. **N-34** Entscheiden, ob `Skins\` mitgeliefert wird (sonst Skin-Menü ausblenden).

### Aufräumen (geringes Risiko, hoher Nutzen für Wartbarkeit)
21. Tote Pfade entfernen (N-26, N-28, N-51, N-52) oder mit Kommentar als bewusst markieren.
22. Tests ergänzen: Drag-Zustandslogik, Settings-Clamp, Flush-Fehlerpfad, `UiLanguage`-Parser, `Bump-Version` (N-42…N-46).
23. Per-Frame-Allokationen (N-59, N-60, N-56) nur bei gemessener Notwendigkeit angehen.

---

## 10. Gesamtbewertung

**6 von 10.**

Begründung:

- **Stark:** Die Kernfunktion ist robust gebaut. Zählerüberläufe, Division durch null, NaN, negative Deltas, Sättigung und defekte Log-Zeilen sind nachweislich abgesichert (Code **und** Messung). Schreiben von Einstellungen und Archiven ist atomar, mit Backup-Pfad und BOM-Erkennung. GDI-/Handle-Paarung, Timer-Dispose-Matrix, Thread-Affinität und Interop-Strukturen sind korrekt; der Verdacht auf ein Font-Leak hat sich widerlegt. Es gibt keine Telemetrie, keine Netzwerkkommunikation, keine Klartextgeheimnisse, `asInvoker`. Der Testablauf ist grün und die 21 Smoke-Tests enthalten echte Assertions.
- **Schwächen, die die Note drücken:** Zwei Randpfade können **Nutzerdaten zerstören** (fehlgeschlagener Build, Restore ohne Sicherung) und ein Release kann **stillschweigend alten Code** ausliefern. Bei Schreibfehlern wird die App praktisch unbedienbar (gemessen 543 ms Blockade pro Sekunde). Ab 2 MB Verbrauchsdatei läuft alle 15 s ein vollständiger Datei-Parse auf dem UI-Thread — bei 1 Hz-Aufzeichnung ist das der Normalfall, nicht die Ausnahme. Eine dokumentierte Bedienfunktion (Ziehen auf der Taskleiste) ist tot. Sicherheitsrelevante Kleinigkeiten (Skin-`Id`-Traversal, Zip-/Restore-Härtung, CSV-Injection) sind vorhanden, aber mit Vorbedingungen.
- **Warum nicht schlechter:** Kein Kritisch-Befund, kein Datenverlust im Normalbetrieb, keine Sicherheitslücke mit Codeausführung, keine Absturzserie. Die Architektur ist ungewöhnlich fein zerteilt, aber konsistent und gut lesbar.
- **Warum nicht besser:** Solange H-02, H-03, H-04 und H-05 offen sind, ist der Betrieb unter Fehlerbedingungen nicht vertrauenswürdig, und die Release-Kette hat eine Lücke, die genau dann greift, wenn etwas schiefgeht.

---

## 11. Umfang des Audit-Commits

Dieser Bericht ist die **einzige** Änderung. Kein Produktcode, keine UI, keine Version, kein Push/Tag/Release.

| Datei | Art | Zeilenbereich |
|---|---|---|
| `docs\VOLLAUDIT_20261125.md` | neu | 1 – Ende (gesamte Datei) |

Branch: `main` · Ausgangscommit: `e25673fce75dabaf57a1e18f33deae0a3d7cb6ee` · genau **ein** lokaler Commit, ausschließlich mit dieser Datei; der Commit-SHA steht im Abschlussbericht der Sitzung.

---

## 12. Nachtrag TV-FIX-001 (2026-11-25): H-02 behoben

Der Befund H-02 wurde in einem eigenen Auftrag behoben. Die Bewertung in §10 bezieht sich auf den Auditstand **vor** dieser Korrektur und bleibt als Momentaufnahme unverändert.

### 12.1 Ursache und neues Verhalten

`build.ps1` hat sechs Nutzerdatendateien im Ausgabeordner vor dem Kompilieren weggeschoben und nach dem Build per `Get-Content`/`Set-Content -Encoding UTF8` zurückgeschrieben. Das war doppelt schädlich:

1. Bei Abbruch zwischen Wegschreiben und Rückschreiben blieben nur `.build_backup`-Kopien; ein späterer Build überschrieb diese Kopie mit einer inzwischen neu erzeugten Datei.
2. Selbst ein **erfolgreicher** Build veränderte die Dateien: `Set-Content -Encoding UTF8` ergänzt ein BOM, und eine leere Datei (`Get-Content` → `$null`) wurde gar nicht wiederhergestellt — sie verschwand.

Neu: Der Build liest, verschiebt, löscht oder schreibt diese Dateien **nicht mehr**. Die Blöcke „einlesen", „wegschieben" und „zurückschreiben" samt der beiden Hilfsfunktionen `Read-ExistingTextFile` und `Restore-TextFileIfAvailable` sind entfernt. Erhalten bleibt ausschließlich die Rettung **verwaister** Sicherungen aus früheren Builds:

- Original vorhanden → nichts tun, Sicherung und Original bleiben unverändert (Hinweis im Protokoll).
- Original fehlt, Sicherung nicht leer → Sicherung zurückkopieren, Sicherung **bleibt** erhalten.
- Original fehlt, Sicherung leer → Warnung, keine leere Nutzerdatei anlegen.
- Es wird nie eine Sicherung überschrieben oder gelöscht.

### 12.2 Nachweis

| Prüfung | Ergebnis |
|---|---|
| Reproduktion mit dem alten Stand (isolierte Sandbox) | `TrafficView.settings.ini`, `…ini_`, `Verbrauch.txt`, `Verbrauch.archiv.txt` mit geänderter SHA-256; `Verbrauch.txt_` (leer) **fehlte** nach dem Build |
| Szenario erfolgreicher Build + Wiederholung | Nutzerdaten byteidentisch, keine `.build_backup` angelegt |
| Szenario Compilerfehler | Build bricht ab, Nutzerdaten byteidentisch, keine `.build_backup` angelegt |
| Szenario widersprüchliche Sicherung (Original + Sicherung) | beide byteidentisch, Sicherung erhalten |
| Szenario verwaiste Sicherung (Original fehlt) | Original aus Sicherung wiederhergestellt, Sicherung byteidentisch erhalten |
| Szenario leere verwaiste Sicherung | keine leere Nutzerdatei erzeugt, Sicherung erhalten |
| Szenario gesperrte Datei (`FileShare.None`) | Build erfolgreich, Datei byteidentisch |
| Echter Repo-Lauf (`Run-AllTests.ps1`) | `dist`-Nutzerdaten (4 Dateien inkl. `.gz`-Archiv) vor/nach byteidentisch, 0 `.build_backup` |

### 12.3 Geänderte Dateien

| Datei | Änderung |
|---|---|
| `build.ps1` | Verschiebe-/Lösch-/Rückschreibblock und zwei Hilfsfunktionen entfernt; Rettung verwaister Sicherungen gehärtet (keine Überschreibung, keine Löschung, leere Sicherungen übersprungen) |
| `tests\Run-BuildUserDataTests.ps1` | neu: sechs Sandbox-Szenarien mit SHA-256-Vergleich |
| `tests\Run-AllTests.ps1` | neuer Testschritt "Build user data tests" |
| `tests\Run-ToolingScriptTests.ps1` | neues Testskript in die Syntaxprüfung aufgenommen |
| `docs\VOLLAUDIT_20261125.md` | dieser Nachtrag, Statusvermerk bei H-02 |

---

## 13. Nachtrag TV-FIX-002 (2026-11-25): H-05 behoben

### 13.1 Ursache

`Create-PortableRelease.ps1` startete Asset-Build und Programm-Build als Kindprozesse, ohne deren Exit-Code zu prüfen. `$ErrorActionPreference = "Stop"` greift bei nativen Prozessen nicht; ein `throw` im Kindprozess beendet nur das Kind. Der Lauf führte danach unverändert fort: vorhandenes ZIP löschen, `dist` einlesen, neues ZIP erzeugen — aus dem **alten** `dist\TrafficView.exe`.

### 13.2 Reproduktion (isolierte Sandbox, alter Stand)

Sandbox mit `Create-PortableRelease.ps1`, gültigem `dist`, einem absichtlich scheiternden Asset-Build-Stub und einem vorhandenen gültigen Alt-Paket:

| Messgröße | vor der Korrektur | nach der Korrektur |
|---|---|---|
| Exit-Code | **0** (Erfolg gemeldet) | **1** |
| SHA-256 des Alt-ZIP | `5FBC8E87…BC031E` → `5942CC8B…83118F` | `372BA44D…C8D8E4FA` → unverändert |
| Alt-Paket ersetzt | **ja**, neues Manifest mit Version 1.4.40 aus altem EXE | nein, Manifest `{"version":"alt"}` unverändert |

### 13.3 Korrektur

Neue Funktion `Invoke-RequiredBuildStep` in `Create-PortableRelease.ps1`: führt das Skript aus, liest `$LASTEXITCODE` **unmittelbar** danach und wirft bei != 0 eine Meldung mit Exit-Code. Beide Pflichtschritte (Asset-Build, Programm-Build) laufen darüber. Der Abbruch erfolgt **vor** jedem Zugriff auf den Ausgabeordner — vorhandene Pakete werden dadurch nicht angefasst.

Rollen der beiden Release-Skripte (geprüft, kein weiterer Handlungsbedarf):

| Skript | Funktion | Externe Pflichtprozesse | Befund |
|---|---|---|---|
| `Create-PortableRelease.ps1` | baut Assets + EXE, prüft, paketiert | `Build-DisplayModeAssets.ps1`, `build.ps1` | **war lückenhaft, jetzt geprüft** |
| `portable-release.ps1` | paketiert den vorhandenen `dist`-Stand, baut nichts | keine (nur optional `git` für Manifest-Metadaten, `$LASTEXITCODE` bereits geprüft) | kein Exit-Code-Loch; Paketierung erfolgt erst nach `Test-PortableStage` |

### 13.4 Nachweis

| Szenario | Ergebnis |
|---|---|
| Asset-Build scheitert, Alt-Paket vorhanden | Exit 1, Alt-ZIP/`.sha256`/Alt-Verzeichnis byteidentisch, `dist`-EXE unverändert |
| Programm-Build scheitert, Alt-Paket vorhanden | Exit 1, Alt-Paket byteidentisch |
| Beide Schritte erfolgreich | Exit 0, gültiges ZIP mit Manifest/EXE/Sprachdatei/Assets, `.sha256` stimmt |
| `portable-release.ps1` mit fehlender Pflichtdatei | Exit 1, kein Paket erzeugt, Alt-Paket byteidentisch |
| Vollständiger Testlauf | `All tests passed.`, Exit 0 |

### 13.5 Abgrenzung

Nicht Gegenstand dieses Auftrags und weiterhin offen: Fehler **nach** einem erfolgreichen Build (z. B. spätere Versionsprüfung oder ZIP-Verifikation) löschen das alte Paket weiterhin vor dem Neuschreiben (Auditbefund N-40). Die hier geprüften Build-Fehler brechen davor ab.

### 13.6 Geänderte Dateien

| Datei | Änderung |
|---|---|
| `Create-PortableRelease.ps1` | `Invoke-RequiredBuildStep` ergänzt, beide Pflichtaufrufe mit Exit-Code-Prüfung |
| `tests\Run-ReleaseFailureTests.ps1` | neu: vier Sandbox-Szenarien mit SHA-256-Vergleich |
| `tests\Run-AllTests.ps1` | neuer Testschritt "Release failure tests" |
| `tests\Run-ToolingScriptTests.ps1` | neues Testskript in die Syntaxprüfung aufgenommen |
| `docs\VOLLAUDIT_20261125.md` | dieser Nachtrag, Statusvermerk bei H-05 |

---

## 14. Nachtrag TV-FIX-003 (2026-11-25): H-03 behoben

### 14.1 Ursache

`PopupForm_TrafficUsageMeasured` schrieb die Verbrauchsdaten synchron: `QueueUsage` sammelt, `FlushPending` öffnet die Datei, hängt an und wiederholt bei Fehlern mit `FileRetry` (50+150+300 ms `Thread.Sleep`). Bei gesperrter Datei blockierte damit **jedes** Messereignis ~0,53 s auf dem UI-Thread; der ausstehende Puffer wuchs unbegrenzt, weil der Fehler jede Sekunde erneut versucht wurde.

### 14.2 Lösung

| Baustein | Umsetzung |
|---|---|
| Nicht blockierender Messpfad | `QueueUsage` + `RequestFlush()`; `RequestFlush` setzt nur ein Signal (`AutoResetEvent`) und startet einmalig einen Hintergrund-Thread |
| Genau ein Vorgang | `operationGate` serialisiert Flush, Maintenance, Statistik (`GetSummaries`), Export (`ExportCsv`) und `ClearAll` |
| Begrenzte Wiederholung | Nach einem Fehlschlag 5 s, 10 s, 15 s … maximal 60 s Pause; ausstehende Zeilen bleiben im Puffer |
| Statistik/Export | gleiche Schranke; ausstehende Zeilen sind in den Summen enthalten, es entsteht kein Fenster ohne Zuordnung |
| Programmende | `Shutdown(5 s)`: Signal, Join des Workers, letzter Flush unter der Schranke |
| Kein stiller Verlust | Scheitert der letzte Flush, werden die Zeilen unverändert nach `Verbrauch.notgespeichert.txt` gerettet und protokolliert; `ClearAll` löscht auch diese Datei |

Datenformat, Anzeige und Messlogik sind unverändert.

### 14.3 Messung (30 s Dateisperre, isolierte Kopie der Assembly)

| Pfad | Messwert |
|---|---|
| alt: `QueueUsage` + `FlushPending` | 531–559 ms pro Ereignis, Ergebnis `False` |
| neu: `QueueUsage` + `RequestFlush` | 300 Ereignisse / 30 s: Median 7,3 ms, p95 8,8 ms, **max 11,6 ms** |
| Erholung nach Freigabe | 1,97 s bis Pending = 0 |
| Summen | 300 000 / 150 000 Bytes erwartet = gespeichert, 300 Zeilen, keine Rettungsdatei |
| Anteil der Speicherung | `RequestFlush` allein ≤ 0,6 ms; die restliche Zeit ist die bestehende Adapter-Schlüssel-Ermittlung in `QueueUsage` (mit `__AUTO__` ~7-17 ms, mit fester ID < 0,1 ms) |

Ein Lauf zeigte einen Ausreißer von 62,9 ms; die getrennte Messung zeigt, dass er aus der Adapter-Enumeration stammt, nicht aus dem Schreiben (das ist um Faktor >500 schneller).

### 14.4 Nebenläufigkeit

- `QueueUsage` bleibt unter `syncRoot`; Datei-I/O, Maintenance und Statistik unter `operationGate`.
- Sperrreihenfolge ist immer `operationGate` → `syncRoot`; `workerSync` wird nie verschachtelt gehalten.
- `FlushPendingLocked` hält die Schranke über Kopieren, Leeren und Anhängen — dadurch sieht `GetSummaries` nie einen Zustand, in dem Zeilen weder im Puffer noch in der Datei stehen.
- `lastMaintenanceUtc` liegt jetzt ebenfalls unter der Schranke (Altbefund 7).

### 14.5 Nachweis (Smoke-Tests, isolierte Verbrauchsdaten)

| Test | Prüft |
|---|---|
| `TestTrafficUsageBackgroundFlushStaysResponsive` | 30 s Sperre, 300 Ereignisse, max < 50 ms, danach exakte Bytesummen |
| `TestTrafficUsageBackgroundFlushHandlesConcurrentWriters` | 4 Threads × 250 Sätze: exakt 1000 Zeilen, keine Doppelbuchung |
| `TestTrafficUsageSummariesStayConsistentDuringBackgroundFlush` | Tagessummen wachsen monoton, Endsumme exakt |
| `TestTrafficUsageClearAllWaitsForBackgroundFlush` | Löschen während eines Flush, danach neue Daten korrekt |
| `TestTrafficUsageShutdownFlushesPendingRecords` | Beenden speichert ausstehende Sätze |
| `TestTrafficUsageShutdownKeepsPendingDataWhenFileIsLocked` | gesperrte Datei: Rettungsdatei mit allen Sätzen, Pending = 0 |

### 14.6 Abgrenzung

- Die Maintenance liest bei Dateien > 2 MB weiterhin alle 15 s die komplette Datei (H-04) — jetzt im Hintergrund, nicht mehr auf dem UI-Thread.
- Die Adapter-Schlüssel-Ermittlung in `QueueUsage` enumeriert bei `__AUTO__` die Netzwerkadapter; sie ist Bestandteil der Messlogik und wurde nicht verändert.
- Die Rettungsdatei wird beim nächsten Start automatisch übernommen (seit TV-FIX-003A, siehe §15); unlesbare Zeilen bleiben erhalten, und die Datei ist als `Verbrauch*.txt` von Release-Paketen ausgeschlossen.

### 14.7 Geänderte Dateien

| Datei | Änderung |
|---|---|
| `src\TrafficUsageLog.cs` | Hintergrund-Flush, `operationGate`, begrenzter Backoff, `Shutdown`, Rettungsdatei, Diagnose unter der Schranke |
| `src\TrafficViewContext.Popup.cs` | Messereignis ruft nur noch `RequestFlush()` |
| `src\TrafficViewContext.Usage.cs` | Statistik/Export ohne synchronen Flush, `lastTrafficUsageFlushUtc` entfällt |
| `src\TrafficViewContext.cs` | Programmende über `Shutdown(5 s)`, Feld entfernt |
| `tests\TrafficView.SmokeTests.cs` | sechs neue Nebenläufigkeits-/Blockadetests |
| `docs\VOLLAUDIT_20261125.md` | dieser Nachtrag, Statusvermerke zu H-03/H-04 und Altbefund 7/8 |

---

## 15. Nachtrag TV-FIX-003A (2026-11-25): Rettungsdaten und Integrität

### 15.1 Ausgangslage

TV-FIX-003 rettete nicht speicherbare Zeilen beim Beenden nach `Verbrauch.notgespeichert.txt`, übernahm sie aber nicht automatisch. Zusätzlich fehlte ein Test für den CSV-Export während eines laufenden Hintergrund-Flushs.

### 15.2 Automatische Übernahme beim Start

`TrafficViewContext` fordert die Übernahme unmittelbar nach dem Erzeugen des Verbrauchslogs an (`RequestRescueImport`); die Arbeit läuft im vorhandenen Hintergrundauftrag, der UI-Thread bleibt frei.

Ablauf der Übernahme (unter demselben Vorgangs-Lock wie Flush, Statistik, Export und Löschen):

1. Rettungsdatei lesen, Zeilen in gültig und ungültig trennen.
2. **Transaktion prüfen**: Eine Transaktionsdatei (`Verbrauch.notgespeichert.txt.meta`) hält Zeilenzahl, Prüfsumme und die exakte Byteposition des Anhangs in `Verbrauch.txt` fest. Nur dieser Nachweis entscheidet, ob bereits angehängt wurde.
3. Fehlt der Nachweis, werden **alle** gültigen Zeilen angehängt; Inhaltsgleichheit mit vorhandenen Zeilen gilt ausdrücklich **nicht** als Beweis (siehe §16).
4. Nachweis: Nach dem Anhängen werden die Bytes an der aufgezeichneten Position erneut gelesen und mit der Prüfsumme verglichen; erst dann wird die Rettungsdatei gelöscht.
5. Ungültige Zeilen bleiben in der Rettungsdatei erhalten (kein stilles Verwerfen).
6. Fehlschläge (gesperrte/fehlende Zieldatei, Lesefehler) lassen die Rettungsdatei unverändert und werden mit 2 s, 4 s, 8 s … maximal 60 s erneut versucht.

Damit sind Abstürze vor, während und nach dem Anhängen unkritisch: Der nächste Lauf prüft die aufgezeichnete Position und hängt nur an, wenn der Block dort fehlt.

### 15.3 Bestätigter und korrigierter Fehler: identische Zeilen

Die erste Umsetzung verglich Zeilen als Menge (`HashSet`). Vier Datensätze mit identischem Zeitstempel, Adapter und Bytewerten (auf Windows leicht möglich, weil `DateTime.UtcNow` in ~15-ms-Schritten läuft) kollabierten dadurch zu **einem** Eintrag — drei Viertel der geretteten Daten wären verloren gegangen.

Beleg: Rettungsdatei mit vier identischen Zeilen (je 40/20 Bytes) → nach der Übernahme stand **1** Zeile mit 40/20 in der Verbrauchsdatei statt **4** mit 160/80. Nach der Umstellung auf Vorkommens-Zählung: 4 Zeilen, 160/80. Der Fall ist als Regressionstest abgesichert (`TestTrafficUsageRescueFileIsImportedOnStartup` prüft drei identische Zeilen).

> **Überholt durch TV-FIX-003B (§16):** Auch die Vorkommens-Zählung konnte nicht unterscheiden, ob ein identischer Datensatz aus der Rettungsdatei stammt oder unabhängig entstanden ist. Ersetzt durch den Positions-/Transaktionsnachweis.

### 15.4 Shutdown-Härtung

- Überschreitet der Hintergrundauftrag die Frist (`Join` schlägt fehl), wird **kein Erfolg** mehr gemeldet und **nicht parallel** gerettet — beides könnte Zeilen doppelt schreiben. `Shutdown` gibt `false` zurück und protokolliert den Abbruch.
- Ist die Rettungsdatei nicht beschreibbar, bleibt `Shutdown` bei `false`; die Zeilen bleiben im Puffer und werden beim nächsten Versuch gespeichert. Ein Erfolg wird nur gemeldet, wenn die Daten nachweislich geschrieben wurden.

### 15.5 Nachweis (isolierte Läufe)

| Fall | Ergebnis |
|---|---|
| Neustart mit 5 geretteten Sätzen | Übernahme nach 55 ms, 5 Zeilen, 500/250 Bytes, Rettungsdatei entfernt |
| Abbruch nach dem Anhängen (Zeilen bereits in Datei, Rettungsdatei vorhanden) | Datei bleibt bei 3 Zeilen, 30/15 Bytes, keine Doppelbuchung |
| Gesperrte Zieldatei | Rettungsdatei bleibt; nach Freigabe genau einmal übernommen (2 Zeilen, 14/6) |
| Shutdown, Verbrauchs- **und** Rettungsdatei gesperrt | `false`, 1 060 ms, 4 Sätze bleiben pending; nach Freigabe `true`, 4 Zeilen |
| Shutdown, nur Verbrauchsdatei gesperrt | `true` über Rettungsdatei, 532 ms, 4 Zeilen gerettet |
| Übernahme dieser Rettungsdatei im nächsten Lauf | 4 Zeilen, 160/80 Bytes |
| CSV-Export während Hintergrund-Flush | 500 Datensätze, exakt 5 000/2 500 Bytes, keine Dubletten |

### 15.6 Geänderte Dateien

| Datei | Änderung |
|---|---|
| `src\TrafficUsageLog.cs` | `RequestRescueImport`, Übernahme mit Vorkommens-Zählung und Nachweis, Retry-Backoff, Shutdown-Härtung |
| `src\TrafficViewContext.cs` | Übernahme beim Start anfordern |
| `tests\TrafficView.SmokeTests.cs` | sieben neue Tests (Neustart, Idempotenz, Sperre, ungültige Zeilen, Rettung nicht schreibbar, Worker-Timeout, Export während Flush) |
| `docs\VOLLAUDIT_20261125.md` | dieser Nachtrag, Korrektur des §14.6-Hinweises |

---

## 16. Nachtrag TV-FIX-003B (2026-11-25): Transaktionsnachweis statt Inhaltsvergleich

### 16.1 Bestätigter Fehler

Die Vorkommens-Zählung aus TV-FIX-003A verglich **Inhalte**. Ein regulärer Datensatz und ein unabhängig entstandener Rettungsdatensatz mit identischem Zeitstempel, Adapter und Bytewerten galten dadurch als „bereits vorhanden" — der Rettungsdatensatz wurde verworfen und die Rettungsdatei anschließend gelöscht.

**Reproduktion** (identischer Ausgangszustand für beide Stände: `Verbrauch.txt` mit einem Datensatz, Rettungsdatei mit demselben Datensatz, Transaktionsdatei vorhanden):

| Stand | Zeilen in `Verbrauch.txt` | Download/Upload | Rettungsdatei |
|---|---|---|---|
| vorher (`cd5d18c`) | **1** (erwartet 2) | **50/25** (erwartet 100/50) | gelöscht → Datenverlust |
| nachher | **2** | **100/50** | gelöscht nach Nachweis |

### 16.2 Transaktionsmechanismus

Zusätzliche lokale Metadatei `Verbrauch.notgespeichert.txt.meta` (INI-Format, keine Änderung des Verbrauchsdatenformats):

```
version=1
lineCount=<Anzahl gültiger Zeilen>
payloadBytes=<Byteanzahl des Anhangs>
payloadSha256=<SHA-256 des Anhangs>
targetOffset=<Byteposition in Verbrauch.txt oder -1>
```

Ablauf beim Start (im Hintergrundauftrag, unter dem Vorgangs-Lock):

1. Metadaten lesen und mit dem Inhalt der Rettungsdatei vergleichen (Zeilenzahl + Prüfsumme).
2. Stimmen sie überein **und** liegt der Block mit dieser Prüfsumme exakt an `targetOffset` → die Transaktion ist bereits übernommen; nur noch aufräumen.
3. Sonst: Position bestimmen (inkl. CRLF, falls die Zieldatei ohne Zeilenumbruch endet), **Metadaten mit dieser Position vor dem Anhängen schreiben**, Block atomar anhängen, Position erneut prüfen.
4. Erst nach erfolgreichem Nachweis werden Rettungsdatei und Metadaten gelöscht.
5. Ohne gültige Metadaten wird **vollständig** angehängt (kein Verwerfen) und der Fall protokolliert; Inhaltsgleichheit zählt nie als Beweis.

### 16.3 Abbruchfenster

| Abbruchzeitpunkt | Zustand beim nächsten Start | Verhalten |
|---|---|---|
| vor dem Schreiben der Metadaten | Rettungsdatei ohne Metadaten | vollständig anhängen, protokollieren |
| nach Metadaten, vor dem Anhängen | Position zeigt ins Leere | Position neu bestimmen, einmal anhängen |
| während des Anhängens | Zieldatei alt oder neu (atomarer Ersatz) | Prüfung entscheidet, kein Teilstand |
| nach dem Anhängen, vor dem Löschen | Block an der Position vorhanden | nur aufräumen, keine Doppelbuchung |
| nach dem Löschen der Rettungsdatei | nur Metadaten übrig | Metadaten aufräumen |

### 16.4 Rotation und erneute Rettung

- Solange eine Transaktionsdatei existiert, wird die Wartung (`RunMaintenanceIfNeeded`) übersprungen: Eine Rotation würde die aufgezeichnete Byteposition verschieben und den Nachweis entwerten.
- Beim Beenden wird eine vorhandene Rettungsdatei zuerst abgeschlossen. Gelingt das nicht, werden die neuen Zeilen in eine **eigene** Rettungsdatei geschrieben (eigene Transaktion); offene Transaktionen werden nicht zusammengeführt (siehe §17).
- `ClearAll` löscht Rettungsdatei und Metadaten.

### 16.5 Nachweise (isolierte Läufe)

| Fall | Ergebnis |
|---|---|
| Unabhängig identischer Datensatz | vorher 1 Zeile/50 Bytes, nachher **2 Zeilen/100 Bytes** |
| Abbruch nach dem Anhängen (Position belegt) | 3 Zeilen/30 Bytes, Rettungsdatei entfernt, keine Doppelbuchung |
| Abbruch vor dem Anhängen (Position leer) | Anhang wird nachgeholt: 3 Zeilen/61/41 Bytes |
| Gesperrte Zieldatei | Rettungsdatei bleibt; nach Freigabe genau einmal |
| Erneute Rettung (zweiter Shutdown) | beide Generationen erhalten, 2 Zeilen/100/50 Bytes |
| Rotation bei offener Transaktion | alte Zeile bleibt in der Datei; erst nach Abschluss wird archiviert |
| CSV-Export während Flush | 500 Datensätze, exakt 5 000/2 500 Bytes |

### 16.6 Geänderte Dateien

| Datei | Änderung |
|---|---|
| `src\TrafficUsageLog.cs` | Transaktionsmetadaten, Positions-/Prüfsummennachweis, atomarer Anhang mit exakter Position, Wartungssperre bei offener Transaktion, Zusammenführung beim Beenden |
| `tests\TrafficView.SmokeTests.cs` | vier neue Tests (identische Datensätze, unterbrochener Anhang, Rotation, erneute Rettung); bestehende Rettungstests auf Transaktionen umgestellt |
| `docs\VOLLAUDIT_20261125.md` | dieser Nachtrag, §15.2/§15.3 als überholt markiert |

---

## 17. Nachtrag TV-FIX-003C (2026-11-25): Offene Transaktionen bleiben getrennt

### 17.1 Bestätigter Fehler

Beim Beenden wurden neue Rettungsdaten in eine **vorhandene** Rettungsdatei übernommen und die Metadaten auf „Position unbekannt" zurückgesetzt. War die darin beschriebene Transaktion bereits angehängt (nur das Aufräumen stand aus), verlor der nächste Import den Nachweis und buchte die alten Zeilen erneut.

**Reproduktion** (gleicher Ausgangszustand für beide Stände: `Verbrauch.txt` enthält Datensatz A, Rettungsdatei enthält A mit `targetOffset=0`; danach wird A's Datei gesperrt und ein neuer Datensatz B gerettet):

| Stand | Rettungsdateien | Zeilen in `Verbrauch.txt` | Download/Upload |
|---|---|---|---|
| vorher `b7a9849` | 1 (A+B zusammengeführt) | **3** (erwartet 2) | **160/80** (erwartet 110/55) |
| nachher | 2 (je eine Transaktion) | **2** | **110/55** |

A wurde also doppelt gebucht. Zusätzlich konnte ein fehlgeschlagenes Löschen der Rettungsdatei unbemerkt die Transaktionsinformation vernichten (`DeleteIfExists` schluckte den Fehler), was denselben Effekt beim nächsten Start hatte.

### 17.2 Korrektur

1. **Keine Zusammenführung:** Ist nach dem Abschlussversuch noch eine Rettungsdatei offen, werden die neuen Zeilen in eine eigene Datei `Verbrauch.notgespeichert.<id>.txt` mit eigener Metadatei geschrieben. Der Import verarbeitet **alle** Rettungsdateien (`Verbrauch.notgespeichert*.txt`), jede mit eigenem Positions-/Prüfsummennachweis.
2. **Löschfehler nicht mehr verschluckt:** `CompleteRescueImport` prüft, ob die Rettungsdatei wirklich entfernt wurde. Bleibt sie gesperrt, bleibt die Metadatei als Nachweis erhalten und der Import wird erneut versucht — kein zweiter Anhang.
3. **`ClearAll`** löscht alle Rettungsgenerationen samt Metadaten.

### 17.3 Fehlgeschlagener Shutdown im Anwendungscontroller

`TrafficViewContext.ExitThreadCore()` ignorierte das Ergebnis von `Shutdown()` — nicht gespeicherte Daten verschwanden stillschweigend (nur eine Logzeile). Jetzt wird bei `false` zusätzlich eine Warnmeldung angezeigt (`TrafficUsageLog.DescribeUnstoredUsage`), mit Anzahl der verlorenen Sätze oder einem allgemeinen Hinweis, wenn die Anzahl unbekannt ist. Die Meldungstexte sind über eine statische, testbare Funktion gekapselt.

### 17.4 Nachweise

| Fall | Ergebnis |
|---|---|
| Offene Transaktion + neuer Shutdown | 2 getrennte Rettungsdateien, danach 2 Zeilen/110/55 (vorher 3/160/80) |
| Löschen der Rettungsdatei gesperrt | Datei und Metadaten bleiben, kein zweiter Anhang (1 Zeile/70/35); nach Freigabe Aufräumen ohne Doppelbuchung |
| Feste Rettungsdatei gesperrt | neue Generation wird geschrieben, 3 Sätze erhalten, nach Import 3 Zeilen/120/60 |
| Zwei Shutdowns | zwei Transaktionen, nach Import 2 Zeilen/100/50 |
| Meldungstext | enthält die Anzahl bzw. den allgemeinen Hinweis |

### 17.5 Geänderte Dateien

| Datei | Änderung |
|---|---|
| `src\TrafficUsageLog.cs` | Rettungsdateien je Transaktion, Import über alle Dateien, Löschprüfung mit Metadaten-Erhalt, `DescribeUnstoredUsage`, `ClearAll` über alle Generationen |
| `src\TrafficViewContext.cs` | fehlgeschlagenes `Shutdown()` wird protokolliert und gemeldet |
| `tests\TrafficView.SmokeTests.cs` | drei neue Tests (offene Transaktion, Löschsperre, Meldung), zwei bestehende an die Getrennt-Strategie angepasst |
| `docs\VOLLAUDIT_20261125.md` | dieser Nachtrag, §16.4 korrigiert |

---

## 18. Nachtrag TV-FIX-004 (2026-11-25): H-04 behoben

### 18.1 Ursache

Nach jedem Anhängen prüfte der Flush die Dateigröße. Überschritt die aktive Datei 2 MB, wurde `lastMaintenanceUtc` auf `MinValue` gesetzt. Damit griff das 12-h-Gate nicht mehr, und **jeder** Flush (alle 15 s) startete `RotateActiveUsageFile` — ein vollständiges `File.ReadLines` plus `TryParseRecord` jeder Zeile. Archivieren konnte die Rotation in diesem Fall nichts, weil alle Zeilen innerhalb der Retention lagen; der Zustand blieb also dauerhaft.

### 18.2 Korrektur

`RunMaintenanceIfNeeded` entscheidet jetzt anhand kostengünstiger Zustandsabfragen:

| Prüfung | Aufwand |
|---|---|
| Offene Rettungstransaktion? | `File.Exists` auf die Metadatei (unverändert, blockiert Wartung) |
| 12-h-Gate | Zeitvergleich (unverändert) |
| Rotation nötig? | Dateigröße + **erste Zeile** der Verbrauchsdatei (eine Zeile lesen) |
| Kompression nötig? | Archivdatei vorhanden und > 0 Byte |

Vollständig gelesen wird nur noch, wenn die erste Zeile älter als die Retention ist, die Datei die Größenobergrenze überschreitet oder die erste Zeile unlesbar ist. Der Flush erzwingt keine Wartung mehr; `ForceMaintenanceSoon` ist entfallen.

Zusätzlich: Werden bei einer Rettungsübernahme Datensätze angehängt, die älter als die Retention sind, wird eine Wartung angefordert (sie stehen am Dateiende und wären über die erste Zeile nicht erkennbar).

Für Nachweis und Regression zählt `TrafficUsageLog` die vollständigen Analysen (`RotationScanCount`, `RotationScanBytes`, intern).

### 18.3 Messung (identische Bedingungen, 5,0 MB / 120 000 Zeilen, 30 Flush-Zyklen)

| Stand | Gesamtdauer | längster Zyklus | vollständige Analysen | gelesene Daten |
|---|---|---|---|---|
| vorher `30c381e` | **3 581 ms** | 245 ms | 30 (jeder Flush) | 30 × 5,0 MB |
| nachher | **143 ms** | 138 ms | **1** | 5,0 MB |

Summen und Datensatzanzahl sind in beiden Läufen identisch (120 030 Zeilen, 150 000/135 000 Bytes).

### 18.4 Nachweise (Tests)

| Test | Prüft |
|---|---|
| `TestTrafficUsageMaintenanceSkipsFullScanForRecentFile` | 12 Flushes, kleine aktuelle Datei → **0** Analysen, Summen exakt |
| `TestTrafficUsageMaintenanceScansLargeFileOnlyOnce` | 60 000 Zeilen / > 2 MB, 10 Flushes → **genau 1** Analyse, keine Datenlücke |
| `TestTrafficUsageMaintenanceRotatesRecordsOlderThanRetention` | alte Zeile wird archiviert und komprimiert, zweite Wartung scannt nicht erneut |
| `TestTrafficUsageMaintenanceRunsAfterRescueImportOfOldRecords` | nach Übernahme alter Rettungsdaten wird rotiert |
| bestehender Rotationstest mit offener Transaktion | Wartung bleibt gesperrt, bis die Transaktion abgeschlossen ist |

### 18.5 Geänderte Dateien

| Datei | Änderung |
|---|---|
| `src\TrafficUsageLog.cs` | Wartungsbedarf über erste Zeile/Größe/Archivgröße, `ForceMaintenanceSoon` entfernt, Rotationszähler, Wartungsanforderung nach Übernahme alter Datensätze |
| `tests\TrafficView.SmokeTests.cs` | vier neue Wartungstests |
| `docs\VOLLAUDIT_20261125.md` | dieser Nachtrag, H-04-Status auf behoben |

---

## 19. Nachtrag TV-FIX-005 (2026-11-25): H-01 behoben

### 19.1 Ursache

`Control_MouseUp` prüfte zuerst die Menü-Taste und kehrte dort zurück. Bei Standardbelegung ist die Menü-Taste `Left` — also dieselbe Taste, die den Ziehvorgang startet. Ein abgeschlossenes Ziehen landete damit im Menüzweig: kein `OnOverlayLocationCommitted`, kein `TryToggleTaskbarSectionModeFromLeftDrag`.

### 19.2 Korrektur

Die Entscheidung liegt in `OverlayMouseUpPolicy.Resolve` (neu, ohne WinForms-Abhängigkeit):

| isDragButton | isMenuButton | dragMoved | unterdrückt | Aktion |
|---|---|---|---|---|
| ja | ja | nein | nein | Menü |
| ja | ja | **ja** | egal | **Position übernehmen** |
| ja | ja | nein | ja | keine |
| ja | nein (gespiegelt) | nein | nein | keine |
| ja | nein (gespiegelt) | ja | egal | Position übernehmen |
| nein | ja (gespiegelt) | nein | nein | Menü |

`Control_MouseUp` führt nur noch die zurückgegebene Aktion aus. Im Commit-Pfad werden zuerst der ausstehende Versatz angewendet und die Taskleisten-Umschaltung ausgewertet (sie braucht den laufenden Ziehzustand), dann wird zurückgesetzt, neu gezeichnet und **genau einmal** `OnOverlayLocationCommitted()` ausgelöst.

Zusätzlich ist ein `MouseCaptureChanged`-Handler verdrahtet: Geht der Capture während eines Ziehens verloren (Alt-Tab, Escape, Fokusverlust), wird die Position übernommen, der Zustand zurückgesetzt und kein Menü geöffnet. Damit bleibt die Anzeige nicht mehr stehen (Auditbefund M-13).

### 19.3 Nachweis

| Prüfung | Ergebnis |
|---|---|
| `TestOverlayMouseUpPolicy` | sieben Fälle: Klick → Menü, Ziehen → Commit (auch bei identischer Taste), gespiegelte Tasten, unterdrücktes Menü, Ziehen öffnet nie ein Menü |
| Live-Test (neue Assembly, temporäre Portable-Kopie, simulierte Fensternachrichten) | Ziehen: Fenster (2363,1216) → (2381,1251), `HasSavedPopupLocation=1`, gespeicherte Position **2381/1251** = Fensterposition |
| Live-Test Klick/Rechtsklick | Prozessfenster 2 → 4 (Kontextmenü geöffnet), keine Positionsspeicherung |
| Live-Test Taskleiste | Overlay auf der Taskleiste, Linksziehen 150 px: `TaskbarPopupSectionMode` **RightOnly → Both** |

Hinweis zur Reproduktion: Das Testsystem läuft mit **gespiegelten Maustasten** (`SwapMouseButtons=1`), dort ist die Menü-Taste `Right` — der alte Fehlerpfad war lokal also nicht erreichbar. Der Fehler gilt für die Standardbelegung; er ist über den Kontrollfluss im Altcode und die Richtlinientests beider Belegungen belegt.

### 19.4 Geänderte Dateien

| Datei | Änderung |
|---|---|
| `src\OverlayMouseUpPolicy.cs` | neu: Aktionsentscheidung für das Loslassen der Maustaste |
| `src\TrafficPopupForm.InputDrag.cs` | `Control_MouseUp` über die Richtlinie, `Control_MouseCaptureChanged` für abgebrochene Ziehvorgänge |
| `src\TrafficPopupForm.Input.cs` | Capture-Änderung verdrahtet |
| `TrafficView.csproj` | neue Quelldatei eingetragen |
| `tests\Run-SmokeTests.ps1` | Richtlinienquelle in die Testkompilierung aufgenommen |
| `tests\TrafficView.SmokeTests.cs` | neuer Richtlinientest |
| `docs\VOLLAUDIT_20261125.md` | dieser Nachtrag, H-01 und M-13 auf behoben |

---

## 20. Nachtrag TV-P-01 (2026-11-25): Datensicherung und Datenrettung

Behandelt das Maßnahmenpaket P-01 des Plans: R-01, R-02, N-38, N-39, M-22, M-23.

### 20.1 Vollständige Nutzerdatenmenge

`Backup-UserData.ps1` sichert und prüft jetzt zusätzlich alle offenen Rettungsgenerationen und deren Metadaten:

- `Verbrauch.notgespeichert*.txt` (alle Generationen)
- `Verbrauch.notgespeichert*.txt.meta` (Transaktionsposition und Prüfsumme)

Die Sicherung prüft jede Kopie per SHA-256 gegen die Quelle; bei Abweichung wird der unvollständige Sicherungsordner entfernt und der Lauf bricht ab.

### 20.2 Konsistenz und kontrollierte Verweigerung

- Sicherung und Wiederherstellung verweigern den Lauf, solange `TrafficView.exe` **aus dem Zielordner** läuft (PID wird genannt). `-AllowRunningApp` erlaubt den Lauf bewusst mit Warnung.
- Ein fehlendes Manifest ist kein stiller Durchlauf mehr: ohne `-AllowMissingManifest` bricht der Restore ab, mit dem Schalter wird eine Warnung ausgegeben (N-39).

### 20.3 Reversible Wiederherstellung

Vor dem ersten Schreibzugriff wird der komplette aktuelle Nutzerdatenstand als `TrafficView_UserDataBackup_<zeit>_vor-restore` mit eigenem Manifest gesichert. Schlägt ein späterer Schritt fehl, werden alle bereits ersetzten Dateien aus diesem Stand zurückgeschrieben; nicht vorhandene Dateien werden entfernt. Nach erfolgreichem Restore werden Nutzerdateien, die nicht zur Sicherung gehören (z. B. alte `.gz`-Archive oder fremde Rettungsgenerationen), entfernt — sie liegen vollständig in der Vorher-Sicherung und könnten sonst doppelt gebucht werden.

### 20.4 Portable-Übernahme und Code-Restore

- `README.md` (DE und EN) und `README_EN.md` nennen die Rettungsdateien und `.meta` in der Umzugsliste (R-02).
- `Backup-CodeRepository.ps1`: Snapshot-Kopie nutzt `-Path` statt `-LiteralPath` mit Platzhalter (N-38); ein vorhandenes Zielverzeichnis wird nach `<ziel>.vor-restore-<zeitstempel>` umbenannt statt rekursiv gelöscht (M-23).

### 20.5 Nachweise (isolierte Testdaten)

| Test | Prüft |
|---|---|
| `Test-UserDataBackupIncludesRescueTransactions` | 9 Dateien inkl. zwei Rettungsgenerationen und zwei `.meta`: Manifest `FileCount=9`, alle Hashes identisch |
| `Test-UserDataRestoreRestoresRescueTransactionsAndRemovesStaleFiles` | Restore stellt alle 9 Dateien byteidentisch her, entfernt drei veraltete Dateien, Vorher-Sicherung enthält den überschriebenen Stand |
| `Test-UserDataRestoreInterruptedKeepsPreviousState` | gesperrte Zieldatei: Restore bricht ab, keine Datei verändert |
| `Test-UserDataRestoreRequiresManifest` | ohne Manifest Abbruch; mit `-AllowMissingManifest` erfolgreich |
| `Test-UserDataBackupRefusesRunningApp` | laufende `TrafficView.exe` im Zielordner: Abbruch; mit `-AllowRunningApp` erfolgreich |
| `Test-CodeRepositoryRestoreSafety` | Quelltextregression: kein `-LiteralPath` mit Platzhalter, kein rekursives Löschen, Umbenennen vorhanden |

### 20.6 Restproblem

- Die Wiederherstellung prüft die Zielumgebung nicht auf Schreibrechte im Voraus; ein Abbruch durch Rechte-/Platzmangel wird über die Vorher-Sicherung abgefangen, nicht verhindert.
- `Backup-UserData.ps1` und `Backup-CodeRepository.ps1` bleiben interaktive bzw. parametergetriebene Skripte ohne eigenen Test für den vollständigen Code-Restore-Ablauf (weiterhin N-43, Paket P-03).
- Die Standard-Ausgabepfade (`Ausgabe` vs. `01_Ausgabe`) sind weiterhin uneinheitlich (N-41, P-02).
  *Nachtrag:* mit TV-P-02 vereinheitlicht (§21.4).

---

## 21. Nachtrag TV-P-02 (2026-11-25): Release- und Build-Sicherheit

Behandelt das Maßnahmenpaket P-02: N-40, N-41, M-21, M-18, R-03, R-04.

### 21.1 Atomare Release-Erstellung (Gruppe A)

- `Create-PortableRelease.ps1` erstellt Verzeichnis, Manifest, ZIP und `.sha256` vollständig in `.staging-<id>` und prüft alles dort. Erst danach wird das vorhandene Paket nach `*.vorher-<id>` umbenannt, das neue eingesetzt und der alte Stand entfernt. Schlägt ein Schritt der Veröffentlichung fehl, werden bereits platzierte neue Dateien entfernt und die beiseitegelegten zurückbenannt.
- `portable-release.ps1` komprimiert in `<name>.tmp-<id>.zip`, prüft jedes Archiv (Pflichteinträge, keine privaten Dateien) und ersetzt das Ziel erst nach erfolgreicher Prüfung.
- Beide Skripte räumen ihre Staging-Reste im `finally` auf.

### 21.2 Datenschutz und Nutzerdaten (Gruppe B)

- Ausschluss und ZIP-Prüfung decken jetzt `Verbrauch.notgespeichert*` (alle Generationen), `*.meta` und `*.build_backup` ab — in `Create-PortableRelease.ps1` (Verzeichnis- und ZIP-Prüfung) und `portable-release.ps1` (Noise-Filter, Stage-Prüfung, ZIP-Prüfung).
- `build.ps1` löscht die Laufzeit-Logordner `dist\TrafficView` und `dist\Logs` nicht mehr; die nicht mehr benötigte Hilfsfunktion ist entfernt. Logs bleiben als Diagnosedaten erhalten und gelangen durch die Release-Filter nicht in Pakete.
- Die Schutzmechanismen aus P-01 (Rettungsdateien in Sicherung/Restore, Manifest-Pflicht, Vorher-Sicherung) sind unverändert.

### 21.3 Versionspflege (Gruppe C)

`Bump-Version.ps1` liest die aktuelle Version aus `AssemblyInfo.cs` und aktualisiert transaktional:

- `AssemblyInfo.cs` (`AssemblyVersion`/`AssemblyFileVersion`)
- `README.md` und `README_EN.md`: H1, `TrafficView_Portable_<version>`, `-Version <version>`
- `Manual.txt`: Kopfzeile `TrafficView <version>`
- vorhandene Verteilkopien `dist\README.md` und `dist\Manual.txt`

Alle Dateien behalten ihre BOM-Eigenschaft; bei einem Schreibfehler werden bereits geschriebene Dateien aus dem Speicher zurückgesetzt.

### 21.4 Ausgabepfade

`portable-release.ps1` nutzt jetzt wie `Create-PortableRelease.ps1` standardmäßig `01_Ausgabe` neben dem Repository (N-41). Die portable Skriptlogik (Staging, Standard-Einstellungen, ZIP-Inhalt) bleibt unverändert.

### 21.5 Nachweise (isolierte Sandboxen)

| Test | Ergebnis |
|---|---|
| Paketierungsfehler (Pflichtdatei fehlt) | Exit != 0, Alt-ZIP SHA-256 unverändert, Alt-Verzeichnis intakt, kein `.staging-*`-Rest |
| Veröffentlichungsfehler (Ziel-ZIP gesperrt) | Exit != 0, Alt-ZIP wiederhergestellt (Hash identisch), Alt-Verzeichnis wiederhergestellt |
| Datenschutz (Legacy-ZIP mit Rettungsdateien, Metadaten, `.build_backup`, `.gz`, Settings) | Exit 0, kein privater Eintrag in beiden ZIPs, Pflichteinträge vorhanden |
| Versionspflege 1.4.40 → 9.9.9 | AssemblyInfo, beide READMEs, Manual und `dist`-Kopien aktualisiert; alte Version in den Zielmustern verschwunden; BOM von `Manual.txt` erhalten |
| Build mit vorhandenen Logs | Logdatei und Inhalt bleiben erhalten |

### 21.6 Restproblem

- Die Release-Skripte prüfen vor dem Austausch nicht, ob das Zielvolume genügend Platz hat; ein Fehler wird über den Rollback aufgefangen.
- `Bump-Version.ps1` läuft weiterhin nicht in der Testkette der Release-Pipeline (N-44, P-03); der neue Sandbox-Test deckt die Ersetzungen ab.
---

## 22. Nachtrag TV-GROSS-001/B (2026-11-25): Verbrauchsdatenintegritaet

Behandelt das Paket P-04: N-01, N-11, N-13, N-14, M-24, R-05, R-07, R-08.

### 22.1 Adapter-Schluessel und Datensatzformat (N-01)

`TrafficUsageLog.GetAdapterKey` ersetzt ein `|` im Adapter-Schluessel durch `_` — sowohl beim Schreiben als auch beim Auswerten. Ein bearbeiteter `AdapterId` kann damit keine Zeile mehr in fuenf Felder zerlegen. Nachweis: `TestTrafficUsageSanitizesAdapterKeySeparator` (Zeile bleibt 4-feldrig, Summen exakt).

### 22.2 Wochenstart (N-11)

Wochensumme, CSV-"Beginn" und Anzeige rechnen jetzt fest ab Montag, unabhaengig von `CurrentCulture`. Nachweis: `TestTrafficUsageWeeklyStartIgnoresSystemRegion` (en-US, Mittwoch → Montag 23.11.2026).

### 22.3 Lesefehler und unvollstaendige Summen (N-13)

Die drei Quellen (komprimierte Archive, Archivdatei, aktive Datei) werden getrennt gelesen; ein defektes `.gz` betrifft nur noch dieses Archiv. `TrafficUsageSummaries.IsIncomplete` wird gesetzt, im Verbrauchsfenster als "(Summen unvollstaendig)" angezeigt und in der Diagnose ausgegeben. Nachweis: `TestTrafficUsageSummariesFlagBrokenCompressedArchive`.

### 22.4 Unlesbare Zeilen (N-14)

Beim Rotieren wandern unlesbare Zeilen ins Archiv, statt die aktive Datei dauerhaft zu vergroessern; sie bleiben als Rohdaten erhalten und werden nur einmal protokolliert. Nachweis: `TestTrafficUsageRotationMovesInvalidLinesToArchive`.

### 22.5 Loeschergebnis (M-24)

`DeleteDeleteBackups` propagiert Fehler; `ClearAll` meldet `false` und spielt die Sicherungen zurueck. Nachweis: `TestTrafficUsageClearAllReportsLockedFile`.

### 22.6 Rettungsdateien und Wartung (R-05, R-07, R-08)

- **R-05:** `TrafficUsageLog` registriert einen `ProcessExit`-Handler, der bei ausstehenden Zeilen einen Flush mit 2 s Frist versucht. Ein hartes `TerminateProcess` (Task-Manager) liefert dieses Ereignis nicht; das bleibt als dokumentiertes Restrisiko — dann greifen nur das 8-Datensaetze-/15-s-Intervall und die Rettungsdatei beim naechsten Start.
- **R-07:** Die Wartungssperre bei offener Transaktion bleibt (Bytepositions-Nachweis), wird aber sichtbar: Warnung, sobald die aktive Datei die Grenze ueberschreitet, plus Diagnosefelder `Usage maintenance blocked by rescue` und `Usage open rescue files`.
- **R-08:** Mehrere Rettungsgenerationen werden gezaehlt, protokolliert und in der Diagnose ausgewiesen. Eine harte Loeschgrenze gibt es bewusst nicht — sie wuerde Daten verwerfen, die noch uebernommen werden koennen.

Nachweis: `TestTrafficUsageDiagnosticsReportRescueState` (offene Rettungsdatei + Transaktion → Anzahl 1, Sperre `true`).

### 22.7 Restproblem

- R-05: Ein hartes Prozessende verliert weiterhin bis zu 8 Datensaetze bzw. 15 s.
- R-07: Bleibt die Uebernahme dauerhaft gescheitert, waechst die aktive Datei weiter (jetzt mit Warnung und Diagnose).
- R-08: Die Zahl der Rettungsgenerationen ist nicht begrenzt (bewusst, um keine Daten zu verwerfen).
---

## 23. Nachtrag TV-GROSS-001/C (2026-11-25): Einstellungen und Export

Behandelt das Paket P-07: M-01, M-02, M-09, M-19, M-26, N-12, N-64.

### 23.1 Transparenz (M-01, M-02)

- `CreateNormalizedForSave` klemmt die Transparenz nicht mehr auf 10-100, sondern auf 0-100; ein gespeichertes 0 % bleibt nach `Load()` 0 %.
- Der Dialog bekommt mit `PreviewTransparencySetting` eine reine Vorschau (Einstellung im Speicher, Anwendung im Fenster, kein Schreibvorgang). Erst `DialogResult.OK` ruft `ApplyTransparencySetting` und persistiert; Abbrechen stellt den Ausgangswert wieder her.

### 23.2 Speicherergebnis (M-19)

`MonitorSettings.Save()` liefert `bool`. Alle Aufrufer im Kontext nutzen `TrafficViewContext.PersistSettings()`; beim ersten Fehlschlag je Sitzung erscheint ein einmaliger Hinweis, der Fehler steht zusätzlich im Log.

### 23.3 Export (M-09, M-26, N-64, N-12)

- Der Fenster-Export prüft `TrafficUsageLog.IsInternalUsagePath` gegen aktive Datei, Archiv, Rettungsdateien, Transaktionen und komprimierte Archive.
- Geschrieben wird über `TrafficUsageLog.WriteLinesAtomically` (Temp-Datei + `File.Replace`, Fallback Copy für Dateisysteme ohne Replace).
- `TrafficUsageFormatter.EscapeCsvValue` neutralisiert Formelpräfixe (`= + - @`) und quotet Semikolon, Anführungszeichen und Zeilenumbrüche; `TrafficUsageLog.EscapeCsvValue` delegiert dorthin — eine Implementierung für beide Exporte.
- Exportbeträge werden mit `InvariantCulture` formatiert, die Anzeige bleibt bei `CurrentCulture`.

### 23.4 Nachweise

| Test | Ergebnis |
|---|---|
| 0 % Transparenz über Save/Load | bleibt 0 % |
| Gesperrte Einstellungsdatei | `Save()` = `false` |
| `EscapeCsvValue("=cmd")` | `'=cmd` |
| `EscapeCsvValue("a;b")` | `"a;b"` |
| `FormatAmount(1536)` invariant / de-DE | `1.5 KB` / `1,5 KB` |
| Exportziel `Verbrauch.txt` | `IsInternalUsagePath` = `true`, Export blockiert |
| `WriteLinesAtomically` | vollständiger Inhalt, kein `.tmp-*`-Rest, Ersetzen funktioniert |

### 23.5 Restproblem

- Der M-19-Hinweis ist ein modaler Dialog. Er erscheint nur beim ersten Fehlschlag je Sitzung, kann aber eine laufende Bedienung unterbrechen.
- `WriteLinesAtomically` fällt auf Dateisystemen ohne `File.Replace` auf Copy zurück; dort ist der Austausch nicht atomar, aber weiterhin vollständig.
---

## 24. Nachtrag TV-GROSS-001/D (2026-11-25): Pfade, Diagnose und Instanzschutz

Behandelt das Paket P-12: M-20, N-02, N-15, N-31.

### 24.1 Diagnose-Ziel (M-20)

`DiagnosticsExport.IsProtectedTargetPath` lehnt Verbrauchsdatei, Archiv, Rettungsdateien, Transaktionen, komprimierte Archive sowie Einstellungen und deren Sicherung ab. `WriteZip` prueft selbst und wirft; der Dialog prueft zusaetzlich vor beiden Zweigen (`.txt` und ZIP). Nachweis: `TestDiagnosticsExportProtectsInternalFiles` (ZIP auf `Verbrauch.txt` wird abgelehnt, regulaeres ZIP entsteht).

### 24.2 Popup-Koordinaten (N-02)

Der Konstruktor klemmt `PopupLocationX`/`PopupLocationY` auf -32000..32000. Damit gilt die Grenze auch fuer Werte aus einer bearbeiteten INI, nicht nur beim Speichern. Nachweis: `TestMonitorSettingsClampsStoredPopupLocation`.

### 24.3 Wurzelverzeichnis (N-15, widerlegt)

Gemessen: `NormalizePath("F:\")` liefert `F:`; `IsPathWithinBaseDirectory` vergleicht mit `F:` + `\` = `F:\` und trifft weiterhin alle Pfade unter dem Laufwerk. Die behauptete Luecke besteht nicht; keine Aenderung. Nachweis: `TestStoragePathContainment` und ein separates Messkript (`F:\x` → true, `C:\x` bei Basis `F:\a` → false).

### 24.4 Instanzschutz (N-31)

Der Mutex heisst jetzt `Global\TrafficView.SingleInstance`; bei fehlenden Rechten faellt `CreateSingleInstanceMutex` auf `Local\` zurueck und protokolliert das einmalig. Damit teilen sich Instanzen aus zwei Windows-Sitzungen denselben Schutz, solange der globale Namensraum verfuegbar ist.

### 24.5 Restproblem

- Das Klemmen auf ±32000 verhindert keine Fensterposition auf einem nicht angeschlossenen Monitor; die bestehende Fensterlogik bleibt zustaendig.
- `Global\`-Mutexe koennen in eingeschraenkten Umgebungen (Terminal Services, restriktive Richtlinien) verweigert werden; dann gilt wieder der sitzungslokale Schutz.
---

## 25. Nachtrag TV-GROSS-001/E (2026-11-25): Dialoge und Bedienbarkeit

Behandelt das Paket P-09: M-03, M-04, N-16..N-23, N-55, R-06.

### 25.1 Kalibrierung (M-03, M-04, N-16, N-17)

- Der Adapter-Speicherpfad wertet `Save()` aus und landet bei `false` im vorhandenen Fehlerpfad (Meldung, Dialog bleibt offen).
- Die Groessenbemessung nimmt die fehlenden realen Texte auf (`CompletedWithoutUsefulTrafficStatus`, `CloseHintDone`, `CloseHintWaiting`, `SaveAdapterFailed`); der Statuslabel bricht weiterhin mehrzeilig um.
- `Dispose` stoppt, entkoppelt und gibt den Kalibrierungs-Timer frei.
- Das Messergebnis landet in `calibratedSettings` und wird erst mit "Speichern" zu `SelectedSettings`; Schliessen uebernimmt keine unbetaetigten Messwerte mehr.

### 25.2 Dialoge (N-18, N-19, N-20, R-06)

- "Verbrauchsdaten loeschen" fragt vorher nach (Ja/Nein, Vorgabe Nein).
- Alle Dialoge sind nicht mehr `TopMost`; Calibrierung, Transparenz und Verbrauchsfenster bekommen das Popup als Owner, wenn es ein Handle hat.
- Sprache, Transparenz, Verbrauchsfenster und Kalibrierung setzen `AccessibleName`/`AccessibleRole`; Kalibrierungs-Buttons erhalten sie zentral in `ConfigureDialogButton`.
- Der Exit-Hinweis bei nicht gespeicherten Verbrauchsdaten ist ein BalloonTip statt einer modalen MessageBox; der Fehler bleibt im Log.

### 25.3 Layout (N-22, N-23, N-55)

- Der Branding-Kopf skaliert Hoehe, Logospalte und Panelbreite mit der Menueschrift (bei 100 % weiterhin 72/82/286).
- `ApplySettings` loest `ApplyDpiLayout` auch bei Skin- und Anzeigemoduswechsel aus.
- `ApplyDpiLayout` hebt `MinimumSize`/`MaximumSize` vor dem Setzen von `ClientSize` auf, damit ein kleinerer Vorgaenger-Skin die neue Groesse nicht klemmt.

### 25.4 Nachweise

| Test | Ergebnis |
|---|---|
| `TransparencyForm` | `TopMost` = `false`, `AccessibleName` gesetzt, Rolle Dialog |
| `UsageSummaryForm` | `TopMost` = `false`, Rolle Dialog |
| `CalibrationForm` | `TopMost` = `false`, Rolle Dialog |

Die Dialoge werden im Smoke-Test instanziiert und wieder freigegeben; die uebrigen Punkte sind Code-Belege.

### 25.5 Restproblem

- **N-21 bleibt offen (nicht bestaetigt):** Die Vermutung "doppelte DPI-Skalierung" liess sich ohne Messung bei 125/150/200 % nicht pruefen. Ein Eingriff an `AutoScaleMode`/`AutoScaleDimensions` ohne Messung haette das Risiko erhoeht. Restrisiko: Ueberlauf oder doppelte Skalierung bei hoeherer DPI.
- Die praktische Pruefung von Kalibrierung und Verbrauchsfenster (Klicken, Speichern, Loeschen) ist manuell und in diesem Lauf nicht erfolgt.
---

## 26. Nachtrag TV-GROSS-002 (2026-11-25): Abschluss der technischen Maßnahmen

### 26.1 Gruppe A — P-05 Taskleiste

| Befund | Status | Korrektur | Nachweis |
|---|---|---|---|
| M-11 | behoben | `LockBits` statt `GetPixel`, Intervall 350 → 700 ms | Messung 10,21 → 2,55 ms je Scan |
| M-12 | behoben | `Screen.FromRectangle(taskbarBounds)` statt Primärbildschirm | Code-Beleg |
| M-14 | behoben | automatischer Pfad ohne Dialog, Balloon im Kontext, Text über `UiLanguage` | Code-Beleg |
| M-15 | behoben | `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` mit `GetWindowRect`-Rückfall | Code-Beleg |
| N-25 | behoben | Pending wird ohne Vorgängerfenster zurückgenommen | Code-Beleg |
| N-27 | behoben | `SHAppBarMessage` liefert `UIntPtr` | Code-Beleg |
| N-29 | widerlegt | Pending-Abarbeitung liegt im `finally` des laufenden Aufrufs | Code-Prüfung |
| N-30 | behoben | `WndProc` mit lokalem `try/catch` und einmaliger Protokollierung | Code-Beleg |

**Messung:** `tests\Measure-TaskbarScan.ps1` vergleicht dieselbe Scan-Schleife auf 1920×48: `GetPixel` 10,21 ms, `LockBits` 2,55 ms je Scan (Faktor 4,0). Zusammen mit 700 ms statt 350 ms sinkt die Last pro Sekunde von rund 29 ms auf rund 3,6 ms.

### 26.2 Gruppe B — P-06 Adapter und Messgenauigkeit

| Befund | Status | Korrektur | Nachweis |
|---|---|---|---|
| M-06 | behoben | `CounterSource` im Snapshot, Baseline-Reset bei Quellenwechsel ohne Buchung | `TestTrafficBaselinePolicyHandlesSourceAndAdapterChanges` |
| M-07 | behoben | Baseline-Schlüssel ist `AdapterKey` (`NetworkInterface.Id`) statt Anzeigename | `TestTrafficBaselinePolicyKeepsSameDisplayNameButDifferentId` |
| M-08 | behoben | Wegfall des bestätigten Adapters durchläuft das 3-Sample-Fenster, liefert solange keinen Messwert | Code-Beleg |
| N-07 | behoben | Reset-Zweig setzt Labels und ruft `OnRatesUpdated`/`OnTrafficUsageMeasured(0,0)` | Code-Beleg |
| N-08 | behoben | Ratenberechnung ab 1 ms statt 100 ms Intervall | Code-Beleg |
| N-09 | behoben | Fehlerlog nennt den `GetIfEntry2`-Rückgabewert | Code-Beleg |

### 26.3 Gruppe C — P-10 Skin-System

| Befund | Status | Korrektur | Nachweis |
|---|---|---|---|
| M-16 | behoben | `Id` auf `[A-Za-z0-9_-]` (max. 64), Staging-Pfad gegen Skin-Ordner geprüft | Code-Beleg |
| M-17 | behoben | PNG-IHDR vor dem Dekodieren, Bitmap nur noch zur Gegenprobe | `TestSkinPngHeaderValidation` |
| N-33 | behoben | nur der echte Standardskin ist geschützt | Code-Beleg |
| N-34 | widerlegt | `skinItem.Visible = panelSkinMenuItems.Count > 0` blendet das Menü aus | Code-Prüfung |
| N-35 | behoben | der ClientSize-Parser liest weiter und nimmt den letzten Wert | Code-Beleg |
| N-36 | behoben | `-TargetSkinId` validiert und verwendet | `Test-ImportSkinRejectsInvalidTargetId` |
| N-37 | behoben | alter Skin wird beiseitegelegt, Rollback bei Fehler | `Test-ImportSkinRejectsInvalidTargetId` |

### 26.4 Gruppe D — P-08 Mehrsprachigkeit

| Befund | Status | Korrektur | Nachweis |
|---|---|---|---|
| M-05 | behoben | Skin-Fehlertexte über `UiLanguage` (11 Schlüssel) | INI-Abgleich |
| M-10 | behoben | `Calibration.CompletedWithoutUsefulTrafficStatus` und `Menu.About` in vier Sprachen | INI-Abgleich |
| N-47 | behoben | 33 ungenutzte Schlüssel × 4 entfernt | INI-Abgleich leer |
| N-48 | behoben | Abschnitt mit Kommentar, Wert-Trim, Duplikat-Warnung | `Test-LanguageFileSyntax` |
| N-49 | behoben | `Monitoring.AdapterAutomatic=Automatisch` (DE) | Code-Beleg |
| N-50 | behoben | `Transparency.Info` erklärt 0–100 % (DE) | Code-Beleg |

**INI-Prüfung:** 0 fehlende, 0 ungenutzte Schlüssel; UTF-8 ohne BOM; 4 Abschnitte; keine Duplikate.
### 26.5 Gruppe E — P-11 Rendering und Ressourcen

| Befund | Status | Korrektur |
|---|---|---|
| N-04 | behoben | Trimmen über `LockBits` (vorher 1 048 576 `GetPixel`), Klon wird mit dem PictureBox freigegeben |
| N-10 | behoben | NaN/Infinity auf 0, Einheitenschwelle 1023.95 statt 1024 |
| N-24 | behoben | `ScaleOffset` ohne Untergrenze für Koordinaten (`ScaleValue` bleibt für Größen) |
| N-52 | behoben | `InflateRectangle` verschiebt den Ursprung mit, wenn die Größe geklemmt wird |
| N-53 | behoben | Pfeil-/Pulsphase aus `animationElapsedSeconds` statt Wanduhr |
| N-54 | behoben | NaN/Infinity der Füllrate wird auf 0 gesetzt |
| N-57 | behoben | Fehlversuch wird nach 5 s erneut versucht (vorher bis Neustart nie) |
| N-60 | behoben | Panel-Einfärbung über `LockBits` statt `GetPixel`/`SetPixel` |
| N-62 | behoben | Ringglättung nur noch im 140-ms-Animations-Takt, nicht zusätzlich je Snapshot |
| N-63 | behoben | Schrittdeckel 250 ms pro Frame (kein Sprung nach Hide/Standby) |
| N-56 | nicht bestätigt | kein `Invalidate`/`Refresh` im Projekt; Last nur bei `WM_PAINT` |
| N-58 | nicht bestätigt | Cache-Dispose nur bei zwei Popup-Instanzen; im Betrieb eine Instanz |
| N-59 | nicht bestätigt | Allokationen ohne Leak, Pens/Pfade korrekt disposed — keine spekulative Mikrooptimierung |
| N-61 | nicht bestätigt | kein beobachtbarer GDI-Fehler; `try/finally` bleibt als Hygiene offen |

**Optik:** keine Layout-, Farb- oder Animationsparameter geändert; die Ringdarstellung bleibt unverändert.

### 26.6 Gruppe F — Restbefunde

| Punkt | Status | Ergebnis |
|---|---|---|
| N-43 | behoben | `Test-CodeRepositoryBackupSandbox` erzeugt in einer Sandbox ein echtes Git-Repo, führt das Backup aus und prüft Bundle, Manifest und ZIP. Der interaktive Restore bleibt Quelltextprüfung. |
| N-21 | nicht bestätigt | Ohne Änderung der System-DPI nicht messbar; keine Änderung an `AutoScaleMode`/`AutoScaleDimensions` (Risiko doppelter Skalierung). |
| N-02 | behoben | Konstruktor klemmt ±32000; `OnVisibleChanged` ruft zusätzlich `EnsureVisiblePopupLocation` — Positionen werden bei jeder geänderten Monitorlage geprüft. |
| R-05 | teilweise | `ProcessExit`-Hook und Speicherintervall 15 → 5 s; ein hartes `TerminateProcess` bleibt ohne Ereignis. |
| R-07 | teilweise | Wartungssperre bleibt (Bytepositions-Nachweis), Diagnose nennt jetzt das Alter der Transaktion in Minuten. |
| R-08 | teilweise | Generationen werden gezählt, protokolliert und diagnostiziert; keine Löschgrenze (bewusst, kein Datenverlust). |
| P-02/P-03 | behoben | `Publish-TempZipSet` legt beide Ziele beiseite und setzt beide ein; bei Fehler werden beide zurückgerollt. Test sperrt das zweite ZIP und prüft beide SHA-256. |
| P-01 | geprüft | `-AllowRunningApp` überspringt die Prozessprüfung bewusst, warnt und ist dokumentiert; kein Sicherheitsproblem. |
| P-09 | teilweise | Drei Dialoge werden im Smoke-Test instanziiert (Rolle, `TopMost`, `AccessibleName`); echte Klicks und die Maustastenbelegung sind nicht automatisiert. |
| Exit-Meldung | behoben | Der Hinweis wird als `TrafficView.exitwarnung.txt` abgelegt und beim nächsten Start als Balloon gezeigt; ein Balloon beim Beenden wurde vom sofortigen Dispose verschluckt. |

**Unvermeidbare Restrisiken:** Ein hartes Prozessende (Task-Manager, Stromausfall) kann bis zu 5 s bzw. 8 Datensätze kosten; ein dauerhaft ausgefallener Datenträger verhindert jede Persistenz; eine dauerhaft gesperrte Rettungsdatei blockiert die Archivierung weiterhin. Diese Fälle sind diagnostizierbar, aber nicht vollständig vermeidbar.

### 26.7 Gruppe G — P-13 Aufräumen

| Befund | Status | Korrektur |
|---|---|---|
| N-26 | behoben | nie gestarteter `manualDragMoveTimer` samt Konstante und Diagnoseeintrag entfernt |
| N-28 | behoben | immer-falscher Passiv-Overlay-Pfad, `WmNcHitTest`/`HtTransparent` und `SetLayeredWindowAttributes` entfernt |
| N-32 | behoben | `.gitignore` um `.build_backup`, `.txt_`, `.meta`, `Verbrauch.archiv.txt` und `Verbrauch.notgespeichert*` ergänzt |
| N-51 | behoben | `GetSummary` und `MatchesPeriod` entfernt; `ExportCsv` ist `internal` und als Test-API dokumentiert |

### 26.8 Gruppe H — Konsolidierung und Bewertung

**Zählung korrigiert.** Die frühere Übersicht (93) zählte die Detailtabelle unvollständig und ließ die acht R-Einträge aus Abschnitt 4 sowie einige behobene Altbefunde in der Detailtabelle auf „O" stehen. Maßgeblich sind jetzt Detailtabelle (95) plus R-01…R-08 (8) = **103 Befunde**:

| Status | Anzahl |
|---|---|
| behoben | 90 |
| teilweise behoben | 3 (R-05, R-07, R-08) |
| widerlegt | 4 (N-03, N-15, N-29, N-34) |
| nicht bestätigt / nicht relevant | 6 (N-06, N-21, N-56, N-58, N-59, N-61) |
| offen | 0 |

**Alle 13 Arbeitspakete:**

P-01 ✅ · P-02 ✅ · P-03 ✅ · P-04 ✅ · P-05 ✅ · P-06 ✅ · P-07 ✅ · P-08 ✅ · P-09 ✅ · P-10 ✅ · P-11 ✅ · P-12 ✅ · P-13 ✅

**Neue Fehler durch die Änderungen:** keine gefunden. Der vollständige Testlauf und `git diff --check` sind grün; die Dialoge werden instanziiert, der Legacy-Rollback und die Sprachendatei sind abgesichert.

**Qualitätsbewertung: 8 von 10.** Begründung: Datenintegrität, Release-Sicherheit, Adapterlogik, Export und Pfadeschutz sind jetzt durch Tests belegt; die Darstellung blieb unverändert. Abzug für die nicht automatisierte Bedienprüfung, die vier nicht bestätigten Rendering-Punkte und die verbleibenden Restrisiken bei hartem Prozessende und gesperrten Dateien.

**Freigabereife für 1.4.41:** technisch freigegeben. Offen sind ausschließlich dokumentierte Restrisiken und manuelle UI-Punkte; keine bekannten kritischen oder hohen Fehler.
---

## 27. Nachtrag TV-GROSS-003 (2026-11-25): Abschlusspruefung

### 27.1 Technische Absicherung

| Punkt | Ergebnis |
|---|---|
| Code-Repository-Restore | **Sandbox-Test ergaenzt** (`Test-CodeRepositoryRestoreSandbox`): echtes Repo, Backup, zweiter Commit, Restore mit Pipe-Eingaben; HEAD und Dateiinhalt wiederhergestellt, alter Stand als `*.vor-restore-*` erhalten. |
| Gefundener Fehler | `git checkout -b` nach `git init` scheiterte am bereits angelegten Branch und `ErrorActionPreference=Stop` brach am stderr ab. Behoben: lokaler Branch wird erkannt, `reset --hard` statt Doppelanlage, git-Aufrufe mit `Continue`; zusaetzlich brach `Backup-CodeRepository.ps1` in Repos ohne `origin` ab (jetzt abgesichert). |
| `-AllowRunningApp` | Backup-Manifest traegt jetzt `RunningAppWarning=1`; eine bewusst bei laufender App erstellte Sicherung ist damit nachvollziehbar markiert. |
| `TrafficView.exitwarnung.txt` | Enthaelt nur UTC-Zeit und eine generische Meldung (keine personenbezogenen Daten). Beide Release-Skripte schliessen sie aus Verzeichnis- und ZIP-Pruefung aus, `.gitignore` deckt sie ab. Nachweis: Datenschutz-Szenario legt die Datei in `dist` und findet sie in keinem ZIP. |
| Datenverlustgrenzen | Siehe 27.4. |

### 27.2 Praktische Pruefung (isolierte Portable-Kopie)

| Punkt | Ergebnis |
|---|---|
| Start | fuenf Starts, jeweils Prozess laeuft, Log `PortableMode=yes`, Startup bereit nach ~250 ms |
| Anzeigemodi | Standard, MiniGraph, MiniSoft, Simple, SimpleBlue gestartet; Screenshots zeigen unterschiedliche Darstellungen (Ring vs. blaues Panel) |
| Traffic | 30 MB Download: Anzeige 7,8 MB/s DL / 678 KB/s UL; `Verbrauch.txt` mit 38 Datensaetzen |
| Instanzschutz | zweite Instanz blockiert, Log-Eintrag vorhanden |
| Taskleiste | Start im Taskbar-Modus, eigenes Fenster sichtbar |
| Transparenz 0 % | Start ohne Fehler |
| Neustart | mit vorhandenen Daten erfolgreich |
| Nicht durchgefuehrt | Menue, Kalibrierungsdialog, CSV-Export, Loeschbestaetigung, Sprachwechsel, Skin-Auswahl (keine Skins), DPI 125/150/200, Maustasten |

**Testfehler korrigiert:** Ein erster Lauf schrieb `AdapterId=automatic` statt `__AUTO__` in die Test-INI; die App zeigte 0 B/s. Das war ein Fehler des Testaufbaus, nicht des Programms.

### 27.3 Auditabschluss

Zaehlung unveraendert: **103 Befunde**, 90 behoben, 3 teilweise (R-05, R-07, R-08), 4 widerlegt, 6 nicht bestaetigt/nicht relevant, 0 offen. Alle 13 Pakete abgeschlossen. Der vollstaendige Testlauf ist gruen; `git diff --check` ist 0.

### 27.4 Unvermeidbare Datenverlustgrenzen

- **Hartes Prozessende** (Task-Manager, Stromausfall): bis zu 5 s bzw. 8 Datensaetze; der `ProcessExit`-Hook greift nur bei regulaerem Ende.
- **Dauerhaft ausgefallener Datentraeger**: weder Flush noch Rettungsdatei moeglich; die Meldung wird beim naechsten Start nachgeholt, wenn der Datentraeger wieder schreibbar ist.
- **Dauerhaft gesperrte Rettungsdatei**: Die Archivierung bleibt gesperrt (Bytepositions-Nachweis), die Diagnose nennt Dateizahl und Alter der Transaktion.
- **Kein Zustand garantiert Datenverlustfreiheit**; die Grenzen sind bewusst konservativ (keine Loeschung ungesicherter Daten).
---

## 28. Nachtrag TV-GROSS-003 (2026-11-25): Befund aus der Artefaktabnahme

### 28.1 N-65 — GDI+ DrawArc wirft OutOfMemory bei 0,05-Grad-Boegen

**Beobachtung:** Der Start des frisch entpackten 1.4.41-Pakets erzeugte nach wenigen Sekunden `OutOfMemoryException` in `Graphics.DrawArc` (`RenderDynamicPopupSurface` → `DrawInterleavedTrafficRing` → `DrawRingSegment`). Der globale UI-Handler protokollierte den Fehler, der Frame brach ab. Der Fehler ist **auch in 1.4.40** reproduzierbar und war bisher unbekannt (N-59 hatte nur Allokationen, nicht die GDI+-Grenzwerte betrachtet).

**Ursache:** `NormalizeArcSweepAngle` erzwang als Untergrenze 0,05°. GDI+ `DrawArc` mit `SmoothingMode.AntiAlias` und einem derart kleinen Bogen meldet `OutOfMemory`. Die protokollierten Werte: `bounds=(107.5,20.5,57,57)`, `stroke=11`, `sweep=0.05`.

**Korrektur:**
- Mindest-Sweep 0,5° (unsichtbare Boegen werden uebersprungen).
- `AlignToHalfPixel`, `GetStableArcBounds`, `NormalizeArcAngle` und `NormalizeArcWeight` behandeln NaN/Infinity.
- Ein verbleibendes `DrawArc`-OOM wird pro Segment abgefangen und mit den Geometriewerten protokolliert, statt den Frame zu beenden.

**Nachweis:** 60 s Dauerlauf mit 30 MB Traffic in der isolierten Kopie: 0 ERROR, 0 OutOfMemory, 0 DrawArc-Warnungen. Screenshots zeigen den Ring mit echten Raten.

**Restrisiko:** Ein GDI+-Fehler ausserhalb dieser Schutzgrenzen bleibt theoretisch moeglich; er wird dann pro Segment protokolliert und die Anzeige laeuft weiter.

### 28.2 Nachtrag zur Zaehlung

Mit N-65 sind es **104 Befunde**: 91 behoben, 3 teilweise, 4 widerlegt, 6 nicht bestaetigt/nicht relevant, 0 offen.

---

## 29. Nachtrag TV-GROSS-004 (2026-11-26): Technische Restabsicherung

Ausgangscommit: `b48c139ab9da46bfa842a6602998d85da0ecf9ee` (Version 1.4.41).
Ziel: R-05, R-07, R-08 weiter absichern, Dateisystemfehler pruefen, Rendering-Restbefunde
nachpruefen. Praktische Bedienpruefung (Gruppe E) und DPI-Live-Pruefung (Gruppe F) wurden
auf ausdrueckliche Anweisung des Nutzers nicht per Maus/Tastatur auf dem produktiven Desktop
durchgefuehrt; sie werden unten als nicht geprueft gefuehrt.

### 29.1 R-05 — Datenverlustgrenze beim abrupten Ende

**Ursache der bisherigen Grenze:** Der Puffer wurde erst ab acht Datensaetzen oder nach fuenf
Sekunden geschrieben (`FlushPendingRecordThreshold = 8`, `FlushIntervalSeconds = 5`). Ein hartes
`TerminateProcess` verliert damit bis zu acht Datensaetze bzw. fuenf Sekunden; ein Stromausfall
zusaetzlich die noch nicht per `FlushToDisk` geschriebenen Bytes.

**Korrektur:**
- Schreibschwelle 8 → **1** Datensatz, Intervall 5 → **2** s. Jeder Messwert (Standard 1 s) wird
  sofort im Hintergrund geschrieben; der Messpfad bleibt unberuehrt (eigener Thread).
- `AppendAllLinesDirect` schreibt mit `FileStream.Flush(true)` (FlushToDisk) ab. Damit reicht
  ein Stromausfall hoechstens bis zum letzten abgeschlossenen Datensatz zurueck.

**Messung (`%TEMP%`, 200 Anhaenge je Verfahren):**

| Verfahren | Mittelwert je Datensatz |
|---|---|
| Anhang ohne FlushToDisk | 0,077 ms |
| Anhang mit FlushToDisk | 0,489 ms |

Bei einem Datensatz pro Sekunde sind das rund 0,5 ms/s Datentraegerzeit und rund ein zusaetzlicher
Schreibvorgang je Sekunde. Keine Blockade von UI- oder Messpfad.

**Nachweis:** `TestTrafficUsageFlushesSingleRecordImmediately` (ein Datensatz ist binnen zwei
Sekunden in der Datei, genau einmal).

**Restrisiko:** Ein hartes Ende zwischen `QueueUsage` und dem abgeschlossenen Schreibvorgang
kostet den letzten Datensatz. Datenverlustfreiheit ist technisch nicht garantierbar.

### 29.2 R-05/C — Speicherwachstum bei dauerhaftem Schreibfehler

**Korrektur:** Ueberschreitet der Puffer `MaxPendingRecordsInMemory = 4096` Zeilen, lagert der
Hintergrundauftrag die Zeilen in die Rettungsdatei aus (`TryPersistPendingToRescueFileLocked`).
Die Verbrauchsdatei bleibt unangetastet; nichts wird verworfen. Warnung einmalig
(`traffic-usage-pending-memory-limit`).

**Restrisiko:** Ist auch das Verzeichnis nicht beschreibbar, bleibt der Puffer im Speicher.

### 29.3 R-08 — Rettungsgenerationen

**Korrektur:** Existiert genau eine Rettungsdatei **ohne** Transaktionsdatei, wurde sie noch nie
uebernommen; die neuen Zeilen werden dann angehaengt und die Transaktion ueber den gesamten
Dateiinhalt neu geschrieben. Damit entsteht keine weitere Generation. Ist die Datei gesperrt,
bleibt der bisherige Weg (eigene Generation) erhalten - kein Datenverlust.

**Korrektur (Diagnose):** `TrafficUsageLogDiagnostics` fuehrt jetzt `OpenRescueFileBytes` und
`RescueStorageWarning`; die Diagnoseausgabe nennt Groesse und Warnstatus. Warnung ab 20 Dateien
oder 2 MiB (`traffic-usage-rescue-storage-warning`).

**Nachweis:** `TestTrafficUsageRescueAppendsToUnfinishedGeneration` (eine Datei, vier Datensaetze,
jeder genau einmal nach der Uebernahme), `TestTrafficUsageDiagnosticsReportsRescueBytes`.

**Bewusst unveraendert:** Keine Loeschgrenze fuer Rettungsgenerationen - eine Grenze wuerde
ungesicherte Daten verwerfen.

### 29.4 R-07 — Blockierte Archivierung

**Korrektur:** Bei offener Rettungstransaktion bleibt die Rotation der aktiven Datei gesperrt
(Bytepositions-Nachweis), die **Archivverdichtung** laeuft aber weiter, hoechstens alle zehn
Minuten (`BlockedMaintenanceRetryMinutes`). Das Archiv waechst damit nicht unbegrenzt weiter,
obwohl eine Uebernahme haengt.

**Nachweis:** `TestTrafficUsageCompressesArchiveWhileRescueTransactionIsOpen` (Rotation 0,
Archiv als `.gz` vorhanden, alter Datensatz enthalten, aktive Datei unveraendert).

**Restrisiko:** Die aktive Datei waechst weiter, bis die Uebernahme gelingt; das ist durch
Bytepositions-Nachweis und Warnung begruendet und wird nicht automatisch geloescht.

### 29.5 Gruppe D — Dateisystemfehler

| Fall | Nachweis | Ergebnis |
|---|---|---|
| Dateipfad durch Verzeichnis belegt (Schreiben unmoeglich) | `TestTrafficUsageRescuesWhenUsagePathIsNotAFile` | Shutdown rettet die Zeile, nach Freigabe wird sie genau einmal uebernommen |
| Abgeschnittene Mehrbyte-Sequenz am Dateiende | `TestTrafficUsageRecoversFromTruncatedMultibyteTail` | Zeile bleibt unlesbar, neue Zeile wird korrekt angehaengt, Summen exakt |
| Gesperrte Verbrauchsdatei | bestehende Tests + neuer Append-Test | Rettungsdatei, keine Doppelbuchung |
| Voller Datentraeger | **nicht simuliert** | ohne Volume-Quota/Adminrechte nicht ohne Eingriff in das System moeglich; der Fehlerpfad ist derselbe wie bei gesperrter Datei (IOException → Rescue) |
| Schreibgeschuetztes Verzeichnis (ACL) | **nicht simuliert** | wuerde eine Rechteaenderung am Testordner erfordern; gleicher Fehlerpfad (UnauthorizedAccessException → Rescue) |

### 29.6 Gruppe G — Rendering

- **N-66 (neu, behoben):** `GetStableArcBounds` prueft die Grenzen erst **nach**
  `AlignToHalfPixel`; NaN war dort bereits zu 0 geworden, `RectangleF.Empty` wurde nie erreicht.
  Die Rohwerte werden jetzt zuerst geprueft. Kein sichtbarer Unterschied im Normalbetrieb,
  aber der dokumentierte Schutz greift tatsaechlich.
- **Regressionstest:** `tests\Run-RenderingTests.ps1` prueft die echte Assembly per Reflektion:
  Sweep-Untergrenze fuer 36 001 Winkelwerte, 0,25-Grad-Raster, NaN/Infinity, Rechteck- und
  Strichnormalisierung, `InflateRectangle`-Zentrum. Zusaetzlich wird die GDI+-Grenze direkt
  getestet: 0,5 Grad wirft keinen Fehler. Der 0,05-Grad-Bogen loeste auf dieser Maschine kein
  `OutOfMemory` aus (umgebungsabhaengig); die Untergrenze ist unabhaengig davon durchgesetzt.
- **N-56, N-58, N-59, N-61:** erneut geprueft, weiterhin **nicht bestaetigt** (kein
  `Invalidate`/`Refresh`-Pfad, eine Popup-Instanz, kein beobachtbares GDI-Wachstum).
  Keine spekulative Aenderung.

### 29.7 Gruppe F — DPI und Mehrmonitor (nicht live geprueft)

**Code-Beleg zum Verdacht N-21 (doppelte DPI-Skalierung):**
- `TrafficPopupForm` verwendet `AutoScaleMode.None` und skaliert ausschliesslich manuell ueber
  `currentDpi`/`ScaleValue` - keine zweite Skalierung durch WinForms.
- `UsageSummaryForm`, `DialogForms`, `CalibrationForm` verwenden `AutoScaleMode.Dpi` bzw.
  `Font` und enthalten **keine** zusaetzliche DPI-Multiplikation (`DpiHelper`/`ScaleFloat`
  kommen dort nicht vor). Eine doppelte Skalierung ist damit ausgeschlossen.
- `AutoScaleDimensions` ist in diesen Dialogen nicht gesetzt. WinForms skaliert dann nicht
  relativ zu einer Design-DPI; das Risiko ist eine **zu kleine**, nicht eine doppelt skalierte
  Darstellung. Ohne Messung bei 125/150/200 Prozent wurde nichts geaendert.

**Nicht durchgefuehrt:** Live-Pruefung bei 125/150/200 Prozent, Mehrmonitorbetrieb,
Taskleistenposition auf entfernten Monitoren. Begruendung: erfordert Aenderungen an der
Systemanzeige bzw. echte Bedienung; auf Anweisung des Nutzers unterlassen.

### 29.8 Gruppe E — Praktische Bedienpruefung (nicht durchgefuehrt)

Nicht geprueft: Kontextmenue, Kalibrierung, Transparenzdialog, CSV-Export, Loeschbestaetigung,
Sprachwechsel, Skin-Auswahl, Maustastenbelegung, Fensterziehen.

**Begruendung:** Die Pruefung ist nur mit echter Maus-/Tastatureingabe auf dem laufenden Desktop
moeglich. Ein erster Versuch griff in die Arbeit des Nutzers ein (Mauszeiger, Fokus, fremde
Fenster) und wurde abgebrochen. Auf Anweisung des Nutzers werden keine Eingriffe mehr
vorgenommen. Die betroffenen Funktionen bleiben durch Code-Belege und die Smoke-Tests
abgesichert, aber **nicht** praktisch bestaetigt.

### 29.9 Zaehlung nach TV-GROSS-004

Mit N-66 sind es **105 Befunde**: 92 behoben, 3 teilweise (R-05, R-07, R-08),
4 widerlegt (N-03, N-15, N-29, N-34), 6 nicht bestaetigt/nicht relevant
(N-06, N-21, N-56, N-58, N-59, N-61), 0 offen.

**Qualitaetsbewertung: 8 von 10** (unveraendert). Begruendung: Persistenz, Rettung und
Rendering sind jetzt enger abgesichert und mit deterministischen Tests belegt; die praktische
Bedienpruefung und die DPI-Live-Messung fehlen weiterhin, und die verbleibenden Restrisiken
sind technisch nicht vollstaendig vermeidbar.
