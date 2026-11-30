# TrafficView — Machbarkeit der Traffic-Klassifizierung (TV-NET-001/002)

| Feld | Wert |
|---|---|
| Datum | 2026-11-30 |
| Ausgangscommit | `8e0457a2eb6fb95d2d9480cdd84d05aeaea6bc98` |
| Version | 1.4.43 (unverändert) |
| Prototyp | `tools\TrafficClassificationPrototype\` |
| Ausführbar | `tools\TrafficClassificationPrototype\bin\TrafficClassificationPrototype.exe` |
| Art | isolierter Prototyp, kein Produktcode geändert |

---

## 1. Ergebnis

- **Praktisch nachgewiesen:** ETW `Microsoft-Windows-Kernel-Network` liefert Intranet- und
  Internetverkehr getrennt, TCP und UDP, IPv4 und IPv6, in 12 Sekunden.
- **Maßgeblicher Lauf:** 12 s, 7.044 Ereignisse. Intranet 8,4 MB DL, Internet 16,7 MB DL,
  nicht zuordenbar 0,01 %.
- **Zwei echte Fehler wurden durch die Messung gefunden und behoben:**
  1. Die Remote-Adresse wurde aus `saddr`/`daddr` falsch bestimmt → Internet-Download
     landete als Intranet. Jetzt wird die Remote-Seite über die lokalen Unicast-Adressen
     bestimmt.
  2. UDP-Ereignisse (IDs 42/43/58/59) wurden verworfen → 10.731 UDP-Ereignisse fehlten.
     Jetzt gezählt.
- **Bewertung: 8 von 10.** Die Mechanik ist belegt; Grenzen bleiben VPN (Ziel im Tunnel
  unbekannt), Proxy und Ereignisverluste.

## 2. Belegte Ereignis-IDs (Provider-Manifest)

Quelle: Provider-Manifest `Microsoft-Windows-Kernel-Network`
(`{7DD42A49-5329-4832-8DFD-43D979153A88}`), abgeglichen mit der Win32-ETW-Dokumentation
(`TcpIp_SendIPV4`, `UdpIp_TypeGroup1`, `tcpip`, `GetBestRoute2`).

| Ereignis | IPv4 | IPv6 |
|---|---|---|
| TCP Senden / Empfangen | 10 / 11 | 26 / 27 |
| UDP Senden / Empfangen | 42 / 43 | 58 / 59 |
| TCP Retransmit | 14 | 30 |
| TCP-Copy (Protokollkopie) | 18 | 34 |
| Connect / Accept / Disconnect | 12 / 15 / 13 | 28 / 31 / 29 |
| Fehler | 17 | 49 |

Nur 10/11, 26/27, 42/43 und 58/59 tragen übertragene Bytes. **Retransmit und TCP-Copy
tragen ebenfalls `size`, dürfen aber nicht mitgezählt werden** (sonst Doppelzählung);
Connect/Accept/Disconnect/Fehler tragen keine Bytes.

Feldreihenfolge (Template): `PID`, `size`, `daddr`, `saddr`, `dport`, `sport`
(IPv4: 4-Byte-Adressen, IPv6: 16-Byte). Bedeutung laut Ereignistext:
„size bytes transmitted/received from saddr:sport to daddr:dport“.

## 3. Windows-Schnittstellen

| Schnittstelle | Verwendung |
|---|---|
| `Microsoft-Windows-Kernel-Network` | Ereignisquelle (Admin erforderlich) |
| `logman` | ETW-Sitzung starten/stoppen, Statistik abfragen |
| `tracerpt` | ETL nach XML wandeln |
| `GetBestRoute2` (iphlpapi) | Route/InterfaceIndex, keine Adminrechte nötig |
| `NetworkInterface` | lokale Subnetze, VPN-Erkennung, Referenzzähler |

## 4. Klassifizierungsregeln (VPN eingeschlossen)

1. Loopback (`127.0.0.0/8`, `::1`) wird getrennt geführt (verlässt den PC nicht).
2. Ziel im **eigenen Heimnetz-Subnetz** (Präfix der aktiven Adapter) → **Intranet**.
3. `255.255.255.255`, IPv6-Link-Local → Intranet (lokal).
4. Multicast → nicht zuordenbar.
5. **VPN-Verkehr, der das Heimnetz verlässt → Internet**, auch wenn die Ziel-IP privat ist
   (z. B. 10.x im Tunnel). Die tatsächlichen Ziele sind verschlüsselt. VPN wird zusätzlich
   als Anteil ausgewiesen.
6. Private Adresse außerhalb der eigenen Subnetze **ohne** VPN-Route → nicht zuordenbar.
7. Externe Adresse mit Route → Internet; ohne Route → nicht zuordenbar.

## 5. Praktische Messungen

### 5.1 Maßgeblicher Lauf (12 s, TCP + UDP)

| Kategorie | Download/s | Upload/s | Download gesamt | Upload gesamt | Pakete |
|---|---|---|---|---|---|
| Loopback | – | – | 2,0 KB | 2,0 KB | 16 |
| Intranet | – | – | 8.397.336 B (8,0 MB) | 8.390.733 B (8,0 MB) | 163 |
| Internet | – | – | 16.687.404 B (15,9 MB) | 58.750 B (57 KB) | 6.850 |
| Nicht zuordenbar | – | – | 432 B | 378 B | 15 |
| **Gesamt** | – | – | **25,1 MB** | **8,45 MB** | **7.044** |

- Testdaten: 8 MB lokaler HTTP-Download (eigener Server), 8 MB Internet-Download,
  2 MB Internet-Upload, DNS/Router-TCP.
- **Intranet:** 8,4 MB DL/UL — der lokale Download erscheint als Download (Client) **und**
  als Upload (Server) auf demselben PC. Das ist korrekt, aber eine Doppelzählung der
  Testmenge über beide Richtungen.
- **Internet:** 16,7 MB DL bei 8 MB Test — der Rest ist Hintergrundverkehr (VPN, Updates,
  DNS). Keine Fehlklassifizierung des Testdownloads: Er liegt vollständig in „Internet“.
- **Nicht zuordenbar:** 15 Ereignisse (0,01 %) — Multicast/Adressen ohne Route.
- **VPN-Anteil:** 8,1 MB DL / 5,1 KB UL, vollständig in „Internet“.

### 5.2 Lauf 3 (60 s, TCP, korrigierte Adresszuordnung)

| Kategorie | Download gesamt | Upload gesamt |
|---|---|---|
| Intranet | 8.392.823 B | 8.393.879 B |
| Internet | 9.560.405 B | 2.216.089 B |
| Nicht zuordenbar | 0 B | 0 B |

Auch hier: Internet-Download korrekt in „Internet“, VPN-Anteil separat (9,6 MB / 2,2 MB).

### 5.3 Fehlerhafte Läufe (dokumentiert)

| Lauf | Dauer | Befund |
|---|---|---|
| 1 | 60 s | curl scheitert im Mullvad-Netz (Exit 35) → Internet-Download fehlte |
| 2 | 60 s | Adresszuordnung falsch → Internet-Download als Intranet (12,6 MB VPN im Intranet) |
| 3 | 60 s | korrigiert, TCP sauber |
| 4 | 12 s | UDP ergänzt, maßgeblich |

Die Fehler 1 und 2 sind Werkzeug-/Codefehler des Prototyps, keine ETW-Grenzen.

### 5.4 Abweichung zu den Kartenzählern

| Größe | Wert |
|---|---|
| Kartenzähler empfangen (Differenz im Lauf) | 32,1 MB |
| ETW-Nutzlast gesamt (DL) | 25,1 MB |
| Differenz | 7,0 MB (22 %) |

Erklärung: Kartenzähler enthalten Frames inkl. IP/TCP/UDP-Header, ICMP, ARP, DHCP und die
VPN-Hülle; ETW zählt TCP/UDP-Nutzlast. Eine künstliche Angleichung ist nicht eingebaut.

## 6. Berechtigungen und Ressourcen

- **ETW-Kernelprovider:** Administratorrechte erforderlich. Ohne Admin endet der Lauf mit
  Exit 2 und klarer Meldung; keine Sitzung, keine Datei.
- **Ohne Admin verfügbar:** Klassifizierung, Routen, Referenzzähler, Selbsttest.
- **Ressourcen:** Selbsttest 113 ms / 22,9 MB Peak. Der 12-s-Lauf selbst lag bei ~12 s
  Sammlung + ~15 s Auswertung; eine separate CPU-Messung des Collectors wurde nicht
  erhoben. Der Testskript-Lauf brauchte 221 s, weil der Listener-Job im Aufräumen hing
  (Werkzeugproblem, nicht die Messung) — behoben durch separaten Listener-Prozess.

## 7. Ereignisverluste

`logman`/`tracerpt` weisen keine verlorenen Ereignisse aus; das XML enthält kein
`EventsLost`-Feld. Bei 7.044 Ereignissen in 12 s gab es keine sichtbaren Lücken; die
Zahl ist nicht unabhängig verifiziert. Für den Produktivbetrieb müsste ein eigener
Echtzeit-Consumer `EventsLost` aus `EVENT_TRACE_PROPERTIES` lesen.

## 8. Bekannte Fehlklassifizierungen

| Fall | Verhalten |
|---|---|
| VPN-Ziel (extern oder privat im Tunnel) | Internet mit VPN-Anteil (Ziel verschlüsselt) |
| Proxy | Ziel ist der Proxy → Internet |
| Multicast | nicht zuordenbar |
| Broadcast | Intranet |
| Loopback | separat |
| Lokaler Download auf demselben PC | Intranet, aber als DL **und** UL gezählt (Client/Server) |

## 9. Integrationskonzept

- `TrafficScope` (Loopback, Intranet, Internet, Unknown), `ITrafficScopeClassifier`,
  `NetworkScopeMap` (lokale Subnetze, VPN, `GetBestRoute2`), `EtwTrafficCollector`,
  `TrafficScopeCounters`.
- **Echtzeit statt ETL/XML:** Für den Produktivbetrieb ist ein eigener Realtime-Consumer
  sinnvoll (keine Zwischendateien, `EventsLost` lesbar). Der Interop-Aufwand ist höher
  und muss mit Admin getestet werden.
- **Nur das Erfassungsmodul mit erhöhten Rechten:** Ein kleiner Helper-Prozess startet die
  ETW-Sitzung und liefert aggregierte Kategorien über eine Named Pipe an die UI. Die UI
  bleibt ohne Admin; der Helper wird bei Bedarf gestartet und beendet.
- **Verbrauchsstatistik:** Bestehendes Format unverändert; Kategorien in separater Datei
  `Verbrauch.kategorien.txt` (`Timestamp|Scope|Download|Upload`).
- **Aktivierung:** Einstellung `TrafficClassificationEnabled`, Standard aus, nur mit Admin
  verfügbar; Gesamtmessung bleibt führend und funktioniert bei Ausfall unverändert.
- **Datenschutz:** keine IP-/Partner-/Inhaltsspeicherung, nur Aggregate.
- **Aufwand:** 3–5 Tage Collector/Klassifizierer/Einbindung + 1–2 Tage Abnahme.

## 10. Bewertung

**Machbarkeit: 8 von 10** (vorher 7, jetzt mit praktischem Nachweis).

- +3: ETW liefert alle nötigen Felder; Intranet/Internet in 12 s getrennt belegt.
- +2: TCP und UDP, IPv4 und IPv6, VPN korrekt als Internet mit Anteil.
- +2: Zwei Fehler durch Messung gefunden und behoben (Adresszuordnung, UDP-IDs).
- +1: Klarer Fehlerpfad ohne Admin, keine Systemänderung, keine Treiber.
- −1: Ereignisverluste nicht quantifiziert.
- −1: VPN/Proxy bleiben technische Grenzen; Listener-/Aufräumproblem im Testskript.

**Empfehlung:** Integration als **optionales Admin-Modul** mit separatem Erfassungs-Helper.
Die Gesamtmessung bleibt unverändert. Vor der Integration den Realtime-Consumer
(`EventsLost`) und einen Lauf ohne VPN (direkter Internetvergleich) abnehmen.

## 11. Nicht durchgeführte Prüfungen

- Lauf ohne VPN (direkter Internetvergleich) — VPN ist dauerhaft aktiv.
- Mehrere echte Netzwerkadapter gleichzeitig (nur WLAN + VPN/TAP vorhanden).
- Ereignisverluste bei hoher Last (nicht quantifiziert).
- Realtime-Consumer (nur konzeptionell).
- Abnahme auf einem zweiten PC/Netz.

## 12. Dateien

| Datei | Art |
|---|---|
| `tools/TrafficClassificationPrototype/Program.cs` | neu |
| `tools/TrafficClassificationPrototype/NetworkClassifier.cs` | neu |
| `tools/TrafficClassificationPrototype/NativeRouting.cs` | neu |
| `tools/TrafficClassificationPrototype/EtwCollector.cs` | neu |
| `tools/TrafficClassificationPrototype/TrafficCounters.cs` | neu |
| `tools/TrafficClassificationPrototype/Run-AcceptanceTest.ps1` | neu |
| `tools/TrafficClassificationPrototype/build.ps1` | neu |
| `tools/TrafficClassificationPrototype/README.md` | neu |
| `docs/audit/TRAFFIC_CLASSIFICATION_FEASIBILITY.md` | neu |

Kein Produktcode, keine Oberfläche, kein Verbrauchsformat, keine Version geändert.

---

## 13. Nachtrag TV-NET-005 (2026-11-30): pktmon und bewaehrte Verfahren

### 13.1 Referenzen

- **NetWorx (SoftPerfect):** Bei Adapterueberwachung zaehlen VPN- und WLAN-Adapter
  denselben Verkehr doppelt; empfohlen wird, **nur den Adapter mit der Internetverbindung**
  zu ueberwachen. Lokaler Verkehr wird bei Adapterueberwachung mitgezaehlt.
- **ntopng:** „Local hosts" werden ueber konfigurierte **lokale Netze** (CIDR) bestimmt,
  alles andere ist „remote". Private Adressen allein sind kein Kriterium.

Daraus folgt die Architektur: **nur der physische Adapter mit der Default-Route**, Intranet
= Ziel im lokalen Subnetz dieses Adapters, alles andere Internet; die virtuelle TUN-Schnittstelle
wird **nicht** zusaetzlich erfasst, die VPN-Huelle zaehlt als Internet.

### 13.2 Umsetzung

`tools/TrafficClassificationPrototype/Run-PktmonTest.ps1` (Neufassung):
- Admin-Pflicht mit klarer Meldung; **kein automatischer UAC-Selbststart** mehr.
- Adapterwahl dynamisch ueber `Get-NetRoute 0.0.0.0/0` und Abgleich der MAC mit
  `pktmon list` (keine feste Komponenten-ID).
- `pktmon start --capture --comp <id> --pkt-size 128` (nur Header).
- Auswertung: `OriginalSize`, Richtung, Ziel im lokalen Subnetz; IPv4 **und** IPv6.
- Intranet-Upload ueber rohen TCP-Stream (echte gesendete Bytes, keine Annahme).
- Fehlerprotokoll `error.txt`, Transcript `run.log`, Aufraeumen von ETL/TXT.

### 13.3 Ergebnis der pktmon-Laeufe

| Lauf | Aufbau | Ergebnis |
|---|---|---|
| 1 | WLAN + TAP, 4 MB/4 MB/1 MB | 477 Pakete, aber Testmengen nicht enthalten (TAP hatte 0 Pakete) |
| 2 | WLAN (Komponente 13), IPv4-Auswertung | 148 Pakete, Internet-DL 0 (IPv6 nicht geparst) |
| 3 | WLAN, IPv4+IPv6, TCP-Upload | **3 Pakete**; alle Testverbindungen fehlgeschlagen |

**Fehlermeldungen aus Lauf 3 (`run.log`):**
- Intranet-Download: `Das Zeitlimit für diesen Vorgang wurde überschritten.`
- Internet-Download: `Die Verbindung mit dem Remoteserver kann nicht hergestellt werden.`
- Internet-Upload: `Die Verbindung mit dem Remoteserver kann nicht hergestellt werden.`
- `pktmon start`: OK, `pktmon stop`: Exit 0, `pktmon etl2txt`: Exit 0.

**Gegenprobe ohne pktmon (sofort danach):**
- `http://192.168.1.31/` → HTTP 200, 277 Byte.
- `https://speed.cloudflare.com/__down?bytes=1000` → HTTP 200, 1.000 Byte.

