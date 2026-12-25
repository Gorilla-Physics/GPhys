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
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        public Hassasin SpawnHassasin(Vector3 position, Quaternion rotation)
        {
            if (hassasinPrefab == null) return null;
            var instance = Instantiate(hassasinPrefab, position, rotation);
            var assassin = instance.AddComponent<Hassasin>();
            createdObjects.Add(instance);
            return assassin;
        }

        public GNPC SpawnHumanGrunt(Vector3 position, Quaternion rotation)
        {
            float roll = UnityEngine.Random.value;
            var weapons = roll < .2f ? HGrunt.Loadout.Shotgun :
                roll < .32f ? HGrunt.Loadout.GrenadeLauncher : HGrunt.Loadout.Mp5;
            return SpawnHumanGrunt(position, rotation, weapons);
        }

        public HGrunt SpawnDeadHumanGrunt(Vector3 position, Quaternion rotation, HGrunt.CorpsePose pose,
            bool commander = false, bool hasWeapon = true)
        {
            if (hGruntPrefab == null) return null;
            var corpse = Instantiate(hGruntPrefab, position, rotation);
            var grunt = corpse.AddComponent<HGrunt>();
            grunt.InitialCorpse = pose;
            grunt.Commander = commander;
            grunt.CorpseHasWeapon = hasWeapon;
            createdObjects.Add(corpse);
            return grunt;
        }

        public GNPC SpawnHumanGrunt(Vector3 position, Quaternion rotation, HGrunt.Loadout weapons)
        {
            if (hGruntPrefab != null)
            {
                var grunt = Instantiate(hGruntPrefab, position, rotation);
                var ai = grunt.AddComponent<HGrunt>();
                ai.Weapons = weapons;
                createdObjects.Add(grunt);
                return ai;
            }
            if (humanGruntPrefab == null)
            {
                Log.Error("Human Grunt prefab is null. Cannot spawn Human Grunt.");
                return null;
            }
            GameObject humanGrunt = Instantiate(humanGruntPrefab, position, rotation);
            if (humanGrunt == null)
            {
                Log.Error("Failed to instantiate Human Grunt.");
                return null;
            }
            HumanGrunt humanGruntAI = humanGrunt.AddComponent<HumanGrunt>();
            humanGruntAI.idleQuestions =
                HumanGrunt.IdleQuestions != null
                    ? (AudioClip[])HumanGrunt.IdleQuestions.Clone()
                    : new AudioClip[0];

            humanGruntAI.idleAnswers =
                HumanGrunt.IdleAnswers != null
                    ? (AudioClip[])HumanGrunt.IdleAnswers.Clone()
                    : new AudioClip[0];

            humanGruntAI.checkInSounds =
                HumanGrunt.CheckInSounds != null
                    ? (AudioClip[])HumanGrunt.CheckInSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.clearSounds =
                HumanGrunt.ClearSounds != null
                    ? (AudioClip[])HumanGrunt.ClearSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.playerSpottedSounds =
                HumanGrunt.PlayerSpottedSounds != null
                    ? (AudioClip[])HumanGrunt.PlayerSpottedSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.alienSpottedSounds =
                HumanGrunt.AlienSpottedSounds != null
                    ? (AudioClip[])HumanGrunt.AlienSpottedSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.chargingSounds =
                HumanGrunt.ChargingSounds != null
                    ? (AudioClip[])HumanGrunt.ChargingSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.tauntSounds =
                HumanGrunt.TauntSounds != null
                    ? (AudioClip[])HumanGrunt.TauntSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.coverSounds =
                HumanGrunt.CoverSounds != null
                    ? (AudioClip[])HumanGrunt.CoverSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.grenadeThrowSounds =
                HumanGrunt.GrenadeThrowSounds != null
                    ? (AudioClip[])HumanGrunt.GrenadeThrowSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.grenadeWarningSounds =
                HumanGrunt.GrenadeWarningSounds != null
                    ? (AudioClip[])HumanGrunt.GrenadeWarningSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.shootSounds =
                humanGruntshootSounds != null
                    ? (AudioClip[])humanGruntshootSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.reloadSounds =
                humanGruntreloadSounds != null
                    ? (AudioClip[])humanGruntreloadSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.painSounds =
                HumanGrunt.PainSounds != null
                    ? (AudioClip[])HumanGrunt.PainSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.deathSounds =
                HumanGrunt.DeathSounds != null
                    ? (AudioClip[])HumanGrunt.DeathSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.footstepSounds =
                humanGruntfootstepSounds != null
                    ? (AudioClip[])humanGruntfootstepSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.grenadePrefab = GrenadePrefab;
            createdObjects.Add(humanGrunt);
            return humanGruntAI;
        }

        public GNPC SpawnScientist(Vector3 position, Quaternion rotation)
        {
            return SpawnScientist(position, rotation, false);
        }

        public Scientist SpawnScientist(Vector3 position, Quaternion rotation, bool seated, Scientist.CorpsePose? corpse = null)
        {
            if (ScientistPrefab == null)
            {
                Log.Error("Scientist prefab is null. Cannot spawn Scientist.");
                return null;
            }
            GameObject scientist = Instantiate(ScientistPrefab, position, rotation);
            if (scientist == null)
            {
                Log.Error("Failed to instantiate Scientist.");
                return null;
            }
            Scientist ai = scientist.AddComponent<Scientist>();
            ai.Seated = seated;
            ai.InitialCorpse = corpse;
            ai.idleSounds = Scientist.IdleSounds;
            ai.painSounds = Scientist.PainSounds;
            ai.deathSounds = Scientist.DeathSounds;
            ai.healSounds = Scientist.HealSounds;
            ai.panicSounds = Scientist.PanicSounds;
            ai.staySounds = Scientist.StaySounds;
            ai.followSounds = Scientist.FollowSounds;

            createdObjects.Add(scientist);
            return ai;
        }

        public GNPC SpawnBarneyCalhoun(Vector3 position, Quaternion rotation) => SpawnBarney(position, rotation);

        public Barney SpawnBarney(Vector3 position, Quaternion rotation, Barney.CorpsePose? pose = null)
        {
            if (BarneyCalhounPrefab == null)
            {
                Log.Error("Barney Calhoun prefab is null. Cannot spawn Barney Calhoun.");
                return null;
            }
            GameObject barney = Instantiate(BarneyCalhounPrefab, position, rotation);
            if (barney == null)
            {
                Log.Error("Failed to instantiate Barney Calhoun.");
                return null;
            }
            Barney ai = barney.AddComponent<Barney>();
            ai.InitialCorpse = pose;

            createdObjects.Add(barney);
            return ai;
        }

        static readonly System.Collections.Generic.Dictionary<string, GameObject> citizenTemplates = new System.Collections.Generic.Dictionary<string, GameObject>();

        internal GameObject CitizenTemplate(string name)
        {
            if (citizenTemplates.TryGetValue(name, out var template) && template) return template;
            template = new GameObject(name);
            template.SetActive(false);
            DontDestroyOnLoad(template);
            citizenTemplates[name] = template;
            return template;
        }

        public Citizen SpawnCitizen(Vector3 position, Quaternion rotation, Citizen.CitizenType type = Citizen.CitizenType.Default,
            bool medic = false, bool ammoResupplier = false, GPlayerCompanion.WeaponKind weapon = GPlayerCompanion.WeaponKind.None,
            string templateName = "Citizen_P")
        {
            var obj = new GameObject(templateName + "(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<Citizen>();
            ai.Type = type;
            ai.Medic = medic;
            ai.AmmoResupplier = ammoResupplier;
            ai.StartWeapon = weapon;
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject BarneyCalhounTemplate() => CitizenTemplate("BarneyCalhounNpc_P");

        public BarneyCalhoun SpawnBarneyCalhounNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("BarneyCalhounNpc_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<BarneyCalhoun>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject AlyxVanceTemplate() => CitizenTemplate("AlyxVance_P");

        public AlyxVance SpawnAlyxVanceNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("AlyxVance_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<AlyxVance>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject EliVanceTemplate() => CitizenTemplate("EliVance_P");

        public EliVance SpawnEliVanceNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("EliVance_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<EliVance>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject IsaacKleinerTemplate() => CitizenTemplate("IsaacKleiner_P");

        public IsaacKleiner SpawnIsaacKleinerNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("IsaacKleiner_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<IsaacKleiner>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject JudithMossmanTemplate() => CitizenTemplate("JudithMossman_P");

        public JudithMossman SpawnJudithMossmanNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("JudithMossman_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<JudithMossman>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject WallaceBreenTemplate() => CitizenTemplate("WallaceBreen_P");

        public WallaceBreen SpawnWallaceBreenNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("WallaceBreen_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<WallaceBreen>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject GManTemplate() => CitizenTemplate("GMan_P");

        public GMan SpawnGManNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("GMan_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<GMan>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject ArneMagnussonTemplate() => CitizenTemplate("ArneMagnusson_P");

        public ArneMagnusson SpawnArneMagnussonNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("ArneMagnusson_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<ArneMagnusson>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject OdessaCubbageTemplate() => CitizenTemplate("OdessaCubbage_P");

        public OdessaCubbage SpawnOdessaCubbageNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("OdessaCubbage_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<OdessaCubbage>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject MonkTemplate() => CitizenTemplate("Monk_P");

        public Monk SpawnMonkNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("Monk_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<Monk>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject CrowTemplate() => CitizenTemplate("Crow_P");

        public Crow SpawnCrowNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("Crow_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<Crow>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject PigeonTemplate() => CitizenTemplate("Pigeon_P");

        public Pigeon SpawnPigeonNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("Pigeon_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<Pigeon>();
            createdObjects.Add(obj);
            return ai;
        }

        internal GameObject SeagullTemplate() => CitizenTemplate("Seagull_P");

        public Seagull SpawnSeagullNpc(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("Seagull_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<Seagull>();
            createdObjects.Add(obj);
            return ai;
        }

        public Citizen SpawnRebel(Vector3 position, Quaternion rotation)
        {
            float roll = UnityEngine.Random.value;
            var ai = SpawnCitizen(position, rotation, Citizen.CitizenType.Rebel, weapon: roll < .6f ? GPlayerCompanion.WeaponKind.Smg1 :
                roll < .8f ? GPlayerCompanion.WeaponKind.Ar2 : roll < .9f ? GPlayerCompanion.WeaponKind.Pistol :
                GPlayerCompanion.WeaponKind.Rpg, templateName: "CitizenRebel_P");
            ai.Bloody = UnityEngine.Random.value < .15f;
            ai.StartGrenades = UnityEngine.Random.value < .5f ? 1 : 0;
            return ai;
        }

        public Citizen SpawnMedic(Vector3 position, Quaternion rotation) =>
            SpawnCitizen(position, rotation, Citizen.CitizenType.Rebel, medic: true,
                weapon: UnityEngine.Random.value < .6f ? GPlayerCompanion.WeaponKind.Smg1 : GPlayerCompanion.WeaponKind.Pistol,
                templateName: "CitizenMedic_P");

        public Citizen SpawnRefugee(Vector3 position, Quaternion rotation) =>
            SpawnCitizen(position, rotation, Citizen.CitizenType.Refugee, templateName: "CitizenRefugee_P");

        public Citizen SpawnDowntrodden(Vector3 position, Quaternion rotation) =>
            SpawnCitizen(position, rotation, Citizen.CitizenType.Downtrodden, templateName: "Citizen_P");

        public GNPC SpawnAlienGrunt(Vector3 position, Quaternion rotation)
        {
            if (aGruntPrefab == null)
                return SpawnClassicAlienGrunt(position, rotation);

            GameObject grunt = Instantiate(aGruntPrefab, position, rotation);
            var ai = grunt.AddComponent<AGrunt>();
            createdObjects.Add(grunt);
            return ai;
        }

        internal GNPC SpawnClassicAlienGrunt(Vector3 position, Quaternion rotation)
        {
            if (AlienGruntPrefab == null)
            {
                Log.Error("Alien Grunt prefab is null. Cannot spawn Alien Grunt.");
                return null;
            }

            GameObject alienGrunt = Instantiate(AlienGruntPrefab, position, rotation);
            if (alienGrunt == null)
            {
                Log.Error("Failed to instantiate Alien Grunt.");
                return null;
            }

            AlienGrunt ai = alienGrunt.AddComponent<AlienGrunt>();

            ai.idleSounds =
                AlienGrunt.IdleSounds != null
                    ? (AudioClip[])AlienGrunt.IdleSounds.Clone()
                    : new AudioClip[0];
            ai.alertSounds =
                AlienGrunt.AlertSounds != null
                    ? (AudioClip[])AlienGrunt.AlertSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                AlienGrunt.AttackSounds != null
                    ? (AudioClip[])AlienGrunt.AttackSounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                AlienGrunt.PainSounds != null
                    ? (AudioClip[])AlienGrunt.PainSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                AlienGrunt.DeathSounds != null
                    ? (AudioClip[])AlienGrunt.DeathSounds.Clone()
                    : new AudioClip[0];
            ai.attackHitSounds =
                AlienGrunt.AttackHitSounds != null
                    ? (AudioClip[])AlienGrunt.AttackHitSounds.Clone()
                    : new AudioClip[0];
            ai.attackMissSounds =
                AlienGrunt.AttackMissSounds != null
                    ? (AudioClip[])AlienGrunt.AttackMissSounds.Clone()
                    : new AudioClip[0];
            ai.hornetFireSounds =
                AlienGrunt.HornetFireSounds != null
                    ? (AudioClip[])AlienGrunt.HornetFireSounds.Clone()
                    : new AudioClip[0];
            ai.footstepSounds =
                AlienGrunt.FootstepSounds != null
                    ? (AudioClip[])AlienGrunt.FootstepSounds.Clone()
                    : new AudioClip[0];

            // remember that we made this
            createdObjects.Add(alienGrunt);
            return ai;
        }
    }
}