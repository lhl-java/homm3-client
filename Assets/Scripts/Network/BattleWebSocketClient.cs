using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#endif

namespace Homm3.Network
{
    /// <summary>
    /// Cross-platform WSS/WS battle client: zero raw TCP.
    /// Uses Homm3PlatformBridge.jslib (browser / wx / tt Socket) on WebGL so System.Net.WebSockets
    /// is completely excluded from the WebGL Wasm binary (saving >1.4 MiB), and ClientWebSocket on PC/Mobile.
    /// </summary>
    public sealed class BattleWebSocketClient : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int Homm3_WSConnect(string url, string gameObjectName);
        [DllImport("__Internal")] private static extern int Homm3_WSSend(string msg);
        [DllImport("__Internal")] private static extern void Homm3_WSClose();
        private readonly Queue<string> _incoming = new Queue<string>(16);
#else
        private readonly ConcurrentQueue<string> _incoming = new ConcurrentQueue<string>();
        private ClientWebSocket _nativeSocket;
        private CancellationTokenSource _cts;
#endif
        public event Action OnConnected;
        public event Action<BattleMessageEnvelopeDto> OnEnvelopeReceived;
        public event Action<string> OnError;
        private bool _connected;
        public bool IsConnected => _connected;

        public void Connect(string wsBaseUrl, string battleTicket)
        {
            string fullUrl = wsBaseUrl + "?ticket=" + Uri.EscapeDataString(battleTicket);
#if UNITY_WEBGL && !UNITY_EDITOR
            Homm3_WSConnect(fullUrl, gameObject.name);
#else
            _ = ConnectNativeAsync(fullUrl);
#endif
        }

        public void SendAction(BattleActionDto action)
        {
            string json = JsonUtility.ToJson(action);
#if UNITY_WEBGL && !UNITY_EDITOR
            Homm3_WSSend(json);
#else
            _ = SendNativeAsync(json);
#endif
        }

        public void Disconnect()
        {
            _connected = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            Homm3_WSClose();
#else
            _cts?.Cancel();
            _nativeSocket?.Dispose();
            _nativeSocket = null;
#endif
        }

        public void OnJsWebSocketOpen(string _) { _connected = true; OnConnected?.Invoke(); }
        public void OnJsWebSocketMessage(string raw)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            _incoming.Enqueue(raw);
#endif
        }
        public void OnJsWebSocketClose(string _) => _connected = false;
        public void OnJsWebSocketError(string err) => OnError?.Invoke(err);

        private void Update()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            while (_incoming.Count > 0)
            {
                var env = JsonUtility.FromJson<BattleMessageEnvelopeDto>(_incoming.Dequeue());
                if (env != null) OnEnvelopeReceived?.Invoke(env);
            }
#else
            while (_incoming.TryDequeue(out string raw))
            {
                var env = JsonUtility.FromJson<BattleMessageEnvelopeDto>(raw);
                if (env != null) OnEnvelopeReceived?.Invoke(env);
            }
#endif
        }

        private void OnDestroy() => Disconnect();

#if !UNITY_WEBGL || UNITY_EDITOR
        private async Task ConnectNativeAsync(string fullUrl)
        {
            Disconnect();
            _cts = new CancellationTokenSource();
            _nativeSocket = new ClientWebSocket();
            try
            {
                await _nativeSocket.ConnectAsync(new Uri(fullUrl), _cts.Token);
                _connected = true;
                _incoming.Enqueue("{\"type\":\"__local_open\"}");
                var buf = new byte[16384];
                using var ms = new MemoryStream(16384);
                while (_nativeSocket != null && _nativeSocket.State == WebSocketState.Open && !_cts.IsCancellationRequested)
                {
                    ms.SetLength(0);
                    WebSocketReceiveResult res;
                    do
                    {
                        res = await _nativeSocket.ReceiveAsync(new ArraySegment<byte>(buf), _cts.Token);
                        if (res.MessageType == WebSocketMessageType.Close) return;
                        if (res.Count > 0) ms.Write(buf, 0, res.Count);
                    }
                    while (!res.EndOfMessage);
                    string msg = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                    _incoming.Enqueue(msg);
                }
            }
            catch (Exception ex)
            {
                OnError?.Invoke(ex.Message);
            }
            finally
            {
                _connected = false;
            }
        }

        private async Task SendNativeAsync(string json)
        {
            if (!_connected || _nativeSocket == null || _nativeSocket.State != WebSocketState.Open) return;
            var bytes = Encoding.UTF8.GetBytes(json);
            await _nativeSocket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
        }
#endif
    }
}
