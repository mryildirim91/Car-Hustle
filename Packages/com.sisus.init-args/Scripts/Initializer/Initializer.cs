#pragma warning disable CS0414

using UnityEngine;
using Object = UnityEngine.Object;

namespace Sisus.Init.Internal
{
	// Base class for all Initializers; targeted by InitializerEditor.
	public abstract class Initializer : MonoBehaviour
	{
		internal abstract Object GetTarget();

		/// <summary>
		/// Gets the object that this initializer is in the middle of initializing, if it is already
		/// known what that object will be before the initialization has completed.
		/// <para>
		/// This is used by the service injector to break circular dependency chains between services
		/// that are initialized using initializers: a service that depends on the service being
		/// initialized can be handed the returned object, before its initialization has completed,
		/// instead of having to wait for an initialization that can never complete.
		/// </para>
		/// <para>
		/// Only an object whose identity will not change when its initialization completes must be returned;
		/// never an object that is going to be replaced by another instance once the initialization completes.
		/// </para>
		/// </summary>
		/// <param name="target">
		/// When this method returns, contains the object being initialized, if available; otherwise, <see langword="null"/>.
		/// </param>
		/// <returns> <see langword="true"/> if initialization is in progress and the object being initialized is known; otherwise, <see langword="false"/>. </returns>
		internal virtual bool TryGetTargetBeingInitialized(out object target)
		{
			target = null;
			return false;
		}

		#if !UNITY_2022_2_OR_NEWER
		// Helps code compile in older Unity versions where destroyCancellationToken is not available.
		public System.Threading.CancellationToken destroyCancellationToken => System.Threading.CancellationToken.None;
		#endif

		private protected void DestroySelfIfNotAsset()
		{
			if(!this)
			{
				return;
			}

			#if UNITY_EDITOR
			if(gameObject.IsAsset(resultIfSceneObjectInEditMode: true))
			{
				return;
			}
			#endif

			Destroy(this);
		}
	}
}