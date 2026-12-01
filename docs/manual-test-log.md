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

## 1.4.42 (2026-11-26, TV-GROSS-004)

- Datum: 2026-11-26
- Gegenstand: Technische Restabsicherung; keine praktische Bedienpruefung
- Automatisiert: `tests\Run-AllTests.ps1` Exit 0 (Build, 68 Smoke-Tests, Rendering-Test,
  Build-UserData, Tooling, Release-Script, Release-Failure, Release-Safety)
- Nicht durchgefuehrt: Menue, Kalibrierung, Transparenzdialog, CSV-Export,
  Loeschbestaetigung, Sprachwechsel, Skin-Auswahl, Maustastenbelegung, Fensterziehen,
  DPI 125/150/200, Mehrmonitorbetrieb
- Begruendung: erfordert echte Maus-/Tastatureingabe auf dem produktiven Desktop;
  auf Anweisung des Nutzers unterlassen
- Hinweis: N-21 (doppelte DPI-Skalierung) ist per Code-Beleg ausgeschlossen
  (`AutoScaleMode.None` im Overlay, keine zusaetzliche DPI-Multiplikation in den Dialogen),
  nicht per Live-Messung


## 1.4.55 (2026-12-01, TV-NET-011-A)

- Automatisierte Hintergrundabnahme statt Bedienung des Nutzerdesktops: echte UsageSummaryForm auf privatem, niemals zum Eingabedesktop umgeschalteten Windows-Desktop, native PrintWindow-Aufnahmen bei 96 DPI.
- 548 unveraenderte reale Verbrauchszeilen: Upload 9.349.260 B, Download 19.671.652 B, Gesamt 29.020.912 B; Heute/Woche/Monat am Monatsersten identisch. Uebersicht, 31 Tagesgruppen, fuenf Monatswochen, Tooltip- und CSV-Werte exakt verglichen. 787 Checks bestanden; drei Bilder unabhaengig visuell geprueft.
- Einziger Zusatzfix: Mindesthoehe der Diagramm-Auswahlleiste folgt der ComboBox-Hoehe einschliesslich Raendern; zuvor zwei Pixel beschnitten. Strenger Layouttest danach bestanden, keine Designaenderung.
- Zwei normale Prozesse mit echtem Program.Main und regulaerem ApplicationContext.ExitThread: beide Exit0, geladene Summen unveraendert und neue reale Messwerte automatisch gespeichert; Dateipraefixe byteidentisch. Keine Maus/Tastatur, Fensteraktivierung, neue Transferpruefung oder Veraenderung produktiver Daten.
- Unabhaengige Kontrolle und Nachweise: 01_Ausgabe/Nachweis_1.4.55/UNABHAENGIGE_KONTROLLE_20261201.md, UI_CSV_Abnahme.json und AbnahmeTools/RestartRuntime/lifecycle-run1.json sowie lifecycle-run2.json. Details und Messgrenzen: TV-NET-011_NACHWEIS_20261201.md.
- Keine erneute manuelle Abnahme anderer Fenster, DPI-Stufen oder Mehrmonitoranordnungen behauptet. Alle 67 geschuetzten Live-Dateien gegen Ausgangsstand unveraendert.
