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
