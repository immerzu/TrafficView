# Audit-Maßnahmenplan TrafficView — TV-AUDIT-002

| Feld | Wert |
|---|---|
| Datum | 2026-11-25 |
| Repository | `F:\001_Coding_Projekte\TrafficView_Moi\TrafficView` |
| Branch | `main` |
| Ausgangscommit | `ab242cd190aa33e5bf6e9c15cb9eacc4cc457948` |
| Grundlage | `docs/VOLLAUDIT_20261125.md` (95 Befunde: H-01…H-05, M-01…M-26, N-01…N-64) |
| Berücksichtigte Fixes | TV-FIX-001 … TV-FIX-005 |
| Art | reine Analyse und Planung — keine Codeänderung |

---

## 1. Vorgehen beim Abgleich

1. Alle 95 Befund-IDs aus dem Auditbericht extrahiert (5 + 26 + 64).
2. Jeder Befund gegen den aktuellen Code geprüft: Datei/Zeile gelesen, nicht nur den Abschlussbericht übernommen. Bereits behobene Befunde wurden **nicht** neu auditiert, sondern nur gegen die Fix-Commits und den heutigen Code verifiziert.
3. Statuswerte: **behoben**, **teilweise behoben**, **offen**, **widerlegt**, **nicht relevant**.
4. Neue Risiken aus den fünf Fix-Runden wurden separat erfasst (Abschnitt 4) und den Paketen zugeordnet.
5. Priorität neu nach tatsächlichem Risiko (Eintrittswahrscheinlichkeit × Schaden), nicht nach der ursprünglichen Schweregradbezeichnung.

---

## 2. Gesamtzahlen

Der Auditbericht führt 95 IDs. Zwei davon sind keine eigenständigen Befunde:

