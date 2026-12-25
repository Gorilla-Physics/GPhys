using GPhys.Abstracts;

namespace GPhys.Types.Objects
{
    // for the runs that never spawn one. the citizen fixtures bring the real thing.
    public class GPlayerCompanion : GNPC
    {
        public enum WeaponKind { None, Pistol, Smg1, Ar2, Rpg, AlyxGun, Annabelle }
        public WeaponKind StartWeapon;
    }

    public class Citizen : GPlayerCompanion
    {
        public enum CitizenType { Default, Downtrodden, Refugee, Rebel, Unique }
        public CitizenType Type;
        public bool Medic, AmmoResupplier, Bloody;
        public int HeadIndex;
    }
}
