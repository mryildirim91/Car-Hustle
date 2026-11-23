using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using UnityEngine;
using static Sisus.NullExtensions;
using Component = UnityEngine.Component;
using Object = UnityEngine.Object;
#if DEBUG
using Sisus.Init.EditorOnly;
#endif
#if UNITY_EDITOR
using Sisus.Init.ValueProviders;
using UnityEditor;
using UnityEngine.UIElements;
using static Sisus.Init.EditorOnly.AutoInitUtility;
using static Sisus.Init.ServiceUtility;
using Debug = UnityEngine.Debug;

[assembly:InternalsVisibleTo("InitArgs.Odin")]
#endif

namespace Sisus.Init.Internal
{
	/// <summary>
	/// Utility methods related to initializers.
	/// </summary>
	public static class InitializerUtility
	{
		internal const string InitArgumentMetadataClassName = "Init";
		internal const NullArgumentGuard DefaultNullArgumentGuardFlags = NullArgumentGuard.EditModeWarning | NullArgumentGuard.RuntimeException;

		internal const string TargetTooltip =
			"Existing target instance to initialize.\n\n" +

			"If value is null then the argument is passed to a new instance that is attached to the " +
			"same GameObject that this initializer is attached to.\n\n" +

			"If value is a prefab then the argument is injected to a new instance of that prefab.";

		internal const string NullArgumentGuardTooltip =
			"Specifies how this object should guard against the argument being null.\n\n" +
			
			"Edit Mode Warning:\nWarn about the arguments being null in edit mode.\n" +
			"Note that validation in edit mode might not give accurate results if the argument is a service that only becomes available at runtime.\n\n" +
			
			"Runtime Exception:\nThrow an exception if the argument is null at runtime when it should be injected to the client.";

		internal const string NullGuardFailedDefaultMessage = "A missing argument was detected.\n\nIf the argument is allowed to be null set the Null Argument Guard to None.\n\nIf the argument is a service that only becomes available at runtime configure the Null Argument Guard to Runtime Exception only.";

		internal static readonly Dictionary<Type, int> argumentCountsByIInitializerTypeDefinition = new(12)
		{
			{ typeof(IInitializer<,>), 1 },
			{ typeof(IInitializer<,,>), 2 },
			{ typeof(IInitializer<,,,>), 3 },
			{ typeof(IInitializer<,,,,>), 4 },
			{ typeof(IInitializer<,,,,,>), 5 },
			{ typeof(IInitializer<,,,,,,>), 6 },
			{ typeof(IInitializer<,,,,,,,>), 7 },
			{ typeof(IInitializer<,,,,,,,,>), 8 },
			{ typeof(IInitializer<,,,,,,,,,>), 9 },
			{ typeof(IInitializer<,,,,,,,,,,>), 10 },
			{ typeof(IInitializer<,,,,,,,,,,,>), 11 },
			{ typeof(IInitializer<,,,,,,,,,,,,>), 12 }
		};

		internal static readonly Dictionary<Type, int> argumentCountsByIServiceInitializerTypeDefinition = new(24)
		{
			{ typeof(IServiceInitializer<>), 0 },
			{ typeof(IServiceInitializer<,>), 1 },
			{ typeof(IServiceInitializer<,,>), 2 },
			{ typeof(IServiceInitializer<,,,>), 3 },
			{ typeof(IServiceInitializer<,,,,>), 4 },
			{ typeof(IServiceInitializer<,,,,,>), 5 },
			{ typeof(IServiceInitializer<,,,,,,>), 6 },
			{ typeof(IServiceInitializer<,,,,,,,>), 7 },
			{ typeof(IServiceInitializer<,,,,,,,,>), 8 },
			{ typeof(IServiceInitializer<,,,,,,,,,>), 9 },
			{ typeof(IServiceInitializer<,,,,,,,,,,>), 10 },
			{ typeof(IServiceInitializer<,,,,,,,,,,,>), 11 },
			{ typeof(IServiceInitializer<,,,,,,,,,,,,>), 12 },
			{ typeof(IServiceInitializerAsync<>), 0 },
			{ typeof(IServiceInitializerAsync<,>), 1 },
			{ typeof(IServiceInitializerAsync<,,>), 2 },
			{ typeof(IServiceInitializerAsync<,,,>), 3 },
			{ typeof(IServiceInitializerAsync<,,,,>), 4 },
			{ typeof(IServiceInitializerAsync<,,,,,>), 5 },
			{ typeof(IServiceInitializerAsync<,,,,,,>), 6 },
			{ typeof(IServiceInitializerAsync<,,,,,,,>), 7 },
			{ typeof(IServiceInitializerAsync<,,,,,,,,>), 8 },
			{ typeof(IServiceInitializerAsync<,,,,,,,,,>), 9 },
			{ typeof(IServiceInitializerAsync<,,,,,,,,,,>), 10 },
			{ typeof(IServiceInitializerAsync<,,,,,,,,,,,>), 11 },
			{ typeof(IServiceInitializerAsync<,,,,,,,,,,,,>), 12 }
		};

		internal static readonly HashSet<Type> serviceInitializerTypeDefinitions = new(12)
		{
			typeof(ServiceInitializer<>),
			typeof(ServiceInitializer<,>),
			typeof(ServiceInitializer<,,>),
			typeof(ServiceInitializer<,,,>),
			typeof(ServiceInitializer<,,,,>),
			typeof(ServiceInitializer<,,,,,>),
			typeof(ServiceInitializer<,,,,,,>),
			typeof(ServiceInitializerAsync<>),
			typeof(ServiceInitializerAsync<,>),
			typeof(ServiceInitializerAsync<,,>),
			typeof(ServiceInitializerAsync<,,,>),
			typeof(ServiceInitializerAsync<,,,,>),
			typeof(ServiceInitializerAsync<,,,,,>),
			typeof(ServiceInitializerAsync<,,,,,,>),
		};

		internal static readonly Dictionary<Type, int> argumentCountsByIXArgumentsTypeDefinition = new(12)
		{
			{ typeof(IOneArgument), 1 },
			{ typeof(ITwoArguments), 2 },
			{ typeof(IThreeArguments), 3 },
			{ typeof(IFourArguments), 4 },
			{ typeof(IFiveArguments), 5 },
			{ typeof(ISixArguments), 6 },
			{ typeof(ISevenArguments), 7 },
			{ typeof(IEightArguments), 8 },
			{ typeof(INineArguments), 9 },
			{ typeof(ITenArguments), 10 },
			{ typeof(IElevenArguments), 11 },
			{ typeof(ITwelveArguments), 12 }
		};

		private static Type[] typeArray = new Type[3];

		public static bool TryGetClientAndInitArgumentTypes(Type initializerType, [MaybeNullWhen(false), NotNullWhen(true)] out Type clientType, [MaybeNullWhen(false), NotNullWhen(true)] out Type[] initArgumentTypes)
		{
			if(initializerType.GetInterfaces().Select(GetFromInterface).OrderByDescending(x => x.initArgumentTypes.Length).FirstOrDefault() is { clientType: not null} result)
			{
				clientType = result.clientType;
				initArgumentTypes = result.initArgumentTypes;
				return true;
			}

			clientType = null;
			initArgumentTypes = null;
			return false;

			(Type clientType, Type[] initArgumentTypes) GetFromInterface(Type interfaceType)
			{
				if(interfaceType.IsGenericType && argumentCountsByIInitializerTypeDefinition.ContainsKey(interfaceType.GetGenericTypeDefinition()))
				{
					var genericArguments = interfaceType.GetGenericArguments();
					return (genericArguments[0], genericArguments.Skip(1).ToArray());
				}

				return (null, Array.Empty<Type>());
			}
		}

		public static bool TryGetClientType(Type initializerType, out Type clientType)
		{
			foreach(var interfaceType in initializerType.GetInterfaces())
			{
				if(interfaceType.IsGenericType && argumentCountsByIInitializerTypeDefinition.ContainsKey(interfaceType.GetGenericTypeDefinition()))
				{
					var genericArguments = interfaceType.GetGenericArguments();
					clientType = genericArguments[0];
					return true;
				}
			}

			clientType = null;
			return false;
		}

		private static readonly Dictionary<(Type initializerOrClientType, Type argumentType, int argumentIndex), bool> isNullAllowedCache = new();

		/// <summary>
		/// Gets a value indicating whether the Init argument at the given index is allowed to be <see langword="null"/>
		/// for the given type of initializer.
		/// <para>
		/// An argument is considered to be allowed to be null if
		/// the corresponding parameter of the client's <c>Init</c> method has a default value of <see langword="null"/>,
		/// is a nullable reference type, or has the <see cref="AllowNullAttribute"/>;
		/// or if the corresponding field in the <c>Init</c> class nested inside the initializer has the
		/// <see cref="AllowNullAttribute"/> or the <see cref="MaybeNullAttribute"/>.
		/// </para>
		/// </summary>
		internal static bool IsNullAllowed([DisallowNull] Type initializerType, int argumentIndex)
		{
			var key = (initializerType, (Type)null, argumentIndex);
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(isNullAllowedCache)
			#endif
			{
				if(isNullAllowedCache.TryGetValue(key, out bool result))
				{
					return result;
				}

				result = GetIsNullAllowed(initializerType, argumentIndex);
				isNullAllowedCache.Add(key, result);
				return result;
			}

			static bool GetIsNullAllowed(Type initializerType, int argumentIndex)
			{
				if(argumentIndex < 0 || !TryGetClientAndInitArgumentTypes(initializerType, out var clientType, out var argumentTypes) || argumentIndex >= argumentTypes.Length)
				{
					return false;
				}

				if(IsInitFieldMarkedAllowNull(initializerType, argumentTypes, argumentIndex))
				{
					return true;
				}

				return TryGetInitParameters(clientType, argumentTypes, out var parameters) && IsNullAllowed(parameters[argumentIndex]);
			}
		}

