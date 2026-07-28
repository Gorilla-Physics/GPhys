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
            public GNPC NPC; // if we ARE an NPC.
            public HEVSuit Player; // if we ARE a player. (we cant ever be a member.)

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

        public void SetLeader(Member member)
        {
            if (SquadMembers.Contains(member))
            {
                Leader = member;
            }
            else
            {
                throw new Exception("Member is not part of the squad.");
            }
        }

        public void ClearSquad()
        {
            SquadMembers.Clear();
            AllSquads.Remove(this);
            Leader = null;
        }

        public void Leader_SquadDoAction(string action, string[] param)
        {
            // only if the leader is a player unfortunately.
            for (int i = 0; i < SquadMembers.Count; i++)
            {
                if(SquadMembers[i].NPC != null)
                {
                    SquadMembers[i].NPC.FollowCommand(action, param);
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
            // first, check if theres already a similar squad with similar GNPC.NpcClass
            for(int i = 0; i < AllSquads.Count; i++)
            {
                if (AllSquads[i].Type == type && AllSquads[i].Leader.NPC != null && leader.NPC != null && AllSquads[i].Leader.NPC.NpcClass == leader.NPC.NpcClass)
                {
                    // if the leader is the same, return the existing squad.
                    // there would be no reason to create a new squad if the leader is the same.
                    return AllSquads[i];
                }
            }

            Squad squad = new Squad(type, leader);
            if (members != null)
            {
                for(int i = 0; i < members.Count; i++)
                {
                    squad.AddMember(members[i]);
                }
            }
            AllSquads.Add(squad);
            return squad;
        }
    }
}
