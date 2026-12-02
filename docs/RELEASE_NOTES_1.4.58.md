# TrafficView 1.4.58 - Kalibration aus 1.4.53 wiederhergestellt

## Geaendert

- Die Kalibration verwendet wieder die bewaehrte Implementierung aus Version 1.4.53:
  Adaptermessung ueber `NetworkSnapshot.Capture`, gleiche Berechnung, gleiche
  Spitzenwertermittlung, gleiche Speicherung und gleiche Bedienung.
- Die Aenderungen aus TV-CAL-001 sind zurueckgenommen: keine klassifizierten
  Internetzaehler in der Kalibration, keine zusaetzlichen Gueltigkeitsregeln,
  keine Mehrfachadapter-Sperre, kein Perzentil-Peak.

## Unveraendert

- Kreisförmige Live-Anzeige, Pfeile, Pulsanimation, Auslastungsringe, Taskleiste.
- Internetverbrauchserfassung, Verbrauchsstatistik, Tages-/Wochenverlauf,
  Monatsabrechnung und vorhandene Verbrauchsdaten.
- Alle uebrigen Funktionen seit Version 1.4.53.

## Geprueft

- Erstkalibration: Startwert 0, vollstaendiger Ablauf Starten -> 30 s -> Speichern,
  Werte in der Einstellungsdatei gespeichert.
- Erneute Kalibration: vorhandene Werte werden durch den neuen Lauf ersetzt.
- Programmneustart: gespeicherte Kalibrationswerte werden uebernommen.
