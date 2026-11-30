# TrafficView 1.4.49 - Kalibrationswerte korrigiert

## Behoben

- Die laufende Kalibration zeigte zeitweise deutlich zu hohe Download-/Upload-Werte
  (Spitzen statt realer Rate).
- Ursache: Bei einem kurzzeitig nicht verfuegbaren Adapter-Snapshot (z. B. waehrend der
  automatischen Adapterbestaetigung) wurde die Vergleichsbasis auf 0 zurueckgesetzt.
  Der naechste gueltige Messpunkt enthielt dadurch den gesamten kumulierten Zaehlerstand
  als Delta; dieser einmalige Ausreisser blieb als Spitzenwert stehen.
- Zusaetzlich wurde die verstrichene Zeit erst nach der UI-Zustellung berechnet. UI-Verzoegerungen
  verkuerzten das Intervall und erhoehten die angezeigte Rate.
- Fix: Nur gueltige Messpunkte werden zur Basis; Adapterwechsel setzen die Basis neu und
  ueberspringen den Vergleich. Die Zeit wird am Erfassungszeitpunkt gemessen, Mindestintervall
  0,5 s. Die Laufanzeige zeigt jetzt die aktuelle Rate; fuer die Kalibrierung werden weiterhin
  die Spitzenwerte gespeichert.

## Unveraendert

- Messlogik (GetIfEntry2), Kalibrierspeicherung, UI und Klassifizierung.
