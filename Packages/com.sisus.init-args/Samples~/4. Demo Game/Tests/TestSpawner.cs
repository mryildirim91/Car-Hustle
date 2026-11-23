using NUnit.Framework;
using Sisus.Init;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;

namespace Init.Demo.Tests
{
	/// <summary>
	/// Unit tests for <see cref="Spawner"/>.
	/// </summary>
	public sealed class TestSpawner : UnitTests
	{
		private SpawnerSettings spawnerSettings;
		private string prefabInstanceName;
		private Spawner spawner;
		private IUpdate updateable;

		protected override void OnSetup()
		{
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

			const string prefabName = "Spawned";
			var prefab = new GameObject(prefabName);
			prefabInstanceName = prefabName + "(Clone)";
			spawnerSettings = new();
			var gameObjectBuilder = new EditModeGameObjectBuilder(prefab);
			spawner = new(spawnerSettings, new FakeTrackable(), new FakeLevel(), TimeProvider, gameObjectBuilder);
			spawner.CoroutineRunner = CoroutineRunner;
			updateable = spawner;
		}

		protected override void OnTearDown()
		{
			spawner = null;
			updateable = null;
		}

		[Test]
		public void SpawnsObject()
		{
			Assert.IsNull(GameObject.Find(prefabInstanceName));

			TimeProvider.Time = spawnerSettings.MaxSpawnInterval + 1f;

			updateable.Update(spawnerSettings.MaxSpawnInterval + 1f);

			CoroutineRunner.MoveAllNext(true);

			Assert.IsNotNull(GameObject.Find(prefabInstanceName));
		}

		[Test]
		public void DespawnsObject()
		{
			Assert.IsNull(GameObject.Find(prefabInstanceName));

			TimeProvider.Time = spawnerSettings.MaxSpawnInterval + 1f;

			updateable.Update(spawnerSettings.MaxSpawnInterval + 1f);

			CoroutineRunner.MoveAllNext(true);

			Assert.IsNotNull(GameObject.Find(prefabInstanceName));

			TimeProvider.Time += spawnerSettings.LifeTime + 1f;

			CoroutineRunner.MoveAllToEnd();

			Assert.IsNull(GameObject.Find(prefabInstanceName));
		}

		private class FakeTrackable : ITrackable
		{
			public Vector2 Position => Vector2.zero;
			public event UnityAction PositionChanged { add { } remove { } }
		}

		private class FakeLevel : ILevel
		{
			public RectInt Bounds => new(0, 0, 10, 10);
		}
	}
}