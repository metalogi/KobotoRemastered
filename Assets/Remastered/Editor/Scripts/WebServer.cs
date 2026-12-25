using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Serves the web build (Builds/Web) and opens it in the browser, as it does not run from disk.
// From the menu: Koboto > Start Web Server. Uses Python's http.server, so Python 3.15 or later has to be on the PATH.
// The server keeps running through script reloads and new builds, and stops when the editor closes.
[InitializeOnLoad]
public static class WebServer {

    // Browsers keep saves per address and port, so this stays the same rather than using any free port.
    const int Port = 8000;
    const string Folder = "Builds/Web";
    const string ProcessKey = "Koboto.WebServer.Process"; // "<process id>:<start time>", kept through script reloads

    static WebServer() {
        EditorApplication.quitting += () => StopOwnServer();
    }

    [MenuItem("Koboto/Start Web Server (this PC only)", priority = 2002)]
    public static void StartLocal() {
        StartServer(false);
    }

    [MenuItem("Koboto/Start Web Server (phones on the network too)", priority = 2003)]
    public static void StartNetwork() {
        StartServer(true);
    }

    [MenuItem("Koboto/Stop Web Server", priority = 2004)]
    public static void Stop() {
        if (StopOwnServer()) Debug.Log("[WebServer] Stopped.");
    }

    [MenuItem("Koboto/Stop Web Server", validate = true)]
    static bool CanStop() {
        using (Process process = OwnServer()) return process != null;
    }

    static void StartServer(bool network) {
        if (!File.Exists(Folder + "/index.html")) {
            Debug.LogError("[WebServer] There is no web build in " + Path.GetFullPath(Folder) + ". Run Koboto > Build Web first.");
            return;
        }

        string[] addresses = network ? NetworkAddresses() : new string[0];
        if (network && addresses.Length == 0) {
            Debug.LogError("[WebServer] This PC is not connected to a network.");
            return;
        }

        // A server started from this menu is replaced, as it may be the other kind.
        StopOwnServer();
        if (PortInUse()) {
            // Perhaps started by hand in a terminal, which is just as good.
            if (ServesBuild(network ? addresses[0] : "127.0.0.1")) {
                Open("Already being served by another program", addresses);
            } else {
                Debug.LogError("[WebServer] Port " + Port + " is used by another program. Close it and try again.");
            }
            return;
        }

        Process process;
        try {
            // no-cache makes browsers ask for newer files on every visit; without it phones keep playing an old build.
            process = Process.Start(new ProcessStartInfo {
                FileName = "python",
                Arguments = "-m http.server " + Port + " -H Cache-Control no-cache" + (network ? "" : " --bind 127.0.0.1") + " --directory \"" + Path.GetFullPath(Folder) + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
        } catch (Exception e) {
            Debug.LogError("[WebServer] Could not run Python. Install Python 3.15 or later with \"Add to PATH\" ticked, then restart Unity Hub and Unity. " + e.Message);
            return;
        }

        using (process) {
            SessionState.SetString(ProcessKey, Identify(process));
            for (int i = 0; i < 50 && !process.HasExited; i++) {
                if (ServesBuild("127.0.0.1")) {
                    Open("Serving " + Path.GetFullPath(Folder), addresses);
                    return;
                }
                Thread.Sleep(100);
            }
        }
        StopOwnServer();
        Debug.LogError("[WebServer] The server did not start. To see why, run in a terminal: python -m http.server " + Port + " -H Cache-Control no-cache (needs Python 3.15 or later)");
    }

    static void Open(string message, string[] addresses) {
        string url = "http://localhost:" + Port + "/";
        message = "[WebServer] " + message + " at " + url;
        if (addresses.Length > 0) {
            message += " and, for phones on the same network, " + string.Join(" or ", addresses.Select(a => "http://" + a + ":" + Port + "/"));
        }
        Debug.Log(message);
        Application.OpenURL(url);
    }

    static bool StopOwnServer() {
        using (Process process = OwnServer()) {
            SessionState.EraseString(ProcessKey);
            if (process == null) return false;
            process.Kill();
            process.WaitForExit(2000);
            return true;
        }
    }

    // The server started from this menu, or null if it is not running.
    static Process OwnServer() {
        string saved = SessionState.GetString(ProcessKey, "");
        if (saved == "") return null;
        try {
            Process process = Process.GetProcessById(int.Parse(saved.Split(':')[0]));
            // Windows reuses process ids, so the start time has to match as well.
            if (!process.HasExited && Identify(process) == saved) return process;
            process.Dispose();
        } catch (Exception) {
            // It has exited.
        }
        return null;
    }

    static string Identify(Process process) {
        return process.Id + ":" + process.StartTime.Ticks;
    }

    // Python on Windows starts without complaint on a port that is already taken, so check first.
    static bool PortInUse() {
        using (var client = new TcpClient()) {
            try {
                client.Connect(IPAddress.Loopback, Port);
                return true;
            } catch (SocketException) {
                return false;
            }
        }
    }

    static bool ServesBuild(string address) {
        try {
            var request = (HttpWebRequest)WebRequest.Create("http://" + address + ":" + Port + "/index.html");
            request.Proxy = null;
            request.Timeout = 1000;
            using (WebResponse response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream())) {
                return reader.ReadToEnd() == File.ReadAllText(Folder + "/index.html");
            }
        } catch (Exception) {
            return false;
        }
    }

    // Wi-Fi and cable addresses; a VPN's address would not be reachable from a phone.
    static string[] NetworkAddresses() {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up)
            .Where(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
            .Select(n => n.GetIPProperties())
            .Where(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
            .SelectMany(p => p.UnicastAddresses)
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => a.Address.ToString())
            .ToArray();
    }
}
