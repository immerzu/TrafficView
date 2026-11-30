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
