using UnityEngine;

namespace Init.Demo.Tests
{
    /// <summary>
    /// Fake implementation of <see cref="IResettable"/> used during unit testing.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class FakeResettable : MonoBehaviour, IResettable
    {
        public bool HasBeenReset { get; set; }

        public void ResetState() => HasBeenReset = true;
    }
}