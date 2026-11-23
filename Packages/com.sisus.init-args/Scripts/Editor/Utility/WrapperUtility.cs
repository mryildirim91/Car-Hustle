using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using Object = UnityEngine.Object;

namespace Sisus.Init.EditorOnly.Internal
{
	internal static class WrapperUtility
	{
		/// <summary>
		/// Gets a value indicating whether the type of the object wrapped by the <paramref name="wrapper"/>
		/// has any constructors that accept arguments.
		/// <para>
		/// If it does, the wrapped object can be initialized using constructor injection, by attaching an
		/// <see cref="IInitializer">Initializer</see>. If it does not, the wrapped object must either be
		/// serialized by Unity, or created by the wrapper itself.
		/// </para>
		/// </summary>
		internal static bool WrappedObjectHasConstructorsWithParameters([DisallowNull] Object wrapper)
			=> TryGetGetWrappedObjectType(wrapper, out var wrappedObjectType)
				&& wrappedObjectType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Any(c => c.GetParameters().Length is not 0);

		internal static bool TryGetGetWrappedObjectType([DisallowNull] Object wrapper, [MaybeNullWhen(false), NotNullWhen(true)] out Type result)
		{
			var wrapperType = wrapper.GetType();
			if(TryGetGetWrappedObjectType(wrapperType, out result))
			{
				return true;
			}

			if(wrapper is IWrapper { WrappedObject: { } wrappedObject } )
			{
				result = wrappedObject.GetType();
				return true;
			}

			return false;
		}

		internal static bool TryGetGetWrappedObjectType([DisallowNull] Type wrapperType, [MaybeNullWhen(false), NotNullWhen(true)] out Type result)
		{
			foreach(var interfaceType in wrapperType.GetInterfaces())
			{
				if(!interfaceType.IsGenericType)
				{
					continue;
				}

				var genericTypeDefinition = interfaceType.IsGenericTypeDefinition ? interfaceType : interfaceType.GetGenericTypeDefinition();
				if(genericTypeDefinition == typeof(IWrapper<>))
				{
					result = interfaceType.GetGenericArguments()[0];
					return true;
				}
			}

			result = null;
			return false;
		}
	}
}