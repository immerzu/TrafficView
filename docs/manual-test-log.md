# TrafficView manueller Teststatus

Dieses Log ist fuer kurze Release-Notizen nach der UI-Checkliste gedacht.

## 1.4.41 (Vorabpruefung 2026-11-25, TV-GROSS-003)

- Datum: 2026-11-25
- Gegenstand: portable Kopie aus `dist`, isoliert unter `%TEMP%\TrafficViewPortableCheck`
- Ergebnis: automatisierte Pruefung bestanden; mehrere Punkte nicht durchfuehrbar
- Geprueft:
  - Start in allen fuenf Anzeigemodi (Standard, MiniGraph, MiniSoft, Simple, SimpleBlue): Prozess laeuft, Overlay sichtbar, Modi unterscheiden sich sichtbar.
  - Live-Traffic: 30 MB Download, Anzeige zeigt 7,8 MB/s DL / 678 KB/s UL; `Verbrauch.txt` mit 38 Datensaetzen geschrieben.
  - Instanzschutz: zweite Instanz wird blockiert (Dialog bleibt offen, Log: "Ein zweiter Start ... wurde blockiert").
  - Taskleistenintegration: Start und eigenes Fenster im Taskbar-Modus.
  - Transparenz 0 Prozent: Start ohne Fehler, Fenster vorhanden.
  - Erneuter Start mit vorhandenen Daten: laeuft.
- Nicht durchgefuehrt (keine echte Bedienung moeglich):
  - Menueoeffnung, Kalibrierungsdialog bedienen, CSV-Export, Loeschbestaetigung, Sprachwechsel im Menue, Skin-Auswahl (keine Skins installiert), DPI 125/150/200, Maustastenbelegung.
- Hinweis: Ein erster Testlauf mit `AdapterId=automatic` statt `__AUTO__` zeigte 0 B/s; das war ein Fehler der Test-INI, nicht des Programms.

## 1.4.39

- Datum: 2026-08-19
- Gegenstand: runde Download-Anzeige, Schrumpfen bei nachlassendem/endendem Download
- Ergebnis: bestanden
- Beobachtung: Ring gleitet beim Schrumpfen weich statt zu haken
- Nutzerbestaetigung: "Erscheint jetzt besser, die anzeige"

## 1.4.38

- Datum: 2026-08-19
- Gegenstand: Ueber-Dialog (Logo + Programminformationen)
- Ergebnis: bestanden
- Beobachtung: Logo mittig oben; Programmname, Version, Copyright korrekt sichtbar; Dialog verkleinerbar und schliessbar
- Nutzerbestaetigung: "Anzeige ist wieder korrekt"

## 1.4.34

- Manuelle UI-Checkliste: vom Nutzer durchgefuehrt und als korrekt bestaetigt (Nutzerangabe 2026-08-18).
- Automatisierte Tests: nicht in dieser Session erneut ausgefuehrt.
- Release-Tag: v1.4.34 zeigt auf 662706d.
- Portable-Ausgabe: TrafficView_Portable_1.4.34.zip in F:\001_Coding_Projekte\TrafficView_Moi\01_Ausgabe.

## 1.4.25

- Automatisierte Tests: gruen
- GitHub Actions CI: gruen
- Manuelle UI-Checkliste: noch nicht erneut dokumentiert
- Hinweise: aktueller Entwicklungsstand ist technisch abgesichert; vor der naechsten Veroeffentlichung `docs\ui-release-checklist.md` abarbeiten und Ergebnis hier nachtragen.
