using System.Collections.Generic;
using UnityEngine;

namespace SabiNoHate
{
    /// <summary>攻撃の予告や弾など、遊んでいる間に出す単純な形。材質と形は使い回す。</summary>
    public static class Shapes
    {
        static readonly Dictionary<(Color, bool), Material> materials = new();
        static Mesh disc, ring, box, ball;

        /// <summary>厚みのない円(半径1)。地面の予告に使う。</summary>
        public static Mesh Disc => disc != null ? disc : disc = Build("円", 40, (a, v, t) =>
        {
            for (int i = 0; i < a; i++)
            {
                v.Add(Vector3.zero); v.Add(Around(i, a)); v.Add(Around(i + 1, a));
                t.AddRange(new[] { i * 3, i * 3 + 1, i * 3 + 2 });
            }
        });

        /// <summary>上下が開いた筒(半径1、高さ1)。衝撃波と嵐の壁に使う。</summary>
        public static Mesh Ring => ring != null ? ring : ring = Build("輪", 64, (a, v, t) =>
        {
            for (int i = 0; i < a; i++)
            {
                v.Add(Around(i, a)); v.Add(Around(i, a) + Vector3.up); v.Add(Around(i + 1, a) + Vector3.up); v.Add(Around(i + 1, a));
                t.AddRange(new[] { i * 4, i * 4 + 1, i * 4 + 2, i * 4, i * 4 + 2, i * 4 + 3 });
            }
        });

        public static Mesh Box => box != null ? box : box = Build("箱", 0, (_, v, t) =>
        {
            foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 u = new(n.y, n.z, n.x), w = Vector3.Cross(n, u);
                int s = v.Count;
                v.Add((n - u - w) * 0.5f); v.Add((n + u - w) * 0.5f); v.Add((n + u + w) * 0.5f); v.Add((n - u + w) * 0.5f);
                t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
        });

        /// <summary>半径1の、角ばった球。</summary>
        public static Mesh Ball => ball != null ? ball : ball = Build("球", 10, (a, v, t) =>
        {
            const int rows = 6;
            Vector3 P(int i, int j)
            {
                float up = Mathf.PI * j / rows;
                return Around(i, a) * Mathf.Sin(up) + Vector3.up * Mathf.Cos(up);
            }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < a; i++)
                {
                    int s = v.Count;
                    v.Add(P(i, j)); v.Add(P(i + 1, j)); v.Add(P(i + 1, j + 1)); v.Add(P(i, j + 1));
                    t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                }
        });

        static Vector3 Around(int i, int count) => new(Mathf.Sin(i * 2f * Mathf.PI / count), 0f, Mathf.Cos(i * 2f * Mathf.PI / count));

        static Mesh Build(string name, int count, System.Action<int, List<Vector3>, List<int>> fill)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            fill(count, vertices, triangles);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <param name="solid">true なら光る不透明、false なら半透明(不透明度は color.a)</param>
        public static Material Paint(Color color, bool solid)
        {
            if (materials.TryGetValue((color, solid), out var material) && material != null) return material;
            material = new Material(solid ? Catalog.Current.SolidMaterial : Catalog.Current.ClearMaterial);
            material.SetColor("_BaseColor", color);
            return materials[(color, solid)] = material;
        }

        public static Transform Spawn(string name, Mesh mesh, Material material, Vector3 position, Vector3 scale, Transform parent = null)
        {
            var shape = new GameObject(name).transform;
            if (parent != null) shape.SetParent(parent, false);
            shape.position = position;
            shape.localScale = scale;
            shape.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = shape.gameObject.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.receiveShadows = false;
            return shape;
        }
    }
}
