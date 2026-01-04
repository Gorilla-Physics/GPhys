using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Objects
{
    /// <summary>
    /// the only xen creature that doesn't do anything, lol
    /// </summary>
    public class XenHair : GNPC
    {
        public override string NpcClass => "Friendly";

        public override string GetCurrentState()
        {
            return "Idle";
        }

        protected override void HandleStateChange()
        {
        }

        protected override void OnDie()
        {
        }

        protected override void Think()
        {
        }

        public override void HandleForceChangeState(string newState)
        {
        }
    }
}