using System;
using Game.Network;
using NUnit.Framework;

namespace Game.Tests.EditMode.Network
{
    public sealed class SocketSessionGateTests
    {
        [Test]
        public void GateStartsClosedAndIgnoresOpenAfterDispose()
        {
            var gate = new SocketSessionGate();

            Assert.That(gate.IsAlive, Is.False);
            Assert.That(gate.IsDisposed, Is.False);

            gate.MarkOpen();
            Assert.That(gate.IsAlive, Is.True);

            gate.MarkClosed();
            Assert.That(gate.IsAlive, Is.False);

            Assert.That(gate.TryBeginDispose(), Is.True);
            Assert.That(gate.IsDisposed, Is.True);
            Assert.That(gate.TryBeginDispose(), Is.False);
            gate.MarkOpen();
            Assert.That(gate.IsAlive, Is.False);
            Assert.Throws<ObjectDisposedException>(() => gate.ThrowIfDisposed(nameof(SocketSessionGate)));
        }
    }
}
