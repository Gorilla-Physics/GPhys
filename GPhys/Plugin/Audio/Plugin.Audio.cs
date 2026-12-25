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
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Audio;

namespace GPhys
{
    public partial class Plugin
    {
        public AudioClip[] HitSFX { get; private set; } = new AudioClip[4];
        public AudioClip[] PhysGunSFX { get; private set; } = new AudioClip[17];
        public AudioClip boomSFX;
        public AudioClip[] PoisionScreams;
        public AudioClip[] poisionJunmps;
        public AudioClip[] AirboatEngineSounds { get; private set; }
        public AudioClip[] AirboatGunSounds { get; private set; }
        public AudioClip[] MusicClips;
        public AudioSource Music2D;
        public AudioSource Suspence2D;
        public AudioClip[] PistolshootSounds;
        public AudioClip[] PistolreloadSounds;
        public AudioClip[] scp096Sounds { get; private set; } =
            new AudioClip[3]
            {
                null,                                                                        // 0
                null,                                                                        // 1
                null,                                                                        // 2
            };
        public AudioClip[] scp173Sounds { get; private set; } =
            new AudioClip[5] { null, null, null, null, null };
        public AudioClip[] horrorSFX { get; private set; } =
            new AudioClip[21]
            {
                null,                                                                        // 0
                null,                                                                        // 1
                null,                                                                        // 2
                null,                                                                        // 3
                null,                                                                        // 4
                null,                                                                        // 5
                null,                                                                        // 6
                null,                                                                        // 7
                null,                                                                        // 8
                null,                                                                        // 9
                null,                                                                        // 10
                null,                                                                        // 11
                null,                                                                        // 12
                null,                                                                        // 13
                null,                                                                        // 14
                null,                                                                        // 15
                null,                                                                        // 16
                null                                                                         // 17
                ,
                null,                                                                        // 18
                null,                                                                        // 19
                null,                                                                        // 20
            };
        public AudioClip Stasis_Grab { get; private set; } = null;
        public AudioClip Stasis_Freeze { get; private set; } = null;
        public AudioClip Stasis_Unfreeze { get; private set; } = null;
        public AudioSource Horror2D { get; private set; } = null;
        public AudioClip[] RocketLauncherSounds { get; private set; } =
            new AudioClip[2]
            {
                null,                                                                        // 0 - launch sound
                null,                                                                        // 1 - explode sound
            };
        public AudioClip[] CumLauncherSounds { get; private set; } =
            new AudioClip[1]
            {
                null,                                                                        // 0 - launch sound
            };
        public AudioClip[] BC_idleTalkSounds;
        public AudioClip TeleportSound;
        public AudioClip[] MantaAttackSounds;
        public AudioClip[] MantaDeathSounds;
        public AudioClip[] RollerMineshockSounds;
        public AudioClip[] RollerMinehurtSounds;
        public AudioClip[] RollerMineexplosionSounds;
        public AudioClip RollerMineheldSound;
        public AudioClip[] TauCannonchargeSounds;
        public AudioClip[] TauCannonfireSounds;
        public AudioClip[] TauCannonaftershockSounds;
        public AudioClip TauCannonoverchargeSound;
        public AudioClip TauCannonspinUpSound;
        public AudioClip screenShot;
        public AudioClip[] humanGruntshootSounds;
        public AudioClip[] humanGruntreloadSounds;
        public AudioClip[] humanGruntfootstepSounds;
        public static Dictionary<string, AudioClip> displacerCannonAudioClips = new Dictionary<string, AudioClip>();
        public AudioClip[] STfireSounds;
        // first AI to not use audioclips and rather the new sentence system!! yay :3
        public AudioClip[] GenewormalertSounds;
        public AudioClip[] ControlSphereattackSounds;
        public AudioClip[] ControlSpheredeathSounds;
        public AudioClip[] ApachealertSounds;
        public AudioClip[] ApachedeathSounds;
        public AudioClip CanisterLaunchSound;
        public AudioClip CanisterExplosionSound;
        public AudioClip CanisterIncomingSound;
        public AudioClip CanisterOpenSound;
        public AudioClip CanisterAfterLandingSound;
        public AudioClip CanisterSirenSound;
        public AudioClip CanisterAlarmSound;
        public AudioSource uiAudioSource;
        public AudioMixer mainMixer;
        public AudioClip gunship_belly_chargeUp;
        public AudioClip gunship_belly_attack;
        public AudioClip AttackChopperchargeUp;
        public AudioClip AttackChoppergunSound;
        public AudioClip[] AttackChopperbombSounds;
        public AudioClip[] AttackChopperalertSounds;
        public AudioClip[] AttackChopperdeathSounds;
        public AudioClip[] HunteridleSounds;
        public AudioClip[] HunteralertSounds;
        public AudioClip[] HunterattackSounds;
        public AudioClip[] HunterchargeSounds;
        public AudioClip[] HunterpainSounds;
        public AudioClip[] HunterdeathSounds;
        public AudioClip HunterflechetteFireSound;
        public AudioClip drip3;
        public AudioClip AttackChopperCommentary;
        public AudioClip DropshipCommentary;
        public AudioClip GunshipCommentary;
        public AudioClip HeadcrabCommentary;
        public AudioClip HeadcrabCanisterCommentary;
        public AudioClip HoundeyeCommentary;

