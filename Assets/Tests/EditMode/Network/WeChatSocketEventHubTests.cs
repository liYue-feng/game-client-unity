using System;
using System.Collections.Generic;
using Game.Network;
using NUnit.Framework;

namespace Game.Tests.EditMode.Network
{
    public sealed class WeChatSocketEventHubTests
    {
        private readonly List<int> _ids = new List<int>();

        [TearDown]
        public void TearDown()
        {
            foreach (var id in _ids)
            {
                WeChatSocketEventHub.Unregister(id);
            }

            _ids.Clear();
        }

        [Test]
        public void RegisterRejectsANullSink()
        {
            Assert.Throws<ArgumentNullException>(() => WeChatSocketEventHub.Register(null));
        }

        [Test]
        public void EventsReachOnlyTheRegisteredSink()
        {
            var first = new RecordingSink();
            var second = new RecordingSink();
            var firstId = Track(WeChatSocketEventHub.Register(first));
            Track(WeChatSocketEventHub.Register(second));

            WeChatSocketEventHub.PublishOpen(firstId);
            WeChatSocketEventHub.PublishMessage(firstId, new byte[] { 1, 2 });
            WeChatSocketEventHub.PublishClose(firstId, 1000, "done");
            WeChatSocketEventHub.PublishError(firstId, "boom");
            WeChatSocketEventHub.PublishMessage(firstId, null);

            Assert.That(first.Opened, Is.EqualTo(1));
            Assert.That(first.Messages, Is.EqualTo(2));
            Assert.That(first.LastPayload, Is.Empty);
            Assert.That(first.CloseCode, Is.EqualTo(1000));
            Assert.That(first.CloseReason, Is.EqualTo("done"));
            Assert.That(first.Error, Is.EqualTo("boom"));
            Assert.That(second.Opened, Is.EqualTo(0));
            Assert.That(second.Messages, Is.EqualTo(0));
        }

        [Test]
        public void UnregisterDropsLateEvents()
        {
            var sink = new RecordingSink();
            var id = Track(WeChatSocketEventHub.Register(sink));

            WeChatSocketEventHub.Unregister(id);
            WeChatSocketEventHub.PublishOpen(id);
            WeChatSocketEventHub.PublishMessage(id, new byte[] { 9 });
            WeChatSocketEventHub.PublishClose(id, 1006, "late");
            WeChatSocketEventHub.PublishError(id, "late");

            Assert.That(sink.Opened, Is.EqualTo(0));
            Assert.That(sink.Messages, Is.EqualTo(0));
            Assert.That(sink.CloseCode, Is.EqualTo(0));
            Assert.That(sink.Error, Is.Null);
        }

        private int Track(int id)
        {
            _ids.Add(id);
            return id;
        }

        private sealed class RecordingSink : IWeChatSocketSink
        {
            public int Opened { get; private set; }

            public int Messages { get; private set; }

            public byte[] LastPayload { get; private set; }

            public int CloseCode { get; private set; }

            public string CloseReason { get; private set; }

            public string Error { get; private set; }

            public void OnOpen()
            {
                Opened++;
            }

            public void OnMessage(byte[] payload)
            {
                Messages++;
                LastPayload = payload;
            }

            public void OnClose(int code, string reason)
            {
                CloseCode = code;
                CloseReason = reason;
            }

            public void OnError(string message)
            {
                Error = message;
            }
        }
    }
}
