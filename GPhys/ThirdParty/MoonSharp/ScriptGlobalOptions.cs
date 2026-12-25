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

using MoonSharp.Interpreter.Interop;
using MoonSharp.Interpreter.Platforms;
using MoonSharp.Interpreter;

namespace MoonSharp.Interpreter
{
	/// <summary>
	/// Class containing script global options, that is options which cannot be customized per-script.
	/// <see cref="Script.GlobalOptions"/>
	/// </summary>
	public class ScriptGlobalOptions {
		internal ScriptGlobalOptions() {
			Platform = PlatformAutoDetector.GetDefaultPlatform();
			CustomConverters = new CustomConvertersCollection();
			FuzzySymbolMatching = FuzzySymbolMatchingBehavior.Camelify | FuzzySymbolMatchingBehavior.UpperFirstLetter | FuzzySymbolMatchingBehavior.PascalCase;
		}

		/// <summary>
		/// Asked before a script touches a member of a c# type. Throws if it isn't allowed to.
		/// </summary>
		public System.Action<Script, System.Type, string> MemberGate { get; set; }

		/// <summary>
		/// Last say on what a c# object looks like to this script. The descriptor may be null, and so may the answer.
		/// </summary>
		public System.Func<Script, object, Interop.IUserDataDescriptor, Interop.IUserDataDescriptor> DescriptorFilter { get; set; }

		/// <summary>
		/// Told about an object a script can't have, before the generic error.
		/// </summary>
		public System.Action<Script, object> OnUnconvertible { get; set; }

		/// <summary>
		/// How c# events call back into lua, so the host can catch errors.
		/// </summary>
		public System.Func<Closure, object[], DynValue> CallbackInvoker { get; set; }

		/// <summary>
		/// Turns a lua function into whatever delegate type c# is asking for.
		/// </summary>
		public System.Func<Closure, System.Type, System.Delegate> DelegateFactory { get; set; }

		/// <summary>
		/// Gets or sets the custom converters.
		/// </summary>
		public CustomConvertersCollection CustomConverters { get; set; }

		/// <summary>
		/// Gets or sets the platform abstraction to use.
		/// </summary>
		/// <value>
		/// The current platform abstraction.
		/// </value>
		public IPlatformAccessor Platform { get; set; }

		/// <summary>
		/// Gets or sets a value indicating whether interpreter exceptions should be 
		/// re-thrown as nested exceptions.
		/// </summary>
		public bool RethrowExceptionNested { get; set; }

		/// <summary>
		/// Gets or sets an enum that controls behaviour when a symbol (method, property, userdata) is not found in a userdata's descriptor. For instance,
		/// when this value is <see cref="FuzzySymbolMatchingBehavior.UpperFirstLetter"/> and Lua code calls the non-existent method <c>someuserdata.someMethod()</c>,
		/// <c>someuserdata.SomeMethod()</c> will also be tried.
		/// </summary>
		public FuzzySymbolMatchingBehavior FuzzySymbolMatching { get; set; }

	}
}
