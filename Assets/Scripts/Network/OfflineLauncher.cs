using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
/// <summary>
/// Tutorial 场景专用启动器。
/// 以 GameMode.Single 启动 Fusion，完全本地运行，无需 Photon API Key 或网络连接。
/// </summary>
public class OfflineLauncher : MonoBehaviour, INetworkRunnerCallbacks
{
    [SerializeField] NetworkPrefabRef networkRigPrefab;
    [SerializeField] Transform[] spawnPoints;

    NetworkRunner _runner;

    async void Start()
    {
        var go = new GameObject("NetworkRunner");
        _runner = go.AddComponent<NetworkRunner>();
        _runner.AddCallbacks(this);

        // Single 模式不传 Scene，Fusion 直接使用当前已加载的场景，避免 SceneManager 尝试重新加载
        var result = await _runner.StartGame(new StartGameArgs
        {
            GameMode = GameMode.Single,
        });

        if (!result.Ok)
            Debug.LogError($"[OfflineLauncher] StartGame 失败: {result.ShutdownReason}");
    }

    void OnDestroy()
    {
        if (_runner != null && _runner.IsRunning)
            _runner.Shutdown();
    }

    // ── INetworkRunnerCallbacks ────────────────────────────────────

    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        if (!runner.IsServer && !runner.LocalPlayer.Equals(player)) return;

        Vector3    pos = GetSpawnPosition();
        Quaternion rot = Quaternion.identity;

        var rig = runner.Spawn(networkRigPrefab, pos, rot, player);
        runner.SetPlayerObject(player, rig);
    }

    // ── 其余回调（空实现）─────────────────────────────────────────

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) { }
    public void OnShutdown(NetworkRunner runner, ShutdownReason reason)
        => Debug.Log($"[OfflineLauncher] Runner shutdown: {reason}");
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnInput(NetworkRunner runner, NetworkInput input) { }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }

    // ── 工具 ──────────────────────────────────────────────────────

    Vector3 GetSpawnPosition()
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
            return spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)].position;
        return Vector3.zero;
    }
}
