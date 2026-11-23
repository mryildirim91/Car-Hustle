using System;
using Sisus.Init.Internal;
using UnityEngine;

namespace Sisus.Init.EditorOnly
{
	/// <summary>
	/// The <see cref="IInitOrderCategory"/> covering all non-abstract <see cref="IInitializer"/> types
	/// whose client is a service. Occupies the <see cref="Category.ServiceInitializer"/> band, so that
	/// service initializers always run before all other initializers.
	/// </summary>
	/// <seealso cref="InitializerInitOrderCategory"/>
	internal sealed class ServiceInitializerInitOrderCategory : InitializerInitOrderCategory
	{
		internal new const string CategoryName = "Service Initializers";

		public override string Name => CategoryName;
		public override Vector2Int DefaultExecutionOrderRange => Category.ServiceInitializer.GetDefaultExecutionOrderRange();

		private protected override bool BelongsInCategory(Type type) => ServiceAttributeUtility.concreteTypes.ContainsKey(GetClientType(type));
	}
}