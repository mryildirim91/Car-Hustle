#if DEBUG && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.Networking.PlayerConnection;

namespace Sisus.Init.Internal
{
	/// <summary>
	/// Lets the Service Debugger window of the Editor attach to a Development Build, like the Console and the
	/// Profiler windows do.
	/// <para>
	/// It listens on the player connection, which a Development Build opens to the Editor when
	/// "Autoconnect Profiler" is enabled in the Build Settings (or when the Editor has been connected to the
	/// player by other means, using the target dropdown of the Profiler window, say). Once the window
	/// subscribes, a <see cref="ServiceDebuggerSnapshot"/> is sent to it every second - provided that
	/// something has changed since the last one.
	/// </para>
	/// </summary>
	internal sealed class ServiceDebuggerPlayerAgent : MonoBehaviour
	{
		private const float SampleInterval = 1f;
		private const float SendInterval = 1f;

		private static ServiceDebuggerPlayerAgent instance;

		private readonly ServiceDebuggerSnapshotBuilder builder = new();
		private bool subscribed;
		private bool sendImmediately;
		private float nextSampleTime;
		private float nextSendTime;
		private string lastJson;
		private int snapshotId;
		private bool buildFailureLogged;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Initialize()
		{
			if(instance)
			{
				return;
			}

			var gameObject = new GameObject("Service Debugger Player Agent") { hideFlags = HideFlags.HideAndDontSave };
			DontDestroyOnLoad(gameObject);
			instance = gameObject.AddComponent<ServiceDebuggerPlayerAgent>();
		}

		private void OnEnable()
		{
			var connection = PlayerConnection.instance;
			connection.Register(ServiceDebuggerProtocol.Subscribe, OnSubscribe);
			connection.Register(ServiceDebuggerProtocol.Unsubscribe, OnUnsubscribe);
			connection.Register(ServiceDebuggerProtocol.ClearExceptions, OnClearExceptions);
			connection.RegisterDisconnection(OnDisconnected);
		}

		private void OnDisable()
		{
			var connection = PlayerConnection.instance;
			connection.Unregister(ServiceDebuggerProtocol.Subscribe, OnSubscribe);
			connection.Unregister(ServiceDebuggerProtocol.Unsubscribe, OnUnsubscribe);
			connection.Unregister(ServiceDebuggerProtocol.ClearExceptions, OnClearExceptions);
			connection.UnregisterDisconnection(OnDisconnected);
		}

		private void OnSubscribe(MessageEventArgs _)
		{
			subscribed = true;
			sendImmediately = true;
			lastJson = null;
		}

		private void OnUnsubscribe(MessageEventArgs _) => subscribed = false;

		private void OnDisconnected(int playerId) => subscribed = false;

		private void OnClearExceptions(MessageEventArgs _)
		{
			ServiceDebuggerExceptionRecorder.Clear();
			sendImmediately = true;
		}

		private void Update()
		{
			var time = Time.realtimeSinceStartup;

			// Nobody is watching, but how long a service has been in the process of being created is measured from
			// the first time that it is noticed, so it needs to be noticed as soon as possible.
			if(!subscribed)
			{
				if(time >= nextSampleTime)
				{
					nextSampleTime = time + SampleInterval;
					builder.SamplePendingServices();
				}

				return;
			}

			if(sendImmediately || time >= nextSendTime)
			{
				nextSendTime = time + SendInterval;
				Send(force: sendImmediately);
				sendImmediately = false;
			}
		}

		private void Send(bool force)
		{
			if(!PlayerConnection.instance.isConnected)
			{
				return;
			}

			ServiceDebuggerSnapshot snapshot;
			try
			{
				snapshot = builder.Build();
			}
			catch(System.Exception exception)
			{
				// Not logged as an exception, so as not to end up among the ones that are being recorded.
				if(!buildFailureLogged)
				{
					buildFailureLogged = true;
					UnityEngine.Debug.LogWarning("Service Debugger failed to build a snapshot: " + exception);
				}

				return;
			}

			var realtime = snapshot.realtimeSinceStartup;

			// What differs between any two snapshots, even when nothing has happened in between, is not worth sending.
			snapshot.sequence = 0;
			snapshot.realtimeSinceStartup = 0d;
			var json = JsonUtility.ToJson(snapshot);
			if(!force && json == lastJson)
			{
				return;
			}

			lastJson = json;
			snapshot.sequence = ++snapshotId;
			snapshot.realtimeSinceStartup = realtime;

			foreach(var chunk in ServiceDebuggerProtocol.Split(ServiceDebuggerProtocol.Encode(snapshot), snapshotId))
			{
				PlayerConnection.instance.Send(ServiceDebuggerProtocol.Snapshot, chunk);
			}
		}
	}
}
#endif