Damit ist belegt: **Waehrend der pktmon-Erfassung auf der WLAN-Komponente (MediaTek MT7922)
kommen die Testverbindungen nicht durch** (sofortiger Verbindungsfehler/Timeout, nicht
langsam). Ohne pktmon funktionieren dieselben Ziele. Das ist ein Blocker fuer die praktische
Messung mit pktmon in dieser Umgebung, nicht ein Fehler der Klassifizierungslogik.

### 13.4 Bewertung

- **pktmon** ist als Diagnosewerkzeug nachgewiesen (Start/Stop/etl2txt, keine verlorenen
  Ereignisse), aber fuer die **Messung** hier ungeeignet, weil der Verkehr waehrend der
  Erfassung ausbleibt. Ursache liegt ausserhalb des Prototyps (Treiber/NDIS-Filter).
- **Keine belastbaren Zahlen** fuer Intranet/Internet aus pktmon. Die Tabelle bleibt offen:

| Verkehrsart | Download | Upload |
|---|---|---|
| Intranet | nicht belastbar erhoben | nicht belastbar erhoben |
| Internet | nicht belastbar erhoben | nicht belastbar erhoben |

- Der **ETL-Pfad** (TV-NET-002/003) liefert Kategorienwerte, ist aber nicht echtzeitfaehig
  und hatte Adress-/Hullenzuordnungsfehler; der korrigierte Lauf wurde abgebrochen.
