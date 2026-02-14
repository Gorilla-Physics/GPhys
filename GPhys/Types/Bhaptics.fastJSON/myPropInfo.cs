using System;

namespace Bhaptics.fastJSON;

internal struct myPropInfo
{
	public Type pt;

	public Type bt;

	public Type changeType;

	public Reflection.GenericSetter setter;

	public Reflection.GenericGetter getter;

	public Type[] GenericTypes;

	public string Name;

	public myPropInfoType Type;

	public bool CanWrite;

	public bool IsClass;

	public bool IsValueType;

	public bool IsGenericType;

	public bool IsStruct;

	public bool IsInterface;
}
