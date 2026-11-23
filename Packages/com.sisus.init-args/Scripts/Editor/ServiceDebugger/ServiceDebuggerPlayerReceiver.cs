using System;
using UnityEditor.Networking.PlayerConnection;
using UnityEngine;
using UnityEngine.Networking.PlayerConnection;

namespace Sisus.Init.EditorOnly.Internal
{
	/// <summary>
	/// Receives the messages that <see cref="EditorConnection"/> delivers, and passes them on to whoever is listening.
	/// </summary>
	/// <remarks>
	/// <see cref="EditorConnection"/> stores its callbacks as persistent listeners of a <see cref="UnityEngine.Events.UnityEvent"/>,
	/// which refuses a callback whose target does not derive from <see cref="UnityEngine.Object"/>. This is the
	/// object that the callbacks are on, so that a plain class can listen to the connection through it.
	/// </remarks>
	internal sealed class ServiceDebuggerPlayerReceiver : ScriptableObject
	{
		private static ServiceDebuggerPlayerReceiver instance;

		public static event Action<MessageEventArgs> SnapshotMessageReceived;
		public static event Action<int> PlayerDisconnected;

		/// <summary>
		/// Starts receiving the messages. Does nothing if that has been done already.
		/// </summary>
		public static void EnsureRegistered()
		{
			if(instance)
			{
				return;
			}

			instance = CreateInstance<ServiceDebuggerPlayerReceiver>();
			instance.hideFlags = HideFlags.HideAndDontSave;

			var connection = EditorConnection.instance;
			connection.Register(Sisus.Init.Internal.ServiceDebuggerProtocol.Snapshot, instance.OnSnapshotMessage);
			connection.RegisterDisconnection(instance.OnPlayerDisconnected);
		}

		private void OnSnapshotMessage(MessageEventArgs args) => SnapshotMessageReceived?.Invoke(args);
		private void OnPlayerDisconnected(int playerId) => PlayerDisconnected?.Invoke(playerId);
	}
}