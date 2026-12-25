// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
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

#if (!UNITY_EDITOR) && (ENABLE_DOTNET)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace System.Diagnostics
{
	internal class Stopwatch
	{
		DateTime startTime, stopTime;

		public void Start()
		{
			startTime = DateTime.UtcNow;
		}

		public void Stop()
		{
			stopTime = DateTime.UtcNow;
		}

		public static Stopwatch StartNew()
		{
			Stopwatch sw = new Stopwatch();
			sw.Start();
			return sw;
		}

		public long ElapsedMilliseconds
		{
			get
			{
				return (long)((stopTime - startTime).TotalMilliseconds);
			}
		}


	}
}
#endif