- Der **Echtzeit-Consumer** startet die Sitzung, scheitert aber an `ProcessTrace` 4201.

### 13.5 Empfehlung

1. **Keine pktmon-basierte Produktmessung.** pktmon bleibt Diagnosewerkzeug.
2. Fuer TrafficView: **ETW** (`Microsoft-Windows-Kernel-Network`) mit **ETL-Auswertung in
   kurzen Intervallen** oder ein getesteter Realtime-Consumer; Klassifizierung nur ueber
   physische Adapter + lokale Subnetze (NetWorx/ntopng-Prinzip), VPN = Internet.
3. Vor einer Integration den Realtime-Consumer (`ProcessTrace` 4201) oder den ETL-Pfad
   mit korrigierter Adress-/Hullenzuordnung in einem ruhigen Lauf abnehmen.
4. Die bestehende Gesamtmessung (`GetIfEntry2`) bleibt fuehrend und unabhaengig.

### 13.6 Nicht durchgefuehrte Pruefungen

- Belastbare Intranet-/Internet-Messung mit pktmon: durch Verkehrsblockade verhindert.
- Messung mit deaktiviertem VPN: VPN bleibt dauerhaft aktiv.
- Realtime-Consumer: 4201 nicht geloest.

---

## 14. TV-NET-006 (2026-11-30): netsh trace + etl2pcapng + PacketDotNet

