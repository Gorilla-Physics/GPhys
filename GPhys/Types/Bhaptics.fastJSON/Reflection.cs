// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Data;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

namespace Bhaptics.fastJSON;

internal sealed class Reflection
{
	internal delegate object GenericSetter(object target, object value);

	internal delegate object GenericGetter(object obj);

	private delegate object CreateObject();

	private static readonly Reflection instance;

	private SafeDictionary<Type, string> _tyname = new SafeDictionary<Type, string>();

	private SafeDictionary<string, Type> _typecache = new SafeDictionary<string, Type>();

	private SafeDictionary<Type, CreateObject> _constrcache = new SafeDictionary<Type, CreateObject>();

	private SafeDictionary<Type, Getters[]> _getterscache = new SafeDictionary<Type, Getters[]>();

	private SafeDictionary<string, Dictionary<string, myPropInfo>> _propertycache = new SafeDictionary<string, Dictionary<string, myPropInfo>>();

	private SafeDictionary<Type, Type[]> _genericTypes = new SafeDictionary<Type, Type[]>();

	private SafeDictionary<Type, Type> _genericTypeDef = new SafeDictionary<Type, Type>();

	internal UnicodeEncoding unicode = new UnicodeEncoding();

	internal UTF8Encoding utf8 = new UTF8Encoding();

	internal SafeDictionary<Type, Serialize> _customSerializer = new SafeDictionary<Type, Serialize>();

	internal SafeDictionary<Type, Deserialize> _customDeserializer = new SafeDictionary<Type, Deserialize>();

	public static Reflection Instance => instance;

	static Reflection()
	{
		instance = new Reflection();
	}

	private Reflection()
	{
	}

	internal object CreateCustom(string v, Type type)
	{
		_customDeserializer.TryGetValue(type, out var value);
		return value(v);
	}

	internal void RegisterCustomType(Type type, Serialize serializer, Deserialize deserializer)
	{
		if (type != null && serializer != null && deserializer != null)
		{
			_customSerializer.Add(type, serializer);
			_customDeserializer.Add(type, deserializer);
			Instance.ResetPropertyCache();
		}
	}

	internal bool IsTypeRegistered(Type t)
	{
		if (_customSerializer.Count == 0)
		{
			return false;
		}
		Serialize value;
		return _customSerializer.TryGetValue(t, out value);
	}

	public Type GetGenericTypeDefinition(Type t)
	{
		Type value = null;
		if (_genericTypeDef.TryGetValue(t, out value))
		{
			return value;
		}
		value = t.GetGenericTypeDefinition();
		_genericTypeDef.Add(t, value);
		return value;
	}

	public Type[] GetGenericArguments(Type t)
	{
		Type[] value = null;
		if (_genericTypes.TryGetValue(t, out value))
		{
			return value;
		}
		value = t.GetGenericArguments();
		_genericTypes.Add(t, value);
		return value;
	}

	public Dictionary<string, myPropInfo> Getproperties(Type type, string typename)
	{
		Dictionary<string, myPropInfo> value = null;
		if (_propertycache.TryGetValue(typename, out value))
		{
			return value;
		}
		value = new Dictionary<string, myPropInfo>();
		BindingFlags bindingAttr = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public;
		PropertyInfo[] properties = type.GetProperties(bindingAttr);
		foreach (PropertyInfo propertyInfo in properties)
		{
			if (propertyInfo.GetIndexParameters().Length == 0)
			{
				myPropInfo value2 = CreateMyProp(propertyInfo.PropertyType, propertyInfo.Name);
				value2.setter = CreateSetMethod(type, propertyInfo);
				if (value2.setter != null)
				{
					value2.CanWrite = true;
				}
				value2.getter = CreateGetMethod(type, propertyInfo);
				value.Add(propertyInfo.Name.ToLower(), value2);
			}
		}
		FieldInfo[] fields = type.GetFields(bindingAttr);
		foreach (FieldInfo fieldInfo in fields)
		{
			myPropInfo value3 = CreateMyProp(fieldInfo.FieldType, fieldInfo.Name);
			if (!fieldInfo.IsLiteral)
			{
				value3.setter = CreateSetField(type, fieldInfo);
				if (value3.setter != null)
				{
					value3.CanWrite = true;
				}
				value3.getter = CreateGetField(type, fieldInfo);
				value.Add(fieldInfo.Name.ToLower(), value3);
			}
		}
		_propertycache.Add(typename, value);
		return value;
	}

