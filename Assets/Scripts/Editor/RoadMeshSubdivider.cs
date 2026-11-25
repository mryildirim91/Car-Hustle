using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ZooEscape.Editor
{
    // The curved-world shader bends vertices only, so the 24 m asphalt quads of Road_3M would
    // sag as straight chords and crack against the kerbs. This rebuilds them as short strips.
    public static class RoadMeshSubdivider
    {
        private const string SOURCE_PATH = "Assets/Models/City/Road_3M.fbx";
        private const string OUTPUT_PATH = "Assets/Models/City/Road_3M_Subdivided.asset";
        private const float MAX_STRIP_LENGTH = 2f;
        // Only the asphalt quads run the full 24 m tile; kerbs and lane dashes are cut at 1-5 m.
        private const float ASPHALT_MIN_LENGTH = 23.9f;

        private static Vector3[] _positions;
        private static Vector3[] _normals;
        private static Vector4[] _tangents;
        private static Vector2[] _uvs;

        private static List<Vector3> _newPositions;
        private static List<Vector3> _newNormals;
        private static List<Vector4> _newTangents;
        private static List<Vector2> _newUvs;
        private static List<int> _newTriangles;

        [MenuItem("Tools/Zoo Escape/Subdivide Road Mesh")]
        private static void Run()
        {
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(SOURCE_PATH);
            if (source == null)
            {
                Debug.LogError($"RoadMeshSubdivider: no mesh found at {SOURCE_PATH}.");
                return;
            }

            Mesh result = Subdivide(source);
            if (result == null)
            {
                return;
            }

            int resultVertexCount = result.vertexCount;

            // Overwrite in place when it exists so prefabs that already use it keep their reference.
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(OUTPUT_PATH);
            if (existing != null)
            {
                EditorUtility.CopySerialized(result, existing);
                Object.DestroyImmediate(result);
            }
            else
            {
                AssetDatabase.CreateAsset(result, OUTPUT_PATH);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"RoadMeshSubdivider: wrote {OUTPUT_PATH} ({source.vertexCount} -> {resultVertexCount} vertices).");
        }

        private static Mesh Subdivide(Mesh source)
        {
            // Road_3M uses one material and only these channels; anything else would be dropped silently.
            if (source.subMeshCount != 1 || source.normals.Length != source.vertexCount
                || source.tangents.Length != source.vertexCount || source.uv.Length != source.vertexCount)
            {
                Debug.LogError("RoadMeshSubdivider: expected one submesh with normals, tangents and UV0.");
                return null;
            }

            _positions = source.vertices;
            _normals = source.normals;
            _tangents = source.tangents;
            _uvs = source.uv;
            int[] triangles = source.triangles;

            _newPositions = new List<Vector3>();
            _newNormals = new List<Vector3>();
            _newTangents = new List<Vector4>();
            _newUvs = new List<Vector2>();
            _newTriangles = new List<int>();

            var asphaltTriangles = new List<int>();
            var replaced = new bool[_positions.Length];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                if (GetZSpan(triangles[i], triangles[i + 1], triangles[i + 2]) < ASPHALT_MIN_LENGTH)
                {
                    continue;
                }

                asphaltTriangles.Add(i);
                replaced[triangles[i]] = true;
                replaced[triangles[i + 1]] = true;
                replaced[triangles[i + 2]] = true;
            }

            if (asphaltTriangles.Count == 0)
            {
                Debug.LogError("RoadMeshSubdivider: no full-length asphalt triangles found; has the tile length changed?");
                return null;
            }

            // Kerb and dash vertices stay untouched and shared, so only the asphalt changes.
            var oldToNew = new int[_positions.Length];
            for (int v = 0; v < _positions.Length; v++)
            {
                if (replaced[v])
                {
                    oldToNew[v] = -1;
                    continue;
                }

                oldToNew[v] = _newPositions.Count;
                _newPositions.Add(_positions[v]);
                _newNormals.Add(_normals[v]);
                _newTangents.Add(_tangents[v]);
                _newUvs.Add(_uvs[v]);
            }

            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = oldToNew[triangles[i]];
                int b = oldToNew[triangles[i + 1]];
                int c = oldToNew[triangles[i + 2]];
                if (a < 0 && b < 0 && c < 0)
                {
                    continue;
                }

                if (a < 0 || b < 0 || c < 0)
                {
                    Debug.LogError("RoadMeshSubdivider: a kerb or dash triangle shares a vertex with an asphalt quad; cannot split safely.");
                    return null;
                }

                _newTriangles.Add(a);
                _newTriangles.Add(b);
                _newTriangles.Add(c);
            }

            // The two triangles of one asphalt quad share its diagonal, so pair them by shared vertices.
            var used = new bool[asphaltTriangles.Count];
            for (int first = 0; first < asphaltTriangles.Count; first++)
            {
                if (used[first])
                {
                    continue;
                }

                int second = FindPartner(triangles, asphaltTriangles, used, first);
                if (second < 0)
                {
                    Debug.LogError("RoadMeshSubdivider: found an asphalt triangle without a partner, so the quad cannot be rebuilt.");
                    return null;
                }

                used[first] = true;
                used[second] = true;
                if (!AddStrips(triangles, asphaltTriangles[first], asphaltTriangles[second]))
                {
                    return null;
                }
            }

            var mesh = new Mesh { name = "Road_3M_Subdivided" };
            mesh.SetVertices(_newPositions);
            mesh.SetNormals(_newNormals);
            mesh.SetTangents(_newTangents);
            mesh.SetUVs(0, _newUvs);
            mesh.SetTriangles(_newTriangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float GetZSpan(int a, int b, int c)
        {
            float min = Mathf.Min(_positions[a].z, _positions[b].z, _positions[c].z);
            float max = Mathf.Max(_positions[a].z, _positions[b].z, _positions[c].z);
            return max - min;
        }

        private static int FindPartner(int[] triangles, List<int> asphaltTriangles, bool[] used, int first)
        {
            for (int other = first + 1; other < asphaltTriangles.Count; other++)
            {
                if (!used[other] && CountSharedVertices(triangles, asphaltTriangles[first], asphaltTriangles[other]) == 2)
                {
                    return other;
                }
            }

            return -1;
        }

        private static int CountSharedVertices(int[] triangles, int triangleA, int triangleB)
        {
            int shared = 0;
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    if (triangles[triangleA + i] == triangles[triangleB + j])
                    {
                        shared++;
                    }
                }
            }

            return shared;
        }

        private static bool AddStrips(int[] triangles, int triangleA, int triangleB)
        {
            var corners = new HashSet<int>();
            for (int i = 0; i < 3; i++)
            {
                corners.Add(triangles[triangleA + i]);
                corners.Add(triangles[triangleB + i]);
            }

            if (corners.Count != 4)
            {
                Debug.LogError("RoadMeshSubdivider: an asphalt quad does not have exactly 4 corners.");
                return false;
            }

            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (int corner in corners)
            {
                Vector3 p = _positions[corner];
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z);
                maxZ = Mathf.Max(maxZ, p.z);
            }

            int leftNear = FindCorner(corners, minX, minZ);
            int leftFar = FindCorner(corners, minX, maxZ);
            int rightNear = FindCorner(corners, maxX, minZ);
            int rightFar = FindCorner(corners, maxX, maxZ);
            if (leftNear < 0 || leftFar < 0 || rightNear < 0 || rightFar < 0)
            {
                Debug.LogError("RoadMeshSubdivider: an asphalt quad is not axis-aligned.");
                return false;
            }

            int stripCount = Mathf.CeilToInt((maxZ - minZ) / MAX_STRIP_LENGTH);
            int firstVertex = _newPositions.Count;
            for (int row = 0; row <= stripCount; row++)
            {
                float t = row / (float)stripCount;
                AddInterpolatedVertex(leftNear, leftFar, t);
                AddInterpolatedVertex(rightNear, rightFar, t);
            }

            // Match the winding of the original quad so the road keeps facing up.
            Vector3 originalNormal = Vector3.Cross(
                _positions[triangles[triangleA + 1]] - _positions[triangles[triangleA]],
                _positions[triangles[triangleA + 2]] - _positions[triangles[triangleA]]);
            Vector3 newNormal = Vector3.Cross(
                _newPositions[firstVertex + 2] - _newPositions[firstVertex],
                _newPositions[firstVertex + 3] - _newPositions[firstVertex]);
            bool flip = Vector3.Dot(originalNormal, newNormal) < 0f;

            for (int row = 0; row < stripCount; row++)
            {
                int left = firstVertex + row * 2;
                int right = left + 1;
                int nextLeft = left + 2;
                int nextRight = left + 3;
                AddTriangle(left, nextLeft, nextRight, flip);
                AddTriangle(left, nextRight, right, flip);
            }

            return true;
        }

        private static int FindCorner(HashSet<int> corners, float x, float z)
        {
            foreach (int corner in corners)
            {
                if (Mathf.Approximately(_positions[corner].x, x) && Mathf.Approximately(_positions[corner].z, z))
                {
                    return corner;
                }
            }

            return -1;
        }

        private static void AddInterpolatedVertex(int near, int far, float t)
        {
            _newPositions.Add(Vector3.Lerp(_positions[near], _positions[far], t));
            _newNormals.Add(Vector3.Lerp(_normals[near], _normals[far], t).normalized);
            _newTangents.Add(Vector4.Lerp(_tangents[near], _tangents[far], t));
            _newUvs.Add(Vector2.Lerp(_uvs[near], _uvs[far], t));
        }

        private static void AddTriangle(int a, int b, int c, bool flip)
        {
            _newTriangles.Add(a);
            _newTriangles.Add(flip ? c : b);
            _newTriangles.Add(flip ? b : c);
        }
    }
}
