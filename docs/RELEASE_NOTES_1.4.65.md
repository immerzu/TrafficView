# TrafficView 1.4.65 – Absicherung der Taskleistenstabilität (TV-UI-FIX-005)

## A01 – Hintergrund-Cache am tatsächlich gerenderten Zustand

- **Befund der unabhängigen Prüfung bestätigt:** `AttachTaskbarSnapshot` verglich das neue Theme mit dem
  unmittelbar vorherigen Messwert. Zwei Schritte von je +4 Kanalstufen blieben einzeln unter der
  Toleranz 8 und lösten zusammen nie einen Neuaufbau aus, obwohl das gerenderte Bild um +8 abwich.
- **Korrektur:** Neuer gerenderter Vergleichsstand `renderedTaskbarTheme` / `hasRenderedTaskbarTheme`.
  `MarkTaskbarBackgroundRendered()` speichert das Theme unmittelbar nach dem tatsächlichen Zeichnen
  der statischen Hintergrundebene in `RenderStaticPopupSurface`. `AttachTaskbarSnapshot` vergleicht
  jeden neuen Messwert mit diesem gerenderten Stand, nicht mehr mit dem letzten Messwert.
  `ResetRenderedTaskbarTheme()` leert den Stand beim Deaktivieren der Taskleistenintegration.
- **Toleranz unverändert:** Kleine Schwankungen unter 8 Kanalstufen lösen weiter keinen unnötigen
  Neuaufbau aus; kumulierte Abweichungen ab 8 gegenüber dem gerenderten Bild sowie Hell/Dunkel-Wechsel
  invalidieren zuverlässig.
- **Regressionstest:** Zwei aufeinanderfolgende +4-Schritte (249,234,214 → 253,236,218 gegen
  gerendert 245,232,210) müssen beim zweiten Schritt `staticSurfaceDirty` setzen. Nach Neuaufbau ist
  der neue Zustand die Vergleichsbasis. Drei fehlgeschlagene Farbabgriffe behalten das zuletzt
  gültige Thema; ein danach wieder gültiger dunkler Messwert invalidiert gegen das gerenderte helle
  Bild. Keine sichtbare Änderung am Erscheinungsbild.

## A02 – Kontextmenü: keine verpassten Kurzklicks

- **Befund bestätigt:** Der 30-ms-Polling-Wächter konnte bei verlorener regulärer Mauserfassung einen
  sehr kurzen Außenklick zwischen zwei Abfragen verpassen.
- **Korrektur:** Während das gemeinsame Menü sichtbar ist, installiert `Menu_Opening` temporäre
  Low-Level-Hooks (`WH_MOUSE_LL`, `WH_KEYBOARD_LL`). `Menu_Closed` und `ExitThreadCore` entfernen sie
  wieder. Es gibt keine dauerhafte Eingabeüberwachung.
  - Maus-Hook erfasst jeden Druck von Links-/Rechts-/Mittel-/X-Taste sofort. Liegt der Punkt außerhalb
    von Hauptmenü und allen offenen Untermenüs, wird das Menü per `BeginInvoke` mit `AppClicked`
    geschlossen. Klicks innerhalb oder auf Untermenüs bleiben unangetastet.
  - Tastatur-Hook erfasst Escape im geöffneten Menü, schließt es mit `Keyboard` und schluckt nur
    dieses Escape, solange das Menü sichtbar ist.
  - Der bisherige 30-ms-Timer bleibt ausschließlich als Rueckfallebene, falls ein System-Hook nicht
    installiert werden kann. In diesem Fall wird einmal `tray-menu-hooks-fallback` protokolliert.
- Verzögerte Öffnung nach `NotifyIcon_MouseUp` und Verankerung am Tray-Symbol per
  `Shell_NotifyIconGetRect` aus 1.4.64 bleiben unverändert. Menüstruktur und Einträge unverändert.

## Praxisprüfung und Grenzen

- 5-Minuten-Dauerbetrieb der 1.4.65 unter StartAllBack (Nutzeranweisung: von 30 auf 5 Minuten reduziert),
  Daten in `01_Ausgabe\Nachweis_1.4.65\Dauerbetrieb_1.4.65.csv`.
- 50 Menüzyklen an der gebauten 1.4.65: ein echter 3-ms-Außenklick (sofort vom Maus-Hook erfasst)
  plus 49 Öffnen/Escape-Zyklen über Fensternachrichten. Keine Hook-Fehler im Log.
- Vergleichende CPU-Messung 1.4.64 gegen 1.4.65: Ergebnisse siehe Nachweisbericht.
- Nicht vollständig durchgeführt: manuelle Klickmatrix aller regulären Menüeinträge und Untermenüs,
  Wechsel aller fünf Anzeigemodi und Transparenzstufen im 5-Minuten-Dauerbetrieb, wiederholte
  manuelle Fenster-/Fokuswechsel. Diese Punkte werden ausdrücklich als offen gekennzeichnet.
