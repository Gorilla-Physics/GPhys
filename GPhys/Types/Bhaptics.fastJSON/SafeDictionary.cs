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

using System.Collections.Generic;

namespace Bhaptics.fastJSON;

public sealed class SafeDictionary<TKey, TValue>
{
	private readonly object _Padlock = new object();

	private readonly Dictionary<TKey, TValue> _Dictionary;

	public int Count
	{
		get
		{
			lock (_Padlock)
			{
				return _Dictionary.Count;
			}
		}
	}

	public TValue this[TKey key]
	{
		get
		{
			lock (_Padlock)
			{
				return _Dictionary[key];
			}
		}
		set
		{
			lock (_Padlock)
			{
				_Dictionary[key] = value;
			}
		}
	}

	public SafeDictionary(int capacity)
	{
		_Dictionary = new Dictionary<TKey, TValue>(capacity);
	}

	public SafeDictionary()
	{
		_Dictionary = new Dictionary<TKey, TValue>();
	}

	public bool TryGetValue(TKey key, out TValue value)
	{
		lock (_Padlock)
		{
			return _Dictionary.TryGetValue(key, out value);
		}
	}

	public void Add(TKey key, TValue value)
	{
		lock (_Padlock)
		{
			if (!_Dictionary.ContainsKey(key))
			{
				_Dictionary.Add(key, value);
			}
		}
	}
}
