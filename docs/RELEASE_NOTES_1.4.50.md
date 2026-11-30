# TrafficView 1.4.50 - Untere Schaltflaechen nicht mehr abgeschnitten

## Behoben

- Die Schaltflaechenleiste (CSV exportieren, Verbrauchsdaten loeschen, OK) sass in einem
  starren Zeilenlayout und konnte bei abweichender Schrift-/DPI-Skalierung unterhalb des
  Fensterrands landen. Der OK-Button war dadurch unten abgeschnitten.
- Die Leiste ist jetzt fest am unteren Fensterrand angedockt; der Tabellenbereich fuellt
  den verbleibenden Raum. Die Schaltflaechen bleiben unabhaengig von der Inhaltshoehe
  vollstaendig sichtbar.
- Zusaetzlicher Innenabstand ueber der Leiste, damit die Schaltflaechen nicht am Rand kleben.

## Unveraendert

- Messung, Kalibrierung, Klassifizierung und alle Fensterfunktionen.
