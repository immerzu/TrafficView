# TrafficView 1.4.51 - Automatische Erfassung und finale UI-Korrektur

## Automatische Traffic-Erfassung

- Der Menueeintrag "Klassifizierte Messung (Intranet/Internet)" wurde vollstaendig entfernt.
- Die klassifizierte Messung ist jetzt eine permanente Grundfunktion und startet bei jedem
  Programmstart automatisch (Administratorfreigabe wie bisher erforderlich).
- Eine frueher gespeicherte Deaktivierung wird ignoriert und blockiert die Erfassung nicht mehr.
- Bei voruebergehenden Ausfaellen erfolgt eine begrenzte automatische Wiederherstellung
  (maximal drei Versuche, 20 s Abstand); eine abgelehnte UAC-Freigabe wird nicht wiederholt.
- Die Gesamtmessung bleibt bei einem Erfassungsausfall aktiv; die Ursache wird als Hinweis
  angezeigt.

## Oberflaeche

- Tabellenzeilen werden aus der tatsaechlichen Texthoehe berechnet; keine abgeschnittenen
  Zahlen/Buchstaben mehr, vollstaendige untere Abschlusslinie.
- Schaltflaechenleiste fest am unteren Fensterrand; alle Schaltflaechen samt Rahmen sichtbar.
- Abgerundete, plastische Reiter; Kacheln mit Farbverlauf, Lichtkante und Schatten;
  Schaltflaechen mit Farbverlauf und Rundung; Diagrammbalken mit Lichtkante.
- Hauptmenue mit abgerundeten Aussenkanten (DWM) und kompaktem Kopfbereich.
- Leere Diagrammzustaende als zentrierte Hinweiskarte; Tooltips nur bei echten Daten.
- Layout fuer 100/125/150/200 % skaliert (Schrift, Zeilen, Abstaende, Fenstergroesse).

## Unveraendert

- Messlogik, Kalibrierung, Monatsabrechnung, Verbrauchsspeicherung und alle Menuefunktionen
  ausser dem entfernten Aktivierungseintrag.
