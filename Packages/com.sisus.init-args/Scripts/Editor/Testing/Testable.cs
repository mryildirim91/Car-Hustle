using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Sisus.Init.Internal;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Sisus.Init.Testing
{
	/// <summary>
	/// A class that wraps a <see cref="Component"/> and can be used
	/// to invoke Unity event functions on it using reflection.
	/// <para>
	/// This can be useful for unit testing components in Edit Mode.
	/// </para>
	/// </summary>
	/// <typeparam name="TClient"></typeparam>
	public sealed class Testable<TClient> : Testable where TClient : Component
	{
		public Testable(GameObject gameObject, bool invokeAllInitMethods = true) : base(gameObject, false)
		{
			if(!invokeAllInitMethods || !gameObject.activeInHierarchy || Application.isPlaying)
			{
				return;
			}

			Awake<TClient>();
			OnEnable<TClient>();
			Start<TClient>();
		}

		public void RaiseEvent(string eventName, params object[] args) => RaiseEvent<TClient>(eventName, args);

		public override void Awake() => Awake<TClient>();
		public override void OnEnable() => OnEnable<TClient>();
		public override void Start() => Start<TClient>();
		public override void Update(int times = 1) => Update<TClient>(times);
		public override void FixedUpdate(int times = 1) => FixedUpdate<TClient>(times);

		public static implicit operator TClient(Testable<TClient> testable) => testable.GetComponent<TClient>();
		public static implicit operator bool(Testable<TClient> testable) => testable.GetComponent<TClient>();
	}

	/// <summary>
	/// A class that wraps a <see cref="GameObject"/> and can be used
	/// to invoke Unity event functions on <see cref="Component">components</see>
	/// found on the <see cref="GameObject"/> using reflection.
	/// <para>
	/// This can be useful for unit testing components in Edit Mode.
	/// </para>
	/// </summary>
	public class Testable : IDisposable
	{
		[NotNull] public readonly GameObject gameObject;
		[NotNull] public readonly Transform transform;
		[NotNull] private readonly List<TestableComponent> components;

		public string tag { get => gameObject ? gameObject.tag : ""; set => gameObject.tag = value; }
		public string name { get => gameObject ? gameObject.name : ""; set => gameObject.name = value; }
		public int layer { get => gameObject ? gameObject.layer : 0; set => gameObject.layer = value; }

		public Testable(string name, bool invokeAllInitMethods = true) : this(new GameObject(name), invokeAllInitMethods) { }

		public Testable([DisallowNull] GameObject gameObject, bool invokeAllInitMethods = true)
		{
			this.gameObject = gameObject;
			transform = gameObject.transform;

			components = new();

			foreach(var component in gameObject.GetComponentsNonAlloc<Component>())
			{
				if(component)
				{
					components.Add(new(component));
				}
			}

			components.Sort();

			if(!gameObject.activeInHierarchy || !invokeAllInitMethods || Application.isPlaying)
			{
				return;
			}

			foreach(var component in components)
			{
				if(!component.executesInEditMode && component.component is MonoBehaviour)
				{
					component.ExecuteAwake();
					component.ExecuteOnEnable();
					component.ExecuteStart();
				}
			}
		}

		public static Testable<TComponent> Create<TComponent>(string name = null, bool invokeAllInitMethods = true) where TComponent : Component
			=> new(new GameObject<TComponent>(name ?? nameof(TComponent)), invokeAllInitMethods);

		public static Testable Create<TFirstComponent, TSecondComponent>(string name = null, bool invokeAllInitMethods = true) where TFirstComponent : Component where TSecondComponent : Component
			=> new(new GameObject<TFirstComponent, TSecondComponent>(name ?? nameof(TFirstComponent)), invokeAllInitMethods);

		public static Testable Create<TFirstComponent, TSecondComponent, TThirdComponent>(string name = null, bool invokeAllInitMethods = true) where TFirstComponent : Component where TSecondComponent : Component where TThirdComponent : Component
			=> new(new GameObject<TFirstComponent, TSecondComponent, TThirdComponent>(name ?? nameof(TFirstComponent)), invokeAllInitMethods);

		public void Awake<TComponent>()
		{
			foreach(var component in components)
			{
				if(component.component is TComponent)
				{
					component.ExecuteAwake();
				}
			}
		}

		public virtual void Awake()
		{
			foreach(var component in components)
			{
				component.ExecuteAwake();
			}
		}

		public void OnEnable<TComponent>()
		{
			foreach(var component in components)
			{
				if(component.component is TComponent)
				{
					component.ExecuteOnEnable();
				}
			}
		}

		public virtual void OnEnable()
		{
			foreach(var component in components)
			{
				component.ExecuteOnEnable();
			}
		}
	
		public void Start<TComponent>()
		{
			foreach(var component in components)
			{
				if(component.component is TComponent)
				{
					component.ExecuteStart();
				}
			}
		}

		public virtual void Start()
		{
			foreach(var component in components)
			{
				component.ExecuteStart();
			}
		}

		public void OnTriggerEnter(Collider other)
		{
			foreach(var component in components)
			{
				component.ExecuteOnTriggerEnter(other);
			}
		}

		public void OnCollisionEnter(Collision other)
		{
			foreach(var component in components)
			{
				component.ExecuteOnCollisionEnter(other);
			}
		}

		public void OnCollisionExit(Collision other)
		{
			foreach(var component in components)
			{
				component.ExecuteOnCollisionExit(other);
			}
		}

		public void OnCollisionStay(Collision other)
		{
			foreach(var component in components)
			{
				component.ExecuteOnCollisionStay(other);
			}
		}

		public void OnCollisionEnter2D(Collision2D other)
		{
			foreach(var component in components)
			{
				component.ExecuteOnCollisionEnter2D(other);
			}
		}

		public void OnCollisionExit2D(Collision2D other)
		{
			foreach(var component in components)
			{
				component.ExecuteOnCollisionExit2D(other);
			}
		}

		public void OnCollisionStay2D(Collision2D other)
		{
			foreach(var component in components)
			{
				component.ExecuteOnCollisionStay2D(other);
			}
		}

		public void OnTriggerExit(Collider other)
		{
			foreach(var component in components)
			{
				component.ExecuteOnTriggerExit(other);
			}
		}

		public void OnTriggerStay(Collider other)
		{
			foreach(var component in components)
			{
				component.ExecuteOnTriggerStay(other);
			}
		}

		public void Update<TComponent>(int times = 1)
		{
			for(int i = 0; i < times; i++)
			{
				foreach(var component in components)
				{
					if(component.component is TComponent)
					{
						component.ExecuteUpdate();
					}
				}
			}
		}

		public virtual void Update(int times = 1)
		{
			for(int i = 0; i < times; i++)
			{
				foreach(var component in components)
				{
					component.ExecuteUpdate();
				}
			}
		}

		public void FixedUpdate<TComponent>(int times = 1)
		{
			for(int i = 0; i < times; i++)
			{
				foreach(var component in components)
				{
					if(component.component is TComponent)
					{
						component.ExecuteFixedUpdate();
					}
				}
			}
		}

		public virtual void FixedUpdate(int times = 1)
		{
			for(int i = 0; i < times; i++)
			{
				foreach(var component in components)
				{
					component.ExecuteFixedUpdate();
				}
			}
		}

		public void Reset()
		{
			foreach(var component in components)
			{
				component.ExecuteReset();
			}
		}

		public void OnValidate()
		{
			foreach(var component in components)
			{
				component.ExecuteOnValidate();
			}
		}

		public Testable SetActive(bool value)
		{
			gameObject.SetActive(value);
			return this;
		}

		public T GetComponent<T>() where T : class => gameObject ? gameObject.GetComponent<T>() : null;
		
		public Component GetComponent(Type type) => gameObject ? gameObject.GetComponent(type) : null;

		public bool TryGetComponent<T>([MaybeNullWhen(false), NotNullWhen(true)] out T component) where T : class
		{
			if(gameObject && gameObject.TryGetComponent(out component))
			{
				return true;
			}

			component = null;
			return false;
		}

		public T AddComponent<T>(bool invokeInitFunctions = true) where T : Component
		{
			T component = gameObject.AddComponent<T>();
			var testable = new TestableComponent(component);

			components.Add(testable);

			if(!gameObject.activeInHierarchy || !invokeInitFunctions || !testable.executesInEditMode || Application.isPlaying)
			{
				return component;
			}

			testable.ExecuteAwake();
			testable.ExecuteOnEnable();
			testable.ExecuteStart();

			return component;
		}

		/// <summary>
		/// Destroys the GameObject that is wrapped by this <see cref="Testable"/> object.
		/// </summary>
		/// <param name="invokeRelatedEventFunctions"> If <see langword="true"/> then
		/// the OnDisable and OnDestroy event functions will be invoked on
		/// all <see cref="Component">components</see> that are attached to the
		/// <see cref="GameObject"/> before it is destroyed. </param>
		public void Destroy(bool invokeRelatedEventFunctions = true)
		{
			if(invokeRelatedEventFunctions && !Application.isPlaying)
			{
				foreach(var component in components)
				{
					if(!component.executesInEditMode)
					{
						if(gameObject.activeInHierarchy && component.Enabled)
						{
							component.ExecuteOnDisable();
						}
						component.ExecuteOnDestroy();
					}
				}
			}

			if(Application.isPlaying)
			{
				Object.Destroy(gameObject);
				return;
			}

			Object.DestroyImmediate(gameObject);
		}

		public void Dispose()
		{
			if(!gameObject)
			{
				return;
			}

			Destroy();
		}

		public void RaiseEvent<TComponent>(string eventName, params object[] args) where TComponent : Component
		{
			foreach(var testableComponent in components)
			{
				if(testableComponent.component is TComponent)
				{
					testableComponent.RaiseEvent(eventName, args);
				}
			}
		}

		public static implicit operator bool(Testable testable) => testable.gameObject;
		public static implicit operator GameObject(Testable testable) => testable.gameObject;
		public static implicit operator Transform(Testable testable) => testable.transform;

		private sealed class TestableComponent : IComparable<TestableComponent>
		{
			private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

			public readonly Component component;
			public readonly Type componentType;
			public readonly bool executesInEditMode;

			public bool Enabled => !(component is Behaviour behaviour) || behaviour.enabled;

			public TestableComponent(Component component)
			{
				this.component = component;
				componentType = component.GetType();
				executesInEditMode = component.GetType().IsDefined(typeof(ExecuteAlways), false);
			}

			public void ExecuteAllInitFunctions()
			{
				ExecuteAwake();
				ExecuteOnEnable();
				ExecuteStart();
			}

			public void ExecuteAwake() => Execute("Awake");
			public void ExecuteOnEnable() => Execute("OnEnable");
			public void ExecuteStart() => Execute("Start");

			public void ExecuteUpdate() => Execute("Update");
			public void ExecuteFixedUpdate() => Execute("FixedUpdate");
			public void ExecuteLateUpdate() => Execute("LateUpdate");

			public void ExecuteOnDisable() => Execute("OnDisable");
			public void ExecuteOnDestroy() => Execute("OnDestroy");

			public void ExecuteOnCollisionEnter(Collision other) => Execute("OnCollisionEnter", new[] { typeof(Collision) }, new object[] { other });
			public void ExecuteOnCollisionExit(Collision other) => Execute("OnCollisionExit", new[] { typeof(Collision) }, new object[] { other });
			public void ExecuteOnCollisionStay(Collision other) => Execute("OnCollisionStay", new[] { typeof(Collision) }, new object[] { other });

			public void ExecuteOnCollisionEnter2D(Collision2D other) => Execute("OnCollisionEnter2D", new[] { typeof(Collision2D) }, new object[] { other });
			public void ExecuteOnCollisionExit2D(Collision2D other) => Execute("OnCollisionExit2D", new[] { typeof(Collision2D) }, new object[] { other });
			public void ExecuteOnCollisionStay2D(Collision2D other) => Execute("OnCollisionStay2D", new[] { typeof(Collision2D) }, new object[] { other });

			public void ExecuteOnTriggerEnter(Collider other) => Execute("OnTriggerEnter", new[] { typeof(Collider) }, new object[] { other });
			public void ExecuteOnTriggerExit(Collider other) => Execute("OnTriggerExit", new[] { typeof(Collider) }, new object[] { other });
			public void ExecuteOnTriggerStay(Collider other) => Execute("OnTriggerStay", new[] { typeof(Collider) }, new object[] { other });

			public void ExecuteReset() => Execute("Reset");
			public void ExecuteOnValidate() => Execute("OnValidate");

			public void RaiseEvent(string eventName, params object[] parameters)
			{
				// Event backed by auto-generated delegate field:
				if(GetField(eventName) is { } delegateField)
				{
					var @delegate = (Delegate)delegateField.GetValue(delegateField.IsStatic ? null : component);
					@delegate.DynamicInvoke(component, parameters);
					return;
				}

				// Event with custom event accessors:
				if(GetEvent(eventName) is { } eventInfo)
				{
					var raiseMethod = eventInfo.GetRaiseMethod();
					var @delegate = (Delegate)raiseMethod.Invoke(raiseMethod.IsStatic ? null : component, null);
					@delegate.DynamicInvoke(parameters);
					return;
				}

				throw new ArgumentException($"Event {componentType.Name}.{eventName} not found.");
			}

			private MethodInfo GetMethod(string methodName) => GetMethod(methodName, Type.EmptyTypes);
			private MethodInfo GetMethod(string methodName, Type[] argumentTypes) => componentType.GetMethod(methodName, Flags, null, CallingConventions.Any, argumentTypes, null);
			private FieldInfo GetField(string fieldName) => componentType.GetField(fieldName, Flags) ?? componentType.GetField(fieldName, StaticFlags);
			private EventInfo GetEvent(string eventName) => componentType.GetEvent(eventName, Flags) ?? componentType.GetEvent(eventName, StaticFlags);

			private void Execute(string methodName) => GetMethod(methodName)?.Invoke(component, null);
			private void Execute(string methodName, Type[] parameterTypes, object[] parameters) => GetMethod(methodName, parameterTypes)?.Invoke(component, parameters);

			public int CompareTo(TestableComponent other)
			{
				if(other is null)
				{
					return Random.Range(0, 2) == 0 ? -1 : 1;
				}

				int a = ScriptExecutionOrder();
				int b = other.ScriptExecutionOrder();

				if(a == b)
				{
					return Random.Range(0, 2) == 0 ? -1 : 1;
				}
				return a.CompareTo(b);
			}

			private int ScriptExecutionOrder()
			{
				if(component is not MonoBehaviour monoBehaviour)
				{
					return int.MaxValue;
				}

				var monoScript = MonoScript.FromMonoBehaviour(monoBehaviour);
				if(!monoScript)
				{
					return int.MaxValue;
				}

				return MonoImporter.GetExecutionOrder(monoScript);
			}
		}
	}
}