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
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;

namespace Bhaptics.fastJSON;

internal class deserializer
{
	private JSONParameters _params;

	private bool _usingglobals;

	private Dictionary<object, int> _circobj = new Dictionary<object, int>();

	private Dictionary<int, object> _cirrev = new Dictionary<int, object>();

	public deserializer(JSONParameters param)
	{
		_params = param;
	}

	public T ToObject<T>(string json)
	{
		Type typeFromHandle = typeof(T);
		object obj = ToObject(json, typeFromHandle);
		if (typeFromHandle.IsArray)
		{
			if ((obj as ICollection).Count == 0)
			{
				return (T)(object)Array.CreateInstance(typeFromHandle.GetElementType(), 0);
			}
			return (T)obj;
		}
		return (T)obj;
	}

	public object ToObject(string json)
	{
		return ToObject(json, null);
	}

	public object ToObject(string json, Type type)
	{
		_params.FixValues();
		Type type2 = null;
		if (type != null && type.IsGenericType)
		{
			type2 = Reflection.Instance.GetGenericTypeDefinition(type);
		}
		if (type2 == typeof(Dictionary<, >) || type2 == typeof(List<>))
		{
			_params.UsingGlobalTypes = false;
		}
		_usingglobals = _params.UsingGlobalTypes;
		object obj = new JsonParser(json).Decode();
		if (obj == null)
		{
			return null;
		}
		if (type != null && type == typeof(DataSet))
		{
			return CreateDataset(obj as Dictionary<string, object>, null);
		}
		if (type != null && type == typeof(DataTable))
		{
			return CreateDataTable(obj as Dictionary<string, object>, null);
		}
		if (obj is IDictionary)
		{
			if (type != null && type2 == typeof(Dictionary<, >))
			{
				return RootDictionary(obj, type);
			}
			return ParseDictionary(obj as Dictionary<string, object>, null, type, null);
		}
		if (obj is List<object>)
		{
			if (type != null && type2 == typeof(Dictionary<, >))
			{
				return RootDictionary(obj, type);
			}
			if (type != null && type2 == typeof(List<>))
			{
				return RootList(obj, type);
			}
			if (type != null && type.IsArray)
			{
				return RootArray(obj, type);
			}
			if (type == typeof(Hashtable))
			{
				return RootHashTable((List<object>)obj);
			}
			return (obj as List<object>).ToArray();
		}
		if (type != null && obj.GetType() != type)
		{
			return ChangeType(obj, type);
		}
		return obj;
	}

	private object RootHashTable(List<object> o)
	{
		Hashtable hashtable = new Hashtable();
		foreach (Dictionary<string, object> item in o)
		{
			object obj2 = item["k"];
			object obj3 = item["v"];
			if (obj2 is Dictionary<string, object>)
			{
				obj2 = ParseDictionary((Dictionary<string, object>)obj2, null, typeof(object), null);
			}
			if (obj3 is Dictionary<string, object>)
			{
				obj3 = ParseDictionary((Dictionary<string, object>)obj3, null, typeof(object), null);
			}
			hashtable.Add(obj2, obj3);
		}
		return hashtable;
	}

	private object ChangeType(object value, Type conversionType)
	{
		if (conversionType == typeof(int))
		{
			if (!(value is string text))
			{
				return (int)(long)value;
			}
			return CreateInteger(text, 0, text.Length);
		}
		if (conversionType == typeof(long))
		{
			if (!(value is string text2))
			{
				return (long)value;
			}
			return JSON.CreateLong(text2, 0, text2.Length);
		}
		if (conversionType == typeof(string))
		{
			return (string)value;
		}
		if (conversionType.IsEnum)
		{
			return CreateEnum(conversionType, value);
		}
		if (conversionType == typeof(DateTime))
		{
			return CreateDateTime((string)value);
		}
		if (conversionType == typeof(DateTimeOffset))
		{
			return CreateDateTimeOffset((string)value);
		}
		if (Reflection.Instance.IsTypeRegistered(conversionType))
		{
			return Reflection.Instance.CreateCustom((string)value, conversionType);
		}
		if (IsNullable(conversionType))
		{
			if (value == null)
			{
				return value;
			}
			conversionType = UnderlyingTypeOf(conversionType);
		}
		if (conversionType == typeof(Guid))
		{
			return CreateGuid((string)value);
		}
		if (conversionType == typeof(byte[]))
		{
			return Convert.FromBase64String((string)value);
		}
		if (conversionType == typeof(TimeSpan))
		{
			return new TimeSpan((long)value);
		}
		return Convert.ChangeType(value, conversionType, CultureInfo.InvariantCulture);
	}