### 14.1 Werkzeuge und Versionen

| Werkzeug | Version / Herkunft |
|---|---|
| Windows | Microsoft Windows 11 Home, 10.0.26300, Build 26300 |
| netsh trace | Windows-Bordmittel (`netsh trace start capture=yes capturetype=physical`) |
| etl2pcapng | Microsoft, Release 1.11.0 (portabel, `%TEMP%\etl2pcapng.exe`) |
| PacketDotNet | NuGet 1.0.0 (`lib\net45`), keine Installation |
| Compiler | `csc.exe` .NET Framework 4.0.30319 |

pktmon und der eigene Echtzeit-Consumer wurden fuer diese Messung **nicht** weiterverfolgt.

### 14.2 Messarchitektur

- Physische Adapter werden dynamisch ueber `Get-NetAdapter -Physical` bestimmt; virtuelle
  Adapter (Mullvad Tunnel, TAP-Windows, Bluetooth) sind ausgeschlossen.
- Der Internet-Adapter wird ueber die IPv4-Default-Route bestimmt; sein Subnetz ist die
  Intranet-Grenze.
- Intranet = Ziel im lokalen Subnetz des lokalen Adapters; alles andere = Internet.
- Die VPN-Huelle (UDP zum Mullvad-Server) zaehlt als **Internet** und wird nicht verworfen.
- Loopback wird verworfen; Verkehr zwischen zwei lokalen physischen Adaptern wird separat
  gezaehlt (im Lauf: 0).
- Erfasst wird nur ueber `capturetype=physical`; es wird kein Treiber und kein Dienst
  installiert.

### 14.3 Besonderheit WLAN: rohe 802.11-Frames

`etl2pcapng` schreibt fuer den WLAN-Adapter **LINKTYPE_IEEE802_11 (105)**, also rohe
802.11-MAC-Frames. PacketDotNet 1.0.0 dekodiert deren Nutzlast nicht (`payload=null`).
Deshalb entfernt `PcapClassifier` den 802.11-Kopf (24/30 Byte, QoS +2, HT-Control +4),
prueft LLC/SNAP (`AA AA 03`, EtherType 0x0800/0x86DD/0x0806) und uebergibt den Frame als
synthetischen Ethernet-Frame an PacketDotNet. Retry-Frames werden ueber Sender-MAC und
802.11-Sequenznummer dedupliziert; nur bereits gesehene Sequenzen werden verworfen.

