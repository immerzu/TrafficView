# TrafficView 1.4.63 - Optische Regression aus 1.4.62 behoben (TV-UI-FIX-003)

## Behoben

- **Ursprüngliche Schriftfarben wiederhergestellt:** Die in 1.4.62 eingeführte Abdunklung
  (`darkenFactor = 0.32 / 0.28`, `GetTaskbarSurfaceTextColor`, weiße Ersatzhöfe) ist entfernt.
  `TrafficPopupForm.TextPanelTextRendering.cs` entspricht wieder der Referenz 1.4.61:
  taskleistenintegrierte Hauptwerte werden wie bisher leicht Richtung Weiß aufgehellt,
  Beschriftungen behalten ihre Basisfarben. Download bleibt leuchtendes Gelb/Orange, Upload
  leuchtendes Grün. Desktop und dunkle Taskleisten sind unverändert.
- **Verwaschener Panelhintergrund im Textbereich beseitigt:** Nach dem Entfernen des
  Deckkraftdeckels in 1.4.62 lag die helle, an die Taskleiste angepasste Panelbasis auch unter
  der bisherigen hellgrauen Info-Platte; die hellen Signalfarben standen dadurch auf einem
  kontrastarmen, verwaschenen Grau. Auf hellen Taskleisten trägt jetzt eine dunkle Glasplatte
  aus der bestehenden Palette (`BackgroundBlue` bis `MeterCenterColor`, Alpha 248 → 240,
  dezenter Lichtverlauf 38) den gesamten Textbereich. Sie reicht bis 2 px vor den Kreis, damit
  auch die letzte Einheit (`/s`) vollständig auf der Platte liegt.
- **Nur der Textbereich wird angepasst:** Das übrige Panel behält die helle, warme
  Taskleisten-Anpassung. Kreis, Ringe, Kreismitte, der weiche Innenverlauf und der
  Taskleisten-Randverlauf bleiben unverändert. Die Verzweigung gilt ausschließlich für helle
  Taskleisten; dunkle Taskleisten zeichnen die Info-Platte pixelgleich wie bisher.

## Erhalten aus 1.4.62 (TV-UI-FIX-002)

- Vollständige Geschwindigkeitsangaben ohne Auslassungspunkte in allen fünf Anzeigemodi
  (passende Schriftgröße, Abstand vor dem Kreis).
- Transparenzregler 0..100 % ohne festen Deckkraftdeckel. Die eingestellte Deckkraft wirkt als
  Gesamtdeckkraft auf die Hintergrundebene; Kreis und Kreismitte bleiben bis 75 % deckend,
  bewusste weiche Kanten und Skin-Teiltransparenzen bleiben erhalten.

## Tests

- `tests\Run-PopupDisplayTests.ps1` (`tests\PopupDisplayTests.cs`), in `Run-AllTests.ps1`:
  2562 Prüfungen, 0 Fehler. Neu geprüft werden die leuchtenden Originalfarben in gerenderten
  Pixelbildern (helle und dunkle Taskleiste), die dunkle Textplatte inklusive Reichweite bis
  unter die Einheit, der helle Panelbereich außerhalb der Platte und Kontraste von
  7,78:1 bis 8,99:1 (Werte/Beschriftungen auf Platte RGB 57,60,85).
- Textpassung (alle fünf Modi, Skalierungen 90..150 %, DPI 96/120/144, Desktop/Taskleiste),
  Deckkraftwerte 255/191/128/64/0, gerenderte Hintergrundalphas, weiche Kanten, deckende
  Kreismitte und Renderpruefung aller fünf Modi bleiben grün.
- Bestehende Smoke-, Rendering-, Taskbar-Platzierungs-, Build/UserData-, Tooling- und
  Release-Tests weiterhin grün (`Run-AllTests.ps1` Exit 0).

## Nachweise

- `01_Ausgabe\Nachweis_1.4.63\`: echte StartAllBack-Taskleisten-Screenshots der gebauten
  Versionen 1.4.61 (Referenz), 1.4.62 (Regression) und 1.4.63 (korrigiert) bei identischen
  Einstellungen sowie die praktische Transparenzreihe 0/25/50/75/100 % der 1.4.63.
- Zusätzlich gerenderte Modus- und Transparenzmatrizen aus der echten Produkt-Zeichenroutine.
