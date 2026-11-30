# Sequenzdiagramm – TLS-Chat (Socketserver)

```mermaid
sequenceDiagram
    autonumber
    actor Admin as Benutzer (Server)
    participant S as Server
    participant HA as Client-Thread Alice
    participant HB as Client-Thread Bob
    participant A as Client Alice
    participant B as Client Bob

    Note over Admin,S: Phase 1 – Serverstart
    Admin->>S: Server starten
    S->>S: Zertifikat laden
    S->>S: TcpListener auf Port 5000 starten
    S-->>Admin: TLS-Server gestartet

    Note over S,B: Phase 2 – Clients verbinden sich
    A->>S: TCP-Verbindung herstellen
    S->>HA: Client-Thread starten
    A->>HA: TLS-Handshake
    HA-->>A: Verbindung verschlüsselt

    B->>S: TCP-Verbindung herstellen
    S->>HB: Client-Thread starten
    B->>HB: TLS-Handshake
    HB-->>B: Verbindung verschlüsselt

    Note over A,B: Phase 3 – Nachrichten austauschen
    A->>HA: Nachricht senden
    HA->>S: Nachricht weitergeben
    S->>B: Nachricht an Bob weiterleiten

    B->>HB: Antwort senden
    HB->>S: Nachricht weitergeben
    S->>A: Antwort an Alice weiterleiten

    Note over Admin,B: Phase 4 – Server sendet Nachricht
    Admin->>S: Nachricht eingeben
    S->>A: Nachricht an Alice senden
    S->>B: Nachricht an Bob senden

    Note over A,HB: Phase 5 – Verbindung beenden
    A->>HA: /quit
    HA->>S: Verbindung beenden
    S->>S: Alice aus Client-Liste entfernen
    HA-->>A: Verbindung geschlossen
```

## Kurz erklärt

| Nr. | Phase | Was passiert? |
|---|---|---|
| 1 | Serverstart | Der Server lädt das TLS-Zertifikat und startet den Listener auf Port 5000. |
| 2 | Verbindungsaufbau | Alice und Bob verbinden sich mit dem Server. Für jeden Client wird ein eigener Thread gestartet und eine verschlüsselte TLS-Verbindung aufgebaut. |
| 3 | Nachrichtenaustausch | Der Server empfängt Nachrichten und leitet sie an die jeweils anderen verbundenen Clients weiter. |
| 4 | Servernachricht | Der Benutzer kann direkt am Server eine Nachricht eingeben, die an alle Clients gesendet wird. |
| 5 | Verbindungsabbau | Alice beendet mit `/quit` die Verbindung und wird aus der Client-Liste entfernt. |

**Zusätzlich:** Wenn der Server beendet wird oder die Verbindung abbricht, erkennen die Clients dies und können ihre Verbindung ebenfalls schließen.