# TrafficView 1.4.46 - Verbrauchsfenster mit Reitern und Diagrammen

## Neu

- Fenster "Datenverbrauch" mit drei Reitern: **Uebersicht**, **Tagesverlauf**, **Wochenverlauf**.
- Uebersicht mit drei Monatskarten (Intranet gruen, Internet blau, Gesamt neutral) und kompakter Tabelle:
  - Intranet: Upload, Download, Summe
  - Internet: Upload, Download, Summe
  - Gesamt: Upload, Download, Summe
  - Spalten: Heute, Woche, Monat
- Tagesverlauf: gestapeltes Balkendiagramm je Kalendertag des aktuellen Monats.
- Wochenverlauf: gestapeltes Balkendiagramm je Kalenderwoche (Montag bis Sonntag), auf den Monat begrenzt, mit Datumsbereichen.
- Umschaltung Gesamt / Download / Upload in beiden Diagrammen.
- Tooltips mit Datum, Intranet-/Internet- und Gesamtwerten.
- Fehlende Messwerte werden als `–` angezeigt; gemessene Nullwerte und fehlende Daten sind im Diagramm unterscheidbar.
- CSV-Export enthaelt die Drei-Bereiche-Tabelle und die Tageswerte des aktuellen Monats.

## Abrechnung

- Ausschliesslich aktueller Kalendermonat (lokal): Monatserster 00:00 bis Monatsbeginn des Folgemonats.
- Woche: aktuelle Kalenderwoche, auf den aktuellen Monat begrenzt.
- Monatswechsel wird bei laufendem Programm automatisch beruecksichtigt (30-s-Aktualisierung).
- Historische Verbrauchsdaten bleiben unveraendert; keine nachtraegliche Aufteilung.

## Behoben

- Untere Abschlusslinie der Verbrauchstabelle ist vollstaendig (Zeilenhöhe beruecksichtigt Rahmen).
- Die zuvor fehlenden klassifizierten Zeilen werden angezeigt.

## Unveraendert

- Netzwerkerfassung, VPN-Klassifizierung und Gesamtmessung.
