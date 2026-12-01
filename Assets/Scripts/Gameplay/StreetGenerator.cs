using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarHustle.Gameplay
{
    public class StreetGenerator : MonoBehaviour
    {
        private const int PREWARM_PER_ROADSIDE_BLOCK = 3;
        private const int PREWARM_PER_BUILDING = 1;
        private const int PREWARM_PER_TREE = 3;
        private const int PREWARM_PER_STREETLIGHT = 3;
        private const int PREWARM_PER_PROP = 1;
        // Top of the pavement, where everything on the roadside stands: the road tile's root at y -0.1 plus its 0.3 m kerb.
        private const float GROUND_Y = 0.2f;

        [SerializeField] private Transform _camera;
        [Tooltip("Laid end to end. Its pivot must be at the middle of its length.")]
        [SerializeField] private GameObject _roadTile;
        [SerializeField] private float _roadTileLength = 24f;
        [Tooltip("Blocks of fixed length with content at |x| >= 8 on both sides. May stay empty until they are authored.")]
        [SerializeField] private GameObject[] _roadsideBlocks;
        [Tooltip("Picked at random, independently for each side. Their fronts must face +x.")]
        [SerializeField] private GameObject[] _buildings;
        [Tooltip("Picked at random, independently for each side, and turned to a random angle. Their pivot must be on the trunk.")]
        [SerializeField] private GameObject[] _trees;
        [Tooltip("Placed at even steps on both sides. Its arm must point to +x, toward the road from the left. May stay empty.")]
        [SerializeField] private GameObject _streetlight;
        [Tooltip("One is picked at random for each side, midway between two streetlights, on the streetlight line. Models must face +x, toward the road from the left. May stay empty.")]
        [SerializeField] private GameObject[] _streetlightProps;
        [Tooltip("One is picked at random for each side, midway between two tree slots, on the tree line. Models must face +x, toward the road from the left. May stay empty.")]
        [SerializeField] private GameObject[] _treeProps;

        [Header("Spawning")]
        [Tooltip("Measured from the camera, for everything but the buildings. Must stay beyond the point where the curved-world crest hides the tallest of those pieces.")]
        [SerializeField] private float _spawnAheadDistance = 180f;
        [Tooltip("Measured from the camera. Tall buildings show over the curved-world crest from much farther than anything else; if this is too short, their tops pop in.")]
        [SerializeField] private float _buildingSpawnAheadDistance = 260f;
        [Tooltip("Measured behind the camera. Keep it large enough that a recycled piece's forward shadow never vanishes from the visible road.")]
        [SerializeField] private float _recycleBehindDistance = 25f;
        [SerializeField] private float _roadsideLength = 24f;
        [Tooltip("Distance from the road centre to the building fronts.")]
        [SerializeField] private float _buildingLineX = 16f;
        [Tooltip("Distance from the road centre to the tree trunks.")]
        [SerializeField] private float _treeLineX = 12f;
        [SerializeField] private float _treeSpacing = 12f;
        [Tooltip("Chance that a tree slot stays empty. A side never gets two empty slots in a row.")]
        [SerializeField, Range(0f, 1f)] private float _emptyTreeSlotChance = 0.2f;
        [Tooltip("Distance from the road centre to the streetlight poles.")]
        [SerializeField] private float _streetlightLineX = 9f;
        [Tooltip("Distance between two streetlights on one side. A multiple of the tree spacing keeps every pole between two tree slots. Read when Play starts.")]
        [SerializeField] private float _streetlightSpacing = 24f;

        private PieceStream _road;
        private readonly List<PieceStream> _roadsideStreams = new List<PieceStream>();

        // Half a tree slot in, so the poles stand between the trunks.
        private float FirstStreetlightZ => _treeSpacing * 0.5f;

        private void Awake()
        {
            if (_camera == null)
            {
                Debug.LogError($"{nameof(_camera)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (!BuildRoadStream() || !BuildRoadsideStreams())
            {
                enabled = false;
            }
        }

        private bool BuildRoadStream()
        {
            if (_roadTile == null)
            {
                Debug.LogError($"{nameof(_roadTile)} is not assigned on {gameObject.name}", this);
                return false;
            }

            if (_roadTileLength <= 0f)
            {
                // A zero length would make the spawn loop in Update never end.
                Debug.LogError($"{nameof(_roadTileLength)} must be positive on {gameObject.name}", this);
                return false;
            }

            // The prefab's own height puts the road surface where the car drives.
            var offset = new Vector3(0f, _roadTile.transform.position.y, _roadTileLength * 0.5f);
            // Enough to cover the whole kept stretch, so no tile is instantiated during a run.
            int prewarmCount = Mathf.CeilToInt((_spawnAheadDistance + _recycleBehindDistance) / _roadTileLength) + 1;
            _road = new PieceStream(transform, new[] { _roadTile }, new[] { _roadTileLength }, new[] { offset },
                Quaternion.identity, _spawnAheadDistance, prewarmCount);
            return true;
        }

        private void Update()
        {
            float cameraZ = _camera.position.z;
            float recycleBelowZ = cameraZ - _recycleBehindDistance;

            _road.Recycle(recycleBelowZ);
            while (_road.Cursor < cameraZ + _road.SpawnAheadDistance)
            {
                _road.Place(0);
            }

            for (int i = 0; i < _roadsideStreams.Count; i++)
            {
                PieceStream stream = _roadsideStreams[i];
                stream.Recycle(recycleBelowZ);
                while (stream.Cursor < cameraZ + stream.SpawnAheadDistance)
                {
                    stream.PlaceRandom();
                }
            }
        }

        // Pavement, buildings, trees, streetlights and both prop rows are separate streams, so each repeats on its own rhythm.
        // An empty field adds no stream, so the roadside can be filled one layer at a time.
        private bool BuildRoadsideStreams()
        {
            if (HasEmptySlot(_roadsideBlocks, nameof(_roadsideBlocks))
                || HasEmptySlot(_buildings, nameof(_buildings))
                || HasEmptySlot(_trees, nameof(_trees))
                || HasEmptySlot(_streetlightProps, nameof(_streetlightProps))
                || HasEmptySlot(_treeProps, nameof(_treeProps)))
            {
                return false;
            }

            if (_roadsideBlocks.Length > 0)
            {
                if (_roadsideLength <= 0f)
                {
                    Debug.LogError($"{nameof(_roadsideLength)} must be positive on {gameObject.name}", this);
                    return false;
                }

                var lengths = new float[_roadsideBlocks.Length];
                System.Array.Fill(lengths, _roadsideLength);
                _roadsideStreams.Add(new PieceStream(transform, _roadsideBlocks, lengths, new Vector3[_roadsideBlocks.Length],
                    Quaternion.identity, _spawnAheadDistance, PREWARM_PER_ROADSIDE_BLOCK));
            }

            if (_buildings.Length > 0 && !AddBuildingStreams())
            {
                return false;
            }

            if ((_trees.Length > 0 || _treeProps.Length > 0) && _treeSpacing <= 0f)
            {
                Debug.LogError($"{nameof(_treeSpacing)} must be positive on {gameObject.name}", this);
                return false;
            }

            if (_trees.Length > 0)
            {
                var lengths = new float[_trees.Length];
                System.Array.Fill(lengths, _treeSpacing);
                var leftOffsets = new Vector3[_trees.Length];
                System.Array.Fill(leftOffsets, new Vector3(-_treeLineX, GROUND_Y, 0f));
                var rightOffsets = new Vector3[_trees.Length];
                System.Array.Fill(rightOffsets, new Vector3(_treeLineX, GROUND_Y, 0f));
                _roadsideStreams.Add(new PieceStream(transform, _trees, lengths, leftOffsets, Quaternion.identity,
                    _spawnAheadDistance, PREWARM_PER_TREE, randomYaw: true, emptyChance: _emptyTreeSlotChance));
                _roadsideStreams.Add(new PieceStream(transform, _trees, lengths, rightOffsets, Quaternion.identity,
                    _spawnAheadDistance, PREWARM_PER_TREE, randomYaw: true, emptyChance: _emptyTreeSlotChance));
            }

            if ((_streetlight != null || _streetlightProps.Length > 0) && _streetlightSpacing <= 0f)
            {
                Debug.LogError($"{nameof(_streetlightSpacing)} must be positive on {gameObject.name}", this);
                return false;
            }

            if (_streetlight != null)
            {
                var prefabs = new[] { _streetlight };
                var lengths = new[] { _streetlightSpacing };
                var leftOffsets = new[] { new Vector3(-_streetlightLineX, GROUND_Y, FirstStreetlightZ) };
                var rightOffsets = new[] { new Vector3(_streetlightLineX, GROUND_Y, FirstStreetlightZ) };
                _roadsideStreams.Add(new PieceStream(transform, prefabs, lengths, leftOffsets, Quaternion.identity,
                    _spawnAheadDistance, PREWARM_PER_STREETLIGHT));
                _roadsideStreams.Add(new PieceStream(transform, prefabs, lengths, rightOffsets, Quaternion.Euler(0f, 180f, 0f),
                    _spawnAheadDistance, PREWARM_PER_STREETLIGHT));
            }

            // Each prop row shares the line and spacing of the pieces it sits between, half a step past them.
            if (_streetlightProps.Length > 0)
            {
                AddPropStreams(_streetlightProps, _streetlightLineX, _streetlightSpacing,
                    FirstStreetlightZ + _streetlightSpacing * 0.5f);
            }

            if (_treeProps.Length > 0)
            {
                // Tree slots start at z = 0.
                AddPropStreams(_treeProps, _treeLineX, _treeSpacing, _treeSpacing * 0.5f);
            }

            return true;
        }

        // One random prop per side in every step of a row.
        private void AddPropStreams(GameObject[] props, float lineX, float spacing, float firstZ)
        {
            var lengths = new float[props.Length];
            System.Array.Fill(lengths, spacing);
            var leftOffsets = new Vector3[props.Length];
            System.Array.Fill(leftOffsets, new Vector3(-lineX, GROUND_Y, firstZ));
            var rightOffsets = new Vector3[props.Length];
            System.Array.Fill(rightOffsets, new Vector3(lineX, GROUND_Y, firstZ));
            _roadsideStreams.Add(new PieceStream(transform, props, lengths, leftOffsets, Quaternion.identity,
                _spawnAheadDistance, PREWARM_PER_PROP));
            _roadsideStreams.Add(new PieceStream(transform, props, lengths, rightOffsets, Quaternion.Euler(0f, 180f, 0f),
                _spawnAheadDistance, PREWARM_PER_PROP));
        }

        // Building pivots are not centred, so each model is placed by its bounds: the front (max x) lands on the
        // building line and the near end on the cursor. The right side is turned 180 degrees, which maps (x, z) to (-x, -z).
        private bool AddBuildingStreams()
        {
            var lengths = new float[_buildings.Length];
            var leftOffsets = new Vector3[_buildings.Length];
            var rightOffsets = new Vector3[_buildings.Length];
            for (int i = 0; i < _buildings.Length; i++)
            {
                Bounds bounds = GetModelBounds(_buildings[i]);
                if (bounds.size.z <= 0f)
                {
                    // A zero length would make the spawn loop in Update never end.
                    Debug.LogError($"Building '{_buildings[i].name}' has no mesh on {gameObject.name}", this);
                    return false;
                }

                lengths[i] = bounds.size.z;
                leftOffsets[i] = new Vector3(-(_buildingLineX + bounds.max.x), GROUND_Y, -bounds.min.z);
                rightOffsets[i] = new Vector3(_buildingLineX + bounds.max.x, GROUND_Y, bounds.max.z);
            }

            // Buildings cast no shadows: theirs are large enough to darken the road and hide obstacles.
            _roadsideStreams.Add(new PieceStream(transform, _buildings, lengths, leftOffsets, Quaternion.identity,
                _buildingSpawnAheadDistance, PREWARM_PER_BUILDING, disableShadowCasting: true));
            _roadsideStreams.Add(new PieceStream(transform, _buildings, lengths, rightOffsets, Quaternion.Euler(0f, 180f, 0f),
                _buildingSpawnAheadDistance, PREWARM_PER_BUILDING, disableShadowCasting: true));
            return true;
        }

        private bool HasEmptySlot(GameObject[] prefabs, string fieldName)
        {
            foreach (GameObject prefab in prefabs)
            {
                if (prefab == null)
                {
                    Debug.LogError($"{fieldName} has an empty slot on {gameObject.name}", this);
                    return true;
                }
            }
            return false;
        }

        // Bounds of all meshes in the model's root space. Pure transform math, so it works on the asset itself.
        private static Bounds GetModelBounds(GameObject model)
        {
            MeshFilter[] filters = model.GetComponentsInChildren<MeshFilter>(true);
            var bounds = new Bounds();
            for (int i = 0; i < filters.Length; i++)
            {
                Matrix4x4 toModel = model.transform.worldToLocalMatrix * filters[i].transform.localToWorldMatrix;
                Bounds mesh = filters[i].sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = toModel.MultiplyPoint3x4(new Vector3(
                        (corner & 1) == 0 ? mesh.min.x : mesh.max.x,
                        (corner & 2) == 0 ? mesh.min.y : mesh.max.y,
                        (corner & 4) == 0 ? mesh.min.z : mesh.max.z));
                    // Starts from the first corner, so the model's pivot is not counted in.
                    if (i == 0 && corner == 0)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                    }
                    else
                    {
                        bounds.Encapsulate(point);
                    }
                }
            }
            return bounds;
        }

        // A strip of pieces laid end to end along z. Recycled pieces wait inactive in a per-prefab pool.
        private class PieceStream
        {
            private readonly struct ActivePiece
            {
                public ActivePiece(GameObject instance, int prefabIndex, float endZ)
                {
                    Instance = instance;
                    PrefabIndex = prefabIndex;
                    EndZ = endZ;
                }

                public GameObject Instance { get; }
                public int PrefabIndex { get; }
                public float EndZ { get; }
            }

            private readonly Transform _parent;
            private readonly GameObject[] _prefabs;
            private readonly float[] _lengths;
            // Where each prefab's pivot goes, relative to (0, 0, Cursor).
            private readonly Vector3[] _offsets;
            private readonly Quaternion _rotation;
            private readonly bool _disableShadowCasting;
            private readonly bool _randomYaw;
            private readonly float _emptyChance;
            private readonly List<GameObject>[] _pools;
            private readonly Queue<ActivePiece> _active = new Queue<ActivePiece>();
            private int _previousRandomIndex = -1;
            private bool _previousSlotEmpty;

            public PieceStream(Transform parent, GameObject[] prefabs, float[] lengths, Vector3[] offsets, Quaternion rotation,
                float spawnAheadDistance, int prewarmCount, bool disableShadowCasting = false,
                bool randomYaw = false, float emptyChance = 0f)
            {
                SpawnAheadDistance = spawnAheadDistance;
                _parent = parent;
                _prefabs = prefabs;
                _lengths = lengths;
                _offsets = offsets;
                _rotation = rotation;
                _disableShadowCasting = disableShadowCasting;
                _randomYaw = randomYaw;
                _emptyChance = emptyChance;
                _pools = new List<GameObject>[prefabs.Length];
                for (int i = 0; i < prefabs.Length; i++)
                {
                    _pools[i] = new List<GameObject>();
                    for (int copy = 0; copy < prewarmCount; copy++)
                    {
                        _pools[i].Add(CreateInactive(i));
                    }
                }
            }

            public float Cursor { get; private set; }
            // How far ahead of the camera the stream is kept filled.
            public float SpawnAheadDistance { get; }

            // Uniform pick that never repeats the previous random pick. A stream with an empty chance may skip a slot,
            // but never two in a row.
            public void PlaceRandom()
            {
                if (_emptyChance > 0f && !_previousSlotEmpty && Random.value < _emptyChance)
                {
                    // Only equal-length streams leave gaps, so any prefab's length is the slot length.
                    Cursor += _lengths[0];
                    _previousSlotEmpty = true;
                    return;
                }

                _previousSlotEmpty = false;
                _previousRandomIndex = PickIndex(_prefabs.Length, _previousRandomIndex);
                Place(_previousRandomIndex);
            }

            public void Place(int prefabIndex)
            {
                List<GameObject> pool = _pools[prefabIndex];
                GameObject instance;
                if (pool.Count > 0)
                {
                    instance = pool[pool.Count - 1];
                    pool.RemoveAt(pool.Count - 1);
                }
                else
                {
                    instance = CreateInactive(prefabIndex);
                }

                // The angle is picked on every placement, so a recycled piece does not come back looking the same.
                Quaternion rotation = _randomYaw ? _rotation * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) : _rotation;
                // Moved while inactive so the piece never shows up at its old position for a frame.
                instance.transform.SetPositionAndRotation(_offsets[prefabIndex] + new Vector3(0f, 0f, Cursor), rotation);
                instance.SetActive(true);

                Cursor += _lengths[prefabIndex];
                _active.Enqueue(new ActivePiece(instance, prefabIndex, Cursor));
            }

            // Pieces are placed in z order, so the front of the queue is always the oldest.
            public void Recycle(float belowZ)
            {
                while (_active.Count > 0 && _active.Peek().EndZ < belowZ)
                {
                    ActivePiece piece = _active.Dequeue();
                    piece.Instance.SetActive(false);
                    _pools[piece.PrefabIndex].Add(piece.Instance);
                }
            }

            private GameObject CreateInactive(int prefabIndex)
            {
                GameObject instance = Object.Instantiate(_prefabs[prefabIndex], _parent);
                if (_disableShadowCasting)
                {
                    foreach (Renderer pieceRenderer in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        pieceRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
                instance.SetActive(false);
                return instance;
            }

            // -1 means there is no previous pick.
            private static int PickIndex(int count, int previous)
            {
                if (count == 1)
                {
                    return 0;
                }

                if (previous < 0)
                {
                    return Random.Range(0, count);
                }

                int index = Random.Range(0, count - 1);
                return index >= previous ? index + 1 : index;
            }
        }
    }
}
