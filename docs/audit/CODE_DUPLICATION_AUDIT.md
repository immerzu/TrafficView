# TrafficView — Code-Duplikations-Audit

| Feld | Wert |
|---|---|
| Auftrag | TV-DUP-AUDIT-001 |
| Datum | 2026-11-27 |
| Repository | `F:\001_Coding_Projekte\TrafficView_Moi\TrafficView` |
| Branch | `main` |
| Quellcode-Commit | `db1bd5ddde6460b434e76d431b3a669bbf73e8e8` |
| Version | 1.4.42 |
| Art | reine Analyse — kein Produktcode, keine Tests geändert |
| Register | `docs/audit/CODE_DUPLICATIONS.json` (59 Befunde) |

---

## 1. Ausgangszustand

- HEAD `db1bd5d…`, Arbeitsbaum sauber, verifiziert am 2026-11-27.
- Kein Build, keine GUI, keine Laufzeitänderung.

## 2. Umfang

| Bereich | Dateien | Zeilen |
|---|---|---|
| Produktiver C#-Code (`src/`) | 92 analysiert (96 vorhanden) | 17.619 |
| PowerShell (Skripte und Tests) | 17 | 5.559 |
| **Summe** | **109** | **23.178** |

Nicht einbezogen: `dist/`, `DisplayModeAssets/`, `Skins/` (Build-/Binärdaten), `_build_staging/`
(Testausgabe), `Ablage/` (Archiv). Vier C#-Dateien (AssemblyInfo, Enums, Event-Modelle,
Native-Typen) haben keine relevante Duplikationsfläche.

## 3. Werkzeuge und Grenzen

| Werkzeug | Version | Verfahren | Schwellen | Ergebnis |
|---|---|---|---|---|
| jscpd | 4.x (npm) | tokenbasiert (Rabin-Karp) | min-lines 5, min-tokens 50 | C#: 24 Klone/306 Zeilen; PowerShell: 14 Klone/372 Zeilen |
| Symbolinventur | PowerShell 5.1 | gleiche Methodennamen | alle Signaturen | 34 Mehrfachnamen, 12 echte Duplikate nach Prüfung |
| Manuelle Analyse | zwei parallele Explore-Läufe + eigene Prüfung | fachliche Gleichheit | Bereiche aus Auftrag B | 43 zusätzliche Fundstellen (davon 39 bestätigt) |

**Grenzen:** jscpd findet keine umbenannten Variablen, keine umsortierten Blöcke und keine
fachlich gleichen, anders aufgebauten Methoden. Die manuelle Analyse ist stichprobenartig mit
Schwerpunkt auf den genannten Bereichen, nicht zeilenweise vollständig. Jede übernommene
Fundstelle wurde im Code gelesen; vier Aussagen des zweiten Laufs wurden dabei korrigiert
(siehe §6). Die Zeilenschätzung ist eine begründete Obergrenze, keine Messung.

## 4. Ergebnis in Zahlen