	private object CreateDateTimeOffset(string value)
	{
		int milli = 0;
		int extraTicks = 0;
		int num = 0;
		int num2 = 0;
		int year = CreateInteger(value, 0, 4);
		int month = CreateInteger(value, 5, 2);
		int day = CreateInteger(value, 8, 2);
		int hour = CreateInteger(value, 11, 2);
		int min = CreateInteger(value, 14, 2);
		int sec = CreateInteger(value, 17, 2);
		int num3 = 20;
		if (value.Length > 21 && value[19] == '.')
		{
			milli = CreateInteger(value, num3, 3);
			num3 = 23;
			if (value.Length > 25 && char.IsDigit(value[num3]))
			{
				extraTicks = CreateInteger(value, num3, 4);
				num3 = 27;
			}
		}
		if (value[num3] == 'Z')
		{
			return CreateDateTimeOffset(year, month, day, hour, min, sec, milli, extraTicks, TimeSpan.Zero);
		}
		if (value[num3] == ' ')
		{
			num3++;
		}
		num = CreateInteger(value, num3 + 1, 2);
		num2 = CreateInteger(value, num3 + 1 + 2 + 1, 2);
		if (value[num3] == '-')
		{
			num = -num;
		}
		return CreateDateTimeOffset(year, month, day, hour, min, sec, milli, extraTicks, new TimeSpan(num, num2, 0));
	}

	private static DateTimeOffset CreateDateTimeOffset(int year, int month, int day, int hour, int min, int sec, int milli, int extraTicks, TimeSpan offset)
	{
		DateTimeOffset dateTimeOffset = new DateTimeOffset(year, month, day, hour, min, sec, milli, offset);
		if (extraTicks > 0)
		{
			return dateTimeOffset + TimeSpan.FromTicks(extraTicks);
		}
		return dateTimeOffset;
	}

	private bool IsNullable(Type t)
	{
		if (!t.IsGenericType)
		{
			return false;
		}
		return t.GetGenericTypeDefinition().Equals(typeof(Nullable<>));
	}

	private Type UnderlyingTypeOf(Type t)
	{
		return t.GetGenericArguments()[0];
	}

	private object RootList(object parse, Type type)
	{
		Type[] genericArguments = Reflection.Instance.GetGenericArguments(type);
		IList list = (IList)Reflection.Instance.FastCreateInstance(type);
		DoParseList(parse, genericArguments[0], list);
		return list;
	}

	private void DoParseList(object parse, Type it, IList o)
	{
		foreach (object item in (IList)parse)
		{
			_usingglobals = false;
			object obj = item;
			obj = ((!(item is Dictionary<string, object>)) ? ChangeType(item, it) : ParseDictionary(item as Dictionary<string, object>, null, it, null));
			o.Add(obj);
		}
	}

	private object RootArray(object parse, Type type)
	{
		Type elementType = type.GetElementType();
		IList list = (IList)Reflection.Instance.FastCreateInstance(typeof(List<>).MakeGenericType(elementType));
		DoParseList(parse, elementType, list);
		Array array = Array.CreateInstance(elementType, list.Count);
		list.CopyTo(array, 0);
		return array;
	}

	private object RootDictionary(object parse, Type type)
	{
		Type[] genericArguments = Reflection.Instance.GetGenericArguments(type);
		Type type2 = null;
		Type type3 = null;
		if (genericArguments != null)
		{
			type2 = genericArguments[0];
			type3 = genericArguments[1];
		}
		Type elementType = type3.GetElementType();
		if (parse is Dictionary<string, object>)
		{
			IDictionary dictionary = (IDictionary)Reflection.Instance.FastCreateInstance(type);
			{
				foreach (KeyValuePair<string, object> item in (Dictionary<string, object>)parse)
				{
					object key = ChangeType(item.Key, type2);
					object value = ((!(item.Value is Dictionary<string, object>)) ? ((type3.IsArray && type3 != typeof(byte[])) ? CreateArray((List<object>)item.Value, type3, elementType, null) : ((!(item.Value is IList)) ? ChangeType(item.Value, type3) : CreateGenericList((List<object>)item.Value, type3, type2, null))) : ParseDictionary(item.Value as Dictionary<string, object>, null, type3, null));
					dictionary.Add(key, value);
				}
				return dictionary;
			}
		}
		if (parse is List<object>)
		{
			return CreateDictionary(parse as List<object>, type, genericArguments, null);
		}
		return null;
	}

