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
using UnityEngine;
using static GPhys.Types.ImpactSoundManager;

namespace GPhys
{
    public partial class Plugin
    {
        // 874 lines of one method at half 3 in the morning. this looks like claude got stuck in a loop, but no sane machine would do this much typing for footsteps. it is simply a terrible method. goodnight
        public void LoadImpactSounds(ImpactSoundManager manager)
        {
            AudioClip LoadAsset(string name)
            {
                AudioClip clip = LoadAsset<AudioClip>(name);
                if (clip == null)
                {
                    Log.Warn($"Failed to load impact sound asset: {name}");
                    return null;
                }
                return clip;
            }

            manager.RegisterWhoosh(new AudioClip[] { LoadAsset<AudioClip>("bulletltor03"),
                LoadAsset<AudioClip>("bulletltor04"),
            LoadAsset<AudioClip>("bulletltor05"),
            LoadAsset<AudioClip>("bulletltor06"),
            LoadAsset<AudioClip>("bulletltor07"),
            LoadAsset<AudioClip>("bulletltor09"),
            LoadAsset<AudioClip>("bulletltor10"),
            LoadAsset<AudioClip>("bulletltor11"),
            LoadAsset<AudioClip>("bulletltor12"),
            LoadAsset<AudioClip>("bulletltor13"),
            LoadAsset<AudioClip>("bulletltor14"),});
            manager.RegisterTink(new AudioClip[] { LoadAsset<AudioClip>("ric1"), LoadAsset<AudioClip>("ric2"), LoadAsset<AudioClip>("ric3"), LoadAsset<AudioClip>("ric4"), LoadAsset<AudioClip>("ric5"), });

            manager.RegisterSurface(SurfaceType.Body, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("body_medium_impact_hard1"),
                    LoadAsset("body_medium_impact_hard2"),
                    LoadAsset("body_medium_impact_hard3"),
                    LoadAsset("body_medium_impact_hard4"),
                    LoadAsset("body_medium_impact_hard5"),
                    LoadAsset("body_medium_impact_hard6")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("body_medium_impact_soft1"),
                    LoadAsset("body_medium_impact_soft2"),
                    LoadAsset("body_medium_impact_soft3"),
                    LoadAsset("body_medium_impact_soft4"),
                    LoadAsset("body_medium_impact_soft5"),
                    LoadAsset("body_medium_impact_soft6"),
                    LoadAsset("body_medium_impact_soft7")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("body_medium_break2"),
                    LoadAsset("body_medium_break3"),
                    LoadAsset("body_medium_break4")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("body_medium_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("body_medium_scrape_smooth_loop1") }
            });

            manager.RegisterSurface(SurfaceType.Cardboard, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("cardboard_box_impact_hard1"),
                    LoadAsset("cardboard_box_impact_hard2"),
                    LoadAsset("cardboard_box_impact_hard3"),
                    LoadAsset("cardboard_box_impact_hard4"),
                    LoadAsset("cardboard_box_impact_hard5"),
                    LoadAsset("cardboard_box_impact_hard6"),
                    LoadAsset("cardboard_box_impact_hard7")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("cardboard_box_impact_soft1"),
                    LoadAsset("cardboard_box_impact_soft2"),
                    LoadAsset("cardboard_box_impact_soft3"),
                    LoadAsset("cardboard_box_impact_soft4"),
                    LoadAsset("cardboard_box_impact_soft5"),
                    LoadAsset("cardboard_box_impact_soft6"),
                    LoadAsset("cardboard_box_impact_soft7")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("cardboard_box_impact_bullet1"),
                    LoadAsset("cardboard_box_impact_bullet2"),
                    LoadAsset("cardboard_box_impact_bullet3"),
                    LoadAsset("cardboard_box_impact_bullet4"),
                    LoadAsset("cardboard_box_impact_bullet5")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("cardboard_box_break1"),
                    LoadAsset("cardboard_box_break2"),
                    LoadAsset("cardboard_box_break3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("cardboard_box_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("cardboard_box_scrape_smooth_loop1") }
            });

