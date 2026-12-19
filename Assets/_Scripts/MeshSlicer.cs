using System.Collections.Generic;
using UnityEngine;

public static class MeshSlicer
{
    private struct MeshData
    {
        public List<Vector3> vertices;
        public List<Vector3> normals;
        public List<Vector2> uvs;
        public List<List<int>> submeshTris;

        public MeshData(int submeshCount)
        {
            vertices = new List<Vector3>();
            normals = new List<Vector3>();
            uvs = new List<Vector2>();
            submeshTris = new List<List<int>>();
            for (int i = 0; i < submeshCount; i++)
                submeshTris.Add(new List<int>());
        }

        public int AddVertex(Vector3 v, Vector3 n, Vector2 uv)
        {
            vertices.Add(v);
            normals.Add(n);
            uvs.Add(uv);
            return vertices.Count - 1;
        }

        public Mesh ToMesh()
        {
            Mesh m = new Mesh();
            if (vertices.Count > 65535)
                m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            m.SetVertices(vertices);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.subMeshCount = submeshTris.Count;

            for (int i = 0; i < submeshTris.Count; i++)
                m.SetTriangles(submeshTris[i], i);

            m.RecalculateBounds();
            return m;
        }
    }

    public static bool Slice(GameObject target, Vector3 worldPlanePoint, Vector3 worldPlaneNormal)
    {
        if (!target.TryGetComponent<Sliceable>(out var sliceable) || !sliceable.canBeSliced)
            return false;

        Mesh sourceMesh = null;
        Material[] sourceMaterials = null;
        Transform meshTransform = target.transform;
        bool wasSkinned = false;

        // Prefer SkinnedMeshRenderer first (Mixamo rigged characters/zombies) so auxiliary VFX child MeshFilters never hijack the cut!
        SkinnedMeshRenderer[] smrs = target.GetComponentsInChildren<SkinnedMeshRenderer>();
        SkinnedMeshRenderer bestSmr = null;
        int bestVertCount = 0;
        for (int i = 0; i < smrs.Length; i++)
        {
            if (smrs[i] != null && smrs[i].enabled && smrs[i].sharedMesh != null && smrs[i].sharedMesh.vertexCount > bestVertCount)
            {
                bestSmr = smrs[i];
                bestVertCount = smrs[i].sharedMesh.vertexCount;
            }
        }

        if (bestSmr != null)
        {
            sourceMesh = new Mesh();
            bestSmr.BakeMesh(sourceMesh, true);
            sourceMaterials = bestSmr.sharedMaterials;
            meshTransform = bestSmr.transform;
            wasSkinned = true;
        }
        else
        {
            MeshFilter mf = target.GetComponentInChildren<MeshFilter>();
            MeshRenderer mr = mf != null ? mf.GetComponent<MeshRenderer>() : target.GetComponentInChildren<MeshRenderer>();
            if (mf != null && mr != null && mf.sharedMesh != null)
            {
                sourceMesh = mf.sharedMesh;
                sourceMaterials = mr.sharedMaterials;
                meshTransform = mf.transform;
            }
        }

        if (sourceMesh == null) return false;

        // Keep plane normal pointing generally upward so posData is always the upper piece
        if (Vector3.Dot(worldPlaneNormal, Vector3.up) < 0f)
            worldPlaneNormal = -worldPlaneNormal;

        Vector3 localPoint = meshTransform.InverseTransformPoint(worldPlanePoint);
        Vector3 localNormal = meshTransform.InverseTransformDirection(worldPlaneNormal).normalized;
        Plane cutPlane = new Plane(localNormal, localPoint);

        int subCount = sourceMesh.subMeshCount;
        MeshData posData = new MeshData(subCount);
        MeshData negData = new MeshData(subCount);

        Vector3[] verts = sourceMesh.vertices;
        Vector3[] norms = sourceMesh.normals;
        Vector2[] uvs = sourceMesh.uv;

        List<(Vector3 a, Vector3 b)> capEdges = new List<(Vector3, Vector3)>();

        for (int sub = 0; sub < subCount; sub++)
        {
            int[] tris = sourceMesh.GetTriangles(sub);
            for (int i = 0; i < tris.Length; i += 3)
            {
                int i0 = tris[i], i1 = tris[i + 1], i2 = tris[i + 2];
                Vector3 v0 = verts[i0], v1 = verts[i1], v2 = verts[i2];
                Vector3 n0 = norms.Length > i0 ? norms[i0] : Vector3.up;
                Vector3 n1 = norms.Length > i1 ? norms[i1] : Vector3.up;
                Vector3 n2 = norms.Length > i2 ? norms[i2] : Vector3.up;
                Vector2 uv0 = uvs.Length > i0 ? uvs[i0] : Vector2.zero;
                Vector2 uv1 = uvs.Length > i1 ? uvs[i1] : Vector2.zero;
                Vector2 uv2 = uvs.Length > i2 ? uvs[i2] : Vector2.zero;

                bool s0 = cutPlane.GetSide(v0);
                bool s1 = cutPlane.GetSide(v1);
                bool s2 = cutPlane.GetSide(v2);

                if (s0 && s1 && s2)
                {
                    AddOriginalTriangle(posData, sub, v0, v1, v2, n0, n1, n2, uv0, uv1, uv2);
                }
                else if (!s0 && !s1 && !s2)
                {
                    AddOriginalTriangle(negData, sub, v0, v1, v2, n0, n1, n2, uv0, uv1, uv2);
                }
                else
                {
                    SplitTriangle(
                        cutPlane, posData, negData, sub, capEdges,
                        v0, v1, v2, n0, n1, n2, uv0, uv1, uv2, s0, s1, s2
                    );
                }
            }
        }

        if (posData.vertices.Count == 0 || negData.vertices.Count == 0)
            return false;

        Material capMat = sliceable.crossSectionMaterial != null ? sliceable.crossSectionMaterial : sourceMaterials[0];
        Material[] finalMaterials = new Material[sourceMaterials.Length + 1];
        sourceMaterials.CopyTo(finalMaterials, 0);
        finalMaterials[finalMaterials.Length - 1] = capMat;

        BuildCapSubmesh(posData, capEdges, -localNormal);
        BuildCapSubmesh(negData, capEdges, localNormal);

        Vector3 spawnScale = wasSkinned ? Vector3.one : meshTransform.lossyScale;

        GameObject upperObj = CreateHalfObject(
            target.name + "_Upper", posData.ToMesh(), finalMaterials,
            meshTransform.position, meshTransform.rotation, spawnScale,
            target.layer, sliceable
        );

        GameObject lowerObj = CreateHalfObject(
            target.name + "_Lower", negData.ToMesh(), finalMaterials,
            meshTransform.position, meshTransform.rotation, spawnScale,
            target.layer, sliceable
        );

        sliceable.OnSliced(upperObj, lowerObj, worldPlaneNormal);
        Object.Destroy(target);
        return true;
    }

