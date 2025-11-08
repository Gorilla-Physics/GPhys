using GPhys.Types.Abstracts;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.HEVModules
{
    /// <summary>
    /// Lets you grab virtual grenades from your chest and it will (lore wise) generate an actual grenade.
    /// </summary>
    public class HEVGrenadeModule : HEVExtension
    {
        public int maxGrenades = 5;
        private int currentGrenades;
        public CapsuleCollider bodyCollider;

        public override void OnExtensionEquiped()
        {
            currentGrenades = maxGrenades;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Grenade Module equipped.");
            sb.AppendLine($"Grenades available: {currentGrenades}/{maxGrenades}");
            VRGUI.Instance.ShowCaptionsText(sb.ToString(), Color.orange, 5f, false);

            Debug.Log("HEV Grenade Module equipped.");

            bodyCollider = GorillaTagger.Instance.bodyCollider;
        }

        public override void OnHEVSuitUpdate()
        {
            if (PlayerGrabbedGrenade())
            {
                TrySpawnGrenade();
            }
        }

        private void TrySpawnGrenade()
        {
            if (currentGrenades <= 0)
            {
                VRGUI.Instance.ShowCaptionsText("No grenades left!", Color.red, 2f, false);
                return;
            }

            currentGrenades--;

            Debug.Log("Grenade spawned (logic only, no prefab).");
            VRGUI.Instance.ShowCaptionsText($"Grenade spawned. Remaining: {currentGrenades}/{maxGrenades}", Color.yellow, 2f, false);

        }

        public void ThrowGrenade(Vector3 velocity)
        {
            Debug.Log($"Grenade thrown with velocity: {velocity}");
            VRGUI.Instance.ShowCaptionsText($"Grenade thrown (logic only).", Color.cyan, 2f, false);
        }

        private bool PlayerGrabbedGrenade()
        {
            // get the bodyCollider bottom based off of bounds, but not the exact bottom, more like the waist/chest area
            Vector3 chestPosition = bodyCollider.transform.position + Vector3.up * (bodyCollider.height * 0.5f - bodyCollider.radius);
            float grabRadius = 0.6f; // radius around chest to detect grab
            HEVSuit.HEVHand ClosestHand = hevSuit.HEVHands.getClosestHandBasedOffOfPositionAndCondition(chestPosition, (hand) => hand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Grab) > 0.5f);

            return ClosestHand != null && Vector3.Distance(ClosestHand.handTransform.position, chestPosition) <= grabRadius;
        }

        public void EquipGrenade()
        {
            if (currentGrenades >= maxGrenades)
            {
                VRGUI.Instance.ShowCaptionsText("Grenade count is already full!", Color.red, 2f, false);
                return;
            }

            currentGrenades++;
            VRGUI.Instance.ShowCaptionsText($"Grenade added. Current: {currentGrenades}/{maxGrenades}", Color.green, 2f, false);
            Debug.Log($"Grenade equipped. Current grenades: {currentGrenades}/{maxGrenades}");
        }
    }
}
