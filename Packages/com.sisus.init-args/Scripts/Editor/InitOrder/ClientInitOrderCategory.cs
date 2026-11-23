using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using JetBrains.Annotations;
using Sisus.Init.Internal;
using UnityEditor;
using UnityEngine;

namespace Sisus.Init.EditorOnly
{
	/// <summary>
	/// The <see cref="IInitOrderCategory"/> covering concrete types that implement
	/// <see cref="IInitializable{TArgument}">IInitializable&lt;T...&gt;</see> and are not services.
	/// <para>
	/// Wrapper components that implement <see cref="IWrapper{TWrapped}"/> are also covered, with the
	/// dependencies of the wrapped plain old class object determined based on its constructor parameters.
	/// </para>
	/// </summary>
	/// <remarks>
	/// Only execution orders of components that define Awake or OnEnable are optimized automatically.
	/// </remarks>
	/// <seealso cref="ServiceInitOrderCategory"/>
	[MeansImplicitUse(ImplicitUseKindFlags.InstantiatedNoFixedConstructorSignature)]
	internal class ClientInitOrderCategory : IInitOrderCategory
	{
		internal const string CategoryName = "Clients";

		public virtual string Name => CategoryName;
		public virtual Vector2Int DefaultExecutionOrderRange => Category.Component.GetDefaultExecutionOrderRange();
		public bool AutoOptimize { get; set; }

		public IEnumerable<Type> EnumerateCandidateTypes()
		{
			foreach(var type in TypeCache.GetTypesDerivedFrom<IOneArgument>()
				.Concat(TypeCache.GetTypesDerivedFrom<ITwoArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<IThreeArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<IFourArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<IFiveArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<ISixArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<ISevenArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<IEightArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<INineArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<ITenArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<IElevenArguments>())
				.Concat(TypeCache.GetTypesDerivedFrom<ITwelveArguments>()).Distinct())
			{
				if(type.IsAbstract || TypeUtility.IsBaseType(type) || !typeof(MonoBehaviour).IsAssignableFrom(type) || type.ContainsGenericParameters || TypeUtility.IsInternal(type))
				{
					continue;
				}

				if(!BelongsInCategory(type))
				{
					continue;
				}

				// Wrapper components are only supported when the type of the wrapped object
				// can be determined via the generic argument of the IWrapper<TWrapped> interface.
				if(typeof(IWrapper).IsAssignableFrom(type))
				{
					if(!TryGetWrappedObjectDependencies(type, out _) && !type.IsDefined(typeof(InitAfterAttribute), inherit: false))
					{
						continue;
					}
				}
				else
				{
					if(!InitializableUtility.IsInitializable(type))
					{
						if(!type.IsDefined(typeof(InitAfterAttribute), inherit: false))
						{
							continue;
						}
					}
					// Clients that don't execute any user code during the Awake or OnEnable events can be skipped;
					// their script execution order doesn't matter relative to their dependencies or dependents.
					// The requirement can be waived per-category (e.g. for services that declare an explicit
					// [InitAfter] ordering, which must be honoured regardless of their event functions).
					else if(!DefinesAwakeOrOnEnable(type) && !type.IsDefined(typeof(InitAfterAttribute), inherit: false))
					{
						continue;
					}
				}

				yield return type;
			}
		}

		public IEnumerable<Type> GetDependencyTypes(Type type)
		{
			// The dependencies of a wrapper component are the objects that get injected to the wrapped
			// plain old class object via its constructor.
			if(typeof(IWrapper).IsAssignableFrom(type))
			{
				return TryGetWrappedObjectDependencies(type, out var wrappedTypeDependencies) ? wrappedTypeDependencies : Type.EmptyTypes;
			}

			return InitializableUtility.TryGetParameterTypes(type, out Type[] initArgumentTypes) ? initArgumentTypes : Type.EmptyTypes;
		}

		public Type GetClientType(Type type) => TryGetWrappedObjectType(type, out Type wrappedType) ? wrappedType : type;

		/// <summary>
		/// Determines whether a candidate with the given client type belongs to this category.
		/// </summary>
		private protected virtual bool BelongsInCategory(Type type)
			=> !typeof(IInitializer).IsAssignableFrom(type)
				&& !ServiceAttributeUtility.concreteTypes.ContainsKey(GetClientType(type));

		/// <summary>
		/// If the given type is a wrapper component, gets the type of the plain old class object that it wraps,
		/// via the generic argument of its <see cref="IWrapper{TWrapped}"/> interface.
		/// </summary>
		internal static bool TryGetWrappedObjectType(Type type, out Type wrappedType)
		{
			if(typeof(IWrapper).IsAssignableFrom(type))
			{
				foreach(var interfaceType in type.GetInterfaces())
				{
					if(interfaceType.IsGenericType && interfaceType.GetGenericTypeDefinition() == typeof(IWrapper<>))
					{
						wrappedType = interfaceType.GetGenericArguments()[0];
						return true;
					}
				}
			}

			wrappedType = null;
			return false;
		}

		private bool TryGetWrappedObjectDependencies(Type type, out Type[] parameters)
		{
			if(TryGetWrappedObjectType(type, out var wrappedType) && (typeof(IAwake).IsAssignableFrom(wrappedType) || typeof(IOnEnable).IsAssignableFrom(wrappedType)))
			{
				parameters = GetConstructorParameterTypes(wrappedType);
				return parameters.Length > 0;
			}

			parameters = null;
			return false;

			static Type[] GetConstructorParameterTypes(Type type)
			{
				var mostParameters = Array.Empty<ParameterInfo>();
				foreach(var constructor in type.GetConstructors())
				{
					var parameters = constructor.GetParameters();
					if(parameters.Length > mostParameters.Length)
					{
						mostParameters = parameters;
					}
				}

				return mostParameters.Length > 0 ? mostParameters.Select(parameter => parameter.ParameterType).ToArray() : Type.EmptyTypes;
			}
		}

		/// <summary>
		/// Determines whether the given type - or any of its user-defined base classes - declares an
		/// Awake or OnEnable event function, or overrides <see cref="MonoBehaviourBase.OnAwake"/>.
		/// </summary>
		internal static bool DefinesAwakeOrOnEnable(Type clientType)
		{
			for(var type = clientType; !TypeUtility.IsNullOrBaseType(type); type = type.BaseType)
			{
				foreach(var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
				{
					if(method.Name is "Awake" or "OnEnable" or "OnAwake" && method.GetParameters().Length is 0)
					{
						return true;
					}
				}
			}

			return false;
		}
	}
}