# TrafficView 1.4.44 - Klassifizierte Messung (Intranet/Internet)

## Neu

- Optionale Echtzeitmessung getrennt nach Intranet und Internet, jeweils Download und Upload.
- Aktivierung ueber das Kontextmenue "Klassifizierte Messung (Intranet/Internet)".
- Separater Erfassungsprozess `TrafficView.Capture.exe` mit Administratorrechten; die Hauptanwendung laeuft weiterhin ohne erhoehte Rechte.
- VPN-Verkehr zaehlt zum Internet; der virtuelle VPN-Adapter wird nicht zusaetzlich gezaehlt.
- Routerunabhaengig, ohne Router-Zugangsdaten, ohne zusaetzliche Treiber oder Dienste.
- Kompakte Anzeige im Overlay: `I Download/Upload` (Intranet) und `N Download/Upload` (Internet).
- Verbrauchsstatistik um Intranet-/Internet-Download und -Upload fuer Tag, Woche und Monat erweitert.
- CSV-Export enthaelt die vier klassifizierten Werte.
- Getrennte Speicherung in `Verbrauch_Klassifiziert.txt`; die bestehende `Verbrauch.txt` bleibt unveraendert.
- Bibliothek: Microsoft.Diagnostics.Tracing.TraceEvent 2.0.49 (MIT), FastSerialization und OSExtensions.

## Hinweise

- Beim Aktivieren fragt Windows einmalig nach der Administratorfreigabe. Wird sie abgelehnt, bleibt die Gesamtmessung aktiv.
- Bei aktivem Full-Tunnel ist auf der physischen Schnittstelle nur die VPN-Huelle sichtbar; sie zaehlt als Internet. Innere Ziele werden nicht getrennt ausgewiesen.
- Es werden keine Paketinhalte, IP-Adressen oder Mitschnitte gespeichert.
- Die Gesamtmessung ueber GetIfEntry2 bleibt unabhaengig und fuehrend.

## Tests

- Vollstaendiger Testlauf inklusive neuem Klassifizierungs-Test (Erfassungsprozess, Pipe, Sitzungsaufraeumen, Sprachschluessel).
- Praktische Messung mit Intranet- und Internetverkehr, parallel, bei aktivem VPN.