	private myPropInfo CreateMyProp(Type t, string name)
	{
		myPropInfo result = default(myPropInfo);
		myPropInfoType type = myPropInfoType.Unknown;
		if (t == typeof(int) || t == typeof(int?))
		{
			type = myPropInfoType.Int;
		}
		else if (t == typeof(long) || t == typeof(long?))
		{
			type = myPropInfoType.Long;
		}
		else if (t == typeof(string))
		{
			type = myPropInfoType.String;
		}
		else if (t == typeof(bool) || t == typeof(bool?))
		{
			type = myPropInfoType.Bool;
		}
		else if (t == typeof(DateTime) || t == typeof(DateTime?))
		{
			type = myPropInfoType.DateTime;
		}
		else if (t.IsEnum)
		{
			type = myPropInfoType.Enum;
		}
		else if (t == typeof(Guid) || t == typeof(Guid?))
		{
			type = myPropInfoType.Guid;
		}
		else if (t == typeof(StringDictionary))
		{
			type = myPropInfoType.StringDictionary;
		}
		else if (t == typeof(NameValueCollection))
		{
			type = myPropInfoType.NameValue;
		}
		else if (t.IsArray)
		{
			result.bt = t.GetElementType();
			type = ((t != typeof(byte[])) ? myPropInfoType.Array : myPropInfoType.ByteArray);
		}
		else if (t.Name.Contains("Dictionary"))
		{
			result.GenericTypes = Instance.GetGenericArguments(t);
			type = ((result.GenericTypes.Length == 0 || result.GenericTypes[0] != typeof(string)) ? myPropInfoType.Dictionary : myPropInfoType.StringKeyDictionary);
		}
		else if (t == typeof(Hashtable))
		{
			type = myPropInfoType.Hashtable;
		}
		else if (t == typeof(DataSet))
		{
			type = myPropInfoType.DataSet;
		}
		else if (t == typeof(DataTable))
		{
			type = myPropInfoType.DataTable;
		}
		else if (IsTypeRegistered(t))
		{
			type = myPropInfoType.Custom;
		}
		if (t.IsValueType && !t.IsPrimitive && !t.IsEnum && t != typeof(decimal))
		{
			result.IsStruct = true;
		}
		result.IsInterface = t.IsInterface;
		result.IsClass = t.IsClass;
		result.IsValueType = t.IsValueType;
		if (t.IsGenericType)
		{
			result.IsGenericType = true;
			result.bt = t.GetGenericArguments()[0];
		}
		result.pt = t;
		result.Name = name;
		result.changeType = GetChangeType(t);
		result.Type = type;
		return result;
	}

	private Type GetChangeType(Type conversionType)
	{
		if (conversionType.IsGenericType && conversionType.GetGenericTypeDefinition().Equals(typeof(Nullable<>)))
		{
			return Instance.GetGenericArguments(conversionType)[0];
		}
		return conversionType;
	}

	internal string GetTypeAssemblyName(Type t)
	{
		string value = "";
		if (_tyname.TryGetValue(t, out value))
		{
			return value;
		}
		string assemblyQualifiedName = t.AssemblyQualifiedName;
		_tyname.Add(t, assemblyQualifiedName);
		return assemblyQualifiedName;
	}

	internal Type GetTypeFromCache(string typename)
	{
		Type value = null;
		if (_typecache.TryGetValue(typename, out value))
		{
			return value;
		}
		Type type = Type.GetType(typename);
		_typecache.Add(typename, type);
		return type;
	}