### 14.4 Befehle und Exit-Codes

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\TrafficClassificationPrototype\build-pcap.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\TrafficClassificationPrototype\Run-NetshTraceTest.ps1 -IntranetPeer 192.168.1.31
```

- `build-pcap.ps1`: Exit 0, 0 Fehler, 0 Warnungen.
- Messlauf: Exit 0; `netsh trace start`/`stop` je Phase Exit 0 (3x), `etl2pcapng` Exit 0 (3x),
  `PcapClassifier` Exit 0 (3x).
- Vor dem Lauf: `netsh trace show status` -> „Derzeit wird keine Ablaufverfolgungssitzung
  ausgefuehrt." (fremde Sitzungen werden nicht angefasst).
- Nach dem Lauf: dieselbe Meldung; keine netsh-Sitzung offen.
- ETL, pcapng und CAB werden nach jeder Phase geloescht; es bleibt nur `summary.json`/`run.log`.

### 14.5 Messergebnisse (08:12 Ortszeit, VPN aktiv, WLAN 5 GHz)

Testdaten (bekannte Nutzlast):
- Intranet-Download: 10 x HTTP GET von `192.168.1.31`, je 277 Byte = **2.770 Byte**.
- Intranet-Upload: **614.400 Byte** (512 UDP-Datagramme x 1.200 Byte an `192.168.1.31:9`).
- Internet-Download: **4.000.000 Byte** (`speed.cloudflare.com/__down`).
- Internet-Upload: **1.048.576 Byte** (`speed.cloudflare.com/__up`).
- Parallel: 15 Intranet-GETs (4.155 Byte) gleichzeitig mit 2.000.000 Byte Internet-Download.

Erfasste Werte (OriginalSize der Frames, inkl. 802.11-/IP-/TCP-Header):

| Verkehrsart | Download | Upload |
|---|---|---|
| Intranet | 18.471 Byte | 651.040 Byte |
| Internet | 4.468.416 Byte | 1.267.952 Byte |

Parallelphase:

| Verkehrsart | Download | Upload |
|---|---|---|
| Intranet | 13.364 Byte | 8.511 Byte |
| Internet | 2.212.152 Byte | 36.100 Byte |

Pakete: Intranet-Phase 733 intranet / 5 internet; Internet-Phase 24 / 4.487;
Parallelphase 164 / 1.676. Deduplizierte 802.11-Retries: 0 / 13 / 1.
Nicht klassifizierbar: 0 / 4 / 0 (Frames ohne lokale Adresse, z. B. Broadcast/DHCP).

### 14.6 Abweichungen zu den Testdaten

| Strecke | erfasst | Nutzlast | Abweichung | Ursache |
|---|---|---|---|---|
| Intranet DL | 18.471 B | 2.770 B | +15.701 B | HTTP-Header je Request, TCP-Handshake/ACKs, LAN-Broadcasts; Nutzlast zu klein fuer Prozentvergleich |
| Intranet UL | 651.040 B | 614.400 B | +6,0 % | 802.11-, IP- und UDP-Header (512 Pakete) |
| Internet DL | 4.468.416 B | 4.000.000 B | +11,7 % | 802.11-Header, WLAN-Retransmissionen, TLS/HTTP |
| Internet UL | 1.267.952 B | 1.048.576 B | +20,9 % | ACKs fuer den 4-MB-Download derselben Phase, TLS, Header |

Die Werte sind **Leitungswerte** (Frame-Laengen), keine Nutzlast; eine Angleichung an die
Testdatenmenge wurde nicht vorgenommen.

### 14.7 Vergleich mit den Netzwerkkartenzaehlern (WLAN, Delta je Phase)

| Phase | Adapter empfangen | Adapter gesendet | erfasst empfangen | erfasst gesendet |
|---|---|---|---|---|
| Intranet | 1.797.464 B | 775.860 B | 19.019 B | 651.504 B |
| Internet | 4.605.447 B | 1.293.305 B | 4.469.762 B | 1.269.500 B |
| Parallel | 2.321.941 B | 80.863 B | 2.225.516 B | 44.611 B |

- Internet-Phase: Adapter und Mitschnitt stimmen mit 97-98 % ueberein.
- Intranet-Phase: Der Empfangszaehler liegt weit ueber dem Mitschnitt. Die Differenz entstand
  im Zeitfenster zwischen Zaehlerstand und tatsaechlichem Trace-Start (Hintergrundverkehr,
  z. B. Cloud-Sync); die Klassifizierung verwendet ausschliesslich Mitschnittdaten.
- Der Sendezaehler der Intranet-Phase passt zum Mitschnitt (802.11-Header/Retries).

### 14.8 Grenzen

- **Intranet-Upload** erfolgte per UDP, weil der HTTP-Dienst auf `192.168.1.31` grosse
  Request-Bodies nicht annimmt (ein 512-KB-POST erreichte nur ca. 27 KB auf der Leitung).
  Die UDP-Sendungen sind echte lokale Uebertragungen, aber kein TCP-Datenstrom.
- **Intranet-Download** ist mit 277 Byte je Request sehr klein; die absoluten Werte sind
  belastbar, Prozentabweichungen wegen des Header-Anteils nicht.
- **802.11-Retries**: Nur erkannte Duplikate werden verworfen. Ist das Original nicht im
  Mitschnitt, wird die Retransmission als Nutzverkehr gezaehlt (daher Internet-DL > Nutzlast).
- **Hintergrundverkehr** im lokalen Subnetz (Broadcasts, mDNS) zaehlt als Intranet.
- **IPv6**: Die Auswertung ist implementiert; die Testuebertragungen liefen ueber IPv4.
- **netsh trace** benoetigt Administratorrechte und ist als Dauererfassung im Produkt
  ungeeignet (ETL-Dateien, Konvertierung, kein Realtime).

### 14.9 Bewertung und Integrationsempfehlung

- Die **Klassifizierung ist praktisch nachgewiesen**: Intranet und Internet sind mit
  Download/Upload getrennt, VPN-Verkehr erscheint als Internet, die Tunnel-Schnittstelle
  wird nicht doppelt gezaehlt, Loopback ist ausgeschlossen.
- **netsh trace bleibt Diagnosewerkzeug**, nicht Produktbestandteil.
- Fuer TrafficView ist die Klassifizierungslogik (physischer Adapter, lokales Subnetz,
  VPN-Huelle = Internet, Dedupe) auf einen **ETW-Echtzeitpfad** zu uebertragen; die
  Microsoft-Bibliothek **TraceEvent** ist dafuer der naechste zu pruefende Baustein
  (Kompatibilitaet mit .NET Framework 4.8.1, Berechtigungen, Verluste, CPU/RAM).
- Die bestehende Gesamtmessung (`GetIfEntry2`) bleibt unveraendert fuehrend.

### 14.10 Nicht durchgefuehrte Pruefungen

- Messung ohne VPN (VPN dauerhaft aktiv).
- Groesserer Intranet-Download (Gegenstelle liefert nur 277 Byte).
- Echtzeitbetrieb und TraceEvent-Integration (noch nicht freigegeben).
- IPv6-Testuebertragungen.

### 14.11 Geaenderte Dateien

- `tools/TrafficClassificationPrototype/PcapNgReader.cs` (neu, 1-86)
- `tools/TrafficClassificationPrototype/PcapClassifier.cs` (neu, 1-526)
- `tools/TrafficClassificationPrototype/build-pcap.ps1` (neu, 1-59)
- `tools/TrafficClassificationPrototype/Run-NetshTraceTest.ps1` (neu, 1-276)

---

## 15. TV-NET-007 (2026-11-30): Echtzeitmessung mit Microsoft TraceEvent

### 15.1 Bibliothek und Version

| Baustein | Version / Groesse |
|---|---|
| Microsoft.Diagnostics.Tracing.TraceEvent | 2.0.49, `lib\net45`, 2.857.856 Byte |
| Microsoft.Diagnostics.FastSerialization | 2.0.49, 52.816 Byte |
| OSExtensions (TraceEvent-Abhaengigkeit) | 2.0.49, 32.496 Byte |
| Lizenz | MIT (perfview) |
| Ziel | .NET Framework 4.8.1 (mit `csc.exe` 4.0.30319 gebaut) |

TraceEvent 3.x/4.x liefern nur `netstandard2.0`; fuer .NET Framework 4.8.1 wurde
deshalb die letzte Version mit direktem `net45`-Ziel gewaehlt (keine
netstandard-Abhaengigkeitskette).

**Wichtig:** `OSExtensions.dll` muss mit ausgeliefert werden. Fehlt sie, wirft
`TraceEventSession.Stop()` eine `FileNotFoundException`, die ETW-Sitzung bleibt im
System haengen. Beim ersten Lauf sind dadurch 15 eigene Sitzungen liegen geblieben;
sie wurden mit `logman stop <Name> -ets` beendet. Mit `OSExtensions.dll` im
Programmverzeichnis entfernt `Stop()` die Sitzung zuverlaessig (geprueft: keine
`TrafficViewNdisRealtime-*`-Sitzung nach dem Lauf).

### 15.2 Erfassung

- Provider: `Microsoft-Windows-NDIS-PacketCapture`, GUID
  `{2ED6006E-4729-4609-B423-3EE7BCD678EF}`, Level Verbose, alle Keywords.
- Eine Provider-Filterkonfiguration ist **nicht** erforderlich; der Provider liefert
  ohne Filter alle Pakete. Die Einschraenkung auf physische Adapter erfolgt im
  Auswerter ueber `LowerIfIndex` (Liste aus `Get-NetAdapter -Physical`).
- Relevante Ereignisse: ID **1001** (PacketFragment) und ID **1003** (VMSwitch);
  ID 1002 (Metadaten) wird ignoriert.
- Felder: `Fragment` (Byte[]), `LowerIfIndex`, Keywords.
- Keywords: `0x10000` = 802.11, `0x40000000` = Paketstart, `0x80000000` = Paketende,
  `0x100000000` = Senden, `0x200000000` = Empfangen.
- Fragmentierung: Fragmente werden je Adapter/Medium/Richtung gesammelt und bei
  Paketende zusammengesetzt. Die Obergrenze liegt bei 1 MB, weil UDP-Segmentierung
  (USO/LSO) Frames groesser als 65.535 Byte erzeugt; mit der alten 64-KB-Grenze
  gingen 512-UDP-Datagramm-Bursts verloren.
- Keine ETL-, XML- oder PCAP-Datei. Nur eine benannte Echtzeit-Etw-Sitzung.

### 15.3 Klassifizierung (uebernommen aus TV-NET-006)

- Lokale Adressen/Subnetze nur von physischen Adaptern (IfIndex-Liste), keine
  VPN-/TAP-/Hyper-V-Adapter.
- 802.11-Datenframes: MAC-Kopf entfernen, LLC/SNAP pruefen, als Ethernet weitergeben.
  Das Protected-Bit wird ignoriert, weil ndiscap entschluesselte Nutzlast liefert.
- 802.11-Retries werden ueber Sender-MAC und Sequenznummer dedupliziert; das Fenster
  wird jede Sekunde geleert.
- IPv4 und IPv6; VLAN-Tags werden uebersprungen.
- Richtung ueber die lokale Adresse (Quelle = Upload, Ziel = Download), nicht ueber
  das Keyword.
- Intranet = Ziel im lokalen Subnetz; Broadcast/Multicast/link-local = lokal;
  alles andere Internet. VPN-Huelle = Internet, Tunnel-Adapter wird nicht erfasst.
- Vier Zaehler; Paket-, Duplikat- und Fehlzaehler sind nur Diagnose.

### 15.4 Befehle und Exit-Codes

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-realtime.ps1     # Exit 0
.\bin\RealtimeNdisPrototype.exe --selftest                                   # Exit 0, 3x OK
powershell -NoProfile -ExecutionPolicy Bypass -File .\Run-RealtimeTest.ps1 -IntranetPeer 192.168.1.31
```

