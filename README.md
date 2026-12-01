# TrafficView 1.4.55
## Deutsch

TrafficView ist eine kleine portable Windows-Anwendung, die die aktuelle Download- und
Upload-Geschwindigkeit in einem schwebenden Fenster anzeigt. Das Fenster laesst sich frei
platzieren oder in die Taskleiste einbetten.

Funktionen:

- aktuelle Download- und Upload-Geschwindigkeit mit Ring- und Segmentanzeige
- fuenf Anzeigemodi: Standard, MiniGraph, MiniSoft, Simple, SimpleBlue
- Taskleisten-Integration und freie Platzierung auf dem Bildschirm
- Skin-System fuer das Erscheinungsbild
- Datenverbrauch: Uebersicht, Tages- und Wochenverlauf, CSV-Export
- getrennte Messung von Intranet und Internet mit automatischer Klassifizierung
- Oberflaeche auf Deutsch, Englisch, Russisch und Chinesisch (vereinfacht)
- portabler Betrieb ohne Installation, nur eine aktive Instanz
- benoetigt .NET Framework 4.8.1; alle Daten liegen neben der EXE

TrafficView erlaubt im Normalbetrieb nur eine aktive Instanz. Ein zweiter Start zeigt nur einen Hinweis und laesst die bereits laufende Instanz weiterarbeiten.

### Portable -> Portable: Datenverbrauch uebernehmen

Wenn eine neue Portable-Version entpackt wird und die bisherigen Verbrauchsdaten erhalten bleiben sollen, muessen diese Dateien aus dem alten Portable-Ordner in den neuen Portable-Ordner neben `TrafficView.exe` kopiert werden:

- `Verbrauch.txt`
- `Verbrauch.archiv.txt` falls vorhanden
- alle `Verbrauch.archiv.*.txt.gz` falls vorhanden
- alle `Verbrauch.notgespeichert*.txt` falls vorhanden (noch nicht uebernommene Rettungsdaten)
- die zugehoerigen `Verbrauch.notgespeichert*.txt.meta` falls vorhanden (Transaktionsdaten)
- `Verbrauch_Klassifiziert.txt` falls vorhanden
- `Verbrauch_Klassifiziert.archiv.txt` falls vorhanden
- alle `Verbrauch_Klassifiziert.archiv.*.txt` falls vorhanden
- `TrafficView.settings.ini`
- `TrafficView.settings.ini_` falls vorhanden
- `TrafficView.capture.ini` falls vorhanden

Damit bleiben aktuelle Verbrauchsdaten, ausgelagerte Archivdaten, komprimierte Monatsarchive, offene Rettungstransaktionen samt Metadaten sowie Adapter-, Kalibrations- und Anzeigeeinstellungen erhalten. Die Datei `TrafficView.settings.ini_` dient zusaetzlich als Sicherungskopie der gespeicherten Einstellungen.

### Internetverbrauch

Die Verbrauchsstatistik zaehlt ausschliesslich gemessenen Internet-Upload und Internet-Download. Gesamt ist deren Summe. Die Erfassung startet automatisch, unabhaengig vom Datenverbrauchsfenster und vom fuer die Live-Geschwindigkeit ausgewaehlten Adapter. Vorhandene Kalibration und Anzeigeeinstellungen werden uebernommen.

Der vorhandene separate Prozess `TrafficView.Capture.exe` benoetigt weiterhin die Windows-Administratorfreigabe. Die Hauptanwendung bleibt ohne erhoehte Rechte; es gibt keinen Aktivierungsmenuepunkt und keine zusaetzliche Konfiguration. Abgelehnte Freigaben werden nicht in einer Abfrageschleife wiederholt. Voruebergehende Erfassungsfehler werden automatisch erneut behandelt.

- `Uebersicht`: drei Monatskarten fuer Upload, Download und Gesamtverbrauch; dieselben Internetwerte fuer Heute, Woche und Monat in der Tabelle.
- `Tagesverlauf` und `Wochenverlauf`: Internet-Upload gruen und Internet-Download blau, gestapelt; Auswahl Gesamt/Download/Upload und Tooltips mit genauen Bytes. Wochen reichen Montag bis Sonntag und werden auf den aktuellen Kalendermonat begrenzt. Zukuenftige Tage bleiben leer.
- Alle Ansichten und CSV werden aus demselben Monatssnapshot berechnet. CSV enthaelt exakte Bytes. Fehlende Messungen erscheinen als `–`, nachgewiesene Nullmessungen als `0 B`. Gespeicherte Messwerte bleiben bei Ausfaellen sichtbar; der Status benennt die Unterbrechung.
- Physische LAN-/WLAN-Pakete werden anhand Schnittstelle, lokalen Netzen und Routing klassifiziert. Eigene Subnetze, On-Link-Netze, lokale Gateways, Broadcasts, Multicasts und Loopback werden ausgeschlossen. Externe verschluesselte VPN-Huellen werden einmal am physischen Adapter erfasst; virtuelle VPN-Nutzdaten werden nicht hinzugezaehlt.
- Speicherung: `Verbrauch_Klassifiziert.txt`, vorhandenes `Verbrauch_Klassifiziert.archiv.txt` und atomar rotierte `Verbrauch_Klassifiziert.archiv.*.txt`. Alle Archive beim Umzug mitnehmen. Neue Eintraege enthalten nur Internetwerte; alte Intranet- und Netzwerkkarten-Gesamtwerte werden nicht in Internetwerte umgerechnet. `Verbrauch.txt` und historische Daten bleiben erhalten.
- Abrechnung folgt der lokalen Windows-Zeit und dem Pakettag, auch ueber Monats-, Jahres- und Schaltjahresgrenzen. Beim normalen Beenden wird ein letzter Zaehlerstand abgeholt und gespeichert.

