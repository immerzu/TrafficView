# TrafficView 1.4.56 - Kalibrierung: aktuelle Rate und robuste Spitze

## Geaendert

- Die Kalibrierung zeigt waehrend der Messung die aktuelle Rate statt des
  1-Sekunden-Maximums. Der Wert springt nicht mehr auf eine einmalige Spitze
  und dort stehen.
- Die gespeicherte Kalibrierungsspitze ist jetzt das 95-%-Perzentil der
  Sekundenwerte. Ein einzelner Burst verzerrt den Wert nicht mehr nach oben.
- Neuer Smoke-Test fuer das Perzentil: ein Ausreisser unter 30 Werten wird
  ignoriert, anhaltend hohe Werte werden weiterhin erkannt.

## Unveraendert

- Adapterauswahl, Messverfahren und Speicherformat der Kalibrierung.
- Live-Anzeige, Pulsanimation, Verbrauchsstatistik, Klassifizierung.
- Portable Betrieb, keine neuen Dateien oder Einstellungen.
