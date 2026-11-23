using NUnit.Framework;
using Sisus.Init;

namespace Init.Demo.Tests
{
	/// <summary>
	/// Base class for classes containing unit tests.
	/// </summary>
	/// <remarks>
	/// Overrides <see cref="ILogger"/>, <see cref="ITimeProvider"/>, and <see cref="ICoroutineRunner"/> global services
	/// for the duration of the tests, and provides access to them via <see cref="Logger"/>, <see cref="TimeProvider"/>,
	/// and <see cref="CoroutineRunner"/>.
	/// </remarks>
	public abstract class UnitTests
	{
		private readonly ScopedServices testServices = new();

		protected TestLogger Logger { get; } =  new();
		protected TestTimeProvider TimeProvider { get; } =  new();
		protected EditorCoroutineRunner CoroutineRunner { get; } = new();

		[SetUp]
		public void Setup()
		{
			testServices.Add<ILogger>(Logger);
			testServices.Add<ITimeProvider>(TimeProvider);
			testServices.Add<ICoroutineRunner>(CoroutineRunner);
			OnSetup();
		}

		[TearDown]
		public void TearDown()
		{
			OnTearDown();
			CoroutineRunner.Dispose();
			testServices.Dispose();
		}

		protected virtual void OnSetup() { }
		protected virtual void OnTearDown() { }
	}
}