- **N-05** ist ein Statusvermerk („AnimationTimer stoppt korrekt") und kein Mangel.
- **N-64** ist ein Duplikat von M-26 (zweite `EscapeCsvValue`-Variante).

Damit gilt: **93 eigenständige Befunde** (Stand nach TV-P-01).

| Status | Anzahl | IDs |
|---|---|---|
| behoben (inkl. N-65 aus TV-GROSS-003) | 91 | H-01…H-05, M-01…M-04, M-05…M-08, M-09, M-10…M-12, M-13…M-20, M-21…M-26, N-01…N-05, N-07…N-14, N-16…N-20, N-22…N-28, N-30…N-33, N-35…N-51, N-52…N-55, N-57, N-60, N-62…N-64, R-01…R-04, R-06 |
| teilweise behoben | 3 | R-05, R-07, R-08 |
| offen | 0 | – |
| widerlegt | 4 | N-03, N-15, N-29, N-34 |
| nicht bestätigt / nicht relevant | 6 | N-06, N-21, N-56, N-58, N-59, N-61 |
| **Summe** | **104** | |

Zusätzlich erfasst: **8 neue Risiken** aus den Fix-Runden (R-01…R-08); R-01 und R-02 sind mit TV-P-01 behoben, R-03/R-04 gehören zu P-02.

---

## 3. Vollständige Befundliste

Status: B = behoben, T = teilweise, O = offen, W = widerlegt, N = nicht relevant.
Prio: P1 = hoch, P2 = mittel, P3 = niedrig.

### 3.1 Hoch (H)

| ID | Befund (kurz) | Status | Prio | Paket |
|---|---|---|---|---|
| H-01 | Drag-Commit unerreichbar, Taskleisten-Umschaltung tot | B (TV-FIX-005) | – | – |
| H-02 | Build-Backup-Kaskade zerstört Nutzerdaten | B (TV-FIX-001) | – | – |
| H-03 | Flush blockiert UI ~0,5 s/s, Puffer unbegrenzt | B (TV-FIX-003) | – | – |
| H-04 | Vollständiger Datei-Parse alle 15 s | B (TV-FIX-004) | – | – |
| H-05 | Release ignoriert Build-Exit-Codes | B (TV-FIX-002) | – | – |

### 3.2 Mittel (M)

| ID | Befund (kurz) | Status | Prio | Paket |
|---|---|---|---|---|
| M-01 | Transparenz 0 % wird als 10 % gespeichert | B | P2 | P-07 |
| M-02 | Transparenz-Dialog speichert sofort, „Abbrechen" wirkungslos | B | P2 | P-07 |
| M-03 | Kalibrierung meldet Erfolg trotz Speicherfehler | B | P2 | P-09 |
| M-04 | Kalibrierungsdialog: fixe Größe vs. längere Texte | B | P3 | P-09 |
| M-05 | Skin-Fehlermeldungen hart deutsch | B (TV-GROSS-002) | P3 | P-08 |
| M-06 | Zählerquellen-Mix erzeugt dauerhafte Überzählung | B (TV-GROSS-002) | P2 | P-06 |
| M-07 | Baseline-Adapter-Schlüssel = Anzeigename | B (TV-GROSS-002) | P2 | P-06 |
| M-08 | Hysterese-Lücke beim Adapterwechsel | B (TV-GROSS-002) | P2 | P-06 |
| M-09 | Verbrauchsfenster-Export nicht atomar, kann Quelldatei überschreiben | B | P2 | P-07 |
| M-10 | Zwei verwendete Sprachschlüssel fehlen | B (TV-GROSS-002) | P3 | P-08 |
| M-11 | Taskleisten-Abtastung: Dauerlast auf dem UI-Thread | B (TV-GROSS-002) | P2 | P-05 |
| M-12 | Taskleisten-Abtastung nur Primärbildschirm | B (TV-GROSS-002) | P2 | P-05 |
| M-13 | Unterbrochener Maus-Capture friert Anzeige ein | B (TV-FIX-005) | – | – |
| M-14 | Modaler „Kein Platz"-Dialog im Timer, hart deutsch | B (TV-GROSS-002) | P2 | P-05 |
| M-15 | Maximierte Fenster gelten als Vollbild | B (TV-GROSS-002) | P2 | P-05 |
| M-16 | Skin-`Id` ohne Validierung → Pfad-Traversal | B (TV-GROSS-002) | P2 | P-10 |
| M-17 | Skin-PNG wird vor Größenprüfung dekodiert | B (TV-GROSS-002) | P2 | P-10 |
| M-18 | `Bump-Version` aktualisiert `Manual.txt`/Inline-Beispiele nicht | B (TV-P-02) | – | – |
| M-19 | Einstellungen werden stillschweigend nicht gespeichert | B | P2 | P-07 |
| M-20 | Diagnose-ZIP kann beliebige Dateien ersetzen | B | P2 | P-12 |
| M-21 | `.build_backup` im Portable-ZIP | B (TV-FIX-001 + TV-P-02) | – | – |
| M-22 | Restore überschreibt ohne Sicherung des Vorzustands | B (TV-P-01) | – | – |
| M-23 | Code-Restore löscht Zielverzeichnis rekursiv | B (TV-P-01) | – | – |
| M-24 | „Löschen" meldet Erfolg, Dateien bleiben | B | P2 | P-04 |
| M-25 | Encoding-Flip der Nutzerdateien im Build | B (TV-FIX-001) | – | – |
| M-26 | CSV-Formel-Injektion im Verbrauchsfenster-Export | B | P3 | P-07 |

### 3.3 Niedrig (N)

| ID | Befund (kurz) | Status | Prio | Paket |
|---|---|---|---|---|
| N-01 | `AdapterId` mit Pipe-Zeichen verwirft Datensätze | B | P3 | P-04 |
| N-02 | Popup-Koordinaten beim Laden nicht geklemmt | B | P3 | P-12 |
| N-03 | Font-Objekte nie disposed | W | – | – |
| N-04 | Logo-Trim-Klon nie freigegeben, 1 Mio. `GetPixel` | B (TV-GROSS-002) | P3 | P-11 |
| N-05 | AnimationTimer stoppt bei `!Visible` — Statusvermerk, kein Mangel | B | – | – |
| N-06 | `imageState` im `catch` nicht restauriert | N | – | – |
| N-07 | Baseline-Reset verwirft Intervall-Bytes | B (TV-GROSS-002) | P3 | P-06 |
| N-08 | Rate bei Intervall ≤ 100 ms verworfen | B (TV-GROSS-002) | P3 | P-06 |
| N-09 | `GetLastWin32Error()` statt Rückgabewert im Log | B (TV-GROSS-002) | P3 | P-06 |
| N-10 | Einheitenwechsel nach Rundung, NaN ungefiltert | B (TV-GROSS-002) | P3 | P-11 |
| N-11 | Wochenstart aus `CurrentCulture` | B | P3 | P-04 |
| N-12 | `FormatAmount` mit `CurrentCulture` im CSV | B | P3 | P-07 |
| N-13 | Lesefehler im Archiv setzt Summen auf 0 | B | P2 | P-04 |
| N-14 | Ungültige Zeilen werden nie entfernt | B | P3 | P-04 |
| N-15 | Pfadprüfung bricht im Laufwerkswurzel | W | P3 | P-12 |
| N-16 | Kalibrierungs-Timer nie disposed | B | P3 | P-09 |
| N-17 | `SelectedSettings` ohne „Speichern" bestätigt | B | P3 | P-09 |
| N-18 | „Verbrauchsdaten löschen" ohne Rückfrage | B | P2 | P-09 |
| N-19 | Dialoge `TopMost`, teils ohne Owner | B | P3 | P-09 |
| N-20 | Keine Barrierefreiheits-Attribute | B | P2 | P-09 |
| N-21 | Gemischte `AutoScaleMode` ohne `AutoScaleDimensions` | N | P3 | P-09 |
| N-22 | Branding-Kopfzeile mit festen Pixelmaßen | B | P3 | P-09 |
| N-23 | Layout/Fonts nach Skin-/Moduswechsel nicht neu berechnet | B | P2 | P-09 |
| N-24 | `ScaleValue` erzwingt Minimum 1 | B (TV-GROSS-002) | P3 | P-11 |
| N-25 | Z-Order-Reparatur bleibt „pending" | B (TV-GROSS-002) | P3 | P-05 |
| N-26 | `manualDragMoveTimer` wird nie gestartet | B (TV-GROSS-002) | P3 | P-13 |
| N-27 | `SHAppBarMessage` als 32-Bit deklariert | B (TV-GROSS-002) | P3 | P-05 |
| N-28 | Tote Pfade (Passiv-Overlay, Platzierung, P/Invokes) | B (TV-GROSS-002) | P3 | P-13 |
| N-29 | Vorzeitige `return`s überspringen Pending-Refresh | W | P3 | P-05 |
| N-30 | Kein lokales `try/catch` in `WndProc` | B (TV-GROSS-002) | P3 | P-05 |
| N-31 | Mutex nur sitzungslokal | B | P3 | P-12 |
| N-32 | `.gitignore`-Lücken (Archiv, `.txt_`, `.build_backup`) | B (TV-GROSS-002) | P2 | P-13 |
| N-33 | „Geschützter Skin" = Default-oder-erster | B (TV-GROSS-002) | P3 | P-10 |
| N-34 | `Skins\` leer → Skin-Menü ohne Einträge | W | P3 | P-10 |
| N-35 | Zwei `skin.ini`-Parser | B (TV-GROSS-002) | P3 | P-10 |
| N-36 | `-TargetSkinId` unbenutzt | B (TV-GROSS-002) | P3 | P-10 |
| N-37 | `Import-Skin` löscht vor dem Kopieren | B (TV-GROSS-002) | P3 | P-10 |
| N-38 | Code-Restore nutzt `-LiteralPath` mit Wildcard | B (TV-P-01) | – | – |
| N-39 | Backup ohne Manifest wird ohne Warnung zurückgespielt | B (TV-P-01) | – | – |
| N-40 | Release löscht Vorversion vor der Verifikation | B (TV-P-02) | – | – |
| N-41 | Zwei Release-Skripte, verschiedene Default-Ziele | B (TV-P-02) | – | – |
| N-42 | Test dupliziert die Build-Backup-Logik | B (TV-GROSS-001/A) | – | – |
| N-43 | Kein Funktionstest für Code-Backup, Bump nur Syntax | B (TV-GROSS-002) | P3 | P-03 |
| N-44 | Release-Pipeline führt keine Tests aus | B (TV-GROSS-001/A) | – | – |
| N-45 | CI minimal (Cache, Timeout, Rechte) | B (TV-GROSS-001/A) | – | – |
| N-46 | Smoke-Test-Double für `ResolveAdapterKey` | B (TV-GROSS-001/A) | – | – |
| N-47 | 33 ungenutzte Sprachschlüssel | B (TV-GROSS-002) | P3 | P-08 |
| N-48 | INI-Parser: Section-Kommentar, Duplikate, Trim | B (TV-GROSS-002) | P3 | P-08 |
| N-49 | Deutscher Wert eines Schlüssels ist englisch | B (TV-GROSS-002) | P3 | P-08 |
| N-50 | Deutscher Erklärtext nur Titelwort | B (TV-GROSS-002) | P3 | P-08 |
| N-51 | Toter Code mit Produktiv-Semantik | B (TV-GROSS-002) | P3 | P-13 |
| N-52 | `InflateRectangle` klemmt Größe, nicht Ursprung | B (TV-GROSS-002) | P3 | P-11 |
| N-53 | Pfeil-Animation an der Wanduhr | B (TV-GROSS-002) | P3 | P-11 |
| N-54 | NaN in der Füllrate nicht abgefangen | B (TV-GROSS-002) | P3 | P-11 |
| N-55 | `ClientSize` vor `MaximumSize` gesetzt | B | P3 | P-09 |
| N-56 | `OnPaintBackground` rendert in verworfenen DC | N | P3 | P-11 |
| N-57 | Asset-Cache versucht Laden nie erneut | B (TV-GROSS-002) | P3 | P-11 |
| N-58 | Statischer Bitmap-Cache: Dispose-Race | N | P3 | P-11 |
| N-59 | Per-Frame-Allokationen (Fonts, Pens, HBITMAP) | N | P3 | P-11 |
| N-60 | Panelhintergrund per `GetPixel`/`SetPixel` | B (TV-GROSS-002) | P3 | P-11 |
| N-61 | Zwei Zeichenroutinen ohne `try/finally` | N | P3 | P-11 |
| N-62 | Ring-Glättung doppelt pro Sekunde | B (TV-GROSS-002) | P3 | P-11 |
| N-63 | Rotations-`elapsedSeconds` unbegrenzt | B (TV-GROSS-002) | P3 | P-11 |
| N-64 | Zwei `EscapeCsvValue`-Varianten — Duplikat zu M-26 | B | – | – |

---

## 4. Neue Risiken aus den Fix-Runden (R-01…R-08)

| ID | Risiko | Beleg | Prio | Paket |
|---|---|---|---|---|
| R-01 | Rettungsdateien `.txt` und `.meta` fehlten in der Sicherung | `Backup-UserData.ps1` Dateiliste | **P1** | **behoben (TV-P-01)** |
| R-02 | Portable-Update-Anleitung nennt die Rettungsdateien nicht | `README.md:9-15`, `README_EN.md` | **P1** | **behoben (TV-P-01)** |
| R-03 | Release-Filter deckten `*.meta`/Rettungsdateien nicht ab | `portable-release.ps1`, `Create-PortableRelease.ps1` | P2 | **behoben (TV-P-02)** |
| R-04 | `build.ps1` löschte die Laufzeit-Logordner | `build.ps1` | P3 | **behoben (TV-P-02)** |
| R-05 | Ein hartes Prozessende (Task-Manager, Stromausfall) verliert den kompletten Pending-Puffer; die Rettung greift nur im regulären `Shutdown`. | `TrafficUsageLog.Shutdown`; kein Signal-Handler | P2 | **teilweise behoben (TV-GROSS-001/B, TV-GROSS-004)** — Schreibschwelle 1 Datensatz, Intervall 2 s, `FlushToDisk`; Verlustfenster jetzt ein Datensatz |
| R-06 | Modale Exit-Meldung konnte das Beenden blockieren | `TrafficViewContext.cs` | P3 | **behoben (TV-GROSS-001/E)**: BalloonTip statt MessageBox |
| R-07 | Solange eine Rettungstransaktion offen ist, wird die Wartung ausgesetzt. Bleibt die Übernahme dauerhaft gescheitert, wächst die aktive Datei unbegrenzt. | `TrafficUsageLog.RunMaintenanceIfNeeded` | P3 | **teilweise behoben (TV-GROSS-001/B, TV-GROSS-004)** — Rotation bleibt gesperrt, Archivverdichtung läuft alle 10 min weiter |
| R-08 | Mehrere Rettungsgenerationen können sich ansammeln (eine Datei je fehlgeschlagenem Shutdown, keine Obergrenze, keine Diagnose). | `TrafficUsageLog.CreateUniqueRescueFilePath` | P3 | **teilweise behoben (TV-GROSS-001/B, TV-GROSS-004)** — Anhängen an unübernommene Datei, Größen-/Anzahlwarnung; keine Löschgrenze |

> R-09 (Rotation bis zu 12 h verzögert) ist eine beabsichtigte Folge von TV-FIX-004 und wird nicht als Risiko geführt; die erste Zeile wird bei jeder Wartungsgelegenheit geprüft.

---

## 5. Arbeitspakete

Grundsätze: ein Paket = ein überprüfbarer Commit-Bereich, keine Überschneidung der Dateien, jede Korrektur mit Regressionstest. „Aufwand": S ≤ 0,5 Tag, M 0,5–1,5 Tage, L > 1,5 Tage.

### P-01 — Rettungsdaten in Sicherung, Restore und Update — **erledigt (TV-P-01)**

**Befunde:** R-01, R-02, N-38, N-39, M-22, M-23
**Stand 2026-11-25:** umgesetzt in `Backup-UserData.ps1`, `Backup-CodeRepository.ps1`, `README.md`, `README_EN.md`; sechs Regressionstests in `tests\Run-ToolingScriptTests.ps1`. Rettungsdateien und `.meta` sind Teil der Sicherung, die Wiederherstellung ist durch eine Vorher-Sicherung reversibel, veraltete Dateien werden nach dem Restore entfernt, ein fehlendes Manifest bricht ab (Ausnahme `-AllowMissingManifest`), laufende Anwendungen führen zur kontrollierten Verweigerung (Ausnahme `-AllowRunningApp`).
**Abhängigkeiten:** keine (erledigt; P-02 kann die abgestimmten Dateilisten nutzen).
**Restproblem:** siehe §20.6 im Auditbericht (Vorabprüfung der Schreibrechte fehlt, Code-Restore ohne eigenen Ablauf-Test).

### P-02 — Release und Versionspflege härten — **erledigt (TV-P-02)**

**Befunde:** N-40, N-41, M-21, M-18, R-03, R-04
**Stand 2026-11-25:** umgesetzt in `Create-PortableRelease.ps1`, `portable-release.ps1`, `Bump-Version.ps1`, `build.ps1`; drei Regressionstests in `tests\Run-ReleaseSafetyTests.ps1`, ein Log-Szenario in `tests\Run-BuildUserDataTests.ps1`. Pakete entstehen im Staging und werden erst nach vollständiger Prüfung veröffentlicht (mit Rollback), private Dateien (`Verbrauch.notgespeichert*`, `*.meta`, `*.build_backup`) sind in beiden Release-Pfaden ausgeschlossen, Logs bleiben erhalten, die Ausgabe ist einheitlich `01_Ausgabe`, der Versions-Bump deckt alle Dateien transaktional ab.
**Abhängigkeiten:** keine.
**Restproblem:** siehe §21.6 im Auditbericht (keine Platzprüfung; Bump weiterhin nicht Teil der Release-Pipeline, N-44/P-03).

### P-03 — Tests und CI aussagekräftig machen — **erledigt (TV-GROSS-001/A), N-43 teilweise**

**Befunde:** N-42, N-43, N-44, N-45, N-46
**Stand 2026-11-25:** Der Duplikat-Test ist entfernt (die echte `build.ps1` wird in `Run-BuildUserDataTests` geprüft), der Smoke-Test kompiliert die echte `NetworkSnapshot.cs`, `Create-PortableRelease.ps1` führt den vollständigen Testlauf als Pflichtschritt aus (Ausnahme `-SkipTests`, Rekursion durch Weitergabe an alle Testaufrufer ausgeschlossen), die CI hat `permissions`, Timeout, Concurrency, Umgebungsausgabe und Artefakt-Upload. `Bump-Version.ps1` wird funktional geprüft, `Backup-CodeRepository.ps1` nur per Quelltextprüfung.
**Abhängigkeiten:** keine.
**Restproblem:** Kein Ablauf-Test für den interaktiven Code-Repository-Restore (N-43, P3).

### P-04 — Verbrauchsdaten: Randfälle und Meldungen — **erledigt (TV-GROSS-001/B), R-05/R-07/R-08 teilweise**

**Befunde:** N-01, N-11, N-13, N-14, M-24, R-05, R-07, R-08
**Stand 2026-11-25:** `ClearAll` meldet Löschfehler (M-24); `IsIncomplete` kennzeichnet unvollständige Summen und wird im Fenster und in der Diagnose angezeigt (N-13); Adapter-Schlüssel wird entschärft (N-01); Wochenstart fest Montag (N-11); unlesbare Zeilen wandern beim Rotieren ins Archiv (N-14); `ProcessExit`-Hook (R-05), Wartungssperre und Rettungsgenerationen sind in Warnung und Diagnose sichtbar (R-07, R-08).
**Abhängigkeiten:** P-01 (erledigt).
**Prüfkriterien erfüllt:** Gesperrte Datei → `ClearAll` meldet Fehler; defektes `.gz` → Hinweis statt 0; Summen exakt (sechs neue Smoke-Tests).
**Restproblem:** Hartes `TerminateProcess` verliert bis zu 8 Datensätze/15 s (R-05); offene Transaktion sperrt die Rotation weiterhin (R-07); Rettungsgenerationen sind nicht zahlenmäßig begrenzt (R-08, bewusst).

### P-05 — Taskleiste — **erledigt (TV-GROSS-002)**

**Befunde:** M-11, M-12, M-14, M-15, N-25, N-27, N-29, N-30
**Stand 2026-11-25:** Abtastung über `LockBits` statt `GetPixel` (gemessen 10,21 → 2,55 ms je Scan), Intervall 350 → 700 ms (M-11); Taskbar-Monitor über `Screen.FromRectangle` (M-12); automatischer „Kein Platz"-Pfad ohne Dialog, Balloon über den Kontext, Text lokalisiert (M-14); Vollbild über `DWMWA_EXTENDED_FRAME_BOUNDS` (M-15); Z-Order-Pending wird ohne Vorgängerfenster zurückgenommen (N-25); `SHAppBarMessage` liefert `UIntPtr` (N-27); `WndProc` mit lokalem `try/catch` (N-30). N-29 ist widerlegt: die Pending-Abarbeitung liegt im `finally` des laufenden Aufrufs, die vorzeitigen Rückgaben sind Debounce oder setzen `pending`.
**Abhängigkeiten:** keine.
**Prüfkriterien erfüllt:** Scanlast rund 4× geringer je Durchlauf, 8× geringer pro Sekunde; kein Dialog ohne Nutzeraktion; maximiertes Fenster blendet das Overlay nicht mehr aus.
**Restproblem:** Taskleistenpositionen auf nicht angeschlossenen Monitoren bleiben von der bestehenden Fensterlogik abhängig.
### P-06 — Messgenauigkeit — **erledigt (TV-GROSS-002)**

**Befunde:** M-06, M-07, M-08, N-07, N-08, N-09
**Stand 2026-11-25:** `NetworkSnapshot` trägt `AdapterKey` und `CounterSource`; die Baseline-Policy setzt bei Quellenwechsel zurück, ohne zu buchen (M-06); die Baseline nutzt die stabile `NetworkInterface.Id` statt des Anzeigenamens (M-07); der Wegfall des bestätigten Adapters durchläuft dasselbe 3-Sample-Fenster und liefert währenddessen keinen Messwert (M-08); der Reset-Zweig aktualisiert Labels, `OnRatesUpdated` und `OnUsageMeasured` (N-07); Raten werden ab 1 ms Intervall berechnet (N-08); der `GetIfEntry2`-Fehlerlog nennt den Rückgabewert statt `GetLastWin32Error` (N-09).
**Abhängigkeiten:** keine.
**Prüfkriterien erfüllt:** Adapter- und Quellenwechsel setzen die Baseline ohne Buchung zurück; Namens-Reuse wird über die Id erkannt; zwei neue deterministische Policy-Tests.
**Restproblem:** Hotplug und Roaming sind nur über die Policy-Tests abgedeckt, nicht mit echter Hardware.
### P-07 — Export, Transparenz und Einstellungen — **erledigt (TV-GROSS-001/C)**

**Befunde:** M-01, M-02, M-09, M-19, M-26, N-12, N-64
**Stand 2026-11-25:** Transparenz 0 % bleibt erhalten (M-01); der Dialog schreibt erst bei „Speichern", Abbrechen stellt den Ausgangswert wieder her (M-02); der Fenster-Export prüft alle internen Verbrauchsdateien und schreibt über Temp + Replace (M-09); `Save()` liefert `bool`, `PersistSettings()` warnt einmalig sichtbar (M-19); eine `EscapeCsvValue`-Implementierung mit Formelschutz (M-26, N-64); Exportbeträge in `InvariantCulture`, Anzeige bleibt kulturgebunden (N-12).
**Abhängigkeiten:** P-04 (erledigt).
**Prüfkriterien erfüllt:** 0 % über Save/Load; gesperrte Einstellungsdatei → `false` + Hinweis; Export auf `Verbrauch.txt` blockiert; `=cmd` wird entschärft (drei neue Smoke-Tests).
**Restproblem:** Der M-19-Hinweis ist ein modaler Dialog und erscheint nur einmal je Sitzung.

### P-08 — Mehrsprachigkeit — **erledigt (TV-GROSS-002)**

**Befunde:** M-05, M-10, N-47, N-48, N-49, N-50
**Stand 2026-11-25:** 18 fehlende Schlüssel in vier Sprachen ergänzt (M-05, M-10 inkl. Skin-Fehlertexte); 33 ungenutzte Schlüssel × 4 entfernt (N-47); der Parser akzeptiert Abschnittszeilen mit Kommentar, trimmt Werte und protokolliert doppelte Schlüssel (N-48); `Monitoring.AdapterAutomatic` ist deutsch (N-49); `Transparency.Info` erklärt den Wertebereich (N-50).
**Abhängigkeiten:** keine.
**Prüfkriterien erfüllt:** Schlüsselabgleich Code↔INI leer; `Test-LanguageFileSyntax` prüft Abschnitte, Duplikate, UTF-8 ohne BOM.
### P-09 — Dialoge, Layout und Barrierefreiheit — **erledigt (TV-GROSS-001/E), N-21 offen**

**Befunde:** M-03, M-04, N-16, N-17, N-18, N-19, N-20, N-21, N-22, N-23, N-55, R-06
**Stand 2026-11-25:** Kalibrierung meldet Speicherfehler (M-03), bemisst alle realen Texte (M-04), gibt den Timer frei (N-16) und übernimmt Messwerte erst mit „Speichern" (N-17); Löschen fragt nach (N-18); Dialoge sind nicht mehr `TopMost` und haben einen Owner (N-19); `AccessibleName`/`AccessibleRole` sind gesetzt (N-20); Branding-Kopf skaliert mit der Schrift (N-22); Skin-/Moduswechsel lösen das Layout neu aus (N-23); Grenzen werden vor `ClientSize` aufgehoben (N-55); der Exit-Hinweis wird als Marker abgelegt und beim nächsten Start als Balloon gezeigt (R-06).
**Abhängigkeiten:** P-07, P-12 (erledigt).
**Prüfkriterien teilweise erfüllt:** Screenreader-Namen vorhanden (drei Dialoge im Smoke-Test instanziiert); die DPI-Prüfung bei 125/150/200 % steht aus.
**Restproblem:** N-21 (doppelte DPI-Skalierung) ist nicht bestätigt und bleibt ohne Änderung; die praktische Bedienprüfung von Kalibrierung und Verbrauchsfenster ist manuell. Bei TV-GROSS-002 wurden Kalibrierung, Transparenz und Verbrauchsfenster im Smoke-Test instanziiert (Rollen, `TopMost`, `AccessibleName`), aber nicht mit echten Klicks bedient.

### P-10 — Skin-System — **erledigt (TV-GROSS-002), N-34 widerlegt**

**Befunde:** M-16, M-17, N-33, N-34, N-35, N-36, N-37
**Stand 2026-11-25:** `Id` wird auf `[A-Za-z0-9_-]` beschränkt und der Staging-Pfad zusätzlich gegen den Skin-Ordner geprüft (M-16); PNG-Abmessungen kommen aus dem IHDR-Header vor dem Dekodieren (M-17); nur der echte Standardskin ist geschützt, „mindestens einer bleibt" deckt den Rest (N-33); ein Parser gewinnt bei doppeltem `ClientSize` konsistent (N-35); `-TargetSkinId` wird validiert und verwendet (N-36); der Import legt den alten Skin beiseite und rollt bei Fehler zurück (N-37). N-34 ist widerlegt: `skinItem.Visible` hängt an `panelSkinMenuItems.Count`, das Menü erscheint ohne Skins nicht.
**Abhängigkeiten:** keine.
**Prüfkriterien erfüllt:** Traversal-Id wird ignoriert; übergroßes PNG bricht am Header ab; ein neuer PNG-Header-Test.
**Restproblem:** Es werden weiterhin keine Skin-Ressourcen ausgeliefert; das Menü bleibt ohne installierte Skins ausgeblendet.
### P-11 — Rendering und Ressourcen — **erledigt (TV-GROSS-002), 4 Befunde nicht bestätigt**

**Befunde:** N-04, N-10, N-24, N-52, N-53, N-54, N-56, N-57, N-58, N-59, N-60, N-61, N-62, N-63
**Stand 2026-11-25:** Trimmen und Panel-Einfärbung über `LockBits`, Logo-Klon wird mit dem PictureBox freigegeben (N-04, N-60); NaN und Einheitenschwelle (N-10, N-54); `ScaleOffset` ohne Untergrenze (N-24); `InflateRectangle` verschiebt den Ursprung mit (N-52); Animationszeit statt Wanduhr (N-53); Cache versucht Fehlschläge alle 5 s erneut (N-57); Ringglättung nur im Animations-Takt (N-62); Schrittdeckel 250 ms (N-63). N-56, N-58, N-59, N-61 sind nicht bestätigt (kein `Invalidate`-Pfad, nur eine Instanz, kein Leak, kein beobachtbarer GDI-Fehler).
**Abhängigkeiten:** keine.
**Prüfkriterien erfüllt:** Optik unverändert (keine Layout-/Farbänderung), Smoke-Tests grün.
**Restproblem:** Die vier nicht bestätigten Punkte bleiben ohne Änderung; N-61 (try/finally) bleibt als Hygiene offen.
### P-12 — Pfade und Diagnose — **erledigt (TV-GROSS-001/D), N-15 widerlegt**

**Befunde:** M-20, N-02, N-15, N-31
**Stand 2026-11-25:** Diagnose-ZIP und `.txt`-Export blockieren interne Ziele (M-20); Popup-Koordinaten werden im Konstruktor geklemmt, also auch beim Laden (N-02); der Mutex liegt in `Global\` mit `Local\`-Rückfall (N-31). N-15 ist widerlegt: `NormalizePath("F:\")` ergibt `F:`, aber `StartsWith("F:" + "\")` bleibt für alle Pfade unter dem Laufwerk wahr (nachgemessen).
**Abhängigkeiten:** P-07 (erledigt).
**Prüfkriterien erfüllt:** ZIP auf `Verbrauch.txt` wird abgelehnt; editierte INI kann das Overlay nicht mehr offscreen setzen (Klemmen auf ±32000).
**Restproblem:** Das Klemmen auf ±32000 verhindert keine Position auf einem nicht angeschlossenen Monitor; die bestehende Fensterlogik bleibt zuständig.

### P-13 — Aufräumen — **erledigt (TV-GROSS-002)**

**Befunde:** N-26, N-28, N-32, N-51
**Stand 2026-11-25:** ungenutzter Drag-Timer samt Konstante und Diagnosetext entfernt (N-26); immer-falscher Passiv-Overlay-Pfad, `HtTransparent`/`WmNcHitTest` und ungenutztes `SetLayeredWindowAttributes` entfernt (N-28); `.gitignore` deckt `.build_backup`, `.txt_`, `.meta`, `Verbrauch.archiv.txt` und Rettungsdateien ab (N-32); `GetSummary` und `MatchesPeriod` entfernt, `ExportCsv` als `internal` dokumentiert (N-51).
**Abhängigkeiten:** keine.
**Prüfkriterien erfüllt:** Build ohne ungenutzte Member; `git status` nach einem Lauf sauber.
---

## 6. Abhängigkeiten und Reihenfolge

```
P-03
P-04 ──► P-07 ──┬──► P-12 ──► P-09
                └──► P-09

unabhängig, parallel möglich: P-05, P-06, P-08, P-10, P-11
P-13 zuletzt (Dateilisten aus P-01/P-02)
```

Hinweis: **P-12 muss vor P-09 laufen** — beide ändern `MonitorSettings` (Popup-Koordinaten-Clamp bzw. Einstellungs-/Dialogpfad); die Clamp-Korrektur zuerst vermeidet doppelte Arbeit an derselben Datei.

**Empfohlene Bearbeitungsreihenfolge**

1. ~~P-01 (Rettungsdaten in Sicherung/Restore/Update)~~ — erledigt mit TV-P-01.
2. ~~P-02 (Release atomar, Filter, Version, Log-Ordner)~~ — erledigt mit TV-P-02.
3. P-03 (Tests/CI) — prüft die gehärtete Release-Pipeline ab.
4. P-04 (Verbrauch-Randfälle) — gleiche Dateien wie die erledigte Rettungslogik.
5. P-07 (Export/Einstellungen) — baut auf P-04 auf.
6. P-06 (Messgenauigkeit) — parallel zu 4/5 möglich, andere Dateien.
7. P-05 (Taskleiste) — parallel möglich.
8. P-12 (Pfade/Diagnose) — nach P-07, **vor** P-09.
9. P-09 (Dialoge/A11y) — nach P-07 und P-12.
10. P-10 (Skins) — parallel.
11. P-08 (i18n) — parallel, jederzeit.
12. P-11 (Rendering) — zuletzt nach Messung.
13. P-13 (Aufräumen) — Abschluss.
14. **Freigabe:** Gesamtprüfung (vollständiger Testlauf, manuelle UI-Punkte), Version 1.4.41, Portable-Paket in `F:\001_Coding_Projekte\TrafficView_Moi\01_Ausgabe`.

**Parallelisierung:** drei Ströme möglich — A: P-01→P-02→P-03; B: P-04→P-07→P-09→P-12; C: P-05/P-06/P-10/P-11/P-08. P-13 und die Freigabe laufen seriell am Ende.

---

## 7. Neu priorisierte Befunde (Abweichungen zur Auditbewertung)

> Stand nach TV-P-02: N-40, N-41, M-18 und M-21 sind inzwischen behoben; die Tabelle dokumentiert die damalige Neubewertung.

| Befund | Audit | Neu | Begründung |
|---|---|---|---|
| N-40 | Niedrig | **P1** | Zerstört bei einem späten Fehler das vorhandene Release; kein Backup, keine Wiederherstellung. |
| N-44 | Niedrig | **P1** | Ohne Testlauf in der Release-Pipeline ist jede andere Absicherung umgehbar. |
| M-24 | Mittel | P2 (hoch in P-04) | Meldet Erfolg, obwohl Daten bleiben — Datenschutz/Erwartung. |
| N-42 | Niedrig | P2 | Der Test prüft eine Kopie; die echte Build-Logik ist ungetestet. |
| N-18 | Niedrig | P2 | Ein Klick löscht die gesamte Historie ohne Rückfrage. |
| N-20 | Mittel | P2 (unverändert) | Barrierefreiheit bleibt offen, kein Regressionsrisiko. |
| M-21 | Mittel | P3 | Ursache (Build-Backups) ist beseitigt; Restrisiko nur für Altdateien. |
| N-03 | Niedrig | widerlegt | Messung: kein GDI-Wachstum, Font hat Finalizer. |
| N-15 | Niedrig | widerlegt | Nachgemessen: `NormalizePath("F:\")` ergibt `F:`, `StartsWith("F:" + "\")` bleibt dennoch für alle Pfade unter dem Laufwerk wahr. |
| N-06 | Niedrig | nicht relevant | Äußeres `finally` stellt den Zustand wieder her. |

---

## 8. Begründete Verzichte

| Befund | Entscheidung | Begründung |
|---|---|---|
| H-01…H-05, M-13, M-18, M-21, M-22, M-23, M-25, N-38, N-39, N-40, N-41, N-05 | kein Paket | Behoben und mit Regressionstests abgesichert; kein erneutes Audit nötig. |
| N-03 | kein Paket | Auswirkung widerlegt (GDI-Zähler konstant, Finalizer vorhanden). Ein Dispose-Umbau wäre reine Kosmetik. |
| N-06 | kein Paket | Der äußere `finally`-Block restauriert den Grafikzustand; kein beobachtbarer Effekt. |
| M-21 (Rest) | P-02, niedrig | Neue `.build_backup`-Dateien entstehen nicht mehr; der Filter wird nur der Vollständigkeit halber ergänzt. |
| N-09, N-10, N-26, N-28, N-51, N-53, N-62 | P-13/P-11, niedrig | Reine Log-/Kosmetik-/Tote-Code-Themen ohne Datenrisiko; mit TV-GROSS-002 umgesetzt. |
| N-21, N-56, N-58, N-59, N-61 | kein Paket | Nicht bestätigt: DPI-Vermutung ohne Messung, kein Invalidate-Pfad, eine Instanz, kein Leak, kein beobachtbarer GDI-Fehler. Keine spekulative Änderung. |
| N-29, N-34 | kein Paket | Widerlegt: Pending-Abarbeitung im `finally`, Skin-Menü wird ohne Einträge ausgeblendet. |

---

## 9. Abschlussplan

| Schritt | Inhalt | Nachweis |
|---|---|---|
| A1 | Vollständiger Testlauf `tests\Run-AllTests.ps1` | Exit 0 |
| A2 | Manuelle UI-Punkte aus `docs\ui-release-checklist.md` (DPI 100/125/150, Taskleiste, Skin, Menü) | Protokoll in `docs\manual-test-log.md` |
| A3 | `Bump-Version.ps1 -Version 1.4.41` | `AssemblyInfo.cs`, beide README, `Manual.txt` konsistent |
| A4 | `Create-PortableRelease.ps1` nach `F:\001_Coding_Projekte\TrafficView_Moi\01_Ausgabe` | ZIP + `.sha256`, `release-manifest.json` ohne private Dateien |
| A5 | Prüfung des Pakets (SHA-256, Manifest, keine `Verbrauch*`/`*.meta`) | Bericht im Abschluss |

Voraussetzung für A3/A4: P-01, P-02 und P-03 sind abgeschlossen, damit das Paket die gehärtete Pipeline nutzt.

**Stand 2026-11-25 nach TV-GROSS-002:** A1 ist grün (siehe Abschlussbericht). A2 bleibt manuell offen (DPI 100/125/150, Taskleiste, Skin-Menü, Maustasten). A3–A5 gehören zum gesonderten Release-Auftrag; die Version bleibt bei 1.4.40.

---

## 10. Umfang dieses Schritts

Nur diese Datei ist neu. Kein Produktcode, keine Version, kein Push/Tag/Release.

| Datei | Art | Zeilenbereich |
|---|---|---|
| `docs\AUDIT_MASSNAHMENPLAN_20261125.md` | neu | 1 – Ende |