	internal object FastCreateInstance(Type objtype)
	{
		try
		{
			CreateObject value = null;
			if (_constrcache.TryGetValue(objtype, out value))
			{
				return value();
			}
			if (objtype.IsClass)
			{
				DynamicMethod dynamicMethod = new DynamicMethod("_", objtype, null);
				ILGenerator iLGenerator = dynamicMethod.GetILGenerator();
				iLGenerator.Emit(OpCodes.Newobj, objtype.GetConstructor(Type.EmptyTypes));
				iLGenerator.Emit(OpCodes.Ret);
				value = (CreateObject)dynamicMethod.CreateDelegate(typeof(CreateObject));
				_constrcache.Add(objtype, value);
			}
			else
			{
				DynamicMethod dynamicMethod2 = new DynamicMethod("_", typeof(object), null);
				ILGenerator iLGenerator2 = dynamicMethod2.GetILGenerator();
				iLGenerator2.Emit(local: iLGenerator2.DeclareLocal(objtype), opcode: OpCodes.Ldloca_S);
				iLGenerator2.Emit(OpCodes.Initobj, objtype);
				iLGenerator2.Emit(OpCodes.Ldloc_0);
				iLGenerator2.Emit(OpCodes.Box, objtype);
				iLGenerator2.Emit(OpCodes.Ret);
				value = (CreateObject)dynamicMethod2.CreateDelegate(typeof(CreateObject));
				_constrcache.Add(objtype, value);
			}
			return value();
		}
		catch (Exception innerException)
		{
			throw new Exception($"Failed to fast create instance for type '{objtype.FullName}' from assembly '{objtype.AssemblyQualifiedName}'", innerException);
		}
	}

	internal static GenericSetter CreateSetField(Type type, FieldInfo fieldInfo)
	{
		Type[] array = new Type[2];
		array[0] = (array[1] = typeof(object));
		DynamicMethod dynamicMethod = new DynamicMethod("_", typeof(object), array, type);
		ILGenerator iLGenerator = dynamicMethod.GetILGenerator();
		if (!type.IsClass)
		{
			LocalBuilder local = iLGenerator.DeclareLocal(type);
			iLGenerator.Emit(OpCodes.Ldarg_0);
			iLGenerator.Emit(OpCodes.Unbox_Any, type);
			iLGenerator.Emit(OpCodes.Stloc_0);
			iLGenerator.Emit(OpCodes.Ldloca_S, local);
			iLGenerator.Emit(OpCodes.Ldarg_1);
			if (fieldInfo.FieldType.IsClass)
			{
				iLGenerator.Emit(OpCodes.Castclass, fieldInfo.FieldType);
			}
			else
			{
				iLGenerator.Emit(OpCodes.Unbox_Any, fieldInfo.FieldType);
			}
			iLGenerator.Emit(OpCodes.Stfld, fieldInfo);
			iLGenerator.Emit(OpCodes.Ldloc_0);
			iLGenerator.Emit(OpCodes.Box, type);
			iLGenerator.Emit(OpCodes.Ret);
		}
		else
		{
			iLGenerator.Emit(OpCodes.Ldarg_0);
			iLGenerator.Emit(OpCodes.Ldarg_1);
			if (fieldInfo.FieldType.IsValueType)
			{
				iLGenerator.Emit(OpCodes.Unbox_Any, fieldInfo.FieldType);
			}
			iLGenerator.Emit(OpCodes.Stfld, fieldInfo);
			iLGenerator.Emit(OpCodes.Ldarg_0);
			iLGenerator.Emit(OpCodes.Ret);
		}
		return (GenericSetter)dynamicMethod.CreateDelegate(typeof(GenericSetter));
	}

