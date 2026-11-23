using System;
using System.Collections.Generic;
using Sisus.Init;

namespace Init.Demo.Tests
{
	/// <summary>
	/// Temporarily overrides a set of global services and restores them when disposed.
	/// </summary>
	public class ScopedServices : IDisposable
	{
		readonly Dictionary<Type, IDisposable> activeServices = new();

		public ScopedServices Add<T>(T service)
		{
			if(activeServices.TryGetValue(typeof(T), out var existing))
			{
				existing.Dispose();
				activeServices.Remove(typeof(T));
			}

			activeServices.Add(typeof(T), new ScopedService<T>(service));
			return this;
		}

		public void Dispose()
		{
			foreach(var disposable in activeServices.Values)
			{
				disposable.Dispose();
			}

			activeServices.Clear();
		}
	}

	/// <summary>
	/// Temporarily overrides a global service and restores it when disposed.
	/// </summary>
	/// <typeparam name="T"> The defining type of the service. </typeparam>
	public readonly struct ScopedService<T> : IDisposable
	{
		readonly T previous;

		/// <summary>
		/// Temporarily overrides a global service and restores it when disposed.
		/// </summary>
		/// <param name="service"> The service to temporarily set. </param>
		public ScopedService(T service)
		{
			previous = Service<T>.Instance;
			Service.Set(service);
		}

		public void Dispose()
		{
			if(previous is not null)
			{
				Service.Set(previous);
			}
			else
			{
				Service.Unset<T>();
			}
		}
	}
}