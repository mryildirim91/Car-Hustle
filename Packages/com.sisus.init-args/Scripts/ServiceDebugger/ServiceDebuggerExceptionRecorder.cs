#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Sisus.Init.Internal
{
	/// <summary>
	/// A clock that can be read from any thread, unlike <see cref="Time.realtimeSinceStartup"/>.
	/// </summary>
	internal static class ServiceDebuggerClock
	{
		private static readonly Stopwatch stopwatch = Stopwatch.StartNew();

		/// <summary> The number of seconds since the first time that the clock was used. </summary>
		public static double Now => stopwatch.Elapsed.TotalSeconds;
	}

	/// <summary>
	/// Keeps track of how long things have been in the same state - a service that is being created, say, or a
	/// client that is initializing - so that the ones that have been at it for too long can be marked as stalled.
	/// <para>
	/// Nothing records when creation of a service or initialization of a client started, so the time is measured
	/// from the moment that the tracker first sees it. The tracker should therefore be sampled frequently.
	/// </para>
	/// </summary>
	internal sealed class ServiceDebuggerElapsedTracker
	{
		private readonly Dictionary<string, double> firstSeenTimes = new();
		private readonly HashSet<string> touched = new();
		private readonly List<string> removeTemp = new();

		/// <summary> Starts a pass over everything that is currently in progress. </summary>
		public void Begin() => touched.Clear();

		/// <summary>
		/// Marks the item as being in progress, and gets for how many seconds it has been.
		/// </summary>
		public double Touch(string key, double now)
		{
			touched.Add(key);
			if(firstSeenTimes.TryGetValue(key, out double firstSeen))
			{
				return Math.Max(0d, now - firstSeen);
			}

			firstSeenTimes.Add(key, now);
			return 0d;
		}

		/// <summary> Ends the pass. Everything that was not touched during it is no longer in progress, and is forgotten. </summary>
		public void End()
		{
			if(firstSeenTimes.Count == touched.Count)
			{
				return;
			}

			removeTemp.Clear();
			foreach(var key in firstSeenTimes.Keys)
			{
				if(!touched.Contains(key))
				{
					removeTemp.Add(key);
				}
			}

			foreach(var key in removeTemp)
			{
				firstSeenTimes.Remove(key);
			}

			removeTemp.Clear();
		}
	}

	/// <summary>
	/// Records the exceptions, errors, assertions and warnings that are logged, and works out which services and clients each of
	/// them concerns by looking at the types in its stack trace - and, for errors and warnings, at the types that
	/// its message mentions.
	/// <para>
	/// It is used by the Service Debugger window for the messages of the Editor, and by the
	/// <see cref="ServiceDebuggerPlayerAgent"/> for the ones of a Development Build, which sends them over to
	/// the window.
	/// </para>
	/// </summary>
	internal static class ServiceDebuggerExceptionRecorder
	{
		private const int MaxRecords = 200;
		private const int MaxStackTraceLength = 8000;
		private const int MaxMessageLength = 4000;

		private static readonly object sync = new();
		private static readonly List<ServiceDebuggerException> records = new();
		private static int nextId = 1;
		private static bool started;

		/// <summary>
		/// The clients and initializers that are in the middle of being initialized right now. Used for working out
		/// which client a message that is logged during initialization concerns, since Unity does not tell the log
		/// callbacks which object a message was logged for.
		/// </summary>
		private static readonly List<UnityEngine.Object> nowInitializingAsync = new();

		private static int mainThreadId;

		/// <summary>
		/// The clients and initializers that are in the middle of a synchronous part of initialization on this thread.
		/// Unlike <see cref="nowInitializingAsync"/>, nothing else can be running in between, so the last one is always the
		/// one that any message that gets logged concerns.
		/// </summary>
		[ThreadStatic] private static List<UnityEngine.Object> nowInitializing;

		private const int MaxThrownBy = 16;
		private static readonly List<(string message, UnityEngine.Object client)> thrownBy = new();

		/// <summary>
		/// The object that the very next message to be logged on this thread is being logged for, for the places
		/// that know it. Consumed by the log callback.
		/// </summary>
		[ThreadStatic] private static UnityEngine.Object nowLoggingWarningOrErrorFor;

		/// <summary> Incremented whenever something is recorded or cleared. </summary>
		public static int Version { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Initialize()
		{
			Clear();
			Start();
		}

		public static void Start()
		{
			mainThreadId = Environment.CurrentManagedThreadId;
			if(started)
			{
				return;
			}

			started = true;
			Application.logMessageReceivedThreaded += OnLogMessageReceived;
		}

		/// <summary>
		/// Marks a client or an initializer as being in the middle of initializing. Every call must be paired with
		/// a call to <see cref="EndInitializingAsync"/>, in a finally block.
		/// </summary>
		public static void BeginInitializingAsync(UnityEngine.Object initializing)
		{
			lock(sync)
			{
				nowInitializingAsync.Add(initializing);
			}
		}

		/// <summary>
		/// Marks a client or an initializer as being in the middle of a part of its initialization that does not
		/// yield to anything else. Every call must be paired with a call to <see cref="EndInitializing"/>,
		/// in a finally block.
		/// </summary>
		public static void BeginInitializing(UnityEngine.Object initializing) => (nowInitializing ??= new()).Add(initializing);

		public static void EndInitializing(UnityEngine.Object initializing)
		{
			if(nowInitializing is { Count: > 0 } scopes)
			{
				int index = scopes.LastIndexOf(initializing);
				if(index >= 0)
				{
					scopes.RemoveAt(index);
				}
			}
		}

		public static void EndInitializingAsync(UnityEngine.Object initializing)
		{
			lock(sync)
			{
				int index = nowInitializingAsync.LastIndexOf(initializing);
				if(index >= 0)
				{
					nowInitializingAsync.RemoveAt(index);
				}
			}
		}

		/// <summary>
		/// Tells the recorder which client the message that is about to be logged on this thread concerns.
		/// </summary>
		public static void OnBeforeLogWarningOrError(UnityEngine.Object context)
		{
			if(started)
			{
				nowLoggingWarningOrErrorFor = context;
			}
		}

		/// <summary>
		/// Remembers that the exception was thrown by the client, for when it gets logged later - which an exception
		/// that is thrown out of an async void method does, once the method is no longer executing.
		/// </summary>
		public static void NoteThrownBy(Exception exception, UnityEngine.Object client)
		{
			lock(sync)
			{
				if(thrownBy.Count >= MaxThrownBy)
				{
					thrownBy.RemoveAt(0);
				}

				// How Unity writes an exception to the log.
				thrownBy.Add((exception.GetType().Name + ": " + exception.Message, client));
			}
		}

		private static UnityEngine.Object TakeThrownBy(string condition)
		{
			lock(sync)
			{
				for(int i = thrownBy.Count - 1; i >= 0; i--)
				{
					if(condition.StartsWith(thrownBy[i].message, StringComparison.Ordinal))
					{
						var client = thrownBy[i].client;
						thrownBy.RemoveAt(i);
						return client;
					}
				}
			}

			return null;
		}

		/// <summary> An Initializer initializes a client on the client's behalf. </summary>
		private static UnityEngine.Object GetClient(UnityEngine.Object initializingOrInitializer)
			=> initializingOrInitializer is IInitializer { Target: { } target } ? target : initializingOrInitializer;

		private static string GetId(UnityEngine.Object client)
			=> client is Component component && component ? ServiceDebuggerSnapshotBuilder.GetEntityIdString(component) : "";

		/// <summary>
		/// Gets the identifier of the client that is being initialized, if there is exactly one - otherwise, it can
		/// not be known which of them a message was logged for, and the result is empty.
		/// </summary>
		private static string GetInitializingClientId()
		{
			if(nowInitializing is { Count: > 0 } scopes && GetClient(scopes[scopes.Count - 1]) is { } innermost && innermost)
			{
				return GetId(innermost);
			}

			// Whatever is logged on another thread has nothing to do with what the main thread is initializing.
			if(Environment.CurrentManagedThreadId != mainThreadId)
			{
				return "";
			}

			UnityEngine.Object only = null;
			lock(sync)
			{
				foreach(var initializing in nowInitializingAsync)
				{
					var client = GetClient(initializing);
					if(!client)
					{
						continue;
					}

					if(only && !ReferenceEquals(only, client))
					{
						return "";
					}

					only = client;
				}
			}

			return GetId(only);
		}

		public static void Clear()
		{
			lock(sync)
			{
				records.Clear();
				Version++;
			}
		}

		/// <summary>
		/// Adds a copy of everything that has been recorded to the list.
		/// </summary>
		public static void CopyTo(List<ServiceDebuggerException> results)
		{
			lock(sync)
			{
				foreach(var record in records)
				{
					results.Add(record);
				}
			}
		}

		/// <summary>
		/// Gets how many of the recorded exceptions, errors and warnings concern the type with the given full name.
		/// </summary>
		public static int CountFor(string typeName)
		{
			if(string.IsNullOrEmpty(typeName))
			{
				return 0;
			}

			int result = 0;
			lock(sync)
			{
				foreach(var record in records)
				{
					if(Concerns(record, typeName))
					{
						result += record.count;
					}
				}
			}

			return result;
		}

		public static bool Concerns(ServiceDebuggerException exception, string typeName)
		{
			if(string.IsNullOrEmpty(typeName))
			{
				return false;
			}

			foreach(var name in exception.typeNames)
			{
				if(string.Equals(name, typeName, StringComparison.Ordinal))
				{
					return true;
				}
			}

			// The stack trace of a warning about two services being ambiguous only says that Service logged it - it is
			// the message that says which services these are.
			return exception.logType != (int)LogType.Exception && MessageMentions(exception, typeName);
		}

		/// <summary>
		/// Gets whether the message contains the name of the type as a whole word, ignoring its namespace.
		/// </summary>
		/// <remarks>
		/// The words of the message are only worked out once the first time that they are needed, and then kept.
		/// </remarks>
		private static bool MessageMentions(ServiceDebuggerException exception, string typeName)
		{
			var words = exception.messageWords;
			if(words is null)
			{
				words = new HashSet<string>(StringComparer.Ordinal);
				var message = exception.message ?? "";
				for(int start = 0, length = message.Length; start < length; start++)
				{
					if(!IsWordCharacter(message[start]))
					{
						continue;
					}

					int end = start + 1;
					while(end < length && IsWordCharacter(message[end]))
					{
						end++;
					}

					words.Add(message.Substring(start, end - start));
					start = end;
				}

				exception.messageWords = words;
			}

			// Namespace.Outer+Nested`1 -> Nested
			var shortName = typeName;
			int index = shortName.LastIndexOf('.');
			if(index >= 0)
			{
				shortName = shortName.Substring(index + 1);
			}

			index = shortName.LastIndexOf('+');
			if(index >= 0)
			{
				shortName = shortName.Substring(index + 1);
			}

			index = shortName.IndexOf('`');
			if(index >= 0)
			{
				shortName = shortName.Substring(0, index);
			}

			return shortName.Length > 0 && words.Contains(shortName);
		}

		private static bool IsWordCharacter(char character) => char.IsLetterOrDigit(character) || character == '_';

		/// <summary>
		/// Exceptions are always of interest. Errors, assertions and warnings only are when Init(args) was involved in logging
		/// them - which is the case for the ones that are logged while a service or a client is being initialized,
		/// even if it was the client itself that logged it - but not when the Service Debugger itself did.
		/// </summary>
		internal static bool IsRelevant(LogType logType, string stackTrace)
		{
			if(logType is LogType.Exception)
			{
				return true;
			}

			if(logType is not (LogType.Error or LogType.Warning or LogType.Assert) || stackTrace is null || !stackTrace.Contains("Sisus.Init."))
			{
				return false;
			}

			int lineEnd = stackTrace.IndexOf('\n');
			var firstLine = lineEnd < 0 ? stackTrace : stackTrace.Substring(0, lineEnd);
			return !firstLine.Contains("ServiceDebugger");
		}

		private static void OnLogMessageReceived(string condition, string stackTrace, LogType logType)
		{
			var context = nowLoggingWarningOrErrorFor;
			nowLoggingWarningOrErrorFor = null;

			// An exception that was thrown out of an async void method is only logged once the method is no longer running.
			if(!context && logType is LogType.Exception && condition is not null)
			{
				context = TakeThrownBy(condition);
			}

			if(!IsRelevant(logType, stackTrace))
			{
				return;
			}

			condition ??= "";
			stackTrace ??= "";
			if(condition.Length > MaxMessageLength)
			{
				condition = condition.Substring(0, MaxMessageLength) + "...";
			}

			if(stackTrace.Length > MaxStackTraceLength)
			{
				stackTrace = stackTrace.Substring(0, MaxStackTraceLength) + "...";
			}

			// A GameObject can not be told apart from the client Components on it, so only a Component counts.
			var contextId = context ? GetId(GetClient(context)) : GetInitializingClientId();

			var now = ServiceDebuggerClock.Now;
			lock(sync)
			{
				if(records.Count > 0)
				{
					var last = records[records.Count - 1];
					if(last.logType == (int)logType && string.Equals(last.message, condition, StringComparison.Ordinal) && string.Equals(last.stackTrace, stackTrace, StringComparison.Ordinal) && string.Equals(last.contextId, contextId, StringComparison.Ordinal))
					{
						last.count++;
						last.time = now;
						Version++;
						return;
					}
				}

				var record = new ServiceDebuggerException
				{
					id = nextId++,
					time = now,
					logType = (int)logType,
					message = condition,
					stackTrace = stackTrace,
					contextId = contextId,
					typeNames = ParseTypeNames(stackTrace)
				};

				if(records.Count >= MaxRecords)
				{
					records.RemoveAt(0);
				}

				records.Add(record);
				Version++;
			}
		}

		/// <summary>
		/// Gets the full names of the types that declare the methods in the stack trace.
		/// </summary>
		/// <remarks>
		/// Handles both of the formats that Unity logs: <c>Namespace.Type:Method (args) (at File.cs:12)</c>, and the
		/// one that <see cref="Exception.StackTrace"/> uses, <c>at Namespace.Type.Method (args) [0x0] in File.cs:12</c>.
		/// The types of async state machines and lambdas are nested inside the type that declares the method,
		/// so the name of that outer type is included as well.
		/// </remarks>
		internal static string[] ParseTypeNames(string stackTrace)
		{
			if(string.IsNullOrEmpty(stackTrace))
			{
				return Array.Empty<string>();
			}

			var results = new List<string>();
			var lines = stackTrace.Split('\n');
			foreach(var rawLine in lines)
			{
				var line = rawLine.Trim();
				if(line.StartsWith("at ", StringComparison.Ordinal))
				{
					line = line.Substring(3);
				}

				int parenthesis = line.IndexOf('(');
				if(parenthesis <= 0)
				{
					continue;
				}

				var methodPath = line.Substring(0, parenthesis).Trim();
				int separator = methodPath.IndexOf(':');
				string typeName;
				if(separator > 0)
				{
					typeName = methodPath.Substring(0, separator);
				}
				else
				{
					separator = methodPath.LastIndexOf('.');
					if(separator <= 0)
					{
						continue;
					}

					typeName = methodPath.Substring(0, separator);
				}

				typeName = typeName.Replace('/', '+');
				AddUnique(results, typeName);

				int nested = typeName.IndexOf('+');
				if(nested > 0)
				{
					AddUnique(results, typeName.Substring(0, nested));
				}
			}

			return results.ToArray();
		}

		private static void AddUnique(List<string> list, string item)
		{
			if(!list.Contains(item))
			{
				list.Add(item);
			}
		}
	}
}
#endif