        private void SetupDamageSounds()
        {
            GTHealth.Instance.deathSound = AssetBundle.LoadAsset<AudioClip>("plyrdeath1");
            GTHealth.Instance.weakDamage = new AudioClip[] { AssetBundle.LoadAsset<AudioClip>("pl_pain7") };
            GTHealth.Instance.mediumDamage = new AudioClip[]
            {
        AssetBundle.LoadAsset<AudioClip>("pl_pain6"),
        AssetBundle.LoadAsset<AudioClip>("pl_pain5")
            };
            GTHealth.Instance.strongDamage = new AudioClip[]
            {
        AssetBundle.LoadAsset<AudioClip>("pl_fallpain1"),
        AssetBundle.LoadAsset<AudioClip>("pl_fallpain3")
            };
        }

        private async Task SetupSoundsManager()
        {
            LoadingScreen.UpdateLoadingText("Setting up sounds manager...");

            string filePath = Path.Combine(Application.streamingAssetsPath, "gphys_game_sounds.txt");
            string url = "https://quantumleapstudios.org/gt_bundles/gphys_game_sounds.txt";

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            HttpClient client = new HttpClient();
            byte[] data = await client.GetByteArrayAsync(url);
            await File.WriteAllBytesAsync(filePath, data);

            SoundsManager.Instance.LoadSoundscripts(filePath);
        }

        private async Task SetupSentenceSystem()
        {
            HttpClient httpClient = new HttpClient();
            string sentencesData = await httpClient.GetStringAsync("https://quantumleapstudios.org/gt_bundles/sentences.txt");
            string pathSentences = Path.Combine(Application.persistentDataPath, "sentences.txt");
            await File.WriteAllTextAsync(pathSentences, sentencesData);

            SentencesSystem.CreateInstance();
            SentencesSystem.Instance.LoadSentences(pathSentences);

            await SetupSoundsManager();
        }

        private void LoadAudioSettings()
        {
            if (File.Exists("config.bin"))
            {
                Config cfg = EmbeddableCF.Load();
                SetMasterVolume(cfg.MasterVolume);
                SetVolume("SoundVolume", cfg.SoundVolume);
                SetVolume("MusicVolume", cfg.MusicVolume);
                SetVolume("HEVVolume", cfg.HEVVolume);
            }
        }

        public AudioClip GCFromIndec(int index)
        {
            AudioClip commentary = null;
            switch (index)
            {
                case 0:
                    commentary = AttackChopperCommentary;
                    break;
                case 1:
                    commentary = DropshipCommentary;
                    break;
                case 2:
                    commentary = GunshipCommentary;
                    break;
                case 3:
                    commentary = HeadcrabCommentary;
                    break;
                case 4:
                    commentary = HeadcrabCanisterCommentary;
                    break;
                case 5:
                    commentary = HoundeyeCommentary;
                    break;
                default:
                    Log.Error("Invalid index for GCFromIndec. Returning null.");
                    break;
            }
            return commentary;
        }


        public void SetMasterVolume(float volume)
        {
            if (mainMixer != null)
            {
                float dB;
                if (volume <= 0.0001f)
                    dB = -80f;
                else
                    dB = 20f * Mathf.Log10(volume);
                mainMixer.SetFloat("MasterVolume", dB);
            }
        }

        public float GetMasterVolume()
        {
            if (mainMixer != null)
            {
                if (mainMixer.GetFloat("MasterVolume", out float dB))
                {
                    float volume = Mathf.Pow(10f, dB / 20f);
                    return volume;
                }
            }
            return 1f; // normal volume
        }

        public void SetVolume(string param, float volume)
        {
            if (mainMixer != null)
            {
                float dB;
                if (volume <= 0.0001f)
                    dB = -80f;
                else
                    dB = 20f * Mathf.Log10(volume);
                mainMixer.SetFloat(param, dB);
            }
        }

        public float GetVolume(string param)
        {
            if (mainMixer != null)
            {
                if (mainMixer.GetFloat(param, out float dB))
                {
                    float volume = Mathf.Pow(10f, dB / 20f);
                    return volume;
                }
            }
            return 1f;
        }
    }
}