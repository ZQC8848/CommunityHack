using Fusion.Sockets;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Fusion.Addons.ConnectionManagerAddon
{
    /**
     * 
     * Handles:
     * - connection launch (either with room name or matchmaking session properties)
     * - user representation spawn on connection
     **/
#if XRSHARED_CORE_ADDON_AVAILABLE
    public class ConnectionManager : MonoBehaviour, INetworkRunnerCallbacks, Fusion.XR.Shared.IUserSpawner
#else
    public class ConnectionManager : MonoBehaviour, INetworkRunnerCallbacks
#endif
    {
        [System.Flags]
        public enum ConnectionCriterias
        {
            RoomName = 1,
            SessionProperties = 2
        }

        [System.Serializable]
        public struct StringSessionProperty
        {
            public string propertyName;
            public string value;
        }

        [Header("Room configuration")]
        public GameMode gameMode = GameMode.Shared;
        public string roomName = "SampleFusion";
        public bool connectOnStart = true;
        public List<Transform> spawnPoints = new List<Transform>();
        [SerializeField] float spawnPointOffsetOnY = 0.5f;
        [SerializeField] float spawnOverlapCheckRadius = 0.8f;
        [SerializeField] private Transform localPlayer;
        [SerializeField] private bool enableSpawnDebugLogs = true;

        [Tooltip("Set it to 0 to use the DefaultPlayers value, from the Global NetworkProjectConfig (simulation section)")]
        public int playerCount = 0;

        [Header("Room selection criteria")]
        public ConnectionCriterias connectionCriterias = ConnectionCriterias.RoomName;
        [Tooltip("If connectionCriterias include SessionProperties, additionalSessionProperties (editable in the inspector) will be added to sessionProperties")]
        public List<StringSessionProperty> additionalSessionProperties = new List<StringSessionProperty>();
        public Dictionary<string, SessionProperty> sessionProperties;

        [Header("Fusion settings")]
        [Tooltip("Fusion runner. Automatically created if not set")]
        public NetworkRunner runner;
        public INetworkSceneManager sceneManager;

        [Header("Local user spawner")]
        public NetworkObject userPrefab;

        [Header("Scene settings")]
        public LoadSceneMode loadSceneMode = LoadSceneMode.Single;

        #region IUserSpawner
        public NetworkObject UserPrefab { 
            get => userPrefab;
            set => userPrefab = value;
        }
#endregion

        [Header("Event")]
        public UnityEvent onWillConnect = new UnityEvent();

        [Header("Info")]
        public List<StringSessionProperty> actualSessionProperties = new List<StringSessionProperty>();

        // Dictionary of spawned user prefabs, to store them on the server for host topology, and destroy them on disconnection (for shared topology, use Network Objects's "Destroy When State Authority Leaves" option)
        private Dictionary<PlayerRef, NetworkObject> _spawnedUsers = new Dictionary<PlayerRef, NetworkObject>();

        bool ShouldConnectWithRoomName => (connectionCriterias & ConnectionManager.ConnectionCriterias.RoomName) != 0;
        bool ShouldConnectWithSessionProperties => (connectionCriterias & ConnectionManager.ConnectionCriterias.SessionProperties) != 0;

        private void Awake()
        {
            // Check if a runner exist on the same game object
            if (runner == null) runner = GetComponent<NetworkRunner>();

            // Create the Fusion runner and let it know that we will be providing user input
            if (runner == null) runner = gameObject.AddComponent<NetworkRunner>();
            runner.ProvideInput = true;
        }

        private async void Start()
        {
            if (runner && new List<NetworkRunner>(GetComponentsInParent<NetworkRunner>()).Contains(runner) == false)
            {
                // The connectionManager is not in the hierarchy of the runner, so it has not been automatically subscribed to its callbacks
                runner.AddCallbacks(this);
            }
            // Launch the connection at start
            if (connectOnStart) await Connect();
        }

        Dictionary<string, SessionProperty> AllConnectionSessionProperties
        {
            get
            {
                var propDict = new Dictionary<string, SessionProperty>();
                actualSessionProperties = new List<StringSessionProperty>();
                if (sessionProperties != null)
                {
                    foreach (var prop in sessionProperties)
                    {
                        propDict.Add(prop.Key, prop.Value);
                        actualSessionProperties.Add(new StringSessionProperty { propertyName = prop.Key, value = prop.Value });
                    }
                }
                if (additionalSessionProperties != null)
                {
                    foreach (var additionalProperty in additionalSessionProperties)
                    {
                        propDict[additionalProperty.propertyName] = additionalProperty.value;
                        actualSessionProperties.Add(additionalProperty);
                    }

                }
                return propDict;
            }
        }

        public virtual NetworkSceneInfo CurrentSceneInfo()
        {
            var activeScene = SceneManager.GetActiveScene();
            SceneRef sceneRef = default;

            if (activeScene.buildIndex < 0 || activeScene.buildIndex >= SceneManager.sceneCountInBuildSettings)
            {
                Debug.LogError("Current scene is not part of the build settings");
            }
            else
            {
                sceneRef = SceneRef.FromIndex(activeScene.buildIndex);
            }

            var sceneInfo = new NetworkSceneInfo();
            if (sceneRef.IsValid)
            {
                sceneInfo.AddSceneRef(sceneRef, loadSceneMode);
            }
            return sceneInfo;
        }

        public async Task Connect()
        {
            // Create the scene manager if it does not exist
            if (sceneManager == null) sceneManager = gameObject.AddComponent<NetworkSceneManagerDefault>();
            if (onWillConnect != null) onWillConnect.Invoke();

            // Start or join (depends on gamemode) a session with a specific name
            var args = new StartGameArgs()
            {
                GameMode = gameMode,
                Scene = CurrentSceneInfo(),
                SceneManager = sceneManager
            };
            // Connection criteria
            if (ShouldConnectWithRoomName)
            {
                args.SessionName = roomName;
            }
            if (ShouldConnectWithSessionProperties)
            {
                args.SessionProperties = AllConnectionSessionProperties;
            }
            // Room details
            if (playerCount > 0)
            {
                args.PlayerCount = playerCount;
            }

            await runner.StartGame(args);

            string prop = "";
            if (runner.SessionInfo.Properties != null && runner.SessionInfo.Properties.Count > 0)
            {
                prop = "SessionProperties: ";
                foreach (var p in runner.SessionInfo.Properties) prop += $" ({p.Key}={p.Value.PropertyValue}) ";
            }
            Debug.Log($"Session info: Room name {runner.SessionInfo.Name}. Region: {runner.SessionInfo.Region}. {prop}");
            if ((connectionCriterias & ConnectionManager.ConnectionCriterias.RoomName) == 0)
            {
                roomName = runner.SessionInfo.Name;
            }
        }

#region Player spawn
        private void LogSpawnDebug(string message)
        {
            if (!enableSpawnDebugLogs)
            {
                return;
            }

            Debug.Log($"[SpawnDebug] {message}");
        }

        private void ApplyLocalPlayerSpawnPose(Vector3 position, Quaternion rotation)
        {
            if (localPlayer == null)
            {
                LogSpawnDebug("localPlayer is null. Skip local transform alignment.");
                return;
            }

            LogSpawnDebug($"ApplyLocalPlayerSpawnPose -> targetPos={position}, targetRot={rotation.eulerAngles}, target={localPlayer.name}");
            localPlayer.SetPositionAndRotation(position, rotation);
        }

        private bool IsSpawnPositionOccupied(NetworkRunner runnerInstance, Vector3 candidatePosition)
        {
            foreach (var player in runnerInstance.ActivePlayers)
            {
                NetworkObject playerObject = runnerInstance.GetPlayerObject(player);
                if (playerObject == null)
                {
                    continue;
                }

                float sqrDistance = (playerObject.transform.position - candidatePosition).sqrMagnitude;
                if (sqrDistance < spawnOverlapCheckRadius * spawnOverlapCheckRadius)
                {
                    LogSpawnDebug($"Occupied candidate {candidatePosition} by playerId={player.PlayerId}, object={playerObject.name}, sqrDistance={sqrDistance:F3}");
                    return true;
                }
            }

            LogSpawnDebug($"Free candidate {candidatePosition}");
            return false;
        }

        private void GetIndexedSpawnPose(int playerIndex, out Vector3 position, out Quaternion rotation, out int selectedSpawnPointIndex)
        {
            selectedSpawnPointIndex = playerIndex;
            var activePoints = new List<Transform>();
            foreach (var sp in spawnPoints)
                if (sp != null && sp.gameObject.activeInHierarchy) activePoints.Add(sp);

            if (activePoints.Count > 0 && playerIndex < activePoints.Count)
            {
                position = activePoints[playerIndex].position + Vector3.up * spawnPointOffsetOnY;
                rotation = activePoints[playerIndex].rotation;
            }
            else
            {
                position = transform.position + Vector3.up * spawnPointOffsetOnY;
                rotation = transform.rotation;
            }
            LogSpawnDebug($"GetIndexedSpawnPose -> playerIndex={playerIndex}, pos={position}");
        }

        private void GetSpawnPose(NetworkRunner runnerInstance, out Vector3 position, out Quaternion rotation, out int selectedSpawnPointIndex)
        {
            position = transform.position + Vector3.up * spawnPointOffsetOnY;
            rotation = transform.rotation;
            selectedSpawnPointIndex = -1;
            LogSpawnDebug($"GetSpawnPose start -> fallbackIndex={selectedSpawnPointIndex}, fallbackPos={position}, fallbackRot={rotation.eulerAngles}");

            if (spawnPoints == null || spawnPoints.Count == 0)
            {
                LogSpawnDebug("No spawnPoints configured. Using fallback transform pose.");
                return;
            }

            var validSpawnPoints = new List<Transform>();
            var validSpawnPointIndices = new List<int>();
            for (int i = 0; i < spawnPoints.Count; i++)
            {
                Transform spawnPoint = spawnPoints[i];
                if (spawnPoint != null && spawnPoint.gameObject.activeInHierarchy)
                {
                    validSpawnPoints.Add(spawnPoint);
                    validSpawnPointIndices.Add(i);
                }
            }

            if (validSpawnPoints.Count == 0)
            {
                LogSpawnDebug("All spawnPoints are null. Using fallback transform pose.");
                return;
            }

            LogSpawnDebug($"Valid spawnPoints count={validSpawnPoints.Count}");

            // Shuffle once, then pick the first non-occupied point.
            for (int i = 0; i < validSpawnPoints.Count; i++)
            {
                int randomIndex = UnityEngine.Random.Range(i, validSpawnPoints.Count);

                Transform tempPoint = validSpawnPoints[i];
                validSpawnPoints[i] = validSpawnPoints[randomIndex];
                validSpawnPoints[randomIndex] = tempPoint;

                int tempIndex = validSpawnPointIndices[i];
                validSpawnPointIndices[i] = validSpawnPointIndices[randomIndex];
                validSpawnPointIndices[randomIndex] = tempIndex;
            }

            for (int i = 0; i < validSpawnPoints.Count; i++)
            {
                Transform spawnPoint = validSpawnPoints[i];
                int spawnPointIndex = validSpawnPointIndices[i];
                Vector3 candidatePosition = spawnPoint.position + Vector3.up * spawnPointOffsetOnY;
                LogSpawnDebug($"Checking spawnPointIndex={spawnPointIndex}, name={spawnPoint.name}, pos={candidatePosition}, rot={spawnPoint.rotation.eulerAngles}");
                if (!IsSpawnPositionOccupied(runnerInstance, candidatePosition))
                {
                    selectedSpawnPointIndex = spawnPointIndex;
                    position = candidatePosition;
                    rotation = spawnPoint.rotation;
                    LogSpawnDebug($"Selected spawnPointIndex={selectedSpawnPointIndex}, name={spawnPoint.name}, finalPos={position}, finalRot={rotation.eulerAngles}");
                    return;
                }
            }

            // All points occupied: fallback to a random valid spawn point.
            int fallbackListIndex = UnityEngine.Random.Range(0, validSpawnPoints.Count);
            Transform fallbackPoint = validSpawnPoints[fallbackListIndex];
            selectedSpawnPointIndex = validSpawnPointIndices[fallbackListIndex];
            position = fallbackPoint.position + Vector3.up * spawnPointOffsetOnY;
            rotation = fallbackPoint.rotation;
            LogSpawnDebug($"All points occupied. Random fallback spawnPointIndex={selectedSpawnPointIndex}, name={fallbackPoint.name}, finalPos={position}, finalRot={rotation.eulerAngles}");
        }

        public void OnPlayerJoinedSharedMode(NetworkRunner runner, PlayerRef player)
        {
            if (player == runner.LocalPlayer && userPrefab != null)
            {
                LogSpawnDebug($"OnPlayerJoinedSharedMode local join -> playerId={player.PlayerId}");
                GetIndexedSpawnPose(player.PlayerId - 1, out var spawnPosition, out var spawnRotation, out var spawnPointIndex);

                // Align local rig first, then spawn network player at the same pose.
                ApplyLocalPlayerSpawnPose(spawnPosition, spawnRotation);

                LogSpawnDebug($"Spawn shared player -> spawnPointIndex={spawnPointIndex}, pos={spawnPosition}, rot={spawnRotation.eulerAngles}");
                // Spawn the user prefab for the local user
                runner.Spawn(userPrefab, position: spawnPosition, rotation: spawnRotation, player, (runner, obj) => {
                    Debug.Log($"[SpawnDebug] Shared spawn callback -> object={(obj != null ? obj.name : "null")}, spawnPointIndex={spawnPointIndex}");
                });
            }
        }

        public void OnPlayerJoinedHostMode(NetworkRunner runner, PlayerRef player)
        {
            // The user's prefab has to be spawned by the host
            if (runner.IsServer && userPrefab != null)
            {
                Debug.Log($"OnPlayerJoined. PlayerId: {player.PlayerId}");
                LogSpawnDebug($"OnPlayerJoinedHostMode -> playerId={player.PlayerId}, isLocal={(player == runner.LocalPlayer)}");
                GetIndexedSpawnPose(_spawnedUsers.Count, out var spawnPosition, out var spawnRotation, out var spawnPointIndex);

                if (player == runner.LocalPlayer)
                {
                    // Host local user also needs local rig alignment before spawn.
                    ApplyLocalPlayerSpawnPose(spawnPosition, spawnRotation);
                }

                LogSpawnDebug($"Spawn host player -> spawnPointIndex={spawnPointIndex}, pos={spawnPosition}, rot={spawnRotation.eulerAngles}");
                // We make sure to give the input authority to the connecting player for their user's object
                NetworkObject networkPlayerObject = runner.Spawn(userPrefab, position: spawnPosition, rotation: spawnRotation, inputAuthority: player, (runner, obj) => {
                    Debug.Log($"[SpawnDebug] Host spawn callback -> object={(obj != null ? obj.name : "null")}, spawnPointIndex={spawnPointIndex}");
                });

                // Keep track of the player avatars so we can remove it when they disconnect
                _spawnedUsers.Add(player, networkPlayerObject);
            }
        }

        // Despawn the user object upon disconnection
        public void OnPlayerLeftHostMode(NetworkRunner runner, PlayerRef player)
        {
            // Find and remove the players avatar (only the host would have stored the spawned game object)
            if (_spawnedUsers.TryGetValue(player, out NetworkObject networkObject))
            {
                runner.Despawn(networkObject);
                _spawnedUsers.Remove(player);
            }
        }

#endregion

#region INetworkRunnerCallbacks
        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (runner.Topology == Topologies.ClientServer)
            {
                OnPlayerJoinedHostMode(runner, player);
            }
            else
            {
                OnPlayerJoinedSharedMode(runner, player);
            }
        }
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) {
            if (runner.Topology == Topologies.ClientServer)
            {
                OnPlayerLeftHostMode(runner, player);
            }
        }
#endregion

#region INetworkRunnerCallbacks (debug log only)
        public void OnConnectedToServer(NetworkRunner runner) {
            Debug.Log("OnConnectedToServer");

        }
        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            Debug.Log("Shutdown: " + shutdownReason);
        }
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) {
            Debug.Log("OnDisconnectedFromServer: "+ reason);
        }
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) {
            Debug.Log("OnConnectFailed: " + reason);
        }
#endregion

#region Unused INetworkRunnerCallbacks 

        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey reliableKey, ArraySegment<byte> data){}
#if FUSION_2_1_OR_NEWER
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
#endif
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey reliableKey, float progress){}
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
#endregion
    }

}
