using System;

namespace Game.Network
{
    public sealed class SocketSessionGate
    {
        public bool IsDisposed { get; private set; }

        public bool IsAlive { get; private set; }

        public void ThrowIfDisposed(string objectName)
        {
            if (IsDisposed)
            {
                throw new ObjectDisposedException(objectName);
            }
        }

        public void MarkOpen()
        {
            if (!IsDisposed)
            {
                IsAlive = true;
            }
        }

        public void MarkClosed()
        {
            IsAlive = false;
        }

        public bool TryBeginDispose()
        {
            if (IsDisposed)
            {
                return false;
            }

            IsDisposed = true;
            IsAlive = false;
            return true;
        }
    }
}