	internal static GenericSetter CreateSetMethod(Type type, PropertyInfo propertyInfo)
	{
		MethodInfo setMethod = propertyInfo.GetSetMethod();
		if (setMethod == null)
		{
			return null;
		}
		Type[] array = new Type[2];
		array[0] = (array[1] = typeof(object));
		DynamicMethod dynamicMethod = new DynamicMethod("_", typeof(object), array);
		ILGenerator iLGenerator = dynamicMethod.GetILGenerator();
		if (!type.IsClass)
		{
			LocalBuilder local = iLGenerator.DeclareLocal(type);
			iLGenerator.Emit(OpCodes.Ldarg_0);
			iLGenerator.Emit(OpCodes.Unbox_Any, type);
			iLGenerator.Emit(OpCodes.Stloc_0);
			iLGenerator.Emit(OpCodes.Ldloca_S, local);
			iLGenerator.Emit(OpCodes.Ldarg_1);
			if (propertyInfo.PropertyType.IsClass)
			{
				iLGenerator.Emit(OpCodes.Castclass, propertyInfo.PropertyType);
			}
			else
			{
				iLGenerator.Emit(OpCodes.Unbox_Any, propertyInfo.PropertyType);
			}
			iLGenerator.EmitCall(OpCodes.Call, setMethod, null);
			iLGenerator.Emit(OpCodes.Ldloc_0);
			iLGenerator.Emit(OpCodes.Box, type);
		}
		else if (!setMethod.IsStatic)
		{
			iLGenerator.Emit(OpCodes.Ldarg_0);
			iLGenerator.Emit(OpCodes.Castclass, propertyInfo.DeclaringType);
			iLGenerator.Emit(OpCodes.Ldarg_1);
			if (propertyInfo.PropertyType.IsClass)
			{
				iLGenerator.Emit(OpCodes.Castclass, propertyInfo.PropertyType);
			}
			else
			{
				iLGenerator.Emit(OpCodes.Unbox_Any, propertyInfo.PropertyType);
			}
			iLGenerator.EmitCall(OpCodes.Callvirt, setMethod, null);
			iLGenerator.Emit(OpCodes.Ldarg_0);
		}
		else
		{
			iLGenerator.Emit(OpCodes.Ldarg_0);
			iLGenerator.Emit(OpCodes.Ldarg_1);
			if (propertyInfo.PropertyType.IsClass)
			{
				iLGenerator.Emit(OpCodes.Castclass, propertyInfo.PropertyType);
			}
			else
			{
				iLGenerator.Emit(OpCodes.Unbox_Any, propertyInfo.PropertyType);
			}
			iLGenerator.Emit(OpCodes.Call, setMethod);
		}
		iLGenerator.Emit(OpCodes.Ret);
		return (GenericSetter)dynamicMethod.CreateDelegate(typeof(GenericSetter));
	}

	internal static GenericGetter CreateGetField(Type type, FieldInfo fieldInfo)
	{
		DynamicMethod dynamicMethod = new DynamicMethod("_", typeof(object), new Type[1] { typeof(object) }, type);
		ILGenerator iLGenerator = dynamicMethod.GetILGenerator();
		if (!type.IsClass)
		{
			LocalBuilder local = iLGenerator.DeclareLocal(type);
			iLGenerator.Emit(OpCodes.Ldarg_0);
			iLGenerator.Emit(OpCodes.Unbox_Any, type);
			iLGenerator.Emit(OpCodes.Stloc_0);
			iLGenerator.Emit(OpCodes.Ldloca_S, local);
			iLGenerator.Emit(OpCodes.Ldfld, fieldInfo);
			if (fieldInfo.FieldType.IsValueType)
			{
				iLGenerator.Emit(OpCodes.Box, fieldInfo.FieldType);
			}
		}
		else
		{
			iLGenerator.Emit(OpCodes.Ldarg_0);
			iLGenerator.Emit(OpCodes.Ldfld, fieldInfo);
			if (fieldInfo.FieldType.IsValueType)
			{
				iLGenerator.Emit(OpCodes.Box, fieldInfo.FieldType);
			}
		}
		iLGenerator.Emit(OpCodes.Ret);
		return (GenericGetter)dynamicMethod.CreateDelegate(typeof(GenericGetter));
	}

