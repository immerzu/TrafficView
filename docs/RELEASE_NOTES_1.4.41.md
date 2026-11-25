# TrafficView 1.4.41 — Release-Notizen

Datum: 2026-11-25
Basis: Branch `main`, Commit `8715311979cc862bbfe4ee35f0c52d69dd2a75ff` (Version und Notizen in diesem Commit)
Vorgaenger: 1.4.40

## Schwerpunkte

### Datenintegritaet und Rettung

- Loeschen meldet Fehler, statt Erfolg vorzutaeuschen; ein gescheitertes Loeschen spielt die Sicherungen zurueck.
- Defekte komprimierte Archive setzen nicht mehr alle Summen auf 0: Jede Quelle wird getrennt gelesen, unvollstaendige Summen werden im Verbrauchsfenster und in der Diagnose gekennzeichnet.
- Ungueltige Zeilen wandern beim Rotieren ins Archiv und blockieren die aktive Datei nicht mehr.
- Wochensumme und CSV beginnen fest am Montag, unabhaengig von der Systemregion.
- Adapter-Schluessel mit `|` kann keine Datensaetze mehr zerlegen.
- Speicherintervall auf 5 s gesenkt; ein `ProcessExit`-Hook sichert ausstehende Zeilen bei regulaerem Ende.
- Ein Hinweis auf nicht gespeicherte Daten wird als `TrafficView.exitwarnung.txt` abgelegt und beim naechsten Start angezeigt.

### Release und Build

- Pakete entstehen im Staging, werden vollstaendig geprueft und erst dann veroeffentlicht; bei Fehlern bleibt das Altpaket erhalten (Rollback).
- Beim Legacy-Release werden beide ZIPs gemeinsam veroeffentlicht oder gemeinsam zurueckgerollt.
- Private Dateien (`Verbrauch*`, `*.meta`, `*.build_backup`, `TrafficView.exitwarnung.txt`) sind in beiden Release-Pfaden ausgeschlossen und werden im ZIP nachgeprueft.
- Der vollstaendige Testlauf ist Pflicht vor dem Packen; `-SkipTests` gilt nur fuer die Testsuite selbst.
- Laufzeit-Logs werden beim Build nicht mehr geloescht.
- `Bump-Version` aktualisiert AssemblyInfo, beide READMEs, Manual und Verteilkopien transaktional.

### Taskleiste und Performance

- Die Taskleisten-Abtastung nutzt `LockBits` statt `GetPixel` (gemessen 10,21 ms → 2,55 ms je Scan) und laeuft alle 700 ms statt 350 ms.
- Die Abtastung folgt dem Monitor der Taskleiste.
- "Kein Platz" blockiert im automatischen Pfad nicht mehr; der Hinweis kommt als Balloon und ist lokalisiert.
- Maximierte Fenster gelten nicht mehr als Vollbild (DWM-Rahmen).
- `WndProc` faengt Fehler lokal ab.

### Messgenauigkeit

- Quellenwechsel zwischen Interface-Octets und IPv4 setzt die Baseline zurueck, ohne zu buchen.
- Die Baseline erkennt Adapter ueber die stabile `NetworkInterface.Id`, nicht ueber den Anzeigenamen.
- Verschwindet der bestaetigte Adapter, wird der neue erst nach drei Samples uebernommen (kein Pendeln, keine Fehlspitze).
- Raten werden auch bei kurzen Messintervallen berechnet.

### Skins, Sprache und Darstellung

- Skin-IDs werden validiert; PNG-Abmessungen kommen aus dem Header, bevor dekodiert wird; der Import ist umkehrbar.
- Fehlende Sprachschluessel ergaenzt, ungenutzte entfernt; der INI-Parser akzeptiert Abschnittskommentare, trimmt Werte und meldet Duplikate.
- Rendering: NaN-Schutz, korrekte Koordinatenskalierung, Animationszeit statt Wanduhr, Cache-Wiederholung, `LockBits`-Einfärbung, Schrittdeckel nach Standby.
- GDI+-`DrawArc` mit extrem kleinen Boegen (0,05°) warf `OutOfMemoryException`; Mindestbogen 0,5°, zusaetzliche Absicherung pro Segment (auch in 1.4.40 vorhanden).
- Logo-Trimmen und Panel-Einfärbung deutlich schneller; der zugeschnittene Logo-Klon wird freigegeben.

### Bedienbarkeit

- Kalibrierung meldet Speicherfehler; Messwerte werden erst mit "Speichern" uebernommen.
- "Verbrauchsdaten loeschen" fragt nach.
- Dialoge sind nicht mehr `TopMost`, haben einen Owner und Barrierefreiheitsnamen.
- Die Kalibrierungsgroesse wird an allen realen Texten gemessen.
- Branding-Kopf skaliert mit der Schrift; Skin-/Moduswechsel berechnen das Layout neu.

## Behobene Auditbefunde

90 von 103 Befunden behoben, 3 teilweise (R-05, R-07, R-08), 4 widerlegt, 6 nicht bestaetigt/nicht relevant, 0 offen. Details in `docs/VOLLAUDIT_20261125.md` (§21–§27) und `docs/AUDIT_MASSNAHMENPLAN_20261125.md`.

## Pruefung

- `tests\Run-AllTests.ps1`: Exit 0.
- Portable-Pruefung in isolierter Kopie: Start, fuenf Anzeigemodi, Live-Traffic (7,8 MB/s DL / 678 KB/s UL), Verbrauchsbuchung, Instanzschutz, Taskbar-Modus, Transparenz 0 %, Neustart.
- 60 s Dauerlauf mit 30 MB Traffic in der isolierten Kopie: 0 ERROR, 0 OutOfMemory.
- Nicht automatisiert: Menuebedienung, Kalibrierungsdialog, CSV-Export, Loeschbestaetigung, Sprachwechsel, Skin-Auswahl, DPI 125/150/200, Maustasten.

## Restrisiken

- Hartes Prozessende (Task-Manager, Stromausfall) kostet bis zu 5 s bzw. 8 Datensaetze.
- Ein dauerhaft ausgefallener Datentraeger verhindert jede Persistenz.
- Eine dauerhaft gesperrte Rettungsdatei blockiert die Archivierung; die Diagnose nennt Anzahl und Alter.
- Es werden keine Skin-Ressourcen ausgeliefert; ohne installierte Skins bleibt das Skin-Menue ausgeblendet.
