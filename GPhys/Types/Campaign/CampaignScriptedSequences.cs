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
using System.Diagnostics;
using System.Threading.Tasks;

namespace GPhys.Types.Campaign
{
    public class CampaignScriptedSequences : Singleton<CampaignScriptedSequences>
    {
        public class ScriptedSequence
        {
            public class SubSequence
            {
                public class Action
                {
                    public string Type;
                    public float Duration;
                    public System.Action OnStart;
                    public System.Action OnStop;
                    public Dictionary<string, object> Parameters;

                    public Action(string type, float duration, System.Action onStart = null, System.Action onStop = null, Dictionary<string, object> parameters = null)
                    {
                        Type = type;
                        Duration = duration;
                        OnStart = onStart;
                        OnStop = onStop;
                        Parameters = parameters ?? new Dictionary<string, object>();
                    }
                }

                public string Name;
                public List<Action> Actions;

                public SubSequence(string name)
                {
                    Name = name;
                    Actions = new List<Action>();
                }
            }

            public string SequenceName;
            public List<SubSequence> SubSequences;

            public ScriptedSequence(string sequenceName)
            {
                SequenceName = sequenceName;
                SubSequences = new List<SubSequence>();
            }
        }

        public List<ScriptedSequence> Sequences = new List<ScriptedSequence>(512);

        public void AddSequence(ScriptedSequence sequence) => Sequences.Add(sequence);

        public void RemoveSequence(string name) => Sequences.RemoveAll(seq => seq.SequenceName == name);

        public ScriptedSequence GetSequence(string name) => Sequences.Find(seq => seq.SequenceName == name);

        public ScriptedSequence GenerateSequence(string name, List<ScriptedSequence.SubSequence> subSequences)
        {
            ScriptedSequence sequence = new ScriptedSequence(name);
            sequence.SubSequences.AddRange(subSequences);
            AddSequence(sequence);
            return sequence;
        }

        public async void PlaySequence(string name)
        {
            ScriptedSequence sequence = GetSequence(name);
            if (sequence == null)
                return;

            for (int i = 0; i < sequence.SubSequences.Count; i++)
            {
                var sub = sequence.SubSequences[i];

                for (int j = 0; j < sub.Actions.Count; j++)
                {
                    var act = sub.Actions[j];

                    act.OnStart?.Invoke();

                    if (act.Duration > 0f)
                    {
                        int ms = (int)(act.Duration * 1000f);
                        await Task.Delay(ms);
                    }

                    act.OnStop?.Invoke();
                }
            }
        }
    }
}
