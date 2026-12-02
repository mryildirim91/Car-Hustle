using System.Collections.Generic;
using UnityEngine;

namespace CarHustle.Gameplay
{
    public class StreetGenerator : MonoBehaviour
    {
        // Buildings that look right next to each other.
        [System.Serializable]
        private class BuildingSet
        {
            [field: SerializeField, Tooltip("Their fronts must face +x. List each building once, in one set only, or it can stand next to itself.")]
            public GameObject[] Buildings { get; private set; }
        }

        private const int PREWARM_PER_ROADSIDE_BLOCK = 3;
        // A city block draws from a few buildings only, so it often shows the same one twice.
        private const int PREWARM_PER_BUILDING = 2;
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
        [Tooltip("Each city block picks one set and draws only from it, independently for each side. May stay empty.")]
        [SerializeField] private BuildingSet[] _buildingSets;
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

        [Header("City Blocks")]
        [SerializeField] private PieceStream.BlockSettings _leftBlocks = new PieceStream.BlockSettings();
        [SerializeField] private PieceStream.BlockSettings _rightBlocks = new PieceStream.BlockSettings();

        // The road comes first.
        private readonly List<PieceStream> _streams = new List<PieceStream>();

        // Half a tree slot in, so the poles stand between the trunks.
        private float FirstStreetlightZ => _treeSpacing * 0.5f;