**Messgrenzen:** Erfasst werden beobachtete Rahmenbytes einschliesslich Protokoll- und VPN-Aufwand, nicht nur Dateinutzdaten. Hintergrundverkehr und Wiederholungen koennen den Vergleich vergroessern; eine universelle prozentuale Genauigkeit ist nicht nachgewiesen. Geroutete lokale Netze hinter einem Gateway sind ohne erkennbare lokale On-Link-Route oder weitere Topologieinformation nicht universell von externen Netzen unterscheidbar. Besondere Bridge-/Hyper-V-/ICS-Konfigurationen koennen unzuordenbar bleiben. Ein Absturz, Hardkill oder Stromausfall kann das letzte noch nicht uebermittelte/gespeicherte Intervall verlieren; eine voellig unbeschreibbare Ablage kann auch Rettungsdateien verhindern. Es werden keine Paketinhalte, Ziel-IP-Adressen oder Mitschnitte dauerhaft gespeichert. Die optionale Peerdiagnose ist nur fuer gezielte Tests und bleibt im Normalbetrieb aus.

### Taskleistenintegration: Bereich umschalten

Befindet sich TrafficView auf der Taskleiste, wird dort standardmaessig zuerst nur die rechte Seite der Anzeige gezeigt. Wird die Anzeige auf der Taskleiste nach links gezogen und ist dort genug Platz vorhanden, kann wieder die Ansicht `beide Teile` erscheinen. Ein weiteres leichtes Ziehen nach links auf der Taskleiste erlaubt nun wieder den Wechsel zwischen `beide Teile` und `nur rechts`.

### Taskleistenintegration: lokale Fensterreihenfolge

Im Taskleistenmodus haelt TrafficView die Anzeige nun lokal vor der aktuellen Taskleiste, ohne globales TopMost und ohne Fokuswechsel. Normale Fenster wie Windows Explorer oder StartAllBack werden dadurch nicht in einen Vordergrundkonflikt gezogen.

### Simple-Anzeige: Anzeigebilder erzeugen

Die Quellbilder fuer die Simple-Anzeige liegen im Repository unter `DisplayModeAssetSources\Simple`.

Die fertigen Laufzeitbilder fuer die App werden mit folgendem Skript erzeugt:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-DisplayModeAssets.ps1
```

Die erzeugten Dateien liegen danach unter `DisplayModeAssets\Simple` und werden beim Build nach `dist\DisplayModeAssets\Simple` kopiert.

Die Anzeige `Simple blue` nutzt denselben Logikaufbau wie `Simple`, aber eigene blaue Bilddateien unter `DisplayModeAssets\SimpleBlue`.

### Saubere Portable-Ausgabe erstellen

Eine weitergabefaehige Portable-Version ohne lokale Einstellungen, Verbrauchsdaten und Logs wird mit folgendem Skript erstellt:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Create-PortableRelease.ps1
```

Die Ausgabe landet standardmaessig im Ordner `01_Ausgabe` neben dem Repository (Dauerregel). Das Skript baut die Anzeigebilder und `TrafficView.exe` frisch, kopiert nur die freigegebenen Programmdateien und bricht ab, falls private Laufzeitdaten wie `TrafficView.settings.ini`, `Verbrauch.txt` oder Logs in der Portable-Ausgabe gefunden werden. Das ZIP enthaelt zusaetzlich `release-manifest.json` mit Version, Commit, Dateigroessen und SHA-256-Pruefsummen.

### ZIP-Integritaet nach Download pruefen

Jedes Portable-ZIP wird von einer `.sha256`-Datei begleitet. Nach dem Download kann die ZIP-Integritaet wie folgt geprueft werden:

```powershell
Get-FileHash .\TrafficView_Portable_1.4.55.zip -Algorithm SHA256
```

