using System.Collections.Generic;
using UnityEngine;

namespace XVArena
{
    internal static class ArenaGeometry
    {
        public static Mesh Quad()
        {
            var m = new Mesh { name = "Arena quad XZ" };
            m.vertices = new[] { new Vector3(-.5f,0,-.5f), new Vector3(-.5f,0,.5f), new Vector3(.5f,0,.5f), new Vector3(.5f,0,-.5f) };
            m.triangles = new[] { 0,1,2,0,2,3 }; m.RecalculateBounds(); return m;
        }

        public static Mesh Ring(float inner, int segments)
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                vertices.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .5f);
                vertices.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .5f * inner);
                if (i == segments) continue;
                int j = i * 2;
                triangles.AddRange(new[] { j,j+2,j+1,j+1,j+2,j+3 });
            }
            var m = new Mesh { name = "Arena ring" }; m.SetVertices(vertices); m.SetTriangles(triangles,0); m.RecalculateBounds(); return m;
        }

        public static Mesh Diamond()
        {
            var m = new Mesh { name = "Arena crystal" };
            m.vertices = new[] { new Vector3(0,0,.5f), new Vector3(.34f,0,0), new Vector3(0,0,-.5f), new Vector3(-.34f,0,0) };
            m.triangles = new[] {0,1,2,0,2,3}; m.RecalculateBounds(); return m;
        }

        public static MeshRenderer Make(string name, Transform parent, Mesh mesh, Material material,
            Vector3 position, Vector3 scale)
        {
            GameObject go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false; return renderer;
        }

        public static void Tint(Renderer renderer, Color color, MaterialPropertyBlock block)
        { block.SetColor("_Color", color); renderer.SetPropertyBlock(block); }
    }
}
