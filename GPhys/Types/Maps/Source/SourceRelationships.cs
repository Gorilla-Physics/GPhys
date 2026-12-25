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

namespace GPhys.Types.Maps.Source
{
    internal enum AiClass
    {
        Antlion, Barnacle, Bullseye, Bullsquid, CitizenPassive, CitizenRebel, Combine, CombineGunship,
            CombineHunter, Conscript, EarthFauna, Flare, HackedRollermine, Headcrab, Houndeye, Manhack,
            Metropolice, Military, Missile, None, Player, PlayerAlly, PlayerAllyVital, Protosniper, Scanner,
            Stalker, Vortigaunt, Zombie
    }

    internal enum Attitude { Hate = 1, Fear, Like, Neutral }

    internal static class SourceRelationships
    {
        // hl2_gamerules.cpp, InitDefaultAIRelationships. omitted pairs are neutral in both games.
        private const int Count = (int)AiClass.Zombie + 1;
        private static readonly (Attitude Attitude, int Priority)[,] Defaults = new (Attitude, int)[Count, Count];

        internal static (Attitude Attitude, int Priority) Lookup(AiClass subject, AiClass target) =>
            Defaults[(int)subject, (int)target];

        static SourceRelationships()
        {
            for (int i = 0; i < Count; i++)
                for (int j = 0; j < Count; j++)
                    Defaults[i, j] = (Attitude.Neutral, 0);

            Set(AiClass.Antlion, Attitude.Hate, 0, AiClass.CitizenPassive, AiClass.CitizenRebel, AiClass.Combine,
                AiClass.CombineHunter, AiClass.Conscript, AiClass.HackedRollermine, AiClass.Headcrab,
                AiClass.Manhack, AiClass.Metropolice, AiClass.Military, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Protosniper, AiClass.Scanner, AiClass.Stalker,
                AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.Antlion, Attitude.Like, 0, AiClass.Antlion);
            Set(AiClass.Barnacle, Attitude.Fear, 0, AiClass.Manhack);
            Set(AiClass.Barnacle, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenPassive, AiClass.CitizenRebel,
                AiClass.Combine, AiClass.Conscript, AiClass.EarthFauna, AiClass.HackedRollermine,
                AiClass.Headcrab, AiClass.Metropolice, AiClass.Military, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Stalker, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.Barnacle, Attitude.Like, 0, AiClass.Barnacle);
            Set(AiClass.Bullsquid, Attitude.Fear, 0, AiClass.Barnacle, AiClass.Manhack);
            Set(AiClass.Bullsquid, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenPassive,
                AiClass.CitizenRebel, AiClass.Combine, AiClass.CombineHunter, AiClass.Conscript,
                AiClass.HackedRollermine, AiClass.Metropolice, AiClass.Military, AiClass.Player,
                AiClass.PlayerAlly, AiClass.PlayerAllyVital, AiClass.Stalker, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.Bullsquid, Attitude.Hate, 1, AiClass.Headcrab, AiClass.Houndeye);
            Set(AiClass.CitizenPassive, Attitude.Fear, 0, AiClass.Barnacle, AiClass.CombineHunter,
                AiClass.Headcrab, AiClass.Manhack, AiClass.Missile, AiClass.Zombie);
            Set(AiClass.CitizenPassive, Attitude.Hate, 0, AiClass.Antlion);
            Set(AiClass.CitizenPassive, Attitude.Like, 0, AiClass.Vortigaunt);
            Set(AiClass.CitizenRebel, Attitude.Fear, 0, AiClass.Barnacle, AiClass.Missile);
            Set(AiClass.CitizenRebel, Attitude.Hate, 0, AiClass.Antlion, AiClass.Combine, AiClass.CombineHunter,
                AiClass.Headcrab, AiClass.Manhack, AiClass.Metropolice, AiClass.Military, AiClass.Scanner,
                AiClass.Stalker, AiClass.Zombie);
            Set(AiClass.CitizenRebel, Attitude.Like, 0, AiClass.Vortigaunt);
            Set(AiClass.Combine, Attitude.Fear, 0, AiClass.Barnacle);
            Set(AiClass.Combine, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenRebel, AiClass.Conscript,
                AiClass.HackedRollermine, AiClass.Headcrab, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.Combine, Attitude.Like, 0, AiClass.Combine, AiClass.CombineGunship, AiClass.CombineHunter);
            Set(AiClass.CombineGunship, Attitude.Fear, 0, AiClass.Missile);
            Set(AiClass.CombineGunship, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenRebel,
                AiClass.Conscript, AiClass.HackedRollermine, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.CombineGunship, Attitude.Like, 0, AiClass.Combine, AiClass.CombineGunship,
                AiClass.CombineHunter);
            Set(AiClass.CombineHunter, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenPassive,
                AiClass.CitizenRebel, AiClass.Conscript, AiClass.HackedRollermine, AiClass.Headcrab,
                AiClass.Player, AiClass.PlayerAlly, AiClass.PlayerAllyVital, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.CombineHunter, Attitude.Like, 0, AiClass.Combine, AiClass.CombineGunship,
                AiClass.CombineHunter);
            Set(AiClass.Conscript, Attitude.Fear, 0, AiClass.Barnacle);
            Set(AiClass.Conscript, Attitude.Hate, 0, AiClass.Antlion, AiClass.Combine, AiClass.CombineHunter,
                AiClass.Headcrab, AiClass.Manhack, AiClass.Metropolice, AiClass.Military, AiClass.Scanner,
                AiClass.Stalker, AiClass.Zombie);
            Set(AiClass.EarthFauna, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenPassive,
                AiClass.CitizenRebel, AiClass.Combine, AiClass.CombineGunship, AiClass.CombineHunter,
                AiClass.Conscript, AiClass.Flare, AiClass.Headcrab, AiClass.Manhack, AiClass.Metropolice,
                AiClass.Military, AiClass.Missile, AiClass.None, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Protosniper, AiClass.Scanner, AiClass.Stalker,
                AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.HackedRollermine, Attitude.Hate, 0, AiClass.Antlion, AiClass.Combine, AiClass.EarthFauna,
                AiClass.Headcrab, AiClass.Metropolice, AiClass.Military, AiClass.Stalker);
            Set(AiClass.HackedRollermine, Attitude.Hate, 1, AiClass.Zombie);
            Set(AiClass.HackedRollermine, Attitude.Like, 0, AiClass.HackedRollermine, AiClass.Player,
                AiClass.PlayerAlly, AiClass.PlayerAllyVital, AiClass.Vortigaunt);
            Set(AiClass.Headcrab, Attitude.Fear, 0, AiClass.HackedRollermine);
            Set(AiClass.Headcrab, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenPassive, AiClass.CitizenRebel,
                AiClass.Combine, AiClass.Conscript, AiClass.Metropolice, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Vortigaunt);
            Set(AiClass.Houndeye, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenPassive, AiClass.CitizenRebel,
                AiClass.Combine, AiClass.CombineHunter, AiClass.Conscript, AiClass.HackedRollermine,
                AiClass.Metropolice, AiClass.Military, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Vortigaunt);
            Set(AiClass.Manhack, Attitude.Hate, -1, AiClass.Headcrab);
            Set(AiClass.Manhack, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenPassive, AiClass.CitizenRebel,
                AiClass.Conscript, AiClass.HackedRollermine, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.Metropolice, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenRebel, AiClass.Conscript,
                AiClass.HackedRollermine, AiClass.Headcrab, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.Military, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenRebel, AiClass.Conscript,
                AiClass.HackedRollermine, AiClass.Headcrab, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.Missile, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenRebel, AiClass.Conscript,
                AiClass.HackedRollermine, AiClass.Headcrab, AiClass.Player, AiClass.PlayerAlly,
                AiClass.PlayerAllyVital, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.Player, Attitude.Hate, 0, AiClass.Antlion, AiClass.Barnacle, AiClass.Bullseye,
                AiClass.Combine, AiClass.CombineGunship, AiClass.CombineHunter, AiClass.Headcrab, AiClass.Manhack,
                AiClass.Metropolice, AiClass.Military, AiClass.Protosniper, AiClass.Scanner, AiClass.Stalker,
                AiClass.Zombie);
            Set(AiClass.Player, Attitude.Like, 0, AiClass.CitizenPassive, AiClass.CitizenRebel,
                AiClass.HackedRollermine, AiClass.PlayerAlly, AiClass.PlayerAllyVital, AiClass.Vortigaunt);
            Set(AiClass.PlayerAlly, Attitude.Fear, 0, AiClass.Headcrab, AiClass.Protosniper);
            Set(AiClass.PlayerAlly, Attitude.Fear, 1, AiClass.Zombie);
            Set(AiClass.PlayerAlly, Attitude.Hate, 0, AiClass.Antlion, AiClass.Barnacle, AiClass.Combine,
                AiClass.CombineHunter, AiClass.Manhack, AiClass.Metropolice, AiClass.Military, AiClass.Scanner,
                AiClass.Stalker);
            Set(AiClass.PlayerAlly, Attitude.Like, 0, AiClass.HackedRollermine, AiClass.Player,
                AiClass.PlayerAlly, AiClass.PlayerAllyVital, AiClass.Vortigaunt);
            Set(AiClass.PlayerAllyVital, Attitude.Fear, 0, AiClass.CombineHunter, AiClass.Protosniper);
            Set(AiClass.PlayerAllyVital, Attitude.Hate, 0, AiClass.Antlion, AiClass.Barnacle, AiClass.Combine,
                AiClass.Headcrab, AiClass.Manhack, AiClass.Metropolice, AiClass.Military, AiClass.Scanner,
                AiClass.Stalker, AiClass.Zombie);
            Set(AiClass.PlayerAllyVital, Attitude.Like, 0, AiClass.HackedRollermine, AiClass.Player,
                AiClass.PlayerAlly, AiClass.PlayerAllyVital, AiClass.Vortigaunt);
            Set(AiClass.Protosniper, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenPassive,
                AiClass.CitizenRebel, AiClass.Conscript, AiClass.HackedRollermine, AiClass.Headcrab,
                AiClass.Player, AiClass.PlayerAlly, AiClass.PlayerAllyVital, AiClass.Vortigaunt, AiClass.Zombie);
            Set(AiClass.Protosniper, Attitude.Neutral, 5, AiClass.Missile);
            Set(AiClass.Scanner, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenRebel, AiClass.Conscript,
                AiClass.HackedRollermine, AiClass.Player, AiClass.PlayerAlly, AiClass.PlayerAllyVital,
                AiClass.Vortigaunt);
            Set(AiClass.Scanner, Attitude.Like, 0, AiClass.Combine, AiClass.CombineGunship, AiClass.CombineHunter,
                AiClass.Manhack, AiClass.Metropolice, AiClass.Military, AiClass.Protosniper, AiClass.Scanner,
                AiClass.Stalker);
            Set(AiClass.Stalker, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenRebel, AiClass.Conscript,
                AiClass.HackedRollermine, AiClass.Player, AiClass.PlayerAlly, AiClass.PlayerAllyVital,
                AiClass.Vortigaunt);
            Set(AiClass.Vortigaunt, Attitude.Fear, 0, AiClass.Barnacle);
            Set(AiClass.Vortigaunt, Attitude.Hate, 0, AiClass.Antlion, AiClass.Combine, AiClass.CombineHunter,
                AiClass.Headcrab, AiClass.Manhack, AiClass.Metropolice, AiClass.Military, AiClass.Scanner,
                AiClass.Stalker, AiClass.Zombie);
            Set(AiClass.Vortigaunt, Attitude.Like, 0, AiClass.CitizenPassive, AiClass.CitizenRebel,
                AiClass.HackedRollermine, AiClass.Player, AiClass.PlayerAlly, AiClass.PlayerAllyVital);
            Set(AiClass.Zombie, Attitude.Fear, 0, AiClass.Manhack, AiClass.Military);
            Set(AiClass.Zombie, Attitude.Hate, 0, AiClass.Antlion, AiClass.CitizenPassive, AiClass.CitizenRebel,
                AiClass.Combine, AiClass.CombineHunter, AiClass.Conscript, AiClass.HackedRollermine,
                AiClass.Metropolice, AiClass.Player, AiClass.PlayerAlly, AiClass.PlayerAllyVital,
                AiClass.Vortigaunt);

        }

        private static void Set(AiClass subject, Attitude attitude, int priority, params AiClass[] targets)
        {
            foreach (var target in targets) Defaults[(int)subject, (int)target] = (attitude, priority);
        }
    }
}
