# TrafficView 1.4.55 – Internetverbrauch

- Datenverbrauch zeigt ausschliesslich gemessenen Internet-Upload, Internet-Download und deren Summe. Die drei Monatskarten sowie Heute/Woche/Monat verwenden dieselbe Datenbasis wie die Tages-/Wochenbalken und der CSV-Export.
- Wochen werden auf den aktuellen lokalen Kalendermonat begrenzt. Paketzeitstempel bestimmen den Abrechnungstag; historische Daten bleiben erhalten.
- Automatischer Start und Wiederanlauf der vorhandenen physischen Erfassung, zutreffende Ausfallstatus und Unterscheidung zwischen fehlender Messung und gemessenen 0 B.
- Korrigierte WLAN-Deduplizierung, Schutz vor virtueller VPN-Doppelzaehlung und Beruecksichtigung lokaler Schnittstellen-/Routinginformationen. Die bestehende Windows-Rechtefreigabe bleibt erhalten.
- Atomare Speicherung/Archivierung, Erhalt ausstehender Messwerte und finaler Zaehlerstand beim normalen Beenden. Backups enthalten auch neue klassifizierte Archivsegmente.
- Datenverbrauch behaelt seine drei Reiter und vorhandenen Bedienelemente. Die Auswahlbox der Diagramme erhaelt ausreichend Platz; keine Aenderung an der kreisfoermigen Live-Anzeige, Pulsanimation, Geschwindigkeitsmessung, Kalibration oder Taskleistenintegration.

Abnahme und technische Messgrenzen: `docs/TV-NET-011_NACHWEIS_20261201.md`. Native Hintergrundaufnahmen der echten Produktform, CSV-Abgleich mit real gespeicherten Daten und regulaere Neustarts wurden ohne Eingriffe in die Nutzerarbeit geprueft. Die Statistik enthaelt beobachtete Rahmenbytes einschliesslich Protokoll-/VPN-Aufwand; sie ist keine garantierte Abbildung jeder ISP-Abrechnung. Bekannte Grenzen besonderer Routing-/Bridge-Konfigurationen bleiben dokumentiert.

Nur lokale Bereitstellung. Kein Push, Tag oder GitHub-Release.
