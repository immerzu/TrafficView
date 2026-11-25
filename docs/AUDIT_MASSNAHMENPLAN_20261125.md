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
| behoben | 11 | H-01…H-05, M-13, M-22, M-23, M-25, N-38, N-39 |
| teilweise behoben | 1 | M-21 |
| offen | 79 | siehe Abschnitt 3 |
| widerlegt | 1 | N-03 |
| nicht relevant | 1 | N-06 |
| **Summe** | **93** | |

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
| M-01 | Transparenz 0 % wird als 10 % gespeichert | O | P2 | P-07 |
| M-02 | Transparenz-Dialog speichert sofort, „Abbrechen" wirkungslos | O | P2 | P-07 |
| M-03 | Kalibrierung meldet Erfolg trotz Speicherfehler | O | P2 | P-09 |
| M-04 | Kalibrierungsdialog: fixe Größe vs. längere Texte | O | P3 | P-09 |
| M-05 | Skin-Fehlermeldungen hart deutsch | O | P3 | P-08 |
| M-06 | Zählerquellen-Mix erzeugt dauerhafte Überzählung | O | P2 | P-06 |
| M-07 | Baseline-Adapter-Schlüssel = Anzeigename | O | P2 | P-06 |
| M-08 | Hysterese-Lücke beim Adapterwechsel | O | P2 | P-06 |
| M-09 | Verbrauchsfenster-Export nicht atomar, kann Quelldatei überschreiben | O | P2 | P-07 |
| M-10 | Zwei verwendete Sprachschlüssel fehlen | O | P3 | P-08 |
| M-11 | Taskleisten-Abtastung: Dauerlast auf dem UI-Thread | O | P2 | P-05 |
| M-12 | Taskleisten-Abtastung nur Primärbildschirm | O | P2 | P-05 |
| M-13 | Unterbrochener Maus-Capture friert Anzeige ein | B (TV-FIX-005) | – | – |
| M-14 | Modaler „Kein Platz"-Dialog im Timer, hart deutsch | O | P2 | P-05 |
| M-15 | Maximierte Fenster gelten als Vollbild | O | P2 | P-05 |
| M-16 | Skin-`Id` ohne Validierung → Pfad-Traversal | O | P2 | P-10 |
| M-17 | Skin-PNG wird vor Größenprüfung dekodiert | O | P2 | P-10 |
| M-18 | `Bump-Version` aktualisiert `Manual.txt`/Inline-Beispiele nicht | O | P2 | P-02 |
| M-19 | Einstellungen werden stillschweigend nicht gespeichert | O | P2 | P-07 |
| M-20 | Diagnose-ZIP kann beliebige Dateien ersetzen | O | P2 | P-12 |
| M-21 | `.build_backup` im Portable-ZIP | T (TV-FIX-001) | P3 | P-02 |
| M-22 | Restore überschreibt ohne Sicherung des Vorzustands | B (TV-P-01) | – | – |
| M-23 | Code-Restore löscht Zielverzeichnis rekursiv | B (TV-P-01) | – | – |
| M-24 | „Löschen" meldet Erfolg, Dateien bleiben | O | P2 | P-04 |
| M-25 | Encoding-Flip der Nutzerdateien im Build | B (TV-FIX-001) | – | – |
| M-26 | CSV-Formel-Injektion im Verbrauchsfenster-Export | O | P3 | P-07 |

### 3.3 Niedrig (N)

