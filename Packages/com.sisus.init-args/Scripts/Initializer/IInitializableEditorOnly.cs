#if DEBUG
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Sisus.Init.Internal;

namespace Sisus.Init.EditorOnly
{
	public interface IInitializableEditorOnly : IInitializable
	{
		[MaybeNull]
		IInitializer Initializer { get; set; }

		bool CanInitSelfWhenInactive { get; }

		/// <remarks>
		/// Exists for backwards compatibility only; use IArgs.InitState instead.
		/// </remarks>
		[EditorBrowsable(EditorBrowsableState.Never)]
		new InitState InitState => ((IArgs)this).InitState;

		string NullGuardFailedMessage { get => ""; set { } }

		/// <summary>
		/// Gets a value indicating whether the client is able to defer its own initialization until all the services
		/// that it depends on have become available, when it has been configured to do so using [Init(WaitForServices = true)].
		/// </summary>
		bool SupportsDeferredInit => true;
	}
}
#endif