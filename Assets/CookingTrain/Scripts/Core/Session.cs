using System;
using System.Net;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CookingTrain
{
    /// <summary>Starting, joining and leaving games. Direct IP connections, up to four players.</summary>
    public class Session : MonoBehaviour
    {
        public const ushort Port = 7777; public const int MaxPlayers = 4;
        public static Session I { get; private set; }
        /// <summary>Shown on the main menu after being sent back there.</summary>
        public static string Notice = "";
        NetworkManager net; bool leaving, joined;

        void Awake() { I = this; net = GetComponent<NetworkManager>(); }

        void Start()
        {
            net.ConnectionApprovalCallback = (request, response) =>
            {
                response.Approved = net.ConnectedClientsIds.Count < MaxPlayers; response.CreatePlayerObject = response.Approved;
                if (!response.Approved) response.Reason = "That train is full. Four is the limit.";
            };
            net.OnClientDisconnectCallback += id =>
            {
                if (leaving || net.IsServer || (id != net.LocalClientId && id != NetworkManager.ServerClientId)) return;
                // Without a reason from the host, the library fills in a technical line starting with a bracket.
                string why = net.DisconnectReason;
                Leave(string.IsNullOrEmpty(why) || why.StartsWith("[") ? net.IsConnectedClient || joined ? "The host left, or the connection dropped." : "No train answered at that address." : why);
            };
            net.OnClientConnectedCallback += id => { if (id == net.LocalClientId) joined = true; };
            net.OnTransportFailure += () => Leave("The connection failed.");
        }

        public bool Host(ushort port = Port)
        {
            Notice = "";
            net.GetComponent<UnityTransport>().SetConnectionData(true, "127.0.0.1", port, "0.0.0.0");
            if (net.StartHost()) return true;
            Notice = $"Could not open port {port}. Is another game already hosting on this computer?"; return false;
        }

        public bool Join(string address, ushort port = Port)
        {
            Notice = ""; address = address.Trim();
            int colon = address.LastIndexOf(':');
            if (colon > 0 && ushort.TryParse(address.Substring(colon + 1), out var p)) { port = p; address = address.Substring(0, colon); }
            if (!IPAddress.TryParse(address, out var ip))
            {
                try { ip = Array.Find(Dns.GetHostAddresses(address), a => a.AddressFamily == AddressFamily.InterNetwork); } catch { ip = null; }
                if (ip == null) { Notice = $"\"{address}\" is not an address I can find."; return false; }
            }
            var utp = net.GetComponent<UnityTransport>(); utp.MaxConnectAttempts = 12; // one a second, so a wrong address fails quickly
            utp.SetConnectionData(true, ip.ToString(), port);
            if (net.StartClient()) return true;
            Notice = "Could not start the connection."; return false;
        }

        public void Leave(string notice = "")
        {
            if (leaving) return; leaving = true; Notice = notice;
            StartCoroutine(LeaveRoutine());
        }

        System.Collections.IEnumerator LeaveRoutine()
        {
            net.Shutdown();
            while (net.ShutdownInProgress) yield return null;
            // A clean scene and a new NetworkManager are the simplest way back to a known state.
            var scene = SceneManager.GetActiveScene().buildIndex;
            Destroy(gameObject);
            SceneManager.LoadScene(scene);
        }

        /// <summary>Address friends on the same network can use.</summary>
        public static string LocalAddress()
        {
            try
            {
                foreach (var a in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) return a.ToString();
            }
            catch { }
            return "127.0.0.1";
        }
    }
}
