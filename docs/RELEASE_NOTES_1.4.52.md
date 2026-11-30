# TrafficView 1.4.52 - Button-Schatten entfernt

## Behoben

- Die schwarze Umrandung der Schaltflaechen stammte aus dem halbtransparenten
  Schatten unter der eigenen Button-Zeichnung; GDI hat ihn als harte schwarze Linie
  gerendert.
- Der Schatten wurde vollstaendig entfernt. Buttons bestehen nur noch aus:
  hellem Farbverlauf, 4-px-Rundung, heller Kontur (#DCE4EE), weisser Lichtkante
  und dunkelblauer Schrift. Kein schwarzer Rand mehr.
- Kompakte Hoehe 30 px wie im Referenzprojekt mkv2mp4.

## Unveraendert

- Alle Funktionen, Messung, Kalibrierung, automatische Klassifizierung.