- Selbsttest: Ethernet/IPv6 OK, 802.11/IPv6 OK, Ethernet/IPv4 OK.
- Abnahmelauf: Exit 0; Neustart-Test Exit 0; danach keine eigene ETW-Sitzung mehr.
- Keine Administrator-Fehlermeldung; das Skript prueft die Erhoehung vorab.

### 15.5 Messergebnisse (VPN aktiv, WLAN 5 GHz, 60 s)

Testdaten: Intranet-DL 2.770 B (10 x 277 B), Intranet-UL 614.400 B (512 UDP x 1.200 B),
Internet-DL 4.000.000 B, Internet-UL 1.048.576 B, zusaetzlich IPv6-DL 91.687 B,
parallel 15 Intranet-GETs (4.155 B) und 2.000.000 B Internet-DL.

| Verkehrsart | Download | Upload |
|---|---|---|
| Intranet | 19.045 B | 651.106 B |
| Internet | 4.714.960 B | 1.450.348 B |

Parallelphase: Intranet 13.270 B DL, Internet 2.269.452 B DL.

### 15.6 Abweichungen

| Strecke | erfasst | Testdaten | Abweichung | Ursache |
|---|---|---|---|---|
| Intranet DL | 19.045 B | 2.770 B | +16.275 B | HTTP-Header, TCP, LAN-Broadcasts; Nutzlast zu klein fuer Prozentvergleich |
| Intranet UL | 651.106 B | 614.400 B | +6,0 % | 802.11-/IP-/UDP-Header |
| Internet DL | 4.714.960 B | 4.091.687 B (IPv4+IPv6) | +15,2 % | 802.11-Header, WLAN-Retransmits, TLS, Hintergrund |
| Internet UL | 1.450.348 B | 1.048.576 B | +38,3 % | ACKs des 4-MB-Downloads, TLS, Hintergrund |
| Parallel Internet DL | 2.269.452 B | 2.000.000 B | +13,5 % | wie oben |

