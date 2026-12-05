using System;
using System.Collections.Generic;
using Game.Network;
using Game.Protocol;

namespace Game.Online
{
    /// <summary>
    /// 在线排行榜会话服务：通过现有在线连接请求 GetRank，展示服务器权威榜单。
    /// 客户端不再依赖 SubmitScore 上榜，所有榜单分数来源于服务器校验过的战斗结算。
    /// </summary>
    public sealed class RankSessionService : IDisposable
    {
        private const string DisconnectedError = "Network client is not connected.";
        private readonly NetworkClient _client;
        private uint _activeSeq;
        private int _attempt;
        private bool _disposed;

        public RankSessionService(NetworkClient client = null)
        {
            _client = client ?? NetworkClient.Instance;
        }

        public bool IsFetching => _activeSeq != 0;

        public bool FetchRank(
            int rankType,
            int start,
            int count,
            Action<IReadOnlyList<RankItem>> onSuccess,
            Action<string> onFailure)
        {
            if (_disposed)
            {
                onFailure?.Invoke("Rank service is disposed.");
                return false;
            }

            CancelActiveRequest();

            var attempt = ++_attempt;
            var requestReturned = false;
            GetRankResp synchronousResponse = null;
            string synchronousFailure = null;

            var request = new GetRankReq
            {
                RankType = Math.Max(1, rankType),
                Start = Math.Max(0, start),
                Count = Math.Max(1, count)
            };

            var sent = _client.Request<GetRankReq, GetRankResp>(
                MsgID.GetRankReq,
                MsgID.GetRankResp,
                request,
                response =>
                {
                    if (!requestReturned)
                    {
                        synchronousResponse = response;
                        return;
                    }

                    HandleSuccess(attempt, response, onSuccess);
                },
                reason =>
                {
                    if (!requestReturned)
                    {
                        synchronousFailure = reason;
                        return;
                    }

                    HandleFailure(attempt, reason, onFailure);
                },
                out var seq);

            requestReturned = true;
            if (!sent)
            {
                HandleFailure(attempt, synchronousFailure ?? DisconnectedError, onFailure);
                return false;
            }

            if (!_disposed && attempt == _attempt && synchronousResponse == null && synchronousFailure == null)
            {
                _activeSeq = seq;
            }

            if (synchronousResponse != null)
            {
                HandleSuccess(attempt, synchronousResponse, onSuccess);
            }
            else if (synchronousFailure != null)
            {
                HandleFailure(attempt, synchronousFailure, onFailure);
            }

            return true;
        }

        public void CancelActiveRequest()
        {
            var seq = _activeSeq;
            _activeSeq = 0;
            _attempt++;
            if (seq != 0)
            {
                _client.CancelRequest(seq);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CancelActiveRequest();
        }

        private void HandleSuccess(
            int attempt,
            GetRankResp response,
            Action<IReadOnlyList<RankItem>> onSuccess)
        {
            if (_disposed || attempt != _attempt)
            {
                return;
            }

            _activeSeq = 0;
            var list = new List<RankItem>();
            if (response?.Ranks != null)
            {
                for (var i = 0; i < response.Ranks.Count; i++)
                {
                    if (response.Ranks[i] != null)
                    {
                        list.Add(response.Ranks[i].Clone());
                    }
                }
            }

            onSuccess?.Invoke(list.AsReadOnly());
        }

        private void HandleFailure(int attempt, string reason, Action<string> onFailure)
        {
            if (_disposed || attempt != _attempt)
            {
                return;
            }

            _activeSeq = 0;
            onFailure?.Invoke(string.IsNullOrWhiteSpace(reason) ? "获取排行榜失败" : reason);
        }
    }
}
