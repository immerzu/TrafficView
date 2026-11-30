# TrafficClassificationPrototype

Isolierter Machbarkeitsprototyp fuer die Aufteilung des Netzwerkverkehrs in
**Intranet**, **Internet** und **nicht zuordenbar** (TV-NET-001).

Der Prototyp aendert keinen TrafficView-Produktcode. Er ist eigenstaendig
kompilierbar und ausfuehrbar.

## Bauen

```powershell
cd F:\001_Coding_Projekte\TrafficView_Moi\TrafficView\tools\TrafficClassificationPrototype
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

Ergebnis: `bin\TrafficClassificationPrototype.exe` (csc.exe, .NET Framework 4.8,
keine externen Abhaengigkeiten).

## Aufruf

```text
TrafficClassificationPrototype.exe --selftest
TrafficClassificationPrototype.exe --collect --seconds 12 [--csv ergebnis.csv] [--json ergebnis.json]
```

- `--selftest` prueft Klassifizierung, XML-Auswertung und Zaehler ohne ETW.
- `--collect` startet eine ETW-Sitzung ueber `logman`, wartet die angegebene Dauer
  (12 s reichen), stoppt sie, wandelt die ETL mit `tracerpt` nach XML und wertet aus.
- **ETW-Kernelprovider erfordert Administratorrechte.** Ohne Admin endet `--collect`
  mit Exit 2 und einer klaren Meldung; `--selftest` funktioniert immer.

## Aufbau

| Datei | Aufgabe |
|---|---|
| `Program.cs` | Kommandozeile, Selbsttest, Ausgabe |
| `NetworkClassifier.cs` | lokale Subnetze, Klassifizierung, VPN-Erkennung |
| `NativeRouting.cs` | `GetBestRoute2` (keine Adminrechte noetig) |
| `EtwCollector.cs` | `logman`/`tracerpt`, XML-Auswertung, Admin-Check |
| `TrafficCounters.cs` | Summen und Raten je Kategorie, Referenzzaehler |

## Klassifizierungsregeln

1. Loopback (`127.0.0.0/8`, `::1`) wird getrennt gefuehrt und nicht als Intranet oder
   Internet gezaehlt.
2. Ein Ziel im **eigenen Subnetz** (Praefix der aktiven Adapter) ist Intranet.
3. `255.255.255.255` und IPv6-Link-Local gelten als lokal (Intranet).
4. Multicast ist nicht eindeutig zuordenbar. TCP und UDP werden getrennt ausgewertet.
5. Eine **private Adresse ausserhalb der eigenen Subnetze** ist **nicht** Intranet,
   sondern nicht zuordenbar — es sei denn, die Route fuehrt durch das VPN.
6. **VPN-Verkehr, der das Heimnetz verlaesst, ist Internet**, auch bei privaten Zielen
   im Tunnel; die tatsaechlichen Ziele sind verschluesselt. Die VPN-Route wird zusaetzlich
   als Anteil ausgewiesen.
7. Alles ohne Route ist nicht zuordenbar.

## Grenzen

- VPN: Der Tunnel verschluesselt die tatsaechlichen Ziele. Sichtbar ist die
  VPN-Gegenstelle (Internet); die inneren Ziele sind nicht klassifizierbar.
- Proxy: Verkehr zu einem Proxy erscheint als Internet, auch wenn das Ziel lokal waere.
- `logman`/`tracerpt` weisen Ereignisverluste nicht aus; bei hoher Last ist eine
  Unterzaehlung moeglich.
- Es werden TCP 10/11 und 26/27 sowie UDP 42/43 und 58/59 gezaehlt; Retransmits (14/30),
  TCP-Copy (18/34), Connect/Disconnect und Fehler werden verworfen, damit nichts doppelt
  zaehlt.
- Es werden keine IP-Adressen, Partner oder Paketinhalte gespeichert.

## Paketbasierte Messung (TV-NET-006, netsh trace)

Zusaetzlich zum ETW-Pfad gibt es eine paketbasierte Messung mit Windows-Bordmitteln.
Sie braucht Administratorrechte und laeuft nur im Prototyp, nicht im Produkt.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-pcap.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\Run-NetshTraceTest.ps1 -IntranetPeer 192.168.1.31
```

- `Run-NetshTraceTest.ps1` erfasst drei kurze Phasen (Intranet, Internet, parallel) ueber
  `netsh trace start capture=yes capturetype=physical`, konvertiert mit Microsoft
  `etl2pcapng` (muss als `%TEMP%\etl2pcapng.exe` vorliegen) und wertet mit
  `bin\PcapClassifier.exe` aus.
- Physische Adapter kommen aus `Get-NetAdapter -Physical`; die virtuelle VPN-Schnittstelle
  wird nicht erfasst, die VPN-Huelle zaehlt als Internet.
- Ergebnisse: `%TEMP%\TrafficNetshTest\summary.json`; ETL, pcapng und CAB werden geloescht.
- WLAN liefert rohe 802.11-Frames (LINKTYPE 105); `PcapClassifier` entfernt den MAC-Kopf,
  dedupliziert Retries ueber Sender-MAC und Sequenznummer und nutzt `OriginalLength`.
- Details und Messwerte: `docs/audit/TRAFFIC_CLASSIFICATION_FEASIBILITY.md`, Abschnitt 14.

## Echtzeitmessung (TV-NET-007, TraceEvent)

Kontinuierliche Erfassung ueber `Microsoft-Windows-NDIS-PacketCapture` mit
`Microsoft.Diagnostics.Tracing.TraceEvent` 2.0.49. Keine ETL/XML/PCAP-Dateien.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-realtime.ps1
.\bin\RealtimeNdisPrototype.exe --selftest
powershell -NoProfile -ExecutionPolicy Bypass -File .\Run-RealtimeTest.ps1 -IntranetPeer 192.168.1.31
```

- `build-realtime.ps1` laedt TraceEvent 2.0.49 (net45) nach `%TEMP%` und kopiert
  TraceEvent.dll, FastSerialization.dll und OSExtensions.dll nach `bin\`.
- `--selftest` prueft Ethernet/IPv4, Ethernet/IPv6 und 802.11/IPv6.
- `Run-RealtimeTest.ps1` misst drei Phasen (Intranet, Internet, parallel) und prueft
  den Neustart; Ergebnis in `%TEMP%\TrafficRealtimeTest\summary.json`.
- Administratorrechte erforderlich; ohne Admin endet der Prototyp mit Exit 2.
- Nur physische Adapter (IfIndex-Liste aus `Get-NetAdapter -Physical`); VPN-Huelle
  zaehlt als Internet, der Tunnel-Adapter wird nicht erfasst.
- Details und Messwerte: `docs/audit/TRAFFIC_CLASSIFICATION_FEASIBILITY.md`, Abschnitt 15.
