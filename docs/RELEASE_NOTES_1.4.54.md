# TrafficView 1.4.54 - Geschwindigkeitsabhaengige Pulsanimation

## Geaendert

- Download- und Uploadpfeil pulsieren jetzt unabhaengig voneinander.
- Pulsfrequenz und Pulsstaerke richten sich stufenlos nach der jeweiligen
  Uebertragungsgeschwindigkeit:
  - kein Traffic: ruhender Pfeil
  - geringer Traffic: sanftes, langsames Pulsieren
  - mittlerer Traffic: kraeftigeres, schnelleres Pulsieren
  - hoher Traffic: kraeftiges, schnelles Pulsieren
- Untere Grenze 2,2 rad/s (etwa 0,35 Hz), obere Grenze 5,8 rad/s (etwa 0,92 Hz).
  Die Obergrenze verhindert hektisches Blinken.
- Die Pulsphase wird pro Frame fortgeschrieben und laeuft bei Frequenzwechsel
  stetig weiter; die Animation setzt bei neuen Messwerten nicht neu an.
- Pulsstaerke wird weich angenaehert (0,35 s beim Anstieg, 0,90 s beim Abfall)
  und klingt bei ausbleibendem Traffic ohne Sprung in den Ruhezustand aus.
- Geschwindigkeit wird logarithmisch abgebildet, damit der Bereich von wenigen
  KB/s bis ueber 20 MB/s gleichmaessig abgedeckt ist.

## Unveraendert

- Form, Groesse, Position und Grundfarben der Pfeile.
- Groesse und Gestaltung der runden Anzeige, 3D-Design.
- Netzwerkerfassung, Geschwindigkeitsberechnung, Kalibrierung.
- Intranet-/Internet-Klassifizierung, Verbrauchsstatistik.
- Alle anderen Fenster und Funktionen.
- Keine neuen Timer, keine neuen Bibliotheken, keine neuen Einstellungen.
