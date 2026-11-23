using UnityEngine;

namespace Init.Demo.Tests
{
    /// <summary>
    /// Fake implementation of <see cref="IDeadly"/> used during unit testing.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class FakeDeadly : MonoBehaviour, IDeadly { }
}