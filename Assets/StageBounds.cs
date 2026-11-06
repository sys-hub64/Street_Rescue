using UnityEngine;

// 무대 양 끝에 보이지 않는 벽을 세움.
// 이게 없으면 던지기/넉백으로 날아간 캐릭터가 땅 끝을 넘어 끝없이 떨어져서 게임이 끝나지 않음.
// 씬에 직접 붙여도 되고, 안 붙여도 MatchManager가 자동으로 만들어줌.
public class StageBounds : MonoBehaviour
{
    [Header("벽 위치")]
    [Tooltip("켜면 시작할 때 카메라 화면 양 끝에 맞춰 벽을 세움")]
    public bool useCameraEdges = true;
    [Tooltip("화면 끝에서 이만큼 안쪽에 벽을 세움 (캐릭터가 화면 밖으로 반쯤 나가지 않게)")]
    public float cameraInset = 0.3f;
    [Tooltip("useCameraEdges를 끄면 이 x 좌표를 그대로 씀")]
    public float leftX = -8.5f;
    public float rightX = 8.5f;

    [Header("벽 크기")]
    public float wallThickness = 1f;
    public float wallHeight = 40f;

    public float Left { get { return leftX; } }
    public float Right { get { return rightX; } }

    void Start()
    {
        Camera cam = Camera.main;
        float centerY = 0f;

        if (useCameraEdges && cam != null && cam.orthographic)
        {
            float halfWidth = cam.orthographicSize * cam.aspect;
            float camX = cam.transform.position.x;
            leftX = camX - halfWidth + cameraInset;
            rightX = camX + halfWidth - cameraInset;
            centerY = cam.transform.position.y;
        }

        // 마찰 0 재질 - 벽에 붙어서 점프하면 벽에 걸려 멈추는 문제 방지
        PhysicsMaterial2D slippery = new PhysicsMaterial2D("StageWall_NoFriction");
        slippery.friction = 0f;
        slippery.bounciness = 0f;

        CreateWall("Wall_Left", leftX - wallThickness * 0.5f, centerY, slippery);
        CreateWall("Wall_Right", rightX + wallThickness * 0.5f, centerY, slippery);
    }

    void CreateWall(string wallName, float x, float y, PhysicsMaterial2D mat)
    {
        GameObject wall = new GameObject(wallName);
        wall.transform.SetParent(transform, false);
        wall.transform.position = new Vector3(x, y, 0f);

        BoxCollider2D box = wall.AddComponent<BoxCollider2D>();
        box.size = new Vector2(wallThickness, wallHeight);
        box.sharedMaterial = mat;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(new Vector3(leftX, -20f, 0f), new Vector3(leftX, 20f, 0f));
        Gizmos.DrawLine(new Vector3(rightX, -20f, 0f), new Vector3(rightX, 20f, 0f));
    }
}
