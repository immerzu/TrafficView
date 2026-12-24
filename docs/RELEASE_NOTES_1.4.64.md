# TrafficView 1.4.64 – Transparenz-Cache, klare Textplatte und Tray-Kontextmenü (TV-UI-FIX-004)

## Behoben

### A – Zeitweise dunkle Fläche rund um das Rundinstrument

- **Veralteter statischer Hintergrund-Cache:** `AttachTaskbarSnapshot` übernahm neue Taskleisten-Themes,
  ohne die feste Hintergrundebene (`staticSurfaceBitmap`) zu invalidieren. Ein Wechsel des
  Taskleisten-Themas (z. B. StartAllBack aktiv/inaktiv, hell/dunkel) ließ daher das alte, dunkle
  Bild stehen, bis ein anderer Anlass einen Neuaufbau auslöste. `HasTaskbarVisualThemeChanged`
  erkennt echte Farbwechsel (Toleranz 8 Kanalstufen gegen Abtastrauschen) und setzt
  `staticSurfaceDirty`; kleine Schwankungen lösen keinen unnötigen Neuaufbau aus.
- **Fehlgeschlagener Farbabgriff ersetzte das Thema durch dunklen DWM-Fallback:** Schlug
  `Graphics.CopyFromScreen` vorübergehend fehl (Sperrbildschirm, UAC, Displaywechsel), lieferte
  `CreateTaskbarVisualTheme` die DWM-Akzentfarbe als dunkles Ersatzthema. Jetzt bleibt bei
  vorhandenem Snapshot das zuletzt gültige Taskleisten-Thema erhalten; nur beim allerersten
  Start ohne Vorgänger wird der Fallback verwendet.

### A – Klare linke Anzeigefläche ohne weißen Schleier

- Die dunkle Textplatte heller Taskleisten wird für alle Transparenzstufen 0..75 % als eigene,
  deckende Anzeigefläche **nach** der skalierten Hintergrundebene gezeichnet. Zuvor lag sie in
  1.4.63 bei 0 % unter dem hellen Taskleisten-Randverlauf und wurde bei 25/50/75 % zusätzlich
  vom halbtransparenten Hilfspanel (`DrawTransparencyAwareInfoPanel`) überzogen – der weiße
  Schleier. Dieses Hilfspanel und der Balance-Verlauf werden auf der hellen Taskleisten-
  Textplatte nicht mehr darübergelegt.
- Farbe und Verlauf der Platte: deckend (`Alpha 255`) von `BackgroundBlue` nach `MeterCenterColor`,
  ohne hellen Highlight-Schleier. Damit hat die linke Anzeige dieselbe klare dunkle Palette wie
  Kreis/Kreismitte. Kontraste der unveränderten Signalfarben: 11,80:1 / 12,84:1 / 12,24:1 / 13,64:1.
- **Höhe exakt wie der sichtbare Kreis:** `GetVisibleTaskbarRingBounds` berechnet die tatsächlich
  gezeichnete äußere Ringbegrenzung je Modus. Die Platte übernimmt deren vertikale Ausdehnung
  und Mitte (MiniGraph-Taskleiste: sichtbarer Ring 42 px, Meter-Rechteck 48 px → Platte exakt
  42 px, Zeilen 8..49). Verlaufslinien und ihre weichen Enden liegen vollständig innerhalb
  dieser Fläche; für Standard wird die Linienposition dazu innerhalb der Kreishöhe gehalten.
- **Ausgewogene Zeilenlage:** Innerhalb der kreishohen Fläche rückt die Download-Zeile
  (Beschriftung und Wert) leicht nach unten, die Upload-Zeile leicht nach oben zur Mitte.
  Die Verlaufslinien bleiben unverändert am unteren Rand innerhalb der Fläche. Keine
  Änderung an Farben, Schriften, Skins, Größenverhältnissen, Ringen oder Animationen.
- Der Bereich rechts/um den Kreis folgt weiterhin dem Transparenzregler (0/25/50/75/100 % →
  Alpha 255/191/128/64/0 im Außenbereich); Kreis und Kreismitte bleiben bis 75 % deckend.
  100 % bleibt der bisherige HUD-Modus ohne Hintergrundfläche.

### B – Blockiertes Tray-Kontextmenü

- **Ursache:** `NotifyIcon_MouseUp` öffnete `sharedMenu.Show(Cursor.Position)` synchron mitten in
  der Maus-/Capture-Verarbeitung der Shell. Ging die Mauserfassung dabei verloren, ignorierte
  das Menü Aussenklicks und Escape; erst ein Klick auf ein anderes Fenster (z. B. die
  integrierte Anzeige) beendete es. Der Code ist seit älteren Versionen unverändert und wurde
  nicht durch die Rendering-Änderungen 1.4.62/1.4.63 verursacht.
- **Verzögertes Öffnen:** Das Menü wird nun per `BeginInvoke` erst nach dem MouseUp aus der
  Nachrichtenverarbeitung heraus geöffnet; die Klickposition wird sofort festgehalten.
- **Verankerung am Symbol:** Die Position wird mit `Shell_NotifyIconGetRect` aus dem echten
  Tray-Symbolrechteck bestimmt (Fallback: Klickposition), sodass das Menü direkt am Symbol
  oberhalb der Taskleiste erscheint und nicht am Bildschirmrand.
- **Zuverlässiges Schließen:** Ein 30-ms-Wächter läuft ausschließlich solange das Menü sichtbar
  ist. Er schließt bei Escape oder gedrückter Maustaste außerhalb des Menüs und aller offenen
  Untermenüs. Er schluckt keine Klicks, verwendet keine globalen Hooks, keine dauerhaften
  Timer, keine Fokusübernahme und keine zusätzlichen Abhängigkeiten. Menüaufbau und Einträge
  bleiben unverändert.

## Tests und Nachweise

- `Run-PopupDisplayTests.ps1`: 2609 Prüfungen, 0 Fehler. Neu: Theme-Cache-Invalidierung,
  Abtasttoleranz, Fallback-Erhalt, deckende/identische linke Fläche bei 25/50/75 %, Abnahme der
  Hintergrunddeckkraft rechts des Kreises, Höhe der Platte = Kreis, Verlaufslinien innerhalb,
  Schließregel und Menüanker.
- Echte StartAllBack-Prüfung: siehe `01_Ausgabe\Nachweis_1.4.64\` (Aufnahmen, Menüfenster-
  Position, 50 Öffnungs-/Schließzyklen). Eine vollständige 30-Minuten-Dauerbeobachtung und
  manuelle Bedienung aller Untermenüs war im Rahmen dieser Sitzung nicht abschließend möglich
  und wird nicht als durchgeführt behauptet.