            manager.RegisterSurface(SurfaceType.Concrete, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("concrete_impact_hard1"),
                    LoadAsset("concrete_impact_hard2"),
                    LoadAsset("concrete_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("concrete_impact_soft1"),
                    LoadAsset("concrete_impact_soft2"),
                    LoadAsset("concrete_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("concrete_impact_bullet1"),
                    LoadAsset("concrete_impact_bullet2"),
                    LoadAsset("concrete_impact_bullet3"),
                    LoadAsset("concrete_impact_bullet4")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("concrete_break2"),
                    LoadAsset("concrete_break3")
                },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("concrete_scrape_smooth_loop1") }
            });

            manager.RegisterSubSurface("boulder", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("boulder_impact_hard1"),
                    LoadAsset("boulder_impact_hard2"),
                    LoadAsset("boulder_impact_hard3"),
                    LoadAsset("boulder_impact_hard4")
                }
            });

            manager.RegisterSubSurface("rock", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("rock_impact_hard1"),
                    LoadAsset("rock_impact_hard2"),
                    LoadAsset("rock_impact_hard3"),
                    LoadAsset("rock_impact_hard4"),
                    LoadAsset("rock_impact_hard5"),
                    LoadAsset("rock_impact_hard6")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("rock_impact_soft1"),
                    LoadAsset("rock_impact_soft2"),
                    LoadAsset("rock_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("rock_scrape_rough_loop1") }
            });

            manager.RegisterSubSurface("concrete_block", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("concrete_block_impact_hard1"),
                    LoadAsset("concrete_block_impact_hard2"),
                    LoadAsset("concrete_block_impact_hard3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("concrete_block_scrape_rough_loop1") }
            });

            manager.RegisterSurface(SurfaceType.Flesh, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("flesh_impact_hard1"),
                    LoadAsset("flesh_impact_hard2"),
                    LoadAsset("flesh_impact_hard3"),
                    LoadAsset("flesh_impact_hard4"),
                    LoadAsset("flesh_impact_hard5"),
                    LoadAsset("flesh_impact_hard6")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("flesh_impact_bullet1"),
                    LoadAsset("flesh_impact_bullet2"),
                    LoadAsset("flesh_impact_bullet3"),
                    LoadAsset("flesh_impact_bullet4"),
                    LoadAsset("flesh_impact_bullet5")
                },
                Break = new AudioClip[] { LoadAsset("flesh_bloody_break") },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("flesh_scrape_rough_loop") }
            });

            manager.RegisterSubSurface("flesh_squishy", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("flesh_squishy_impact_hard1"),
                    LoadAsset("flesh_squishy_impact_hard2"),
                    LoadAsset("flesh_squishy_impact_hard3"),
                    LoadAsset("flesh_squishy_impact_hard4")
                }
            });

            manager.RegisterSubSurface("flesh_strider", new SurfaceSoundData
            {
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("flesh_strider_impact_bullet1"),
                    LoadAsset("flesh_strider_impact_bullet2"),
                    LoadAsset("flesh_strider_impact_bullet3")
                }
            });

            manager.RegisterSurface(SurfaceType.Glass, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("glass_impact_hard1"),
                    LoadAsset("glass_impact_hard2"),
                    LoadAsset("glass_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("glass_impact_soft1"),
                    LoadAsset("glass_impact_soft2"),
                    LoadAsset("glass_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("glass_impact_bullet1"),
                    LoadAsset("glass_impact_bullet2"),
                    LoadAsset("glass_impact_bullet3"),
                    LoadAsset("glass_impact_bullet4")
                }
            });

            manager.RegisterSubSurface("glass_bottle", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("glass_bottle_impact_hard1"),
                    LoadAsset("glass_bottle_impact_hard2"),
                    LoadAsset("glass_bottle_impact_hard3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("glass_bottle_break1"),
                    LoadAsset("glass_bottle_break2")
                }
            });

            manager.RegisterSubSurface("glass_cup", new SurfaceSoundData
            {
                Break = new AudioClip[]
                {
                    LoadAsset("glass_cup_break1"),
                    LoadAsset("glass_cup_break2")
                }
            });

            manager.RegisterSubSurface("glass_sheet", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("glass_sheet_impact_hard1"),
                    LoadAsset("glass_sheet_impact_hard2"),
                    LoadAsset("glass_sheet_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("glass_sheet_impact_soft1"),
                    LoadAsset("glass_sheet_impact_soft2"),
                    LoadAsset("glass_sheet_impact_soft3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("glass_sheet_break1"),
                    LoadAsset("glass_sheet_break2"),
                    LoadAsset("glass_sheet_break3")
                },
                Footstep = new AudioClip[]
                {
                    LoadAsset("glass_sheet_step1"),
                    LoadAsset("glass_sheet_step2"),
                    LoadAsset("glass_sheet_step3"),
                    LoadAsset("glass_sheet_step4")
                }
            });

            manager.RegisterSubSurface("glass_largesheet", new SurfaceSoundData
            {
                Break = new AudioClip[]
                {
                    LoadAsset("glass_largesheet_break1"),
                    LoadAsset("glass_largesheet_break2"),
                    LoadAsset("glass_largesheet_break3")
                }
            });

            manager.RegisterSubSurface("glass_pottery", new SurfaceSoundData
            {
                Break = new AudioClip[]
                {
                    LoadAsset("glass_pottery_break1"),
                    LoadAsset("glass_pottery_break2"),
                    LoadAsset("glass_pottery_break3"),
                    LoadAsset("glass_pottery_break4")
                }
            });

            manager.RegisterSurface(SurfaceType.Metal, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_solid_impact_hard1"),
                    LoadAsset("metal_solid_impact_hard4"),
                    LoadAsset("metal_solid_impact_hard5")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_solid_impact_soft1"),
                    LoadAsset("metal_solid_impact_soft2"),
                    LoadAsset("metal_solid_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("metal_solid_impact_bullet1"),
                    LoadAsset("metal_solid_impact_bullet2"),
                    LoadAsset("metal_solid_impact_bullet3"),
                    LoadAsset("metal_solid_impact_bullet4")
                },
                Strain = new AudioClip[]
                {
                    LoadAsset("metal_solid_strain1"),
                    LoadAsset("metal_solid_strain2"),
                    LoadAsset("metal_solid_strain3"),
                    LoadAsset("metal_solid_strain4"),
                    LoadAsset("metal_solid_strain5")
                }
            });

            manager.RegisterSubSurface("metal_barrel", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_barrel_impact_hard1"),
                    LoadAsset("metal_barrel_impact_hard2"),
                    LoadAsset("metal_barrel_impact_hard3"),
                    LoadAsset("metal_barrel_impact_hard5"),
                    LoadAsset("metal_barrel_impact_hard6"),
                    LoadAsset("metal_barrel_impact_hard7")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_barrel_impact_soft1"),
                    LoadAsset("metal_barrel_impact_soft2"),
                    LoadAsset("metal_barrel_impact_soft3"),
                    LoadAsset("metal_barrel_impact_soft4")
                }
            });

            manager.RegisterSubSurface("metal_box", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_box_impact_hard1"),
                    LoadAsset("metal_box_impact_hard2"),
                    LoadAsset("metal_box_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_box_impact_soft1"),
                    LoadAsset("metal_box_impact_soft2"),
                    LoadAsset("metal_box_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("metal_box_impact_bullet1"),
                    LoadAsset("metal_box_impact_bullet2"),
                    LoadAsset("metal_box_impact_bullet3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("metal_box_break1"),
                    LoadAsset("metal_box_break2")
                },
                ScrapeRoughLoop = new AudioClip[]
                {
                    LoadAsset("metal_box_scrape_rough_loop1"),
                    LoadAsset("metal_box_scrape_rough_loop2")
                },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("metal_box_scrape_smooth_loop1") },
                Strain = new AudioClip[]
                {
                    LoadAsset("metal_box_strain1"),
                    LoadAsset("metal_box_strain2"),
                    LoadAsset("metal_box_strain3"),
                    LoadAsset("metal_box_strain4")
                },
                Footstep = new AudioClip[]
                {
                    LoadAsset("metal_box_footstep1"),
                    LoadAsset("metal_box_footstep2"),
                    LoadAsset("metal_box_footstep3"),
                    LoadAsset("metal_box_footstep4")
                }
            });

            manager.RegisterSubSurface("metal_canister", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_canister_impact_hard1"),
                    LoadAsset("metal_canister_impact_hard2"),
                    LoadAsset("metal_canister_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_canister_impact_soft1"),
                    LoadAsset("metal_canister_impact_soft2"),
                    LoadAsset("metal_canister_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("canister_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("canister_scrape_smooth_loop1") }
            });

            manager.RegisterSubSurface("metal_chainlink", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_chainlink_impact_hard1"),
                    LoadAsset("metal_chainlink_impact_hard2"),
                    LoadAsset("metal_chainlink_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_chainlink_impact_soft1"),
                    LoadAsset("metal_chainlink_impact_soft2"),
                    LoadAsset("metal_chainlink_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("metal_chainlink_scrape_rough_loop1") }
            });

            manager.RegisterSubSurface("metal_computer", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_computer_impact_hard1"),
                    LoadAsset("metal_computer_impact_hard2"),
                    LoadAsset("metal_computer_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_computer_impact_soft1"),
                    LoadAsset("metal_computer_impact_soft2"),
                    LoadAsset("metal_computer_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("metal_computer_impact_bullet1"),
                    LoadAsset("metal_computer_impact_bullet2"),
                    LoadAsset("metal_computer_impact_bullet3")
                }
            });

            manager.RegisterSubSurface("metal_grate", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_grate_impact_hard1"),
                    LoadAsset("metal_grate_impact_hard2"),
                    LoadAsset("metal_grate_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_grate_impact_soft1"),
                    LoadAsset("metal_grate_impact_soft2"),
                    LoadAsset("metal_grate_impact_soft3")
                }
            });

            manager.RegisterSubSurface("metal_grenade", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_grenade_impact_hard1"),
                    LoadAsset("metal_grenade_impact_hard2"),
                    LoadAsset("metal_grenade_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_grenade_impact_soft1"),
                    LoadAsset("metal_grenade_impact_soft2"),
                    LoadAsset("metal_grenade_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("metal_grenade_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("metal_grenade_scrape_smooth_loop1") }
            });

            manager.RegisterSubSurface("metal_sheet", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_sheet_impact_hard2"),
                    LoadAsset("metal_sheet_impact_hard6"),
                    LoadAsset("metal_sheet_impact_hard7"),
                    LoadAsset("metal_sheet_impact_hard8")
                },
                ImpactSoft = new AudioClip[] { LoadAsset("metal_sheet_impact_soft2") },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("metal_sheet_impact_bullet1"),
                    LoadAsset("metal_sheet_impact_bullet2")
                }
            });

            manager.RegisterSubSurface("paintcan", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("paintcan_impact_hard1"),
                    LoadAsset("paintcan_impact_hard2"),
                    LoadAsset("paintcan_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("paintcan_impact_soft1"),
                    LoadAsset("paintcan_impact_soft2"),
                    LoadAsset("paintcan_impact_soft3")
                }
            });

            manager.RegisterSubSurface("soda_can", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("soda_can_impact_hard1"),
                    LoadAsset("soda_can_impact_hard2"),
                    LoadAsset("soda_can_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("soda_can_impact_soft1"),
                    LoadAsset("soda_can_impact_soft2"),
                    LoadAsset("soda_can_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("soda_can_scrape_rough_loop1") }
            });

            manager.RegisterSubSurface("sawblade", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("sawblade_stick1"),
                    LoadAsset("sawblade_stick2"),
                    LoadAsset("sawblade_stick3")
                }
            });

            manager.RegisterSubSurface("weapon", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("weapon_impact_hard1"),
                    LoadAsset("weapon_impact_hard2"),
                    LoadAsset("weapon_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("weapon_impact_soft1"),
                    LoadAsset("weapon_impact_soft2"),
                    LoadAsset("weapon_impact_soft3")
                },
                Footstep = new AudioClip[]
                {
                    LoadAsset("weapon_footstep1"),
                    LoadAsset("weapon_footstep2")
                }
            });

            manager.RegisterSurface(SurfaceType.Plaster, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("drywall_impact_hard1"),
                    LoadAsset("drywall_impact_hard2"),
                    LoadAsset("drywall_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("drywall_impact_soft1"),
                    LoadAsset("drywall_impact_soft2"),
                    LoadAsset("drywall_impact_soft3")
                },
                Footstep = new AudioClip[]
                {
                    LoadAsset("drywall_footstep1"),
                    LoadAsset("drywall_footstep2"),
                    LoadAsset("drywall_footstep3"),
                    LoadAsset("drywall_footstep4")
                }
            });

            manager.RegisterSubSurface("ceiling_tile", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("ceiling_tile_impact_hard1"),
                    LoadAsset("ceiling_tile_impact_hard2"),
                    LoadAsset("ceiling_tile_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("ceiling_tile_impact_soft1"),
                    LoadAsset("ceiling_tile_impact_soft2"),
                    LoadAsset("ceiling_tile_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("ceiling_tile_impact_bullet1"),
                    LoadAsset("ceiling_tile_impact_bullet2"),
                    LoadAsset("ceiling_tile_impact_bullet3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("ceilingtile_break1"),
                    LoadAsset("ceilingtile_break2")
                },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("ceiling_tile_scrape_smooth_loop1") },
                Footstep = new AudioClip[]
                {
                    LoadAsset("ceiling_tile_step1"),
                    LoadAsset("ceiling_tile_step2"),
                    LoadAsset("ceiling_tile_step3"),
                    LoadAsset("ceiling_tile_step4")
                }
            });

            manager.RegisterSurface(SurfaceType.Plastic, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("plastic_box_impact_hard1"),
                    LoadAsset("plastic_box_impact_hard2"),
                    LoadAsset("plastic_box_impact_hard3"),
                    LoadAsset("plastic_box_impact_hard4")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("plastic_box_impact_soft1"),
                    LoadAsset("plastic_box_impact_soft2"),
                    LoadAsset("plastic_box_impact_soft3"),
                    LoadAsset("plastic_box_impact_soft4")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("plastic_box_impact_bullet1"),
                    LoadAsset("plastic_box_impact_bullet2"),
                    LoadAsset("plastic_box_impact_bullet3"),
                    LoadAsset("plastic_box_impact_bullet4"),
                    LoadAsset("plastic_box_impact_bullet5")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("plastic_box_break1"),
                    LoadAsset("plastic_box_break2")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("plastic_box_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[]
                {
                    LoadAsset("plastic_box_scrape_smooth_loop1"),
                    LoadAsset("plastic_box_scrape_smooth_loop2")
                }
            });

            manager.RegisterSubSurface("plastic_barrel", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("plastic_barrel_impact_hard1"),
                    LoadAsset("plastic_barrel_impact_hard2"),
                    LoadAsset("plastic_barrel_impact_hard3"),
                    LoadAsset("plastic_barrel_impact_hard4")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("plastic_barrel_impact_soft1"),
                    LoadAsset("plastic_barrel_impact_soft2"),
                    LoadAsset("plastic_barrel_impact_soft3"),
                    LoadAsset("plastic_barrel_impact_soft4"),
                    LoadAsset("plastic_barrel_impact_soft5"),
                    LoadAsset("plastic_barrel_impact_soft6")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("plastic_barrel_impact_bullet1"),
                    LoadAsset("plastic_barrel_impact_bullet2"),
                    LoadAsset("plastic_barrel_impact_bullet3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("plastic_barrel_break1"),
                    LoadAsset("plastic_barrel_break2")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("plastic_barrel_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("plastic_barrel_scrape_smooth_loop1") }
            });

            manager.RegisterSurface(SurfaceType.Rubber, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("rubber_tire_impact_hard1"),
                    LoadAsset("rubber_tire_impact_hard2"),
                    LoadAsset("rubber_tire_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("rubber_tire_impact_soft1"),
                    LoadAsset("rubber_tire_impact_soft2"),
                    LoadAsset("rubber_tire_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("rubber_tire_impact_bullet1"),
                    LoadAsset("rubber_tire_impact_bullet2"),
                    LoadAsset("rubber_tire_impact_bullet3")
                }
            });

            manager.RegisterSurface(SurfaceType.Wood, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("wood_solid_impact_hard1"),
                    LoadAsset("wood_solid_impact_hard2"),
                    LoadAsset("wood_solid_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_solid_impact_soft1"),
                    LoadAsset("wood_solid_impact_soft2"),
                    LoadAsset("wood_solid_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("wood_solid_impact_bullet1"),
                    LoadAsset("wood_solid_impact_bullet2"),
                    LoadAsset("wood_solid_impact_bullet3"),
                    LoadAsset("wood_solid_impact_bullet4"),
                    LoadAsset("wood_solid_impact_bullet5")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("wood_solid_scrape_rough_loop1") },
                Strain = new AudioClip[]
                {
                    LoadAsset("wood_strain2"),
                    LoadAsset("wood_strain3"),
                    LoadAsset("wood_strain4")
                }
            });

            manager.RegisterSubSurface("wood_box", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("wood_box_impact_hard1"),
                    LoadAsset("wood_box_impact_hard2"),
                    LoadAsset("wood_box_impact_hard3"),
                    LoadAsset("wood_box_impact_hard4"),
                    LoadAsset("wood_box_impact_hard5"),
                    LoadAsset("wood_box_impact_hard6")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_box_impact_soft1"),
                    LoadAsset("wood_box_impact_soft2"),
                    LoadAsset("wood_box_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("wood_box_impact_bullet1"),
                    LoadAsset("wood_box_impact_bullet2"),
                    LoadAsset("wood_box_impact_bullet3"),
                    LoadAsset("wood_box_impact_bullet4")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("wood_box_break1"),
                    LoadAsset("wood_box_break2")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("wood_box_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("wood_box_scrape_smooth_loop1") },
                Footstep = new AudioClip[]
                {
                    LoadAsset("wood_box_footstep1"),
                    LoadAsset("wood_box_footstep2"),
                    LoadAsset("wood_box_footstep3"),
                    LoadAsset("wood_box_footstep4")
                }
            });

            manager.RegisterSubSurface("wood_crate", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("wood_crate_impact_hard1"),
                    LoadAsset("wood_crate_impact_hard2"),
                    LoadAsset("wood_crate_impact_hard3"),
                    LoadAsset("wood_crate_impact_hard4"),
                    LoadAsset("wood_crate_impact_hard5")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_crate_impact_soft1"),
                    LoadAsset("wood_crate_impact_soft2"),
                    LoadAsset("wood_crate_impact_soft3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("wood_crate_break1"),
                    LoadAsset("wood_crate_break2"),
                    LoadAsset("wood_crate_break3"),
                    LoadAsset("wood_crate_break4"),
                    LoadAsset("wood_crate_break5")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("wood_crate_scrape_rough_loop1") }
            });

            manager.RegisterSubSurface("wood_plank", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("wood_plank_impact_hard1"),
                    LoadAsset("wood_plank_impact_hard2"),
                    LoadAsset("wood_plank_impact_hard3"),
                    LoadAsset("wood_plank_impact_hard4"),
                    LoadAsset("wood_plank_impact_hard5")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_plank_impact_soft1"),
                    LoadAsset("wood_plank_impact_soft2"),
                    LoadAsset("wood_plank_impact_soft3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("wood_plank_break1"),
                    LoadAsset("wood_plank_break2"),
                    LoadAsset("wood_plank_break3"),
                    LoadAsset("wood_plank_break4")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("wood_plank_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("wood_plank_scrape_smooth_loop1") }
            });

            manager.RegisterSubSurface("wood_furniture", new SurfaceSoundData
            {
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_furniture_impact_soft1"),
                    LoadAsset("wood_furniture_impact_soft2"),
                    LoadAsset("wood_furniture_impact_soft3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("wood_furniture_break1"),
                    LoadAsset("wood_furniture_break2")
                }
            });

            manager.RegisterSubSurface("wood_panel", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[] { LoadAsset("wood_panel_impact_hard1") },
                Break = new AudioClip[] { LoadAsset("wood_panel_break1") }
            });
        }
    }
}