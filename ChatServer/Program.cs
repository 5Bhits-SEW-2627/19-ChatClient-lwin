
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

class Program
{
    private const int Port = 5000;

    private static readonly List<ClientConnection> clients = new();
    private static readonly object lockObject = new();

    static async Task Main()
    {
        Console.WriteLine("=== TLS-CHAT ===");
        Console.Write("Möchtest du den Server oder Client starten? (s/c): ");

        string? choice = Console.ReadLine()?.Trim().ToLower();

        try
        {
            if (choice == "s")
                await StartServerAsync();
            else if (choice == "c")
                await StartClientAsync();
            else
                Console.WriteLine("Ungültige Eingabe.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Fehler: {ex}");
        }
    }

    // =========================
    // SERVER
    // =========================

    static async Task StartServerAsync()
    {
        string certificatePath = Path.Combine("..", "zertifikat.crt");
        string privateKeyPath = Path.Combine("..", "private.key");

        if (!File.Exists(certificatePath) || !File.Exists(privateKeyPath))
        {
            Console.WriteLine("Zertifikat oder privater Schlüssel wurde nicht gefunden.");
            return;
        }

        // PEM-Zertifikat und privaten Schlüssel laden
        using X509Certificate2 pemCertificate =
            X509Certificate2.CreateFromPemFile(
                certificatePath,
                privateKeyPath
            );

        // Zertifikat in das PFX-Format exportieren
        byte[] pfxData = pemCertificate.Export(X509ContentType.Pfx);

        // PFX ohne EphemeralKeySet laden
        using X509Certificate2 serverCertificate =
            X509CertificateLoader.LoadPkcs12(
                pfxData,
                null,
                X509KeyStorageFlags.Exportable
            );

        if (!serverCertificate.HasPrivateKey)
        {
            Console.WriteLine("[SERVER] Zertifikat besitzt keinen privaten Schlüssel.");
            return;
        }

        TcpListener listener = new TcpListener(IPAddress.Any, Port);
        listener.Start();

        Console.WriteLine($"[SERVER] Server läuft auf Port {Port}.");
        Console.WriteLine("[SERVER] Warte auf Clients ...");

        while (true)
        {
            TcpClient tcpClient = await listener.AcceptTcpClientAsync();

            _ = HandleClientAsync(tcpClient, serverCertificate);
        }
    }