Der ausgegebene Hash muss mit dem Inhalt von `TrafficView_Portable_1.4.55.zip.sha256` uebereinstimmen.

### Alles pruefen

Vor einem Commit oder Release kann der komplette lokale Pruefpfad mit einem Befehl gestartet werden:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\Run-AllTests.ps1
```

Der Lauf baut die App, fuehrt die Smoke-Tests aus und prueft beide Portable-Release-Skripte inklusive ZIP-Inhalt.

### Nutzerdaten sichern

Lokale Einstellungen und Verbrauchsdaten koennen vor einem Test oder Update mit folgendem Skript gesichert werden:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Backup-UserData.ps1
```

Eine Sicherung kann bei Bedarf mit `-Mode Restore -BackupPath <BackupOrdner>` wiederhergestellt werden.

### Release vorbereiten

Versionsnummern werden mit einem Skript konsistent in README und AssemblyInfo aktualisiert:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Bump-Version.ps1 -Version 1.4.55
```

Vor einem Release sollte zusaetzlich die manuelle UI-Checkliste unter `docs\ui-release-checklist.md` abgearbeitet und das Ergebnis in `docs\manual-test-log.md` notiert werden.

## English

TrafficView is a small portable Windows app that shows the current download and upload speed
in a floating window. The window can be placed anywhere on screen or docked to the taskbar.

Features:

- current download and upload speed with ring and segment display
- five display modes: Standard, MiniGraph, MiniSoft, Simple, SimpleBlue
- taskbar integration and free placement on screen
- skin system for the appearance
- data usage: overview, daily and weekly history, CSV export
- separate intranet and internet measurement with automatic classification
- interface in German, English, Russian and Chinese (Simplified)
- portable operation without installation, single active instance
- requires .NET Framework 4.8.1; all data stays next to the EXE

TrafficView allows only one active instance during normal operation. A second launch shows an informational message and keeps the already running instance active.

### Portable -> Portable: keep data-usage history

When unpacking a new portable version and keeping the existing data-usage history, copy these files from the old portable folder into the new portable folder next to `TrafficView.exe`:

- `Verbrauch.txt`
- `Verbrauch.archiv.txt` if present
- all `Verbrauch.archiv.*.txt.gz` files if present
- all `Verbrauch.notgespeichert*.txt` files if present (rescued records that were not imported yet)
- the matching `Verbrauch.notgespeichert*.txt.meta` files if present (transaction data)
- `TrafficView.settings.ini`
- `TrafficView.settings.ini_` if present

This preserves current usage data, archived usage data, compressed monthly archives, open rescue transactions including their metadata, and the saved adapter, calibration, and display settings. The `TrafficView.settings.ini_` file acts as a backup copy of the saved settings.

### Taskbar integration: toggle visible area

When TrafficView is placed on the taskbar, it starts there with only the right side of the display visible by default. If the overlay is dragged left on the taskbar and enough room is available, the full `both sections` view can appear again. Another light drag to the left on the taskbar can now switch the taskbar view back and forth between `both sections` and `right only`.

### Taskbar integration: local window order

In taskbar mode, TrafficView now keeps the display locally in front of the current taskbar without using global TopMost or forcing focus. Normal windows, including Windows Explorer and StartAllBack, are not pulled into foreground conflicts.

### Run all checks

Before a commit or release, the complete local verification path can be started with one command:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\Run-AllTests.ps1
```

This builds the app, runs the smoke tests, and verifies both portable release scripts including ZIP contents.

### Back Up User Data

Local settings and usage data can be backed up before a test or update:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Backup-UserData.ps1
```

Restore a backup with `-Mode Restore -BackupPath <BackupFolder>` when needed.

### Prepare a Release

Version numbers are updated consistently in README files and AssemblyInfo with:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Bump-Version.ps1 -Version 1.4.55
```

Before publishing a release, also walk through `docs\ui-release-checklist.md` and note the result in `docs\manual-test-log.md`.

## Русский

TrafficView — небольшая портативная программа для Windows, которая показывает текущую скорость
загрузки и отдачи в плавающем окне. Окно можно свободно разместить на экране или закрепить
на панели задач.

Возможности:

- текущая скорость загрузки и отдачи с кольцевой и сегментной индикацией
- пять режимов отображения: Standard, MiniGraph, MiniSoft, Simple, SimpleBlue
- закрепление на панели задач и свободное размещение на экране
- скины оформления
- учёт расхода трафика: обзор, история по дням и неделям, экспорт в CSV
- раздельное измерение трафика локальной сети и интернета с автоматической классификацией
- интерфейс на немецком, английском, русском и китайском языке (упрощённый вариант)
- портативная работа без установки, только одна активная копия
- требуется .NET Framework 4.8.1; все данные хранятся рядом с EXE





