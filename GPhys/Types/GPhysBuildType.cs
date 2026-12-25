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
using System.Text;

namespace GPhys.Types
{
    public class GPhysBuildType
    {
        public enum BuildType
        {
            None,
            Lambda,
            Alpha,
            Beta,
            Release
        }

        public string bundleURL = "";
        public BuildType buildVersion = BuildType.None;
        public int BuildNumber = 1;

        public GPhysBuildType(string bundleURL, BuildType buildVersion)
        {
            this.bundleURL = bundleURL;
            this.buildVersion = buildVersion;
        }

        // can also be treated like an enum, example: GPhysBuildType.Release
        public static GPhysBuildType None => new GPhysBuildType("", BuildType.None);

        public static GPhysBuildType Lambda => new GPhysBuildType("https://quantumleapstudios.org/gt_bundles/versions/lambda/", BuildType.Lambda);
        public static GPhysBuildType Alpha => new GPhysBuildType("https://quantumleapstudios.org/gt_bundles/versions/alpha/", BuildType.Alpha);
        public static GPhysBuildType Beta => new GPhysBuildType("https://quantumleapstudios.org/gt_bundles/versions/beta/", BuildType.Beta);
        public static GPhysBuildType Release => new GPhysBuildType("https://quantumleapstudios.org/gt_bundles/versions/release/", BuildType.Release);
    }
}
