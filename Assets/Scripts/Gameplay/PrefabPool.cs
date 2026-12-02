using System.Collections.Generic;
using UnityEngine;

namespace CarHustle.Gameplay
{
    // Instances of a list of prefabs, kept inactive between uses.
    public class PrefabPool
    {
        private readonly GameObject[] _prefabs;
        private readonly Transform _parent;
        private readonly System.Action<GameObject> _onCreate;
        private readonly Stack<GameObject>[] _free;

        // Makes prewarm copies of every prefab at once. onCreate runs once on each new instance.
        public PrefabPool(GameObject[] prefabs, Transform parent, int prewarm, System.Action<GameObject> onCreate = null)
        {
            _prefabs = prefabs;
            _parent = parent;
            _onCreate = onCreate;
            _free = new Stack<GameObject>[prefabs.Length];
            for (int i = 0; i < prefabs.Length; i++)
            {
                _free[i] = new Stack<GameObject>(prewarm);
                for (int copy = 0; copy < prewarm; copy++)
                {
                    _free[i].Push(CreateInactive(i));
                }
            }
        }

        // The instance comes back inactive, so it can be put in place before it shows.
        public GameObject Take(int prefabIndex)
        {
            return _free[prefabIndex].Count > 0 ? _free[prefabIndex].Pop() : CreateInactive(prefabIndex);
        }

        public void Return(int prefabIndex, GameObject instance)
        {
            instance.SetActive(false);
            _free[prefabIndex].Push(instance);
        }

        private GameObject CreateInactive(int prefabIndex)
        {
            GameObject instance = Object.Instantiate(_prefabs[prefabIndex], _parent);
            _onCreate?.Invoke(instance);
            instance.SetActive(false);
            return instance;
        }
    }
}
