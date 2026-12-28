using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Qos;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CookingTrain
{
    /// <summary>
    /// Starting, joining and leaving games, up to four players. Online trains go through Unity Relay and are joined with a
    /// short code from anywhere. Without the internet a train can still be hosted and joined by address on one network.
    /// </summary>
    public class Session : MonoBehaviour
    {
        public const ushort Port = 7777; public const int MaxPlayers = 4;
        public static Session I { get; private set; }
        /// <summary>Shown on the main menu after being sent back there.</summary>
        public static string Notice = "";
        /// <summary>The code of the train we are on, or empty when it is not online.</summary>
        public static string Code { get; private set; } = "";
        /// <summary>True until an online train is really reachable, so the menu keeps the waiting page up.</summary>
        public static bool Working { get; private set; }
        /// <summary>What the waiting page says.</summary>
        public static string Stage { get; private set; } = "";
        /// <summary>Set when hosting had to fall back to the local network.</summary>
        public static string Fallback { get; private set; } = "";

        const string NoInternet = "No internet connection. Check it and try again.";
        NetworkManager net; UnityTransport utp; bool leaving, joined, online, hosting, retrying, webTried; string joinCode;

        void Awake() { I = this; net = GetComponent<NetworkManager>(); utp = GetComponent<UnityTransport>(); Code = Stage = Fallback = ""; Working = false; }

        void Start()
        {
            net.NetworkConfig.ConnectionApproval = true; net.NetworkConfig.ConnectionData = System.Text.Encoding.UTF8.GetBytes(Application.version);
            net.ConnectionApprovalCallback = (request, response) =>
            {
                string theirs = request.Payload == null ? "" : System.Text.Encoding.UTF8.GetString(request.Payload); bool same = theirs == Application.version, room = net.ConnectedClientsIds.Count < MaxPlayers;
                response.Approved = response.CreatePlayerObject = request.ClientNetworkId == NetworkManager.ServerClientId || same && room;
                if (!response.Approved) response.Reason = !same ? $"The host plays version {Application.version}. You need the same one." : "That train is full. Four is the limit.";
            };
            net.OnClientDisconnectCallback += id =>
            {
                if (leaving || retrying || net.IsServer || (id != net.LocalClientId && id != NetworkManager.ServerClientId)) return;
                // Without a reason from the host, the library fills in a technical line starting with a bracket.
                string why = net.DisconnectReason; bool plain = !string.IsNullOrEmpty(why) && !why.StartsWith("[");
                if (online && !joined && !plain && !webTried) { Retry(); return; }
                Leave(plain ? why : net.IsConnectedClient || joined ? "The host left, or the connection dropped." : online ? "That train does not answer. Ask the host for a new code." : "No train answered at that address.");
            };
            net.OnClientConnectedCallback += id => { if (id == net.LocalClientId) { joined = true; if (!net.IsServer) Working = false; } };
            net.OnTransportFailure += () => { if (leaving || retrying || hosting && Working) return; if (online && !joined && !webTried) { Retry(); return; } Leave(online && !joined ? "That train does not answer. Ask the host for a new code." : online ? "The internet connection dropped, and the train with it." : "The connection failed."); };
        }

        void Retry() { retrying = true; StartCoroutine(RetryOverWeb()); }

        void OnDestroy() { if (I == this) I = null; }

        // ---- Online ----------------------------------------------------------------------------------------------

        bool Gone => this == null || leaving;

        /// <summary>Hosts a train anyone can join with a code. Without the internet it becomes a local train.</summary>
        public async void HostOnline()
        {
            if (Working) return; Working = hosting = true; Notice = ""; Stage = "CALLING THE SIGNAL BOX"; string problem = null;
            try
            {
                await SignIn(); if (Gone) return;
                var (region, web) = await Probe(); if (Gone) return; Stage = "ASKING FOR A TRAIN CODE";
                // The spare places let a fifth player hear that the train is full instead of waiting for nothing.
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    var a = await RelayService.Instance.CreateAllocationAsync(MaxPlayers + 2, region); if (Gone) return;
                    string code = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId); if (Gone) return;
                    online = true; UseRelay(a.ToRelayServerData(web ? "wss" : "dtls"), web);
                    if (!net.StartHost()) throw new Exception("The host did not start.");
                    float t = 0; while (t < 7f && net != null && net.IsListening && Relay() != RelayConnectionStatus.Established) { t += Time.unscaledDeltaTime; await Task.Yield(); if (Gone) return; }
                    if (net.IsListening && Relay() == RelayConnectionStatus.Established) { Code = code; joined = true; Working = false; return; }
                    // Some networks only let web traffic out, so the second try looks like that.
                    net.Shutdown(); while (net.ShutdownInProgress) { await Task.Yield(); if (Gone) return; } if (web) break; web = true;
                }
                problem = "The train could not reach the internet.";
            }
            catch (Exception e) { if (Gone) return; Debug.Log("Hosting online failed: " + e.Message); problem = Explain(e); if (net.IsListening) { net.Shutdown(); while (net.ShutdownInProgress) { await Task.Yield(); if (Gone) return; } } }
            online = false; if (Host()) Fallback = problem + " Riding without a code."; Working = false;
        }

        /// <summary>Joins with the host's code, or with an address on the same network.</summary>
        public bool Join(string to)
        {
            Notice = ""; to = to.Trim(); if (to.Length == 0) { Notice = "Type the host's train code first."; return false; }
            if (IsAddress(to)) return JoinAddress(to);
            to = Tidy(to); if (to.Length < 6) { Notice = $"\"{to}\" is too short for a train code."; return false; }
            JoinOnline(to, false); return true;
        }

        /// <summary>Codes are read out loud and typed in a hurry: case, spaces and dashes do not matter.</summary>
        public static string Tidy(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        static bool IsAddress(string s) => s.Contains('.') || s.Contains(':') || s.ToLowerInvariant() == "localhost";

        async void JoinOnline(string code, bool web)
        {
            Working = true; online = true; joinCode = code; Stage = "CALLING THE SIGNAL BOX";
            try
            {
                await SignIn(); if (Gone) return; if (!web) web = (await Probe()).web; if (Gone) return; webTried = web; Stage = "LOOKING FOR THE TRAIN";
                var a = await RelayService.Instance.JoinAllocationAsync(code); if (Gone) return;
                retrying = false; Stage = "WAITING FOR THE SIGNAL"; UseRelay(a.ToRelayServerData(web ? "wss" : "dtls"), web); utp.MaxConnectAttempts = 10; Code = code;
                if (!net.StartClient()) Leave("Could not start the connection.");
            }
            catch (Exception e) { if (Gone) return; Debug.Log("Joining online failed: " + e.Message); Leave(Explain(e)); }
        }

        System.Collections.IEnumerator RetryOverWeb()
        {
            yield return null; if (net.IsListening && !net.ShutdownInProgress) net.Shutdown(); while (net.ShutdownInProgress || net.IsListening) yield return null;
            if (!leaving) JoinOnline(joinCode, true);
        }

        void UseRelay(RelayServerData data, bool web) { utp.UseWebSockets = web; utp.SetRelayServerData(data); }
        RelayConnectionStatus Relay() { ref var d = ref utp.GetNetworkDriver(); return d.IsCreated ? d.GetRelayConnectionStatus() : RelayConnectionStatus.NotEstablished; }

        static async Task SignIn()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ct-offline") >= 0) { await Task.Delay(200); throw new RequestFailedException(CommonErrorCodes.TransportError, "Pretending to be offline."); }
#endif
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            // No account is needed: every installation gets a nameless one.
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <summary>Finds the nearest relay, and whether ordinary game traffic gets out of this network at all.</summary>
        static async Task<(string region, bool web)> Probe()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ct-web") >= 0) return (null, true);
#endif
            try
            {
                var found = await QosService.Instance.GetSortedRelayQosResultsAsync(null); if (found == null || found.Count == 0) return (null, false);
                var best = found.Where(r => r.PacketLossPercent < .5f).OrderBy(r => r.AverageLatencyMs).FirstOrDefault(); return best == null ? (null, true) : (best.Region, false);
            }
            catch (Exception e) { Debug.Log("No relay measurements: " + e.Message); return (null, false); }
        }

        static string Explain(Exception e) => e switch
        {
            RelayServiceException r when r.Reason is RelayExceptionReason.JoinCodeNotFound or RelayExceptionReason.AllocationNotFound or RelayExceptionReason.EntityNotFound or RelayExceptionReason.InvalidRequest or RelayExceptionReason.InvalidArgument => "No train has that code. Check it with the host.",
            RelayServiceException r when r.Reason is RelayExceptionReason.NetworkError => NoInternet,
            RelayServiceException r when r.Reason is RelayExceptionReason.RateLimited => "Too many tries. Wait a minute and try again.",
            RequestFailedException f when f.ErrorCode is CommonErrorCodes.TransportError or CommonErrorCodes.Timeout => NoInternet,
            _ => Application.internetReachability == NetworkReachability.NotReachable ? NoInternet : "The online service did not answer. Try again in a moment."
        };

        // ---- On one network --------------------------------------------------------------------------------------

        /// <summary>Hosts without the internet. People on the same network can join by address.</summary>
        public bool Host(ushort port = Port)
        {
            Notice = ""; utp.UseWebSockets = false; utp.SetConnectionData(true, "127.0.0.1", port, "0.0.0.0");
            if (net.StartHost()) return true;
            Notice = $"Could not open port {port}. Is another game already hosting on this computer?"; return false;
        }

        bool JoinAddress(string address)
        {
            ushort port = Port; int colon = address.LastIndexOf(':');
            if (colon > 0 && ushort.TryParse(address.Substring(colon + 1), out var p)) { port = p; address = address.Substring(0, colon); }
            if (!IPAddress.TryParse(address, out var ip))
            {
                try { ip = Array.Find(Dns.GetHostAddresses(address), a => a.AddressFamily == AddressFamily.InterNetwork); } catch { ip = null; }
                if (ip == null) { Notice = $"\"{address}\" is not an address I can find."; return false; }
            }
            Stage = "WAITING FOR THE SIGNAL"; utp.UseWebSockets = false; utp.MaxConnectAttempts = 12; // one a second, so a wrong address fails quickly
            utp.SetConnectionData(true, ip.ToString(), port);
            if (net.StartClient()) return true;
            Notice = "Could not start the connection."; return false;
        }

        // ---- Leaving ---------------------------------------------------------------------------------------------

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
