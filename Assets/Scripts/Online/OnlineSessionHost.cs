using System;
using System.Collections.Generic;
using Game.Core;
using Game.Network;
using Game.Protocol;
using UnityEngine;

namespace Game.Online
{
    public sealed class OnlineSessionHost : MonoBehaviour, IGameService
    {
        private OnlineSessionCoordinator _coordinator;
        private OnlineConnectionAdapter _adapter;
        private LoginSessionService _loginService;
        private ArchiveSessionService _archiveService;
        private RankSessionService _rankService;
        private BattleSettlementCoordinator _battleSettlement;
        private OnlineSessionState _lastState = OnlineSessionState.Idle;
        private string _lastFailureReason;
        private string _lastNickname;
        private PlayerProgressState _lastProgress = PlayerProgressState.Empty;
        private bool _initialized;
        private bool _shutdown;

        public static OnlineSessionHost Instance { get; private set; }

        public string ServiceName => nameof(OnlineSessionHost);
        public OnlineSessionState State => _coordinator?.State ?? _lastState;
        public string FailureReason => _coordinator?.FailureReason ?? _lastFailureReason;
        public string Nickname => _coordinator?.Nickname ?? _lastNickname;
        public PlayerProgressState Progress => _coordinator?.Progress ?? _lastProgress;
        public PlayerArchive Archive => Progress.ToArchive();
        public IBattleSettlementGateway BattleSettlement =>
            (IBattleSettlementGateway)_battleSettlement ?? new OfflineBattleSettlementGateway();
        public bool IsOnlineReady => !_shutdown && _initialized && State == OnlineSessionState.Ready;

        public event Action<OnlineSessionState> StateChanged;
        public event Action ArchiveSaved;
        public event Action ArchiveReloaded;
        public event Action BattleArchiveApplied;

