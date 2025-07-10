using UnityEngine;

namespace GPhys.Types.Campaign.ABScripts
{
    public class ActorData : MonoBehaviour
    {
        public enum ActorType
        {
            PhysicObject,
            PhysGun,
            Bomb,
            HeadCrab,
            Houndeye,
            BullSquid,
            Airboat,
            PetRock,
            ScoutCar,
            Pistol,
            SCP173,
            SCP096,
            Magnet
        }

        public ActorType actorType;
        public string poName = "Template";
    }
}