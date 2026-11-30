using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Program
{
    // Liste aller verbundenen Clients, abgesichert durch ein Lock-Objekt für Threadsicherheit
    static List<TcpClient> clients = new List<TcpClient>();
    static object lockObject = new object();

    static void Main(string[] args)
    {
        Console.Write("Möchtest du den Server oder Client starten? (s/c): ");
        string choice = Console.ReadLine()?.ToLower() ?? "";

        if (choice == "s")
        {
            StartServer();
        }
        else if (choice == "c")
        {
            StartClient();
        }
    }

    // ==================== SERVER-LOGIK ====================
    static void StartServer()
    {
        TcpListener listener = new TcpListener(IPAddress.Any, 5000);
        listener.Start();
        Console.WriteLine("Gestartet auf Port 5000. Warte auf Clients...");

        // Eingehende Verbindungen kontinuierlich im Hintergrund annehmen
        _ = Task.Run(async () =>
        {
            while (true)
            {
                TcpClient client = await listener.AcceptTcpClientAsync();
                
                lock (lockObject)
                {
                    clients.Add(client);
                }
                Console.WriteLine("[Server] Neuer Client verbunden!");

                // Empfangsschleife für diesen spezifischen Client starten
                _ = HandleClientAsync(client);
            }
        });

        // Der Server selbst kann auch Nachrichten in die Konsole tippen und senden
        while (true)
        {
            string message = Console.ReadLine();
            if (!string.IsNullOrEmpty(message))
            {
                Broadcast($"Server: {message}", null);
            }
        }
    }

    // Empfängt Nachrichten von einem Client und verteilt sie an alle anderen
    static async Task HandleClientAsync(TcpClient client)
    {
        NetworkStream stream = client.GetStream();
        byte[] buffer = new byte[1024];

        try
        {
            while (true)
            {
                int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                if (bytesRead == 0) break; // Client hat die Verbindung getrennt

                string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                Console.WriteLine($"Empfangen: {message}");

                // Nachricht an alle Clients weiterleiten
                Broadcast(message, client);
            }
        }
        catch (Exception)
        {
            // Verbindungsfehler abfangen
        }
        finally
        {
            lock (lockObject)
            {
                clients.Remove(client);
            }
            client.Close();
            Console.WriteLine("[Server] Ein Client hat die Verbindung getrennt.");
        }
    }

    // Verteilt eine Nachricht an alle verbundenen Clients
    static void Broadcast(string message, TcpClient senderClient)
    {
        byte[] data = Encoding.UTF8.GetBytes(message);
        lock (lockObject)
        {
            foreach (var client in clients)
            {
                try
                {
                    NetworkStream stream = client.GetStream();
                    stream.Write(data, 0, data.Length);
                }
                catch
                {
                    // Fehler beim Senden an einzelne inaktive Clients ignorieren
                }
            }
        }
    }

    // ==================== CLIENT-LOGIK ====================
    static void StartClient()
    {
        Console.Write("Gib die IP-Adresse des Servers ein (z.B. 127.0.0.1): ");
        string ip = Console.ReadLine() ?? "127.0.0.1";

        TcpClient client = new TcpClient();
        client.Connect(ip, 5000);
        Console.WriteLine("Verbunden mit dem Server! Du kannst jetzt schreiben:");

        NetworkStream stream = client.GetStream();

        // Task zum kontinuierlichen Empfangen von Nachrichten des Servers
        _ = Task.Run(async () =>
        {
            byte[] buffer = new byte[1024];
            try
            {
                while (true)
                {
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead == 0) break;

                    string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    Console.WriteLine($"\n> {message}");
                }
            }
            catch
            {
                Console.WriteLine("Verbindung zum Server verloren.");
            }
        });

        // Hauptschleife zum Senden von Nachrichten an den Server
        while (true)
        {
            string input = Console.ReadLine();
            if (!string.IsNullOrEmpty(input))
            {
                byte[] data = Encoding.UTF8.GetBytes(input);
                stream.Write(data, 0, data.Length);
            }
        }
    }
}