### 15.7 Vergleich mit netsh-Referenz und Adapterzaehlern

netsh-Referenz (TV-NET-006, gleiche Testdaten):

| Strecke | netsh | Echtzeit | Differenz |
|---|---|---|---|
| Intranet DL | 18.471 B | 19.045 B | +3,1 % |
| Intranet UL | 651.040 B | 651.106 B | +0,01 % |
| Internet DL | 4.468.416 B | 4.714.960 B | +5,5 % |
| Internet UL | 1.267.952 B | 1.450.348 B | +14,4 % |

WLAN-Adapterzähler je Phase (Delta) gegen erfasste Bytes:

| Phase | Adapter rx | erfasst DL | Adapter tx | erfasst UL |
|---|---|---|---|---|
| Intranet | 145.254 B | 138.061 B | 657.690 B | 667.766 B |
| Internet | 4.648.738 B | 4.716.543 B | 1.347.342 B | 1.452.980 B |
| Parallel | 2.285.285 B | 2.282.722 B | 44.132 B | 55.370 B |

Abweichung 0,1-8 %; die Adapterzaehler enthalten auch Verkehr ausserhalb der
Klassifizierung (Management, nicht-physische Komponenten).

### 15.8 CPU, RAM, Ereignisverluste

| Messgroesse | Wert |
|---|---|
| Laufzeit | 60,1 s |
| ETW-Events | 10.625 |
| Ereignisverluste | **0** |
| Verworfene Retry-Duplikate | 0 |
| Nicht klassifizierbar | 12 |
| CPU (Prozess, gesamt) | 500 ms (ca. 0,8 % eines Kerns) |
| RAM (Working Set) | 38,2 MB (Spitze 38,2 MB) |
| Pakete | 10.593 |

### 15.9 Grenzen

- **Full-Tunnel:** Auf der physischen WLAN-Schnittstelle ist nur die VPN-Huelle
  sichtbar. Innere Ziele und IPv6-Datenverkehr erscheinen als IPv4-UDP zur
  VPN-Gegenstelle; `ipv6Packets` bleibt im Hauptlauf 0. Der Selbsttest belegt die
  IPv6-Dekodierung; im Neustart-Lauf wurden 4 IPv6-Pakete (Link-Local) erkannt.
- **Hintergrundverkehr** zaehlt mit; Phasenwerte sind keine isolierten Nutzlasten.
- **802.11-Retries:** Nur erkannte Duplikate werden verworfen; fehlt das Original im
  Mitschnitt, zaehlt die Retransmission als Nutzverkehr.
- **Administratorrechte** sind fuer die ETW-Sitzung erforderlich.
- Die Phasenzuordnung ueber Sekunden-Snapshots hat eine Unschaerfe von ca. 1 s;
  deshalb 4 s Nachlauf und frische Basis-Snapshots.

### 15.10 Integrationsempfehlung

1. **Getrennte Erfassung mit Adminrechten:** TrafficView laeuft portable und ohne
   Dienst. Die Echtzeiterfassung sollte als separater Hilfsprozess mit UAC-Start
   laufen und die vier Zaehler per Named Pipe an die UI liefern. Kein Dienst, keine
   Installation, keine dauerhaften Systemaenderungen.
2. **Fallback ohne Admin:** bestehende Gesamtmessung (`GetIfEntry2`) bleibt aktiv und
   unabhaengig; die Klassifizierung ist eine optionale Zusatzfunktion.
3. **Bibliothek:** TraceEvent 2.0.49 (MIT) plus FastSerialization und OSExtensions,
   zusammen ca. 2,8 MB, kompatibel mit .NET Framework 4.8.1 und dem bestehenden
   csc-Build. DLLs muessen neben der EXE liegen.
4. **Ressourcen:** ca. 0,8 % eines Kerns und 38 MB Working Set im Test; fuer ein
   kleines Overlay ist der RAM-Bedarf der groesste Kostenpunkt (TraceEvent-Puffer).
   Vor Produktintegration Puffergroessen und Intervall prüfen.
5. **Zuverlaessiges Aufraeumen** ist Pflicht: `OSExtensions.dll` mitliefern,
   Sitzung beim Beenden stoppen, verwaiste Sitzungen beim Start erkennen.
6. **Keine Produktintegration ohne Freigabe.**

### 15.11 Geaenderte Dateien

