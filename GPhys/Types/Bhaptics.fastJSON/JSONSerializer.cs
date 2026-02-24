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
using System.Text;

namespace Bhaptics.fastJSON;

internal sealed class JSONSerializer
{
	private StringBuilder _output = new StringBuilder();

	private int _before;

	private int _MAX_DEPTH = 20;

	private int _current_depth;

	private Dictionary<string, int> _globalTypes = new Dictionary<string, int>();

	private Dictionary<object, int> _cirobj = new Dictionary<object, int>();

	private JSONParameters _params;

	private bool _useEscapedUnicode;

	private bool _TypesWritten;

	internal JSONSerializer(JSONParameters param)
	{
		_params = param;
		_useEscapedUnicode = _params.UseEscapedUnicode;
		_MAX_DEPTH = _params.SerializerMaxDepth;
	}

	internal string ConvertToJSON(object obj)
	{
		WriteValue(obj);
		if (_params.UsingGlobalTypes && _globalTypes != null && _globalTypes.Count > 0)
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append("\"$types\":{");
			bool flag = false;
			foreach (KeyValuePair<string, int> globalType in _globalTypes)
			{
				if (flag)
				{
					stringBuilder.Append(',');
				}
				flag = true;
				stringBuilder.Append('"');
				stringBuilder.Append(globalType.Key);
				stringBuilder.Append("\":\"");
				stringBuilder.Append(globalType.Value);
				stringBuilder.Append('"');
			}
			stringBuilder.Append("},");
			_output.Insert(_before, stringBuilder.ToString());
		}
		return _output.ToString();
	}

	private void WriteValue(object obj)
	{
		if (obj == null || obj is DBNull)
		{
			_output.Append("null");
		}
		else if (obj is string || obj is char)
		{
			WriteString(obj.ToString());
		}
		else if (obj is Guid)
		{
			WriteGuid((Guid)obj);
		}
		else if (obj is bool)
		{
			_output.Append(((bool)obj) ? "true" : "false");
		}
		else if (obj is int || obj is long || obj is decimal || obj is byte || obj is short || obj is sbyte || obj is ushort || obj is uint || obj is ulong)
		{
			_output.Append(((IConvertible)obj).ToString(NumberFormatInfo.InvariantInfo));
		}
		else if (obj is double || obj is double)
		{
			double d = (double)obj;
			if (double.IsNaN(d))
			{
				_output.Append("\"NaN\"");
			}
			else if (double.IsInfinity(d))
			{
				_output.Append("\"");
				_output.Append(((IConvertible)obj).ToString(NumberFormatInfo.InvariantInfo));
				_output.Append("\"");
			}
			else
			{
				_output.Append(((IConvertible)obj).ToString(NumberFormatInfo.InvariantInfo));
			}
		}
		else if (obj is float || obj is float)
		{
			float f = (float)obj;
			if (float.IsNaN(f))
			{
				_output.Append("\"NaN\"");
			}
			else if (float.IsInfinity(f))
			{
				_output.Append("\"");
				_output.Append(((IConvertible)obj).ToString(NumberFormatInfo.InvariantInfo));
				_output.Append("\"");
			}
			else
			{
				_output.Append(((IConvertible)obj).ToString(NumberFormatInfo.InvariantInfo));
			}
		}
		else if (obj is DateTime)
		{
			WriteDateTime((DateTime)obj);
		}
		else if (obj is DateTimeOffset)
		{
			WriteDateTimeOffset((DateTimeOffset)obj);
		}
		else if (obj is TimeSpan)
		{
			_output.Append(((TimeSpan)obj).Ticks);
		}
		else if (!_params.KVStyleStringDictionary && obj is IDictionary && obj.GetType().IsGenericType && obj.GetType().GetGenericArguments()[0] == typeof(string))
		{
			WriteStringDictionary((IDictionary)obj);
		}
		else if (obj is IDictionary)
		{
			WriteDictionary((IDictionary)obj);
		}
		else if (obj is DataSet)
		{
			WriteDataset((DataSet)obj);
		}
		else if (obj is DataTable)
		{
			WriteDataTable((DataTable)obj);
		}
		else if (obj is byte[])
		{
			WriteBytes((byte[])obj);
		}
		else if (obj is StringDictionary)
		{
			WriteSD((StringDictionary)obj);
		}
		else if (obj is NameValueCollection)
		{
			WriteNV((NameValueCollection)obj);
		}
		else if (obj is IEnumerable)
		{
			WriteArray((IEnumerable)obj);
		}
		else if (obj is Enum)
		{
			WriteEnum((Enum)obj);
		}
		else if (Reflection.Instance.IsTypeRegistered(obj.GetType()))
		{
			WriteCustom(obj);
		}
		else
		{
			WriteObject(obj);
		}
	}

	private void WriteDateTimeOffset(DateTimeOffset d)
	{
		DateTime dt = (_params.UseUTCDateTime ? d.UtcDateTime : d.DateTime);
		write_date_value(dt);
		long num = dt.Ticks % 10000000;
		_output.Append('.');
		_output.Append(num.ToString("0000000", NumberFormatInfo.InvariantInfo));
		if (_params.UseUTCDateTime)
		{
			_output.Append('Z');
		}
		else
		{
			if (d.Offset.Hours > 0)
			{
				_output.Append("+");
			}
			else
			{
				_output.Append("-");
			}
			_output.Append(d.Offset.Hours.ToString("00", NumberFormatInfo.InvariantInfo));
			_output.Append(":");
			_output.Append(d.Offset.Minutes.ToString("00", NumberFormatInfo.InvariantInfo));
		}
		_output.Append('"');
	}

	private void WriteNV(NameValueCollection nameValueCollection)
	{
		_output.Append('{');
		bool flag = false;
		foreach (string item in nameValueCollection)
		{
			if (_params.SerializeNullValues || nameValueCollection[item] != null)
			{
				if (flag)
				{
					_output.Append(',');
				}
				if (_params.SerializeToLowerCaseNames)
				{
					WritePair(item.ToLower(), nameValueCollection[item]);
				}
				else
				{
					WritePair(item, nameValueCollection[item]);
				}
				flag = true;
			}
		}
		_output.Append('}');
	}

	private void WriteSD(StringDictionary stringDictionary)
	{
		_output.Append('{');
		bool flag = false;
		foreach (DictionaryEntry item in stringDictionary)
		{
			if (_params.SerializeNullValues || item.Value != null)
			{
				if (flag)
				{
					_output.Append(',');
				}
				string text = (string)item.Key;
				if (_params.SerializeToLowerCaseNames)
				{
					WritePair(text.ToLower(), item.Value);
				}
				else
				{
					WritePair(text, item.Value);
				}
				flag = true;
			}
		}
		_output.Append('}');
	}

	private void WriteCustom(object obj)
	{
		Reflection.Instance._customSerializer.TryGetValue(obj.GetType(), out var value);
		WriteStringFast(value(obj));
	}

	private void WriteEnum(Enum e)
	{
		if (_params.UseValuesOfEnums)
		{
			WriteValue(Convert.ToInt32(e));
		}
		else
		{
			WriteStringFast(e.ToString());
		}
	}

	private void WriteGuid(Guid g)
	{
		if (!_params.UseFastGuid)
		{
			WriteStringFast(g.ToString());
		}
		else
		{
			WriteBytes(g.ToByteArray());
		}
	}

	private void WriteBytes(byte[] bytes)
	{
		WriteStringFast(Convert.ToBase64String(bytes, 0, bytes.Length, Base64FormattingOptions.None));
	}

	private void WriteDateTime(DateTime dateTime)
	{
		DateTime dt = dateTime;
		if (_params.UseUTCDateTime)
		{
			dt = dateTime.ToUniversalTime();
		}
		write_date_value(dt);
		if (_params.DateTimeMilliseconds)
		{
			_output.Append('.');
			_output.Append(dt.Millisecond.ToString("000", NumberFormatInfo.InvariantInfo));
		}
		if (_params.UseUTCDateTime)
		{
			_output.Append('Z');
		}
		_output.Append('"');
	}

	private void write_date_value(DateTime dt)
	{
		_output.Append('"');
		_output.Append(dt.Year.ToString("0000", NumberFormatInfo.InvariantInfo));
		_output.Append('-');
		_output.Append(dt.Month.ToString("00", NumberFormatInfo.InvariantInfo));
		_output.Append('-');
		_output.Append(dt.Day.ToString("00", NumberFormatInfo.InvariantInfo));
		_output.Append('T');
		_output.Append(dt.Hour.ToString("00", NumberFormatInfo.InvariantInfo));
		_output.Append(':');
		_output.Append(dt.Minute.ToString("00", NumberFormatInfo.InvariantInfo));
		_output.Append(':');
		_output.Append(dt.Second.ToString("00", NumberFormatInfo.InvariantInfo));
	}

	private DatasetSchema GetSchema(DataTable ds)
	{
		if (ds == null)
		{
			return null;
		}
		DatasetSchema datasetSchema = new DatasetSchema();
		datasetSchema.Info = new List<string>();
		datasetSchema.Name = ds.TableName;
		foreach (DataColumn column in ds.Columns)
		{
			datasetSchema.Info.Add(ds.TableName);
			datasetSchema.Info.Add(column.ColumnName);
			datasetSchema.Info.Add(column.DataType.ToString());
		}
		return datasetSchema;
	}

	private DatasetSchema GetSchema(DataSet ds)
	{
		if (ds == null)
		{
			return null;
		}
		DatasetSchema datasetSchema = new DatasetSchema();
		datasetSchema.Info = new List<string>();
		datasetSchema.Name = ds.DataSetName;
		foreach (DataTable table in ds.Tables)
		{
			foreach (DataColumn column in table.Columns)
			{
				datasetSchema.Info.Add(table.TableName);
				datasetSchema.Info.Add(column.ColumnName);
				datasetSchema.Info.Add(column.DataType.ToString());
			}
		}
		return datasetSchema;
	}

	private string GetXmlSchema(DataTable dt)
	{
		using StringWriter writer = new StringWriter();
		dt.WriteXmlSchema(writer);
		return dt.ToString();
	}

	private void WriteDataset(DataSet ds)
	{
		_output.Append('{');
		if (_params.UseExtensions)
		{
			WritePair("$schema", _params.UseOptimizedDatasetSchema ? ((object)GetSchema(ds)) : ((object)ds.GetXmlSchema()));
			_output.Append(',');
		}
		bool flag = false;
		foreach (DataTable table in ds.Tables)
		{
			if (flag)
			{
				_output.Append(',');
			}
			flag = true;
			WriteDataTableData(table);
		}
		_output.Append('}');
	}

	private void WriteDataTableData(DataTable table)
	{
		_output.Append('"');
		_output.Append(table.TableName);
		_output.Append("\":[");
		DataColumnCollection columns = table.Columns;
		bool flag = false;
		foreach (DataRow row in table.Rows)
		{
			if (flag)
			{
				_output.Append(',');
			}
			flag = true;
			_output.Append('[');
			bool flag2 = false;
			foreach (DataColumn item in columns)
			{
				if (flag2)
				{
					_output.Append(',');
				}
				WriteValue(row[item]);
				flag2 = true;
			}
			_output.Append(']');
		}
		_output.Append(']');
	}

	private void WriteDataTable(DataTable dt)
	{
		_output.Append('{');
		if (_params.UseExtensions)
		{
			WritePair("$schema", _params.UseOptimizedDatasetSchema ? ((object)GetSchema(dt)) : ((object)GetXmlSchema(dt)));
			_output.Append(',');
		}
		WriteDataTableData(dt);
		_output.Append('}');
	}

	private void WriteObject(object obj)
	{
		int value = 0;
		if (!_cirobj.TryGetValue(obj, out value))
		{
			_cirobj.Add(obj, _cirobj.Count + 1);
		}
		else if (_current_depth > 0 && !_params.InlineCircularReferences)
		{
			_output.Append("{\"$i\":");
			_output.Append(value.ToString());
			_output.Append("}");
			return;
		}
		if (!_params.UsingGlobalTypes)
		{
			_output.Append('{');
		}
		else if (!_TypesWritten)
		{
			_output.Append('{');
			_before = _output.Length;
		}
		else
		{
			_output.Append('{');
		}
		_TypesWritten = true;
		_current_depth++;
		if (_current_depth > _MAX_DEPTH)
		{
			throw new Exception("Serializer encountered maximum depth of " + _MAX_DEPTH);
		}
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		Type type = obj.GetType();
		bool flag = false;
		if (_params.UseExtensions)
		{
			if (!_params.UsingGlobalTypes)
			{
				WritePairFast("$type", Reflection.Instance.GetTypeAssemblyName(type));
			}
			else
			{
				int value2 = 0;
				string typeAssemblyName = Reflection.Instance.GetTypeAssemblyName(type);
				if (!_globalTypes.TryGetValue(typeAssemblyName, out value2))
				{
					value2 = _globalTypes.Count + 1;
					_globalTypes.Add(typeAssemblyName, value2);
				}
				WritePairFast("$type", value2.ToString());
			}
			flag = true;
		}
		Getters[] getters = Reflection.Instance.GetGetters(type, _params.ShowReadOnlyProperties, _params.IgnoreAttributes);
		int num = getters.Length;
		for (int i = 0; i < num; i++)
		{
			Getters getters2 = getters[i];
			object obj2 = getters2.Getter(obj);
			if (!_params.SerializeNullValues && (obj2 == null || obj2 is DBNull))
			{
				continue;
			}
			if (flag)
			{
				_output.Append(',');
			}
			if (getters2.memberName != null)
			{
				WritePair(getters2.memberName, obj2);
			}
			else if (_params.SerializeToLowerCaseNames)
			{
				WritePair(getters2.lcName, obj2);
			}
			else
			{
				WritePair(getters2.Name, obj2);
			}
			if (obj2 != null && _params.UseExtensions)
			{
				Type type2 = obj2.GetType();
				if (type2 == typeof(object))
				{
					dictionary.Add(getters2.Name, type2.ToString());
				}
			}
			flag = true;
		}
		if (dictionary.Count > 0 && _params.UseExtensions)
		{
			_output.Append(",\"$map\":");
			WriteStringDictionary(dictionary);
		}
		_output.Append('}');
		_current_depth--;
	}

	private void WritePairFast(string name, string value)
	{
		WriteStringFast(name);
		_output.Append(':');
		WriteStringFast(value);
	}

	private void WritePair(string name, object value)
	{
		WriteString(name);
		_output.Append(':');
		WriteValue(value);
	}

	private void WriteArray(IEnumerable array)
	{
		_output.Append('[');
		bool flag = false;
		foreach (object item in array)
		{
			if (flag)
			{
				_output.Append(',');
			}
			WriteValue(item);
			flag = true;
		}
		_output.Append(']');
	}

	private void WriteStringDictionary(IDictionary dic)
	{
		_output.Append('{');
		bool flag = false;
		foreach (DictionaryEntry item in dic)
		{
			if (_params.SerializeNullValues || item.Value != null)
			{
				if (flag)
				{
					_output.Append(',');
				}
				string text = (string)item.Key;
				if (_params.SerializeToLowerCaseNames)
				{
					WritePair(text.ToLower(), item.Value);
				}
				else
				{
					WritePair(text, item.Value);
				}
				flag = true;
			}
		}
		_output.Append('}');
	}

	private void WriteStringDictionary(IEnumerable<KeyValuePair<string, object>> dic)
	{
		_output.Append('{');
		bool flag = false;
		foreach (KeyValuePair<string, object> item in dic)
		{
			if (_params.SerializeNullValues || item.Value != null)
			{
				if (flag)
				{
					_output.Append(',');
				}
				string key = item.Key;
				if (_params.SerializeToLowerCaseNames)
				{
					WritePair(key.ToLower(), item.Value);
				}
				else
				{
					WritePair(key, item.Value);
				}
				flag = true;
			}
		}
		_output.Append('}');
	}

	private void WriteDictionary(IDictionary dic)
	{
		_output.Append('[');
		bool flag = false;
		foreach (DictionaryEntry item in dic)
		{
			if (flag)
			{
				_output.Append(',');
			}
			_output.Append('{');
			WritePair("k", item.Key);
			_output.Append(",");
			WritePair("v", item.Value);
			_output.Append('}');
			flag = true;
		}
		_output.Append(']');
	}

	private void WriteStringFast(string s)
	{
		_output.Append('"');
		_output.Append(s);
		_output.Append('"');
	}

	private void WriteString(string s)
	{
		_output.Append('"');
		int num = -1;
		int length = s.Length;
		for (int i = 0; i < length; i++)
		{
			char c = s[i];
			if (_useEscapedUnicode)
			{
				if (c >= ' ' && c < '\u0080' && c != '"' && c != '\\')
				{
					if (num == -1)
					{
						num = i;
					}
					continue;
				}
			}
			else if (c != '\t' && c != '\n' && c != '\r' && c != '"' && c != '\\' && c != 0)
			{
				if (num == -1)
				{
					num = i;
				}
				continue;
			}
			if (num != -1)
			{
				_output.Append(s, num, i - num);
				num = -1;
			}
			switch (c)
			{
			case '\t':
				_output.Append("\\t");
				continue;
			case '\r':
				_output.Append("\\r");
				continue;
			case '\n':
				_output.Append("\\n");
				continue;
			case '"':
			case '\\':
				_output.Append('\\');
				_output.Append(c);
				continue;
			case '\0':
				_output.Append("\\u0000");
				continue;
			}
			if (_useEscapedUnicode)
			{
				_output.Append("\\u");
				StringBuilder output = _output;
				int num2 = c;
				output.Append(num2.ToString("X4", NumberFormatInfo.InvariantInfo));
			}
			else
			{
				_output.Append(c);
			}
		}
		if (num != -1)
		{
			_output.Append(s, num, s.Length - num);
		}
		_output.Append('"');
	}
}
