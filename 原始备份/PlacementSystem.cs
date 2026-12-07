using UnityEngine;

/// <summary>
/// 放置系统：按 1 选小怪、2 选陷阱，鼠标左键点地面放置，消耗魔力。
/// </summary>
public class PlacementSystem : MonoBehaviour
{
    [Header("预制体")]
    public GameObject minionPrefab;
    public GameObject trapPrefab;

    [Header("价格")]
    public float minionCost = 15f;
    public float trapCost = 10f;

    [Header("地面检测")]
    public LayerMask groundMask = ~0;
    public float maxRayDistance = 200f;

    public int Selected { get; private set; } = 0; // 0=小怪, 1=陷阱

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) Selected = 0;
        if (Input.GetKeyDown(KeyCode.Alpha2)) Selected = 1;

        if (Input.GetMouseButtonDown(0) && GameManager.Ok)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, groundMask))
                TryPlace(hit.point);
        }
    }

    void TryPlace(Vector3 position)
    {
        bool isMinion = Selected == 0;
        GameObject prefab = isMinion ? minionPrefab : trapPrefab;
        float cost = isMinion ? minionCost : trapCost;

        if (prefab == null || ManaSystem.I == null) return;
        if (!ManaSystem.I.TrySpend(cost)) return;

        position.y = 0.6f;
        Instantiate(prefab, position, Quaternion.identity);
    }
}