| ID | Befund (kurz) | Status | Prio | Paket |
|---|---|---|---|---|
| N-01 | `AdapterId` mit Pipe-Zeichen verwirft Datensätze | O | P3 | P-04 |
| N-02 | Popup-Koordinaten beim Laden nicht geklemmt | O | P3 | P-12 |
| N-03 | Font-Objekte nie disposed | W | – | – |
| N-04 | Logo-Trim-Klon nie freigegeben, 1 Mio. `GetPixel` | O | P3 | P-11 |
| N-05 | AnimationTimer stoppt bei `!Visible` — Statusvermerk, kein Mangel | – | – | – |
| N-06 | `imageState` im `catch` nicht restauriert | N | – | – |
| N-07 | Baseline-Reset verwirft Intervall-Bytes | O | P3 | P-06 |
| N-08 | Rate bei Intervall ≤ 100 ms verworfen | O | P3 | P-06 |
| N-09 | `GetLastWin32Error()` statt Rückgabewert im Log | O | P3 | P-06 |
| N-10 | Einheitenwechsel nach Rundung, NaN ungefiltert | O | P3 | P-11 |
| N-11 | Wochenstart aus `CurrentCulture` | O | P3 | P-04 |
| N-12 | `FormatAmount` mit `CurrentCulture` im CSV | O | P3 | P-07 |
| N-13 | Lesefehler im Archiv setzt Summen auf 0 | O | P2 | P-04 |
| N-14 | Ungültige Zeilen werden nie entfernt | O | P3 | P-04 |
| N-15 | Pfadprüfung bricht im Laufwerkswurzel | O | P3 | P-12 |
| N-16 | Kalibrierungs-Timer nie disposed | O | P3 | P-09 |
| N-17 | `SelectedSettings` ohne „Speichern" bestätigt | O | P3 | P-09 |
| N-18 | „Verbrauchsdaten löschen" ohne Rückfrage | O | P2 | P-09 |
| N-19 | Dialoge `TopMost`, teils ohne Owner | O | P3 | P-09 |
| N-20 | Keine Barrierefreiheits-Attribute | O | P2 | P-09 |
| N-21 | Gemischte `AutoScaleMode` ohne `AutoScaleDimensions` | O | P3 | P-09 |
| N-22 | Branding-Kopfzeile mit festen Pixelmaßen | O | P3 | P-09 |
| N-23 | Layout/Fonts nach Skin-/Moduswechsel nicht neu berechnet | O | P2 | P-09 |
| N-24 | `ScaleValue` erzwingt Minimum 1 | O | P3 | P-11 |
| N-25 | Z-Order-Reparatur bleibt „pending" | O | P3 | P-05 |
| N-26 | `manualDragMoveTimer` wird nie gestartet | O | P3 | P-13 |
| N-27 | `SHAppBarMessage` als 32-Bit deklariert | O | P3 | P-05 |
| N-28 | Tote Pfade (Passiv-Overlay, Platzierung, P/Invokes) | O | P3 | P-13 |
| N-29 | Vorzeitige `return`s überspringen Pending-Refresh | O | P3 | P-05 |
| N-30 | Kein lokales `try/catch` in `WndProc` | O | P3 | P-05 |
| N-31 | Mutex nur sitzungslokal | O | P3 | P-12 |
| N-32 | `.gitignore`-Lücken (Archiv, `.txt_`, `.build_backup`) | O | P2 | P-13 |
| N-33 | „Geschützter Skin" = Default-oder-erster | O | P3 | P-10 |
| N-34 | `Skins\` leer → Skin-Menü ohne Einträge | O | P3 | P-10 |
| N-35 | Zwei `skin.ini`-Parser | O | P3 | P-10 |
| N-36 | `-TargetSkinId` unbenutzt | O | P3 | P-10 |
| N-37 | `Import-Skin` löscht vor dem Kopieren | O | P3 | P-10 |
| N-38 | Code-Restore nutzt `-LiteralPath` mit Wildcard | B (TV-P-01) | – | – |
| N-39 | Backup ohne Manifest wird ohne Warnung zurückgespielt | B (TV-P-01) | – | – |
| N-40 | Release löscht Vorversion vor der Verifikation | O | **P1** | P-02 |
| N-41 | Zwei Release-Skripte, verschiedene Default-Ziele | O | P3 | P-02 |
| N-42 | Test dupliziert die Build-Backup-Logik | O | P2 | P-03 |
| N-43 | Kein Funktionstest für Code-Backup, Bump nur Syntax | O | P3 | P-03 |
| N-44 | Release-Pipeline führt keine Tests aus | O | **P1** | P-03 |
| N-45 | CI minimal (Cache, Timeout, Rechte) | O | P3 | P-03 |
| N-46 | Smoke-Test-Double für `ResolveAdapterKey` | O | P3 | P-03 |
| N-47 | 33 ungenutzte Sprachschlüssel | O | P3 | P-08 |
| N-48 | INI-Parser: Section-Kommentar, Duplikate, Trim | O | P3 | P-08 |
| N-49 | Deutscher Wert eines Schlüssels ist englisch | O | P3 | P-08 |
| N-50 | Deutscher Erklärtext nur Titelwort | O | P3 | P-08 |
| N-51 | Toter Code mit Produktiv-Semantik | O | P3 | P-13 |
| N-52 | `InflateRectangle` klemmt Größe, nicht Ursprung | O | P3 | P-11 |
| N-53 | Pfeil-Animation an der Wanduhr | O | P3 | P-11 |
| N-54 | NaN in der Füllrate nicht abgefangen | O | P3 | P-11 |
| N-55 | `ClientSize` vor `MaximumSize` gesetzt | O | P3 | P-09 |
| N-56 | `OnPaintBackground` rendert in verworfenen DC | O | P3 | P-11 |
| N-57 | Asset-Cache versucht Laden nie erneut | O | P3 | P-11 |
| N-58 | Statischer Bitmap-Cache: Dispose-Race | O | P3 | P-11 |
| N-59 | Per-Frame-Allokationen (Fonts, Pens, HBITMAP) | O | P3 | P-11 |
| N-60 | Panelhintergrund per `GetPixel`/`SetPixel` | O | P3 | P-11 |
| N-61 | Zwei Zeichenroutinen ohne `try/finally` | O | P3 | P-11 |
| N-62 | Ring-Glättung doppelt pro Sekunde | O | P3 | P-11 |
| N-63 | Rotations-`elapsedSeconds` unbegrenzt | O | P3 | P-11 |
| N-64 | Zwei `EscapeCsvValue`-Varianten — Duplikat zu M-26 | – | – | – |

---

## 4. Neue Risiken aus den Fix-Runden (R-01…R-08)

| ID | Risiko | Beleg | Prio | Paket |
|---|---|---|---|---|
| R-01 | Rettungsdateien `.txt` und `.meta` fehlten in der Sicherung | `Backup-UserData.ps1` Dateiliste | **P1** | **behoben (TV-P-01)** |
| R-02 | Portable-Update-Anleitung nennt die Rettungsdateien nicht | `README.md:9-15`, `README_EN.md` | **P1** | **behoben (TV-P-01)** |
| R-03 | `.gitignore` und Release-Filter decken `*.meta` nicht ab; `portable-release.ps1` filtert nur `Verbrauch*.txt`/`.gz`. Metadaten (Transaktionsposition, Prüfsumme) können ins ZIP oder Repo gelangen. | `.gitignore:16`; `portable-release.ps1:213-238`; `Create-PortableRelease.ps1:218-238` | P2 | P-02 |
| R-04 | `build.ps1` löscht bei jedem Build die Laufzeit-Logordner `dist\TrafficView` und `dist\Logs`. Diagnosedaten eines Fehlers sind danach weg. | `build.ps1:650-651` | P3 | P-02 |
| R-05 | Ein hartes Prozessende (Task-Manager, Stromausfall) verliert den kompletten Pending-Puffer; die Rettung greift nur im regulären `Shutdown`. | `TrafficUsageLog.Shutdown`; kein Signal-Handler | P2 | P-04 |
| R-06 | `ExitThreadCore` zeigt bei fehlgeschlagenem Speichern eine **modale** MessageBox. Ein unbeaufsichtigter Rechner kann beim Beenden hängen bleiben. | `TrafficViewContext.cs:227-252` | P3 | P-09 |
| R-07 | Solange eine Rettungstransaktion offen ist, wird die Wartung ausgesetzt. Bleibt die Übernahme dauerhaft gescheitert, wächst die aktive Datei unbegrenzt. | `TrafficUsageLog.RunMaintenanceIfNeeded` | P3 | P-04 |
| R-08 | Mehrere Rettungsgenerationen können sich ansammeln (eine Datei je fehlgeschlagenem Shutdown, keine Obergrenze, keine Diagnose). | `TrafficUsageLog.CreateUniqueRescueFilePath` | P3 | P-04 |

> R-09 (Rotation bis zu 12 h verzögert) ist eine beabsichtigte Folge von TV-FIX-004 und wird nicht als Risiko geführt; die erste Zeile wird bei jeder Wartungsgelegenheit geprüft.

---

## 5. Arbeitspakete

Grundsätze: ein Paket = ein überprüfbarer Commit-Bereich, keine Überschneidung der Dateien, jede Korrektur mit Regressionstest. „Aufwand": S ≤ 0,5 Tag, M 0,5–1,5 Tage, L > 1,5 Tage.

### P-01 — Rettungsdaten in Sicherung, Restore und Update — **erledigt (TV-P-01)**

**Befunde:** R-01, R-02, N-38, N-39, M-22, M-23
**Stand 2026-11-25:** umgesetzt in `Backup-UserData.ps1`, `Backup-CodeRepository.ps1`, `README.md`, `README_EN.md`; sechs Regressionstests in `tests\Run-ToolingScriptTests.ps1`. Rettungsdateien und `.meta` sind Teil der Sicherung, die Wiederherstellung ist durch eine Vorher-Sicherung reversibel, veraltete Dateien werden nach dem Restore entfernt, ein fehlendes Manifest bricht ab (Ausnahme `-AllowMissingManifest`), laufende Anwendungen führen zur kontrollierten Verweigerung (Ausnahme `-AllowRunningApp`).
**Abhängigkeiten:** keine (erledigt; P-02 kann die abgestimmten Dateilisten nutzen).
**Restproblem:** siehe §20.6 im Auditbericht (Vorabprüfung der Schreibrechte fehlt, Code-Restore ohne eigenen Ablauf-Test).

### P-02 — Release und Versionspflege härten (P1, M)

**Befunde:** N-40, N-41, M-21, M-18, R-03, R-04
**Ziel:** Kein gültiges Paket geht bei einem Fehlschlag verloren, keine privaten Metadaten im ZIP, Versionsstände bleiben konsistent.
**Inhalt:**
- `Create-PortableRelease.ps1`: in ein Staging-ZIP schreiben, prüfen, erst dann das alte Paket ersetzen (Temp + Rename); bestehende `.sha256` mitbehandeln (N-40).
- Einheitliches Ausgabeziel für beide Release-Skripte (N-41).
- Filter in `portable-release.ps1` und `Test-ZipEntryIsForbidden` um `*.meta`, `Verbrauch.notgespeichert*` ergänzen (R-03, Rest von M-21).
- `Bump-Version.ps1`: `Manual.txt`-Kopf und Inline-Beispiele mitschreiben (M-18).
- Log-Ordner: Entscheidung dokumentieren und umsetzen — entweder Build-seitig schonen oder vor dem Löschen nach `_build_staging\logs-archiv\<zeitstempel>` verschieben (R-04).
**Abhängigkeiten:** keine (P-01 ist erledigt, die Dateilisten stehen).
**Prüfkriterien:** Fehlschlag nach dem Packen lässt Altpaket unverändert; ZIP enthält kein `*.meta`; Bump aktualisiert alle vier Stellen; Build mit vorhandenen Logs verliert keine Diagnose.

### P-03 — Tests und CI aussagekräftig machen (P1/P2, M)

**Befunde:** N-42, N-43, N-44, N-45, N-46
**Ziel:** Die Testkette prüft die echte Pipeline, nicht Nachbauten.
**Inhalt:**
- `Test-BuildBackupRestore` durch einen Aufruf der echten `build.ps1`-Logik ersetzen oder entfernen (N-42).
- Funktionstest für `Backup-CodeRepository.ps1`, Ausführungstest für `Bump-Version.ps1` (N-43).
- Release-Pipeline ruft vor dem Packen `Run-AllTests.ps1` auf (N-44).
- CI: Cache, Timeout, `permissions`, Artefakt (N-45); Smoke-Test-Double durch die echte `NetworkSnapshot.ResolveAdapterKey` ersetzen (N-46).
**Abhängigkeiten:** P-02 (Release-Skript geändert).
**Prüfkriterien:** Ein absichtlich gebrochener Build lässt die Release-Pipeline rot werden; CI bricht bei Testfehler ab.

### P-04 — Verbrauchsdaten: Randfälle und Meldungen (P2, S-M)

**Befunde:** N-01, N-11, N-13, N-14, M-24, R-05, R-07, R-08
**Ziel:** Keine stillen Verluste oder falschen Erfolgsmeldungen im Verbrauchspfad.
**Inhalt:**
- `ClearAll`: Löschfehler melden statt schlucken (M-24).
- Lesefehler im Archiv als „unvollständig" kennzeichnen statt 0 B (N-13).
- `AdapterId` mit `|` abfangen (N-01); Wochenstart unabhängig von der Systemregion (N-11); Umgang mit ungültigen Zeilen festlegen (N-14).
- Rettungsdateien: Obergrenze/Diagnose (R-08), Wartungssperre sichtbar machen (R-07), Verhalten bei hartem Abbruch dokumentieren (R-05).
**Abhängigkeiten:** P-01 (gleiche Dateien/Struktur), danach P-07.
**Prüfkriterien:** Gesperrte Datei → Löschen meldet Fehler; defektes `.gz` → Hinweis statt 0; Summen exakt.

### P-05 — Taskleiste: Zuverlässigkeit und Last (P2, M)

**Befunde:** M-11, M-12, M-14, M-15, N-25, N-27, N-29, N-30
**Ziel:** Taskleisten-Integration ohne blockierende Dialoge, ohne Dauerlast und ohne falsche Vollbild-Erkennung.
**Inhalt:**
- Abtastung: `LockBits` statt `GetPixel`, Scanrate senken, richtiger Monitor (M-11, M-12).
- „Kein Platz"-Hinweis als Balloon statt MessageBox (M-14).
- Vollbild-Erkennung über `DWMWA_EXTENDED_FRAME_BOUNDS` (M-15).
- Z-Order-Pending, vorzeitige `return`s, `WndProc`-Absicherung, `SHAppBarMessage`-Rückgabetyp (N-25, N-29, N-30, N-27).
**Abhängigkeiten:** keine.
**Prüfkriterien:** CPU im Leerlauf messbar niedriger; kein Dialog ohne Nutzeraktion; maximiertes Fenster verdeckt das Overlay nicht.

### P-06 — Messgenauigkeit und Adapteridentität (P2, M)

**Befunde:** M-06, M-07, M-08, N-07, N-08, N-09
**Ziel:** Keine dauerhafte Überzählung durch Quellenwechsel, stabile Adapteridentität.
**Inhalt:** Quellenmarker im Snapshot + Reset bei Quellenwechsel (M-06); `NetworkInterface.Id`/LUID auch für die Baseline (M-07); Hysterese für den Wegfall-Fall (M-08); Reset-Semantik und ≤100-ms-Fälle (N-07, N-08); Fehlerlog korrigieren (N-09).
**Abhängigkeiten:** keine.
**Prüfkriterien:** Adapter-Reset erzeugt keine Riesenrate; Namens-Reuse wird erkannt; Log nennt den echten Fehlercode.

### P-07 — Export, Transparenz und Einstellungen (P2, M)

**Befunde:** M-01, M-02, M-09, M-19, M-26, N-12, N-64
**Ziel:** Einstellungen und Exporte verhalten sich wie angezeigt.
**Inhalt:** Transparenz 0 % zulassen (M-01); Vorschau ohne Persistenz, Cancel wirksam (M-02); Export atomar + Kollisionsschutz (M-09); `Save()`-Ergebnis melden (M-19); eine CSV-Implementierung mit Formel-Schutz (M-26, N-64); Rohbyte-Ausgabe/InvariantCulture (N-12).
**Abhängigkeiten:** P-04 (Verbrauchspfad), danach P-09/P-12 (gleiche Dateien).
**Prüfkriterien:** 0 % bleibt nach Neustart 0 %; Cancel ändert nichts; Export auf `Verbrauch.txt` wird blockiert; Formeln entschärft.

### P-08 — Mehrsprachigkeit (P3, S)

**Befunde:** M-05, M-10, N-47, N-48, N-49, N-50
**Ziel:** Vollständige, konsistente Übersetzungen und ein robuster Parser.
**Inhalt:** Fehlende Schlüssel ergänzen (M-10); Skin-/Taskbar-Texte lokalisieren (M-05); ungenutzte Schlüssel entfernen (N-47); Parser für Section-Kommentare/Duplikate/Trim härten (N-48); DE-Werte korrigieren (N-49, N-50).
**Abhängigkeiten:** keine.
**Prüfkriterien:** Schlüsselabgleich DE/EN/RU/ZH leer; Parser-Test mit Kommentar-Section.

### P-09 — Dialoge, Layout und Barrierefreiheit (P2, M)

**Befunde:** M-03, M-04, N-16, N-17, N-18, N-19, N-20, N-21, N-22, N-23, N-55, R-06
**Ziel:** Dialoge skalieren, speichern nur auf Wunsch, sind bedienbar und barrierefrei.
**Inhalt:** Kalibrierung: Speicherfehler melden (M-03), Größe an realen Texten messen (M-04), Timer freigeben (N-16), Bestätigung nur bei „Speichern" (N-17); Löschen mit Rückfrage (N-18); Owner/TopMost (N-19); `AccessibleName`/`AccessibleRole`/`TabIndex` (N-20); AutoScale (N-21); Branding-Kopf (N-22); Layout nach Skin-/Moduswechsel (N-23); `MaximumSize`-Reihenfolge (N-55); Exit-Meldung nicht blockierend (R-06).
**Abhängigkeiten:** P-07 (MonitorSettings), P-12 (MonitorSettings-Clamp).
**Prüfkriterien:** 125/150/200 % ohne Überlauf; Esc/Cancel ohne Wirkung; Screenreader-Namen vorhanden.

### P-10 — Skin-System (P2, M)

**Befunde:** M-16, M-17, N-33, N-34, N-35, N-36, N-37
**Ziel:** Skins sind sicher, konsistent und im Auslieferungsstand vorhanden.
**Inhalt:** `Id` validieren + Pfadprüfung immer aktiv (M-16); PNG-Header vor dem Dekodieren prüfen (M-17); Schutzlogik (N-33); Entscheidung zum Mitliefern (N-34); ein Parser (N-35); `-TargetSkinId` umsetzen oder entfernen (N-36); Import zerstörungsfrei (N-37).
**Abhängigkeiten:** keine.
**Prüfkriterien:** `Id=..\..` wird abgelehnt; großes PNG bricht früh ab; Skin-Menü nicht leer.

### P-11 — Rendering und Ressourcen (P3, L)

**Befunde:** N-04, N-10, N-24, N-52, N-53, N-54, N-56, N-57, N-58, N-59, N-60, N-61, N-62, N-63
**Ziel:** Gleichmäßige Darstellung ohne unnötige Last und ohne Handle-Risiken.
**Inhalt:** Trimmen/Freigabe des Logos (N-04); Rundung/NaN (N-10, N-54); Skalierung (N-24, N-52); Animationszeit (N-53, N-62, N-63); Paint-Pfad und Cache (N-56, N-57, N-58); Allokationen (N-59, N-60); `try/finally` (N-61).
**Abhängigkeiten:** keine (nur bei Bedarf nach Messung).
**Prüfkriterien:** GDI-Zähler stabil, CPU im Leerlauf unverändert, Optik unverändert.

### P-12 — Pfade und Diagnose (P2, S)

**Befunde:** M-20, N-02, N-15, N-31
**Ziel:** Keine Schreibvorgänge außerhalb erlaubter Pfade, korrekte Diagnose.
**Inhalt:** Diagnose-ZIP: Zielprüfung wie beim Verbrauchsexport (M-20); Popup-Koordinaten beim Laden klemmen (N-02); Wurzelverzeichnis-Pfadprüfung (N-15); Mutex-Namensraum bewerten (N-31).
**Abhängigkeiten:** P-07 (MonitorSettings).
**Prüfkriterien:** ZIP auf `Verbrauch.txt` wird abgelehnt; editierte INI kann das Overlay nicht offscreen setzen.

### P-13 — Aufräumen und Dokumentation (P3, S)

**Befunde:** N-26, N-28, N-32, N-51
**Ziel:** Keine irreführenden Pfade oder privaten Dateien im Repo.
**Inhalt:** Ungenutzten Drag-Timer/Aufrufe entfernen (N-26); tote Pfade (N-28) und toten Code (N-51) entfernen oder kommentieren; `.gitignore` um `Verbrauch.notgespeichert*`, `dist/*.meta`, `dist/*.txt_`, `dist/*.build_backup` ergänzen (N-32).
**Abhängigkeiten:** nach P-01/P-02 (Dateilisten), sonst unabhängig.
**Prüfkriterien:** `git status` bleibt nach einem Lauf sauber; Build kompiliert ohne ungenutzte Member.

---

## 6. Abhängigkeiten und Reihenfolge

```
P-02 ──► P-03
P-04 ──► P-07 ──┬──► P-12 ──► P-09
                └──► P-09

unabhängig, parallel möglich: P-05, P-06, P-08, P-10, P-11
P-13 zuletzt (Dateilisten aus P-01/P-02)
```

Hinweis: **P-12 muss vor P-09 laufen** — beide ändern `MonitorSettings` (Popup-Koordinaten-Clamp bzw. Einstellungs-/Dialogpfad); die Clamp-Korrektur zuerst vermeidet doppelte Arbeit an derselben Datei.

**Empfohlene Bearbeitungsreihenfolge**

1. ~~P-01 (Rettungsdaten in Sicherung/Restore/Update)~~ — erledigt mit TV-P-01.
2. P-02 (Release atomar, Filter, Version, Log-Ordner).
3. P-03 (Tests/CI) — direkt danach, prüft P-02 ab.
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
| N-06 | Niedrig | nicht relevant | Äußeres `finally` stellt den Zustand wieder her. |

---

## 8. Begründete Verzichte

| Befund | Entscheidung | Begründung |
|---|---|---|
| H-01…H-05, M-13, M-22, M-23, M-25, N-38, N-39, N-05 | kein Paket | Behoben und mit Regressionstests abgesichert; kein erneutes Audit nötig. |
| N-03 | kein Paket | Auswirkung widerlegt (GDI-Zähler konstant, Finalizer vorhanden). Ein Dispose-Umbau wäre reine Kosmetik. |
| N-06 | kein Paket | Der äußere `finally`-Block restauriert den Grafikzustand; kein beobachtbarer Effekt. |
| M-21 (Rest) | P-02, niedrig | Neue `.build_backup`-Dateien entstehen nicht mehr; der Filter wird nur der Vollständigkeit halber ergänzt. |
| N-09, N-10, N-26, N-28, N-51, N-53, N-62 | P-13/P-11, niedrig | Reine Log-/Kosmetik-/Tote-Code-Themen ohne Datenrisiko; gebündelt am Ende. |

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

---

## 10. Umfang dieses Schritts

Nur diese Datei ist neu. Kein Produktcode, keine Version, kein Push/Tag/Release.

| Datei | Art | Zeilenbereich |
|---|---|---|
| `docs\AUDIT_MASSNAHMENPLAN_20261125.md` | neu | 1 – Ende |