	internal object ParseDictionary(Dictionary<string, object> d, Dictionary<string, object> globaltypes, Type type, object input)
	{
		object value = "";
		if (type == typeof(NameValueCollection))
		{
			return CreateNV(d);
		}
		if (type == typeof(StringDictionary))
		{
			return CreateSD(d);
		}
		if (d.TryGetValue("$i", out value))
		{
			object value2 = null;
			_cirrev.TryGetValue((int)(long)value, out value2);
			return value2;
		}
		if (d.TryGetValue("$types", out value))
		{
			_usingglobals = true;
			globaltypes = new Dictionary<string, object>();
			foreach (KeyValuePair<string, object> item in (Dictionary<string, object>)value)
			{
				globaltypes.Add((string)item.Value, item.Key);
			}
		}
		bool flag = d.TryGetValue("$type", out value);
		if (!flag && type == typeof(object))
		{
			return d;
		}
		if (flag)
		{
			if (_usingglobals)
			{
				object value3 = "";
				if (globaltypes != null && globaltypes.TryGetValue((string)value, out value3))
				{
					value = value3;
				}
			}
			type = Reflection.Instance.GetTypeFromCache((string)value);
		}
		if (type == null)
		{
			throw new Exception("Cannot determine type");
		}
		string fullName = type.FullName;
		object obj = input;
		if (obj == null)
		{
			obj = ((!_params.ParametricConstructorOverride) ? Reflection.Instance.FastCreateInstance(type) : FormatterServices.GetUninitializedObject(type));
		}
		int value4 = 0;
		if (!_circobj.TryGetValue(obj, out value4))
		{
			value4 = _circobj.Count + 1;
			_circobj.Add(obj, value4);
			_cirrev.Add(value4, obj);
		}
		Dictionary<string, myPropInfo> dictionary = Reflection.Instance.Getproperties(type, fullName);
		foreach (KeyValuePair<string, object> item2 in d)
		{
			string key = item2.Key;
			object value5 = item2.Value;
			string text = key;
			if (text == "$map")
			{
				ProcessMap(obj, dictionary, (Dictionary<string, object>)d[text]);
			}
			else
			{
				if ((!dictionary.TryGetValue(text.ToLower(), out var value6) && !dictionary.TryGetValue(text, out value6)) || !value6.CanWrite || value5 == null)
				{
					continue;
				}
				object value7 = null;
				switch (value6.Type)
				{
				case myPropInfoType.Int:
					value7 = (int)AutoConv(value5);
					break;
				case myPropInfoType.Long:
					value7 = AutoConv(value5);
					break;
				case myPropInfoType.String:
					value7 = (string)value5;
					break;
				case myPropInfoType.Bool:
					value7 = (bool)value5;
					break;
				case myPropInfoType.DateTime:
					value7 = CreateDateTime((string)value5);
					break;
				case myPropInfoType.Enum:
					value7 = CreateEnum(value6.pt, value5);
					break;
				case myPropInfoType.Guid:
					value7 = CreateGuid((string)value5);
					break;
				case myPropInfoType.Array:
					if (!value6.IsValueType)
					{
						value7 = CreateArray((List<object>)value5, value6.pt, value6.bt, globaltypes);
					}
					break;
				case myPropInfoType.ByteArray:
					value7 = Convert.FromBase64String((string)value5);
					break;
				case myPropInfoType.DataSet:
					value7 = CreateDataset((Dictionary<string, object>)value5, globaltypes);
					break;
				case myPropInfoType.DataTable:
					value7 = CreateDataTable((Dictionary<string, object>)value5, globaltypes);
					break;
				case myPropInfoType.Dictionary:
				case myPropInfoType.Hashtable:
					value7 = CreateDictionary((List<object>)value5, value6.pt, value6.GenericTypes, globaltypes);
					break;
				case myPropInfoType.StringKeyDictionary:
					value7 = CreateStringKeyDictionary((Dictionary<string, object>)value5, value6.pt, value6.GenericTypes, globaltypes);
					break;
				case myPropInfoType.NameValue:
					value7 = CreateNV((Dictionary<string, object>)value5);
					break;
				case myPropInfoType.StringDictionary:
					value7 = CreateSD((Dictionary<string, object>)value5);
					break;
				case myPropInfoType.Custom:
					value7 = Reflection.Instance.CreateCustom((string)value5, value6.pt);
					break;
				default:
					value7 = ((value6.IsGenericType && !value6.IsValueType && value5 is List<object>) ? CreateGenericList((List<object>)value5, value6.pt, value6.bt, globaltypes) : (((value6.IsClass || value6.IsStruct || value6.IsInterface) && value5 is Dictionary<string, object>) ? ParseDictionary((Dictionary<string, object>)value5, globaltypes, value6.pt, value6.getter(obj)) : ((!(value5 is List<object>)) ? ((!value6.IsValueType) ? value5 : ChangeType(value5, value6.changeType)) : CreateArray((List<object>)value5, value6.pt, typeof(object), globaltypes))));
					break;
				}
				obj = value6.setter(obj, value7);
			}
		}
		return obj;
	}

