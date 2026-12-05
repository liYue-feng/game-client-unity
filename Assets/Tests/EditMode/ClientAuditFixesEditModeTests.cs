using System;
using Game.Network;
using Game.Protocol;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class ClientAuditFixesEditModeTests
    {
        [TearDown]
        public void TearDown()
        {
            MainThreadDispatcher.ResetStaticState();
        }

        [Test]
        public void ErrCode_DefinesPaymentUnavailableMatchingServer()
        {
            Assert.That(ErrCode.PaymentUnavailable, Is.EqualTo(60001));
        }

        [Test]
        public void MainThreadDispatcher_RejectsNullActionWithoutConsumingQueue()
        {
            var root = new GameObject("[DispatcherTestRoot]");
            try
            {
                var dispatcher = MainThreadDispatcher.Install(root.transform, 1);
                dispatcher.Initialize();

                Assert.That(MainThreadDispatcher.Enqueue(null), Is.False);
                Assert.That(MainThreadDispatcher.PendingCount, Is.EqualTo(0));

                var executed = false;
                Assert.That(MainThreadDispatcher.Enqueue(() => executed = true), Is.True);
                Assert.That(MainThreadDispatcher.PendingCount, Is.EqualTo(1));

                dispatcher.ProcessPending();
                Assert.That(executed, Is.True);
                Assert.That(MainThreadDispatcher.PendingCount, Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WebSocketTransport_AfterDispose_ThrowsObjectDisposedInsteadOfNullReference()
        {
            var transport = new WebSocketTransport("ws://127.0.0.1:18080/ws");
            transport.Dispose();

            Assert.DoesNotThrow(() => transport.Dispose());
            Assert.DoesNotThrow(() => transport.Close(1000, "closed"));
            Assert.Throws<ObjectDisposedException>(() => transport.ConnectAsync());
            Assert.Throws<ObjectDisposedException>(() => transport.Send(new byte[] { 1, 2, 3 }));
        }
    }
}