- jscpd-Rohbefunde: **38** (24 C# + 14 PowerShell).
- Zusätzliche funktionale Fundstellen: **43**, davon **39 bestätigt**.
- Bestätigt und konsolidiert: **59** Befunde (keine Mehrfachmeldungen).
- Verworfen bzw. beabsichtigt: **13**.
- Nach Priorität: **P1 = 4**, **P2 = 20**, **P3 = 35**, **P4 = 0**.
- Duplizierter Code: **rund 2.600 Zeilen ≈ 11,2 %** — 678 tokenidentische Zeilen (jscpd) plus
  rund 1.900 Zeilen funktional redundanter, nicht tokenidentischer Blöcke. Das ist eine
  **Obergrenze**, weil gemeinsame Strukturen nur teilweise als Kopie zählen; die
  tokenidentische Basis ist messbar, der funktionale Anteil geschätzt.

Die Quote ist für eine Anwendung mit fünf Anzeigemodi und stark verzweigtem Rendering moderat.
Auffällig ist die Verteilung: Die sicherheitsrelevanten Pfad-/Schreibfunktionen, die beiden
Release-Skripte und die Taskbar-Pipelines sind mehrfach implementiert; in vier Fällen sind die
Kopien bereits auseinandergelaufen (DUP-001, DUP-004, DUP-037, DUP-046, DUP-051).

## 5. Die zehn relevantesten Befunde

| ID | Prio | Befund | Warum relevant |
|---|---|---|---|
| DUP-001 | P1 | Skin-Validierung in `build.ps1` und `Import-Skin.ps1` doppelt | **bereits divergiert:** die Ordnernamen-Prüfung fehlt im Import |
| DUP-002 | P1 | Atomares Schreiben in 7 Varianten | unterschiedliche Atomarität/FileShare; Härtung müsste 7× erfolgen |
| DUP-003 | P1 | Pfadvergleich in 3 Varianten | entscheidet über Schutz interner Dateien (Export/Diagnose) |
| DUP-039 | P1 | Taskbar-Ring skaliert ohne PopupScale-Faktor | bei PopupScale ≠ 100 % weicht ein Ringmaß vom Rest ab |
| DUP-004 | P2 | Datensatz-Projektion 6× | Warnungen bereits inkonsistent (gz-Quellen warnen nicht) |
| DUP-037 | P2 | Vier Dialog-Größennachrechnungen | bereits divergierend (`>` vs. `!=`), Texte können abschneiden |
| DUP-046 | P2 | Drei Taskbar-Platzierungs-Pipelines | bereits divergierend (Thickness-Refresh fehlt in einem Pfad) |
| DUP-051 | P2 | Einstellungen-anwenden-Sequenz 10× | Reihenfolge bereits abweichend (Persist nach BringToFront) |
| DUP-005 | P2 | Textzeichnung doppelt (~130 Zeilen) | Alpha-Tabellen laufen auseinander, Optik inkonsistent |
| DUP-009 | P2 | Zwei Release-Skripte mit duplizierter Manifest-/Pfadlogik | Paket kann je Aufrufweg anders aussehen |

## 6. Korrekturen an den Analyseläufen

| Behauptung | Prüfung | Ergebnis |
|---|---|---|
| `MiniGraphDownloadRingWeight` ohne Aufrufer | Volltextsuche | **falsch**: 3 Treffer, in `Rings.cs` genutzt |
| `NormalizeCalibrationPeak` vs. `NormalizeCalibrationBytesPerSecond` abweichend | Codewerte verglichen | `< 0` vs. `<= 0` ergibt für 0 in beiden 0 — **kein Verhaltensunterschied**, nur Dopplung |
| `GetSparklineValueY` ohne Aufrufer | Volltextsuche | nur vom ebenfalls toten `DrawSparklinePeakMarker` genutzt |
| `ShouldUseGlobalTopMost` Durchreicher | 9 Aufrufer | korrekt, aber unschädlich — als beabsichtigt verworfen |

## 7. Verworfen oder beabsichtigt

| ID | Thema | Begründung |
|---|---|---|
| REJ-001 | using-Blöcke | jscpd-Fehltreffer, trivial |
| REJ-002 | `EscapeCsvValue` | bewusster Delegations-Wrapper (M-26/N-64) |
| REJ-003 | `lock { return XLocked(); }` | einheitliches Sperr-Idiom |
| REJ-004 | `GetSkinsDirectoryPath`, `GetSettingsDirectoryPath` | delegieren an `AppStorage` |
| REJ-005 | `GetAdapterAvailabilityState` im Context | delegiert an `NetworkSnapshot` |
| REJ-006 | `CreateDiagnosticsText` (2×) | gleicher Name, verschiedene Inhalte |
| REJ-007 | `Scale`, `ApplyDpiLayout`, `CreateTrafficTextFormat`, … | Überladungen, keine Kopien |
| REJ-008 | `FormatAmount` / `FormatBytes` | absichtlich unterschiedliche Einheiten/Präzision |
| REJ-009 | `QueueUsage` / `TryParseRecord` | bewusstes Schreiber-/Parser-Paar |
| REJ-010 | `WriteRescueTransaction` / `TryReadRescueTransaction` | bewusstes Gegenstück |
| REJ-011 | `DeleteDeleteBackups` vs. `DeleteIfExists` | Fehlschlag muss sichtbar sein (Kommentar im Code) |
| REJ-012 | Pfad-Wrapper `GetUsageFilePath` u. a. | bewusster Konfigurationspunkt |
| REJ-013 | `ShouldUseGlobalTopMost` / `ShouldUseTaskbarLocalZOrder` | Durchreicher/Negation, keine fachliche Dopplung |

## 8. Arbeitspakete

| WP | Inhalt | Befunde | Aufwand | Risiko |
|---|---|---|---|---|
| WP-01 | Pfad-, Schreib- und Skalierungslogik | DUP-002, 003, 012, 014, 027, 028, 038, 039 | L (2–3 T) | hoch |
| WP-02 | Skript-Duplikate (Skin, Release) | DUP-001, 009 | M (1–1,5 T) | mittel |
| WP-03 | Tests auf Produktivcode umstellen | DUP-010 | S–M (0,5–1 T) | niedrig |
| WP-04 | Verbrauchs-Projektion | DUP-004, 030 | M (0,5–1 T) | mittel |
| WP-05 | Rendering, Dialoge, toter Code | DUP-005, 006, 007, 024, 026, 036, 037, 040–045, 052, 058, 059 | L (2–3 T) | mittel |
| WP-06 | Taskbar-Pipelines und -Geometrie | DUP-020–023, 046–049, 054 | M–L (1,5–2 T) | hoch |
| WP-07 | Kleine Hilfen und übrige Stellen | DUP-008, 011, 013, 015–019, 025, 029, 031–035, 050, 051, 053, 055–057 | M (1–2 T) | niedrig–mittel |

**Reihenfolge:** DUP-039 (eine Zeile, sofort prüfbar) → WP-02 → WP-03 → WP-01 → WP-04 →
WP-05 (DUP-045 vorziehen, risikolos) → WP-06 → WP-07.

**Besonders riskant:** WP-01 (Persistenz/Schutz), WP-06 (Taskbar, wenig automatisiert getestet)
und WP-02/DUP-001 (Import-Verhalten ändert sich bewusst).

**Nicht empfohlen:** Zusammenführung von `FormatAmount`/`FormatBytes`, der
Parser/Schreiber-Paare, der `lock`-Idiome oder der bewusst getrennten Farb-/Label-Accessoren.

## 9. Bewertung

**Code-Redundanz: 7 von 10** (10 = keine vermeidbare Redundanz; die Skala bewertet hier den
Handlungsbedarf, nicht die Codequalität insgesamt).

Begründung: 11,2 % sind eine Obergrenze; gemessen sind 2,9 % tokenidentisch. Die verbleibenden
Dopplungen liegen überwiegend in sicherheitsrelevanten Randbereichen und in bewusst getrennten
Darstellungsvarianten — dort ist die Trennung teilweise sinnvoll. Fünf Kopien sind bereits
fachlich auseinandergelaufen, eine davon mit möglicher Fehlerwirkung (DUP-039). Es besteht kein
akuter Datenverlustverdacht, aber DUP-039 und DUP-001 sollten vor der nächsten Änderung an
Taskbar-Darstellung bzw. Skin-Import angegangen werden.

## 10. Einschränkungen

- Keine vollständige manuelle Zeilendurchsicht aller 23.178 Zeilen; Schwerpunkt auf den im
  Auftrag genannten Bereichen.
- Keine semantische Analyse (Compiler-AST); gleichartige Algorithmen mit anderer Struktur
  können unentdeckt bleiben.
- Die Zeilenschätzung ist eine Obergrenze; die tokenidentische Basis (678 Zeilen) ist messbar,
  der funktionale Anteil geschätzt.
- Optische Gleichheit zusammengeführter Methoden ist nicht automatisiert prüfbar.
- Acht der 39 funktionalen Fundstellen wurden bei der Prüfung zusammengefasst oder verworfen.
- Kein Produktcode, keine Tests, keine Version geändert.