    static async Task HandleClientAsync(
        TcpClient tcpClient,
        X509Certificate2 certificate)
    {
        ClientConnection? connection = null;

        try
        {
            SslStream sslStream = new SslStream(
                tcpClient.GetStream(),
                false
            );

            await sslStream.AuthenticateAsServerAsync(
                new SslServerAuthenticationOptions
                {
                    ServerCertificate = certificate,
                    EnabledSslProtocols =
                        SslProtocols.Tls12 | SslProtocols.Tls13
                }
            );

            connection = new ClientConnection(
                tcpClient,
                sslStream,
                true
            );

            lock (lockObject)
            {
                clients.Add(connection);
            }

            Console.WriteLine(
                $"[SERVER] Client verbunden: {tcpClient.Client.RemoteEndPoint}"
            );

            Console.WriteLine(
                $"[TLS] Verschlüsselung: {sslStream.SslProtocol}"
            );

            await ReceiveMessagesAsync(connection);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SERVER] Verbindungsfehler: {ex}");
        }
        finally
        {
            if (connection != null)
            {
                lock (lockObject)
                {
                    clients.Remove(connection);
                }

                connection.Dispose();
            }
            else
            {
                tcpClient.Dispose();
            }

            Console.WriteLine("[SERVER] Client getrennt.");
        }
    }

    // =========================
    // CLIENT
    // =========================

    static async Task StartClientAsync()
    {
        string certificatePath = Path.Combine("..", "zertifikat.crt");

        if (!File.Exists(certificatePath))
        {
            Console.WriteLine("Zertifikat wurde nicht gefunden.");
            return;
        }

        // Client lädt nur das öffentliche Zertifikat
        using X509Certificate2 expectedCertificate =
            X509Certificate2.CreateFromPem(
                File.ReadAllText(certificatePath)
            );

        Console.Write("Gib die IP-Adresse des Servers ein: ");
        string serverIp = Console.ReadLine()?.Trim() ?? "127.0.0.1";

        using TcpClient tcpClient = new TcpClient();

        await tcpClient.ConnectAsync(serverIp, Port);

        SslStream sslStream = new SslStream(
            tcpClient.GetStream(),
            false,
            (sender, certificate, chain, errors) =>
                ValidateServerCertificate(
                    certificate,
                    expectedCertificate,
                    errors
                )
        );

        await sslStream.AuthenticateAsClientAsync(
            new SslClientAuthenticationOptions
            {
                TargetHost = serverIp,
                EnabledSslProtocols =
                    SslProtocols.Tls12 | SslProtocols.Tls13
            }
        );

        Console.WriteLine("[CLIENT] TLS-Verbindung erfolgreich!");
        Console.WriteLine($"[CLIENT] Verschlüsselung: {sslStream.SslProtocol}");
        Console.WriteLine("Nachrichten eingeben. Mit /quit beenden.");

        using ClientConnection connection = new ClientConnection(
            tcpClient,
            sslStream,
            false
        );

        Task receiveTask = ReceiveMessagesAsync(connection);

        try
        {
            while (true)
            {
                string? message = Console.ReadLine();

                if (message == null)
                    break;

                if (message.Equals("/quit", StringComparison.OrdinalIgnoreCase))
                    break;

                if (string.IsNullOrWhiteSpace(message))
                    continue;

                await connection.SendAsync(message);
            }
        }
        finally
        {
            connection.Dispose();
        }

        await receiveTask;
    }

    // =========================
    // ZERTIFIKAT PRÜFEN
    // =========================

    static bool ValidateServerCertificate(
        X509Certificate? certificate,
        X509Certificate2 expectedCertificate,
        SslPolicyErrors errors)
    {
        if (certificate == null)
        {
            Console.WriteLine("[TLS] Server hat kein Zertifikat gesendet.");
            return false;
        }

        using X509Certificate2 receivedCertificate =
            new X509Certificate2(certificate);

        bool sameCertificate =
            receivedCertificate.RawData.SequenceEqual(
                expectedCertificate.RawData
            );

        if (!sameCertificate)
        {
            Console.WriteLine("[TLS] Falsches Serverzertifikat!");
            return false;
        }

        DateTime now = DateTime.UtcNow;

        if (now < receivedCertificate.NotBefore.ToUniversalTime() ||
            now > receivedCertificate.NotAfter.ToUniversalTime())
        {
            Console.WriteLine("[TLS] Zertifikat ist ungültig.");
            return false;
        }

        if ((errors & SslPolicyErrors.RemoteCertificateNameMismatch) != 0 ||
            (errors & SslPolicyErrors.RemoteCertificateNotAvailable) != 0)
        {
            Console.WriteLine("[TLS] Zertifikatsname stimmt nicht überein.");
            return false;
        }

        // Selbstsigniertes Zertifikat:
        // Exakter Zertifikatsvergleich ersetzt die normale Vertrauenskette.
        Console.WriteLine("[TLS] Serverzertifikat erfolgreich geprüft.");

        return true;
    }

    // =========================
    // NACHRICHTEN EMPFANGEN
    // =========================

    static async Task ReceiveMessagesAsync(ClientConnection connection)
    {
        try
        {
            while (true)
            {
                string? message = await connection.Reader.ReadLineAsync();

                if (message == null)
                    break;

                if (connection.OwnsTcpClient)
                {
                    Console.WriteLine(message);
                    await BroadcastAsync(message);
                }
                else
                {
                    Console.WriteLine(message);
                }
            }
        }
        catch (ObjectDisposedException)
        {
            // Verbindung wurde beendet.
        }
        catch (IOException)
        {
            // Verbindung wurde unterbrochen.
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[CHAT] Empfangsfehler: {ex.Message}");
        }
    }

    // =========================
    // NACHRICHTEN VERTEILEN
    // =========================

    static async Task BroadcastAsync(string message)
    {
        List<ClientConnection> connectedClients;

        lock (lockObject)
        {
            connectedClients = new List<ClientConnection>(clients);
        }

        foreach (ClientConnection client in connectedClients)
        {
            try
            {
                await client.SendAsync(message);
            }
            catch
            {
                Console.WriteLine("[SERVER] Nachricht konnte nicht gesendet werden.");
            }
        }
    }

    // =========================
    // CLIENT-VERBINDUNG
    // =========================

    class ClientConnection : IDisposable
    {
        public TcpClient TcpClient { get; }
        public SslStream SslStream { get; }
        public StreamReader Reader { get; }
        private StreamWriter Writer { get; }

        public bool OwnsTcpClient { get; }

        private readonly SemaphoreSlim sendLock = new(1, 1);
        private bool disposed;

        public ClientConnection(
            TcpClient tcpClient,
            SslStream sslStream,
            bool ownsTcpClient)
        {
            TcpClient = tcpClient;
            SslStream = sslStream;
            OwnsTcpClient = ownsTcpClient;

            Reader = new StreamReader(sslStream);

            Writer = new StreamWriter(sslStream)
            {
                AutoFlush = true
            };
        }

        public async Task SendAsync(string message)
        {
            await sendLock.WaitAsync();

            try
            {
                await Writer.WriteLineAsync(message);
            }
            finally
            {
                sendLock.Release();
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            Reader.Dispose();
            Writer.Dispose();
            SslStream.Dispose();

            if (OwnsTcpClient)
                TcpClient.Dispose();

            sendLock.Dispose();
        }
    }
}
