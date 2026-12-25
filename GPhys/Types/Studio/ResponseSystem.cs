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
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Studio
{
    public enum ResponseType { None, Speak, Scene, Sentence, Response, Print }

    public sealed class CriteriaSet
    {
        readonly Dictionary<string, (string value, float weight)> map = new Dictionary<string, (string, float)>(StringComparer.OrdinalIgnoreCase);

        public void Append(string key, string value, float weight = 1) => map[key] = (value ?? "", weight);
        public void Append(string key, float value) => Append(key, value.ToString("0.000", CultureInfo.InvariantCulture));
        public void Append(string key, int value) => Append(key, value.ToString(CultureInfo.InvariantCulture));
        public void Append(string key, bool value) => Append(key, value ? "1" : "0");
        public bool TryGet(string key, out string value, out float weight)
        {
            if (map.TryGetValue(key, out var v)) { value = v.value; weight = v.weight; return true; }
            value = ""; weight = 0; return false;
        }
        public string Get(string key) => map.TryGetValue(key, out var v) ? v.value : null;
        public IEnumerable<KeyValuePair<string, (string value, float weight)>> All => map;
    }

    public sealed class Response
    {
        public ResponseType Type;
        public string Value, Rule, Context;
        public bool ApplyContextToWorld;
        public int Flags, Odds = 100;
        public float DelayStart, DelayRange, PreDelayStart, PreDelayRange, RespeakStart, RespeakRange, WeaponStart, WeaponRange;

        public const int DelayAfterSpeak = 1, SpeakOnce = 2, DontUseScene = 4, StopOnNonIdle = 8, HasOdds = 16, RespeakDelay = 32,
            SoundLevel = 64, DelayBeforeSpeak = 128, WeaponDelay = 256;

        public bool GetSpeakOnce() => (Flags & SpeakOnce) != 0;
        public float GetDelay() => (Flags & DelayAfterSpeak) != 0 ? DelayStart + Random.value * DelayRange : 0;
        public float GetPreDelay() => (Flags & DelayBeforeSpeak) != 0 ? PreDelayStart + Random.value * PreDelayRange : 0;
        public float GetRespeakDelay() => (Flags & RespeakDelay) != 0 ? RespeakStart + Random.value * RespeakRange : 0;
        public float GetWeaponDelay() => (Flags & WeaponDelay) != 0 ? WeaponStart + Random.value * WeaponRange : 0;
        public int GetOdds() => (Flags & HasOdds) != 0 ? Odds : 100;
        public bool ShouldntUseScene() => (Flags & DontUseScene) != 0;
        public override string ToString() => $"{Rule} -> {Type} {Value}";
    }

    public sealed class ResponseSystem
    {
        sealed class Criterion
        {
            public string name, key, value;
            public bool required;
            public float weight;
            public int[] sub;
            public bool valid, usemin, minequals, usemax, maxequals, notequal, isnumeric;
            public float minval, maxval;
            public string token;
        }

        sealed class Item
        {
            public ResponseType type;
            public string value;
            public float weight;
            public bool first, last;
            public int depletion;
        }

        sealed class Group
        {
            public string name;
            public bool deplete, sequential, norepeat, enabled = true;
            public int flags, odds, current, depletionCount = 1;
            public float delayStart, delayRange, preStart, preRange, respeakStart, respeakRange, weaponStart, weaponRange;
            public Item[] items;
            public bool hasFirst, hasLast;

            public bool HasUndepleted()
            {
                if (!deplete) return true;
                foreach (var i in items) if (i.depletion != depletionCount) return true;
                return false;
            }

            public void Mark(int i)
            {
                if (!deplete) return;
                if (items[i].first) hasFirst = false;
                items[i].depletion = depletionCount;
            }

            public void ResetDepletion()
            {
                if (++depletionCount <= 0) depletionCount = 1;
                hasFirst = Array.Exists(items, i => i.first);
            }
        }

        sealed class Rule
        {
            public string name, context;
            public bool matchOnce, world, enabled = true;
            public int[] criteria, responses;
        }

        readonly Dictionary<string, float> enums = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        Criterion[] criteria;
        Group[] groups;
        readonly Dictionary<string, int> groupIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        Rule[] rules;

        public int RuleCount => rules.Length;

        static ResponseSystem shared;
        public static ResponseSystem Shared
        {
            get
            {
                if (shared != null) return shared;
                var data = StudioAssets.Bytes("ResponseRules");
                if (data == null) return null;
                return shared = new ResponseSystem(data);
            }
        }
        public static void Reset() => shared = null;

        public ResponseSystem(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data, false));
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "GRRS" || r.ReadInt32() != 1) throw new InvalidDataException("Unknown response rules");
            string S() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
            for (int i = r.ReadInt32(); i > 0; i--) enums[S()] = r.ReadSingle();
            criteria = new Criterion[r.ReadInt32()];
            for (int i = 0; i < criteria.Length; i++)
            {
                var c = criteria[i] = new Criterion { name = S(), key = S(), value = S(), required = r.ReadInt32() != 0, weight = r.ReadSingle() };
                c.sub = new int[r.ReadInt32()];
                for (int j = 0; j < c.sub.Length; j++) c.sub[j] = r.ReadInt32();
                int f = r.ReadInt32();
                c.usemin = (f & 1) != 0; c.minequals = (f & 2) != 0; c.usemax = (f & 4) != 0; c.maxequals = (f & 8) != 0;
                c.notequal = (f & 16) != 0; c.isnumeric = (f & 32) != 0; c.valid = (f & 64) != 0;
                c.minval = r.ReadSingle(); c.maxval = r.ReadSingle(); c.token = S();
            }
            groups = new Group[r.ReadInt32()];
            for (int i = 0; i < groups.Length; i++)
            {
                var g = groups[i] = new Group { name = S() };
                int f = r.ReadInt32();
                g.deplete = (f & 1) != 0; g.sequential = (f & 2) != 0; g.norepeat = (f & 4) != 0;
                g.flags = r.ReadInt32();
                g.delayStart = r.ReadSingle(); g.delayRange = r.ReadSingle();
                g.preStart = r.ReadSingle(); g.preRange = r.ReadSingle();
                g.respeakStart = r.ReadSingle(); g.respeakRange = r.ReadSingle();
                g.weaponStart = r.ReadSingle(); g.weaponRange = r.ReadSingle();
                g.odds = r.ReadInt32(); S();
                g.items = new Item[r.ReadInt32()];
                for (int j = 0; j < g.items.Length; j++)
                {
                    var it = g.items[j] = new Item { type = (ResponseType)r.ReadInt32(), value = S(), weight = r.ReadSingle() };
                    int b = r.ReadInt32();
                    it.first = (b & 1) != 0; it.last = (b & 2) != 0;
                }
                g.hasFirst = Array.Exists(g.items, x => x.first);
                g.hasLast = Array.Exists(g.items, x => x.last);
                groupIndex[g.name] = i;
            }
            rules = new Rule[r.ReadInt32()];
            for (int i = 0; i < rules.Length; i++)
            {
                var rule = rules[i] = new Rule { name = S() };
                int f = r.ReadInt32();
                rule.matchOnce = (f & 1) != 0; rule.world = (f & 2) != 0;
                rule.context = S();
                rule.criteria = new int[r.ReadInt32()];
                for (int j = 0; j < rule.criteria.Length; j++) rule.criteria[j] = r.ReadInt32();
                rule.responses = new int[r.ReadInt32()];
                for (int j = 0; j < rule.responses.Length; j++) rule.responses[j] = r.ReadInt32();
            }
        }

        static float Atof(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int i = 0, n = s.Length;
            while (i < n && char.IsWhiteSpace(s[i])) i++;
            int start = i;
            if (i < n && (s[i] == '-' || s[i] == '+')) i++;
            while (i < n && (char.IsDigit(s[i]) || s[i] == '.')) i++;
            return float.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0;
        }

        bool Compare(string setValue, Criterion m)
        {
            if (!m.valid) return false;
            float v = Atof(setValue);
            if (setValue.StartsWith("[", StringComparison.Ordinal)) enums.TryGetValue(setValue, out v);
            int minmax = 0;
            if (m.usemin)
            {
                if (m.minequals ? v < m.minval : v <= m.minval) return false;
                minmax++;
            }
            if (m.usemax)
            {
                if (m.maxequals ? v > m.maxval : v >= m.maxval) return false;
                minmax++;
            }
            if (minmax >= 1) return true;
            if (m.notequal)
            {
                if (m.isnumeric) return v != Atof(m.token);
                return !string.Equals(setValue, m.token, StringComparison.OrdinalIgnoreCase);
            }
            if (m.isnumeric) return setValue.Length != 0 && v == Atof(m.token);
            return string.Equals(setValue, m.token, StringComparison.OrdinalIgnoreCase);
        }

        float ScoreCriterion(CriteriaSet set, int index, out bool exclude)
        {
            var c = criteria[index];
            exclude = false;
            if (c.sub.Length > 0)
            {
                float sum = 0;
                foreach (int s in c.sub)
                {
                    sum += ScoreCriterion(set, s, out bool ex);
                    if (ex) { sum = 0; break; }
                }
                exclude = c.required && sum == 0;
                return sum * c.weight;
            }
            bool found = set.TryGet(c.key, out string actual, out float w);
            if (Compare(actual, c)) return (found ? w : 1) * c.weight;
            if (c.required) exclude = true;
            return 0;
        }

        float ScoreRule(CriteriaSet set, Rule rule)
        {
            if (!rule.enabled) return 0;
            float score = 0;
            foreach (int c in rule.criteria)
            {
                score += ScoreCriterion(set, c, out bool exclude);
                if (exclude) return 0;
            }
            return score;
        }

        int FindBestMatchingRule(CriteriaSet set)
        {
            var best = new List<int>();
            float bestScore = .001f;
            for (int i = 0; i < rules.Length; i++)
            {
                float score = ScoreRule(set, rules[i]);
                if (score < bestScore) continue;
                if (score != bestScore) { bestScore = score; best.Clear(); }
                best.Add(i);
            }
            if (best.Count == 0) return -1;
            return best[best.Count == 1 ? 0 : Random.Range(0, best.Count)];
        }

        int SelectWeighted(Group g, Func<ResponseType, string, bool> valid)
        {
            int c = g.items.Length;
            if (c == 0) return -1;
            var faked = new List<int>();
            if (valid != null && g.deplete)
                for (int i = 0; i < c; i++)
                    if (g.items[i].depletion != g.depletionCount && !valid(g.items[i].type, g.items[i].value)) { faked.Add(i); g.Mark(i); }
            if (!g.HasUndepleted())
            {
                g.ResetDepletion();
                if (valid != null && g.deplete)
                {
                    faked.Clear();
                    for (int i = 0; i < c; i++)
                        if (!valid(g.items[i].type, g.items[i].value)) { faked.Add(i); g.Mark(i); }
                }
                if (!g.HasUndepleted()) return -1;
                if (g.norepeat) { g.enabled = false; return -1; }
            }
            bool check = g.deplete;
            int slot = -1;
            if (check)
            {
                if (g.hasFirst)
                    for (int i = 0; i < c; i++)
                        if (g.items[i].first && g.items[i].depletion != g.depletionCount) { slot = i; break; }
                if (slot == -1 && g.hasLast)
                {
                    int last = Array.FindIndex(g.items, x => x.last && x.depletion != g.depletionCount);
                    bool others = false;
                    for (int i = 0; i < c; i++)
                        if (g.items[i].depletion != g.depletionCount && !g.items[i].last) { others = true; break; }
                    if (last != -1 && !others) slot = last;
                }
            }
            if (slot == -1)
            {
                float total = 0;
                for (int i = 0; i < c; i++)
                {
                    var it = g.items[i];
                    if (check && it.depletion == g.depletionCount) continue;
                    if (check && it.last) continue;
                    int prev = slot;
                    if (total == 0) slot = i;
                    total += it.weight;
                    if (total == 0 || Random.Range(0f, total) < it.weight) slot = i;
                    if (!check && slot != prev && valid != null && !valid(it.type, it.value)) { slot = prev; total -= it.weight; }
                }
            }
            if (slot != -1) g.Mark(slot);
            if (valid != null && g.deplete) foreach (int i in faked) g.items[i].depletion = 0;
            return slot;
        }

        bool Resolve(Group g, Func<ResponseType, string, bool> valid, int depth, out Item item, out Group owner)
        {
            item = null; owner = g;
            if (!g.enabled || g.items.Length == 0 || depth > 8) return false;
            int idx;
            if (g.sequential)
            {
                int initial = g.current;
                bool ok = false;
                do
                {
                    idx = g.current;
                    g.current = idx + 1;
                    if (idx >= g.items.Length)
                    {
                        if (g.norepeat) { g.enabled = false; return false; }
                        idx = 0;
                        g.current = 1;
                    }
                    if (valid == null || valid(g.items[idx].type, g.items[idx].value)) { ok = true; break; }
                } while (g.current != initial);
                if (!ok) return false;
            }
            else
            {
                idx = SelectWeighted(g, valid);
                if (idx < 0) return false;
            }
            var r = g.items[idx];
            if (r.type == ResponseType.Response)
                return groupIndex.TryGetValue(r.value, out int sub) && Resolve(groups[sub], valid, depth + 1, out item, out owner);
            item = r;
            return true;
        }

        public Response FindBestResponse(CriteriaSet set, Func<ResponseType, string, bool> valid = null)
        {
            int best = FindBestMatchingRule(set);
            if (best < 0) return null;
            var rule = rules[best];
            var response = new Response { Rule = rule.name, Context = rule.context, ApplyContextToWorld = rule.world };
            if (rule.responses.Length > 0)
            {
                var g = groups[rule.responses[Random.Range(0, rule.responses.Length)]];
                if (Resolve(g, valid, 0, out var item, out var owner))
                {
                    response.Type = item.type;
                    response.Value = item.value;
                    response.Flags = owner.flags;
                    response.Odds = owner.odds;
                    response.DelayStart = owner.delayStart; response.DelayRange = owner.delayRange;
                    response.PreDelayStart = owner.preStart; response.PreDelayRange = owner.preRange;
                    response.RespeakStart = owner.respeakStart; response.RespeakRange = owner.respeakRange;
                    response.WeaponStart = owner.weaponStart; response.WeaponRange = owner.weaponRange;
                }
            }
            if (rule.matchOnce) rule.enabled = false;
            return response;
        }

        public bool HasRule(string name) => Array.Exists(rules, r => string.Equals(r.name, name, StringComparison.OrdinalIgnoreCase));
    }

    public sealed class TimedSemaphore
    {
        public static readonly TimedSemaphore Friendlies = new TimedSemaphore(), Foes = new TimedSemaphore();
        public UnityEngine.Object Owner { get; private set; }
        float release;
        public bool IsAvailable(UnityEngine.Object talker) => !Owner || Owner == talker || Time.time > release;
        public void Acquire(float time, UnityEngine.Object talker) { Owner = talker; release = Time.time + time; }
        public void Release() { Owner = null; release = 0; }
        public float ReleaseTime => release;
    }
}
