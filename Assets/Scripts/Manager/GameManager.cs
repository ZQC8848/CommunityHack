using Fusion;
using UnityEngine;

public enum GameState { Playing, GameOver }

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    [Networked, OnChangedRender(nameof(OnStateChanged))]
    public GameState State { get; set; }

    [Networked]
    public PlayerRef LoserPlayerRef { get; set; }

    [Networked]
    public float Countdown { get; set; }

    const float RestartDelay = 5f;

    public override void Spawned()
    {
        Instance = this;
        if (HasStateAuthority)
        {
            State    = GameState.Playing;
            Countdown = RestartDelay;
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority) return;

        if (State == GameState.Playing)
        {
            CheckForDeadPlayers();
        }
        else if (State == GameState.GameOver)
        {
            Countdown -= Runner.DeltaTime;
            if (Countdown <= 0f)
                RestartGame();
        }
    }

    public override void Render()
    {
        if (State == GameState.GameOver)
            UIManager.Instance?.UpdateCountdown(Countdown);
    }

    void CheckForDeadPlayers()
    {
        foreach (var p in FindObjectsByType<MyNetworkPlayer>(FindObjectsSortMode.None))
        {
            if (p.Object != null && !p.IsAlive)
            {
                LoserPlayerRef = p.Object.InputAuthority;
                Countdown      = RestartDelay;
                State          = GameState.GameOver;
                return;
            }
        }
    }

    void RestartGame()
    {
        foreach (var p in FindObjectsByType<MyNetworkPlayer>(FindObjectsSortMode.None))
        {
            if (p.Object != null)
                p.RpcResetHP();
        }
        State     = GameState.Playing;
        Countdown = RestartDelay;
    }

    void OnStateChanged()
    {
        if (State == GameState.GameOver)
        {
            bool isLoser = Runner != null && Runner.LocalPlayer == LoserPlayerRef;
            if (isLoser)
                UIManager.Instance?.ShowLose();
            else
                UIManager.Instance?.ShowWin();
        }
        else
        {
            UIManager.Instance?.HideAll();
        }
    }
}
