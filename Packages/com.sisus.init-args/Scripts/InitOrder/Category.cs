using UnityEngine;

namespace Sisus.Init
{
	/// <summary>
	/// Specifies the category options for the <see cref="InitOrderAttribute"/>.
	/// </summary>
	public enum Category
	{
		ServiceInitializer = -30000,
		Initializer = -29000,
		Service = -20000,
		Default = 0,
		Component = 20000
	}

	internal static class CategoryExtensions
	{
		public static Vector2Int GetDefaultExecutionOrderRange(this Category category) => category switch
		{
			Category.ServiceInitializer => new(-30999, (int)Category.ServiceInitializer),
			Category.Initializer => new((int)Category.ServiceInitializer + 1, (int)Category.Initializer),
			Category.Service => new((int)Category.Initializer + 1, (int)Category.Service),
			_ => new((int)Category.Default + 1, (int)Category.Component)
		};
	}
}