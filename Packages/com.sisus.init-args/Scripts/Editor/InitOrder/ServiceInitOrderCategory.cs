using System;
using Sisus.Init.Internal;
using UnityEngine;

namespace Sisus.Init.EditorOnly
{
	/// <summary>
	/// The <see cref="IInitOrderCategory"/> covering concrete <see cref="IInitializable{TArgument}">IInitializable&lt;T...&gt;</see>
	/// types registered as scene and prefab-based services via <see cref="ServiceAttribute"/>, as well as any
	/// global service component that declares an explicit <see cref="InitAfterAttribute"/> ordering.
	/// </summary>
	/// <remarks>
	/// Other global services don't need to be handled by any <see cref="IInitOrderCategory"/>:
	/// they are already initialized by the service injector one-by-one in optimal order.
	/// A service that carries <see cref="InitAfterAttribute"/> is the exception - its declared ordering
	/// is expressed via script execution order, which the injector does not control, so it must be covered
	/// here regardless of how the service is loaded, and regardless of whether it declares an Awake or
	/// OnEnable event function.
	/// </remarks>
	internal sealed class ServiceInitOrderCategory : ClientInitOrderCategory
	{
		internal new const string CategoryName = "Services";

		public override string Name => CategoryName;
		public override Vector2Int DefaultExecutionOrderRange => Category.Service.GetDefaultExecutionOrderRange();

		private protected override bool BelongsInCategory(Type type)
			=> !typeof(IInitializer).IsAssignableFrom(type)
				&& ServiceAttributeUtility.concreteTypes.TryGetValue(GetClientType(type), out var serviceInfo)
				&& (serviceInfo.loadMethod is LoadMethod.FindFromScene
					|| serviceInfo.referenceType is ReferenceType.SceneBuildIndex or ReferenceType.SceneName or ReferenceType.ResourcePath
					#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
					or ReferenceType.AddressableKey
					#endif
					|| type.IsDefined(typeof(InitAfterAttribute), inherit: false));
	}
}