# TrafficView 1.4.59 - Verlaufsgrafik wiederhergestellt (TV-UI-FIX-001)

## Behoben

- Die ursprünglichen Upload-/Download-Verlaufslinien unten links werden wieder
  unabhängig vom Zustand der klassifizierten Messung dargestellt
  (`if (this.ShouldDrawSparkline())` wie in Version 1.4.40).
- Die zusätzlichen Intranet-/Internet-Zahlenwerte unten links entfallen;
  `DrawClassifiedTrafficTexts` wurde aus der Live-Darstellung entfernt.

## Unveraendert

- Kreisförmige Anzeige, Pfeile, Pulsanimation, Geschwindigkeitsanzeige, Auslastungsringe.
- Taskleistenintegration, Kalibration, Fenstergröße und Design.
- Internetverbrauchserfassung, Speicherung und Verbrauchsstatistik.
