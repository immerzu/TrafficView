# TrafficView 1.4.60 - Taskleisten-Integration bei Skalierung ueber 100 Prozent und Diagnose (TV-TASKBAR-001)

## Behoben

- Bei aktiver Taskleisten-Integration begrenzt das Overlay die gespeicherte Popup-Skalierung
  auf hoechstens 100 Prozent, damit es immer in die nutzbare Taskleistenhoehe passt.
  Bei 110/125/150 Prozent fuehrte die Hoehe (64/73/87 px) sonst zu "Kein Platz auf der
  Taskleiste", obwohl horizontal genug Platz war.
- Die gespeicherte Einstellung `PopupScalePercent` bleibt unveraendert; ohne
  Taskleisten-Integration (Desktop) wirkt sie wie bisher.

## Neu

- Jede Ablehnung "Kein Platz" wird in die Logdatei geschrieben (Dialog- und Timer-Pfad),
  einmal je Ablehnungsgrund und Lauf. Der Eintrag nennt Version, PopupScalePercent,
  ClientSize, DPI, Skin-ID, Taskleisten-Bounds, Edge, IsHidden, usableBounds, Inset,
  OccupiedBounds, protectedEdge, probe, rightLimit/bottomLimit, placementX/Y, Contains
  und fitsEdge. Keine Netzwerk- oder Verbrauchsdaten.
- Neuer Regressionstest `tests\Run-TaskbarPlacementTests.ps1` mit simulierter Taskleiste
  fuer die Skalierungen 90/100/110/125/150 Prozent (schlaegt ohne den Fix fehl).

## Unveraendert

- Kreisförmige Live-Anzeige, Pfeile, Pulsanimation, Verlaufsgrafik.
- Kalibration, Klassifizierung, Verbrauchsstatistik, Fenstergroessen und Design.
- Kandidaten 2 bis 4 (Protected-Probe, Skin-ClientSize, Pixel-Scan) wurden nicht geaendert,
  nur protokolliert.
