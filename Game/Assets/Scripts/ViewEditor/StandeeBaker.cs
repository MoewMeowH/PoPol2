using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChessRogue.View.Editor
{
    /// <summary>
    /// ArtSource/standee/standee.py가 내놓은 그림과 외곽선을 판지 메시와 재질로 굽는다.
    /// 있던 에셋은 그 자리에서 바꾸므로 말 그림을 가리키는 곳은 고칠 것이 없다.
    /// </summary>
    public static class StandeeBaker
    {
        private const string Folder = "Assets/View/Standee/";

        // 말의 높이를 1로 본 판지 두께.
        private const float Thickness = 0.06f;

        [Serializable]
        private sealed class Outline
        {
            public float[] xy;
            public float[] uv;
            public int[] tri;
        }

        [MenuItem("ChessRogue/말 그림 굽기")]
        public static void Bake()
        {
            AssetDatabase.Refresh();
            foreach (string path in Directory.GetFiles(Folder, "*.json"))
            {
                string piece = Path.GetFileNameWithoutExtension(path);
                FillMesh(LoadMesh(piece), JsonUtility.FromJson<Outline>(File.ReadAllText(path)));
                SaveMaterial(piece);
                SaveMaterial(piece + "Enemy");
                Debug.Log($"말 그림을 구움: {piece}");
            }
            AssetDatabase.SaveAssets();
        }

        // 서브메시 0은 그림이 보이는 앞면, 1은 판지색 뒷면과 옆면이다.
        private static void FillMesh(Mesh mesh, Outline outline)
        {
            int count = outline.xy.Length / 2;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            foreach (float z in new[] { -Thickness / 2f, Thickness / 2f })
            {
                for (int i = 0; i < count; i++)
                {
                    vertices.Add(new Vector3(outline.xy[2 * i], outline.xy[2 * i + 1], z));
                    uv.Add(new Vector2(outline.uv[2 * i], outline.uv[2 * i + 1]));
                }
            }

            int[] triangles = outline.tri;
            var front = new List<int>();
            var cardboard = new List<int>();
            // 앞면이 카메라 쪽(-z)을 보게 감는다.
            Vector3 first = vertices[triangles[0]];
            bool flip = Vector3.Cross(vertices[triangles[1]] - first, vertices[triangles[2]] - first).z > 0f;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i];
                int b = triangles[flip ? i + 2 : i + 1];
                int c = triangles[flip ? i + 1 : i + 2];
                front.AddRange(new[] { a, b, c });
                cardboard.AddRange(new[] { a + count, c + count, b + count });
            }

            // 옆면은 모서리가 둥글게 번지지 않도록 꼭짓점을 따로 둔다.
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                int o = vertices.Count;
                vertices.AddRange(new[] { vertices[i], vertices[next], vertices[next + count], vertices[i + count] });
                uv.AddRange(new Vector2[4]);
                cardboard.AddRange(flip
                    ? new[] { o, o + 1, o + 2, o, o + 2, o + 3 }
                    : new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(front, 0);
            mesh.SetTriangles(cardboard, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }

        private static Mesh LoadMesh(string piece)
        {
            string path = Folder + piece + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, path);
            }
            return mesh;
        }

        private static void SaveMaterial(string art)
        {
            string path = Folder + art + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                return;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + art + ".png"));
            material.SetFloat("_Smoothness", 0.08f);
            AssetDatabase.CreateAsset(material, path);
        }
    }
}
