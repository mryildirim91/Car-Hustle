using System;
using System.Collections.Generic;
using Sisus.Init.Internal;
using UnityEditor;
using UnityEngine;

namespace Sisus.Init.EditorOnly
{
	/// <summary>
	/// The <see cref="IInitOrderCategory"/> covering all non-abstract <see cref="IInitializer"/> types
	/// whose client is not a service. Occupies the <see cref="Category.Initializer"/> band.
	/// </summary>
	/// <seealso cref="ServiceInitializerInitOrderCategory"/>
	internal class InitializerInitOrderCategory : IInitOrderCategory
	{
		internal const string CategoryName = "Initializers";

		public virtual string Name => CategoryName;
		public virtual Vector2Int DefaultExecutionOrderRange => Category.Initializer.GetDefaultExecutionOrderRange();
		public bool AutoOptimize { get; set; }

		public IEnumerable<Type> EnumerateCandidateTypes()
		{
			foreach(var type in TypeCache.GetTypesDerivedFrom<IInitializer>())
			{
				if(!type.IsAbstract && !type.ContainsGenericParameters && BelongsInCategory(type))
				{
					yield return type;
				}
			}
		}

		public IEnumerable<Type> GetDependencyTypes(Type type)
			=> InitializerUtility.TryGetClientAndInitArgumentTypes(type, out _, out Type[] initArgumentTypes) ? initArgumentTypes : Type.EmptyTypes;

		public Type GetClientType(Type type) => InitializerUtility.TryGetClientAndInitArgumentTypes(type, out Type clientType, out _) ? clientType : typeof(object);

		/// <summary>
		/// Determines whether an initializer with the given client type belongs to this category.
		/// </summary>
		private protected virtual bool BelongsInCategory(Type type) => !ServiceAttributeUtility.concreteTypes.ContainsKey(GetClientType(type));
	}
}