using System;
using System.Collections.Generic;

namespace Game.Network
{
    public interface IWeChatSocketSink
    {
        void OnOpen();

        void OnMessage(byte[] payload);

        void OnClose(int code, string reason);

        void OnError(string message);
    }

    public static class WeChatSocketEventHub
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<int, IWeChatSocketSink> Sinks = new Dictionary<int, IWeChatSocketSink>();
        private static int _nextId;

        public static int Register(IWeChatSocketSink sink)
        {
            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            lock (Gate)
            {
                var id = ++_nextId;
                Sinks[id] = sink;
                return id;
            }
        }

        public static void Unregister(int id)
        {
            lock (Gate)
            {
                Sinks.Remove(id);
            }
        }

        public static void PublishOpen(int id)
        {
            Dispatch(id, sink => sink.OnOpen());
        }

        public static void PublishMessage(int id, byte[] payload)
        {
            var copy = payload ?? Array.Empty<byte>();
            Dispatch(id, sink => sink.OnMessage(copy));
        }

        public static void PublishClose(int id, int code, string reason)
        {
            Dispatch(id, sink => sink.OnClose(code, reason));
        }

        public static void PublishError(int id, string message)
        {
            Dispatch(id, sink => sink.OnError(message));
        }

        private static void Dispatch(int id, Action<IWeChatSocketSink> action)
        {
            IWeChatSocketSink sink;
            lock (Gate)
            {
                if (!Sinks.TryGetValue(id, out sink))
                {
                    return;
                }
            }

            action(sink);
        }
    }
}
