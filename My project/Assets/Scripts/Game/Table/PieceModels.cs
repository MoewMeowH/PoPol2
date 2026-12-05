using ChessRogue.Core;
using UnityEngine;

// 편마다 말에 입힐 머티리얼 묶음. 모델 머티리얼 슬롯 이름(Body · Trim · Accent · Eye)과 짝이다.
public class PieceSkin
{
    public Material Body;
    public Material Trim;
    public Material Accent;
    public Material Eye;
}

// 말 모델: Blender로 만든 FBX가 있으면 그것을, 없는 종류는 기본 도형을 조합해 실루엣이 다르게 만든다
public static class PieceModels
{
    // 모델 높이 1 기준 → 판 위 크기 (화면을 보며 조절)
    private const float KnightScale = 0.85f;

    private static GameObject s_Knight;

    public static GameObject Build(PieceKind kind, Side side, PieceSkin skin, Transform parent)
    {
        var root = new GameObject($"{side}_{kind}");
        root.transform.SetParent(parent, false);
        Material mat = skin.Body;

        if (kind == PieceKind.Knight)
        {
            if (!s_Knight)
                s_Knight = Resources.Load<GameObject>("Art/Pieces/piece_knight");
            Model(root, s_Knight, skin, KnightScale);
            if (side == Side.Black)
                root.transform.localRotation = Quaternion.Euler(0, 180, 0);
            return root;
        }

        // 받침 (모든 말 공통)
        Part(root, PrimitiveType.Cylinder, mat, new Vector3(0, 0.04f, 0), new Vector3(0.62f, 0.04f, 0.62f));

        switch (kind)
        {
            case PieceKind.Pawn:
                Part(root, PrimitiveType.Cylinder, mat, new Vector3(0, 0.2f, 0), new Vector3(0.3f, 0.14f, 0.3f));
                Part(root, PrimitiveType.Sphere, mat, new Vector3(0, 0.46f, 0), new Vector3(0.32f, 0.32f, 0.32f));
                break;

            case PieceKind.Rook:
                Part(root, PrimitiveType.Cylinder, mat, new Vector3(0, 0.3f, 0), new Vector3(0.44f, 0.24f, 0.44f));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    Part(root, PrimitiveType.Cube, mat, new Vector3(Mathf.Cos(a) * 0.15f, 0.6f, Mathf.Sin(a) * 0.15f), new Vector3(0.12f, 0.14f, 0.12f));
                }

                break;

            case PieceKind.Bishop:
                Part(root, PrimitiveType.Capsule, mat, new Vector3(0, 0.42f, 0), new Vector3(0.34f, 0.32f, 0.34f));
                Part(root, PrimitiveType.Sphere, mat, new Vector3(0, 0.82f, 0), new Vector3(0.12f, 0.12f, 0.12f));
                break;

            case PieceKind.Queen:
                Part(root, PrimitiveType.Cylinder, mat, new Vector3(0, 0.36f, 0), new Vector3(0.38f, 0.3f, 0.38f));
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.PI * 0.4f;
                    Part(root, PrimitiveType.Sphere, mat, new Vector3(Mathf.Cos(a) * 0.15f, 0.72f, Mathf.Sin(a) * 0.15f), new Vector3(0.1f, 0.1f, 0.1f));
                }

                Part(root, PrimitiveType.Sphere, mat, new Vector3(0, 0.8f, 0), new Vector3(0.16f, 0.16f, 0.16f));
                break;

            case PieceKind.King:
                Part(root, PrimitiveType.Cylinder, mat, new Vector3(0, 0.4f, 0), new Vector3(0.4f, 0.34f, 0.4f));
                Part(root, PrimitiveType.Cube, mat, new Vector3(0, 0.92f, 0), new Vector3(0.07f, 0.26f, 0.07f));
                Part(root, PrimitiveType.Cube, mat, new Vector3(0, 0.96f, 0), new Vector3(0.2f, 0.07f, 0.07f));
                break;

            case PieceKind.Wazir:
                // 룩 가족: 네모난 몸통
                Part(root, PrimitiveType.Cube, mat, new Vector3(0, 0.26f, 0), new Vector3(0.36f, 0.36f, 0.36f));
                Part(root, PrimitiveType.Cube, mat, new Vector3(0, 0.52f, 0), new Vector3(0.18f, 0.16f, 0.18f), new Vector3(0, 45, 0));
                break;

            case PieceKind.Nightrider:
                // 나이트 가족: 머리가 둘
                Part(root, PrimitiveType.Cylinder, mat, new Vector3(0, 0.24f, 0), new Vector3(0.38f, 0.18f, 0.38f));
                Part(root, PrimitiveType.Cube, mat, new Vector3(-0.08f, 0.6f, 0.05f), new Vector3(0.16f, 0.46f, 0.26f), new Vector3(-20, 0, 12));
                Part(root, PrimitiveType.Cube, mat, new Vector3(0.08f, 0.6f, 0.05f), new Vector3(0.16f, 0.46f, 0.26f), new Vector3(-20, 0, -12));
                break;
        }

        // 흑 말은 백 쪽을 본다
        if (side == Side.Black)
            root.transform.localRotation = Quaternion.Euler(0, 180, 0);

        return root;
    }

    // FBX 모델을 붙이고 슬롯 이름에 맞춰 편 머티리얼로 바꾼다
    private static void Model(GameObject root, GameObject prefab, PieceSkin skin, float scale)
    {
        GameObject go = Object.Instantiate(prefab, root.transform, false);
        go.transform.localScale = Vector3.one * scale;
        var r = go.GetComponentInChildren<Renderer>();
        Material[] mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            mats[i] = mats[i].name switch
            {
                "Trim" => skin.Trim,
                "Accent" => skin.Accent,
                "Eye" => skin.Eye,
                _ => skin.Body,
            };
        }

        r.sharedMaterials = mats;
    }

    public static GameObject Part(GameObject root, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        // 클릭은 칸만 받는다
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }
}
