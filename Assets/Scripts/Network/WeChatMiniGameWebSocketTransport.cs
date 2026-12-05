#if UNITY_WEBGL && WEIXINMINIGAME
using System;
using System.Runtime.InteropServices;
using AOT;

namespace Game.Network
{
    public sealed class WeChatMiniGameWebSocketTransport : IWebSocketTransport, IWeChatSocketSink
    {
        private delegate void OpenCallback(int id);

        private delegate void MessageCallback(int id, IntPtr data, int length);

        private delegate void CloseCallback(int id, int code, IntPtr reason);

        private delegate void ErrorCallback(int id, IntPtr message);

        private static bool _callbacksReady;

        private readonly SocketSessionGate _gate = new SocketSessionGate();
        private readonly int _id;
        private readonly string _url;
        private bool _closeRequested;

        public WeChatMiniGameWebSocketTransport(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new ArgumentException("WebSocket URL cannot be null or whitespace.", nameof(url));
            }

            _url = url;
            EnsureCallbacks();
            _id = WeChatSocketEventHub.Register(this);
        }

        public event Action Opened;

        public event Action<byte[]> MessageReceived;

        public event Action<NetworkCloseInfo> Closed;

        public event Action<string> Error;

        public bool IsAlive => _gate.IsAlive;

        public void ConnectAsync()
        {
            _gate.ThrowIfDisposed(nameof(WeChatMiniGameWebSocketTransport));
            GameWeChatSocket_Connect(_id, _url);
        }

        public void Send(byte[] payload)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            _gate.ThrowIfDisposed(nameof(WeChatMiniGameWebSocketTransport));
            var handle = GCHandle.Alloc(payload, GCHandleType.Pinned);
            try
            {
                GameWeChatSocket_Send(_id, handle.AddrOfPinnedObject(), payload.Length);
            }
            finally
            {
                handle.Free();
            }
        }

        public void Close(ushort code, string reason)
        {
            if (_gate.IsDisposed || _closeRequested)
            {
                return;
            }

            _closeRequested = true;
            _gate.MarkClosed();
            GameWeChatSocket_Close(_id, code, reason ?? string.Empty);
        }

        public void Dispose()
        {
            if (!_gate.TryBeginDispose())
            {
                return;
            }

            WeChatSocketEventHub.Unregister(_id);
            if (_closeRequested)
            {
                return;
            }

            _closeRequested = true;
            GameWeChatSocket_Close(_id, 1000, "disposed");
        }

        void IWeChatSocketSink.OnOpen()
        {
            _gate.MarkOpen();
            if (_gate.IsDisposed)
            {
                return;
            }

            Opened?.Invoke();
        }

        void IWeChatSocketSink.OnMessage(byte[] payload)
        {
            if (_gate.IsDisposed)
            {
                return;
            }

            MessageReceived?.Invoke(payload ?? Array.Empty<byte>());
        }

        void IWeChatSocketSink.OnClose(int code, string reason)
        {
            _gate.MarkClosed();
            if (_gate.IsDisposed)
            {
                return;
            }

            var closeCode = code < 0 || code > ushort.MaxValue ? (ushort)0 : (ushort)code;
            Closed?.Invoke(new NetworkCloseInfo(closeCode, reason ?? string.Empty));
        }

        void IWeChatSocketSink.OnError(string message)
        {
            if (_gate.IsDisposed)
            {
                return;
            }

            Error?.Invoke(message ?? string.Empty);
        }

        private static void EnsureCallbacks()
        {
            if (_callbacksReady)
            {
                return;
            }

            GameWeChatSocket_SetOpenCallback(HandleOpen);
            GameWeChatSocket_SetMessageCallback(HandleMessage);
            GameWeChatSocket_SetCloseCallback(HandleClose);
            GameWeChatSocket_SetErrorCallback(HandleError);
            _callbacksReady = true;
        }

        [MonoPInvokeCallback(typeof(OpenCallback))]
        private static void HandleOpen(int id)
        {
            WeChatSocketEventHub.PublishOpen(id);
        }

        [MonoPInvokeCallback(typeof(MessageCallback))]
        private static void HandleMessage(int id, IntPtr data, int length)
        {
            var payload = Array.Empty<byte>();
            if (data != IntPtr.Zero && length > 0)
            {
                payload = new byte[length];
                Marshal.Copy(data, payload, 0, length);
            }

            WeChatSocketEventHub.PublishMessage(id, payload);
        }

        [MonoPInvokeCallback(typeof(CloseCallback))]
        private static void HandleClose(int id, int code, IntPtr reason)
        {
            var text = reason == IntPtr.Zero ? string.Empty : Marshal.PtrToStringUTF8(reason);
            WeChatSocketEventHub.PublishClose(id, code, text);
        }

        [MonoPInvokeCallback(typeof(ErrorCallback))]
        private static void HandleError(int id, IntPtr message)
        {
            var text = message == IntPtr.Zero ? string.Empty : Marshal.PtrToStringUTF8(message);
            WeChatSocketEventHub.PublishError(id, text);
        }

        [DllImport("__Internal")]
        private static extern void GameWeChatSocket_SetOpenCallback(OpenCallback callback);

        [DllImport("__Internal")]
        private static extern void GameWeChatSocket_SetMessageCallback(MessageCallback callback);

        [DllImport("__Internal")]
        private static extern void GameWeChatSocket_SetCloseCallback(CloseCallback callback);

        [DllImport("__Internal")]
        private static extern void GameWeChatSocket_SetErrorCallback(ErrorCallback callback);

        [DllImport("__Internal")]
        private static extern void GameWeChatSocket_Connect(int id, string url);

        [DllImport("__Internal")]
        private static extern void GameWeChatSocket_Send(int id, IntPtr data, int length);

        [DllImport("__Internal")]
        private static extern void GameWeChatSocket_Close(int id, int code, string reason);
    }
}
#endif
