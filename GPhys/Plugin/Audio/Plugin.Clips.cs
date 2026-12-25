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

using GPhys.Types;
using GPhys.Types.HEVModules;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        // 653 lines of LoadAsset. go get a snack
        public void LoadAudioClips()
        {
            try
            {
                LoadImpactSounds(ImpactSoundManager.Instance);
            }
            catch (Exception e)
            {
                Log.Error($"Failed to load impact sounds: {e}");
            }
            HitSFX[0] = LoadAsset<AudioClip>(
                "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026201"
            );
            HitSFX[1] = LoadAsset<AudioClip>(
                "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026202"
            );
            HitSFX[2] = LoadAsset<AudioClip>(
                "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026203"
            );
            HitSFX[3] = LoadAsset<AudioClip>(
                "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026204"
            );
            TeleportSound = LoadAsset<AudioClip>("beamstart14");
            PhysGunSFX[0] = LoadAsset<AudioClip>("hold_loop");
            PhysGunSFX[1] = LoadAsset<AudioClip>("physcannon_charge");
            PhysGunSFX[2] = LoadAsset<AudioClip>("physcannon_claws_close");
            PhysGunSFX[3] = LoadAsset<AudioClip>("physcannon_claws_open");
            PhysGunSFX[4] = LoadAsset<AudioClip>("physcannon_drop");
            PhysGunSFX[5] = LoadAsset<AudioClip>("physcannon_dryfire");
            PhysGunSFX[6] = LoadAsset<AudioClip>("physcannon_pickup");
            PhysGunSFX[7] = LoadAsset<AudioClip>("physcannon_tooheavy");
            PhysGunSFX[8] = LoadAsset<AudioClip>("superphys_hold_loop");
            PhysGunSFX[9] = LoadAsset<AudioClip>("superphys_launch1");
            PhysGunSFX[10] = LoadAsset<AudioClip>("superphys_launch2");
            PhysGunSFX[11] = LoadAsset<AudioClip>("superphys_launch3");
            PhysGunSFX[12] = LoadAsset<AudioClip>("superphys_launch4");
            PhysGunSFX[13] = LoadAsset<AudioClip>("superphys_small_zap1");
            PhysGunSFX[14] = LoadAsset<AudioClip>("superphys_small_zap2");
            PhysGunSFX[15] = LoadAsset<AudioClip>("superphys_small_zap3");
            PhysGunSFX[16] = LoadAsset<AudioClip>("superphys_small_zap4");
            PoisionScreams = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ph_scream1"),
                    LoadAsset<AudioClip>("ph_scream2"),
                    LoadAsset<AudioClip>("ph_scream3"),
            };
            poisionJunmps = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ph_jump1"),
                    LoadAsset<AudioClip>("ph_jump2"),
                    LoadAsset<AudioClip>("ph_jump3"),
            };

            ApachealertSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("apache_warn"),
    LoadAsset<AudioClip>("apache_damage_alarm"),
            };

            ApachedeathSounds = ApachealertSounds.Clone() as AudioClip[];

            AttackChopperchargeUp = LoadAsset<AudioClip>("aheli_charge_up");
            AttackChoppergunSound = LoadAsset<AudioClip>("aheli_weapon_fire_loop3");

            AttackChopperbombSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("aheli_mine_drop1"),
            LoadAsset<AudioClip>("aheli_megabomb_siren1")
            };

            AttackChopperalertSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("aheli_crash_alert2"),
            LoadAsset<AudioClip>("aheli_damaged_alarm1")
            };

            AttackChopperdeathSounds = new AudioClip[] { AttackChopperalertSounds[1] };

            // shooty noises
            STfireSounds = new AudioClip[] {
    LoadAsset<AudioClip>("shock_trooper_attack"),
    LoadAsset<AudioClip>("shock_fire")
};

            // grenade throwing noises
            STfireSounds = new AudioClip[] {
    LoadAsset<AudioClip>("shock_fire")
};
            MusicClips = new AudioClip[]
            {
                LoadAsset<AudioClip>("hl1_song11"), // 0
                LoadAsset<AudioClip>("CP Violation"), // 1
                LoadAsset<AudioClip>("Jungle Drums"), // 2
                LoadAsset<AudioClip>("Vortal Combat"), // 3
                LoadAsset<AudioClip>("Internal Conflict"), // 4
                LoadAsset<AudioClip>("Blast Pit 3"), // 5
                LoadAsset<AudioClip>("Transcendent"), // 6
                LoadAsset<AudioClip>("Credits Closing Theme"), // 7
                LoadAsset<AudioClip>("Cauterizer"), // 8
                LoadAsset<AudioClip>("Assets/BundledAssets/GPhys/Audio/Music/Alien.mp3"), // 9
                LoadAsset<AudioClip>("Resonance"), // 10
                LoadAsset<AudioClip>("Forget About Freeman"), // 11
                LoadAsset<AudioClip>("Ascension"), // 12
                LoadAsset<AudioClip>("We've Got Hostiles"), // 13
                LoadAsset<AudioClip>("Anomalous Materials"), // 14
                LoadAsset<AudioClip>("ShorterValve"), // 15
                LoadAsset<AudioClip>("Black Mesa Inbound"), // 16
                LoadAsset<AudioClip>("Diabolical Adrenaline Guitar"), // 17
                LoadAsset<AudioClip>("Entangled"), // 18
                LoadAsset<AudioClip>("fear_song"), // 19
                LoadAsset<AudioClip>("FM1 - Track 12"), // 20
                LoadAsset<AudioClip>("Mandeville"), // 21
                LoadAsset<AudioClip>("Metal Conflict"), // 22
                LoadAsset<AudioClip>("Military Precision"), // 23
                LoadAsset<AudioClip>("Nuclear Mission Jam"), // 24
                LoadAsset<AudioClip>("Office Complex"), // 25
                LoadAsset<AudioClip>("Power Up"), // 26
                LoadAsset<AudioClip>("Questionable Ethics"), // 27
                LoadAsset<AudioClip>("radio_channel13"), // 28
                LoadAsset<AudioClip>("ThePenisEek"), // 29
                LoadAsset<AudioClip>("Triage At Dawn"), // 30

                // remaining tracks
                LoadAsset<AudioClip>("Apprehension"), // 31
                LoadAsset<AudioClip>("Apprehension (Mesa Remix)"), // 32
                LoadAsset<AudioClip>("Ascension Reprise"), // 33
                LoadAsset<AudioClip>("Black Mesa Theme"), // 34
                LoadAsset<AudioClip>("Black Mesa Theme (Mesa Remix)"), // 35
                LoadAsset<AudioClip>("Blast Pit 1"), // 36
                LoadAsset<AudioClip>("Blast Pit 2"), // 37
                LoadAsset<AudioClip>("Blast Pit 2 (Mesa Remix)"), // 38
                LoadAsset<AudioClip>("Border Worlds"), // 39
                LoadAsset<AudioClip>("Catalyst"), // 40
                LoadAsset<AudioClip>("Convergence"), // 41
                LoadAsset<AudioClip>("Critical Mass"), // 42
                LoadAsset<AudioClip>("End Credits Part 1"), // 43
                LoadAsset<AudioClip>("End Credits Part 2"), // 44
                LoadAsset<AudioClip>("Event Horizon"), // 45
                LoadAsset<AudioClip>("Harbinger"), // 46
                LoadAsset<AudioClip>("Inbound Part 1"), // 47
                LoadAsset<AudioClip>("Inbound Part 2"), // 48
                LoadAsset<AudioClip>("Inbound Part 3"), // 49
                LoadAsset<AudioClip>("Interloper"), // 50
                LoadAsset<AudioClip>("Lair"), // 51
                LoadAsset<AudioClip>("Lambda Core"), // 52
                LoadAsset<AudioClip>("Limitless Potential"), // 53
                LoadAsset<AudioClip>("Mind Games"), // 54
                LoadAsset<AudioClip>("Nihilist"), // 55
                LoadAsset<AudioClip>("Office Complex (Mesa Remix)"), // 56
                LoadAsset<AudioClip>("On a Rail 1"), // 57
                LoadAsset<AudioClip>("On a Rail 2"), // 58
                LoadAsset<AudioClip>("Questionable Ethics 2"), // 59
                LoadAsset<AudioClip>("Residue Processing"), // 60
                LoadAsset<AudioClip>("Respite"), // 61
                LoadAsset<AudioClip>("Shadows Of Death"), // 62
                LoadAsset<AudioClip>("Surface Tension 1"), // 63
                LoadAsset<AudioClip>("Surface Tension 2"), // 64
                LoadAsset<AudioClip>("Surface Tension 3"), // 65
                LoadAsset<AudioClip>("Surface Tension 4"), // 66
                LoadAsset<AudioClip>("The Hunting"), // 67
                LoadAsset<AudioClip>("Unforeseen Consequences"), // 68
                LoadAsset<AudioClip>("Vortibrase"), // 69

                // sub folder
                LoadAsset<AudioClip>("096chase"), // 70
                LoadAsset<AudioClip>("096scream"), // 71
                LoadAsset<AudioClip>("106_theme"), // 72
                LoadAsset<AudioClip>("flat-8-bit-gaming-music-instrumental-211547"), // 73
                LoadAsset<AudioClip>("pixel-dreams-259187"), // 74

                // newly added tracks
                LoadAsset<AudioClip>("Adrenaline Horror"), // 75
                LoadAsset<AudioClip>("Alien Shock"), // 76
                LoadAsset<AudioClip>("Apprehension and Evasion"), // 77
                LoadAsset<AudioClip>("Apprehensive"), // 78
                LoadAsset<AudioClip>("Bass String"), // 79
                LoadAsset<AudioClip>("Biozeminade Fragment"), // 80
                LoadAsset<AudioClip>("Brane Scan"), // 81
                LoadAsset<AudioClip>("Broken Symmetry"), // 82
                LoadAsset<AudioClip>("Calabi-Yau Model"), // 83
                LoadAsset<AudioClip>("Cavern Ambience"), // 84
                LoadAsset<AudioClip>("Combine Harvester"), // 85
                LoadAsset<AudioClip>("Dark Energy"), // 86
                LoadAsset<AudioClip>("Dark Piano Short"), // 87
                LoadAsset<AudioClip>("Dimensionless Deepness"), // 88
                LoadAsset<AudioClip>("Dirac Shore"), // 89
                LoadAsset<AudioClip>("Drums & Riffs"), // 90
                LoadAsset<AudioClip>("Echoes of a Resonance Cascade"), // 91
                LoadAsset<AudioClip>("Electric Guitar Ambience"), // 92
                LoadAsset<AudioClip>("Escape Array"), // 93
                LoadAsset<AudioClip>("Hard Fought"), // 94
                LoadAsset<AudioClip>("Hard Technology Rock"), // 95
                LoadAsset<AudioClip>("Hazardous Environments"), // 96
                LoadAsset<AudioClip>("Headhumper"), // 97
                LoadAsset<AudioClip>("Hunter Down"), // 98
                LoadAsset<AudioClip>("Hurricane Strings"), // 99
                LoadAsset<AudioClip>("Kaon"), // 100
                LoadAsset<AudioClip>("Klaxon Beat"), // 101
                LoadAsset<AudioClip>("Lab Practicum"), // 102
                LoadAsset<AudioClip>("LG Orbifold"), // 103
                LoadAsset<AudioClip>("Miscount Detected"), // 104
                LoadAsset<AudioClip>("Negative Pressure"), // 105
                LoadAsset<AudioClip>("Nepal Monastery"), // 106
                LoadAsset<AudioClip>("Neutrino Trap"), // 107
                LoadAsset<AudioClip>("Nova Prospekt"), // 108
                LoadAsset<AudioClip>("Our Resurrected Teleport"), // 109
                LoadAsset<AudioClip>("Particle Ghost"), // 110
                LoadAsset<AudioClip>("Probably Not A Problem"), // 111
                LoadAsset<AudioClip>("Pulse Phase"), // 112
                LoadAsset<AudioClip>("Ravenholm Reprise"), // 113
                LoadAsset<AudioClip>("Requiem for Ravenholm"), // 114
                LoadAsset<AudioClip>("Scared Confused Short"), // 115
                LoadAsset<AudioClip>("Shadows Fore and Aft"), // 116
                LoadAsset<AudioClip>("Sharp Fear Short"), // 117
                LoadAsset<AudioClip>("Singularity"), // 118
                LoadAsset<AudioClip>("Sirens In The Distance"), // 119
                LoadAsset<AudioClip>("Slow Light"), // 120
                LoadAsset<AudioClip>("Something Secret Steers Us"), // 121
                LoadAsset<AudioClip>("Space Ocean"), // 122
                LoadAsset<AudioClip>("Steam In The Pipes"), // 123
                LoadAsset<AudioClip>("Suppression Field"), // 124
                LoadAsset<AudioClip>("Tau-"), // 125
                LoadAsset<AudioClip>("The Innsbruck Experiment"), // 126
                LoadAsset<AudioClip>("Threatening Short"), // 127
                LoadAsset<AudioClip>("Tracking Device"), // 128
                LoadAsset<AudioClip>("Traveling Through Limbo"), // 129
                LoadAsset<AudioClip>("Triple Entanglement"), // 130
                LoadAsset<AudioClip>("Vague Voices"), // 131
                LoadAsset<AudioClip>("Valve Theme [Extended]"), // 132
                LoadAsset<AudioClip>("Xen Relay"), // 133
                LoadAsset<AudioClip>("You're Not Supposed to Be Here"), // 134
                LoadAsset<AudioClip>("Zero Point Energy Field"), // 135
                LoadAsset<AudioClip>("420j-weed"), // 136
                LoadAsset<AudioClip>("Triumph"), // 137
                LoadAsset<AudioClip>("Gravity Grenade Conflict"), // 138
                LoadAsset<AudioClip>("Gravity Perforation Detail"), // 139
                LoadAsset<AudioClip>("Abandoned In Place"), // 140
                LoadAsset<AudioClip>("Combine Advisory"), // 141
                LoadAsset<AudioClip>("Dark Interval"), // 142
                LoadAsset<AudioClip>("Darkness at Noon"), // 143
                LoadAsset<AudioClip>("Decay Mode"), // 144
                LoadAsset<AudioClip>("Disrupted Original"), // 145
                LoadAsset<AudioClip>("Eine Kleiner Elevatormuzik"), // 146
                LoadAsset<AudioClip>("Eon Trap"), // 147
                LoadAsset<AudioClip>("Extinction Event Horizon"), // 148
                LoadAsset<AudioClip>("Guard Down"), // 149
                LoadAsset<AudioClip>("Hunting Party"), // 150
                LoadAsset<AudioClip>("Infraradiant"), // 151
                LoadAsset<AudioClip>("Inhuman Frequency"), // 152
                LoadAsset<AudioClip>("Landmass"),// 153
                LoadAsset<AudioClip>("Last Legs"), // 154
                LoadAsset<AudioClip>("Melition"), // 155
                LoadAsset<AudioClip>("Nectarium"), // 156
                LoadAsset<AudioClip>("No One Rides For Free"), // 157
                LoadAsset<AudioClip>("Penultimatum"), // 158
                LoadAsset<AudioClip>("Sector Sweep"), // 159
                LoadAsset<AudioClip>("Self Destruction"), // 160
                LoadAsset<AudioClip>("Shuulathoi"), // 161
                LoadAsset<AudioClip>("What Kind Of Hospital Is This"), // 162
                LoadAsset<AudioClip>("Broken Stones"), // 163
                LoadAsset<AudioClip>("Combat Knife"), // 164
                LoadAsset<AudioClip>("Danger Rises"), // 165
                LoadAsset<AudioClip>("Fee Figh Foe Fum"), // 166
                LoadAsset<AudioClip>("Maze"), // 167
                LoadAsset<AudioClip>("Monoterian Suspense"), // 168
                LoadAsset<AudioClip>("Open The Valve"), // 169
                LoadAsset<AudioClip>("Planet"), // 170
                LoadAsset<AudioClip>("Prospero01"), // 171
                LoadAsset<AudioClip>("Prospero02"), // 172
                LoadAsset<AudioClip>("Race From Doom"), // 173
                LoadAsset<AudioClip>("Scientific Proof"), // 174
                LoadAsset<AudioClip>("Spooky Monastery"), // 175
                LoadAsset<AudioClip>("The Geneworm"), // 176
                LoadAsset<AudioClip>("The Pitdrone"), // 177
                LoadAsset<AudioClip>("Ticking TimeBomb"), // 178
                LoadAsset<AudioClip>("Traveling To Limbo"), // 179
                LoadAsset<AudioClip>("Wastes Of Limbo"), // 180
                LoadAsset<AudioClip>("Welcome To City 17"), // 181
                LoadAsset<AudioClip>("Striderization") // 182
            };

            ControlSphereattackSounds = new AudioClip[]
            {
            };

            ControlSpheredeathSounds = new AudioClip[]
            {
            };

            drip3 = LoadAsset<AudioClip>("drip3");

            AttackChopperCommentary = LoadAsset<AudioClip>("AttackChopperCommentary");
            DropshipCommentary = LoadAsset<AudioClip>("DropshipCommentry");
            GunshipCommentary = LoadAsset<AudioClip>("GunshipCommentary");
            HeadcrabCommentary = LoadAsset<AudioClip>("HeadcrabCommentary");
            HeadcrabCanisterCommentary = LoadAsset<AudioClip>("HeadcrabCanister");
            HoundeyeCommentary = LoadAsset<AudioClip>("HoundeyeCommentary");

            PistolshootSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("pistol_fire2"),
            };
            PistolreloadSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("pistol_reload1"),
            };

            humanGruntshootSounds = new AudioClip[]
            {
                // TODO there are no hg_shoot## clips, someone go find them
            };

            humanGruntreloadSounds = new AudioClip[]
            {
                // TODO same for hg_reload##
            };

            humanGruntfootstepSounds = new AudioClip[]
            {
                // TODO and hg_footstep##. bro is silent
            };

            gunship_belly_chargeUp = LoadAsset<AudioClip>("gs_charging");
            gunship_belly_attack = LoadAsset<AudioClip>("gs_fire");

            GenewormalertSounds = new AudioClip[]
            {
            };

            scp096Sounds[0] = LoadAsset<AudioClip>("SCP-096 Ambience");
            scp096Sounds[1] = LoadAsset<AudioClip>("SCP-096 096_2 Edit");
            scp096Sounds[2] = LoadAsset<AudioClip>("096chase");

            scp173Sounds[0] = LoadAsset<AudioClip>("NeckSnap1");
            scp173Sounds[1] = LoadAsset<AudioClip>("NeckSnap2");
            scp173Sounds[2] = LoadAsset<AudioClip>("NeckSnap3");
            scp173Sounds[3] = LoadAsset<AudioClip>("NeckSnap4");
            scp173Sounds[4] = LoadAsset<AudioClip>("NeckSnap5");

            horrorSFX[0] = LoadAsset<AudioClip>("Horror0");
            horrorSFX[1] = LoadAsset<AudioClip>("Horror1");
            horrorSFX[2] = LoadAsset<AudioClip>("Horror2");
            horrorSFX[3] = LoadAsset<AudioClip>("Horror3");
            horrorSFX[4] = LoadAsset<AudioClip>("Horror4");
            horrorSFX[5] = LoadAsset<AudioClip>("Horror5");
            horrorSFX[6] = LoadAsset<AudioClip>("Horror6");
            horrorSFX[7] = LoadAsset<AudioClip>("Horror7");
            horrorSFX[8] = LoadAsset<AudioClip>("Horror8");
            horrorSFX[9] = LoadAsset<AudioClip>("Horror9");
            horrorSFX[10] = LoadAsset<AudioClip>("Horror10");
            horrorSFX[11] = LoadAsset<AudioClip>("Horror11");
            horrorSFX[12] = LoadAsset<AudioClip>("Horror12");
            horrorSFX[13] = LoadAsset<AudioClip>("Horror13");
            horrorSFX[14] = LoadAsset<AudioClip>("Horror14");
            horrorSFX[15] = LoadAsset<AudioClip>("Horror15");
            horrorSFX[16] = LoadAsset<AudioClip>("Horror16");
            horrorSFX[17] = LoadAsset<AudioClip>("Horror17");
            horrorSFX[18] = LoadAsset<AudioClip>("horror18");
            horrorSFX[19] = LoadAsset<AudioClip>("horror19");
            horrorSFX[20] = LoadAsset<AudioClip>("horror20");
            RollerMineshockSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("rm_rmine_explode_shock1"),
            };
            RollerMinehurtSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("rm_rmine_tossed1"),
            };
            RollerMineexplosionSounds = new AudioClip[] { RollerMineshockSounds[0] };
            RollerMineheldSound = RollerMinehurtSounds[0];

            RocketLauncherSounds[0] = LoadAsset<AudioClip>("rocketfire1");
            CumLauncherSounds[0] = LoadAsset<AudioClip>("cumlaunch");

            Stasis_Freeze = LoadAsset<AudioClip>("statiscan_freeze");
            Stasis_Unfreeze = LoadAsset<AudioClip>("statiscan_unfreeze");
            Stasis_Grab = LoadAsset<AudioClip>("statiscan_grab");
            MantaAttackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("mantis_shoot"),
            };
            MantaDeathSounds = new AudioClip[] { MantaAttackSounds[0] };

            TauCannonchargeSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tau_gauss_spinup"),
            };
            TauCannonfireSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tau_single"),
                    LoadAsset<AudioClip>("tau_single01"),
                    LoadAsset<AudioClip>("tau_single02"),
                    LoadAsset<AudioClip>("tau_single2"),
                    LoadAsset<AudioClip>("tau_single03"),
            };

            TauCannonaftershockSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tau_gauss_undercharge"),
            };
            TauCannonoverchargeSound = LoadAsset<AudioClip>(
                "tau_gauss_overcharged"
            );
            TauCannonspinUpSound = TauCannonchargeSounds[0];

            List<AudioClip> clips = new List<AudioClip>();

            string[] names =
            {
    "fcitadel_10sectosingularity",
    "fcitadel_15sectosingularity",
    "fcitadel_1minutetosingularity",
    "fcitadel_2minutestosingularity",
    "fcitadel_30sectosingularity",
    "fcitadel_3minutestosingularity",
    "fcitadel_45sectosingularity",
    "fcitadel_confiscating",
    "fcitadel_confiscationfailure",
    "fcitadel_deploy",
    "fcitadel_transportsequence",
    "fprison_airwatchdispatched",
    "fprison_contactlostlandsea",
    "fprison_containexogens",
    "fprison_deployinb4",
    "fprison_deservicepoliticalconscripts",
    "fprison_detectionsystemsout",
    "fprison_dropforcesixandeight",
    "fprison_exogenbreach",
    "fprison_freemanlocated",
    "fprison_interfacebypass",
    "fprison_missionfailurereminder",
    "fprison_nonstandardexogen",
    "fprison_perimeterrestrictors",
    "fprison_restrictorsdisengaged",
    "f_anticivil1_5_spkr",
    "f_anticivilevidence_3_spkr",
    "f_capitalmalcompliance_spkr",
    "f_ceaseevasionlevelfive_spkr",
    "f_confirmcivilstatus_1_spkr",
    "f_evasionbehavior_2_spkr",
    "f_innactionisconspiracy_spkr",
    "f_localunrest_spkr",
    "f_protectionresponse_1_spkr",
    "f_protectionresponse_4_spkr",
    "f_protectionresponse_5_spkr",
    "f_rationunitsdeduct_3_spkr",
    "f_sociolevel1_4_spkr",
    "f_trainstation_assemble_spkr",
    "f_trainstation_assumepositions_spkr",
    "f_trainstation_cooperation_spkr",
    "f_trainstation_inform_spkr",
    "f_trainstation_offworldrelocation_spkr",
    "f_unrestprocedure1_spkr"
};

            foreach (string n in names)
            {
                AudioClip clip = LoadAsset<AudioClip>(n);
                if (clip == null)
                    continue;

                clips.Add(clip);
                Overwatch.Instance.soundEffects.Add(n, clip);
            }

            #region Barney Sounds
            string[] clipNames =
            {
                    "btfagget_workingonstuff",
                    "btfagget_whatsgoingon",
                    "btfagget_youeverseen",
                    "btfagget_thinking",
                    "btfagget_targetpractice",
                    "btfagget_survive",
                    "btfagget_getanyworse",
                };

            BC_idleTalkSounds = clipNames
                .Select(name => LoadAsset<AudioClip>(name))
                .ToArray();

            #endregion Barney Sounds

            HEVSuit hevSuit = FindObjectOfType<HEVSuit>();
            if (hevSuit == null)
                hevSuit = new GameObject("H.E.V MARK 4").AddComponent<HEVSuit>();

            var hevVoice = new GameObject("HEV Voice");
            hevVoice.transform.SetParent(hevSuit.transform, false);
            hevSuit.soundPlayer = hevVoice.AddComponent<AudioSource>();
            hevSuit.soundPlayer.outputAudioMixerGroup = mainMixer.FindMatchingGroups("HEV")[0];

            var hevFeet = new GameObject("HEV Footsteps");
            hevFeet.transform.SetParent(hevSuit.transform, false);
            hevSuit.footstepPlayer = hevFeet.AddComponent<AudioSource>();
            hevSuit.footstepPlayer.outputAudioMixerGroup = mainMixer.FindMatchingGroups("HEV")[0];

            hevSuit.GeigerSource = hevSuit.gameObject.AddEmitter();
            hevSuit.GeigerSource.outputAudioMixerGroup = mainMixer.FindMatchingGroups("HEV")[0];
            hevSuit.GeigerClipsLow = new AudioClip[]
            {
                    LoadAsset<AudioClip>("geiger1"),
                    LoadAsset<AudioClip>("geiger2"),
            };
            hevSuit.GeigerClipsHigh = new AudioClip[]
            {
                    LoadAsset<AudioClip>("geiger3"),
                    LoadAsset<AudioClip>("geiger4"),
            };

            string[] allHEVAssetNames = AssetBundle.GetAllAssetNames();
            int assetHEVCount = allHEVAssetNames.Length;

            for (int i = 0; i < assetHEVCount; i++)
            {
                string assetPath = allHEVAssetNames[i];

                int startIndex = assetPath.LastIndexOf('/') + 1;
                int extIndex = assetPath.LastIndexOf('.');
                if (extIndex <= startIndex)
                    continue;

                string fileName = assetPath.Substring(startIndex, extIndex - startIndex);

                if (
                    fileName.Length > 4
                    && fileName[0] == 'h'
                    && fileName[1] == 'e'
                    && fileName[2] == 'v'
                    && fileName[3] == '_'
                )
                {
                    AudioClip clip = LoadAsset<AudioClip>(assetPath);
                    string key = fileName.Substring(4);
                    hevSuit.soundEffects[key] = clip;
                    hevSuit.captionTokens[clip] = key;
                }
            }
            displacerCannonObject = LoadAsset<GameObject>("Displacer_P");
            displacerCannonProjectilePrefab = LoadAsset<GameObject>("DisplacerShot_P");
            displacerCannonBoomPrefab = LoadAsset<GameObject>("DisplacerCumshot_P");
            displacerCannonAudioClips.Add("displacer_self", LoadAsset<AudioClip>("displacer_self"));
            displacerCannonAudioClips.Add("displacer_spin", LoadAsset<AudioClip>("displacer_spin"));

            for (int i = 0; i < assetHEVCount; i++)
            {
                string assetPath = allHEVAssetNames[i];

                int startIndex = assetPath.LastIndexOf('/') + 1;
                int extIndex = assetPath.LastIndexOf('.');
                if (extIndex <= startIndex)
                    continue;

                string fileName = assetPath.Substring(startIndex, extIndex - startIndex);

                if (
                    fileName.Length > 7
                    && fileName[0] == 'j'
                    && fileName[1] == 'u'
                    && fileName[2] == 'm'
                    && fileName[3] == 'p'
                    && fileName[4] == 'm'
                    && fileName[5] == 'o'
                    && fileName[6] == 'd'
                    && fileName[7] == '_'
                )
                {
                    AudioClip clip = LoadAsset<AudioClip>(assetPath);
                    string key = fileName.Substring(8);
                    HEVLongJumpModule.jumpSounds.Add(
                        new HEVLongJumpModule.JumpModSound(clip, key)
                    );
                }
            }

            for (int i = 0; i < assetHEVCount; i++)
            {
                string assetPath = allHEVAssetNames[i];

                int startIndex = assetPath.LastIndexOf('/') + 1;
                int extIndex = assetPath.LastIndexOf('.');
                if (extIndex <= startIndex)
                    continue;

                string fileName = assetPath.Substring(startIndex, extIndex - startIndex);

                if (
                    fileName.Length > 6
                    && fileName[0] == 'b'
                    && fileName[1] == 'o'
                    && fileName[2] == 'o'
                    && fileName[3] == 't'
                    && fileName[4] == 'u'
                    && fileName[5] == 'p'
                    && fileName[6] == '_'
                )
                {
                    AudioClip clip = LoadAsset<AudioClip>(assetPath);
                    string key = fileName.Substring(7);
                    HEVLongJumpModule.jumpSounds.Add(
                        new HEVLongJumpModule.JumpModSound(clip, key)
                    );
                }
            }

            var bmas = new GameObject(
                "Black Mesa Announcement System (BMAS)"
            ).AddComponent<BMAS>();

            bmas.soundPlayer = bmas.gameObject.AddEmitter();

            string[] allBMASAssetNames = AssetBundle.GetAllAssetNames();
            int assetBMASCount = allBMASAssetNames.Length;

            for (int i = 0; i < assetBMASCount; i++)
            {
                string assetPath = allBMASAssetNames[i];

                int startIndex = assetPath.LastIndexOf('/') + 1;
                int extIndex = assetPath.LastIndexOf('.');
                if (extIndex <= startIndex)
                    continue;

                string fileName = assetPath.Substring(startIndex, extIndex - startIndex);

                if (
                    fileName.Length > 4
                    && fileName[0] == 'b'
                    && fileName[1] == 'm'
                    && fileName[2] == 'a'
                    && fileName[3] == 's'
                    && fileName[4] == '_'
                )
                {
                    AudioClip clip = LoadAsset<AudioClip>(assetPath);
                    string key = fileName.Substring(5);
                    bmas.soundEffects[key] = clip;
                }
            }

            Music2D = new GameObject("GPhys Music Player").AddComponent<AudioSource>();
            Music2D.outputAudioMixerGroup = mainMixer.FindMatchingGroups("Music")[0];
            Suspence2D = new GameObject("GPhys Suspence Player").AddComponent<AudioSource>();
            Horror2D = new GameObject("GPhys Horror Player").AddComponent<AudioSource>();
            boomSFX = LoadAsset<AudioClip>("explode00");
            RocketLauncherSounds[1] = boomSFX;                                                  // ???? why???
                                                                                                // why not :3
            hevSuit.InitializeBundleContent();
            Log.Info("Loaded audio clips successfully.");
        }
    }
}
