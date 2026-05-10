using Fusion;
using Fusion.XR.Shared.Core;
using UnityEngine;

public class NetworkPlayerPrefabShowing : NetworkBehaviour
{
    [SerializeField] private GameObject[] playerPrefabAppearances; // index 0..N-1

    [Networked, OnChangedRender(nameof(OnAppearanceIndexChanged))]
    public int AppearanceIndex { get; set; }

    public override void Spawned()
    {
        base.Spawned();

        // State authority picks an index so every client receives the same value.
        if (HasStateAuthority)
        {
            AppearanceIndex = AllocateAppearanceIndex();
        }

        ApplyAppearance(AppearanceIndex);
    }

    private void OnAppearanceIndexChanged()
    {
        ApplyAppearance(AppearanceIndex);
    }

    private int AllocateAppearanceIndex()
    {
        if (playerPrefabAppearances == null || playerPrefabAppearances.Length == 0)
        {
            return 0;
        }

        // Randomly pick any configured appearance index.
        return Random.Range(0, playerPrefabAppearances.Length);
    }

    private void ApplyAppearance(int index)
    {
        if (playerPrefabAppearances == null || playerPrefabAppearances.Length == 0)
        {
            return;
        }

        int safeIndex = Mathf.Clamp(index, 0, playerPrefabAppearances.Length - 1);
        for (int i = 0; i < playerPrefabAppearances.Length; i++)
        {
            GameObject appearance = playerPrefabAppearances[i];
            if (appearance == null)
            {
                continue;
            }

            bool shouldBeActive = i == safeIndex;
            if (appearance.activeSelf != shouldBeActive)
            {
                appearance.SetActive(shouldBeActive);
            }
        }
    }

   
}