        public static OnlineSessionHost Install(
            Transform parent,
            NetworkClient client,
            NetworkConnectionControllerHost networkHost,
            GameRuntimeSettings settings,
            ILoginCodeProvider loginCodeProvider = null)
        {
            if (networkHost == null)
            {
                throw new ArgumentNullException(nameof(networkHost));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            var adapter = new OnlineConnectionAdapter(client, networkHost);
            try
            {
                var host = InstallCore(
                    parent,
                    client,
                    settings.ServerUrl,
                    adapter,
                    loginCodeProvider ?? LoginCodeProviderFactory.Create(settings));
                host._adapter = adapter;
                return host;
            }
            catch
            {
                adapter.Dispose();
                throw;
            }
        }

        internal static OnlineSessionHost Install(
            Transform parent,
            NetworkClient client,
            string serverUrl,
            IOnlineConnection connection,
            ILoginCodeProvider loginCodeProvider)
        {
            return InstallCore(parent, client, serverUrl, connection, loginCodeProvider);
        }

        public void Initialize()
        {
            if (_shutdown || _initialized)
            {
                return;
            }

            _initialized = true;
        }

        public void Shutdown()
        {
            if (_shutdown)
            {
                return;
            }

            _shutdown = true;
            CacheCoordinatorState();
            if (_coordinator != null)
            {
                _coordinator.StateChanged -= HandleStateChanged;
                _coordinator.ArchiveSaved -= HandleArchiveSaved;
                _coordinator.ArchiveReloaded -= HandleArchiveReloaded;
                _coordinator.Dispose();
                _lastState = OnlineSessionState.Stopped;
                _coordinator = null;
            }

            _adapter?.Dispose();
            _adapter = null;
            _battleSettlement?.Dispose();
            _battleSettlement = null;
            _rankService?.Dispose();
            _rankService = null;
            _loginService?.Dispose();
            _loginService = null;
            _archiveService?.Dispose();
            _archiveService = null;
            _initialized = false;
            StateChanged = null;
            ArchiveSaved = null;
            ArchiveReloaded = null;
            BattleArchiveApplied = null;

            if (ReferenceEquals(Instance, this))
            {
                Instance = null;
            }
        }

        public void StartSession()
        {
            if (!_shutdown && _initialized)
            {
                _coordinator?.Start();
            }
        }

        public void Retry()
        {
            if (!_shutdown && _initialized)
            {
                _coordinator?.Retry();
            }
        }

        public bool SaveArchive(PlayerArchive archive = null)
        {
            return !_shutdown && _initialized && (_coordinator?.SaveArchive(archive) ?? false);
        }

        public bool ReloadArchive()
        {
            return !_shutdown && _initialized && (_coordinator?.ReloadArchive() ?? false);
        }

        public bool FetchRank(
            int rankType,
            int start,
            int count,
            Action<IReadOnlyList<RankItem>> onSuccess,
            Action<string> onFailure)
        {
            if (!IsOnlineReady || _rankService == null)
            {
                onFailure?.Invoke("需要联网");
                return false;
            }

            return _rankService.FetchRank(rankType, start, count, onSuccess, onFailure);
        }

        public void CancelActiveRankRequest()
        {
            _rankService?.CancelActiveRequest();
        }

        public void ConfigureSettlementContextProvider(IBattleSettlementContextProvider contextProvider)
        {
            _battleSettlement?.SetContextProvider(contextProvider);
        }

        public void ConfigureClientArchiveMerger(Func<PlayerArchive, PlayerArchive> merger)
        {
            _battleSettlement?.SetArchiveSavePreparer(merger);
        }

        public static void ResetStaticState()
        {
            Instance = null;
        }

        private static OnlineSessionHost InstallCore(
            Transform parent,
            NetworkClient client,
            string serverUrl,
            IOnlineConnection connection,
            ILoginCodeProvider loginCodeProvider)
        {
            if (parent == null)
            {
                throw new ArgumentNullException(nameof(parent));
            }

            if (client == null)
            {
                throw new ArgumentNullException(nameof(client));
            }

            if (connection == null)
            {
                throw new ArgumentNullException(nameof(connection));
            }

            if (loginCodeProvider == null)
            {
                throw new ArgumentNullException(nameof(loginCodeProvider));
            }

            if (Instance != null)
            {
                throw new InvalidOperationException("OnlineSessionHost is already installed.");
            }

            var serviceObject = new GameObject("[OnlineSessionHost]");
            serviceObject.transform.SetParent(parent, false);
            var host = serviceObject.AddComponent<OnlineSessionHost>();
            try
            {
                host._loginService = new LoginSessionService(client);
                host._archiveService = new ArchiveSessionService(client);
                host._rankService = new RankSessionService(client);
                host._coordinator = new OnlineSessionCoordinator(
                    connection,
                    loginCodeProvider,
                    host._loginService,
                    host._archiveService,
                    client,
                    serverUrl);
                host._coordinator.StateChanged += host.HandleStateChanged;
                host._coordinator.ArchiveSaved += host.HandleArchiveSaved;
                host._coordinator.ArchiveReloaded += host.HandleArchiveReloaded;
                host._battleSettlement = new BattleSettlementCoordinator(
                    client,
                    host._archiveService,
                    host.ApplyBattleArchive,
                    host.RecoverBattleSession);
                host._battleSettlement.SetSessionState(host._coordinator.State, host._coordinator.Generation);
                Instance = host;
                return host;
            }
            catch
            {
                host._battleSettlement?.Dispose();
                if (host._coordinator != null)
                {
                    host._coordinator.StateChanged -= host.HandleStateChanged;
                    host._coordinator.ArchiveSaved -= host.HandleArchiveSaved;
                    host._coordinator.ArchiveReloaded -= host.HandleArchiveReloaded;
                    host._coordinator.Dispose();
                }
                host._rankService?.Dispose();
                host._archiveService?.Dispose();
                host._loginService?.Dispose();
                UnityEngine.Object.DestroyImmediate(serviceObject);
                throw;
            }
        }

        private void CacheCoordinatorState()
        {
            if (_coordinator == null)
            {
                return;
            }

            _lastState = _coordinator.State;
            _lastFailureReason = _coordinator.FailureReason;
            _lastNickname = _coordinator.Nickname;
            _lastProgress = _coordinator.Progress;
        }

        private void HandleStateChanged(OnlineSessionState state)
        {
            _lastState = state;
            _lastFailureReason = _coordinator?.FailureReason;
            _lastNickname = _coordinator?.Nickname;
            _lastProgress = _coordinator?.Progress ?? _lastProgress;
            _battleSettlement?.SetSessionState(state, _coordinator?.Generation ?? 0);
            StateChanged?.Invoke(state);
        }

        private void HandleArchiveSaved()
        {
            _lastProgress = _coordinator?.Progress ?? _lastProgress;
            PublishArchiveSaved();
        }

        private void HandleArchiveReloaded()
        {
            _lastProgress = _coordinator?.Progress ?? _lastProgress;
            PublishArchiveReloaded();
        }

        private void ApplyBattleArchive(PlayerArchive archive)
        {
            _coordinator?.ApplyPersistedArchive(archive);
            _lastProgress = _coordinator?.Progress ?? _lastProgress;
            try
            {
                BattleArchiveApplied?.Invoke();
            }
            finally
            {
                PublishArchiveSaved();
            }
        }

        private bool RecoverBattleSession()
        {
            if (_shutdown || _coordinator == null || _coordinator.State != OnlineSessionState.Failed)
            {
                return false;
            }

            _coordinator.Retry();
            return _coordinator.State != OnlineSessionState.Failed &&
                   _coordinator.State != OnlineSessionState.Stopped;
        }

        private void PublishArchiveSaved()
        {
            var observers = ArchiveSaved;
            if (observers == null)
            {
                return;
            }

            foreach (Action observer in observers.GetInvocationList())
            {
                try
                {
                    observer();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        private void PublishArchiveReloaded()
        {
            var observers = ArchiveReloaded;
            if (observers == null)
            {
                return;
            }

            foreach (Action observer in observers.GetInvocationList())
            {
                try
                {
                    observer();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        private void OnDestroy()
        {
            Shutdown();
        }
    }
}
