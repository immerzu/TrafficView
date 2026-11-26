# TrafficView 1.4.42 — Release-Notes

Datum: 2026-11-26
Grundlage: TV-GROSS-004 (technische Restabsicherung)

## Verbrauchsdaten (R-05, R-07, R-08)

- **Kuerzeres Verlustfenster:** Jeder Verbrauchsdatensatz wird sofort geschrieben
  (Schwelle 1 statt 8, Intervall 2 s statt 5 s); zusaetzlich `FlushToDisk`.
  Ein hartes Prozessende kostet hoechstens den zuletzt erfassten Datensatz.
- **Messwert:** Anhang mit FlushToDisk 0,489 ms je Datensatz (ohne 0,077 ms) — bei
  einem Datensatz pro Sekunde vernachlaessigbar. UI- und Messpfad bleiben unberuehrt.
- **Speicherschutz:** Ab 4096 wartenden Datensaetzen wandern diese in die Rettungsdatei,
  statt den Speicher unbegrenzt zu fuellen.
- **Rettungsdateien:** Eine noch nie uebernommene Rettungsdatei wird ergaenzt statt
  verdoppelt; die Transaktion beschreibt danach den gesamten Inhalt.
- **Archiv:** Bei offener Rettungstransaktion bleibt die Rotation gesperrt, das Archiv
  wird aber weiter verdichtet (hoechstens alle 10 Minuten).
- **Diagnose:** Neue Felder `Usage open rescue bytes` und `Usage rescue storage warning`;
  Warnung ab 20 Rettungsdateien oder 2 MiB.

## Rendering

- **N-66:** `GetStableArcBounds` prueft ungueltige Werte jetzt vor der Normalisierung
  (NaN wurde vorher zu 0 und nie als Fehler erkannt).
- **Neuer Regressionstest:** `tests\Run-RenderingTests.ps1` prueft die echte Assembly
  per Reflektion (36 001 Winkelwerte, 0,25-Grad-Raster, NaN/Infinity, Rechteck- und
  Strichnormalisierung, `InflateRectangle`) und die GDI+-Grenze direkt.

## Tests

- 68 Smoke-Tests (6 neue fuer Verlustfenster, Rettungs-Anhang, Archivverdichtung,
  Diagnosegroesse, blockierten Dateipfad, abgeschnittene Mehrbyte-Sequenz).
- Rendering-Regressionstest neu in `Run-AllTests.ps1` aufgenommen.
- Vollstaendiger Testlauf: Exit 0.

## Nicht geprueft

- Praktische Bedienung (Menue, Kalibrierung, Transparenzdialog, CSV-Export,
  Loeschbestaetigung, Sprachwechsel, Skin-Auswahl, Maustastenbelegung, Fensterziehen):
  erfordert echte Maus-/Tastatureingabe und wurde auf Anweisung des Nutzers unterlassen.
- DPI-Live-Pruefung bei 125/150/200 Prozent und Mehrmonitorbetrieb.
- N-21 (doppelte DPI-Skalierung) bleibt per Code-Beleg ausgeschlossen, nicht per Messung.

## Unveraendert

- Bedienkonzept, Anzeigemodi, Skin-System, Verbrauchsdatenformat (weiterhin
  `Timestamp|AdapterId|DownloadBytes|UploadBytes`).
- Keine Aenderung an Optik, Farben oder Animationen.

## Restrisiken

- Hartes Prozessende: letzter Datensatz (bei Stromausfall zusaetzlich die letzten
  nicht geflushten Bytes) kann verloren gehen.
- Dauerhaft ausgefallener Datentraeger: keine Persistenz moeglich.
- Dauerhaft gesperrte Rettungsdatei: Archivierung bleibt gesperrt (Rotation), Diagnose
  nennt Anzahl, Groesse und Alter.