	internal static GenericGetter CreateGetMethod(Type type, PropertyInfo propertyInfo)
	{
		MethodInfo getMethod = propertyInfo.GetGetMethod();
		if (getMethod == null)
		{
			return null;
		}
		DynamicMethod dynamicMethod = new DynamicMethod("_", typeof(object), new Type[1] { typeof(object) }, type);
		ILGenerator iLGenerator = dynamicMethod.GetILGenerator();
		if (!type.IsClass)
		{
			LocalBuilder local = iLGenerator.DeclareLocal(type);
			iLGenerator.Emit(OpCodes.Ldarg_0);
			iLGenerator.Emit(OpCodes.Unbox_Any, type);
			iLGenerator.Emit(OpCodes.Stloc_0);
			iLGenerator.Emit(OpCodes.Ldloca_S, local);
			iLGenerator.EmitCall(OpCodes.Call, getMethod, null);
			if (propertyInfo.PropertyType.IsValueType)
			{
				iLGenerator.Emit(OpCodes.Box, propertyInfo.PropertyType);
			}
		}
		else
		{
			if (!getMethod.IsStatic)
			{
				iLGenerator.Emit(OpCodes.Ldarg_0);
				iLGenerator.Emit(OpCodes.Castclass, propertyInfo.DeclaringType);
				iLGenerator.EmitCall(OpCodes.Callvirt, getMethod, null);
			}
			else
			{
				iLGenerator.Emit(OpCodes.Call, getMethod);
			}
			if (propertyInfo.PropertyType.IsValueType)
			{
				iLGenerator.Emit(OpCodes.Box, propertyInfo.PropertyType);
			}
		}
		iLGenerator.Emit(OpCodes.Ret);
		return (GenericGetter)dynamicMethod.CreateDelegate(typeof(GenericGetter));
	}

	internal Getters[] GetGetters(Type type, bool ShowReadOnlyProperties, List<Type> IgnoreAttributes)
	{
		Getters[] value = null;
		if (_getterscache.TryGetValue(type, out value))
		{
			return value;
		}
		BindingFlags bindingAttr = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public;
		PropertyInfo[] properties = type.GetProperties(bindingAttr);
		List<Getters> list = new List<Getters>();
		PropertyInfo[] array = properties;
		foreach (PropertyInfo propertyInfo in array)
		{
			if (propertyInfo.GetIndexParameters().Length != 0 || (!propertyInfo.CanWrite && !ShowReadOnlyProperties))
			{
				continue;
			}
			if (IgnoreAttributes != null)
			{
				bool flag = false;
				foreach (Type IgnoreAttribute in IgnoreAttributes)
				{
					if (propertyInfo.IsDefined(IgnoreAttribute, inherit: false))
					{
						flag = true;
						break;
					}
				}
				if (flag)
				{
					continue;
				}
			}
			string memberName = null;
			GenericGetter genericGetter = CreateGetMethod(type, propertyInfo);
			if (genericGetter != null)
			{
				list.Add(new Getters
				{
					Getter = genericGetter,
					Name = propertyInfo.Name,
					lcName = propertyInfo.Name.ToLower(),
					memberName = memberName
				});
			}
		}
		FieldInfo[] fields = type.GetFields(bindingAttr);
		foreach (FieldInfo fieldInfo in fields)
		{
			if (IgnoreAttributes != null)
			{
				bool flag2 = false;
				foreach (Type IgnoreAttribute2 in IgnoreAttributes)
				{
					if (fieldInfo.IsDefined(IgnoreAttribute2, inherit: false))
					{
						flag2 = true;
						break;
					}
				}
				if (flag2)
				{
					continue;
				}
			}
			string memberName2 = null;
			if (!fieldInfo.IsLiteral)
			{
				GenericGetter genericGetter2 = CreateGetField(type, fieldInfo);
				if (genericGetter2 != null)
				{
					list.Add(new Getters
					{
						Getter = genericGetter2,
						Name = fieldInfo.Name,
						lcName = fieldInfo.Name.ToLower(),
						memberName = memberName2
					});
				}
			}
		}
		value = list.ToArray();
		_getterscache.Add(type, value);
		return value;
	}

	internal void ResetPropertyCache()
	{
		_propertycache = new SafeDictionary<string, Dictionary<string, myPropInfo>>();
	}

	internal void ClearReflectionCache()
	{
		_tyname = new SafeDictionary<Type, string>();
		_typecache = new SafeDictionary<string, Type>();
		_constrcache = new SafeDictionary<Type, CreateObject>();
		_getterscache = new SafeDictionary<Type, Getters[]>();
		_propertycache = new SafeDictionary<string, Dictionary<string, myPropInfo>>();
		_genericTypes = new SafeDictionary<Type, Type[]>();
		_genericTypeDef = new SafeDictionary<Type, Type>();
	}
}