	private long AutoConv(object value)
	{
		if (value is string)
		{
			string text = (string)value;
			return CreateLong(text, 0, text.Length);
		}
		if (value is long)
		{
			return (long)value;
		}
		return Convert.ToInt64(value);
	}

	private StringDictionary CreateSD(Dictionary<string, object> d)
	{
		StringDictionary stringDictionary = new StringDictionary();
		foreach (KeyValuePair<string, object> item in d)
		{
			stringDictionary.Add(item.Key, (string)item.Value);
		}
		return stringDictionary;
	}

	private NameValueCollection CreateNV(Dictionary<string, object> d)
	{
		NameValueCollection nameValueCollection = new NameValueCollection();
		foreach (KeyValuePair<string, object> item in d)
		{
			nameValueCollection.Add(item.Key, (string)item.Value);
		}
		return nameValueCollection;
	}

	private void ProcessMap(object obj, Dictionary<string, myPropInfo> props, Dictionary<string, object> dic)
	{
		foreach (KeyValuePair<string, object> item in dic)
		{
			myPropInfo myPropInfo2 = props[item.Key];
			object obj2 = myPropInfo2.getter(obj);
			if (Type.GetType((string)item.Value) == typeof(Guid))
			{
				myPropInfo2.setter(obj, CreateGuid((string)obj2));
			}
		}
	}

	private long CreateLong(string s, int index, int count)
	{
		long num = 0L;
		bool flag = false;
		int num2 = 0;
		while (num2 < count)
		{
			char c = s[index];
			switch (c)
			{
			case '-':
				flag = true;
				break;
			case '+':
				flag = false;
				break;
			default:
				num *= 10;
				num += c - 48;
				break;
			}
			num2++;
			index++;
		}
		if (flag)
		{
			num = -num;
		}
		return num;
	}

	private int CreateInteger(string s, int index, int count)
	{
		int num = 0;
		bool flag = false;
		int num2 = 0;
		while (num2 < count)
		{
			char c = s[index];
			switch (c)
			{
			case '-':
				flag = true;
				break;
			case '+':
				flag = false;
				break;
			default:
				num *= 10;
				num += c - 48;
				break;
			}
			num2++;
			index++;
		}
		if (flag)
		{
			num = -num;
		}
		return num;
	}

	private object CreateEnum(Type pt, object v)
	{
		return Enum.Parse(pt, v.ToString());
	}

	private Guid CreateGuid(string s)
	{
		if (s.Length > 30)
		{
			return new Guid(s);
		}
		return new Guid(Convert.FromBase64String(s));
	}

