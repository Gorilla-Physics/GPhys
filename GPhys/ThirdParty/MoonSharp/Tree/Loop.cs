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
using MoonSharp.Interpreter.Execution;
using MoonSharp.Interpreter.Execution.VM;

namespace MoonSharp.Interpreter.Tree
{
	internal class Loop : ILoop
	{
		public RuntimeScopeBlock Scope;
		public List<Instruction> BreakJumps = new List<Instruction>();

		public void CompileBreak(ByteCode bc)
		{
			bc.Emit_Exit(Scope);
			BreakJumps.Add(bc.Emit_Jump(OpCode.Jump, -1));
		}

		public List<Instruction> ContinueJumps = new List<Instruction>();

		public void CompileContinue(ByteCode bc)
		{
			ContinueJumps.Add(bc.Emit_Jump(OpCode.Jump, -1));
		}

		public void LandContinues(ByteCode bc)
		{
			if (ContinueJumps.Count == 0) return;
			int here = bc.GetJumpPointForNextInstruction();
			foreach (Instruction i in ContinueJumps)
				i.NumVal = here;
		}

		public bool IsBoundary()
		{
			return false;
		}
	}

	internal class LoopBoundary : ILoop
	{
		public void CompileBreak(ByteCode bc)
		{
			throw new InternalErrorException("CompileBreak called on LoopBoundary");
		}

		public void CompileContinue(ByteCode bc)
		{
			throw new InternalErrorException("CompileContinue called on LoopBoundary");
		}

		public bool IsBoundary()
		{
			return true;
		}
	}

}