    private static void AddOriginalTriangle(
        MeshData data, int sub,
        Vector3 v0, Vector3 v1, Vector3 v2,
        Vector3 n0, Vector3 n1, Vector3 n2,
        Vector2 uv0, Vector2 uv1, Vector2 uv2)
    {
        int a = data.AddVertex(v0, n0, uv0);
        int b = data.AddVertex(v1, n1, uv1);
        int c = data.AddVertex(v2, n2, uv2);
        data.submeshTris[sub].Add(a);
        data.submeshTris[sub].Add(b);
        data.submeshTris[sub].Add(c);
    }

    private static void SplitTriangle(
        Plane plane, MeshData pos, MeshData neg, int sub, List<(Vector3, Vector3)> capEdges,
        Vector3 v0, Vector3 v1, Vector3 v2,
        Vector3 n0, Vector3 n1, Vector3 n2,
        Vector2 uv0, Vector2 uv1, Vector2 uv2,
        bool s0, bool s1, bool s2)
    {
        Vector3 vL, vA, vB, nL, nA, nB;
        Vector2 uvL, uvA, uvB;
        bool loneIsPos;

        if (s0 != s1 && s0 != s2)
        {
            vL = v0; vA = v1; vB = v2;
            nL = n0; nA = n1; nB = n2;
            uvL = uv0; uvA = uv1; uvB = uv2;
            loneIsPos = s0;
        }
        else if (s1 != s0 && s1 != s2)
        {
            vL = v1; vA = v2; vB = v0;
            nL = n1; nA = n2; nB = n0;
            uvL = uv1; uvA = uv2; uvB = uv0;
            loneIsPos = s1;
        }
        else
        {
            vL = v2; vA = v0; vB = v1;
            nL = n2; nA = n0; nB = n1;
            uvL = uv2; uvA = uv0; uvB = uv1;
            loneIsPos = s2;
        }

        float dL = plane.GetDistanceToPoint(vL);
        float dA = plane.GetDistanceToPoint(vA);
        float dB = plane.GetDistanceToPoint(vB);

        float tLA = dL / (dL - dA);
        float tLB = dL / (dL - dB);

        Vector3 iLA = Vector3.Lerp(vL, vA, tLA);
        Vector3 iLB = Vector3.Lerp(vL, vB, tLB);
        Vector3 niLA = Vector3.Slerp(nL, nA, tLA);
        Vector3 niLB = Vector3.Slerp(nL, nB, tLB);
        Vector2 uviLA = Vector2.Lerp(uvL, uvA, tLA);
        Vector2 uviLB = Vector2.Lerp(uvL, uvB, tLB);

        MeshData loneSide = loneIsPos ? pos : neg;
        MeshData pairSide = loneIsPos ? neg : pos;

        int l0 = loneSide.AddVertex(vL, nL, uvL);
        int l1 = loneSide.AddVertex(iLA, niLA, uviLA);
        int l2 = loneSide.AddVertex(iLB, niLB, uviLB);
        loneSide.submeshTris[sub].Add(l0);
        loneSide.submeshTris[sub].Add(l1);
        loneSide.submeshTris[sub].Add(l2);

        int pLA = pairSide.AddVertex(iLA, niLA, uviLA);
        int pA = pairSide.AddVertex(vA, nA, uvA);
        int pB = pairSide.AddVertex(vB, nB, uvB);
        int pLB = pairSide.AddVertex(iLB, niLB, uviLB);

        pairSide.submeshTris[sub].Add(pLA);
        pairSide.submeshTris[sub].Add(pA);
        pairSide.submeshTris[sub].Add(pB);

        pairSide.submeshTris[sub].Add(pLA);
        pairSide.submeshTris[sub].Add(pB);
        pairSide.submeshTris[sub].Add(pLB);

        capEdges.Add((iLA, iLB));
    }

