# TrafficView 1.4.61 - Taskleisten-Randabstand bei DPI-Rundung (TV-TASKBAR-002)

## Behoben

- Der DPI-abhaengige Taskleistenrandabstand (`TaskbarInsetThickness = 2`) wird jetzt zentral
  berechnet (`GetTaskbarInsetThickness` = `max(1, DpiHelper.Scale(2, DPI))`) und in
  Groessenberechnung, Platzierung, Positionswiederherstellung und Diagnose identisch verwendet.
- Vorher multiplizierte die Platzierung den Randabstand zusaetzlich mit dem Popup-/Taskleisten-
  Faktor: Bei DPI 120 (125 %) wurden daraus 4 px statt 3 px. Die nutzbare Hoehe sank von 95 auf
  93 px, das 99x95-Overlay passte nicht mehr und wurde als "Kein Platz auf der Taskleiste"
  abgelehnt, obwohl horizontal ueber 2100 px frei waren.
- Problemfall (DPI 120, Taskbar 2560x101, PopupScale 100 %): vorher Rand 4 px, nutzbare Hoehe
  93 px, nicht platziert; nachher Rand 3 px, nutzbare Hoehe 95 px, platziert.
- Tatsaechlich zu kleine freie Flaeche wird weiterhin korrekt abgelehnt.

## Unveraendert

- Popup-Skalierung in der Taskleiste (hoechstens 100 %) und auf dem Desktop (unveraendert).
- Live-Anzeige, Pfeile, Animationen, Verlaufsgrafik, Kalibration, Verbrauchserfassung und
  gespeicherte Einstellungen.

## Tests

- `tests\TaskbarPlacementTests`: 58 Pruefungen — DPI 96/120/144/168/192 x PopupScale
  90/100/110/125/150 % x horizontal/vertikal, Problemfall DPI 120, schmale Taskleiste abgelehnt.
