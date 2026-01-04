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