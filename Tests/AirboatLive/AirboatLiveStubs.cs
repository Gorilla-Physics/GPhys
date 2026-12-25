// What the real Airboat and TauCannon need on top of VehiclesLiveStubs.
using UnityEngine;

namespace Photon.Pun { internal static class Nothing { } }
namespace GPhys.Types.Objects.RaceX.StandFamily { internal static class Nothing { } }
namespace GorillaTagScripts.CustomMapSupport { internal static class Nothing { } }

public static class FixtureSurface { public static int GetSurfaceOverrideIndex(this Collision c) => 0; }

namespace GPhys.PhysNetwork
{
    public static class FixtureNet { }
}

namespace GPhys.Types
{
    public class ImpactSoundManager
    {
        public enum SurfaceType { Metal, Concrete }
        public static ImpactSoundManager Instance;
        public SurfaceType GTagSurfaceTypeToGPhysSurfaceType(int i) => SurfaceType.Metal;
    }

    // the real one reads the mouse. here the test holds the buttons.
    public static class DesktopMouse
    {
        public static bool Left, Right;
        public static bool Attack => !GPhysGorTag.Vehicle && Left;
        public static bool Attack2 => !GPhysGorTag.Vehicle && Right;
        public static bool VehicleAttack => GPhysGorTag.Vehicle && Left;
        public static bool VehicleAttack2 => GPhysGorTag.Vehicle && Right;
    }

    public static class VibrationManager
    {
        public static void Vibrate(float duration, float frequency, float amplitude, bool left) { }
        public static void GunshotVibration(bool left) { }
    }
    public static class BloodSystem { public static void SplashBlood(Vector3 at) { } }
    public static class GibSystem { public static void SpawnGibExplosion(string gib, Vector3 at, int a, float b, float c, float d) { } }
}

namespace GPhys.Types.Objects
{
    public class StriderBuster : MonoBehaviour { }
    public class Headcrab : StandIn { }
    public class Houndeye : StandIn { }
    public class Barnacle : StandIn { }
    public class ExplosiveObject : MonoBehaviour { public void Explode() { } }
    public class ClassicGeneworm : StandIn
    {
        public class GenewormEye : StandIn { }
        public class GenewormOrb : StandIn { }
    }
}
