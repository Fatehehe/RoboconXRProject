using System.Collections.Generic;
using UnityEngine;

namespace RoboconXR.WristUI
{
    /// <summary>
    /// Builds clean 3D extruded ring wedges, discs, and indicator needles facing -Z (toward the viewer).
    /// Angle 0 deg points straight up (+Y), positive angles sweep clockwise toward +X.
    /// </summary>
    public static class RadialMeshUtility
    {
        /// <summary>
        /// Generates an extruded circular arc wedge between <paramref name="innerRadius"/> and <paramref name="outerRadius"/>.
        /// </summary>
        public static Mesh CreateArcRingMesh(
            float innerRadius,
            float outerRadius,
            float startAngleDeg,
            float sweepAngleDeg,
            float depth = 0.004f,
            int segments = 24,
            string meshName = "RadialArcWedge")
        {
            segments = Mathf.Max(2, segments);
            float halfD = Mathf.Max(0.0005f, depth * 0.5f);

            var vertices = new List<Vector3>((segments + 1) * 8);
            var normals = new List<Vector3>((segments + 1) * 8);
            var uvs = new List<Vector2>((segments + 1) * 8);
            var triangles = new List<int>(segments * 24 + 12);

            float startRad = startAngleDeg * Mathf.Deg2Rad;
            float sweepRad = sweepAngleDeg * Mathf.Deg2Rad;

            // Front (-Z) and back (+Z) faces
            AddArcFace(vertices, normals, uvs, triangles, innerRadius, outerRadius, startRad, sweepRad, -halfD, Vector3.back, false, segments);
            AddArcFace(vertices, normals, uvs, triangles, innerRadius, outerRadius, startRad, sweepRad, halfD, Vector3.forward, true, segments);

            // Outer rim and inner rim
            AddArcRim(vertices, normals, uvs, triangles, outerRadius, startRad, sweepRad, halfD, true, segments);
            AddArcRim(vertices, normals, uvs, triangles, innerRadius, startRad, sweepRad, halfD, false, segments);

            // Start & end side caps (only when not a closed 360 ring)
            if (Mathf.Abs(sweepAngleDeg) < 359.5f)
            {
                AddSideCap(vertices, normals, uvs, triangles, innerRadius, outerRadius, startRad, halfD, flip: sweepAngleDeg < 0f);
                AddSideCap(vertices, normals, uvs, triangles, innerRadius, outerRadius, startRad + sweepRad, halfD, flip: sweepAngleDeg >= 0f);
            }

            return FinalizeMesh(meshName, vertices, normals, uvs, triangles);
        }

        /// <summary>
        /// Generates a closed circular ring or thin disc facing -Z.
        /// </summary>
        public static Mesh CreateRingMesh(
            float innerRadius,
            float outerRadius,
            float depth = 0.003f,
            int segments = 48,
            string meshName = "RadialRing")
        {
            return CreateArcRingMesh(innerRadius, outerRadius, 0f, 360f, depth, segments, meshName);
        }

        /// <summary>
        /// Generates a sleek tapered radial pointer wedge pointing toward +Y (0 deg).
        /// </summary>
        public static Mesh CreatePointerNeedleMesh(
            float innerRadius,
            float outerRadius,
            float innerHalfWidth,
            float outerHalfWidth,
            float depth = 0.005f,
            string meshName = "RadialPointerNeedle")
        {
            float halfD = Mathf.Max(0.0005f, depth * 0.5f);
            Vector3 p0 = new Vector3(-innerHalfWidth, innerRadius, 0f);
            Vector3 p1 = new Vector3(-outerHalfWidth, outerRadius, 0f);
            Vector3 p2 = new Vector3(outerHalfWidth, outerRadius, 0f);
            Vector3 p3 = new Vector3(innerHalfWidth, innerRadius, 0f);

            var vertices = new List<Vector3>(24);
            var normals = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var triangles = new List<int>(36);

            // Front (-Z) and back (+Z)
            AddQuad(vertices, normals, uvs, triangles,
                p0 + Vector3.back * halfD,
                p1 + Vector3.back * halfD,
                p2 + Vector3.back * halfD,
                p3 + Vector3.back * halfD,
                Vector3.back);

            AddQuad(vertices, normals, uvs, triangles,
                p3 + Vector3.forward * halfD,
                p2 + Vector3.forward * halfD,
                p1 + Vector3.forward * halfD,
                p0 + Vector3.forward * halfD,
                Vector3.forward);

            // Perimeter walls
            AddWallQuad(vertices, normals, uvs, triangles, p0, p1, halfD);
            AddWallQuad(vertices, normals, uvs, triangles, p1, p2, halfD);
            AddWallQuad(vertices, normals, uvs, triangles, p2, p3, halfD);
            AddWallQuad(vertices, normals, uvs, triangles, p3, p0, halfD);

            return FinalizeMesh(meshName, vertices, normals, uvs, triangles);
        }

