# TrafficView 1.4.66 – Absicherung Taskleistenintegration (TV-UI-FIX-006)

## Behoben

### A01 – Cache-Invalidierung an der Hell-/Dunkel-Grenze

- **Befund bestätigt:** `HasTaskbarVisualThemeChanged` verglich nur Kanalabweichungen mit Toleranz 8
  (Overlay 4). Die statische Hintergrundebene wählt über `IsLightTaskbarSurface()` zwischen heller
  Textplatte und dunklem Zweig, dynamische Ebenen fragen dieselbe Klassifizierung ab. Eine
  Farbänderung mit allen Kanälen unter 8, die aber die Helligkeitsgrenze 0,55 überschreitet, konnte
  daher den Cache unverändert lassen und statische/dynamische Ebenen auseinanderlaufen lassen.
- **Korrektur:** `IsLightTaskbarColor(Color)` als gemeinsame statische Klassifizierung (Luminanz
  ≥ 0,55). `HasTaskbarVisualThemeChanged` prüft zuerst, ob sich die Klassifizierung zwischen
  gerendertem Stand und neuem Messwert unterscheidet, und invalidiert in diesem Fall unabhängig von
  der Farbtoleranz. Innerhalb derselben Klasse gelten weiter Toleranz 8 / Overlay 4.
- **Regressionstest:** RGB(138,138,138) ist dunkel, RGB(142,142,142) ist hell (Abweichung nur 4
  Kanäle). Richtungswechsel dunkel→hell und hell→dunkel müssen invalidieren. An einem Formular
  wird dunkel gerendert, danach hell angehängt: `staticSurfaceDirty=True` und
  `IsLightTaskbarSurface()=True` – statische und dynamische Ebene können nicht auseinanderlaufen.

### A02 – Escape nur im eigenen Eingabekontext unterdrücken

- **Befund bestätigt:** `SharedMenuKeyboardHookProc` gab bei sichtbarem Menü für jede Escape-Taste
  `1` zurück und schluckte sie damit systemweit, auch wenn eine fremde Anwendung den Fokus hatte.
- **Korrektur:** `IsSharedMenuInputContextActive()` prüft das tatsächliche Vordergrundfenster:
  Hauptmenü, offenes Untermenü (inklusive Kindfenster) oder das Popupfenster als Owner beim Aufruf
  über die integrierte Anzeige. Nur dann liefert der Hook `1` und schluckt Escape.
  - Ist eine fremde Anwendung aktiv, wird `CallNextHookEx` ausgeführt; Escape erreicht die fremde
    Anwendung unverändert. Das eigene Menü wird lediglich passiv geschlossen.
  - Maus-Hook und 30-ms-Rückfalltimer schlucken weiterhin keine Eingaben.
- **Hook-Entfernung und Fehlerpfade:** Hooks werden nur in `Menu_Opening` installiert und in
  `Menu_Closed`, `ExitThreadCore` sowie neu in `CleanupSharedMenuAfterShowFailure()` entfernt.
  Beide `sharedMenu.Show(...)`-Aufrufe (Tray und integrierte Anzeige) räumen bei einer Ausnahme
  Timer, Armed-Zustand, Hooks, Menüquelle und TopMost-Pause auf. Keine dauerhafte
  Eingabeüberwachung, keine zusätzlichen Abhängigkeiten.

## Tests

- `Run-PopupDisplayTests.ps1`: 2632 Prüfungen, 0 Fehler (neu: Helligkeitsgrenze dunkel/hell,
  Grenzüberschreitung in beide Richtungen, Ebenenabgleich am Formular, Escape-Unterdrückung nur bei
  eigenem Eingabekontext).
- `Run-AllTests.ps1`: Exit 0, Build/EXE 1.4.66.0; Taskbar-Platzierung 58/0, Smoke, Rendering,
  Build-UserData, Tooling und Release-Tests grün.

## Praxis und Grenzen

- 5-Minuten-Dauerbetrieb der finalen 1.4.66 unter StartAllBack ohne synthetische Eingaben:
  `01_Ausgabe\Nachweis_1.4.66\Dauerbetrieb_1.4.66.csv`: 30 Messpunkte über 300,4 s, durchgehend
  `alive=True`, `responding=True`; CPU-Gesamtzeit Delta 14,171 s → 4,717 % eines Kerns
  (47,17 ms/s), Working Set 64,59–71,83 MB (Mittel 67,32 MB), Private 41,63–45,70 MB
  (Mittel 42,83 MB). Ein erster Startversuch wurde durch eine laufende Nutzerinstanz 1.4.65
  blockiert und als `Dauerbetrieb_1.4.66_blockiert_durch_laufende_1.4.65.csv` dokumentiert;
  nach Freigabe des Mutex lief die Messung vollständig. Keine dauerhaften Hooks/Timer.
- Echte StartAllBack-Aufnahme der finalen 1.4.66: `StartAllBack_echt\1.4.66_Transparenz50_1x.png`
  und `_3x.png`; Erscheinungsbild unverändert zu 1.4.65.
- Die physische Escape-Weiterleitung an eine fremde Anwendung wurde nicht mit synthetischen
  Tastatureingaben am Desktop geprüft (Nutzerregel: keine Eingaben ohne frischen Screenshot;
  keine weitere Desktop-Bedienung). Der Code pflegt den Fremdkontext über
  `CallNextHookEx` unverändert weiter; die Entscheidungslogik ist automatisiert getestet.
- Keine vollständige manuelle Untermenü-/Eintragsmatrix und keine wiederholten manuellen
  Fenster-/Fokuswechsel; nicht als durchgeführt behauptet.