        private void Awake()
        {
            if (IsMissing(_camera, nameof(_camera)))
            {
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
            if (IsMissing(_roadTile, nameof(_roadTile)))
            {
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
            _streams.Add(new PieceStream(transform, new[] { _roadTile }, new[] { _roadTileLength }, new[] { offset },
                Quaternion.identity, _spawnAheadDistance, prewarmCount));
            return true;
        }

        private void Update()
        {
            float cameraZ = _camera.position.z;
            float recycleBelowZ = cameraZ - _recycleBehindDistance;

            for (int i = 0; i < _streams.Count; i++)
            {
                PieceStream stream = _streams[i];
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
                _streams.Add(new PieceStream(transform, _roadsideBlocks, lengths, new Vector3[_roadsideBlocks.Length],
                    Quaternion.identity, _spawnAheadDistance, PREWARM_PER_ROADSIDE_BLOCK));
            }

            if (_buildingSets.Length > 0 && !AddBuildingStreams())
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
                // Tree slots start at z = 0.
                AddSidePair(_trees, _treeLineX, 0f, _treeSpacing, PREWARM_PER_TREE, turnRightSide: false,
                    randomYaw: true, emptyChance: _emptyTreeSlotChance);
            }

            if ((_streetlight != null || _streetlightProps.Length > 0) && _streetlightSpacing <= 0f)
            {
                Debug.LogError($"{nameof(_streetlightSpacing)} must be positive on {gameObject.name}", this);
                return false;
            }

            if (_streetlight != null)
            {
                AddSidePair(new[] { _streetlight }, _streetlightLineX, FirstStreetlightZ, _streetlightSpacing,
                    PREWARM_PER_STREETLIGHT, turnRightSide: true);
            }

            // Each prop row shares the line and spacing of the pieces it sits between, half a step past them.
            if (_streetlightProps.Length > 0)
            {
                AddSidePair(_streetlightProps, _streetlightLineX, FirstStreetlightZ + _streetlightSpacing * 0.5f,
                    _streetlightSpacing, PREWARM_PER_PROP, turnRightSide: true);
            }

            if (_treeProps.Length > 0)
            {
                AddSidePair(_treeProps, _treeLineX, _treeSpacing * 0.5f, _treeSpacing, PREWARM_PER_PROP, turnRightSide: true);
            }

            return true;
        }

        // One stream on each side of the road, a piece every spacing metres from firstZ on. turnRightSide turns the right
        // side's pieces to face the road, for models that face +x.
        private void AddSidePair(GameObject[] prefabs, float lineX, float firstZ, float spacing, int prewarm,
            bool turnRightSide, bool randomYaw = false, float emptyChance = 0f)
        {
            var lengths = new float[prefabs.Length];
            System.Array.Fill(lengths, spacing);
            var leftOffsets = new Vector3[prefabs.Length];
            System.Array.Fill(leftOffsets, new Vector3(-lineX, GROUND_Y, firstZ));
            var rightOffsets = new Vector3[prefabs.Length];
            System.Array.Fill(rightOffsets, new Vector3(lineX, GROUND_Y, firstZ));
            Quaternion rightRotation = turnRightSide ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            _streams.Add(new PieceStream(transform, prefabs, lengths, leftOffsets, Quaternion.identity,
                _spawnAheadDistance, prewarm, randomYaw: randomYaw, emptyChance: emptyChance));
            _streams.Add(new PieceStream(transform, prefabs, lengths, rightOffsets, rightRotation,
                _spawnAheadDistance, prewarm, randomYaw: randomYaw, emptyChance: emptyChance));
        }

        // Building pivots are not centred, so each model is placed by its bounds: the front (max x) lands on the
        // building line and the near end on the cursor. The right side is turned 180 degrees, which maps (x, z) to (-x, -z).
        private bool AddBuildingStreams()
        {
            if (!AreBlockSettingsValid(_leftBlocks, nameof(_leftBlocks))
                || !AreBlockSettingsValid(_rightBlocks, nameof(_rightBlocks)))
            {
                return false;
            }

            // All sets in one array: set i runs from setStarts[i] up to, not including, setStarts[i + 1].
            var buildings = new List<GameObject>();
            var setStarts = new int[_buildingSets.Length + 1];
            for (int i = 0; i < _buildingSets.Length; i++)
            {
                GameObject[] set = _buildingSets[i].Buildings;
                string setName = $"{nameof(_buildingSets)} element {i}";
                if (set.Length == 0)
                {
                    Debug.LogError($"{setName} has no buildings on {gameObject.name}", this);
                    return false;
                }

                if (HasEmptySlot(set, setName))
                {
                    return false;
                }

                buildings.AddRange(set);
                setStarts[i + 1] = buildings.Count;
            }

            GameObject[] prefabs = buildings.ToArray();
            var lengths = new float[prefabs.Length];
            var leftOffsets = new Vector3[prefabs.Length];
            var rightOffsets = new Vector3[prefabs.Length];
            for (int i = 0; i < prefabs.Length; i++)
            {
                Bounds bounds = GetModelBounds(prefabs[i]);
                if (bounds.size.z <= 0f)
                {
                    // A zero length would make the spawn loop in Update never end.
                    Debug.LogError($"Building '{prefabs[i].name}' has no mesh on {gameObject.name}", this);
                    return false;
                }

                lengths[i] = bounds.size.z;
                leftOffsets[i] = new Vector3(-(_buildingLineX + bounds.max.x), GROUND_Y, -bounds.min.z);
                rightOffsets[i] = new Vector3(_buildingLineX + bounds.max.x, GROUND_Y, bounds.max.z);
            }

            // Buildings cast no shadows: theirs are large enough to darken the road and hide obstacles.
            _streams.Add(new PieceStream(transform, prefabs, lengths, leftOffsets, Quaternion.identity,
                _buildingSpawnAheadDistance, PREWARM_PER_BUILDING, disableShadowCasting: true,
                blocks: _leftBlocks, setStarts: setStarts));
            _streams.Add(new PieceStream(transform, prefabs, lengths, rightOffsets, Quaternion.Euler(0f, 180f, 0f),
                _buildingSpawnAheadDistance, PREWARM_PER_BUILDING, disableShadowCasting: true,
                blocks: _rightBlocks, setStarts: setStarts));
            return true;
        }

        private bool AreBlockSettingsValid(PieceStream.BlockSettings blocks, string fieldName)
        {
            // An empty block could never be filled, and a negative length would push buildings into each other.
            if (blocks.Size.x < 1 || blocks.Size.y < blocks.Size.x
                || blocks.Break.x < 0f || blocks.Break.y < blocks.Break.x
                || blocks.BuildingGap.x < 0f || blocks.BuildingGap.y < blocks.BuildingGap.x)
            {
                Debug.LogError($"{fieldName} on {gameObject.name} needs x <= y in every range, a Size of at least 1 "
                    + "and no negative Break or Building Gap", this);
                return false;
            }
            return true;
        }

        private bool IsMissing(Object reference, string fieldName)
        {
            if (reference != null)
            {
                return false;
            }

            Debug.LogError($"{fieldName} is not assigned on {gameObject.name}", this);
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
    }
}
