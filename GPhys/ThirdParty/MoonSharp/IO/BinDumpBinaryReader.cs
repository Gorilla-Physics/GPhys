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

using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MoonSharp.Interpreter.IO
{
	/// <summary>
	/// "Optimized" BinaryReader which shares strings and use a dumb compression for integers
	/// </summary>
	public class BinDumpBinaryReader : BinaryReader
	{
		public BinDumpBinaryReader(Stream s) : base(s) { }
		public BinDumpBinaryReader(Stream s, Encoding e) : base(s, e) { }

		List<string> m_Strings = new List<string>();

		public override int ReadInt32()
		{
			sbyte b = base.ReadSByte();

			if (b == 0x7F)
				return (int)base.ReadInt16();
			else if (b == 0x7E)
				return (int)base.ReadInt32();
			else
				return (int)b;
		}

		public override uint ReadUInt32()
		{
			byte b = base.ReadByte();

			if (b == 0x7F)
				return (uint)base.ReadUInt16();
			else if (b == 0x7E)
				return (uint)base.ReadUInt32();
			else
				return (uint)b;
		}

		public override string ReadString()
		{
			int pos = ReadInt32();

			if (pos < m_Strings.Count)
			{
				return m_Strings[pos];
			}
			else if (pos == m_Strings.Count)
			{
				string str = base.ReadString();
				m_Strings.Add(str);
				return str;
			}
			else
			{
				throw new IOException("string map failure");
			}
		}
	}
}
