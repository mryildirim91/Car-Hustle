#if DEBUG
using System;
using System.Collections.Generic;

namespace Sisus.Init.Internal
{
	/// <summary>
	/// Everything that the Service Debugger window needs to display the services and clients of a Development
	/// Build, in a form that can be serialized with <see cref="UnityEngine.JsonUtility"/> and sent over the
	/// player connection.
	/// <para>
	/// The rows already contain the finished texts of every column. They are built by the
	/// <see cref="ServiceDebuggerDescriptions"/>, which is what the window itself uses for the objects of the
	/// Editor, so the window has nothing to work out about a build - it just displays what it is given.
	/// </para>
	/// </summary>
	[Serializable]
	internal sealed class ServiceDebuggerSnapshot
	{
		/// <summary>
		/// Incremented whenever the serialized form changes in a way that the window can not read.
		/// </summary>
		public const int ProtocolVersion = 1;

		public int version = ProtocolVersion;

		/// <summary> Incremented with every snapshot that a player sends. </summary>
		public int sequence;

		public string productName = "";
		public string platform = "";
		public double realtimeSinceStartup;
		public List<ServiceDebuggerRow> rows = new();
		public List<ServiceDebuggerException> exceptions = new();
	}

	/// <summary>
	/// The values of the colors that a status can be drawn with. The window decides what each of them looks like.
	/// </summary>
	internal static class ServiceDebuggerStatusKind
	{
		public const int Default = 0;
		public const int Active = 1;
		public const int Error = 2;
		public const int Inactive = 3;
		public const int Pending = 4;
		public const int Stalled = 5;
	}

	/// <summary>
	/// A row of the Service Debugger window: either a service or a client.
	/// </summary>
	[Serializable]
	internal sealed class ServiceDebuggerRow
	{
		public bool isClient;

		/// <summary> Identifies the row from one snapshot to the next. </summary>
		public string key = "";

		/// <summary> The name of the scene that the row belongs to; empty for a global service. </summary>
		public string scene = "";
		public string scenePath = "";
		public bool sceneIsLoaded = true;

		/// <summary> The names of the GameObjects that the row is nested under in the scene, from the root down. </summary>
		public string[] hierarchy = Array.Empty<string>();

		/// <summary>
		/// The unique identifier of each of the GameObjects of <see cref="hierarchy"/>. Names alone can not tell apart
		/// GameObjects that share one, like the clones of a prefab.
		/// </summary>
		public string[] hierarchyIds = Array.Empty<string>();

		/// <summary> Whether each of the GameObjects of <see cref="hierarchy"/> is active in the hierarchy. </summary>
		public bool[] hierarchyActive = Array.Empty<bool>();

		/// <summary> Rich text. </summary>
		public string name = "";
		public string sortName = "";
		public string tooltip = "";
		public bool isActive = true;
		public string via = "";
		public string viaTooltip = "";
		public string status = "";
		public string statusTooltip = "";
		public string statusCopyText = "";
		public int statusKind;
		public bool statusIsError;
		public bool isStalled;
		public string availability = "";
		public string availabilityTooltip = "";

		/// <summary> Rich text. </summary>
		public string dependencies = "";
		public string dependenciesTooltip = "";

		/// <summary>
		/// Whether the player was able to tell if the Null Argument Guard is enabled for a client. It can't if the
		/// setting is only stored in the project (as the script's user data), in which case the Editor looks it up.
		/// </summary>
		public bool guardKnown = true;

		/// <summary> Whether the Null Argument Guard is disabled for a client; only meaningful if <see cref="guardKnown"/>. </summary>
		public bool guardDisabled;

		/// <summary> The raw data that a client's Via and Dependencies texts are generated from. </summary>
		public string[] dependencyNames = Array.Empty<string>();
		public bool[] dependencyAvailable = Array.Empty<bool>();
		public bool allDependenciesAreServices;
		public bool hasInitializer;
		public string initializerTypeName = "";
		public int initState;
		public bool waitForServices;

		/// <summary> The full name of the type of the service or client; used to find the exceptions that concern it. </summary>
		public string typeName = "";

		/// <summary> Whether the row is a service that has not been created yet. </summary>
		public bool hasNoObject;
	}

	/// <summary>
	/// An exception, an error, or a warning that was logged while the connection was open.
	/// </summary>
	[Serializable]
	internal sealed class ServiceDebuggerException
	{
		/// <summary> The words in <see cref="message"/>; worked out when first needed, and never sent. </summary>
		[NonSerialized] internal HashSet<string> messageWords;

		public int id;
		public double time;

		/// <summary> The number of times this same exception has been logged in a row. </summary>
		public int count = 1;

		/// <summary> <see cref="UnityEngine.LogType"/> as an integer. </summary>
		public int logType;
		public string message = "";
		public string stackTrace = "";

		/// <summary>
		/// The unique identifier of the client that was being initialized when the message was logged, or empty if
		/// that is not known for certain. Tells apart the instances of the same type, which the stack trace can not.
		/// </summary>
		public string contextId = "";

		/// <summary>
		/// The full names of the types that appear in the stack trace; matched against
		/// <see cref="ServiceDebuggerRow.typeName"/>.
		/// </summary>
		public string[] typeNames = Array.Empty<string>();
	}
}
#endif