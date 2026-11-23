#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace Sisus.Init.Internal
{
	/// <summary>
	/// The messages that the Service Debugger window and a Development Build exchange over the player connection
	/// - the same connection that the Console and the Profiler windows use.
	/// <para>
	/// The window sends <see cref="Subscribe"/> to start receiving snapshots, and <see cref="Unsubscribe"/> to stop.
	/// The build answers with <see cref="Snapshot"/> messages. A snapshot is serialized to JSON and compressed,
	/// and the result is cut into chunks of <see cref="ChunkPayloadSize"/> bytes, because a message that is large
	/// can be dropped by transports such as USB and Wi-Fi to a mobile device.
	/// </para>
	/// </summary>
	internal static class ServiceDebuggerProtocol
	{
		/// <summary> Window to build: start sending snapshots. </summary>
		public static readonly Guid Subscribe = new("b0a0a7c3-3d6c-4b0b-9a43-5c1f2d8f7a01");

		/// <summary> Window to build: stop sending snapshots. </summary>
		public static readonly Guid Unsubscribe = new("b0a0a7c3-3d6c-4b0b-9a43-5c1f2d8f7a02");

		/// <summary> Window to build: forget the exceptions that have been recorded. </summary>
		public static readonly Guid ClearExceptions = new("b0a0a7c3-3d6c-4b0b-9a43-5c1f2d8f7a03");

		/// <summary> Build to window: a chunk of a snapshot. </summary>
		public static readonly Guid Snapshot = new("b0a0a7c3-3d6c-4b0b-9a43-5c1f2d8f7a04");

		public const int ChunkPayloadSize = 8 * 1024;

		// snapshot id (4) + chunk index (4) + chunk count (4)
		public const int ChunkHeaderSize = 12;

		public static byte[] Encode(ServiceDebuggerSnapshot snapshot)
		{
			var json = JsonUtility.ToJson(snapshot);
			var bytes = Encoding.UTF8.GetBytes(json);
			using var output = new MemoryStream();
			using(var gzip = new GZipStream(output, CompressionMode.Compress, true))
			{
				gzip.Write(bytes, 0, bytes.Length);
			}

			return output.ToArray();
		}

		public static bool TryDecode(byte[] compressed, out ServiceDebuggerSnapshot snapshot)
		{
			try
			{
				using var input = new MemoryStream(compressed);
				using var gzip = new GZipStream(input, CompressionMode.Decompress);
				using var output = new MemoryStream();
				gzip.CopyTo(output);
				snapshot = JsonUtility.FromJson<ServiceDebuggerSnapshot>(Encoding.UTF8.GetString(output.ToArray()));
				return snapshot is not null && snapshot.version == ServiceDebuggerSnapshot.ProtocolVersion;
			}
			catch(Exception)
			{
				snapshot = null;
				return false;
			}
		}

		/// <summary>
		/// Cuts the data into messages that each fit in a single send.
		/// </summary>
		public static List<byte[]> Split(byte[] data, int snapshotId)
		{
			int chunkCount = Math.Max(1, (data.Length + ChunkPayloadSize - 1) / ChunkPayloadSize);
			var results = new List<byte[]>(chunkCount);
			for(int i = 0; i < chunkCount; i++)
			{
				int offset = i * ChunkPayloadSize;
				int length = Math.Min(ChunkPayloadSize, data.Length - offset);
				var message = new byte[ChunkHeaderSize + length];
				WriteInt(message, 0, snapshotId);
				WriteInt(message, 4, i);
				WriteInt(message, 8, chunkCount);
				Buffer.BlockCopy(data, offset, message, ChunkHeaderSize, length);
				results.Add(message);
			}

			return results;
		}

		// Written byte by byte so that the result does not depend on the endianness of the device.
		private static void WriteInt(byte[] buffer, int offset, int value)
		{
			buffer[offset] = (byte)value;
			buffer[offset + 1] = (byte)(value >> 8);
			buffer[offset + 2] = (byte)(value >> 16);
			buffer[offset + 3] = (byte)(value >> 24);
		}

		private static int ReadInt(byte[] buffer, int offset)
			=> buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24);

		/// <summary>
		/// Puts the chunks of a snapshot back together.
		/// </summary>
		/// <remarks>
		/// Only the snapshot that is the newest is kept: if the first chunk of a newer snapshot arrives while an
		/// older one is incomplete, the older one is dropped.
		/// </remarks>
		public sealed class ChunkAssembler
		{
			private int currentId = -1;
			private byte[][] chunks;
			private int receivedCount;

			public void Reset()
			{
				currentId = -1;
				chunks = null;
				receivedCount = 0;
			}

			/// <returns> <see langword="true"/> if the message was the last chunk that was missing. </returns>
			public bool TryAdd(byte[] message, out byte[] complete)
			{
				complete = null;
				if(message is null || message.Length < ChunkHeaderSize)
				{
					return false;
				}

				int id = ReadInt(message, 0);
				int index = ReadInt(message, 4);
				int count = ReadInt(message, 8);
				if(count <= 0 || count > 100000 || index < 0 || index >= count)
				{
					return false;
				}

				if(id < currentId)
				{
					return false;
				}

				if(id != currentId || chunks is null || chunks.Length != count)
				{
					currentId = id;
					chunks = new byte[count][];
					receivedCount = 0;
				}

				if(chunks[index] is null)
				{
					var payload = new byte[message.Length - ChunkHeaderSize];
					Buffer.BlockCopy(message, ChunkHeaderSize, payload, 0, payload.Length);
					chunks[index] = payload;
					receivedCount++;
				}

				if(receivedCount < count)
				{
					return false;
				}

				int total = 0;
				foreach(var chunk in chunks)
				{
					total += chunk.Length;
				}

				complete = new byte[total];
				int position = 0;
				foreach(var chunk in chunks)
				{
					Buffer.BlockCopy(chunk, 0, complete, position, chunk.Length);
					position += chunk.Length;
				}

				chunks = null;
				receivedCount = 0;
				return true;
			}
		}
	}
}
#endif