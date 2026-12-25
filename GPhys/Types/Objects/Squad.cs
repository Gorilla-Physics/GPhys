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

using GPhys.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Squad
    {
        public class Member
        {
            public enum MemberType
            {
                Leader,
                Member
            }
            public MemberType Type { get; set; }
            public Transform Transform;
            public GNPC NPC; // when we ARE an npc.
            public HEVSuit Player; // when we ARE a player. (we cant ever be a member.)

            public Member(MemberType type, Transform transform, GNPC npc = null)
            {
                Type = type;
                Transform = transform;
                NPC = npc;
            }
            public Member(Transform transform, HEVSuit player)
            {
                Type = MemberType.Leader;
                Transform = transform;
                Player = player;
            }
        }
        public enum SquadType
        {
            HostedByPlayer,
            HostedByNPC,
            Scripted,
        }
        public SquadType Type { get; set; }
        public Member Leader { get; set; }
        public List<Member> SquadMembers { get; set; } = new List<Member>();
        public static List<Squad> AllSquads { get; set; } = new List<Squad>();

        public void AddMember(Member member)
        {
            SquadMembers.Add(member);
        }

        public void RemoveMember(Member member)
        {
            SquadMembers.Remove(member);
        }

        public void RemoveMember(GNPC npc)
        {
            SquadMembers.RemoveAll(m => m.NPC == npc);
            if (Leader != null && Leader.NPC == npc) Leader = null;
        }

        public bool Contains(GNPC npc) => SquadMembers.Exists(m => m.NPC == npc);

        public int NumMembers => SquadMembers.Count;

        public int MaxMembers { get; set; }

        public bool IsFull => MaxMembers > 0 && SquadMembers.Count >= MaxMembers;

        public void SetLeader(Member member)
        {
            if (Leader != null)
            {
                int index = SquadMembers.IndexOf(Leader);
                if (index >= 0) SquadMembers.RemoveAt(index);
            }
            if (member != null && !SquadMembers.Exists(m => SameMember(m, member)))
                SquadMembers.Insert(0, member);
            Leader = member;
        }

        static bool SameMember(Member a, Member b) => a == b ||
            (a.Player != null && b.Player != null && a.Player == b.Player && a.NPC == null && b.NPC == null) ||
            (a.NPC != null && b.NPC != null && a.NPC == b.NPC);

        public void ClearSquad()
        {
            SquadMembers.Clear();
            AllSquads.Remove(this);
            Leader = null;
        }

        public void Leader_SquadDoAction(string action, string[] param)
        {
            // only if the leader is a player unfortunately.
            foreach (var member in SquadMembers.ToArray())
            {
                if (member.NPC != null)
                {
                    member.NPC.FollowCommand(action, param);
                }
            }
        }

        public Squad(SquadType type, Member leader)
        {
            Type = type;
            Leader = leader;
        }

        public static Squad CreateSquad(SquadType type, Member leader, List<Member> members = null)
        {
            // is there already a squad for this NpcClass
            for(int i = 0; i < AllSquads.Count; i++)
            {
                if (AllSquads[i].Type == type && AllSquads[i].Leader?.NPC != null && leader.NPC != null && AllSquads[i].Leader.NPC.NpcClass == leader.NPC.NpcClass)
                {
                    // there would be no reason to create a new squad if the leader is the same.
                    return AllSquads[i];
                }
            }

            Squad squad = new Squad(type, leader);
            if (leader != null) squad.AddMember(leader);
            if (members != null)
            {
                for(int i = 0; i < members.Count; i++)
                {
                    if (!squad.SquadMembers.Exists(m => SameMember(m, members[i])))
                        squad.AddMember(members[i]);
                }
            }
            AllSquads.Add(squad);
            return squad;
        }
    }
}
