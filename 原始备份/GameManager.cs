using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 游戏状态：playing / win / lose，按 R 重开。
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager I;

    public string State { get; private set; } = "playing";

    public static bool Ok => I != null && I.State == "playing";

    void Awake() { I = this; }

    public void Win()
    {
        if (State != "playing") return;
        State = "win";
        Time.timeScale = 1f;
    }

    public void Lose()
    {
        if (State != "playing") return;
        State = "lose";
    }

    void Update()
    {
        if (State != "playing" && Input.GetKeyDown(KeyCode.R))
            Restart();
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
