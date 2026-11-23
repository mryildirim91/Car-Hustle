using System;
using System.Collections.Generic;
using Sisus.Init.Internal;
using UnityEditor;
using UnityEditor.Networking.PlayerConnection;
using UnityEngine.Networking.PlayerConnection;

namespace Sisus.Init.EditorOnly.Internal
{
	/// <summary>
	/// The Editor's end of the connection to a Development Build, which the Service Debugger window uses to
	/// receive the <see cref="ServiceDebuggerSnapshot"/>s that the build sends.
	/// </summary>
	/// <remarks>
	/// Uses the same <see cref="EditorConnection"/> as the Console and the Profiler windows. It is the build that
	/// connects to the Editor - which a Development Build does when "Autoconnect Profiler" is enabled in the Build
	/// Settings - so a player that does not show up in <see cref="GetPlayers"/> was not built with it, or is not
	/// running.
	/// </remarks>
	internal sealed class ServiceDebuggerPlayerClient
	{
		private readonly ServiceDebuggerProtocol.ChunkAssembler assembler = new();
		private bool registered;
		private static bool connectionInitialized;
		private double lastSubscribeTime;

		/// <summary> How many times the build has been asked to start sending snapshots since attaching. </summary>
		public int SubscribeCount { get; private set; }

		/// <summary> The id of the player that the client is attached to; <see cref="NoPlayer"/> if none. </summary>
		public int PlayerId { get; private set; } = NoPlayer;

		public const int NoPlayer = int.MinValue;

		public bool IsAttached => PlayerId != NoPlayer;

		/// <summary> The most recent snapshot that has been received, if any. </summary>
		public ServiceDebuggerSnapshot Latest { get; private set; }

		/// <summary> When <see cref="Latest"/> was received, as <see cref="EditorApplication.timeSinceStartup"/>. </summary>
		public double LatestReceivedTime { get; private set; }

		/// <summary> Raised when a snapshot has been received, or when the player has disconnected. </summary>
		public event Action Changed;

		/// <summary>
		/// Initializes the connection once. Doing so again later could discard what has been registered to it.
		/// </summary>
		private static void EnsureInitialized()
		{
			if(!connectionInitialized)
			{
				connectionInitialized = true;
				EditorConnection.instance.Initialize();
			}
		}

		public static List<(int Id, string Name)> GetPlayers()
		{
			var results = new List<(int, string)>();
			EnsureInitialized();
			var connection = EditorConnection.instance;
			foreach(var player in connection.ConnectedPlayers)
			{
				results.Add((player.playerId, player.name));
			}

			return results;
		}

		public static string GetPlayerName(int playerId)
		{
			foreach(var player in GetPlayers())
			{
				if(player.Id == playerId)
				{
					return player.Name;
				}
			}

			return "Player " + playerId;
		}

		public void Attach(int playerId)
		{
			if(IsAttached)
			{
				Detach();
			}

			EnsureInitialized();

			if(!registered)
			{
				registered = true;
				ServiceDebuggerPlayerReceiver.EnsureRegistered();
				ServiceDebuggerPlayerReceiver.SnapshotMessageReceived += OnSnapshotMessage;
				ServiceDebuggerPlayerReceiver.PlayerDisconnected += OnPlayerDisconnected;
			}

			PlayerId = playerId;
			Latest = null;
			assembler.Reset();
			SubscribeCount = 0;
			SendSubscribe();
		}

		private void SendSubscribe()
		{
			SubscribeCount++;
			lastSubscribeTime = EditorApplication.timeSinceStartup;
			EditorConnection.instance.Send(ServiceDebuggerProtocol.Subscribe, Array.Empty<byte>(), PlayerId);
		}

		/// <summary>
		/// Asks the build again to start sending snapshots for as long as it has not sent any. A message to a
		/// player that has only just connected can go unanswered, and asking costs next to nothing.
		/// </summary>
		public void Update()
		{
			if(IsAttached && Latest is null && EditorApplication.timeSinceStartup - lastSubscribeTime >= 1d)
			{
				SendSubscribe();
			}
		}

		public void Detach()
		{
			if(IsAttached)
			{
				// The player may already be gone.
				try
				{
					EditorConnection.instance.Send(ServiceDebuggerProtocol.Unsubscribe, Array.Empty<byte>(), PlayerId);
				}
				catch(Exception) { }
			}

			PlayerId = NoPlayer;
			Latest = null;
			assembler.Reset();

			if(registered)
			{
				registered = false;
				ServiceDebuggerPlayerReceiver.SnapshotMessageReceived -= OnSnapshotMessage;
				ServiceDebuggerPlayerReceiver.PlayerDisconnected -= OnPlayerDisconnected;
			}
		}

		public void RequestClearExceptions()
		{
			if(IsAttached)
			{
				EditorConnection.instance.Send(ServiceDebuggerProtocol.ClearExceptions, Array.Empty<byte>(), PlayerId);
			}
		}

		private void OnSnapshotMessage(MessageEventArgs args)
		{
			if(args.playerId != PlayerId)
			{
				return;
			}

			if(assembler.TryAdd(args.data, out var complete) && ServiceDebuggerProtocol.TryDecode(complete, out var snapshot))
			{
				Latest = snapshot;
				LatestReceivedTime = EditorApplication.timeSinceStartup;
				Changed?.Invoke();
			}
		}

		private void OnPlayerDisconnected(int playerId)
		{
			if(playerId != PlayerId)
			{
				return;
			}

			// Ignore a notification about a player that is still connected.
			foreach(var player in EditorConnection.instance.ConnectedPlayers)
			{
				if(player.playerId == playerId)
				{
					return;
				}
			}

			PlayerId = NoPlayer;
			Latest = null;
			assembler.Reset();
			Changed?.Invoke();
		}
	}
}