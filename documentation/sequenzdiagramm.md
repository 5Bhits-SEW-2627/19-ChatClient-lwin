
# Sequenzdiagramm – TLS-Chat

Das folgende Sequenzdiagramm zeigt den Ablauf der verschlüsselten Kommunikation zwischen Server und Client. Dargestellt werden der Serverstart, der Verbindungsaufbau, die TLS-Zertifikatsprüfung, der Nachrichtenaustausch sowie das Beenden der Verbindung.

```mermaid
sequenceDiagram
    autonumber
    actor Benutzer1 as Benutzer (Server)
    participant Server as ChatServer
    participant TLS_S as SslStream (Server)
    actor Benutzer2 as Benutzer (Client)
    participant Client as ChatClient
    participant TLS_C as SslStream (Client)

    Benutzer1->>Server: Programm starten und "s" wählen
    Server->>Server: Zertifikat und Private Key laden
    Server->>Server: TCP-Listener auf Port 5000 starten
    Server-->>Benutzer1: Server läuft und wartet auf Clients

    Benutzer2->>Client: Programm starten und "c" wählen
    Client->>Client: Server-IP eingeben
    Client->>Server: TCP-Verbindung aufbauen
    Server->>TLS_S: SslStream erstellen
    Client->>TLS_C: SslStream erstellen

    Note over TLS_S,TLS_C: TLS-Handshake

    TLS_S-->>TLS_C: Serverzertifikat übertragen
    TLS_C->>TLS_C: Zertifikat mit erwartetem Zertifikat vergleichen
    TLS_C->>TLS_C: Gültigkeit und Hostnamen prüfen

    alt Zertifikat gültig
        TLS_C-->>TLS_S: Zertifikat akzeptiert
        TLS_S-->>TLS_C: TLS-Verbindung herstellen
        TLS_C-->>Client: TLS-Verbindung erfolgreich
        Client-->>Benutzer2: Verschlüsselung aktiv

        loop Nachrichtenaustausch
            Benutzer2->>Client: Nachricht eingeben
            Client->>TLS_C: Nachricht senden
            TLS_C->>TLS_S: Verschlüsselte Nachricht übertragen
            TLS_S->>Server: Nachricht entschlüsseln
            Server->>Server: Nachricht an Clients verteilen
            Server->>TLS_S: Nachricht verschlüsseln
            TLS_S->>TLS_C: Nachricht übertragen
            TLS_C->>Client: Nachricht entschlüsseln
            Client-->>Benutzer2: Nachricht anzeigen
        end

        Benutzer2->>Client: /quit
        Client->>TLS_C: Verbindung schließen
        TLS_C-->>TLS_S: TLS-Verbindung beenden
        TLS_S->>Server: Client-Verbindung schließen
        Server-->>Benutzer1: Client getrennt

    else Zertifikat ungültig
        TLS_C-->>Client: Zertifikatprüfung fehlgeschlagen
        Client-->>Benutzer2: Verbindungsfehler
        Client->>Server: Verbindung abbrechen
    end
```

## Beschreibung

1. **Serverstart:** Der Server lädt das Zertifikat und den privaten Schlüssel und startet einen TCP-Listener auf Port 5000.
2. **Verbindungsaufbau:** Der Client stellt eine TCP-Verbindung zum Server her.
3. **TLS-Handshake:** Der Server übermittelt sein Zertifikat. Der Client überprüft die Identität und Gültigkeit des Zertifikats.
4. **Nachrichtenaustausch:** Die Kommunikation erfolgt verschlüsselt über TLS. Der Server verteilt empfangene Nachrichten an alle verbundenen Clients.
5. **Verbindungsende:** Mit dem Befehl `/quit` beendet der Client die Verbindung.
