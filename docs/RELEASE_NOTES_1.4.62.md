# TrafficView 1.4.62 - Vollstaendige Geschwindigkeiten, ehrliche Deckkraft und Lesbarkeit (TV-UI-FIX-002)

## Behoben

- **Abgeschnittene Geschwindigkeitsangaben:** In Standard, MiniGraph und MiniSoft wurden Werte wie
  `64,3 KB/s` als `64,3 K...` abgeschnitten. Der Wertbereich endet jetzt in allen Modi mit
  sicherem Abstand vor dem Kreis; zu breite Werte werden ohne Auslassungspunkte schrittweise
  verkleinert, bis Zahl und Einheit vollstaendig hineinpassen. Simple und SimpleBlue behalten
  ihr bisheriges Wachstums- und Anpassungsverhalten.
- **Zusaetzliche Transparenz in der Taskleiste:** Die feste Begrenzung
  `TaskbarIntegratedPanelMaxBackgroundAlpha = 122` (mindestens 52,16 % Hintergrundtransparenz)
  ist entfernt. `GetStaticPanelBackgroundAlpha` liefert im Taskleisten- und Desktopmodus
  denselben, aus `TransparencyPercent` berechneten Alpha-Wert (0 % = 255 ... 100 % = 0).
- **Transparenzregler ueber den gesamten Bereich:** Im taskleistenintegrierten Modus wirkt die
  eingestellte Deckkraft jetzt als Gesamtdeckkraft auf die Hintergrundebene. Die gestalterisch
  vorgesehenen Teiltransparenzen (weiche Kanten, Verlauf, Lichtplatte, Skin-Assets) bleiben
  relativ erhalten. Kreis, Kreismitte und die dynamischen Ringe werden davon getrennt und
  weiterhin deckend gezeichnet.
- **Schrift auf hellen Taskleisten:** Bei heller Taskflaeche werden fuer Beschriftungen und Werte
  dunkle Varianten derselben Signaltoene mit hellem Hof verwendet. Dunkle Taskleisten und der
  Desktop behalten ihre bisherigen Farben.

## Unveraendert

- Alle fuenf Anzeigemodi (`Standard`, `Simple`, `SimpleBlue`, `MiniGraph`, `MiniSoft`), Skins,
  Farben, Kreisgrafiken, Pfeile, Animationen, Verlaufsgrafik und Bedienung.
- Desktop-Darstellung: Simple und SimpleBlue sind pixelgleich zum Ausgangsstand; bei den
  uebrigen Modi liegen Aenderungen ausschliesslich im Textbereich.
- Bewusst transparente Bereiche (abgerundete Ecken, weiche Uebergaenge, transparente Anteile
  der Simple-/SimpleBlue-Assets) bleiben erhalten; es wird nicht das ganze Fenster opaque
  geschaltet.
- Taskleisten-Platzierung, Groessenanpassung und Diagnose aus 1.4.60/1.4.61.

## Tests

- Neu: `tests\Run-PopupDisplayTests.ps1` mit `tests\PopupDisplayTests.cs` (in `Run-AllTests.ps1`
  eingebunden): 2559 Pruefungen, 0 Fehler.
  - Textpassung fuer alle fuenf Modi, Skalierungen 90..150 %, DPI 96/120/144, Desktop und
    Taskleiste, jeweils Download und Upload mit kritischen Geschwindigkeitsstrings.
  - Alpha-Werte des Reglers, gerenderte Hintergrunddeckkraft (ca. 255/191/128/64/0), monotone
    Abnahme, deckende Ringmitte bis 75 %, transparente Ecken und weiche Kanten.
  - Kontraste auf hellen und dunklen Taskleisten (hell 4,92:1 bis 9,62:1 gegen dunkelsten
    Panelton bzw. Taskflaeche; dunkel 11,77:1 bis 13,61:1).
  - Renderpruefung aller fuenf Modi auf dem Desktop und in der Taskleiste.
- Bestehende Tests (Smoke, Rendering, Taskbar-Platzierung, Build/UserData, Tooling, Release)
  weiterhin gruen; `Run-AllTests.ps1` endet mit Exit 0.

## Nachweise

- `01_Ausgabe\Nachweis_1.4.62\`: Vorher-/Nachher-Screenshots bei 0, 25, 50, 75 und 100 %
  Transparenz auf heller und dunkler Taskleiste, Modusmatrizen, Messwerttabelle und
  praktische Aufnahme der gebauten EXE (`Praxis_Desktop_MiniGraph_0Prozent.png`).