	private DateTime CreateDateTime(string value)
	{
		if (value.Length < 19)
		{
			return DateTime.MinValue;
		}
		bool flag = false;
		int millisecond = 0;
		int year = CreateInteger(value, 0, 4);
		int month = CreateInteger(value, 5, 2);
		int day = CreateInteger(value, 8, 2);
		int hour = CreateInteger(value, 11, 2);
		int minute = CreateInteger(value, 14, 2);
		int second = CreateInteger(value, 17, 2);
		if (value.Length > 21 && value[19] == '.')
		{
			millisecond = CreateInteger(value, 20, 3);
		}
		if (value[value.Length - 1] == 'Z')
		{
			flag = true;
		}
		if (!_params.UseUTCDateTime && !flag)
		{
			return new DateTime(year, month, day, hour, minute, second, millisecond);
		}
		return new DateTime(year, month, day, hour, minute, second, millisecond, DateTimeKind.Utc).ToLocalTime();
	}

	private object CreateArray(List<object> data, Type pt, Type bt, Dictionary<string, object> globalTypes)
	{
		if (bt == null)
		{
			bt = typeof(object);
		}
		Array array = Array.CreateInstance(bt, data.Count);
		Type elementType = bt.GetElementType();
		for (int i = 0; i < data.Count; i++)
		{
			object obj = data[i];
			if (obj != null)
			{
				if (obj is IDictionary)
				{
					array.SetValue(ParseDictionary((Dictionary<string, object>)obj, globalTypes, bt, null), i);
				}
				else if (obj is ICollection)
				{
					array.SetValue(CreateArray((List<object>)obj, bt, elementType, globalTypes), i);
				}
				else
				{
					array.SetValue(ChangeType(obj, bt), i);
				}
			}
		}
		return array;
	}

	private object CreateGenericList(List<object> data, Type pt, Type bt, Dictionary<string, object> globalTypes)
	{
		if (pt != typeof(object))
		{
			IList list = (IList)Reflection.Instance.FastCreateInstance(pt);
			Type type = pt.GetGenericArguments()[0];
			{
				foreach (object datum in data)
				{
					if (datum is IDictionary)
					{
						list.Add(ParseDictionary((Dictionary<string, object>)datum, globalTypes, type, null));
					}
					else if (datum is List<object>)
					{
						if (bt.IsGenericType)
						{
							list.Add((List<object>)datum);
						}
						else
						{
							list.Add(((List<object>)datum).ToArray());
						}
					}
					else
					{
						list.Add(ChangeType(datum, type));
					}
				}
				return list;
			}
		}
		return data;
	}

	private object CreateStringKeyDictionary(Dictionary<string, object> reader, Type pt, Type[] types, Dictionary<string, object> globalTypes)
	{
		IDictionary dictionary = (IDictionary)Reflection.Instance.FastCreateInstance(pt);
		Type type = null;
		Type type2 = null;
		if (types != null)
		{
			type2 = types[1];
		}
		Type bt = null;
		Type[] genericArguments = type2.GetGenericArguments();
		if (genericArguments.Length != 0)
		{
			bt = genericArguments[0];
		}
		type = type2.GetElementType();
		foreach (KeyValuePair<string, object> item in reader)
		{
			string key = item.Key;
			object obj = null;
			obj = ((!(item.Value is Dictionary<string, object>)) ? ((types != null && type2.IsArray) ? ((!(item.Value is Array)) ? CreateArray((List<object>)item.Value, type2, type, globalTypes) : item.Value) : ((!(item.Value is IList)) ? ChangeType(item.Value, type2) : CreateGenericList((List<object>)item.Value, type2, bt, globalTypes))) : ParseDictionary((Dictionary<string, object>)item.Value, globalTypes, type2, null));
			dictionary.Add(key, obj);
		}
		return dictionary;
	}

	private object CreateDictionary(List<object> reader, Type pt, Type[] types, Dictionary<string, object> globalTypes)
	{
		IDictionary dictionary = (IDictionary)Reflection.Instance.FastCreateInstance(pt);
		Type type = null;
		Type type2 = null;
		if (types != null)
		{
			type = types[0];
			type2 = types[1];
		}
		foreach (Dictionary<string, object> item in reader)
		{
			object obj2 = item["k"];
			object obj3 = item["v"];
			obj2 = ((!(obj2 is Dictionary<string, object>)) ? ChangeType(obj2, type) : ParseDictionary((Dictionary<string, object>)obj2, globalTypes, type, null));
			obj3 = ((!typeof(IDictionary).IsAssignableFrom(type2)) ? ((!(obj3 is Dictionary<string, object>)) ? ChangeType(obj3, type2) : ParseDictionary((Dictionary<string, object>)obj3, globalTypes, type2, null)) : RootDictionary(obj3, type2));
			dictionary.Add(obj2, obj3);
		}
		return dictionary;
	}

