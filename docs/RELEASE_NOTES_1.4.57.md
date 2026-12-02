# TrafficView 1.4.57 - Kalibration ausschliesslich mit Internetverkehr

## Geaendert

- Die Kalibration verwendet nur noch die klassifizierten Internetzaehler
  (`InternetDownloadBytes` / `InternetUploadBytes`) der bestehenden Erfassung.
- Lokaler Netzwerkverkehr (NAS, SMB, Intranet) erhoeht die Kalibrationswerte nicht mehr.
- VPN-Verkehr wird weiterhin als Internetverkehr gezaehlt.
- Kein Rueckfall auf unklassifizierte Netzwerkkartenzaehler (`NetworkSnapshot.Capture`
  ist aus dem Kalibrationspfad entfernt).
- Der Messzeitraum beginnt erst mit einem gueltigen Internetwert.
- Erfassungsverluste, Zaehlerresets, veraltete Werte und fehlende Messungen erzeugen
  keine neuen Kalibrationswerte; vorhandene Werte bleiben geschuetzt.
- Die Anzeige waehrend der Kalibration zeigt ausschliesslich Internetwerte.
- Bei manueller Adapterauswahl und mehreren aktiven physischen Adaptern wird die
  Kalibration mit Hinweis abgelehnt, weil die Internetzaehler mehrere Adapter
  zusammenfassen.

## Unveraendert

- Kreisförmige Live-Anzeige, Pfeile, Pulsanimation, Auslastungsringe, Rendering.
- Taskleistenintegration und laufende Live-Messlogik.
- Verbrauchsstatistik, Diagramme und Monatsabrechnung.
- Kalibrationsdialog, Messdauer 30 Sekunden, Speedtest-Verknuepfungen.
- Portable Betrieb und Speicherformat.
