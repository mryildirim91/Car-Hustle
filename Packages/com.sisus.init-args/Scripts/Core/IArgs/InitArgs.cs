//#define DEBUG_ENABLED
//#define INIT_ARGS_THREAD_SAFETY_ENABLED

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Sisus.Init.Internal;
using Sisus.Init.ValueProviders;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sisus.Init
{
	#if UNITY_EDITOR
	using static EditorOnly.AutoInitUtility;
	#endif

	/// <summary>
	/// Utility class containing methods related to providing and retrieving arguments for objects that implement
	/// one of the <see cref="IArgs{}">IArgs</see> interfaces such as <see cref="MonoBehaviour{TArgument}"/>
	/// and <see cref="ScriptableObject{TArgument}"/>.
	/// </summary>
	public static class InitArgs
	{
		[StructLayout(LayoutKind.Auto)]
		private struct Arg<TArgument>
		{
			public static Arg<TArgument>[] args = Array.Empty<Arg<TArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TArgument argument;
			public bool received;

			public Arg(Type clientType, TArgument argument) 
			{
				this.clientType = clientType;
				this.argument = argument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument>
		{
			public static Args<TFirstArgument, TSecondArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public readonly TFourthArgument fourthArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				this.fourthArgument = fourthArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public readonly TFourthArgument fourthArgument;
			public readonly TFifthArgument fifthArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				this.fourthArgument = fourthArgument;
				this.fifthArgument = fifthArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public readonly TFourthArgument fourthArgument;
			public readonly TFifthArgument fifthArgument;
			public readonly TSixthArgument sixthArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				this.fourthArgument = fourthArgument;
				this.fifthArgument = fifthArgument;
				this.sixthArgument = sixthArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public readonly TFourthArgument fourthArgument;
			public readonly TFifthArgument fifthArgument;
			public readonly TSixthArgument sixthArgument;
			public readonly TSeventhArgument seventhArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				this.fourthArgument = fourthArgument;
				this.fifthArgument = fifthArgument;
				this.sixthArgument = sixthArgument;
				this.seventhArgument = seventhArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public readonly TFourthArgument fourthArgument;
			public readonly TFifthArgument fifthArgument;
			public readonly TSixthArgument sixthArgument;
			public readonly TSeventhArgument seventhArgument;
			public readonly TEighthArgument eighthArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				this.fourthArgument = fourthArgument;
				this.fifthArgument = fifthArgument;
				this.sixthArgument = sixthArgument;
				this.seventhArgument = seventhArgument;
				this.eighthArgument = eighthArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public readonly TFourthArgument fourthArgument;
			public readonly TFifthArgument fifthArgument;
			public readonly TSixthArgument sixthArgument;
			public readonly TSeventhArgument seventhArgument;
			public readonly TEighthArgument eighthArgument;
			public readonly TNinthArgument ninthArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				this.fourthArgument = fourthArgument;
				this.fifthArgument = fifthArgument;
				this.sixthArgument = sixthArgument;
				this.seventhArgument = seventhArgument;
				this.eighthArgument = eighthArgument;
				this.ninthArgument = ninthArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public readonly TFourthArgument fourthArgument;
			public readonly TFifthArgument fifthArgument;
			public readonly TSixthArgument sixthArgument;
			public readonly TSeventhArgument seventhArgument;
			public readonly TEighthArgument eighthArgument;
			public readonly TNinthArgument ninthArgument;
			public readonly TTenthArgument tenthArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				this.fourthArgument = fourthArgument;
				this.fifthArgument = fifthArgument;
				this.sixthArgument = sixthArgument;
				this.seventhArgument = seventhArgument;
				this.eighthArgument = eighthArgument;
				this.ninthArgument = ninthArgument;
				this.tenthArgument = tenthArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public readonly TFourthArgument fourthArgument;
			public readonly TFifthArgument fifthArgument;
			public readonly TSixthArgument sixthArgument;
			public readonly TSeventhArgument seventhArgument;
			public readonly TEighthArgument eighthArgument;
			public readonly TNinthArgument ninthArgument;
			public readonly TTenthArgument tenthArgument;
			public readonly TEleventhArgument eleventhArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				this.fourthArgument = fourthArgument;
				this.fifthArgument = fifthArgument;
				this.sixthArgument = sixthArgument;
				this.seventhArgument = seventhArgument;
				this.eighthArgument = eighthArgument;
				this.ninthArgument = ninthArgument;
				this.tenthArgument = tenthArgument;
				this.eleventhArgument = eleventhArgument;
				received = false;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
		{
			public static Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>[] args = Array.Empty<Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>>();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			public static readonly object threadLock = new();
			#endif

			public readonly Type clientType;
			public readonly TFirstArgument firstArgument;
			public readonly TSecondArgument secondArgument;
			public readonly TThirdArgument thirdArgument;
			public readonly TFourthArgument fourthArgument;
			public readonly TFifthArgument fifthArgument;
			public readonly TSixthArgument sixthArgument;
			public readonly TSeventhArgument seventhArgument;
			public readonly TEighthArgument eighthArgument;
			public readonly TNinthArgument ninthArgument;
			public readonly TTenthArgument tenthArgument;
			public readonly TEleventhArgument eleventhArgument;
			public readonly TTwelfthArgument twelfthArgument;
			public bool received;

			public Args(Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument, TTwelfthArgument twelfthArgument)
			{
				this.clientType = clientType;
				this.firstArgument = firstArgument;
				this.secondArgument = secondArgument;
				this.thirdArgument = thirdArgument;
				this.fourthArgument = fourthArgument;
				this.fifthArgument = fifthArgument;
				this.sixthArgument = sixthArgument;
				this.seventhArgument = seventhArgument;
				this.eighthArgument = eighthArgument;
				this.ninthArgument = ninthArgument;
				this.tenthArgument = tenthArgument;
				this.eleventhArgument = eleventhArgument;
				this.twelfthArgument = twelfthArgument;
				received = false;
			}
		}

		/// <summary>
		/// Provides an argument for use with initializing a client of type <typeparamref name="TClient"/>.
		/// <para>
		/// The argument can be retrieved by the initializing object during any phase of initialization using the
		/// <see cref="TryGet{TClient, TArgument}"/> function.
		/// </para>
		/// <para>
		/// Once the argument has been received it can be cleared from the temporary argument cache using <see cref="Clear{TClient, TArgument}"/>.
		/// </para>
		/// <para>
		/// The <typeparamref name="TClient"/> must implement the <see cref="IArgs{TArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the client that will receive the argument. </typeparam>
		/// <typeparam name="TArgument"> The type of the argument. </typeparam>
		/// <param name="argument"> The argument provided for the <typeparamref name="TClient"/>. </param>
		public static void Set<TClient, TArgument>(TArgument argument) where TClient : IArgs<TArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TArgument).Name}>({argument})");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Arg<TArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Arg<TArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, argument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, argument);
				Arg<TArgument>.args = args;
				return;
			}

			Arg<TArgument>.args = new[] { new Arg<TArgument>(clientType, argument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		/// <summary>
		/// Provides two arguments for use with initializing a client of type <typeparamref name="TClient"/>.
		/// <para>
		/// The arguments can be retrieved by the initializing object during any phase of initialization using the
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument}"/> function.
		/// </para>
		/// <para>
		/// Once the arguments have been received it can be cleared from the temporary argument cache using
		/// <see cref="Clear{TClient, TFirstArgument, TSecondArgument}"/>.
		/// </para>
		/// <para>
		/// The <typeparamref name="TClient"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the client that will receive the arguments. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <param name="firstArgument"> The first argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="secondArgument"> The second argument provided for the <typeparamref name="TClient"/>. </param>
		public static void Set<TClient, TFirstArgument, TSecondArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument)
			where TClient : IArgs<TFirstArgument, TSecondArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}>({firstArgument}, {secondArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument);
				Args<TFirstArgument, TSecondArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument>(clientType, firstArgument, secondArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		/// <summary>
		/// Provides three arguments for use with initializing a client of type <typeparamref name="TClient"/>.
		/// <para>
		/// The arguments can be retrieved by the initializing object during any phase of initialization using the
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/> function.
		/// </para>
		/// <para>
		/// Once the arguments have been received it can be cleared from the temporary argument cache using
		/// <see cref="Clear{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/>.
		/// </para>
		/// <para>
		/// The <typeparamref name="TClient"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the client that will receive the arguments. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <param name="firstArgument"> The first argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="secondArgument"> The second argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="thirdArgument"> The third  argument provided for the <typeparamref name="TClient"/>. </param>
		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument>(clientType, firstArgument, secondArgument, thirdArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		/// <summary>
		/// Provides four arguments for use with initializing a client of type <typeparamref name="TClient"/>.
		/// <para>
		/// The arguments can be retrieved by the initializing object during any phase of initialization using the
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/> function.
		/// </para>
		/// <para>
		/// Once the arguments have been received it can be cleared from the temporary argument cache using
		/// <see cref="Clear{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/>.
		/// </para>
		/// <para>
		/// The <typeparamref name="TClient"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the client that will receive the arguments. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <param name="firstArgument"> The first argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="secondArgument"> The second argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="thirdArgument"> The third  argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="fourthArgument"> The fourth argument provided for the <typeparamref name="TClient"/>. </param>
		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		/// <summary>
		/// Provides five arguments for use with initializing a client of type <typeparamref name="TClient"/>.
		/// <para>
		/// The arguments can be retrieved by the initializing object during any phase of initialization using the
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/> function.
		/// </para>
		/// <para>
		/// Once the arguments have been received it can be cleared from the temporary argument cache using
		/// <see cref="Clear{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/>.
		/// </para>
		/// <para>
		/// The <typeparamref name="TClient"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the client that will receive the arguments. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <param name="firstArgument"> The first argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="secondArgument"> The second argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="thirdArgument"> The third  argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="fourthArgument"> The fourth argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="fifthArgument"> The fifth argument provided for the <typeparamref name="TClient"/>. </param>
		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		/// <summary>
		/// Provides six arguments for use with initializing a client of type <typeparamref name="TClient"/>.
		/// <para>
		/// The arguments can be retrieved by the initializing object during any phase of initialization using the
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/> function.
		/// </para>
		/// <para>
		/// Once the arguments have been received it can be cleared from the temporary argument cache using
		/// <see cref="Clear{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>.
		/// </para>
		/// <para>
		/// The <typeparamref name="TClient"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the client that will receive the arguments. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <param name="firstArgument"> The first argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="secondArgument"> The second argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="thirdArgument"> The third  argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="fourthArgument"> The fourth argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="fifthArgument"> The fifth argument provided for the <typeparamref name="TClient"/>. </param>
		/// <param name="sixthArgument"> The sixth argument provided for the <typeparamref name="TClient"/>. </param>
		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}, {typeof(TNinthArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument}, {ninthArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}, {typeof(TNinthArgument).Name}, {typeof(TTenthArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument}, {ninthArgument}, {tenthArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}, {typeof(TNinthArgument).Name}, {typeof(TTenthArgument).Name}, {typeof(TEleventhArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument}, {ninthArgument}, {tenthArgument}, {eleventhArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		public static void Set<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
			(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument, TTwelfthArgument twelfthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TClient).Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}, {typeof(TNinthArgument).Name}, {typeof(TTenthArgument).Name}, {typeof(TEleventhArgument).Name}, {typeof(TTwelfthArgument).Name}>({firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument}, {ninthArgument}, {tenthArgument}, {eleventhArgument}, {twelfthArgument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.threadLock) {
			#endif

			var clientType = typeof(TClient);
			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		/// <summary>
		/// Retrieves initialization argument that has been provided for the <see cref="client"/>.
		/// <para>
		/// The argument can be provided using the <see cref="Set{TClient, TArgument}"/> method, or by registering it as a <see cref="Service">service</see>.
		/// </para>
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for the argument it accepts,
		/// then the argument can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// or <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TArgument"> The type of the argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="argument"> The argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if an argument had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException"> Thrown if <paramref name="client"/> argument is <see langword="null"/>. </exception>
		public static bool TryGet<TClient, TArgument>(Context context, [DisallowNull] TClient client, out TArgument argument) where TClient : IArgs<TArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Arg<TArgument>.threadLock) {
			#endif

			for(int i = Arg<TArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Arg<TArgument>.args[i];
				if(arg.clientType == clientType)
				{
					argument = arg.argument;
					arg.received = true;
					return true;
				}
			}

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentForAutoInit<TClient, TArgument>(client, context))
				{
					#if DEV_MODE && DEBUG_ENABLED
					Debug.Log($"Argument {typeof(TArgument)} of {typeof(TClient).Name} is auto-inititable. Fetching via GetAutoInitArgument.", client as Object);
					#endif

					argument = GetAutoInitArgument<TClient, TArgument>(client, 0);
					return true;
				}

				argument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext() && Service.TryGetFor(client, out argument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					#if DEV_MODE && DEBUG_ENABLED
					Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TArgument).Name}>: <color=red>False</color> - args did contain an entry for the client, but ignoring because HasCustomInitArguments was true for the client.", client as Object);
					#endif

					argument = default;
					return false;
				}

				#if DEV_MODE && DEBUG_ENABLED
				Debug.Log($"Argument of type {TypeUtility.ToString(typeof(TArgument))} for client {TypeUtility.ToString(typeof(TClient))} found via Service.TryGetFor: {argument}", client as Object);
				#endif

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{TypeUtility.ToString(clientType)}, {TypeUtility.ToString(typeof(TArgument))}>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			argument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument>.threadLock) {
			#endif

			for(int i = Args<TFirstArgument, TSecondArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument>.args[i];
				if(arg.clientType == clientType)
				{
					firstArgument = arg.firstArgument;
					secondArgument = arg.secondArgument;
					Args<TFirstArgument, TSecondArgument>.args[i].received = true;
					return true;
				}
			}

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext() && Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				return false;
			}
			#endif
			
			if(context.IsUnitySafeContext()
				&& Service.TryGetFor(client, out firstArgument)
				&& Service.TryGetFor(client, out secondArgument)
				&& Service.TryGetFor(client, out thirdArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <param name="fourthArgument"> The fourth argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
				fourthArgument = arg.fourthArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					fourthArgument = GetAutoInitArgument<TClient, TFourthArgument>(client, 3);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				fourthArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext()
			&& Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument)
			&& Service.TryGetFor(client, out thirdArgument) && Service.TryGetFor(client, out fourthArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					fourthArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			fourthArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <param name="fourthArgument"> The fourth argument received, or default value if no stored argument was found. </param>
		/// <param name="fifthArgument"> The five argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
				fourthArgument = arg.fourthArgument;
				fifthArgument = arg.fifthArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					fourthArgument = GetAutoInitArgument<TClient, TFourthArgument>(client, 3);
					fifthArgument = GetAutoInitArgument<TClient, TFifthArgument>(client, 4);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				fourthArgument = default;
				fifthArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext()
			&& Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument)
			&& Service.TryGetFor(client, out thirdArgument) && Service.TryGetFor(client, out fourthArgument)
			&& Service.TryGetFor(client, out fifthArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					fourthArgument = default;
					fifthArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			fourthArgument = default;
			fifthArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <param name="fourthArgument"> The fourth argument received, or default value if no stored argument was found. </param>
		/// <param name="fifthArgument"> The five argument received, or default value if no stored argument was found. </param>
		/// <param name="sixthArgument"> The sixth argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
				fourthArgument = arg.fourthArgument;
				fifthArgument = arg.fifthArgument;
				sixthArgument = arg.sixthArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					fourthArgument = GetAutoInitArgument<TClient, TFourthArgument>(client, 3);
					fifthArgument = GetAutoInitArgument<TClient, TFifthArgument>(client, 4);
					sixthArgument = GetAutoInitArgument<TClient, TSixthArgument>(client, 5);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				fourthArgument = default;
				fifthArgument = default;
				sixthArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext()
			&& Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument)
			&& Service.TryGetFor(client, out thirdArgument) && Service.TryGetFor(client, out fourthArgument)
			&& Service.TryGetFor(client, out fifthArgument) && Service.TryGetFor(client, out sixthArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					fourthArgument = default;
					fifthArgument = default;
					sixthArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			fourthArgument = default;
			fifthArgument = default;
			sixthArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <typeparam name="TSeventhArgument"> The type of the seventh argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <param name="fourthArgument"> The fourth argument received, or default value if no stored argument was found. </param>
		/// <param name="fifthArgument"> The five argument received, or default value if no stored argument was found. </param>
		/// <param name="sixthArgument"> The sixth argument received, or default value if no stored argument was found. </param>
		/// <param name="seventhArgument"> The seventh argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
				fourthArgument = arg.fourthArgument;
				fifthArgument = arg.fifthArgument;
				sixthArgument = arg.sixthArgument;
				seventhArgument = arg.seventhArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					fourthArgument = GetAutoInitArgument<TClient, TFourthArgument>(client, 3);
					fifthArgument = GetAutoInitArgument<TClient, TFifthArgument>(client, 4);
					sixthArgument = GetAutoInitArgument<TClient, TSixthArgument>(client, 5);
					seventhArgument = GetAutoInitArgument<TClient, TSeventhArgument>(client, 6);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				fourthArgument = default;
				fifthArgument = default;
				sixthArgument = default;
				seventhArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext()
			&& Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument)
			&& Service.TryGetFor(client, out thirdArgument) && Service.TryGetFor(client, out fourthArgument)
			&& Service.TryGetFor(client, out fifthArgument) && Service.TryGetFor(client, out sixthArgument)
			&& Service.TryGetFor(client, out seventhArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					fourthArgument = default;
					fifthArgument = default;
					sixthArgument = default;
					seventhArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			fourthArgument = default;
			fifthArgument = default;
			sixthArgument = default;
			seventhArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <typeparam name="TSeventhArgument"> The type of the seventh argument. </typeparam>
		/// <typeparam name="TEighthArgument"> The type of the eighth argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <param name="fourthArgument"> The fourth argument received, or default value if no stored argument was found. </param>
		/// <param name="fifthArgument"> The five argument received, or default value if no stored argument was found. </param>
		/// <param name="sixthArgument"> The sixth argument received, or default value if no stored argument was found. </param>
		/// <param name="seventhArgument"> The seventh argument received, or default value if no stored argument was found. </param>
		/// <param name="eighthArgument"> The eighth argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
				fourthArgument = arg.fourthArgument;
				fifthArgument = arg.fifthArgument;
				sixthArgument = arg.sixthArgument;
				seventhArgument = arg.seventhArgument;
				eighthArgument = arg.eighthArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					fourthArgument = GetAutoInitArgument<TClient, TFourthArgument>(client, 3);
					fifthArgument = GetAutoInitArgument<TClient, TFifthArgument>(client, 4);
					sixthArgument = GetAutoInitArgument<TClient, TSixthArgument>(client, 5);
					seventhArgument = GetAutoInitArgument<TClient, TSeventhArgument>(client, 6);
					eighthArgument = GetAutoInitArgument<TClient, TEighthArgument>(client, 7);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				fourthArgument = default;
				fifthArgument = default;
				sixthArgument = default;
				seventhArgument = default;
				eighthArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext()
			&& Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument)
			&& Service.TryGetFor(client, out thirdArgument) && Service.TryGetFor(client, out fourthArgument)
			&& Service.TryGetFor(client, out fifthArgument) && Service.TryGetFor(client, out sixthArgument)
			&& Service.TryGetFor(client, out seventhArgument) && Service.TryGetFor(client, out eighthArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					fourthArgument = default;
					fifthArgument = default;
					sixthArgument = default;
					seventhArgument = default;
					eighthArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			fourthArgument = default;
			fifthArgument = default;
			sixthArgument = default;
			seventhArgument = default;
			eighthArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <typeparam name="TSeventhArgument"> The type of the seventh argument. </typeparam>
		/// <typeparam name="TEighthArgument"> The type of the eighth argument. </typeparam>
		/// <typeparam name="TNinthArgument"> The type of the ninth argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <param name="fourthArgument"> The fourth argument received, or default value if no stored argument was found. </param>
		/// <param name="fifthArgument"> The five argument received, or default value if no stored argument was found. </param>
		/// <param name="sixthArgument"> The sixth argument received, or default value if no stored argument was found. </param>
		/// <param name="seventhArgument"> The seventh argument received, or default value if no stored argument was found. </param>
		/// <param name="eighthArgument"> The eighth argument received, or default value if no stored argument was found. </param>
		/// <param name="ninthArgument"> The ninth argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument, out TNinthArgument ninthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
				fourthArgument = arg.fourthArgument;
				fifthArgument = arg.fifthArgument;
				sixthArgument = arg.sixthArgument;
				seventhArgument = arg.seventhArgument;
				eighthArgument = arg.eighthArgument;
				ninthArgument = arg.ninthArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					fourthArgument = GetAutoInitArgument<TClient, TFourthArgument>(client, 3);
					fifthArgument = GetAutoInitArgument<TClient, TFifthArgument>(client, 4);
					sixthArgument = GetAutoInitArgument<TClient, TSixthArgument>(client, 5);
					seventhArgument = GetAutoInitArgument<TClient, TSeventhArgument>(client, 6);
					eighthArgument = GetAutoInitArgument<TClient, TEighthArgument>(client, 7);
					ninthArgument = GetAutoInitArgument<TClient, TNinthArgument>(client, 8);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				fourthArgument = default;
				fifthArgument = default;
				sixthArgument = default;
				seventhArgument = default;
				eighthArgument = default;
				ninthArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext()
			&& Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument)
			&& Service.TryGetFor(client, out thirdArgument) && Service.TryGetFor(client, out fourthArgument)
			&& Service.TryGetFor(client, out fifthArgument) && Service.TryGetFor(client, out sixthArgument)
			&& Service.TryGetFor(client, out seventhArgument) && Service.TryGetFor(client, out eighthArgument)
			&& Service.TryGetFor(client, out ninthArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					fourthArgument = default;
					fifthArgument = default;
					sixthArgument = default;
					seventhArgument = default;
					eighthArgument = default;
					ninthArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			fourthArgument = default;
			fifthArgument = default;
			sixthArgument = default;
			seventhArgument = default;
			eighthArgument = default;
			ninthArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <typeparam name="TSeventhArgument"> The type of the seventh argument. </typeparam>
		/// <typeparam name="TEighthArgument"> The type of the eighth argument. </typeparam>
		/// <typeparam name="TNinthArgument"> The type of the ninth argument. </typeparam>
		/// <typeparam name="TTenthArgument"> The type of the tenth argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <param name="fourthArgument"> The fourth argument received, or default value if no stored argument was found. </param>
		/// <param name="fifthArgument"> The five argument received, or default value if no stored argument was found. </param>
		/// <param name="sixthArgument"> The sixth argument received, or default value if no stored argument was found. </param>
		/// <param name="seventhArgument"> The seventh argument received, or default value if no stored argument was found. </param>
		/// <param name="eighthArgument"> The eighth argument received, or default value if no stored argument was found. </param>
		/// <param name="ninthArgument"> The ninth argument received, or default value if no stored argument was found. </param>
		/// <param name="tenthArgument"> The tenth argument received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument, out TNinthArgument ninthArgument, out TTenthArgument tenthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
				fourthArgument = arg.fourthArgument;
				fifthArgument = arg.fifthArgument;
				sixthArgument = arg.sixthArgument;
				seventhArgument = arg.seventhArgument;
				eighthArgument = arg.eighthArgument;
				ninthArgument = arg.ninthArgument;
				tenthArgument = arg.tenthArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					fourthArgument = GetAutoInitArgument<TClient, TFourthArgument>(client, 3);
					fifthArgument = GetAutoInitArgument<TClient, TFifthArgument>(client, 4);
					sixthArgument = GetAutoInitArgument<TClient, TSixthArgument>(client, 5);
					seventhArgument = GetAutoInitArgument<TClient, TSeventhArgument>(client, 6);
					eighthArgument = GetAutoInitArgument<TClient, TEighthArgument>(client, 7);
					ninthArgument = GetAutoInitArgument<TClient, TNinthArgument>(client, 8);
					tenthArgument = GetAutoInitArgument<TClient, TTenthArgument>(client, 9);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				fourthArgument = default;
				fifthArgument = default;
				sixthArgument = default;
				seventhArgument = default;
				eighthArgument = default;
				ninthArgument = default;
				tenthArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext()
			&& Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument)
			&& Service.TryGetFor(client, out thirdArgument) && Service.TryGetFor(client, out fourthArgument)
			&& Service.TryGetFor(client, out fifthArgument) && Service.TryGetFor(client, out sixthArgument)
			&& Service.TryGetFor(client, out seventhArgument) && Service.TryGetFor(client, out eighthArgument)
			&& Service.TryGetFor(client, out ninthArgument) && Service.TryGetFor(client, out tenthArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					fourthArgument = default;
					fifthArgument = default;
					sixthArgument = default;
					seventhArgument = default;
					eighthArgument = default;
					ninthArgument = default;
					tenthArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			fourthArgument = default;
			fifthArgument = default;
			sixthArgument = default;
			seventhArgument = default;
			eighthArgument = default;
			ninthArgument = default;
			tenthArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <typeparam name="TSeventhArgument"> The type of the seventh argument. </typeparam>
		/// <typeparam name="TEighthArgument"> The type of the eighth argument. </typeparam>
		/// <typeparam name="TNinthArgument"> The type of the ninth argument. </typeparam>
		/// <typeparam name="TTenthArgument"> The type of the tenth argument. </typeparam>
		/// <typeparam name="TEleventhArgument"> The type of the eleventh argument. </typeparam>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <param name="fourthArgument"> The fourth argument received, or default value if no stored argument was found. </param>
		/// <param name="fifthArgument"> The five argument received, or default value if no stored argument was found. </param>
		/// <param name="sixthArgument"> The sixth argument received, or default value if no stored argument was found. </param>
		/// <param name="seventhArgument"> The seventh argument received, or default value if no stored argument was found. </param>
		/// <param name="eighthArgument"> The eighth argument received, or default value if no stored argument was found. </param>
		/// <param name="ninthArgument"> The ninth argument received, or default value if no stored argument was found. </param>
		/// <param name="tenthArgument"> The tenth argument received, or default value if no stored argument was found. </param>
		/// <param name="eleventhArgument"> The eleventh received, or default value if no stored argument was found. </param>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument, out TNinthArgument ninthArgument, out TTenthArgument tenthArgument, out TEleventhArgument eleventhArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
				fourthArgument = arg.fourthArgument;
				fifthArgument = arg.fifthArgument;
				sixthArgument = arg.sixthArgument;
				seventhArgument = arg.seventhArgument;
				eighthArgument = arg.eighthArgument;
				ninthArgument = arg.ninthArgument;
				tenthArgument = arg.tenthArgument;
				eleventhArgument = arg.eleventhArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					fourthArgument = GetAutoInitArgument<TClient, TFourthArgument>(client, 3);
					fifthArgument = GetAutoInitArgument<TClient, TFifthArgument>(client, 4);
					sixthArgument = GetAutoInitArgument<TClient, TSixthArgument>(client, 5);
					seventhArgument = GetAutoInitArgument<TClient, TSeventhArgument>(client, 6);
					eighthArgument = GetAutoInitArgument<TClient, TEighthArgument>(client, 7);
					ninthArgument = GetAutoInitArgument<TClient, TNinthArgument>(client, 8);
					tenthArgument = GetAutoInitArgument<TClient, TTenthArgument>(client, 9);
					eleventhArgument = GetAutoInitArgument<TClient, TEleventhArgument>(client, 0);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				fourthArgument = default;
				fifthArgument = default;
				sixthArgument = default;
				seventhArgument = default;
				eighthArgument = default;
				ninthArgument = default;
				tenthArgument = default;
				eleventhArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext()
			&& Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument)
			&& Service.TryGetFor(client, out thirdArgument) && Service.TryGetFor(client, out fourthArgument)
			&& Service.TryGetFor(client, out fifthArgument) && Service.TryGetFor(client, out sixthArgument)
			&& Service.TryGetFor(client, out seventhArgument) && Service.TryGetFor(client, out eighthArgument)
			&& Service.TryGetFor(client, out ninthArgument) && Service.TryGetFor(client, out tenthArgument)
			&& Service.TryGetFor(client, out eleventhArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					fourthArgument = default;
					fifthArgument = default;
					sixthArgument = default;
					seventhArgument = default;
					eighthArgument = default;
					ninthArgument = default;
					tenthArgument = default;
					eleventhArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			fourthArgument = default;
			fifthArgument = default;
			sixthArgument = default;
			seventhArgument = default;
			eighthArgument = default;
			ninthArgument = default;
			tenthArgument = default;
			eleventhArgument = default;
			return false;
		}

		/// <summary>
		/// Retrieves arguments provided for the client object using the <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument}"/> function.
		/// <para>
		/// When called in the context of the <see cref="Context.Reset">Reset</see> event in edit mode and the <typeparamref name="TClient"/> class has the
		/// the <see cref="InitOnResetAttribute">AutoInit attribute</see> or a <see cref="RequireComponent">RequireComponent attribute</see> for each argument it accepts,
		/// then the arguments can also be retrieved autonomously by this method using methods such as <see cref="GetComponent">GetComponent</see>
		/// and <see cref="FindAnyObjectByType"/>.
		/// </para>
		/// <para>
		/// The <paramref name="client"/> must implement the <see cref="IArgs{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument}"/> interface in order for it to be used with this function.
		/// </para>
		/// </summary>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <param name="client"> The object whose dependencies to retrieve. </param>
		/// <param name="firstArgument"> The first argument received, or default value if no stored argument was found. </param>
		/// <param name="secondArgument"> The second argument received, or default value if no stored argument was found. </param>
		/// <param name="thirdArgument"> The third argument received, or default value if no stored argument was found. </param>
		/// <param name="fourthArgument"> The fourth argument received, or default value if no stored argument was found. </param>
		/// <param name="fifthArgument"> The five argument received, or default value if no stored argument was found. </param>
		/// <param name="sixthArgument"> The sixth argument received, or default value if no stored argument was found. </param>
		/// <param name="seventhArgument"> The seventh argument received, or default value if no stored argument was found. </param>
		/// <param name="eighthArgument"> The eighth argument received, or default value if no stored argument was found. </param>
		/// <param name="ninthArgument"> The ninth argument received, or default value if no stored argument was found. </param>
		/// <param name="tenthArgument"> The tenth argument received, or default value if no stored argument was found. </param>
		/// <param name="eleventhArgument"> The eleventh received, or default value if no stored argument was found. </param>
		/// <param name="twelfthArgument"> The twelfth received, or default value if no stored argument was found. </param>
		/// <typeparam name="TClient"> The type of the <paramref name="client"/> object. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <typeparam name="TSeventhArgument"> The type of the seventh argument. </typeparam>
		/// <typeparam name="TEighthArgument"> The type of the eighth argument. </typeparam>
		/// <typeparam name="TNinthArgument"> The type of the ninth argument. </typeparam>
		/// <typeparam name="TTenthArgument"> The type of the tenth argument. </typeparam>
		/// <typeparam name="TEleventhArgument"> The type of the eleventh argument. </typeparam>
		/// <typeparam name="TTwelfthArgument"> The type of the twelfth argument. </typeparam>
		/// <returns> <see langword="true"/> if arguments had been provided for the object; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="ArgumentNullException" > Thrown if client argument is null. </exception>
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
			(Context context, [DisallowNull] TClient client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument, out TNinthArgument ninthArgument, out TTenthArgument tenthArgument, out TEleventhArgument eleventhArgument, out TTwelfthArgument twelfthArgument)
				where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(client is Object obj ? !obj : client is null)
			{
				throw new ArgumentNullException($"The {typeof(TClient).Name} whose dependencies you are trying to get is null.", null as Exception);
			}
			#endif

			var clientType = client.GetType();
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args[i];
				if(arg.clientType == clientType)
				{
				firstArgument = arg.firstArgument;
				secondArgument = arg.secondArgument;
				thirdArgument = arg.thirdArgument;
				fourthArgument = arg.fourthArgument;
				fifthArgument = arg.fifthArgument;
				sixthArgument = arg.sixthArgument;
				seventhArgument = arg.seventhArgument;
				eighthArgument = arg.eighthArgument;
				ninthArgument = arg.ninthArgument;
				tenthArgument = arg.tenthArgument;
				eleventhArgument = arg.eleventhArgument;
				twelfthArgument = arg.twelfthArgument;
					Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args[i].received = true;
					return true;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				// When a client has an initializer attached, the initializer takes over the responsibility
				// of determining the initialization arguments - even if the client has the InitInEditModeAttribute.
				if(TryPrepareArgumentsForAutoInit<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>(client, context))
				{
					firstArgument = GetAutoInitArgument<TClient, TFirstArgument>(client, 0);
					secondArgument = GetAutoInitArgument<TClient, TSecondArgument>(client, 1);
					thirdArgument = GetAutoInitArgument<TClient, TThirdArgument>(client, 2);
					fourthArgument = GetAutoInitArgument<TClient, TFourthArgument>(client, 3);
					fifthArgument = GetAutoInitArgument<TClient, TFifthArgument>(client, 4);
					sixthArgument = GetAutoInitArgument<TClient, TSixthArgument>(client, 5);
					seventhArgument = GetAutoInitArgument<TClient, TSeventhArgument>(client, 6);
					eighthArgument = GetAutoInitArgument<TClient, TEighthArgument>(client, 7);
					ninthArgument = GetAutoInitArgument<TClient, TNinthArgument>(client, 8);
					tenthArgument = GetAutoInitArgument<TClient, TTenthArgument>(client, 9);
					eleventhArgument = GetAutoInitArgument<TClient, TEleventhArgument>(client, 0);
					twelfthArgument = GetAutoInitArgument<TClient, TTwelfthArgument>(client, 11);
					return true;
				}

				firstArgument = default;
				secondArgument = default;
				thirdArgument = default;
				fourthArgument = default;
				fifthArgument = default;
				sixthArgument = default;
				seventhArgument = default;
				eighthArgument = default;
				ninthArgument = default;
				tenthArgument = default;
				eleventhArgument = default;
				twelfthArgument = default;
				return false;
			}
			#endif

			if(context.IsUnitySafeContext()
			&& Service.TryGetFor(client, out firstArgument) && Service.TryGetFor(client, out secondArgument)
			&& Service.TryGetFor(client, out thirdArgument) && Service.TryGetFor(client, out fourthArgument)
			&& Service.TryGetFor(client, out fifthArgument) && Service.TryGetFor(client, out sixthArgument)
			&& Service.TryGetFor(client, out seventhArgument) && Service.TryGetFor(client, out eighthArgument)
			&& Service.TryGetFor(client, out ninthArgument) && Service.TryGetFor(client, out tenthArgument)
			&& Service.TryGetFor(client, out eleventhArgument) && Service.TryGetFor(client, out twelfthArgument))
			{
				if(client is Component component && InitializerUtility.HasCustomInitArguments(component))
				{
					firstArgument = default;
					secondArgument = default;
					thirdArgument = default;
					fourthArgument = default;
					fifthArgument = default;
					sixthArgument = default;
					seventhArgument = default;
					eighthArgument = default;
					ninthArgument = default;
					tenthArgument = default;
					eleventhArgument = default;
					twelfthArgument = default;
					return false;
				}

				return true;
			}

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.TryGet<{clientType.Name}, {typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}...>: <color=red>False</color> - args did not contain an entry for the client.", client as Object);
			#endif

			firstArgument = default;
			secondArgument = default;
			thirdArgument = default;
			fourthArgument = default;
			fifthArgument = default;
			sixthArgument = default;
			seventhArgument = default;
			eighthArgument = default;
			ninthArgument = default;
			tenthArgument = default;
			eleventhArgument = default;
			twelfthArgument = default;
			return false;
		}

		/// <summary>
		/// Acquire the service that the <see paramref="client"/> depends on and pass it to its
		/// <see cref="IInitializable{TArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TArgument argument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(argument);
				#endif

				client.Init(argument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(argument);
			return true;
		}

		/// <summary>
		/// Acquire the two services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument);
				#endif

				client.Init(firstArgument, secondArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument);
			return true;
		}

		/// <summary>
		/// Acquire the three services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument, TThirdArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument, thirdArgument);
				#endif

				client.Init(firstArgument, secondArgument, thirdArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument, thirdArgument);
			return true;
		}

		/// <summary>
		/// Acquire the four services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument);
				#endif

				client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument);
			return true;
		}

		/// <summary>
		/// Acquire the five services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);
				#endif

				client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);
			return true;
		}

		/// <summary>
		/// Acquire the six services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);
				#endif

				client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);
			return true;
		}

		/// <summary>
		/// Acquire the seven services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
			(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);
				#endif

				client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);
			return true;
		}

		/// <summary>
		/// Acquire the eight services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
			(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);
				#endif

				client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);
			return true;
		}

		/// <summary>
		/// Acquire the nine services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
			(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument, out TNinthArgument ninthArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);
				#endif

				client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);
			return true;
		}

		/// <summary>
		/// Acquire the ten services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
			(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument, out TNinthArgument ninthArgument, out TTenthArgument tenthArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);
				#endif

				client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);
			return true;
		}

		/// <summary>
		/// Acquire the eleven services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
			(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument, out TNinthArgument ninthArgument, out TTenthArgument tenthArgument, out TEleventhArgument eleventhArgument))
			{
				return false;
			}

			if(client is not MonoBehaviour<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>)
			{
				client.InitState = InitState.Initializing;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				try {
				#endif

				#if DEBUG
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
				}
				#endif

				#if DEBUG || INIT_ARGS_SAFE_MODE
				client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);
				#endif

				client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);

				#if DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					#if UNITY_EDITOR
					if(context.IsEditMode())
					{
						client.InitState = InitState.Uninitialized;
						throw;
					}
					#endif

					// An exception thrown by Init means that initialization has failed, unlike Init returning
					// false, which only means that all the dependencies were not available just yet.
					InitializerUtility.OnClientInitFailed(client, exception);
					throw;
				}
				#if DEBUG
				finally
				{
					if(client is Object unityObject)
					{
						ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
					}
				}
				#endif
				#endif

				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
				}
				else
				#endif
				{
					client.InitState = InitState.Initialized;
				}

				return true;
			}

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);
			return true;
		}

		/// <summary>
		/// Acquire the twelve services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
			(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
		{
			if(client.InitState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			if(!TryGet(context, client, out TFirstArgument firstArgument, out TSecondArgument secondArgument, out TThirdArgument thirdArgument, out TFourthArgument fourthArgument, out TFifthArgument fifthArgument, out TSixthArgument sixthArgument, out TSeventhArgument seventhArgument, out TEighthArgument eighthArgument, out TNinthArgument ninthArgument, out TTenthArgument tenthArgument, out TEleventhArgument eleventhArgument, out TTwelfthArgument twelfthArgument))
			{
				return false;
			}

			client.InitState = InitState.Initializing;

			#if DEBUG || INIT_ARGS_SAFE_MODE
			try {
			#endif

			#if DEBUG
			if(client is Object unityObject)
			{
				ServiceDebuggerExceptionRecorder.BeginInitializing(unityObject);
			}
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			}
			catch(Exception exception)
			{
				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					client.InitState = InitState.Uninitialized;
					throw;
				}
				#endif

				// An exception thrown by Init means that initialization has failed, unlike Init returning
				// false, which only means that all the dependencies were not available just yet.
				InitializerUtility.OnClientInitFailed(client, exception);
				throw;
			}
			#if DEBUG
			finally
			{
				if(client is Object unityObject)
				{
					ServiceDebuggerExceptionRecorder.EndInitializing(unityObject);
				}
			}
			#endif
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				client.InitState = InitState.Uninitialized;
			}
			else
			#endif
			{
				client.InitState = InitState.Initialized;
			}

			return true;
		}

		/// <summary>
		/// Acquire the service that the <see paramref="client"/> depends on and pass it to its
		/// <see cref="IInitializable{TArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TArgument>([DisallowNull]TClient client) where TClient : MonoBehaviour, IInitializable<TArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var argument = await Service.GetForAsync<TArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(argument);
			#endif

			client.Init(argument);
		}

		/// <summary>
		/// Acquire the two services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument);
			#endif

			client.Init(firstArgument, secondArgument);
		}

		/// <summary>
		/// Acquire the three services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument);
		}

		/// <summary>
		/// Acquire the four services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);
			var fourthArgument = await Service.GetForAsync<TFourthArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument);
		}

		/// <summary>
		/// Acquire the five services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);
			var fourthArgument = await Service.GetForAsync<TFourthArgument>(client, cancellationToken);
			var fifthArgument = await Service.GetForAsync<TFifthArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);
		}

		/// <summary>
		/// Acquire the six services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);
			var fourthArgument = await Service.GetForAsync<TFourthArgument>(client, cancellationToken);
			var fifthArgument = await Service.GetForAsync<TFifthArgument>(client, cancellationToken);
			var sixthArgument = await Service.GetForAsync<TSixthArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);
		}

		/// <summary>
		/// Acquire the seven services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);
			var fourthArgument = await Service.GetForAsync<TFourthArgument>(client, cancellationToken);
			var fifthArgument = await Service.GetForAsync<TFifthArgument>(client, cancellationToken);
			var sixthArgument = await Service.GetForAsync<TSixthArgument>(client, cancellationToken);
			var seventhArgument = await Service.GetForAsync<TSeventhArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);
		}

		/// <summary>
		/// Acquire the eight services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);
			var fourthArgument = await Service.GetForAsync<TFourthArgument>(client, cancellationToken);
			var fifthArgument = await Service.GetForAsync<TFifthArgument>(client, cancellationToken);
			var sixthArgument = await Service.GetForAsync<TSixthArgument>(client, cancellationToken);
			var seventhArgument = await Service.GetForAsync<TSeventhArgument>(client, cancellationToken);
			var eighthArgument = await Service.GetForAsync<TEighthArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);
		}

		/// <summary>
		/// Acquire the nine services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);
			var fourthArgument = await Service.GetForAsync<TFourthArgument>(client, cancellationToken);
			var fifthArgument = await Service.GetForAsync<TFifthArgument>(client, cancellationToken);
			var sixthArgument = await Service.GetForAsync<TSixthArgument>(client, cancellationToken);
			var seventhArgument = await Service.GetForAsync<TSeventhArgument>(client, cancellationToken);
			var eighthArgument = await Service.GetForAsync<TEighthArgument>(client, cancellationToken);
			var ninthArgument = await Service.GetForAsync<TNinthArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);
		}

		/// <summary>
		/// Acquire the ten services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);
			var fourthArgument = await Service.GetForAsync<TFourthArgument>(client, cancellationToken);
			var fifthArgument = await Service.GetForAsync<TFifthArgument>(client, cancellationToken);
			var sixthArgument = await Service.GetForAsync<TSixthArgument>(client, cancellationToken);
			var seventhArgument = await Service.GetForAsync<TSeventhArgument>(client, cancellationToken);
			var eighthArgument = await Service.GetForAsync<TEighthArgument>(client, cancellationToken);
			var ninthArgument = await Service.GetForAsync<TNinthArgument>(client, cancellationToken);
			var tenthArgument = await Service.GetForAsync<TTenthArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);
		}

		/// <summary>
		/// Acquire the eleven services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument}"/>.
		/// </param>
		/// <returns>
		/// A task that completes once all services have been acquired and passed to the <paramref name="client"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);
			var fourthArgument = await Service.GetForAsync<TFourthArgument>(client, cancellationToken);
			var fifthArgument = await Service.GetForAsync<TFifthArgument>(client, cancellationToken);
			var sixthArgument = await Service.GetForAsync<TSixthArgument>(client, cancellationToken);
			var seventhArgument = await Service.GetForAsync<TSeventhArgument>(client, cancellationToken);
			var eighthArgument = await Service.GetForAsync<TEighthArgument>(client, cancellationToken);
			var ninthArgument = await Service.GetForAsync<TNinthArgument>(client, cancellationToken);
			var tenthArgument = await Service.GetForAsync<TTenthArgument>(client, cancellationToken);
			var eleventhArgument = await Service.GetForAsync<TEleventhArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);
		}

		/// <summary>
		/// Acquire the twelve services that the <see paramref="client"/> depends on and pass them to its
		/// <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument}.Init"/> method.
		/// </summary>
		/// <param name="client">
		/// The object to initialize. It must implement <see cref="IInitializable{TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument}"/>.
		/// </param>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize the client with them; otherwise, <see langword="false"/>.
		/// </returns>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InjectAsync<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>([DisallowNull] TClient client) where TClient : MonoBehaviour, IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
		{
			var cancellationToken = client.destroyCancellationToken;
			var firstArgument = await Service.GetForAsync<TFirstArgument>(client, cancellationToken);
			var secondArgument = await Service.GetForAsync<TSecondArgument>(client, cancellationToken);
			var thirdArgument = await Service.GetForAsync<TThirdArgument>(client, cancellationToken);
			var fourthArgument = await Service.GetForAsync<TFourthArgument>(client, cancellationToken);
			var fifthArgument = await Service.GetForAsync<TFifthArgument>(client, cancellationToken);
			var sixthArgument = await Service.GetForAsync<TSixthArgument>(client, cancellationToken);
			var seventhArgument = await Service.GetForAsync<TSeventhArgument>(client, cancellationToken);
			var eighthArgument = await Service.GetForAsync<TEighthArgument>(client, cancellationToken);
			var ninthArgument = await Service.GetForAsync<TNinthArgument>(client, cancellationToken);
			var tenthArgument = await Service.GetForAsync<TTenthArgument>(client, cancellationToken);
			var eleventhArgument = await Service.GetForAsync<TEleventhArgument>(client, cancellationToken);
			var twelfthArgument = await Service.GetForAsync<TTwelfthArgument>(client, cancellationToken);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			client.Validate(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument);
			#endif

			client.Init(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument);
		}

		/// <summary>
		/// Clears argument provided for client of type <typeparamref name="TClient"/> using the <see cref="Set{TClient, TArgument}"/> function
		/// and returns a value indicating if the argument was not received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object whose argument is cleared. </typeparam>
		/// <typeparam name="TArgument"> The type of the dependency. </typeparam>
		/// <returns>
		/// <see langword="true"/> if argument for <typeparamref name="TClient"/> class was provided
		/// using <see cref="Set{TClient, TArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TClient, TArgument>()
			where TClient : IArgs<TArgument>
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Clear<{typeof(TClient).Name}, {typeof(TArgument).Name}>()");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Arg<TArgument>.threadLock) {
			#endif

			for(int i = Arg<TArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Arg<TArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Arg<TArgument>.args, i);
					return !arg.received;
				}
			}

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			return false;
		}

		/// <summary>
		/// Clears arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument}"/> function
		/// and returns a value indicating if the arguments were not received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object whose arguments are cleared. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first dependency. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second dependency. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> class were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TClient, TFirstArgument, TSecondArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Clears arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/> function
		/// and returns a value indicating if the arguments were not received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object whose arguments are cleared. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first dependency. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second dependency. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third dependency. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> class were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Clears arguments previously provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/> function
		/// and returns a value indicating if the arguments were not received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object whose arguments are cleared. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> class were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Clears arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/> function
		/// and returns a value indicating if the arguments were not received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object whose arguments are cleared. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> class were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Clears arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>
		/// function and returns a value indicating if the arguments were not received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object whose arguments are cleared. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> class were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		public static bool Clear<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Clears dependency previously injected for client of type <paramref name="clientType"/> using the
		/// <see cref="Set{TClient, TArgument}"/> function.
		/// </summary>
		/// <typeparam name="TArgument"> The type of the dependency. </typeparam>
		/// <param name="clientType"> The type of the object whose dependency is cleared. </param>
		/// <returns> <see langword="true"/> if dependencies were cleared, which means that they had been stored for the <typeparamref name="TClient"/>
		/// using the <see cref="Set{TClient, TArgument}"/> function but never retrieved using
		/// <see cref="TryGet{TClient, TArgument}"/>; otherwise, <see langword="false"/>.
		/// <returns>
		/// <see langword="true"/> if argument for <paramref name="clientType">client type</paramref> was provided
		/// using <see cref="Set{TClient, TArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		/// <exception cref="ArgumentNullException" > Thrown if the <paramref name="clientType"/> argument is <see langword="null"/>. </exception>
		public static bool Clear<TArgument>([DisallowNull] Type clientType)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Clear<{typeof(TArgument).Name}>({clientType.Name});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Arg<TArgument>.threadLock) {
			#endif

			for(int i = Arg<TArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Arg<TArgument>.args[i];
				if(arg.clientType == clientType)
				{
					RemoveAt(ref Arg<TArgument>.args, i);
					return !arg.received;
				}
			}

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			return false;
		}

		/// <summary>
		/// Clears dependencies previously injected for client of type <paramref name="clientType"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument}"/> function.
		/// </summary>
		/// <typeparam name="TFirstArgument"> The type of the first dependency. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second dependency. </typeparam>
		/// <param name="clientType"> The type of the object whose dependencies are cleared. </param>
		/// <returns>
		/// <see langword="true"/> if arguments for <paramref name="clientType">client type</paramref> were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TFirstArgument, TSecondArgument>([DisallowNull] Type clientType)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument>.args[i];
				if(arg.clientType == clientType)
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Clears dependencies previously injected for client of type <paramref name="clientType"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/> function.
		/// </summary>
		/// <typeparam name="TFirstArgument"> The type of the first dependency. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second dependency. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third dependency. </typeparam>
		/// <param name="clientType"> The type of the object whose dependencies are cleared. </param>
		/// <returns>
		/// <see langword="true"/> if arguments for <paramref name="clientType">client type</paramref> were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TFirstArgument, TSecondArgument, TThirdArgument>([DisallowNull] Type clientType)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args[i];
				if(arg.clientType == clientType)
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Clears dependencies previously injected for client of type <paramref name="clientType"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/> function.
		/// </summary>
		/// <typeparam name="TFirstArgument"> The type of the first dependency. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second dependency. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third dependency. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth dependency. </typeparam>
		/// <param name="clientType"> The type of the object whose dependencies are cleared. </param>
		/// <returns>
		/// <see langword="true"/> if arguments for <paramref name="clientType">client type</paramref> were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>([DisallowNull] Type clientType)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args[i];
				if(arg.clientType == clientType)
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Clears dependencies previously injected for client of type <paramref name="clientType"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/> function.
		/// </summary>
		/// <typeparam name="TFirstArgument"> The type of the first dependency. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second dependency. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third dependency. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth dependency. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth dependency. </typeparam>
		/// <param name="clientType"> The type of the object whose dependencies are cleared. </param>
		/// <returns>
		/// <see langword="true"/> if arguments for <paramref name="clientType">client type</paramref> were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>([DisallowNull] Type clientType)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args[i];
				if(arg.clientType == clientType)
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Clears dependencies previously injected for client of type <paramref name="clientType"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/> function.
		/// </summary>
		/// <typeparam name="TFirstArgument"> The type of the first dependency. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second dependency. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third dependency. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth dependency. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth dependency. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth dependency. </typeparam>
		/// <param name="clientType"> The type of the object whose dependencies are cleared. </param>
		/// <returns>
		/// <see langword="true"/> if arguments for <paramref name="clientType">client type</paramref> were provided
		/// using <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/> but never retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Clear<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>([DisallowNull] Type clientType)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args[i];
				if(arg.clientType == clientType)
				{
					RemoveAt(ref Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args, i);
					return !arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if argument provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TArgument}"/> function was received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the argument was provided. </typeparam>
		/// <typeparam name="TArgument"> The type of the argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TArgument>([MaybeNull] TClient client)
			where TClient : IArgs<TArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Arg<TArgument>.threadLock) {
			#endif

			for(int i = Arg<TArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Arg<TArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					return arg.received;
				}
			}

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument}"/> function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument>(TClient client)
			where TClient : IArgs<TFirstArgument, TSecondArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument>.args[i];
				if(arg.clientType == client.GetType())
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/>
		/// function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument, TThirdArgument>(TClient client)
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args[i];
				if(arg.clientType == client.GetType())
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/>
		/// function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(TClient client)
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args[i];
				if(arg.clientType == client.GetType())
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/>
		/// function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(TClient client)
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args[i];
				if(arg.clientType == client.GetType())
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>
		/// function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(TClient client)
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args[i];
				if(arg.clientType == client.GetType())
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if argument provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TArgument}"/> function was received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the argument was provided. </typeparam>
		/// <typeparam name="TArgument"> The type of the argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TArgument>()
			where TClient : IArgs<TArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Arg<TArgument>.threadLock) {
			#endif

			for(int i = Arg<TArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Arg<TArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					return arg.received;
				}
			}

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif

			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument}"/> function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/>
		/// function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument, TThirdArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/>
		/// function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/>
		/// function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		/// <summary>
		/// Returns a value indicating if arguments provided for client of type <typeparamref name="TClient"/> using the
		/// <see cref="Set{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>
		/// function were received by the client.
		/// </summary>
		/// <typeparam name="TClient"> The type of the object to which the arguments were provided. </typeparam>
		/// <typeparam name="TFirstArgument"> The type of the first argument. </typeparam>
		/// <typeparam name="TSecondArgument"> The type of the second argument. </typeparam>
		/// <typeparam name="TThirdArgument"> The type of the third argument. </typeparam>
		/// <typeparam name="TFourthArgument"> The type of the fourth argument. </typeparam>
		/// <typeparam name="TFifthArgument"> The type of the fifth argument. </typeparam>
		/// <typeparam name="TSixthArgument"> The type of the sixth argument. </typeparam>
		/// <returns>
		/// <see langword="true"/> if arguments for <typeparamref name="TClient"/> were retrieved using
		/// <see cref="TryGet{TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument}"/>; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Received<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>()
			where TClient : IArgs<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.threadLock) {
			#endif
			for(int i = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args.Length - 1; i >= 0; i--)
			{
				var arg = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args[i];
				if(arg.clientType == typeof(TClient))
				{
					return arg.received;
				}
			}
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
			return false;
		}

		[Obsolete("Use Inject<TClient, TArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TArgument> => Inject<TClient, TArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument> => Inject<TClient, TFirstArgument, TSecondArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>(client, context);
		[Obsolete("Use Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>(TClient client, Context context = Context.MainThread) instead.")]
		public static bool TryGet<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>(TClient client, Context context = Context.MainThread) where TClient : IInitializable<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument> => Inject<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>(client, context);

		internal static void Set<TArgument>([DisallowNull] Type clientType, TArgument argument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{clientType.Name}, {typeof(TArgument).Name}>({argument});");
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Arg<TArgument>.threadLock) {
			#endif

			var args = Arg<TArgument>.args; 
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Arg<TArgument>.args[i] = new(clientType, argument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, argument);
				Arg<TArgument>.args = args;
				return;
			}

			Arg<TArgument>.args = new[] { new Arg<TArgument>(clientType, argument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument>.args[i] = new(clientType, firstArgument, secondArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument);
				Args<TFirstArgument, TSecondArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument>(clientType, firstArgument, secondArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument>(clientType, firstArgument, secondArgument, thirdArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument,
			TThirdArgument thirdArgument, TFourthArgument fourthArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument,
			TFourthArgument fourthArgument, TFifthArgument fifthArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument,
			TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument,
			TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument,
			TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument,
			TSeventhArgument seventhArgument, TEighthArgument eighthArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument,
			TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument,
			TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}, {typeof(TNinthArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument}, {ninthArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument,
			TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument,
			TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument,
			TTenthArgument tenthArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}, {typeof(TNinthArgument).Name}, {typeof(TTenthArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument}, {ninthArgument}, {tenthArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument,
			TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument,
			TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument,
			TTenthArgument tenthArgument, TEleventhArgument eleventhArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}, {typeof(TNinthArgument).Name}, {typeof(TTenthArgument).Name}, {typeof(TEleventhArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument}, {ninthArgument}, {tenthArgument}, {eleventhArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		internal static void Set<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
			([DisallowNull] Type clientType, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument,
			TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument,
			TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument,
			TTenthArgument tenthArgument, TEleventhArgument eleventhArgument, TTwelfthArgument twelfthArgument)
		{
			#if DEV_MODE && DEBUG_ENABLED
			Debug.Log($"InitArgs.Set<{typeof(TFirstArgument).Name}, {typeof(TSecondArgument).Name}, {typeof(TThirdArgument).Name}, {typeof(TFourthArgument).Name}, {typeof(TFifthArgument).Name}, {typeof(TSixthArgument).Name}, {typeof(TSeventhArgument).Name}, {typeof(TEighthArgument).Name}, {typeof(TNinthArgument).Name}, {typeof(TTenthArgument).Name}, {typeof(TEleventhArgument).Name}, {typeof(TTwelfthArgument).Name}>({clientType.Name}, {firstArgument}, {secondArgument}, {thirdArgument}, {fourthArgument}, {fifthArgument}, {sixthArgument}, {seventhArgument}, {eighthArgument}, {ninthArgument}, {tenthArgument}, {eleventhArgument}, {twelfthArgument});");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(clientType is null)
			{
				throw new ArgumentNullException(nameof(clientType));
			}
			#endif

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.threadLock) {
			#endif

			var args = Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args;
			if(args.Length > 0)
			{
				for(int i = args.Length - 1; i >= 0; i--)
				{
					if(args[i].clientType == clientType)
					{
						Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args[i] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument);
						return;
					}
				}

				var index = args.Length;
				Array.Resize(ref args, index + 1);
				args[index] = new(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument);
				Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args = args;
				return;
			}

			Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>.args = new[] { new Args<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>(clientType, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument) };

			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			}
			#endif
		}

		private static void RemoveAt<T>(ref T[] array, int index)
		{
			if(array.Length is 1)
			{
				array = Array.Empty<T>();
				return;
			}
			
			for(int i = array.Length - 2; i >= index; i--)
			{
				array[i] = array[i + 1];
			}

			Array.Resize(ref array, array.Length - 1);
		}
	}
}