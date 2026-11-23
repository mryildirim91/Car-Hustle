using UnityEngine;

namespace Init.Demo.Tests
{
    /// <summary>
    /// Fake implementation of <see cref="ICollectable"/> used during unit testing.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class FakeCollectable : MonoBehaviour, ICollectable
    {
        public bool HasBeenCollected { get; set; }

        public void Collect() => HasBeenCollected = true;
    }
}