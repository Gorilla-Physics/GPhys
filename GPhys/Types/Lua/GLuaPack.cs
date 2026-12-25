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
using MoonSharp.Interpreter;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace GPhys.Types.Lua
{
    internal sealed class GLuaFile
    {
        internal string Name, Stamp, OnDisk;
        internal Func<byte[]> Read;
    }

    internal sealed class GLuaContents
    {
        internal readonly List<(string name, string code)> Scripts = new List<(string name, string code)>();
        internal readonly List<GLuaFile> Assets = new List<GLuaFile>();
        internal readonly List<string> LeftOut = new List<string>();
    }

    internal static class GLuaPack
    {
        const int MOST_FILES = 5000, MOST_SCRIPTS = 500, BIGGEST_SCRIPT = 8 << 20, ALL_SCRIPTS = 32 << 20, BIGGEST_FILE = 256 << 20;
        const long BIGGEST_PACK = 1L << 30;
        const byte VERSION = 2;
        static readonly byte[] Magic = { (byte)'G', (byte)'P', (byte)'A', (byte)'D' };
        static readonly HashSet<string> Kinds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".lua", ".png", ".jpg", ".jpeg", ".wav", ".ogg", ".mp3", ".obj", ".mtl", ".txt", ".json", ".bundle"
        };
        static readonly Regex Header = new Regex(@"^#gpa\s+1\s*$");
        static readonly Regex Mark = new Regex(@"^#file\s+(.+?)\s*$");
        static readonly Regex GoodPart = new Regex(@"^[\w(\[][^\\/:*?""<>|\x00-\x1f]*(?<![. ])$");
        static readonly Regex Reserved = new Regex(@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase);
        static readonly Regex BareUsing = new Regex(@"^([ \t]*)using[ \t]+([A-Za-z_][\w./]*)[ \t]*;?[ \t]*(?=--|//|\r?$)", RegexOptions.Multiline);
        static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n =>
        {
            uint c = (uint)n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            return c;
        }).ToArray();

        internal static bool Is(string path) => path != null && path.EndsWith(".gpa", StringComparison.OrdinalIgnoreCase);
        static bool IsScript(string name) => name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase);
        static bool GoodName(string name) => name.Length <= 200 && Kinds.Contains(Path.GetExtension(name)) && name.Split('/').All(p => GoodPart.IsMatch(p) && !Reserved.IsMatch(p));

        internal static string Prepare(string code) => BareUsing.Replace(code, "$1using \"$2\" ");

        static uint Crc(byte[] bytes)
        {
            uint c = 0xFFFFFFFF;
            foreach (byte b in bytes) c = CrcTable[(c ^ b) & 255] ^ (c >> 8);
            return ~c;
        }

        static string Decode(byte[] bytes)
        {
            using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8);
            return reader.ReadToEnd();
        }

        internal static GLuaContents Read(string path)
        {
            if (new FileInfo(path).Length > BIGGEST_PACK) throw new ScriptRuntimeException("this pack is over a gigabyte, no");
            using var stream = Open(path);
            var first = new byte[4];
            int got = stream.Read(first, 0, 4);
            if (got < 4 || !first.SequenceEqual(Magic)) return ReadText(path);
            try { return ReadIndex(path, stream); }
            catch (Exception e) when (e is EndOfStreamException || e is InvalidDataException || e is DecoderFallbackException || e is FormatException || e is IOException)
            {
                throw new ScriptRuntimeException("this pack is broken or only half there, try downloading it again");
            }
        }

        static FileStream Open(string path) => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        static GLuaContents ReadIndex(string path, FileStream stream)
        {
            var reader = new BinaryReader(stream, Encoding.UTF8);
            byte version = reader.ReadByte();
            if (version != VERSION) throw new ScriptRuntimeException($"this pack was made for {(version > VERSION ? "a newer" : "another")} version of gphys");
            int count = reader.ReadInt32();
            if (count <= 0 || count > MOST_FILES) throw new ScriptRuntimeException($"a pack holds 1 to {MOST_FILES} files, this one says {count}");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var entries = new List<(string name, bool squeezed, int size, int packed, uint crc)>();
            for (int i = 0; i < count; i++)
            {
                var entry = (name: reader.ReadString(), squeezed: reader.ReadByte() != 0, size: reader.ReadInt32(), packed: reader.ReadInt32(), crc: reader.ReadUInt32());
                if (!GoodName(entry.name)) throw new ScriptRuntimeException($"'{GLuaPermission.Clean(entry.name, 60)}' isnt a usable file name");
                if (!seen.Add(entry.name)) throw new ScriptRuntimeException($"there are two files called {entry.name} in here");
                if (entry.size < 0 || entry.packed < 0 || entry.size > (IsScript(entry.name) ? BIGGEST_SCRIPT : BIGGEST_FILE) || !entry.squeezed && entry.size != entry.packed)
                    throw new ScriptRuntimeException($"{entry.name} has a size that cant be right");
                entries.Add(entry);
            }
            long at = stream.Position;
            if (at + entries.Sum(e => (long)e.packed) != stream.Length) throw new EndOfStreamException();
            if (entries.Count(e => IsScript(e.name)) > MOST_SCRIPTS || entries.Where(e => IsScript(e.name)).Sum(e => (long)e.size) > ALL_SCRIPTS) throw new ScriptRuntimeException("thats way too much lua for one addon");
            var found = new GLuaContents();
            foreach (var entry in entries)
            {
                long from = at;
                at += entry.packed;
                if (IsScript(entry.name)) found.Scripts.Add((entry.name, Decode(Unsqueeze(stream, from, entry))));
                else found.Assets.Add(new GLuaFile
                {
                    Name = entry.name, Stamp = $"{entry.crc:x8} {entry.size}",
                    Read = () => { using var again = Open(path); return Unsqueeze(again, from, entry); }
                });
            }
            if (found.Scripts.Count == 0) throw new ScriptRuntimeException("there are no scripts in this pack");
            return found;
        }

        static byte[] Unsqueeze(FileStream stream, long from, (string name, bool squeezed, int size, int packed, uint crc) entry)
        {
            var packed = new byte[entry.packed];
            stream.Position = from;
            Fill(stream, packed);
            var bytes = packed;
            if (entry.squeezed)
            {
                using var inflate = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
                var unpacked = new MemoryStream(Math.Min(entry.size, 1 << 20));
                var chunk = new byte[81920];
                for (int got; (got = inflate.Read(chunk, 0, chunk.Length)) > 0;)
                {
                    if (unpacked.Length + got > entry.size) throw new InvalidDataException();
                    unpacked.Write(chunk, 0, got);
                }
                bytes = unpacked.ToArray();
            }
            if (bytes.Length != entry.size || Crc(bytes) != entry.crc) throw new InvalidDataException();
            return bytes;
        }

        static void Fill(Stream stream, byte[] into)
        {
            for (int at = 0, got; at < into.Length; at += got)
                if ((got = stream.Read(into, at, into.Length - at)) <= 0) throw new EndOfStreamException();
        }

        static GLuaContents ReadText(string path)
        {
            if (new FileInfo(path).Length > BIGGEST_SCRIPT) throw new ScriptRuntimeException("this isnt a pack");
            var found = new GLuaContents();
            string name = null;
            var code = new StringBuilder();
            bool started = false;
            void Finish()
            {
                if (name != null) found.Scripts.Add((name, code.ToString()));
                code.Clear();
            }
            foreach (string line in File.ReadAllLines(path))
            {
                if (!started)
                {
                    if (line.Trim().Length == 0) continue;
                    if (!Header.IsMatch(line)) throw new ScriptRuntimeException("this isnt a pack. \"lua_pack folder\" makes one");
                    started = true;
                    continue;
                }
                var mark = Mark.Match(line);
                if (mark.Success)
                {
                    Finish();
                    name = mark.Groups[1].Value.Replace('\\', '/');
                    if (!GoodName(name) || !IsScript(name)) throw new ScriptRuntimeException($"'{GLuaPermission.Clean(name, 60)}' isnt a usable script name");
                    if (found.Scripts.Any(f => f.name.Equals(name, StringComparison.OrdinalIgnoreCase))) throw new ScriptRuntimeException($"there are two scripts called {name} in here");
                    if (found.Scripts.Count >= MOST_SCRIPTS) throw new ScriptRuntimeException($"thats more than {MOST_SCRIPTS} scripts");
                }
                else if (name != null) code.Append(line).Append('\n');
                else if (line.Trim().Length > 0) throw new ScriptRuntimeException("there is something before the first '#file'");
            }
            Finish();
            if (found.Scripts.Count == 0) throw new ScriptRuntimeException("there are no scripts in this pack");
            return found;
        }

        internal static GLuaContents ReadFolder(string folder, bool scripts, bool everything, Action<string> watch = null)
        {
            var found = new GLuaContents();
            int total = 0;
            void Look(string at, string prefix)
            {
                watch?.Invoke(at);
                foreach (string file in Directory.GetFiles(at).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    string name = prefix + Path.GetFileName(file);
                    if (!GoodName(name))
                    {
                        if (!Path.GetFileName(file).StartsWith(".")) found.LeftOut.Add(name);
                        continue;
                    }
                    if (++total > MOST_FILES) throw new ScriptRuntimeException($"thats more than {MOST_FILES} files");
                    if (IsScript(name))
                    {
                        if (!scripts) continue;
                        watch?.Invoke(file);
                        if (found.Scripts.Count >= MOST_SCRIPTS || new FileInfo(file).Length > BIGGEST_SCRIPT) throw new ScriptRuntimeException("thats way too much lua for one addon");
                        found.Scripts.Add((name, File.ReadAllText(file)));
                        continue;
                    }
                    var info = new FileInfo(file);
                    if (found.Assets.Count < 100) watch?.Invoke(file);
                    found.Assets.Add(new GLuaFile
                    {
                        Name = name, OnDisk = file, Stamp = $"{info.LastWriteTimeUtc.Ticks} {info.Length}",
                        Read = () => new FileInfo(file).Length <= BIGGEST_FILE ? File.ReadAllBytes(file) : throw new ScriptRuntimeException($"{name} is over {BIGGEST_FILE >> 20} megabytes")
                    });
                }
                foreach (string inner in Directory.GetDirectories(at).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    string part = Path.GetFileName(inner);
                    if (part.StartsWith(".") || part.Equals("data", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!everything && File.Exists(Path.Combine(inner, "init.lua"))) continue;
                    Look(inner, prefix + part + "/");
                }
            }
            Look(folder, "");
            return found;
        }

        internal static string Make(string folder, out GLuaContents what)
        {
            what = ReadFolder(folder, true, true);
            if (what.Scripts.Count == 0) throw new ScriptRuntimeException("there are no .lua files in that folder");
            var files = what.Scripts.Select(s => (s.name, bytes: (Func<byte[]>)(() => Encoding.UTF8.GetBytes(s.code)))).Concat(what.Assets.Select(a => (name: a.Name, bytes: a.Read))).ToList();
            string to = Path.Combine(Path.GetDirectoryName(folder), Path.GetFileName(folder).TrimStart('_') + ".gpa"), half = to + ".half", body = to + ".body";
            try
            {
                using (var insides = new FileStream(body, FileMode.Create, FileAccess.ReadWrite))
                using (var writer = new BinaryWriter(new FileStream(half, FileMode.Create, FileAccess.Write), Encoding.UTF8))
                {
                    writer.Write(Magic);
                    writer.Write(VERSION);
                    writer.Write(files.Count);
                    foreach (var (name, read) in files)
                    {
                        byte[] bytes = read(), small = Squeeze(bytes);
                        bool worth = small.Length < bytes.Length;
                        if (!worth) small = bytes;
                        writer.Write(name);
                        writer.Write((byte)(worth ? 1 : 0));
                        writer.Write(bytes.Length);
                        writer.Write(small.Length);
                        writer.Write(Crc(bytes));
                        insides.Write(small, 0, small.Length);
                    }
                    writer.Flush();
                    insides.Position = 0;
                    insides.CopyTo(writer.BaseStream);
                    if (writer.BaseStream.Length > BIGGEST_PACK) throw new ScriptRuntimeException("thats over a gigabyte, no");
                }
                if (File.Exists(to)) File.Delete(to);
                File.Move(half, to);
            }
            finally
            {
                if (File.Exists(half)) File.Delete(half);
                if (File.Exists(body)) File.Delete(body);
            }
            return to;
        }

        static byte[] Squeeze(byte[] bytes)
        {
            var small = new MemoryStream();
            using (var deflate = new DeflateStream(small, System.IO.Compression.CompressionLevel.Optimal, true)) deflate.Write(bytes, 0, bytes.Length);
            return small.ToArray();
        }

        internal static string Unmake(string pack)
        {
            var what = Read(pack);
            string to = Path.Combine(Path.GetDirectoryName(pack), "_" + Path.GetFileNameWithoutExtension(pack));
            if (Directory.Exists(to) || File.Exists(to)) throw new ScriptRuntimeException($"there already is a {Path.GetFileName(to)}, move it out of the way first");
            foreach (var (name, bytes) in what.Scripts.Select(s => (s.name, (Func<byte[]>)(() => Encoding.UTF8.GetBytes(s.code)))).Concat(what.Assets.Select(a => (a.Name, a.Read))))
            {
                string file = Path.GetFullPath(Path.Combine(to, name));
                if (!file.StartsWith(Path.GetFullPath(to) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new ScriptRuntimeException($"'{name}' wants to go somewhere else");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                try { File.WriteAllBytes(file, bytes()); }
                catch (Exception e) when (e is InvalidDataException || e is EndOfStreamException) { throw new ScriptRuntimeException($"{name} is broken in there"); }
            }
            return to;
        }
    }
}
