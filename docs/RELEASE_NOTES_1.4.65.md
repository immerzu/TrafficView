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
  Daten in `01_Ausgabe\Nachweis_1.4.65\Dauerbetrieb_1.4.65.csv`: 30 Messpunkte über 300,3 s,
  durchgehend `alive=True`, `responding=True`; mittlere CPU-Last 3,959 % eines Kerns
  (39,59 ms/s), Working Set 66,76–70,22 MB, Private 41,86–44,84 MB.
- Vergleichende CPU-Messung 1.4.64 gegen 1.4.65 unter identischer Konfiguration über je 5 Minuten:
  - 1.4.64 (`Vergleich_1.4.64_5min.csv`): 30 Messpunkte/300,4 s, alive/responding durchgehend,
    CPU 13,344 s → **4,442 %** eines Kerns (44,42 ms/s), Working Set Mittel 65,33 MB,
    Private Mittel 42,30 MB.
  - 1.4.65: CPU 11,890 s → **3,959 %** eines Kerns, Working Set Mittel 67,70 MB,
    Private Mittel 42,58 MB.
  - Keine relevante Erhöhung: CPU rund 10,9 % niedriger im Rahmen der Messung, Speicher
    praktisch gleich (+0,28 MB Private im Mittel). Keine dauerhafte Zusatzüberwachung.
- 50 Menüzyklen an der gebauten 1.4.65: ein echter 3-ms-Außenklick (sofort vom Maus-Hook erfasst)
  plus 49 Öffnen/Escape-Zyklen über Fensternachrichten. Keine Hook-Fehler im Log.
- Nicht vollständig durchgeführt: manuelle Klickmatrix aller regulären Menüeinträge und Untermenüs,
  Wechsel aller fünf Anzeigemodi und Transparenzstufen im 5-Minuten-Dauerbetrieb, wiederholte
  manuelle Fenster-/Fokuswechsel. Diese Punkte werden ausdrücklich als offen gekennzeichnet.

## Tests

- `Run-AllTests.ps1`: Exit 0, Build/EXE 1.4.65.0; PopupDisplayTests **2623 Prüfungen, 0 Fehler**
  (neu: kumulierte +4/+4-Farbdrift gegen gerenderten Stand, Neuaufbau aktualisiert Vergleichsbasis,
  drei fehlgeschlagene Abgriffe, Wiederherstellung mit dunklem Messwert).
- Taskbar-Platzierung 58/0; Smoke, Rendering, Build/UserData, Tooling, Release alle grün.
