using System.Collections.Generic;
using UnityEngine;

namespace ZooEscape.Gameplay
{
    public class StreetGenerator : MonoBehaviour
    {
        private const int PREWARM_PER_SECTION = 2;
        private const int PREWARM_PER_ROADSIDE_BLOCK = 3;

        [SerializeField] private Transform _camera;
        [Tooltip("Played once, in order, at the start of every run.")]
        [SerializeField] private StreetSection[] _openingSections;
        [SerializeField] private StreetSection[] _sections;
        [Tooltip("Blocks of fixed length with content at |x| >= 8 on both sides. May stay empty until they are authored.")]
        [SerializeField] private GameObject[] _roadsideBlocks;

        [Header("Spawning")]
        [Tooltip("Measured from the camera. Must stay beyond the point where the curved-world crest hides the tallest building.")]
        [SerializeField] private float _spawnAheadDistance = 180f;
        [Tooltip("Measured behind the camera. Keep it large enough that a tall building's forward shadow never vanishes from the visible road.")]
        [SerializeField] private float _recycleBehindDistance = 25f;
        [SerializeField] private float _roadsideLength = 24f;

        private PieceStream _street;
        private PieceStream _roadside;
        private int _openingSpawned;
        private int _previousSection = -1;
        private int _previousRoadsideBlock = -1;

        private void Awake()
        {
            if (_camera == null)
            {
                Debug.LogError($"{nameof(_camera)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_openingSections.Length == 0)
            {
                Debug.LogError($"{nameof(_openingSections)} is empty on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_sections.Length == 0)
            {
                Debug.LogError($"{nameof(_sections)} is empty on {gameObject.name}", this);
                enabled = false;
                return;
            }

            // The opening sections come first in one list, so the street stream treats every section alike.
            int openingCount = _openingSections.Length;
            var sectionPrefabs = new GameObject[openingCount + _sections.Length];
            var sectionLengths = new float[sectionPrefabs.Length];
            for (int i = 0; i < sectionPrefabs.Length; i++)
            {
                StreetSection section = i < openingCount ? _openingSections[i] : _sections[i - openingCount];
                if (section == null || section.Length <= 0f)
                {
                    // A zero length would make the spawn loop in Update never end.
                    Debug.LogError($"A section slot is empty or has Length <= 0 on {gameObject.name}", this);
                    enabled = false;
                    return;
                }
                sectionPrefabs[i] = section.gameObject;
                sectionLengths[i] = section.Length;
            }
            // The opening plays once per run, so it is not prewarmed.
            _street = new PieceStream(transform, sectionPrefabs, sectionLengths, openingCount, PREWARM_PER_SECTION);

            if (_roadsideBlocks.Length > 0 && _roadsideLength <= 0f)
            {
                Debug.LogError($"{nameof(_roadsideLength)} must be positive on {gameObject.name}", this);
                enabled = false;
                return;
            }

            var roadsideLengths = new float[_roadsideBlocks.Length];
            for (int i = 0; i < roadsideLengths.Length; i++)
            {
                if (_roadsideBlocks[i] == null)
                {
                    Debug.LogError($"A roadside block slot is empty on {gameObject.name}", this);
                    enabled = false;
                    return;
                }
                roadsideLengths[i] = _roadsideLength;
            }
            _roadside = new PieceStream(transform, _roadsideBlocks, roadsideLengths, 0, PREWARM_PER_ROADSIDE_BLOCK);
        }

        private void Update()
        {
            float cameraZ = _camera.position.z;
            float recycleBelowZ = cameraZ - _recycleBehindDistance;
            float spawnUpToZ = cameraZ + _spawnAheadDistance;

            _street.Recycle(recycleBelowZ);
            while (_street.Cursor < spawnUpToZ)
            {
                _street.Place(PickNextSection());
            }

            if (_roadside.PrefabCount > 0)
            {
                _roadside.Recycle(recycleBelowZ);
                while (_roadside.Cursor < spawnUpToZ)
                {
                    _previousRoadsideBlock = PickIndex(_roadside.PrefabCount, _previousRoadsideBlock);
                    _roadside.Place(_previousRoadsideBlock);
                }
            }
        }

        private int PickNextSection()
        {
            if (_openingSpawned < _openingSections.Length)
            {
                return _openingSpawned++;
            }

            _previousSection = PickIndex(_sections.Length, _previousSection);
            return _openingSections.Length + _previousSection;
        }

        // Uniform pick that never repeats the previous index (pass -1 when there is none).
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
            private readonly List<GameObject>[] _pools;
            private readonly Queue<ActivePiece> _active = new Queue<ActivePiece>();

            public PieceStream(Transform parent, GameObject[] prefabs, float[] lengths, int firstPrewarmIndex, int prewarmCount)
            {
                _parent = parent;
                _prefabs = prefabs;
                _lengths = lengths;
                _pools = new List<GameObject>[prefabs.Length];
                for (int i = 0; i < prefabs.Length; i++)
                {
                    _pools[i] = new List<GameObject>();
                    if (i >= firstPrewarmIndex)
                    {
                        for (int copy = 0; copy < prewarmCount; copy++)
                        {
                            _pools[i].Add(CreateInactive(i));
                        }
                    }
                }
            }

            public int PrefabCount => _prefabs.Length;
            public float Cursor { get; private set; }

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

                // Moved while inactive so the piece never shows up at its old position for a frame.
                instance.transform.position = new Vector3(0f, 0f, Cursor);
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
                instance.SetActive(false);
                return instance;
            }
        }
    }
}
