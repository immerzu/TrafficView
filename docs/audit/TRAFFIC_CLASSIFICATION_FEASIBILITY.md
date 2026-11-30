# TrafficView — Machbarkeit der Traffic-Klassifizierung (TV-NET-001)

| Feld | Wert |
|---|---|
| Datum | 2026-11-30 |
| Ausgangscommit | `8e0457a2eb6fb95d2d9480cdd84d05aeaea6bc98` |
| Version | 1.4.43 (unverändert) |
| Prototyp | `tools\TrafficClassificationPrototype\` |
| Ausführbar | `tools\TrafficClassificationPrototype\bin\TrafficClassificationPrototype.exe` |
| Art | isolierter Prototyp, kein Produktcode geändert |

---

## 1. Ergebnis in Kurzform

- **Technisch machbar:** ja. ETW (`Microsoft-Windows-Kernel-Network`) liefert Absender-,
  Zieladresse, Ports und Nutzlastgröße je TCP/UDP-Ereignis. Damit sind Intranet- und
  Internetverkehr getrennt zählbar.
- **Praktische Messung nicht durchgeführt:** Der Agent läuft ohne Administratorrechte
  (`net session` → Fehler 5, Integritätsstufe `S-1-16-8192`). Kernel-ETW ist ohne Admin
  nicht startbar. Der Prototyp erkennt das und endet mit Exit 2.
- **Belegt sind:** Klassifizierungslogik (13 Prüfungen), XML-Auswertung (5 Prüfungen),
  Zähler (3 Prüfungen), Referenzzähler, Fehlerpfad ohne Admin, Ressourcenbedarf des
  Selbsttests (22,7 MB Peak, 113 ms).
- **Bewertung der Machbarkeit: 7 von 10.** Die Mechanik ist klar; die Genauigkeit ist
  ohne Admin-Lauf nicht belegt, und VPN/Proxy setzen harte Grenzen.

## 2. Verwendete Windows-Schnittstellen

| Schnittstelle | Verwendung | Primärquelle |
|---|---|---|
| `Microsoft-Windows-Kernel-Network` (GUID `{7DD42A49-5329-4832-8DFD-43D979153A88}`) | Ereignisquelle für TCP/UDP IPv4/IPv6 | event-tracing-portal; tcpip-sendipv4; udpip-typegroup1 |
| Event-Typ 10/11 | TCP/UDP IPv4 Send/Receive | `TcpIp_SendIPV4`, `UdpIp_TypeGroup1` |
| Event-Typ 26/27 | TCP/UDP IPv6 Send/Receive | `tcpip` (Event type value 26/27) |
| Felder `PID`, `size`, `daddr`, `saddr`, `dport`, `sport` | Nutzlastgröße und Kommunikationspartner | `TcpIp_SendIPV4` (WmiDataId 1–6) |
| `GetBestRoute2` (iphlpapi) | Route und InterfaceIndex zum Ziel | `nf-netioapi-getbestroute2` |
| `GetAdaptersAddresses`/`NetworkInterface` | lokale Subnetze, VPN-Erkennung | .NET-API, intern über `NetworkInterface` |
| `logman`, `tracerpt` | ETW-Sitzung starten/stoppen, ETL nach XML wandeln | Windows-Bordmittel |

**Warum `logman`/`tracerpt` statt eigenem Echtzeit-Consumer:** Ein eigener Consumer
benötigt die vollständigen Interop-Strukturen `EVENT_TRACE_LOGFILE`,
`EVENT_TRACE_PROPERTIES` und `EVENT_RECORD`. Ohne Administratorrechte lässt sich keine
Test-Sitzung starten; ein ungetestetes Struktur-Layout wäre ein hohes Risiko. `logman`
und `tracerpt` liefern dasselbe Ereignismodell und sind nachvollziehbar. Der Preis ist
eine Aufzeichnung statt Live-Streaming; die Raten werden aus den Zeitstempeln berechnet.

**Geprüfte Alternativen ohne Admin:**

| Ansatz | Ergebnis |
|---|---|
| `GetIfEntry2` (bestehende TrafficView-Messung) | nur Summen pro Adapter, keine Partnerbezüge |
| `GetExtendedTcpTable` | Verbindungen und Adressen, aber **keine Bytes** je Verbindung |
| `GetPerTcpConnectionEStats` | TCP-Statistiken je Verbindung, unvollständig/abschaltbar, kein UDP |
| ETW `Microsoft-Windows-Kernel-Network` | vollständig, aber **Admin erforderlich** |

## 3. Prototyp

- **Pfad:** `F:\001_Coding_Projekte\TrafficView_Moi\TrafficView\tools\TrafficClassificationPrototype\`
- **Bau:** `build.ps1` (csc.exe, .NET Framework 4.8, keine externen Abhängigkeiten)
- **Aufruf:** `--selftest`, `--collect --seconds N [--csv pfad]`
- **Module:** `NetworkClassifier` (Subnetze/Klassifizierung/VPN), `NativeRouting`
  (`GetBestRoute2`), `EtwCollector` (logman/tracerpt/XML), `TrafficCounters`
  (Summen/Raten/CSV), `Program` (Ablauf/Ausgabe)
- **Doppelzählung:** Nur die Ereignis-IDs 10/11 (IPv4) und 26/27 (IPv6) werden gezählt.
  Retransmit (14/30), Connect, Disconnect, Accept und Fail werden verworfen.

## 4. Messwerte

### 4.1 Selbsttest (ohne ETW) — 2026-11-30

| Prüfung | Erwartet | Ergebnis | Status |
|---|---|---|---|
| 127.0.0.1 | Loopback | Loopback | OK |
| ::1 | Loopback | Loopback | OK |
| 255.255.255.255 | Intranet | Intranet (Broadcast) | OK |
| 224.0.0.1 | nicht zuordenbar | Unknown (Multicast) | OK |
| 10.99.99.99 (privat, fremdes Netz) | nicht zuordenbar | Unknown | OK |
| 8.8.8.8 | Internet | Internet (Route über Mullvad) | OK |
| 2001:4860:4860::8888 | Internet | Internet (Route über Mullvad) | OK |
| 192.168.1.34 (eigenes /24) | Intranet | Intranet (WLAN) | OK |
| XML: 3 Nutzlast-Events + 1 Retransmit | 3 | 3 (Retransmit verworfen) | OK |
| XML: Richtung Download/Upload | korrekt | korrekt | OK |
| XML: IPv4/IPv6-Adresse | korrekt | korrekt | OK |
| Zähler Download/Upload/Gesamt | 1000/500/1500 | 1000/500/1500 | OK |

Erkannte lokale Netze (Auszug): `192.168.1.33/24` (WLAN), `10.167.74.223/32`
(Mullvad, VPN), `fd6f:16a7:174b:0:…/64` (WLAN), `fe80::…/64` (WLAN/Mullvad).

### 4.2 Vier-Kategorien-Tabelle (praktische Messung)

| Kategorie | Download/s | Upload/s | Download gesamt | Upload gesamt |
|---|---|---|---|---|
| Intranet | nicht erhoben | nicht erhoben | nicht erhoben | nicht erhoben |
| Internet | nicht erhoben | nicht erhoben | nicht erhoben | nicht erhoben |
| Nicht zuordenbar | nicht erhoben | nicht erhoben | nicht erhoben | nicht erhoben |
| Gesamt | nicht erhoben | nicht erhoben | nicht erhoben | nicht erhoben |

**Grund:** Ohne Administratorrechte startet die Kernel-ETW-Sitzung nicht
(`logman`/`StartTrace` verweigern den Zugriff). Die Szenarien aus Arbeitsgruppe D
(NAS-Download/-Upload, Internet, IPv4/IPv6, VPN, hohe Last, Adapterwechsel) konnten
deshalb **nicht** praktisch gemessen werden. Sie sind nicht als bestanden zu werten.

### 4.3 Referenzzähler (lesend, ohne ETW)

| Messung | Wert |
|---|---|
| Empfangen gesamt (alle aktiven Adapter) | 709,8 MB |
| Gesendet gesamt | 2,0 GB |

Die Werte sind kumulativ seit dem letzten Adapter-Reset und nicht mit einer
Einzelmessung vergleichbar; sie dienen als Größenordnung.

### 4.4 Ressourcen

| Größe | Wert | Bedingung |
|---|---|---|
| Laufzeit Selbsttest | 113 ms | inkl. Prozessstart |
| Peak Working Set | 22,7 MB | .NET-Runtime + Prototyp |
| CPU | nicht separat gemessen | Laufzeit zu kurz für aussagekräftige Messung |
| ETW-Dauerlast | nicht messbar | kein Admin |

## 5. Berechtigungen

- `Microsoft-Windows-Kernel-Network` ist ein Kernel-Provider: **Administratorrechte
  erforderlich** (StartTrace/logman).
- `GetBestRoute2`, `NetworkInterface` und die Referenzzähler funktionieren ohne Admin.
- Ohne Admin: Exit 2 mit klarer Meldung, kein ETW-Rest, keine Systemänderung.

## 6. Bekannte Fehlklassifizierungen und Grenzen

| Fall | Verhalten | Bewertung |
|---|---|---|
| VPN aktiv (hier Mullvad) | Ziele erscheinen als Internet über den Tunnel; innere Ziele sind verschlüsselt | technisch nicht auflösbar |
| Proxy | Ziel ist der Proxy (Internet), auch wenn das eigentliche Ziel lokal wäre | Grenze der IP-Klassifizierung |
| Private Adresse außerhalb der eigenen Subnetze | „nicht zuordenbar" (bewusst nicht Intranet) | regelkonform |
| Multicast | „nicht zuordenbar" | bewusst |
| Broadcast | Intranet | lokal, aber gerichtet an alle |
| Loopback | separat, nicht in Intranet/Internet | verlässt den PC nicht |
| Retransmits | verworfen | verhindert Doppelzählung |
| IPv6-Scope-IDs | `%…` in der Anzeige, Klassifizierung über Präfix | korrekt |

## 7. Ereignisverluste

`logman`/`tracerpt` weisen verlorene Ereignisse in der XML-Ausgabe nicht aus. Die
ETW-Sitzungsstatistik (`EventsLost`) ist mit diesem Ansatz nicht abrufbar. Bei hoher
Last ist eine Unterzählung möglich; sie wurde **nicht quantifiziert**, weil ohne Admin
keine Lastmessung möglich war. Ein eigener Echtzeit-Consumer könnte `EventsLost` aus
`EVENT_TRACE_PROPERTIES` lesen — das bleibt offen.

## 8. Abweichung zu den TrafficView-Zählern

| Ursache | Wirkung |
|---|---|
| Messebene | ETW zählt TCP/UDP-Nutzlast; Kartenzähler zählen Frames inkl. IP/TCP/UDP-Header |
| Protokolle | Kartenzähler enthalten ICMP, ARP, DHCP und alle weiteren Protokolle |
| Loopback | Kartenzähler zählen Loopback nicht, ETW schon (separat ausgewiesen) |
| VPN | Kartenzähler sehen die verschlüsselte Hülle, ETW im Tunnel die inneren Pakete |
| Verluste | ETW kann bei Last Ereignisse verlieren (Unterzählung) |

Eine künstliche Angleichung ist bewusst **nicht** eingebaut.

## 9. Integrationskonzept für TrafficView

**Bausteine (Vorschlag):**

- `TrafficScope` (Enum: Loopback, Intranet, Internet, Unknown)
- `ITrafficScopeClassifier` mit `TrafficScope Classify(IPAddress destination, out string detail)`
- `NetworkScopeMap` (lokale Subnetze, VPN-Adapter, `GetBestRoute2`)
- `EtwTrafficCollector` (Admin-Erkennung, Sitzung, Ereignisauswertung)
- `TrafficScopeCounters` (Summen/Raten je Kategorie)

**Einbindung:** `TrafficPopupForm.Monitoring` fragt einmal pro Sekunde die
Kategoriesummen ab, analog zu `TrafficUsageLog`. Die bestehende Gesamtmessung über
`GetIfEntry2` bleibt **führend** und funktioniert unverändert, wenn die Klassifizierung
aus ist oder ausfällt (Fallback: Kategorien werden nicht angezeigt).

**Verbrauchsstatistik:** Das bestehende Format `Timestamp|AdapterId|Download|Upload`
bleibt unverändert. Kategorien kommen in eine **separate** Datei
`Verbrauch.kategorien.txt` mit `Timestamp|Scope|Download|Upload`. Damit bleiben alte
Dateien und Werkzeuge kompatibel; keine Migration nötig.

**Aktivierung:** Neue Einstellung `TrafficClassificationEnabled` (Standard: aus). Nur
sichtbar/aktiv, wenn Adminrechte vorhanden sind; sonst ausgegraut mit Hinweis. Bei
fehlenden Rechten bleibt die Gesamtmessung aktiv, die Kategorien entfallen.

**Datenschutz:** Keine Speicherung von IP-Adressen, Partnern oder Inhalten; nur
Aggregate je Kategorie. Die Klassifizierung arbeitet flüchtig im Speicher.

**Ressourcen:** ETW-Sitzung + periodische Auswertung. Geschätzt 5–15 MB zusätzlicher
Speicher und unter 1 % CPU bei normaler Last (nicht gemessen, da kein Admin-Lauf).

**Aufwand:** 3–5 Entwicklertage für Collector, Klassifizierer, Einbindung, Einstellung,
Diagnose und Tests; plus 1–2 Tage für die Abnahme mit Adminrechten.

**Risiken:** Adminpflicht, VPN/Proxy-Grenzen, Ereignisverluste, zusätzliche
ETW-Sitzung neben anderen Werkzeugen, mögliche Wechselwirkungen mit Virenscannern.

## 10. Bewertung

**Machbarkeit: 7 von 10.**

- +3: ETW liefert alle nötigen Felder; Klassifizierung ist ohne Admin testbar und
  arbeitet mit echten lokalen Netzen und VPN-Routen korrekt.
- +2: Prototyp ist eigenständig, ohne externe Abhängigkeiten, mit klarem Fehlerpfad.
- +2: Integrationskonzept erhält das bestehende Verbrauchsformat und die Gesamtmessung.
- −1: Keine praktische Messung möglich (kein Admin) — die Genauigkeit ist unbelegt.
- −2: VPN/Proxy, Ereignisverluste und die Adminpflicht begrenzen den Nutzen im
  Alltag; ein Live-Consumer wäre für `EventsLost` nötig.

**Empfehlung:** Als **optionales** Zusatzmodul umsetzen, das nur mit Adminrechten
aktiviert wird. Die Gesamtmessung bleibt unverändert und führt. Vor der Integration
einen Abnahmelauf mit Adminrechten und echten Testdaten (NAS, Internet, IPv4/IPv6)
durchführen; erst danach die Kategorien in die Oberfläche aufnehmen.

## 11. Nicht durchgeführte Prüfungen

- Alle praktischen ETW-Messungen (Arbeitsgruppe D): kein Administratorrecht.
- Genauigkeitsvergleich ETW gegen Kartenzähler mit definierten Testmengen.
- Ereignisverluste bei hoher Last.
- VPN-Messung mit echten inneren Zielen (Tunnel verschlüsselt).
- DPI-/GUI-Prüfungen: nicht Teil dieses Auftrags.
- Abnahme auf einem zweiten PC/Netz.

## 12. Geänderte und neue Dateien

| Datei | Art |
|---|---|
| `tools/TrafficClassificationPrototype/Program.cs` | neu |
| `tools/TrafficClassificationPrototype/NetworkClassifier.cs` | neu |
| `tools/TrafficClassificationPrototype/NativeRouting.cs` | neu |
| `tools/TrafficClassificationPrototype/EtwCollector.cs` | neu |
| `tools/TrafficClassificationPrototype/TrafficCounters.cs` | neu |
| `tools/TrafficClassificationPrototype/build.ps1` | neu |
| `tools/TrafficClassificationPrototype/README.md` | neu |
| `docs/audit/TRAFFIC_CLASSIFICATION_FEASIBILITY.md` | neu |

Kein Produktcode, keine Oberfläche, kein Verbrauchsformat, keine Version geändert.
