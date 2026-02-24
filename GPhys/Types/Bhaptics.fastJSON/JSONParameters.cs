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
using System.Collections.Generic;
using System.Xml.Serialization;

namespace Bhaptics.fastJSON;

public sealed class JSONParameters
{
	public bool UseOptimizedDatasetSchema = true;

	public bool UseFastGuid = true;

	public bool SerializeNullValues = true;

	public bool UseUTCDateTime = true;

	public bool ShowReadOnlyProperties;

	public bool UsingGlobalTypes = true;

	[Obsolete("Not needed anymore and will always match")]
	public bool IgnoreCaseOnDeserialize;

	public bool EnableAnonymousTypes;

	public bool UseExtensions = true;

	public bool UseEscapedUnicode = true;

	public bool KVStyleStringDictionary;

	public bool UseValuesOfEnums;

	public List<Type> IgnoreAttributes = new List<Type>
	{
		typeof(XmlIgnoreAttribute),
		typeof(NonSerializedAttribute)
	};

	public bool ParametricConstructorOverride;

	public bool DateTimeMilliseconds;

	public byte SerializerMaxDepth = 20;

	public bool InlineCircularReferences;

	public bool SerializeToLowerCaseNames;

	public byte FormatterIndentSpaces = 3;

	public void FixValues()
	{
		if (!UseExtensions)
		{
			UsingGlobalTypes = false;
			InlineCircularReferences = true;
		}
		if (EnableAnonymousTypes)
		{
			ShowReadOnlyProperties = true;
		}
	}
}