    private static void BuildCapSubmesh(MeshData data, List<(Vector3 a, Vector3 b)> edges, Vector3 capNormal)
    {
        List<int> capTris = new List<int>();
        if (edges.Count == 0)
        {
            data.submeshTris.Add(capTris);
            return;
        }

        Vector3 centroid = Vector3.zero;
        for (int i = 0; i < edges.Count; i++)
            centroid += edges[i].a + edges[i].b;
        centroid /= (edges.Count * 2f);

        Vector3 tangent = Vector3.Cross(capNormal, Mathf.Abs(capNormal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 bitangent = Vector3.Cross(capNormal, tangent).normalized;

        int centerIdx = data.AddVertex(centroid, capNormal, new Vector2(0.5f, 0.5f));

        foreach (var edge in edges)
        {
            Vector2 uvA = new Vector2(Vector3.Dot(edge.a - centroid, tangent) + 0.5f, Vector3.Dot(edge.a - centroid, bitangent) + 0.5f);
            Vector2 uvB = new Vector2(Vector3.Dot(edge.b - centroid, tangent) + 0.5f, Vector3.Dot(edge.b - centroid, bitangent) + 0.5f);

            int idxA = data.AddVertex(edge.a, capNormal, uvA);
            int idxB = data.AddVertex(edge.b, capNormal, uvB);

            if (Vector3.Dot(Vector3.Cross(edge.a - centroid, edge.b - centroid), capNormal) >= 0f)
            {
                capTris.Add(centerIdx);
                capTris.Add(idxA);
                capTris.Add(idxB);
            }
            else
            {
                capTris.Add(centerIdx);
                capTris.Add(idxB);
                capTris.Add(idxA);
            }
        }

        data.submeshTris.Add(capTris);
    }

    private static GameObject CreateHalfObject(
        string objName, Mesh mesh, Material[] materials,
        Vector3 pos, Quaternion rot, Vector3 scale,
        int layer, Sliceable template)
    {
        GameObject piece = new GameObject(objName);
        piece.transform.SetPositionAndRotation(pos, rot);
        piece.transform.localScale = scale;
        piece.layer = layer;

        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        piece.AddComponent<MeshRenderer>().sharedMaterials = materials;

        if (mesh.vertexCount >= 4)
        {
            MeshCollider mc = piece.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = true;
        }

        Rigidbody rb = piece.AddComponent<Rigidbody>();
        rb.mass = 1.5f;
        rb.constraints = RigidbodyConstraints.FreezePositionZ;

        // Allow sliced pieces to be sliced again mid-air
        Sliceable childSliceable = piece.AddComponent<Sliceable>();
        childSliceable.canBeSliced = true;
        childSliceable.crossSectionMaterial = template.crossSectionMaterial;
        childSliceable.topHalfLiftSpeed = template.topHalfLiftSpeed * 0.7f;
        childSliceable.hangDuration = template.hangDuration * 0.7f;
        childSliceable.separationImpulse = template.separationImpulse * 0.7f;

        Object.Destroy(piece, 8f);
        return piece;
    }
}