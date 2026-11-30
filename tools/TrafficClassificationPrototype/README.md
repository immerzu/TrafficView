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
TrafficClassificationPrototype.exe --collect --seconds 30 [--csv ergebnis.csv]
```

- `--selftest` prueft Klassifizierung, XML-Auswertung und Zaehler ohne ETW.
- `--collect` startet eine ETW-Sitzung ueber `logman`, wartet die angegebene Dauer,
  stoppt sie, wandelt die ETL mit `tracerpt` nach XML und wertet die Ereignisse aus.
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
4. Multicast ist nicht eindeutig zuordenbar.
5. Eine **private Adresse ausserhalb der eigenen Subnetze** ist **nicht** Intranet,
   sondern nicht zuordenbar.
6. Eine externe Adresse ist Internet, wenn `GetBestRoute2` eine Route liefert; die
   Route ueber einen VPN-Adapter wird als VPN gekennzeichnet.
7. Alles ohne Route ist nicht zuordenbar.

## Grenzen

- VPN: Der Tunnel verschluesselt die tatsaechlichen Ziele. Sichtbar ist die
  VPN-Gegenstelle (Internet); die inneren Ziele sind nicht klassifizierbar.
- Proxy: Verkehr zu einem Proxy erscheint als Internet, auch wenn das Ziel lokal waere.
- `logman`/`tracerpt` weisen Ereignisverluste nicht aus; bei hoher Last ist eine
  Unterzaehlung moeglich.
- Es werden nur TCP/UDP-Ereignisse (IDs 10/11, 26/27) gezaehlt; Retransmits,
  Connect/Disconnect und Fehlerereignisse werden verworfen, damit nichts doppelt zaehlt.
- Es werden keine IP-Adressen, Partner oder Paketinhalte gespeichert.
