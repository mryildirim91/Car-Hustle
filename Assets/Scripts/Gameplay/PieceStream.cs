using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarHustle.Gameplay
{
    // A strip of pieces laid end to end along z, taken from a pool and returned to it once behind the camera.
    internal class PieceStream
    {
        // How one side of the street is cut into city blocks.
        [System.Serializable]
        public class BlockSettings
        {
            [field: SerializeField, Tooltip("Buildings in one block: x is the least, y the most.")]
            public Vector2Int Size { get; private set; } = new Vector2Int(3, 6);
            [field: SerializeField, Tooltip("Metres of side street or plaza after a block: x is the least, y the most.")]
            public Vector2 Break { get; private set; } = new Vector2(0f, 14f);
            [field: SerializeField, Tooltip("Metres between two buildings of one block: x is the least, y the most.")]
            public Vector2 BuildingGap { get; private set; } = new Vector2(0f, 1.5f);
        }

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

        private readonly int _prefabCount;
        private readonly float[] _lengths;
        // Where each prefab's pivot goes, relative to (0, 0, Cursor).
        private readonly Vector3[] _offsets;
        private readonly Quaternion _rotation;
        private readonly bool _randomYaw;
        private readonly float _emptyChance;
        // Both null unless the stream is laid in city blocks.
        private readonly BlockSettings _blocks;
        private readonly int[] _setStarts;
        private readonly PrefabPool _pool;
        private readonly Queue<ActivePiece> _active = new Queue<ActivePiece>();
        private int _previousRandomIndex = -1;
        private bool _previousSlotEmpty;
        private int _setIndex = -1;
        private int _piecesLeftInBlock;

        public PieceStream(Transform parent, GameObject[] prefabs, float[] lengths, Vector3[] offsets, Quaternion rotation,
            float spawnAheadDistance, int prewarmCount, bool disableShadowCasting = false,
            bool randomYaw = false, float emptyChance = 0f, BlockSettings blocks = null, int[] setStarts = null)
        {
            _blocks = blocks;
            _setStarts = setStarts;
            SpawnAheadDistance = spawnAheadDistance;
            _prefabCount = prefabs.Length;
            _lengths = lengths;
            _offsets = offsets;
            _rotation = rotation;
            _randomYaw = randomYaw;
            _emptyChance = emptyChance;
            _pool = new PrefabPool(prefabs, parent, prewarmCount,
                disableShadowCasting ? DisableShadowCasting : (System.Action<GameObject>)null);
        }

        public float Cursor { get; private set; }
        // How far ahead of the camera the stream is kept filled.
        public float SpawnAheadDistance { get; }

        // Uniform pick that never repeats the previous random pick. A stream with an empty chance may skip a slot,
        // but never two in a row.
        public void PlaceRandom()
        {
            if (_blocks != null)
            {
                PlaceInBlock();
                return;
            }

            if (_emptyChance > 0f && !_previousSlotEmpty && Random.value < _emptyChance)
            {
                // Only equal-length streams leave gaps, so any prefab's length is the slot length.
                Cursor += _lengths[0];
                _previousSlotEmpty = true;
                return;
            }

            _previousSlotEmpty = false;
            _previousRandomIndex = PickIndex(_prefabCount, _previousRandomIndex);
            Place(_previousRandomIndex);
        }

        // Pieces are placed in z order, so the front of the queue is always the oldest.
        public void Recycle(float belowZ)
        {
            while (_active.Count > 0 && _active.Peek().EndZ < belowZ)
            {
                ActivePiece piece = _active.Dequeue();
                _pool.Return(piece.PrefabIndex, piece.Instance);
            }
        }

        private void Place(int prefabIndex)
        {
            GameObject instance = _pool.Take(prefabIndex);
            // The angle is picked on every placement, so a recycled piece does not come back looking the same.
            Quaternion rotation = _randomYaw ? _rotation * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) : _rotation;
            // Moved while inactive so the piece never shows up at its old position for a frame.
            instance.transform.SetPositionAndRotation(_offsets[prefabIndex] + new Vector3(0f, 0f, Cursor), rotation);
            instance.SetActive(true);

            Cursor += _lengths[prefabIndex];
            _active.Enqueue(new ActivePiece(instance, prefabIndex, Cursor));
        }

        // One piece from the block's set, then the space to the next one: a gap inside the block, a break after its
        // last piece. Neither a set nor a piece is picked twice in a row, unless it is the only one.
        private void PlaceInBlock()
        {
            if (_piecesLeftInBlock == 0)
            {
                _setIndex = PickIndex(_setStarts.Length - 1, _setIndex);
                // Clamped here and below because edits made during Play skip the check in StreetGenerator.Awake.
                _piecesLeftInBlock = Mathf.Max(1, Random.Range(_blocks.Size.x, _blocks.Size.y + 1));
            }

            int first = _setStarts[_setIndex];
            int count = _setStarts[_setIndex + 1] - first;
            // Outside 0..count - 1 when the previous pick came from another set, so all of this one is free.
            int previous = _previousRandomIndex - first;
            _previousRandomIndex = first + PickIndex(count, previous >= 0 && previous < count ? previous : -1);
            Place(_previousRandomIndex);

            _piecesLeftInBlock--;
            Vector2 space = _piecesLeftInBlock > 0 ? _blocks.BuildingGap : _blocks.Break;
            // A negative space could walk the cursor back and keep the spawn loop in StreetGenerator.Update from ending.
            Cursor += Mathf.Max(0f, Random.Range(space.x, space.y));
        }

        private static void DisableShadowCasting(GameObject instance)
        {
            foreach (Renderer pieceRenderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                pieceRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }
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