		/// <summary>
		/// Gets a value indicating whether the Init argument at the given index is allowed to be <see langword="null"/>
		/// based on the parameter list of the client's <c>Init</c> method.
		/// </summary>
		internal static bool IsNullAllowed([DisallowNull] Type clientType, [DisallowNull] Type argumentType, int argumentIndex)
		{
			var key = (clientType, argumentType, argumentIndex);
			#if INIT_ARGS_THREAD_SAFETY_ENABLED && !INIT_ARGS_THREAD_SAFETY_DISABLED
			lock(isNullAllowedCache)
			#endif
			{
				if(isNullAllowedCache.TryGetValue(key, out bool result))
				{
					return result;
				}

				result = false;
				bool found = false;
				if(argumentIndex >= 0)
				{
					// Prefer the most derived Init method that matches.
					for(var type = clientType; !found && !TypeUtility.IsNullOrBaseType(type); type = type.BaseType)
					{
						foreach(var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
						{
							if(method.Name != "Init")
							{
								continue;
							}

							var parameters = method.GetParameters();
							if(argumentIndex < parameters.Length && parameters[argumentIndex].ParameterType == argumentType)
							{
								result = IsNullAllowed(parameters[argumentIndex]);
								found = true;
								break;
							}
						}
					}
				}

				isNullAllowedCache.Add(key, result);
				return result;
			}
		}

		internal static bool TryGetInitParameters([DisallowNull] Type clientType, Type[] parameterTypes, [MaybeNullWhen(false), NotNullWhen(true)] out ParameterInfo[] parameters)
		{
			for(var type = clientType; !TypeUtility.IsNullOrBaseType(type); type = type.BaseType)
			{
				foreach(var initMethod in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
				{
					if(initMethod.Name != "Init")
					{
						continue;
					}

					parameters = initMethod.GetParameters();
					if(parameters.Length != parameterTypes.Length)
					{
						continue;
					}

					int i = parameters.Length - 1;
					while(i >= 0 && parameters[i].ParameterType == parameterTypes[i])
					{
						i--;
					}

					if(i < 0)
					{
						return true;
					}
				}
			}

			parameters = null;
			return false;
		}

		private static bool IsInitFieldMarkedAllowNull(Type initializerType, Type[] argumentTypes, int argumentIndex)
		{
			if(!TryGetInitClassFields(initializerType, argumentTypes, out var fields))
			{
				return false;
			}

			var field = fields[argumentIndex];
			if(field.IsDefined(typeof(AllowNullAttribute), false) || field.IsDefined(typeof(MaybeNullAttribute), false))
			{
				return true;
			}

			// T? field
			return field.FieldType.IsValueType
				? Nullable.GetUnderlyingType(field.FieldType) is not null
				: IsAnnotatedAsNullable(CustomAttributeData.GetCustomAttributes(field), field);
		}

		/// <summary>
		/// Gets the fields of the <c>Init</c> class nested inside the initializer, ordered so that
		/// the field at each index corresponds to the Init argument at that same index.
		/// <para>
		/// Returns <see langword="false"/> if the initializer has no nested <c>Init</c> class, or if it does not have
		/// exactly one field per Init argument.
		/// </para>
		/// </summary>
		private static bool TryGetInitClassFields(Type initializerType, Type[] argumentTypes, out FieldInfo[] fields)
		{
			var metadataClass = initializerType.GetNestedType(InitArgumentMetadataClassName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
			if(metadataClass is null)
			{
				fields = null;
				return false;
			}

			fields = metadataClass.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
			if(fields.Length != argumentTypes.Length)
			{
				return false;
			}

			// The fields of the Init class are expected to be listed in the same order as the Init arguments.
			Array.Sort(fields, (x, y) => x.MetadataToken.CompareTo(y.MetadataToken));
			for(int i = 0; i < fields.Length; i++)
			{
				var fieldType = Nullable.GetUnderlyingType(fields[i].FieldType) ?? fields[i].FieldType;
				if(fieldType == argumentTypes[i])
				{
					continue;
				}

				int newIndex = Array.IndexOf(argumentTypes, fieldType);
				if(newIndex != -1)
				{
					(fields[i], fields[newIndex]) = (fields[newIndex], fields[i]);
				}
			}

			return true;
		}

		/// <summary>
		/// Tries to get the initial value for the Init argument at the given index of the given type of initializer.
		/// <para>
		/// If the <c>Init</c> class nested inside the initializer has a field for the argument that has been
		/// assigned a non-default value (e.g. <c>public int hp = 101;</c>), then that value is used.
		/// </para>
		/// <para>
		/// Otherwise, if the parameter of the client's <c>Init</c> method has a non-default value
		/// (e.g. <c>int hp = 100</c>), then that value is used.
		/// </para>
		/// <para>
		/// Default values of <see langword="null"/> or <see langword="default"/> are ignored.
		/// </para>
		/// </summary>
		internal static bool TryGetInitialValue<TArgument>([DisallowNull] Type initializerType, int argumentIndex, out TArgument initialValue)
		{
			initialValue = default;

			if(argumentIndex < 0
			|| !TryGetClientAndInitArgumentTypes(initializerType, out var clientType, out var argumentTypes)
			|| argumentIndex >= argumentTypes.Length)
			{
				return false;
			}

			if(TryGetInitClassFields(initializerType, argumentTypes, out var fields))
			{
				var field = fields[argumentIndex];
				if(!field.IsStatic && field.FieldType == typeof(TArgument))
				{
					try
					{
						// Create an instance to find out the value assigned to the field using a field initializer.
						var instance = Activator.CreateInstance(field.DeclaringType, true);
						if(IsNonDefault(field.GetValue(instance), out initialValue))
						{
							return true;
						}
					}
					// Init class might not have a parameterless constructor, or the constructor might throw.
					catch(Exception) { }
				}
			}

			return TryGetInitParameters(clientType, argumentTypes, out var parameters)
				&& parameters[argumentIndex] is { HasDefaultValue: true } parameter
				&& IsNonDefault(parameter.DefaultValue, out initialValue);

			static bool IsNonDefault(object value, out TArgument result)
			{
				if(value is null)
				{
					result = default;
					return false;
				}

				// Parameter default values of enum types can be returned as the underlying type.
				if(value is not TArgument && typeof(TArgument).IsEnum)
				{
					value = Enum.ToObject(typeof(TArgument), value);
				}

				if(value is TArgument typedValue && !EqualityComparer<TArgument>.Default.Equals(typedValue, default))
				{
					result = typedValue;
					return true;
				}

				result = default;
				return false;
			}
		}

		private static bool IsNullAllowed(ParameterInfo parameter)
		{
			if(parameter.ParameterType.IsValueType)
			{
				// T? where T is a value type
				return Nullable.GetUnderlyingType(parameter.ParameterType) is not null;
			}

			// T argument = null
			if(parameter.HasDefaultValue && parameter.DefaultValue is null)
			{
				return true;
			}

			// [AllowNull] T argument
			if(parameter.IsDefined(typeof(AllowNullAttribute), false))
			{
				return true;
			}

			// T? argument
			return IsAnnotatedAsNullable(parameter);
		}

		private static bool IsAnnotatedAsNullable(ParameterInfo parameter)
			=> IsAnnotatedAsNullable(CustomAttributeData.GetCustomAttributes(parameter), parameter.Member);

		private static bool IsAnnotatedAsNullable(IList<CustomAttributeData> attributes, MemberInfo member)
		{
			const string nullableAttribute = "System.Runtime.CompilerServices.NullableAttribute";
			const string nullableContextAttribute = "System.Runtime.CompilerServices.NullableContextAttribute";
			const byte nullableAnnotation = 2;

			if(TryGetNullableFlag(attributes, nullableAttribute, out byte flag))
			{
				return flag == nullableAnnotation;
			}

			// If the parameter or field has no [Nullable] attribute of its own, then the default nullability
			// is determined by the [NullableContext] attribute of the member or the closest containing type.
			if(TryGetNullableFlag(CustomAttributeData.GetCustomAttributes(member), nullableContextAttribute, out flag))
			{
				return flag == nullableAnnotation;
			}

			for(var type = member.DeclaringType; type is not null; type = type.DeclaringType)
			{
				if(TryGetNullableFlag(CustomAttributeData.GetCustomAttributes(type), nullableContextAttribute, out flag))
				{
					return flag == nullableAnnotation;
				}
			}

			return false;

			static bool TryGetNullableFlag(IList<CustomAttributeData> attributes, string attributeName, out byte flag)
			{
				for(int i = 0, count = attributes.Count; i < count; i++)
				{
					var data = attributes[i];
					if(data.AttributeType.FullName != attributeName || data.ConstructorArguments.Count == 0)
					{
						continue;
					}

					// [Nullable(byte)] or [Nullable(byte[])]. In the latter case the first value
					// describes the top-level type of the parameter.
					switch(data.ConstructorArguments[0].Value)
					{
						case byte value:
							flag = value;
							return true;
						case IReadOnlyCollection<CustomAttributeTypedArgument> values when values.Count > 0 && values.First().Value is byte firstValue:
							flag = firstValue;
							return true;
					}
				}

				flag = 0;
				return false;
			}
		}

		public static bool TryGetInitArgumentTypes(Type initializerType, out Type[] initArgumentTypes)
		{
			foreach(var interfaceType in initializerType.GetInterfaces())
			{
				if(interfaceType.IsGenericType && argumentCountsByIInitializerTypeDefinition.ContainsKey(interfaceType.GetGenericTypeDefinition()))
				{
					initArgumentTypes = interfaceType.GetGenericArguments().Skip(1).ToArray();
					return true;
				}
			}

			initArgumentTypes = null;
			return false;
		}

		/// <summary>
		/// Gets all concrete types that implement <see cref="IInitializer{TClient}"/> where TClient
		/// is the concrete type of the <see paramref="component"/>.
		/// <remarks>
		/// NOTE: Never cache or modify the list returned by this method!
		/// </remarks>
		/// </summary>
		public static Span<Type> GetInitializerTypes([DisallowNull] Component component)
		{
			var clientType = component.GetType();
			var requiredInterfaceType = typeof(IInitializer<>).MakeGenericType(clientType);
			int count = 0;

			#if UNITY_EDITOR
			foreach(var type in TypeCache.GetTypesDerivedFrom<IInitializer>())
			#else
			foreach(var type in TypeUtility.GetAllTypesThreadSafe(typeof(CustomInitializer<Component, object>).Assembly))
			#endif
			{
				if (!requiredInterfaceType.IsAssignableFrom(type) || type.IsAbstract)
				{
					continue;
				}

				if(typeArray.Length <= count)
				{
					Array.Resize(ref typeArray, count + count);
				}

				typeArray[count] = type;
				count++;
			}

			return typeArray.AsSpan(0, count);
		}

		public static bool HasInitializer([DisallowNull] object client)
		{
			if(client is Component component)
			{
				return HasInitializer(component);
			}

			if(client is IInitializable initializable)
			{
				return initializable.HasInitializer;
			}

			return false;
		}

		public static bool HasInitializer([DisallowNull] ScriptableObject client) => client is IInitializable initializable && initializable.HasInitializer;

		public static bool HasInitializer([DisallowNull] Component initializable)
		{
			if(!initializable)
			{
				return false;
			}

			foreach(var someInitializer in initializable.gameObject.GetComponentsNonAlloc<IInitializer>())
			{
				if(someInitializer.Target == initializable)
				{
					return true;
				}
			}

			return false;
		}

		public static bool HasCustomInitArguments([DisallowNull] Component initializable)
		{
			if(!initializable)
			{
				return false;
			}

			foreach(var someInitializer in initializable.gameObject.GetComponentsNonAlloc<IInitializer>())
			{
				if(someInitializer.Target == initializable)
				{
					return someInitializer.ProvidesCustomInitArguments;
				}
			}

			return false;
		}

		public static bool TryGetInitializer([DisallowNull] Component initializable, out IInitializer initializer)
		{
			if(!initializable)
			{
				initializer = null;
				return false;
			}

			foreach(var someInitializer in initializable.gameObject.GetComponentsNonAlloc<IInitializer>())
			{
				if(someInitializer.Target == initializable)
				{
					initializer = someInitializer;
					return true;
				}
			}

			initializer = null;
			return false;
		}

		public static bool TryGetInitializer(Object initializable, out IInitializer initializer)
		{
			if(!initializable)
			{
				initializer = null;
				return false;
			}

			if(initializable is not Component component)
			{
				initializer = null;
				return false;
			}

			foreach(var someInitializer in component.gameObject.GetComponentsNonAlloc<IInitializer>())
			{
				if(someInitializer.Target == component)
				{
					initializer = someInitializer;
					return true;
				}
			}

			initializer = null;
			return false;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void HandleDisposeValue<TArgument>([AllowNull] Component initializer, Arguments argumentsToDispose, Arguments flag, ref Any<TArgument> argument)
		{
			if(!argumentsToDispose.ContainsFlag(flag))
			{
				return;
			}

			if(argument.reference is IValueByTypeReleaser byTypeReleaser)
			{
				byTypeReleaser.Release(initializer, argument.value);
			}
			else if(argument.reference is IValueReleaser<TArgument> releaser)
			{
				releaser.Release(initializer, argument.value);
			}
			else if(argument.reference)
			{
				#if UNITY_EDITOR
				if(AssetDatabase.Contains(argument.reference))
				{
					#if DEV_MODE
					Debug.LogError("HandleDisposeValue target '{argument.reference}' was an asset ('{AssetDatabase.GetAssetPath(argument.reference)}').");
					#endif
					return;
				}
				#endif

				Object.Destroy(argument.reference);
			}
		}

		[Conditional("DEBUG")]
		public static void OptimizeValueProviderNameForDebugging<TInitializer, TArgument>([DisallowNull] TInitializer initializer, Any<TArgument> argument) where TInitializer : Object, IInitializer
		{
			#if UNITY_EDITOR
			if(!Application.isPlaying || AssetDatabase.IsMainAsset(argument.reference) || AssetDatabase.IsSubAsset(argument.reference))
			{
				return;
			}
			#endif

			if(argument.reference && argument.reference.name.Length == 0)
			{
				argument.reference.name = typeof(TInitializer).Name + "." + typeof(TArgument).Name;
			}
		}

		public static bool ShouldSelfGuardAgainstNull([DisallowNull] object target)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(target is MonoBehaviour monoBehaviour)
			{
				return ShouldSelfGuardAgainstNull(monoBehaviour);
			}

			if(target is ScriptableObject scriptableObject)
			{
				return ShouldSelfGuardAgainstNull(scriptableObject);
			}

			return true;
			#else
			return false;
			#endif
		}

		/// <summary>
		/// Gets a value indicating whether the target itself should validate that initialization arguments it receives
		/// at runtime are not null?
		/// </summary>
		/// <param name="target"></param>
		/// <returns></returns>
		public static bool ShouldSelfGuardAgainstNull([DisallowNull] MonoBehaviour target)
		{
			#if UNITY_EDITOR
			// If null argument guard has been disabled by the user, then target should not guard itself against null.
			if(!requestNullArgumentGuardFlags(target).IsEnabled(NullArgumentGuard.RuntimeException))
			{
				return false;
			}

			// If null argument guard has been enabled by the user, and target has no initializer attached,
			// then target should guard itself against null.
			if(!TryGetInitializer(target, out var initializer))
			{
				return true;
			}

			// If we can not determine whether initializer can guard against null, then we should play it safe
			// and target should guard itself against null.
			if(initializer is not IInitializerEditorOnly initializerEditorOnly)
			{
				return true;
			}

			// If initializer already guards the target against null, then there's no need for the target to do it.
			return !initializerEditorOnly.CanGuardAgainstNull;
			#else
			// In development builds we can not determine whether the user has disabled null argument guard for the
			// target, since that information is stored in the script's metadata, which is only accessible in the editor.
			// As such targets should never guard themselves against null at runtime. An initializer is needed for this.
			return false;
			#endif
		}

		/// <summary>
		/// Gets a value indicating whether the target should fail its asynchronous initialization with a
		/// <see cref="MissingInitArgumentsException"/>, if it has not received its Init arguments within a few seconds.
		/// <para>
		/// In the Editor this is the same as <see cref="ShouldSelfGuardAgainstNull(MonoBehaviour)"/>.
		/// </para>
		/// <para>
		/// In development builds the Null Argument Guard setting that is stored in the script's metadata can not be read,
		/// so only a setting made using <c>[Init(NullArgumentGuard = ...)]</c> is respected. Guard is considered to be
		/// enabled, unless the client has an initializer, which then takes care of guarding the client by itself.
		/// </para>
		/// </summary>
		public static bool ShouldGuardAgainstMissingArgumentsDuringInit([DisallowNull] MonoBehaviour target)
		{
			#if UNITY_EDITOR
			return ShouldSelfGuardAgainstNull(target);
			#elif DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
			if(InitAttributeUtility.TryGet(target.GetType(), out var initAttribute) && initAttribute.nullArgumentGuard is { } nullArgumentGuard)
			{
				return nullArgumentGuard.IsEnabled(NullArgumentGuard.RuntimeException);
			}

			return !TryGetInitializer(target, out _);
			#else
			return false;
			#endif
		}

		public static bool ShouldSelfGuardAgainstNull([DisallowNull] ScriptableObject target)
		{
			#if UNITY_EDITOR
			// If null argument guard has been disabled by the user, then target should not guard itself against null.
			if(!requestNullArgumentGuardFlags(target).IsEnabled(NullArgumentGuard.RuntimeException))
			{
				return false;
			}

			// If null argument guard has been enabled by the user, and target has no initializer attached,
			// then target should guard itself against null.
			if(!TryGetInitializer(target, out var initializer))
			{
				return true;
			}

			// If we can not determine whether initializer can guard against null, then we should play it safe
			// and target should guard itself against null.
			if(initializer is not IInitializerEditorOnly initializerEditorOnly)
			{
				return true;
			}

			// If initializer already guards the target against null, then there's no need for the target to do it.
			return !initializerEditorOnly.CanGuardAgainstNull;
			#else
			// In development builds we can not determine whether the user has disabled null argument guard for the
			// target, since that information is stored in the script's metadata, which is only accessible in the editor.
			// As such targets should never guard themselves against null at runtime. An initializer is needed for this.
			return false;
			#endif
		}

		#if UNITY_EDITOR
		// Delegate is injected from an Editor-only assembly.
		internal static Func<Object, NullArgumentGuard> requestNullArgumentGuardFlags;
		private static readonly List<string> missingArgumentTypes = new(0);
		private static readonly List<Component> components = new();

		public static void Validate<TInitializer, TArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject, Any<TArgument> argument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, argument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument, Any<TThirdArgument> thirdArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument, Any<TThirdArgument> thirdArgument, Any<TFourthArgument> fourthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument, Any<TThirdArgument> thirdArgument, Any<TFourthArgument> fourthArgument, Any<TFifthArgument> fifthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument, Any<TThirdArgument> thirdArgument, Any<TFourthArgument> fourthArgument, Any<TFifthArgument> fifthArgument, Any<TSixthArgument> sixthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument));

		public static void Validate<TInitializer, TArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject, TArgument argument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, argument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument));

