using UnityEngine;

/// <summary>
/// 游戏状态：playing / win / lose，结束后按 R 重开。
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager I;

    public string State { get; private set; } = "menu";

    static bool skipMenuNextLoad;

    /// <summary>本局已用时间，胜负结算面板用。</summary>
    public float ElapsedTime { get; private set; }

    /// <summary>
    /// 是否可以继续游戏逻辑。
    /// 注意：场上没有 GameManager 时也返回 true，避免漏挂脚本导致整个游戏"停摆"却查不出原因。
    /// </summary>
    public static bool Ok => I == null || I.State == "playing";

    void Awake()
    {
        I = this;

        if (skipMenuNextLoad)
        {
            State = "playing";
            skipMenuNextLoad = false;
        }

        Time.timeScale = State == "playing" ? 1f : 0f;
    }

    /// <summary>彩蛋对决：暂停塔防玩法。</summary>
    public void EnterDuel()
    {
        if (State == "playing" || State == "menu")
        {
            State = "duel";
            Time.timeScale = 1f;
        }
    }

    /// <summary>彩蛋对决结束，回到塔防。</summary>
    public void ResumePlay()
    {
        if (State == "duel") State = "playing";
    }

    /// <summary>在开始画面上点了「开始游戏」。</summary>
    public void StartGame()
    {
        if (State != "menu") return;

        State = "playing";
        Time.timeScale = 1f;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void Update()
    {
        if (State == "playing")
        {
            ElapsedTime += Time.deltaTime;
            return;
        }

        if (State == "menu") return;

        if (InputCompat.GetKeyDown(KeyCode.R)) Restart();
        if (InputCompat.GetKeyDown(KeyCode.Escape)) QuitGame();
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void Win()
    {
        if (State != "playing") return;

        State = "win";
        Fx.Play(SfxId.Win);
    }

    public void Lose()
    {
        if (State != "playing") return;

        State = "lose";
        Fx.Play(SfxId.Lose);
        Fx.Shake(0.4f, 0.5f);
    }

    public void Restart()
    {
        skipMenuNextLoad = true;
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>隐藏彩蛋胜利后回到开始画面（重新加载场景，显示标题）。</summary>
    public void GoToTitle()
    {
        skipMenuNextLoad = false;
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }
}