        private static void AddArcFace(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles,
            float innerRadius,
            float outerRadius,
            float startRad,
            float sweepRad,
            float zOffset,
            Vector3 normal,
            bool reverseWinding,
            int segments)
        {
            int baseIdx = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float angle = startRad + sweepRad * t;
                float sin = Mathf.Sin(angle);
                float cos = Mathf.Cos(angle);

                vertices.Add(new Vector3(innerRadius * sin, innerRadius * cos, zOffset));
                vertices.Add(new Vector3(outerRadius * sin, outerRadius * cos, zOffset));
                normals.Add(normal);
                normals.Add(normal);
                uvs.Add(new Vector2(t, 0f));
                uvs.Add(new Vector2(t, 1f));
            }

            bool flip = reverseWinding ^ (sweepRad < 0f);
            for (int i = 0; i < segments; i++)
            {
                int i0 = baseIdx + i * 2;
                int o0 = i0 + 1;
                int i1 = i0 + 2;
                int o1 = i0 + 3;

                if (!flip)
                {
                    triangles.Add(i0); triangles.Add(o0); triangles.Add(o1);
                    triangles.Add(i0); triangles.Add(o1); triangles.Add(i1);
                }
                else
                {
                    triangles.Add(i0); triangles.Add(o1); triangles.Add(o0);
                    triangles.Add(i0); triangles.Add(i1); triangles.Add(o1);
                }
            }
        }

        private static void AddArcRim(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles,
            float radius,
            float startRad,
            float sweepRad,
            float halfD,
            bool outward,
            int segments)
        {
            int baseIdx = vertices.Count;
            float sign = outward ? 1f : -1f;

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float angle = startRad + sweepRad * t;
                float sin = Mathf.Sin(angle);
                float cos = Mathf.Cos(angle);

                Vector3 n = new Vector3(sin * sign, cos * sign, 0f);
                vertices.Add(new Vector3(radius * sin, radius * cos, -halfD));
                vertices.Add(new Vector3(radius * sin, radius * cos, halfD));
                normals.Add(n);
                normals.Add(n);
                uvs.Add(new Vector2(t, 0f));
                uvs.Add(new Vector2(t, 1f));
            }

            bool flip = !outward ^ (sweepRad < 0f);
            for (int i = 0; i < segments; i++)
            {
                int f0 = baseIdx + i * 2;
                int b0 = f0 + 1;
                int f1 = f0 + 2;
                int b1 = f0 + 3;

                if (!flip)
                {
                    triangles.Add(f0); triangles.Add(b0); triangles.Add(b1);
                    triangles.Add(f0); triangles.Add(b1); triangles.Add(f1);
                }
                else
                {
                    triangles.Add(f0); triangles.Add(b1); triangles.Add(b0);
                    triangles.Add(f0); triangles.Add(f1); triangles.Add(b1);
                }
            }
        }

        private static void AddSideCap(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles,
            float innerRadius,
            float outerRadius,
            float angleRad,
            float halfD,
            bool flip)
        {
            float sin = Mathf.Sin(angleRad);
            float cos = Mathf.Cos(angleRad);

            Vector3 innerF = new Vector3(innerRadius * sin, innerRadius * cos, -halfD);
            Vector3 outerF = new Vector3(outerRadius * sin, outerRadius * cos, -halfD);
            Vector3 outerB = new Vector3(outerRadius * sin, outerRadius * cos, halfD);
            Vector3 innerB = new Vector3(innerRadius * sin, innerRadius * cos, halfD);

            Vector3 tangent = new Vector3(cos, -sin, 0f);
            Vector3 n = flip ? tangent : -tangent;

            if (!flip)
                AddQuad(vertices, normals, uvs, triangles, innerF, innerB, outerB, outerF, n);
            else
                AddQuad(vertices, normals, uvs, triangles, innerF, outerF, outerB, innerB, n);
        }

        private static void AddWallQuad(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles,
            Vector3 a,
            Vector3 b,
            float halfD)
        {
            Vector3 edge = (b - a).normalized;
            Vector3 outward = new Vector3(-edge.y, edge.x, 0f);
            AddQuad(
                vertices, normals, uvs, triangles,
                a + Vector3.back * halfD,
                a + Vector3.forward * halfD,
                b + Vector3.forward * halfD,
                b + Vector3.back * halfD,
                outward);
        }

        private static void AddQuad(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 d,
            Vector3 normal)
        {
            int idx = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            normals.Add(normal); normals.Add(normal); normals.Add(normal); normals.Add(normal);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(1f, 0f));

            triangles.Add(idx); triangles.Add(idx + 1); triangles.Add(idx + 2);
            triangles.Add(idx); triangles.Add(idx + 2); triangles.Add(idx + 3);
        }

        private static Mesh FinalizeMesh(
            string meshName,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles)
        {
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