		public static void Validate<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>([DisallowNull] TInitializer initializer, [AllowNull] GameObject gameObject,
			TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument, TTwelfthArgument twelfthArgument) where TInitializer : Object, IInitializerEditorOnly
			=> OnMainThread(()=> Validate_NotThreadSafe(initializer, gameObject, firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument));

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static void UpdateReleaseArgumentOnDestroy<TInitializer, TArgument>(TInitializer initializer, Arguments flag, Any<TArgument> argument) where TInitializer : Object, IInitializerEditorOnly
			=> initializer.SetReleaseArgumentOnDestroy(flag, ShouldReleaseValueOnDestroy(argument));

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static void UpdateIsArgumentAsync<TInitializer, TArgument>(TInitializer initializer, Arguments flag, Any<TArgument> argument) where TInitializer : Object, IInitializerEditorOnly
			=> initializer.SetIsArgumentAsync(flag, IsAsyncValueProviderOrService(argument));

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static bool ShouldReleaseValueOnDestroy<TArgument>(Any<TArgument> argument)
			=> argument.reference is ScriptableObject scriptableObject && scriptableObject
			&& (scriptableObject is IValueProvider or IValueByTypeProvider or IValueByTypeProviderAsync)
			&& (argument.reference is IValueByTypeReleaser or IValueReleaser<TArgument> ||
				(argument.reference is IValueProvider && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(scriptableObject))));

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static bool IsAsyncValueProviderOrService<TArgument>(Any<TArgument> argument)
		{
			if(argument.reference)
			{
				return ValueProviderUtility.IsAsyncValueProvider(argument.reference);
			}

			if(ServiceAttributeUtility.TryGetInfoForDefiningType(typeof(TArgument), out var serviceInfo) &&
				(serviceInfo.LoadAsync
				// Initialize clients of scene based services asynchronously even if LoadAsync is set to false, because Unity's scene loading system is inherently at least a little bit async (single frame delay). 
				|| serviceInfo.referenceType is ReferenceType.SceneName or ReferenceType.SceneBuildIndex))
			{
				return true;
			}

			return false;
		}
		#endif

		/// <summary>
		/// Informs the <paramref name="client"/> that an initializer has failed to initialize it, and that the
		/// <paramref name="exception"/> was the cause of the failure.
		/// <para>
		/// Without this the client could remain stuck in the <see cref="InitState.Uninitialized"/> or the
		/// <see cref="InitState.Initializing"/> state indefinitely - looking like an initialization that is
		/// still in progress, in the Inspector and in the Service Debugger window, when in reality it has
		/// already failed.
		/// </para>
		/// </summary>
		/// <param name="client"> The client that the initializer failed to initialize. Can be <see langword="null"/>. </param>
		/// <param name="exception"> The exception that caused initialization to fail. </param>
		/// <remarks>
		/// The <see cref="IInitializable.InitState"/> of the client is set to <see cref="InitState.Failed"/>
		/// through the <see cref="IInitializable"/> interface. Clients that don't keep track of their own init state
		/// ignore this, but <see cref="Behaviour"/> clients are still disabled either way.
		/// </remarks>
		internal static void OnClientInitFailed([AllowNull] object client, [DisallowNull] Exception exception)
		{
			if(client is IArgs args)
			{
				// An exception thrown after the client has already been initialized - by OnAwake, for example -
				// does not invalidate the initialization that did take place.
				if(args.InitState is InitState.Initialized)
				{
					return;
				}

				args.InitState = InitState.Failed;
			}

			#if DEBUG
			if(client is IInitializableEditorOnly initializableEditorOnly)
			{
				initializableEditorOnly.NullGuardFailedMessage = GetClientInitFailedMessage(client, exception);
			}
			#endif

			// A client whose initialization has failed is left in a broken, half-initialized state; disabling it
			// prevents OnEnable, Update etc. from executing against data that never got set up, and makes the failure
			// immediately visible in the Hierarchy and Inspector.
			if(client is Behaviour behaviour && behaviour
			#if UNITY_EDITOR
			&& !behaviour.gameObject.IsAsset(resultIfSceneObjectInEditMode: false)
			#endif
			)
			{
				behaviour.enabled = false;
			}
		}

		#if DEBUG
		/// <summary>
		/// Builds a message that explains to the user why initialization of the <paramref name="client"/> failed.
		/// <para>
		/// The message is shown inside a help box in the Inspector, so it should explain what went wrong in
		/// human-readable terms, and be short enough to fit into a couple of lines. The full exception,
		/// including its stack trace, gets logged to the Console separately by whoever caught it.
		/// </para>
		/// </summary>
		/// <param name="client"> The client whose initialization failed. Can be <see langword="null"/>. </param>
		/// <param name="exception"> The exception that caused initialization to fail. </param>
		[EditorBrowsable(EditorBrowsableState.Never)]
		public static string GetClientInitFailedMessage([AllowNull] object client, [DisallowNull] Exception exception)
		{
			// Exceptions thrown by Init(args) itself already contain a detailed, user-facing explanation.
			if(exception is InitArgsException)
			{
				return exception.Message;
			}

			return client is null
				? $"An exception was thrown during initialization:\n\n{GetExceptionSummary(exception)}"
				: $"An exception was thrown while initializing {TypeUtility.ToString(client.GetType())}:\n\n{GetExceptionSummary(exception)}";
		}

		/// <summary>
		/// Builds a message that explains to the user why an initializer failed to initialize its client.
		/// </summary>
		/// <param name="initializer"> The initializer that failed to initialize its client. </param>
		/// <param name="client"> The client that the initializer failed to initialize. Can be <see langword="null"/>. </param>
		/// <param name="exception"> The exception that caused initialization to fail. </param>
		/// <seealso cref="GetClientInitFailedMessage"/>
		internal static string GetInitializerInitFailedMessage([DisallowNull] object initializer, [AllowNull] object client, [DisallowNull] Exception exception)
		{
			if(exception is InitArgsException)
			{
				return exception.Message;
			}

			var initializerName = TypeUtility.ToString(initializer.GetType());
			return client is null
				? $"{initializerName} failed to initialize its client:\n\n{GetExceptionSummary(exception)}"
				: $"{initializerName} failed to initialize {TypeUtility.ToString(client.GetType())}:\n\n{GetExceptionSummary(exception)}";
		}

		/// <summary>
		/// Gets a short description of the <paramref name="exception"/>, as well as of the innermost
		/// exception that caused it, in case the exception was wrapped inside other exceptions.
		/// <para>
		/// The result is short enough to fit inside a help box or a tooltip; the stack trace is left out
		/// of it, because whoever caught the exception logs it to the Console in full separately.
		/// </para>
		/// </summary>
		internal static string GetExceptionSummary([DisallowNull] Exception exception)
		{
			var result = TypeUtility.ToString(exception.GetType()) + ": " + exception.Message;

			// Only the innermost exception tends to be of interest; the ones wrapping it usually just repeat
			// that initialization failed, which the rest of the message has already established.
			for(var innerException = exception.InnerException; innerException is not null; innerException = innerException.InnerException)
			{
				if(innerException.InnerException is null)
				{
					result += "\n\nCaused by " + TypeUtility.ToString(innerException.GetType()) + ": " + innerException.Message;
				}
			}

			return result;
		}
		#endif

		internal static MissingInitArgumentsException GetMissingInitArgumentsException<TClient>([DisallowNull] IInitializer<TClient> initializer, Type argumentType = null)
		{
			var initializerType = initializer.GetType();
			var clientType = typeof(TClient);
			var context = initializer.Target ? initializer.Target : initializer as Object;

			if(argumentType is null)
			{
				return new($"{initializerType.Name} failed to initialize {clientType.Name}.", context);
			}

			var serviceAttributes = argumentType.GetCustomAttributes<ServiceAttribute>().ToArray();
			if(serviceAttributes.Length > 0)
			{
				var definingTypes = argumentType.GetCustomAttributes<ServiceAttribute>().SelectMany(att => att.definingTypes).ToArray();
				foreach(var definingType in definingTypes)
				{
					if(!definingType.IsAssignableFrom(argumentType))
					{
						if(typeof(IValueProvider<>).MakeGenericType(definingType).IsAssignableFrom(argumentType))
						{
							return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service(typeof({definingType.Name}))] attribute and implements IValueProvider<{definingType.Name}> but the instance was still null.", context);
						}

						if(definingType.IsInterface)
						{
							return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service(typeof({definingType.Name}))] attribute but does not implement {definingType.Name}.", context);
						}

						return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service(typeof({definingType.Name}))] attribute but does not derive from {definingType.Name}.", context);
					}
				}

				if(definingTypes.Length > 0)
				{
					return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service({string.Join(", ", definingTypes.Select(t => "typeof(" + TypeUtility.ToString(t) + ")" ))})] attribute but its instance was still null.", context);
				}

				return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service] attribute but its instance was still null.", context);
			}

			bool userCanModifyClass = clientType.Namespace is not string clientNamespace || !clientNamespace.StartsWith("Unity");
			string derivesFromImplementsOrIs = !userCanModifyClass
												? (!argumentType.IsAbstract && !TypeUtility.IsBaseType(argumentType) ? "a component of type" : argumentType.IsInterface ? "a component that implements" : "a component that derives from")
												: (!argumentType.IsAbstract && !TypeUtility.IsBaseType(argumentType) ? "the class" : argumentType.IsInterface ? "a class that implements" : "a class that derives from");

			if(!typeof(Component).IsAssignableFrom(argumentType))
			{
				if(!userCanModifyClass)
				{
					return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. Assign a value using the Inspector or select the 'Make Service Of Type...' item in the context menu of {derivesFromImplementsOrIs} {argumentType.Name}.", context);
				}

				return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. Assign a value using the Inspector or add the [Service(typeof({argumentType.Name}))] attribute to {derivesFromImplementsOrIs} {argumentType.Name}.\nIf you have already done one of these things, initialization could also be failing due to circular dependencies (e.g. ({clientType.Name} depends on {argumentType.Name}, and {argumentType.Name} depends on {clientType.Name}).", context);
			}

			if(!userCanModifyClass)
			{
				return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. Assign a reference using the Inspector.", context);
			}

			return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. Assign a reference using the Inspector or add the [Service(typeof({argumentType.Name}))] attribute to {derivesFromImplementsOrIs} {argumentType.Name}.", context);
		}

		internal static MissingInitArgumentsException GetMissingInitArgumentsException([DisallowNull] Type initializerType, [DisallowNull] Type clientType, Type argumentType = null)
		{
			if(argumentType is null)
			{
				return new($"{initializerType.Name} failed to initialize {clientType.Name}.");
			}

			var serviceAttributes = argumentType.GetCustomAttributes<ServiceAttribute>().ToArray();
			if(serviceAttributes.Length > 0)
			{
				var definingTypes = argumentType.GetCustomAttributes<ServiceAttribute>().SelectMany(att => att.definingTypes).ToArray();
				foreach(var definingType in definingTypes)
				{
					if(!definingType.IsAssignableFrom(argumentType))
					{
						if(typeof(IValueProvider<>).MakeGenericType(definingType).IsAssignableFrom(argumentType))
						{
							return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service(typeof({definingType.Name}))] attribute and implements IValueProvider<{definingType.Name}> but the instance was still null.");
						}

						if(definingType.IsInterface)
						{
							return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service(typeof({definingType.Name}))] attribute but does not implement {definingType.Name}.");
						}

						return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service(typeof({definingType.Name}))] attribute but does not derive from {definingType.Name}.");
					}
				}

				if(definingTypes.Length > 0)
				{
					return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service({string.Join(", ", definingTypes.Select(t => "typeof(" + TypeUtility.ToString(t) + ")"))})] attribute but its instance was still null.");
				}

				return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. The {argumentType.Name} class has the [Service] attribute but its instance was still null.");
			}

			bool userCanModifyClass = clientType.Namespace is not string clientNamespace || !clientNamespace.StartsWith("Unity");
			string derivesFromImplementsOrIs = !userCanModifyClass
												? (!argumentType.IsAbstract && !TypeUtility.IsBaseType(argumentType) ? "a component of type" : argumentType.IsInterface ? "a component that implements" : "a component that derives from")
												: (!argumentType.IsAbstract && !TypeUtility.IsBaseType(argumentType) ? "the class" : argumentType.IsInterface ? "a class that implements" : "a class that derives from");

			if(!typeof(Component).IsAssignableFrom(argumentType))
			{
				if(!userCanModifyClass)
				{
					return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. Assign a value using the Inspector or select the 'Make Service Of Type...' item in the context menu of {derivesFromImplementsOrIs} {argumentType.Name}.");
				}

				return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. Assign a value using the Inspector or add the [Service(typeof({argumentType.Name}))] attribute to {derivesFromImplementsOrIs} {argumentType.Name}.\nIf you have already done one of these things, initialization could also be failing due to circular dependencies (e.g. ({clientType.Name} depends on {argumentType.Name}, and {argumentType.Name} depends on {clientType.Name}).");
			}

			if(!userCanModifyClass)
			{
				return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. Assign a reference using the Inspector.");
			}

			return new($"{initializerType.Name} failed to initialize {clientType.Name} because missing argument of type {argumentType.Name}. Assign a reference using the Inspector or add the [Service(typeof({argumentType.Name}))] attribute to {derivesFromImplementsOrIs} {argumentType.Name}.");
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		internal static void OnAfterUninitializedWrappedObjectArgumentRetrieved<TArgument>(Component wrapperInitializer, ref TArgument argument)
		{
			if(argument == Null && wrapperInitializer.TryGetComponent(out IInitializer<TArgument> argumentInitializer) && argumentInitializer as Component != wrapperInitializer)
			{
				argument = argumentInitializer.InitTarget();
			}
		}

		#if UNITY_EDITOR
		internal static bool AreEqual<TArgument>(TArgument x, TArgument y) => x == Null ? y == Null : y != Null && x.Equals(y);

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static void Validate_Argument<TArgument>(Object initializer, [AllowNull] GameObject gameObject, Any<TArgument> argument, int argumentIndex, List<string> addArgumentTypeToListIfValidationFails)
		{
			if(!Validate_Argument(initializer as Component, gameObject, argument) && !IsNullAllowed(initializer.GetType(), argumentIndex))
			{
				addArgumentTypeToListIfValidationFails.Add(TypeUtility.ToString(typeof(TArgument)));
			}
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static void Validate_Argument<TArgument>(Object initializer, [AllowNull] GameObject gameObject, TArgument argument, int argumentIndex, List<string> addArgumentTypeToListIfValidationFails)
		{
			if(!Validate_Argument(gameObject, argument) && !IsNullAllowed(initializer.GetType(), argumentIndex))
			{
				addArgumentTypeToListIfValidationFails.Add(TypeUtility.ToString(typeof(TArgument)));
			}
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static bool Validate_Argument<TArgument>([AllowNull] Component initializer, [AllowNull] GameObject gameObject, Any<TArgument> argument)
			=> !IsNull(initializer, argument) || IsServiceDefiningType<TArgument>() || (gameObject is null ? Service.Exists<TArgument>() : Service.ExistsFor<TArgument>(gameObject));

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static bool Validate_Argument<TArgument>(GameObject gameObject, TArgument argument)
			=> argument != Null && !IsServiceDefiningType<TArgument>() && !(gameObject is null ? Service.Exists<TArgument>() : Service.ExistsFor<TArgument>(gameObject));

		internal static void Validate_NotThreadSafe<TInitializer, TArgument>(TInitializer initializer, [AllowNull] GameObject gameObject, Any<TArgument> argument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			UpdateReleaseArgumentOnDestroy(initializer, Arguments.First, argument);
			UpdateIsArgumentAsync(initializer, Arguments.First, argument);
			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, argument, 0, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument>(TInitializer initializer, GameObject gameObject, Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			UpdateReleaseArgumentOnDestroy(initializer, Arguments.First, firstArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Second, secondArgument);
			
			UpdateIsArgumentAsync(initializer, Arguments.First, firstArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Second, secondArgument);

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument>(TInitializer initializer, GameObject gameObject,
			Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument, Any<TThirdArgument> thirdArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			UpdateReleaseArgumentOnDestroy(initializer, Arguments.First, firstArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Second, secondArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Third, thirdArgument);
			
			UpdateIsArgumentAsync(initializer, Arguments.First, firstArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Second, secondArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Third, thirdArgument);

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(TInitializer initializer, GameObject gameObject,
			Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument, Any<TThirdArgument> thirdArgument, Any<TFourthArgument> fourthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			UpdateReleaseArgumentOnDestroy(initializer, Arguments.First, firstArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Second, secondArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Third, thirdArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Fourth, fourthArgument);
			
			UpdateIsArgumentAsync(initializer, Arguments.First, firstArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Second, secondArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Third, thirdArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Fourth, fourthArgument);

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(TInitializer initializer, GameObject gameObject,
			Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument, Any<TThirdArgument> thirdArgument, Any<TFourthArgument> fourthArgument, Any<TFifthArgument> fifthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			UpdateReleaseArgumentOnDestroy(initializer, Arguments.First, firstArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Second, secondArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Third, thirdArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Fourth, fourthArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Fifth, fifthArgument);
			
			UpdateIsArgumentAsync(initializer, Arguments.First, firstArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Second, secondArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Third, thirdArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Fourth, fourthArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Fifth, fifthArgument);

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(TInitializer initializer, GameObject gameObject,
			Any<TFirstArgument> firstArgument, Any<TSecondArgument> secondArgument, Any<TThirdArgument> thirdArgument, Any<TFourthArgument> fourthArgument, Any<TFifthArgument> fifthArgument, Any<TSixthArgument> sixthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			UpdateReleaseArgumentOnDestroy(initializer, Arguments.First, firstArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Second, secondArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Third, thirdArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Fourth, fourthArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Fifth, fifthArgument);
			UpdateReleaseArgumentOnDestroy(initializer, Arguments.Sixth, sixthArgument);
			
			UpdateIsArgumentAsync(initializer, Arguments.First, firstArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Second, secondArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Third, thirdArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Fourth, fourthArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Fifth, fifthArgument);
			UpdateIsArgumentAsync(initializer, Arguments.Sixth, sixthArgument);

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, sixthArgument, 5, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TArgument>(TInitializer initializer, GameObject gameObject, TArgument argument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, argument, 0, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, sixthArgument, 5, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, sixthArgument, 5, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, seventhArgument, 6, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, sixthArgument, 5, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, seventhArgument, 6, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, eighthArgument, 7, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, sixthArgument, 5, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, seventhArgument, 6, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, eighthArgument, 7, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, ninthArgument, 8, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, sixthArgument, 5, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, seventhArgument, 6, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, eighthArgument, 7, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, ninthArgument, 8, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, tenthArgument, 9, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, sixthArgument, 5, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, seventhArgument, 6, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, eighthArgument, 7, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, ninthArgument, 8, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, tenthArgument, 9, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, eleventhArgument, 10, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		internal static void Validate_NotThreadSafe<TInitializer, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>(TInitializer initializer, GameObject gameObject,
		TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument, TTwelfthArgument twelfthArgument) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			if(!TryValidate_Initializer(initializer, gameObject))
			{
				return;
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Argument(initializer, gameObject, firstArgument, 0, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, secondArgument, 1, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, thirdArgument, 2, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fourthArgument, 3, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, fifthArgument, 4, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, sixthArgument, 5, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, seventhArgument, 6, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, eighthArgument, 7, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, ninthArgument, 8, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, tenthArgument, 9, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, eleventhArgument, 10, missingArgumentTypes);
			Validate_Argument(initializer, gameObject, twelfthArgument, 11, missingArgumentTypes);
			HandleNullGuardFailedMessage(initializer, gameObject, missingArgumentTypes);
			#endif
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		internal static bool TryValidate_Initializer<TInitializer>(TInitializer initializer, GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return false;
			}

			if(gameObject is not null)
			{
				UpdateHideFlags(initializer, gameObject);
			}

			#if !INIT_ARGS_DISABLE_EDITOR_VALIDATION
			Validate_Initializer(initializer, gameObject);

			if(initializer.NullArgumentGuard.IsDisabled(NullArgumentGuard.EditModeWarning))
			{
				initializer.NullGuardFailedMessage = "";
				return false;
			}

			return true;
			#else
			return false;
			#endif
		}

		#if UNITY_2022_2_OR_NEWER
		[HideInCallstack]
		#endif
		private static void HandleNullGuardFailedMessage<TInitializer>(TInitializer initializer, GameObject gameObject, List<string> missingArgumentTypes) where TInitializer : Object, IInitializerEditorOnly
		{
			// If initialization has already failed at runtime with a specific exception - e.g. one thrown
			// by a value provider like CrossSceneReference, or by the client's own Init method - then the
			// detailed message that was recorded for it should be preserved, instead of being overwritten
			// with this more generic message about which argument types currently appear to be missing
			// (which might not even be the reason that initialization failed in the first place).
			bool preserveExistingFailureMessage = initializer.InitState is InitState.Failed && initializer.NullGuardFailedMessage is { Length: > 0 };

			if(missingArgumentTypes.Count == 0)
			{
				if(!preserveExistingFailureMessage)
				{
					initializer.NullGuardFailedMessage = "";
				}

				return;
			}

			string messageEnd = missingArgumentTypes.Count == 1
			? $"an argument: {missingArgumentTypes[0]}.\nIf the argument is optional set the 'Null Argument Guard' option to 'None'.\nIf the argument is a service that only becomes available at runtime set the option to 'Runtime Exception'."
			: $"{missingArgumentTypes.Count} arguments: {string.Join(", ", missingArgumentTypes)}.\nIf any of the arguments are optional set the 'Null Argument Guard' option to 'None'.\nIf the arguments are services that only becomes available at runtime set the option to 'Runtime Exception'.";

			missingArgumentTypes.Clear();

			if(preserveExistingFailureMessage)
			{
				return;
			}

			initializer.NullGuardFailedMessage = "Missing " + messageEnd;

			if(ShouldValidateInitializer(initializer, gameObject))
			{
				Debug.LogWarning($"{initializer.GetType().Name} on GameObject \"{initializer.name}\" is missing " + messageEnd, (Object)gameObject ?? initializer);
			}
		}

		private static bool ShouldValidateInitializer<TInitializer>(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly
			=> !initializer.WasJustReset && (gameObject is null
			? Array.IndexOf(Selection.objects, initializer) == -1
			: Array.IndexOf(Selection.gameObjects, gameObject) == -1 && gameObject.activeInHierarchy);

		private static bool IsBeingInspected<TInitializer>(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly => Array.IndexOf(Selection.objects, gameObject is null ? (Object)initializer : gameObject) >= 0;

		private static void Validate_Initializer<TInitializer>(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly
		{
			if(!initializer)
			{
				return;
			}

			// Avoid warning spam while Initializer is being actively modified in the Inspector
			if(IsBeingInspected(initializer, gameObject))
			{
				return;
			}

			var client = initializer.Target;
			if(!client)
			{
				if(initializer is ScriptableObject scriptableObject && AssetDatabase.IsSubAsset(scriptableObject))
				{
					AssetDatabase.RemoveObjectFromAsset(scriptableObject);
				}

				return;
			}

			if(!gameObject || initializer.WasJustReset || initializer.MultipleInitializersPerTargetAllowed || !gameObject.activeInHierarchy)
			{
				return;
			}

			using var initializers = gameObject.GetComponentsNonAlloc<IInitializer>();
			int count = initializers.Count;
			if(initializers.Count <= 1)
			{
				return;
			}

			for(int i = 0; i < count; i++)
			{
				var someInitializer = initializers[i];
				if(ReferenceEquals(someInitializer, initializer))
				{
					continue;
				}

				var someInitializerClient = someInitializer.Target;
				if(someInitializerClient == client)
				{
					Debug.LogWarning($"Only one Initializer per object is supported but {client.GetType().Name} on '{client.name}' has multiple Initializers targeting it. Clearing Target of surplus Initializer.", initializer as Object);
					initializer.Target = null;
					EditorUtility.SetDirty(client);
					return;
				}
			}
		}

		/// <summary>
		/// Gets a value indicating whether or not the Init argument of type <typeparamref name="TArgument"/>
		/// will have a value in play mode.
		/// <para>
		/// This can only be called from the main thread.
		/// </para>
		/// </summary>
		/// <typeparam name="TArgument"> Type of the argument. </typeparam>
		/// <param name="argument"> Current value of the argument. </param>
		/// <returns> <see langword="true"/> if argument is missing; otherwise, <see langword="false"/>. </returns>
		internal static bool IsNull<TArgument>(TArgument argument) => argument == Null && (ThreadSafe.Application.IsPlaying || !IsServiceDefiningType<TArgument>());
		internal static bool IsNull<TArgument>(ScriptableObject initializer, Any<TArgument> argument) => !argument.GetHasValue(null, Context.MainThread);
		internal static bool IsNull<TArgument>(Component initializer, Any<TArgument> argument) => !argument.GetHasValue(initializer, Context.MainThread);

		/// <summary>
		/// Initializes the <paramref name="target"/> <typeparamref name="TWrapper"/> with the provided <paramref name="wrappedObject">wrapped object</paramref>.
		/// </summary>
		/// <param name="gameObject"> The <see cref="GameObject"/> that contains the initializer component. </param>
		/// <param name="target">
		/// The existing <typeparamref name="TWrapper"/> scene instance to initialize,
		/// The prefab to clone to create the <typeparamref name="TWrapper"/> instance,
		/// or <see langword="null"/> if a new instance should be created from scratch..
		/// </param>
		/// <param name="wrappedObject"> The <see cref="TWrapped">wrapped object</see> to pass to the <see cref="target"/> <typeparamref name="TWrapper">wrapper</typeparamref>'s Init function. </param>
		/// <returns> The existing <see cref="target"/> or new instance of type <see cref="TWrapper"/>. </returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		[return: NotNull]
		internal static TWrapper InitWrapper<TWrapper, TWrapped>([DisallowNull] GameObject gameObject, [AllowNull] TWrapper target, TWrapped wrappedObject)
			where TWrapper : MonoBehaviour, IWrapper<TWrapped>
		{
			if(!target)
			{
				return gameObject.AddComponent<TWrapper, TWrapped>(wrappedObject);
			}

			if(!target.gameObject.scene.IsValid())
			{
				return target.Instantiate(wrappedObject);
			}

			target.Init(wrappedObject);
			return target;
		}

		internal static void OnMainThread(EditorApplication.CallbackFunction action) => EditorApplication.delayCall += action;

		internal static void Reset<TInitializer, TClient, TArgument>(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 1);

			var argument =  initializer.Argument;

			Reset_Argument(ref argument, 0, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref argument);

			initializer.Argument = argument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 2);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 3);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 4);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;
			var fourthArgument =  initializer.FourthArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fourthArgument, 3, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument, ref fourthArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
			initializer.FourthArgument = fourthArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 5);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;
			var fourthArgument =  initializer.FourthArgument;
			var fifthArgument =  initializer.FifthArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fourthArgument, 3, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fifthArgument, 4, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument, ref fourthArgument, ref fifthArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
			initializer.FourthArgument = fourthArgument;
			initializer.FifthArgument = fifthArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 6);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;
			var fourthArgument =  initializer.FourthArgument;
			var fifthArgument =  initializer.FifthArgument;
			var sixthArgument =  initializer.SixthArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fourthArgument, 3, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fifthArgument, 4, shouldAutoInitArguments, initializer);
			Reset_Argument(ref sixthArgument, 5, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument, ref fourthArgument, ref fifthArgument, ref sixthArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
			initializer.FourthArgument = fourthArgument;
			initializer.FifthArgument = fifthArgument;
			initializer.SixthArgument = sixthArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 7);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;
			var fourthArgument =  initializer.FourthArgument;
			var fifthArgument =  initializer.FifthArgument;
			var sixthArgument =  initializer.SixthArgument;
			var seventhArgument =  initializer.SeventhArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fourthArgument, 3, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fifthArgument, 4, shouldAutoInitArguments, initializer);
			Reset_Argument(ref sixthArgument, 5, shouldAutoInitArguments, initializer);
			Reset_Argument(ref seventhArgument, 6, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument, ref fourthArgument, ref fifthArgument, ref sixthArgument, ref seventhArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
			initializer.FourthArgument = fourthArgument;
			initializer.FifthArgument = fifthArgument;
			initializer.SixthArgument = sixthArgument;
			initializer.SeventhArgument = seventhArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 8);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;
			var fourthArgument =  initializer.FourthArgument;
			var fifthArgument =  initializer.FifthArgument;
			var sixthArgument =  initializer.SixthArgument;
			var seventhArgument =  initializer.SeventhArgument;
			var eighthArgument =  initializer.EighthArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fourthArgument, 3, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fifthArgument, 4, shouldAutoInitArguments, initializer);
			Reset_Argument(ref sixthArgument, 5, shouldAutoInitArguments, initializer);
			Reset_Argument(ref seventhArgument, 6, shouldAutoInitArguments, initializer);
			Reset_Argument(ref eighthArgument, 7, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument, ref fourthArgument, ref fifthArgument, ref sixthArgument, ref seventhArgument, ref eighthArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
			initializer.FourthArgument = fourthArgument;
			initializer.FifthArgument = fifthArgument;
			initializer.SixthArgument = sixthArgument;
			initializer.SeventhArgument = seventhArgument;
			initializer.EighthArgument = eighthArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 9);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;
			var fourthArgument =  initializer.FourthArgument;
			var fifthArgument =  initializer.FifthArgument;
			var sixthArgument =  initializer.SixthArgument;
			var seventhArgument =  initializer.SeventhArgument;
			var eighthArgument =  initializer.EighthArgument;
			var ninthArgument =  initializer.NinthArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fourthArgument, 3, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fifthArgument, 4, shouldAutoInitArguments, initializer);
			Reset_Argument(ref sixthArgument, 5, shouldAutoInitArguments, initializer);
			Reset_Argument(ref seventhArgument, 6, shouldAutoInitArguments, initializer);
			Reset_Argument(ref eighthArgument, 7, shouldAutoInitArguments, initializer);
			Reset_Argument(ref ninthArgument, 8, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument, ref fourthArgument, ref fifthArgument, ref sixthArgument, ref seventhArgument, ref eighthArgument, ref ninthArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
			initializer.FourthArgument = fourthArgument;
			initializer.FifthArgument = fifthArgument;
			initializer.SixthArgument = sixthArgument;
			initializer.SeventhArgument = seventhArgument;
			initializer.EighthArgument = eighthArgument;
			initializer.NinthArgument = ninthArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 10);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;
			var fourthArgument =  initializer.FourthArgument;
			var fifthArgument =  initializer.FifthArgument;
			var sixthArgument =  initializer.SixthArgument;
			var seventhArgument =  initializer.SeventhArgument;
			var eighthArgument =  initializer.EighthArgument;
			var ninthArgument =  initializer.NinthArgument;
			var tenthArgument =  initializer.TenthArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fourthArgument, 3, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fifthArgument, 4, shouldAutoInitArguments, initializer);
			Reset_Argument(ref sixthArgument, 5, shouldAutoInitArguments, initializer);
			Reset_Argument(ref seventhArgument, 6, shouldAutoInitArguments, initializer);
			Reset_Argument(ref eighthArgument, 7, shouldAutoInitArguments, initializer);
			Reset_Argument(ref ninthArgument, 8, shouldAutoInitArguments, initializer);
			Reset_Argument(ref tenthArgument, 9, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument, ref fourthArgument, ref fifthArgument, ref sixthArgument, ref seventhArgument, ref eighthArgument, ref ninthArgument, ref tenthArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
			initializer.FourthArgument = fourthArgument;
			initializer.FifthArgument = fifthArgument;
			initializer.SixthArgument = sixthArgument;
			initializer.SeventhArgument = seventhArgument;
			initializer.EighthArgument = eighthArgument;
			initializer.NinthArgument = ninthArgument;
			initializer.TenthArgument = tenthArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 11);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;
			var fourthArgument =  initializer.FourthArgument;
			var fifthArgument =  initializer.FifthArgument;
			var sixthArgument =  initializer.SixthArgument;
			var seventhArgument =  initializer.SeventhArgument;
			var eighthArgument =  initializer.EighthArgument;
			var ninthArgument =  initializer.NinthArgument;
			var tenthArgument =  initializer.TenthArgument;
			var eleventhArgument =  initializer.EleventhArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fourthArgument, 3, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fifthArgument, 4, shouldAutoInitArguments, initializer);
			Reset_Argument(ref sixthArgument, 5, shouldAutoInitArguments, initializer);
			Reset_Argument(ref seventhArgument, 6, shouldAutoInitArguments, initializer);
			Reset_Argument(ref eighthArgument, 7, shouldAutoInitArguments, initializer);
			Reset_Argument(ref ninthArgument, 8, shouldAutoInitArguments, initializer);
			Reset_Argument(ref tenthArgument, 9, shouldAutoInitArguments, initializer);
			Reset_Argument(ref eleventhArgument, 10, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument, ref fourthArgument, ref fifthArgument, ref sixthArgument, ref seventhArgument, ref eighthArgument, ref ninthArgument, ref tenthArgument, ref eleventhArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
			initializer.FourthArgument = fourthArgument;
			initializer.FifthArgument = fifthArgument;
			initializer.SixthArgument = sixthArgument;
			initializer.SeventhArgument = seventhArgument;
			initializer.EighthArgument = eighthArgument;
			initializer.NinthArgument = ninthArgument;
			initializer.TenthArgument = tenthArgument;
			initializer.EleventhArgument = eleventhArgument;
		}

		internal static void Reset<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
			(TInitializer initializer, [AllowNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
		{
			Reset_Initializer<TInitializer, TClient>(initializer, gameObject);
			bool shouldAutoInitArguments = TryPrepareArgumentsForAutoInit<TClient>(initializer, 12);

			var firstArgument =  initializer.FirstArgument;
			var secondArgument =  initializer.SecondArgument;
			var thirdArgument =  initializer.ThirdArgument;
			var fourthArgument =  initializer.FourthArgument;
			var fifthArgument =  initializer.FifthArgument;
			var sixthArgument =  initializer.SixthArgument;
			var seventhArgument =  initializer.SeventhArgument;
			var eighthArgument =  initializer.EighthArgument;
			var ninthArgument =  initializer.NinthArgument;
			var tenthArgument =  initializer.TenthArgument;
			var eleventhArgument =  initializer.EleventhArgument;
			var twelfthArgument  =  initializer.TwelfthArgument;

			Reset_Argument(ref firstArgument, 0, shouldAutoInitArguments, initializer);
			Reset_Argument(ref secondArgument, 1, shouldAutoInitArguments, initializer);
			Reset_Argument(ref thirdArgument, 2, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fourthArgument, 3, shouldAutoInitArguments, initializer);
			Reset_Argument(ref fifthArgument, 4, shouldAutoInitArguments, initializer);
			Reset_Argument(ref sixthArgument, 5, shouldAutoInitArguments, initializer);
			Reset_Argument(ref seventhArgument, 6, shouldAutoInitArguments, initializer);
			Reset_Argument(ref eighthArgument, 7, shouldAutoInitArguments, initializer);
			Reset_Argument(ref ninthArgument, 8, shouldAutoInitArguments, initializer);
			Reset_Argument(ref tenthArgument, 9, shouldAutoInitArguments, initializer);
			Reset_Argument(ref eleventhArgument, 10, shouldAutoInitArguments, initializer);
			Reset_Argument(ref twelfthArgument, 11, shouldAutoInitArguments, initializer);

			initializer.OnReset(ref firstArgument, ref secondArgument, ref thirdArgument, ref fourthArgument, ref fifthArgument, ref sixthArgument, ref seventhArgument, ref eighthArgument, ref ninthArgument, ref tenthArgument, ref eleventhArgument, ref twelfthArgument);

			initializer.FirstArgument = firstArgument;
			initializer.SecondArgument = secondArgument;
			initializer.ThirdArgument = thirdArgument;
			initializer.FourthArgument = fourthArgument;
			initializer.FifthArgument = fifthArgument;
			initializer.SixthArgument = sixthArgument;
			initializer.SeventhArgument = seventhArgument;
			initializer.EighthArgument = eighthArgument;
			initializer.NinthArgument = ninthArgument;
			initializer.TenthArgument = tenthArgument;
			initializer.EleventhArgument = eleventhArgument;
			initializer.TwelfthArgument = twelfthArgument;
		}

		internal static void HandleMakeWaitForService<TArgument>(Component initializer, ref Any<TArgument> argument, WaitForService waitForService)
		{
			if(!argument.GetHasValue(initializer) ||
				(ServiceAttributeUtility.TryGetInfoForDefiningType(typeof(TArgument), out var serviceInfo)
				&& (serviceInfo.LoadAsync || serviceInfo.referenceType is ReferenceType.SceneName or ReferenceType.SceneBuildIndex)))
			{
				argument = new(waitForService);
			}
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TArgument>(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 1);
			if(AutoInit_Argument(out TArgument argument, 0, true, initializer)) initializer.Argument = argument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 2);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 3);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 4);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
			if(AutoInit_Argument(out TFourthArgument fourthArgument, 3, true, initializer)) initializer.FourthArgument = fourthArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 5);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
			if(AutoInit_Argument(out TFourthArgument fourthArgument, 3, true, initializer)) initializer.FourthArgument = fourthArgument;
			if(AutoInit_Argument(out TFifthArgument fifthArgument, 4, true, initializer)) initializer.FifthArgument = fifthArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 6);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
			if(AutoInit_Argument(out TFourthArgument fourthArgument, 3, true, initializer)) initializer.FourthArgument = fourthArgument;
			if(AutoInit_Argument(out TFifthArgument fifthArgument, 4, true, initializer)) initializer.FifthArgument = fifthArgument;
			if(AutoInit_Argument(out TSixthArgument sixthArgument, 5, true, initializer)) initializer.SixthArgument = sixthArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 6);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
			if(AutoInit_Argument(out TFourthArgument fourthArgument, 3, true, initializer)) initializer.FourthArgument = fourthArgument;
			if(AutoInit_Argument(out TFifthArgument fifthArgument, 4, true, initializer)) initializer.FifthArgument = fifthArgument;
			if(AutoInit_Argument(out TSixthArgument sixthArgument, 5, true, initializer)) initializer.SixthArgument = sixthArgument;
			if(AutoInit_Argument(out TSeventhArgument seventhArgument, 6, true, initializer)) initializer.SeventhArgument = seventhArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 6);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
			if(AutoInit_Argument(out TFourthArgument fourthArgument, 3, true, initializer)) initializer.FourthArgument = fourthArgument;
			if(AutoInit_Argument(out TFifthArgument fifthArgument, 4, true, initializer)) initializer.FifthArgument = fifthArgument;
			if(AutoInit_Argument(out TSixthArgument sixthArgument, 5, true, initializer)) initializer.SixthArgument = sixthArgument;
			if(AutoInit_Argument(out TSeventhArgument seventhArgument, 6, true, initializer)) initializer.SeventhArgument = seventhArgument;
			if(AutoInit_Argument(out TEighthArgument eighthArgument, 7, true, initializer)) initializer.EighthArgument = eighthArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 6);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
			if(AutoInit_Argument(out TFourthArgument fourthArgument, 3, true, initializer)) initializer.FourthArgument = fourthArgument;
			if(AutoInit_Argument(out TFifthArgument fifthArgument, 4, true, initializer)) initializer.FifthArgument = fifthArgument;
			if(AutoInit_Argument(out TSixthArgument sixthArgument, 5, true, initializer)) initializer.SixthArgument = sixthArgument;
			if(AutoInit_Argument(out TSeventhArgument seventhArgument, 6, true, initializer)) initializer.SeventhArgument = seventhArgument;
			if(AutoInit_Argument(out TEighthArgument eighthArgument, 7, true, initializer)) initializer.EighthArgument = eighthArgument;
			if(AutoInit_Argument(out TNinthArgument ninthArgument, 8, true, initializer)) initializer.NinthArgument = ninthArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 6);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
			if(AutoInit_Argument(out TFourthArgument fourthArgument, 3, true, initializer)) initializer.FourthArgument = fourthArgument;
			if(AutoInit_Argument(out TFifthArgument fifthArgument, 4, true, initializer)) initializer.FifthArgument = fifthArgument;
			if(AutoInit_Argument(out TSixthArgument sixthArgument, 5, true, initializer)) initializer.SixthArgument = sixthArgument;
			if(AutoInit_Argument(out TSeventhArgument seventhArgument, 6, true, initializer)) initializer.SeventhArgument = seventhArgument;
			if(AutoInit_Argument(out TEighthArgument eighthArgument, 7, true, initializer)) initializer.EighthArgument = eighthArgument;
			if(AutoInit_Argument(out TNinthArgument ninthArgument, 8, true, initializer)) initializer.NinthArgument = ninthArgument;
			if(AutoInit_Argument(out TTenthArgument tenthArgument, 9, true, initializer)) initializer.TenthArgument = tenthArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 6);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
			if(AutoInit_Argument(out TFourthArgument fourthArgument, 3, true, initializer)) initializer.FourthArgument = fourthArgument;
			if(AutoInit_Argument(out TFifthArgument fifthArgument, 4, true, initializer)) initializer.FifthArgument = fifthArgument;
			if(AutoInit_Argument(out TSixthArgument sixthArgument, 5, true, initializer)) initializer.SixthArgument = sixthArgument;
			if(AutoInit_Argument(out TSeventhArgument seventhArgument, 6, true, initializer)) initializer.SeventhArgument = seventhArgument;
			if(AutoInit_Argument(out TEighthArgument eighthArgument, 7, true, initializer)) initializer.EighthArgument = eighthArgument;
			if(AutoInit_Argument(out TNinthArgument ninthArgument, 8, true, initializer)) initializer.NinthArgument = ninthArgument;
			if(AutoInit_Argument(out TTenthArgument tenthArgument, 9, true, initializer)) initializer.TenthArgument = tenthArgument;
			if(AutoInit_Argument(out TEleventhArgument eleventhArgument, 10, true, initializer)) initializer.EleventhArgument = eleventhArgument;
		}

		internal static void AutoInitInEditMode<TInitializer, TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
			(TInitializer initializer) where TInitializer : Object, IInitializerEditorOnly<TClient, TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>
		{
			TryPrepareArgumentsForAutoInit<TClient>(initializer, 6);
			if(AutoInit_Argument(out TFirstArgument firstArgument, 0, true, initializer)) initializer.FirstArgument = firstArgument;
			if(AutoInit_Argument(out TSecondArgument secondArgument, 1, true, initializer)) initializer.SecondArgument = secondArgument;
			if(AutoInit_Argument(out TThirdArgument thirdArgument, 2, true, initializer)) initializer.ThirdArgument = thirdArgument;
			if(AutoInit_Argument(out TFourthArgument fourthArgument, 3, true, initializer)) initializer.FourthArgument = fourthArgument;
			if(AutoInit_Argument(out TFifthArgument fifthArgument, 4, true, initializer)) initializer.FifthArgument = fifthArgument;
			if(AutoInit_Argument(out TSixthArgument sixthArgument, 5, true, initializer)) initializer.SixthArgument = sixthArgument;
			if(AutoInit_Argument(out TSeventhArgument seventhArgument, 6, true, initializer)) initializer.SeventhArgument = seventhArgument;
			if(AutoInit_Argument(out TEighthArgument eighthArgument, 7, true, initializer)) initializer.EighthArgument = eighthArgument;
			if(AutoInit_Argument(out TNinthArgument ninthArgument, 8, true, initializer)) initializer.NinthArgument = ninthArgument;
			if(AutoInit_Argument(out TTenthArgument tenthArgument, 9, true, initializer)) initializer.TenthArgument = tenthArgument;
			if(AutoInit_Argument(out TEleventhArgument eleventhArgument, 10, true, initializer)) initializer.EleventhArgument = eleventhArgument;
			if(AutoInit_Argument(out TTwelfthArgument twelfthArgument, 11, true, initializer)) initializer.TwelfthArgument = twelfthArgument;
		}

		internal static void Reset_Initializer<TInitializer, TClient>([DisallowNull] TInitializer initializer, [MaybeNull] GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly<TClient>
		{
			initializer.WasJustReset = true;

			Component target;
			if(gameObject is not null)
			{
				if(TryFindTargetForInitializer(gameObject, typeof(TClient), out target, initializer.MultipleInitializersPerTargetAllowed))
				{
					initializer.Target = target;
				}

				UpdateHideFlags(initializer, gameObject);
			}
			else
			{
				target = null;
			}

			if(InitAttributeUtility.TryGet(initializer.GetType(), out var initAttribute) && initAttribute.nullArgumentGuard is { } initializerDefaultNullArgumentGuard)
			{
				initializer.NullArgumentGuard = initializerDefaultNullArgumentGuard;
			}
			else if(InitAttributeUtility.TryGet(target?.GetType() ?? typeof(TClient), out initAttribute) && initAttribute.nullArgumentGuard is { } clientDefaultNullArgumentGuard)
			{
				initializer.NullArgumentGuard = clientDefaultNullArgumentGuard;
			}
		}

		private static bool TryFindTargetForInitializer(GameObject gameObject, Type clientType, out Component result, bool multipleInitializersPerTargetAllowed)
		{
			if(!Find.typesToComponentTypes.TryGetValue(clientType, out var componentTypes))
			{
				#if UNITY_ANIMATOR
				if(typeof(StateMachineBehaviour).IsAssignableFrom(clientType))
				{
					componentTypes = new[] { typeof(Animator) };
				}
				else
				#endif
				#if UI_TOOLKIT
				if(typeof(UnityEngine.UIElements.VisualElement).IsAssignableFrom(clientType))
				{
					componentTypes = new[] { UnityEngine.UIElements.UIDocument };
				}
				else
				#endif
				{
					result = null;
					return false;
				}
			}

			using var initializers = gameObject.GetComponentsNonAlloc<IInitializer>();

			foreach(Type componentType in componentTypes)
			{
				gameObject.GetComponents(componentType, components);

				foreach(var component in components)
				{
					if(!initializers.Any(initializer => initializer.Target == component
					&& (!multipleInitializersPerTargetAllowed || initializer is not IInitializerEditorOnly initializerEditorOnly || !initializerEditorOnly.MultipleInitializersPerTargetAllowed)))
					{
						result = component;
						return true;
					}
				}
			}

			result = null;
			return false;
		}

		private static void UpdateHideFlags<TInitializer>(TInitializer initializer, GameObject gameObject) where TInitializer : Object, IInitializerEditorOnly
		{
			var setHideFlags = initializer.Target is not Component clientComponent || !clientComponent || clientComponent.gameObject != gameObject ? HideFlags.None : HideFlags.HideInInspector;

			if(setHideFlags != initializer.hideFlags)
			{
				Undo.RecordObject(initializer, "Update HideFlags");
				initializer.hideFlags = setHideFlags;
			}
		}

		private static void Reset_Argument<TArgument, TInitializer>(ref TArgument argument, int argumentIndex, bool shouldAutoInitArguments, [DisallowNull] TInitializer initializer) where TInitializer : IInitializer
		{
			// Default values specified in the nested Init class or the client's Init method are used as initial values.
			if(TryGetInitialValue(initializer.GetType(), argumentIndex, out TArgument initialValue))
			{
				argument = initialValue;
				return;
			}

			if(IsServiceDefiningType<TArgument>() || Service.ExistsFor<TArgument>(initializer))
			{
				argument = default;
				return;
			}

			// VisualElements are expected to be provided by a value provider (e.g. UI Element/By Name), so leave them null by default.
			if(typeof(VisualElement).IsAssignableFrom(typeof(TArgument)))
			{
				argument = default;
				return;
			}

			if(shouldAutoInitArguments)
			{
				argument = GetAutoInitArgument<TInitializer, TArgument>(initializer, argumentIndex);

				if(initializer is Component component)
				{
					if(Service.ForEquals(component.gameObject, argument))
					{
						argument = default;
					}
				}
				else if(Service.TryGet(out TArgument service) && ReferenceEquals(service, argument))
				{
					argument = default;
				}

				return;
			}

			if(typeof(TArgument).IsValueType)
			{
				argument = default;
				return;
			}

			if(typeof(Object).IsAssignableFrom(typeof(TArgument)) || typeof(Type).IsAssignableFrom(typeof(TArgument)))
			{
				return;
			}

			if(!typeof(TArgument).IsAbstract)
			{
				argument = CreateInstance<TArgument>();
				return;
			}

			Type onlyConcreteType = null;
			foreach(Type derivedType in TypeCache.GetTypesDerivedFrom<TArgument>())
			{
				if(derivedType.IsAbstract)
				{
					continue;
				}

				if(onlyConcreteType is not null)
				{
					return;
				}

				onlyConcreteType = derivedType;
			}

			if(onlyConcreteType is null || typeof(Object).IsAssignableFrom(onlyConcreteType) || typeof(Type).IsAssignableFrom(onlyConcreteType) || typeof(VisualElement).IsAssignableFrom(onlyConcreteType))
			{
				return;
			}

			argument = CreateInstance<TArgument>(onlyConcreteType);
		}

		private static bool AutoInit_Argument<TArgument, TInitializer>(out TArgument argument, int argumentIndex, bool canAutoInitArguments, [DisallowNull] TInitializer initializer) where TInitializer : IInitializer
		{
			if(!canAutoInitArguments || GetAutoInitArgument<TInitializer, TArgument>(initializer, argumentIndex) is not TArgument value)
			{
				argument = default;
				return false;
			}

			if(initializer is Component component)
			{
				if(Service.ForEquals(component.gameObject, value))
				{
					argument = default;
					return false;
				}
			}
			else if(Service.TryGet(out TArgument service) && ReferenceEquals(service, value))
			{
				argument = default;
				return false;
			}

			argument = value;
			return true;
		}

		private static TArgument CreateInstance<TArgument>() => CreateInstance<TArgument>(typeof(TArgument));

		private static TArgument CreateInstance<TArgument>(Type instanceType)
		{
			if(typeof(Type).IsAssignableFrom(instanceType))
			{
				#if DEV_MODE
				Debug.LogWarning($"Can not create instance of a {instanceType.FullName} using FormatterServices.GetUninitializedObject.");
				#endif
				return default;
			}

			try
			{
				return (TArgument)Activator.CreateInstance(instanceType);
			}
			catch(Exception)
			{
				return (TArgument)FormatterServices.GetUninitializedObject(instanceType);
			}
		}

		public static void OnInitializableReset(MonoBehaviour initializable)
		{
			var initializableType = initializable.GetType();
			var initializersOnGameObject = initializable.GetComponents<IInitializer>();
			foreach(var initializerOnGameObject in initializersOnGameObject)
			{
				if(ReferenceEquals(initializerOnGameObject.Target, initializable))
				{
					return;
				}
			}

			foreach(var initializerOnGameObject in initializersOnGameObject)
			{
				if(!initializerOnGameObject.Target && initializerOnGameObject.TargetIsAssignableOrConvertibleToType(initializableType))
				{
					initializerOnGameObject.Target = initializable;
					return;
				}
			}

			if(InitAttributeUtility.TryGet(initializableType, out var initAttribute))
			{
				if(initAttribute.addDefaultInitializer is false)
				{
					return;
				}

				if(initAttribute.defaultInitializerType is { } defaultInitializerType
					&& typeof(IInitializer).IsAssignableFrom(defaultInitializerType))
				{
					HandleAddInitializer(initializable, defaultInitializerType);
					return;
				}
			}

			var initializerTypes = GetInitializerTypes(initializable);
			// If Initializable has exactly one concrete Initializer class targeting it in particular
			// (i.e. it's not a generic initializer like InactiveInitializer), then attach the initializer
			// to the target GameObjects alongside the Initializable by default...
			if(initializerTypes.Length is 1)
			{
				var initializerType = initializerTypes[0];
				if(!InitAttributeUtility.TryGet(initializerType, out initAttribute) || initAttribute.addDefaultInitializer is not false)
				{
					HandleAddInitializer(initializable, initializerType);
				}

				return;
			}

			foreach(var initializerType in initializerTypes)
			{
				if(InitAttributeUtility.TryGet(initializerType, out initAttribute) && initAttribute.addDefaultInitializer is true)
				{
					HandleAddInitializer(initializable, initializerType);
					return;
				}
			}


			static void HandleAddInitializer(MonoBehaviour initializable, Type initializerType)
			{
				// Only do this if the user is (likely) doing this via the Inspector.
				// If the component was added in code, we should skip doing this, because
				// this could be done as part of an Edit Mode unit test, and there were crashing
				// issues// (in Unity 2021.3.4f1) when this was done.
				if(Array.IndexOf(Selection.gameObjects, initializable.gameObject) is -1)
				{
					return;
				}

				var newInitializer = initializable.gameObject.IsAsset(true)
					? initializable.gameObject.AddComponent(initializerType) as IInitializer
					: Undo.AddComponent(initializable.gameObject, initializerType) as IInitializer;

				newInitializer.Target = initializable;
			}
		}
		#endif
	}
}