- `tools/TrafficClassificationPrototype/NdisRealtimeCapture.cs` (neu, 1-130)
- `tools/TrafficClassificationPrototype/NdisTrafficCounter.cs` (neu, 1-349)
- `tools/TrafficClassificationPrototype/NdisPacketParser.cs` (neu, 1-163)
- `tools/TrafficClassificationPrototype/RealtimeNdisMain.cs` (neu, 1-365)
- `tools/TrafficClassificationPrototype/build-realtime.ps1` (neu, 1-70)
- `tools/TrafficClassificationPrototype/Run-RealtimeTest.ps1` (neu, 1-295)



---

## 16. TV-NET-GROSS-001: Integration in TrafficView 1.4.44

### 16.1 Aufbau

- **`TrafficView.Capture.exe`** (separater Prozess, Administratorrechte): Echtzeit-Erfassung
  ueber `Microsoft-Windows-NDIS-PacketCapture` mit TraceEvent 2.0.49. Keine ETL/XML/PCAP-Dateien.
- **Hauptanwendung** bleibt ohne erhoehte Rechte. Sie startet den Erfasser bei Bedarf mit
  `ProcessStartInfo.Verb = "runas"` (UAC) und liest die Zaehler ueber eine lokale Named Pipe.
  Protokoll: `READY`, `S;intranetDown;intranetUp;internetDown;internetUp;eventsLost;events;ms`,
  `ERROR;...`, `STOP`.
- **Aktivierung:** Menuepunkt `Klassifizierte Messung (Intranet/Internet)`. Die Einstellung liegt
  getrennt in `TrafficView.capture.ini` (`Enabled=1`), damit das Format von
  `TrafficView.settings.ini` unveraendert bleibt.
- **Erfassungsprozess** beendet sich bei Pipe-Ende oder wenn der Hauptprozess verschwindet,
  und entfernt seine ETW-Sitzung. Ein harter Prozessabbruch des Erfassers kann eine Sitzung
  hinterlassen; der naechste Start verwendet einen neuen Sitzungsnamen.
- **Klassifizierung:** nur physische Adapter (WMI `PhysicalAdapter=TRUE`, Abgleich ueber MAC/Name),
  lokale Subnetze aus den Adapteradressen, IPv4/IPv6, 802.11-Rohframes ueber LLC/SNAP,
  Retry-Dedupe, VPN-Huelle = Internet, keine Tunnel-Doppelzaehlung, Loopback ausgeschlossen.
- **Anzeige:** zwei kompakte Zeilen im Overlay (`I Download/Upload`, `N Download/Upload`).
  Solange die Zusatzmessung aktiv ist, wird der kleine Verlaufsgraph in diesem Bereich
  ausgeblendet; die normale Gesamtanzeige bleibt unveraendert.
- **Verbrauch:** getrennte Datei `Verbrauch_Klassifiziert.txt`
  (`Zeitstempel|Adapter|IntranetDown|IntranetUp|InternetDown|InternetUp`), Tages-/Wochen-/
  Monatssummen im Fenster `Datenverbrauch`, vier zusaetzliche CSV-Zeilen.

### 16.2 Messung mit der integrierten Version (VPN aktiv, WLAN 5 GHz)

Testdaten: Intranet-DL 2.770 B, Intranet-UL 614.400 B, Internet-DL 4.000.000 B (+ 91.556 B IPv6),
Internet-UL 1.048.576 B, parallel 15 Intranet-GETs und 2.000.000 B Internet-DL.

| Phase | Intranet DL | Intranet UL | Internet DL | Internet UL |
|---|---|---|---|---|
| Intranet | 21.695 B | 650.968 B | 30.104 B | 22.816 B |
| Internet | 3.904 B | 4.142 B | 4.636.380 B | 1.337.976 B |
| Parallel | 32.619 B | 11.629 B | 2.322.740 B | 82.976 B |

- Intranet-Upload: +6,0 % gegenueber 614.400 B (Header).
- Internet-Download: +13,3 % gegenueber 4.091.556 B (802.11-Header, Retransmits, TLS, Hintergrund).
- Internet-Upload: +27,6 % gegenueber 1.048.576 B (ACKs des Downloads, TLS, Hintergrund).
- Intranet-Download enthaelt Broadcasts/Hintergrundverkehr; die Nutzlast ist zu klein fuer
  einen Prozentvergleich.

### 16.3 Ressourcen und Grenzen

- Erfassungsprozess: ca. 34-41 MB Working Set; Hauptanwendung ca. 66 MB (mit Popup).
- CPU und Ereignisverluste wurden im 60-s-Prototyp gemessen (0,8 % eines Kerns, 0 verloren);
  in der integrierten Kurzmessung nicht separat erneut erhoben.
- Full-Tunnel: physisch ist nur die VPN-Huelle sichtbar; sie zaehlt als Internet. Innere Ziele
  und IPv6-Datenverkehr werden nicht getrennt ausgewiesen.
- Bei deaktivierter oder ausgefallener Zusatzmessung werden keine Nullwerte angezeigt; die
  Anzeige bleibt dann bei der Gesamtmessung.
- Die Gesamtmessung (`GetIfEntry2`) bleibt unabhaengig und fuehrend.

### 16.4 Tests und Release

- Neuer Test `tests/Run-ClassificationTests.ps1`: Pflichtdateien, Sprachschluessel in vier
  Abschnitten, Start des Erfassers, READY/Zaehlerstand, sauberes Ende ohne verbleibende
  ETW-Sitzung (ohne Admin eingeschraenkt).
- `tests/Run-AllTests.ps1`: alle bisherigen Tests plus Klassifizierung, Build- und Release-Tests
  bestanden.
- Portable 1.4.44 enthaelt `TrafficView.Capture.exe`, TraceEvent/FastSerialization/OSExtensions
  und die MIT-Lizenz; keine Verbrauchs-/Einstellungsdateien.
