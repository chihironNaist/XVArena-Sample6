using System.Collections.Generic;
using UnityEngine;

namespace XVArena
{
    internal static class ArenaGeometry
    {
        private static readonly Vector3[] Corners = { new Vector3(-.5f,0,-.5f), new Vector3(-.5f,0,.5f), new Vector3(.5f,0,.5f), new Vector3(.5f,0,-.5f) };
        private static readonly Vector3 CrackOrigin = new Vector3(.04f,0,-.02f);

        public static Vector3 FragmentCenter(int index)
        { return (CrackOrigin+Corners[index]+Corners[(index+1)%4])/3; }

        public static Mesh Fragment(int index)
        {
            Vector3 center=FragmentCenter(index);
            var m=new Mesh { name="Arena fragment "+index };
            m.vertices=new[] { CrackOrigin-center,Corners[index]-center,Corners[(index+1)%4]-center };
            m.triangles=new[] { 0,1,2 }; m.RecalculateBounds(); return m;
        }

        public static Mesh Cracks(int stage)
        {
            var vertices=new List<Vector3>(); var triangles=new List<int>();
            float width=.016f+stage*.009f;
            for(int ray=0;ray<4;ray++)
            {
                Vector3 end=Corners[ray]*.94f;
                Vector3 side=Vector3.Cross(Vector3.up,(end-CrackOrigin).normalized);
                var points=new[] { CrackOrigin,Vector3.Lerp(CrackOrigin,end,.24f)+side*.045f,
                    Vector3.Lerp(CrackOrigin,end,.52f)-side*.035f,Vector3.Lerp(CrackOrigin,end,.76f)+side*.025f,end };
                int count=stage==0?1:stage==1?2:4;
                for(int s=0;s<count;s++) AddLine(vertices,triangles,points[s],points[s+1],width);
                if(stage>0) AddLine(vertices,triangles,points[1],points[1]+side*.15f,width*.65f);
            }
            var mesh=new Mesh { name="Arena cracks stage "+(stage+1) };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0); mesh.RecalculateBounds(); return mesh;
        }

        private static void AddLine(List<Vector3> vertices,List<int> triangles,Vector3 start,Vector3 end,float width)
        {
            Vector3 side=Vector3.Cross(Vector3.up,(end-start).normalized)*width*.5f;
            int i=vertices.Count;
            vertices.Add(start-side); vertices.Add(end-side); vertices.Add(end+side); vertices.Add(start+side);
            triangles.AddRange(new[] { i,i+1,i+2,i,i+2,i+3 });
        }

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