	private DataSet CreateDataset(Dictionary<string, object> reader, Dictionary<string, object> globalTypes)
	{
		DataSet dataSet = new DataSet();
		dataSet.EnforceConstraints = false;
		dataSet.BeginInit();
		object obj = reader["$schema"];
		if (obj is string)
		{
			TextReader reader2 = new StringReader((string)obj);
			dataSet.ReadXmlSchema(reader2);
		}
		else
		{
			DatasetSchema datasetSchema = (DatasetSchema)ParseDictionary((Dictionary<string, object>)obj, globalTypes, typeof(DatasetSchema), null);
			dataSet.DataSetName = datasetSchema.Name;
			for (int i = 0; i < datasetSchema.Info.Count; i += 3)
			{
				if (!dataSet.Tables.Contains(datasetSchema.Info[i]))
				{
					dataSet.Tables.Add(datasetSchema.Info[i]);
				}
				dataSet.Tables[datasetSchema.Info[i]].Columns.Add(datasetSchema.Info[i + 1], Type.GetType(datasetSchema.Info[i + 2]));
			}
		}
		foreach (KeyValuePair<string, object> item in reader)
		{
			if (!(item.Key == "$type") && !(item.Key == "$schema"))
			{
				List<object> list = (List<object>)item.Value;
				if (list != null)
				{
					DataTable dt = dataSet.Tables[item.Key];
					ReadDataTable(list, dt);
				}
			}
		}
		dataSet.EndInit();
		return dataSet;
	}

	private void ReadDataTable(List<object> rows, DataTable dt)
	{
		dt.BeginInit();
		dt.BeginLoadData();
		List<int> list = new List<int>();
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		foreach (DataColumn column in dt.Columns)
		{
			if (column.DataType == typeof(Guid) || column.DataType == typeof(Guid?))
			{
				list.Add(column.Ordinal);
			}
			if (_params.UseUTCDateTime && (column.DataType == typeof(DateTime) || column.DataType == typeof(DateTime?)))
			{
				list2.Add(column.Ordinal);
			}
			if (column.DataType == typeof(byte[]))
			{
				list3.Add(column.Ordinal);
			}
		}
		foreach (List<object> row in rows)
		{
			object[] array = new object[row.Count];
			row.CopyTo(array, 0);
			foreach (int item in list)
			{
				string text = (string)array[item];
				if (text != null && text.Length < 36)
				{
					array[item] = new Guid(Convert.FromBase64String(text));
				}
			}
			foreach (int item2 in list3)
			{
				string text2 = (string)array[item2];
				if (text2 != null)
				{
					array[item2] = Convert.FromBase64String(text2);
				}
			}
			if (_params.UseUTCDateTime)
			{
				foreach (int item3 in list2)
				{
					string text3 = (string)array[item3];
					if (text3 != null)
					{
						array[item3] = CreateDateTime(text3);
					}
				}
			}
			dt.Rows.Add(array);
		}
		dt.EndLoadData();
		dt.EndInit();
	}

	private DataTable CreateDataTable(Dictionary<string, object> reader, Dictionary<string, object> globalTypes)
	{
		DataTable dataTable = new DataTable();
		object obj = reader["$schema"];
		if (obj is string)
		{
			TextReader reader2 = new StringReader((string)obj);
			dataTable.ReadXmlSchema(reader2);
		}
		else
		{
			DatasetSchema datasetSchema = (DatasetSchema)ParseDictionary((Dictionary<string, object>)obj, globalTypes, typeof(DatasetSchema), null);
			dataTable.TableName = datasetSchema.Info[0];
			for (int i = 0; i < datasetSchema.Info.Count; i += 3)
			{
				dataTable.Columns.Add(datasetSchema.Info[i + 1], Type.GetType(datasetSchema.Info[i + 2]));
			}
		}
		foreach (KeyValuePair<string, object> item in reader)
		{
			if (!(item.Key == "$type") && !(item.Key == "$schema"))
			{
				List<object> list = (List<object>)item.Value;
				if (list != null && dataTable.TableName.Equals(item.Key, StringComparison.InvariantCultureIgnoreCase))
				{
					ReadDataTable(list, dataTable);
				}
			}
		}
		return dataTable;
	}
}
