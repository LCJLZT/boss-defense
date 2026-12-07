using UnityEngine;

/// <summary>
/// HUD：用 OnGUI 绘制，无需 Canvas，复制即可用。
/// </summary>
public class GameHUD : MonoBehaviour
{
    GUIStyle label;

    void EnsureStyle()
    {
        if (label != null) return;
        label = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };
    }

    void OnGUI()
    {
        EnsureStyle();

        GUILayout.BeginArea(new Rect(12, 12, 340, 320));

        if (ManaSystem.I != null)
            GUILayout.Label("魔力：" + Mathf.Floor(ManaSystem.I.Mana), label);

        if (WaveManager.I != null)
        {
            int total = WaveManager.I.waves.Count;
            int cur = Mathf.Clamp(WaveManager.I.currentWave + 1, 1, total);
            GUILayout.Label("波次：" + cur + " / " + total +
                            "    存活敌人：" + WaveManager.I.aliveCount, label);
        }

        if (Nest.I != null)
            GUILayout.Label("巢穴血量：" + Mathf.Ceil(Nest.I.Hp) + " / " + Nest.I.maxHp, label);

        GUILayout.Space(8);
        GUILayout.Label("[1] 召唤小怪 (15)   [2] 放陷阱 (10)", label);
        GUILayout.Label("左键点地面放置 · 击杀返还 5 魔力", label);

        if (GameManager.I != null && GameManager.I.State != "playing")
        {
            GUILayout.Space(14);
            GUILayout.Label(GameManager.I.State == "win" ? "★ 守住全部波次，胜利！" : "× 巢穴被攻破，失败", label);
            if (GUILayout.Button("重新开始（或按 R）", GUILayout.Height(34)))
                GameManager.I.Restart();
        }

        GUILayout.EndArea();
    }
}
