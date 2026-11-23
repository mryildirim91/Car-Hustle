using System;
using Object = UnityEngine.Object;

namespace Sisus.Init
{
	/// <summary>
	/// The exception that is thrown when the initialization of a client has failed.
	/// </summary>
	public class ClientInitFailedException : InitArgsException
	{
		internal Type ConcreteType { get; }

		internal ClientInitFailedException(Type concreteType, string message) : base(message) => ConcreteType = concreteType;
		internal ClientInitFailedException(Type concreteType, string message, Object context) : base(message, context) => ConcreteType = concreteType;
		internal ClientInitFailedException(Type concreteType, string message, Exception innerException, Object context = null) : base(message, innerException, context) => ConcreteType = concreteType;
	}
}