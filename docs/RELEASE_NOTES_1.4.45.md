# TrafficView 1.4.45 - Verbrauchsanzeige korrigiert

## Behoben

- Das Fenster "Datenverbrauch" zeigt die Tabelle jetzt dauerhaft in drei Bereichen:
  - **Intranet**: Upload, Download, Summe
  - **Internet**: Upload, Download, Summe
  - **Gesamt**: Upload, Download, Summe
- Jede Zeile behaelt die Spalten Taeglich, Waechentlich und Monatlich.
- Fehlende klassifizierte Messwerte werden als `–` angezeigt (keine irrefuehrenden Nullen).
- Die Fensterhoehe wird an die zusaetzlichen Zeilen angepasst; Schaltflaechen und Design bleiben erhalten.
- CSV-Export enthaelt dieselbe Drei-Bereiche-Gliederung.

## Ursache

- Die neuen Tabellenzeilen wurden zwar angelegt, aber die dynamische Hoehenberechnung in
  `UsageSummaryForm.UpdateDynamicLayout` beruecksichtigte nur die ersten vier Zeilen
  (Kopf + drei Datenzeilen). Die Zeilen 4-7 lagen ausserhalb der Grid-Hoehe und wurden
  dadurch nicht angezeigt.
- Die Hoehenberechnung umfasst jetzt alle neun Datenzeilen; die Tabelle wurde zugleich auf
  die geforderte Gliederung Intranet/Internet/Gesamt umgestellt.

## Unveraendert

- Gesamtmessung ueber `GetIfEntry2` und historische Verbrauchsdaten.
- Netzwerkerfassung und Klassifizierungslogik.
