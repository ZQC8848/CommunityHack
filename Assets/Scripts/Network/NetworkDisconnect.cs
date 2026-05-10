using Fusion;
using UnityEngine;

public class NetworkDisconnect : MonoBehaviour
{
    public void Disconnect()
    {
        NetworkRunner runner = FindFirstObjectByType<NetworkRunner>();

        if (runner == null)
        {
            Debug.LogWarning("[NetworkDisconnect] 未找到 NetworkRunner，已不在服务器中。");
            return;
        }

        runner.Shutdown();
    }
}
