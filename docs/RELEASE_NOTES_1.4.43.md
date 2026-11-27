# TrafficView 1.4.43 — Release-Notes

Datum: 2026-11-27
Grundlage: TV-DUP-GROSS-001 und TV-DUP-GROSS-002 (Code-Duplikationsbereinigung)

## Was sich geaendert hat

Diese Version beseitigt die sicherheitsrelevanten und die meisten kleineren
Code-Dopplungen. Bedienung, Anzeigemodi, Farben und Verbrauchsdatenformat bleiben
unveraendert.

### Sicherheit und Persistenz

- **Einheitliche Pfadpruefung** (`PathIdentity`): Export, Diagnose, Einstellungen und
  Verbrauchsdaten nutzen dieselbe Normalisierung und denselben Portable-Schutz.
- **Einheitliches atomares Schreiben** (`AtomicFile`): eine Temp-Datei-/Ersetzen-Logik
  fuer Verbrauch, Einstellungen, Diagnose und Export. Rettungs-Bytepositionen und
  GZip-Pfade bleiben unveraendert.
- **Rettungsdateien:** Eine noch nie uebernommene Rettungsdatei wird ergaenzt statt
  verdoppelt; Groesse und Anzahl werden in der Diagnose ausgewiesen.

### Rendering und Oberflaeche

- **Skalierung korrigiert:** Der Taskbar-Ring skaliert jetzt mit PopupScale und
  Taskbar-Faktor wie alle anderen Ringmasse (DUP-039).
- **Ein Sparkline-Pfad:** Der doppelte MiniGraph-Zweig war inhaltlich identisch und ist
  entfernt.
- **Gemeinsame Ring-, Text- und Dialogmasse:** Ringbreite, Abschnittsgrenzen,
  Dialoggroessen und Fensterstil kommen aus je einer Stelle.
- **Toter Code entfernt:** fuenf ungenutzte Zeichenroutinen (rund 105 Zeilen).

### Taskleiste

- **Eine Bindesequenz:** Anker, Host-Bindung und DPI-/Dicken-Refresh laufen in allen
  drei Aufrufpfaden durch dieselbe Methode. Der Fokus-Pfad holt den Dicken-Refresh jetzt
  ebenfalls.
- **Ein RightOnly-Schalter:** zwei identische Setter und zwei identische Toggle-Ruempfe
  sind zusammengefasst.

### Einstellungen und Hilfsfunktionen

- **Eine Anwendungsreihenfolge** fuer die einfachen Einstellungen (`PreviewSettings` /
  `ApplyAndPersist`); Vorschau, Speichern und Abbrechen bleiben getrennt.
- **Ein Retry-Weg:** `FileRetry` nimmt einen optionalen Callback; das Log nutzt ihn,
  statt eine eigene Schleife zu fuehren.
- **Ein Logo-Lader:** Branding, Verbrauchsfenster und Kalibrierung teilen Laden und
  Fehlerbehandlung.
- SafeAdd, Wochenbeginn, Logschluessel, UTC-Format, Rundpfade und Sollwert-Normalisierung
  haben je eine Implementierung.

### Build und Tests

- **Gemeinsame Skin-Validierung** (`SkinValidation.ps1`) fuer Build und Import; die
  strengeren Grenzen (INI/PNG-Groesse, PNG-Signatur, Maximalabmessungen) gelten fuer beide.
  Ein per `-TargetSkinId` umbenannter Skin wird von Import und Build akzeptiert.
- **Gemeinsame Release-Hilfen** (`ReleaseCommon.ps1`) fuer Pfade, Manifest und Versionen.
- **Tests pruefen den Produktivcode:** Der Release-Skript-Test laedt `ReleaseCommon.ps1`
  und enthaelt einen Negativfall.
- 70 Smoke-Tests, Rendering-Regressionstest, Build-UserData-, Tooling- und
  Release-Sicherheitstests: alle gruen.

## Bewusst nicht zusammengefuehrt

Drei Rendering-Dopplungen (Textzeichnung, Info-Panels, Dualring-Zweige) bleiben, weil
ihre Zeichenpaesse und Alpha-Tabellen absichtlich verschieden sind und eine visuelle
Abnahme ohne GUI-Eingriff nicht moeglich war. Sie sind im Register als begruendete
Ausnahmen dokumentiert.

## Restrisiken

- Hartes Prozessende: hoechstens der letzte Verbrauchsdatensatz.
- Dauerhaft gesperrte Rettungsdatei: Rotation bleibt gesperrt, Archiv wird weiter verdichtet.
- Rendering-Dopplungen: siehe oben.

## Nicht geprueft

Praktische Bedienung (Menue, Dialoge, Skin-Auswahl, Maustasten) und DPI-Live-Messung
bei 125/150/200 Prozent: erfordert echte Maus-/Tastatureingaben und wurde unterlassen.
